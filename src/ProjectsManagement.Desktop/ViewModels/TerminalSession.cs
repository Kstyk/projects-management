using System.ComponentModel;
using System.Text;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Terminals;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// One tab of the built-in terminal: a shell (optionally running a saved command) for a project.
/// Lives independently of the screen, so a dev server keeps running while you look at another page;
/// the view replays <see cref="History"/> when it is shown again.
/// </summary>
public sealed partial class TerminalSession : ObservableObject, IDisposable
{
    /// <summary>Enough for a long build log; older output is dropped first.</summary>
    private const int MaxHistoryCharacters = 2_000_000;

    private readonly TerminalStartInfo _startInfo;
    private readonly StringBuilder _history = new();
    private readonly StringBuilder _pending = new();
    private readonly DispatcherTimer _flushTimer;
    private PseudoTerminal? _terminal;
    private int _columns = 120;
    private int _rows = 30;

    /// <summary>Bumped on every start, so late output of a replaced shell is ignored.</summary>
    private int _generation;

    public TerminalSession(Project project, string title, string shellName, TerminalStartInfo startInfo)
    {
        Project = project;
        Title = title;
        ShellName = shellName;
        _startInfo = startInfo;

        // Output arrives on a background thread in many small pieces; hand it to the screen ~60 times a second.
        _flushTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Background, (_, _) => Flush(), Dispatcher.CurrentDispatcher);
    }

    private static int _lastId;

    /// <summary>Identifies the tab for the Overview ("stop this forgotten terminal").</summary>
    public int Id { get; } = Interlocked.Increment(ref _lastId);

    /// <summary>When the shell last printed something; a long silence means the tab may be forgotten.</summary>
    public DateTime LastOutputUtc { get; private set; } = DateTime.UtcNow;

    public Project Project { get; }

    public string Title { get; }

    public string ShellName { get; }

    public string Tooltip => $"{Project.Name} · {ShellName}";

    [ObservableProperty]
    public partial bool IsRunning { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Everything shown so far, for a view that (re)attaches.</summary>
    public string History => _history.ToString();

    /// <summary>New output for the attached view; raised on the UI thread.</summary>
    public event Action<string>? OutputAdded;

    /// <summary>The screen should start empty (restart); raised on the UI thread.</summary>
    public event Action? Cleared;

    /// <exception cref="Win32Exception">The shell could not be started.</exception>
    public void Start()
    {
        var generation = ++_generation;
        _terminal = PseudoTerminal.Start(
            _startInfo,
            _columns,
            _rows,
            text =>
            {
                if (generation == Volatile.Read(ref _generation))
                {
                    OnOutput(text);
                }
            },
            exitCode =>
            {
                if (generation == Volatile.Read(ref _generation))
                {
                    OnExited(exitCode);
                }
            });
        ProjectProcessHints.Register(_terminal.ProcessId, Project.Id);
        IsRunning = true;
        _flushTimer.Start();
    }

    public void Write(string text) => _terminal?.Write(text);

    public void Resize(int columns, int rows)
    {
        _columns = columns;
        _rows = rows;
        _terminal?.Resize(columns, rows);
    }

    /// <summary>Ends the shell and everything it started; the tab stays open with the output.</summary>
    public void Stop() => _terminal?.Stop();

    /// <summary>Starts the same shell and command again in a clean screen.</summary>
    public void Restart()
    {
        DisposeTerminal();
        _history.Clear();
        lock (_pending)
        {
            _pending.Clear();
        }

        Cleared?.Invoke();
        LastOutputUtc = DateTime.UtcNow;
        Start();
    }

    public void Dispose()
    {
        _flushTimer.Stop();
        DisposeTerminal();
    }

    private void DisposeTerminal()
    {
        Interlocked.Increment(ref _generation);
        if (_terminal is { } terminal)
        {
            ProjectProcessHints.Unregister(terminal.ProcessId);
            terminal.Dispose();
            _terminal = null;
        }
    }

    private void OnOutput(string text)
    {
        lock (_pending)
        {
            _pending.Append(text);
        }
    }

    private void OnExited(int exitCode)
    {
        // Dim grey line, so it reads as a note from the app rather than output of the program.
        OnOutput($"\r\n\u001b[90m{Strings.FormatTerminal_Exited(exitCode)}\u001b[0m\r\n");

        _flushTimer.Dispatcher.InvokeAsync(() =>
        {
            Flush();
            IsRunning = false;
        });
    }

    private void Flush()
    {
        string text;
        lock (_pending)
        {
            if (_pending.Length == 0)
            {
                return;
            }

            text = _pending.ToString();
            _pending.Clear();
        }

        _history.Append(text);
        LastOutputUtc = DateTime.UtcNow;
        if (_history.Length > MaxHistoryCharacters)
        {
            _history.Remove(0, _history.Length - MaxHistoryCharacters);
        }

        OutputAdded?.Invoke(text);
    }
}
