using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Health;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.Terminals;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// The tabs of the built-in terminal. One instance for the whole app, so terminals keep running
/// when you switch pages; everything they started ends when the app closes.
/// </summary>
public sealed partial class TerminalsViewModel(ShellLocator locator, Notifier notifier) : ObservableObject, IDisposable
{
    public ObservableCollection<TerminalSession> Sessions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSessions))]
    public partial TerminalSession? SelectedSession { get; set; }

    public bool HasSessions => Sessions.Count > 0;

    partial void OnSelectedSessionChanged(TerminalSession? oldValue, TerminalSession? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;
    }

    /// <summary>Opens a shell in the project folder, or runs a saved command in its shell.</summary>
    public void Open(Project project, ShellKind shell, ProjectCommand? command = null)
    {
        notifier.Try(() =>
        {
            if (!Directory.Exists(project.Path))
            {
                throw new FolderNotFoundException(project.Path);
            }

            var embeddedShell = TerminalCommandLine.EmbeddedShellFor(command?.Shell ?? shell, locator, runsCommand: command is not null);
            var folder = command?.ResolveWorkingDirectory(project.Path) ?? project.Path;
            var commandLine = command is null ? null : CommandScript.ToShellCommand(embeddedShell, command.CommandText);
            var startInfo = TerminalCommandLine.Build(embeddedShell, locator, folder, commandLine) with
            {
                Limits = new JobLimits(project.MemoryLimitMegabytes, project.CpuLimitPercent),
            };

            var shellName = Describe.Shell(embeddedShell);
            var session = new TerminalSession(project, command?.Name ?? shellName, shellName, startInfo);
            session.Start();

            Sessions.Add(session);
            SelectedSession = session;
            OnPropertyChanged(nameof(HasSessions));
        });
    }

    /// <summary>Running tabs as the Overview check sees them.</summary>
    public IReadOnlyList<RunningTerminal> RunningTerminals() =>
        Sessions
            .Where(session => session.IsRunning)
            .Select(session => new RunningTerminal(session.Id, session.Title, session.Project.Id, session.LastOutputUtc))
            .ToList();

    public TerminalSession? Find(int id) => Sessions.FirstOrDefault(session => session.Id == id);

    [RelayCommand]
    private void Close(TerminalSession session)
    {
        var index = Sessions.IndexOf(session);
        session.Dispose();
        Sessions.Remove(session);

        if (SelectedSession == session || SelectedSession is null)
        {
            SelectedSession = Sessions.Count == 0 ? null : Sessions[Math.Min(index, Sessions.Count - 1)];
        }

        OnPropertyChanged(nameof(HasSessions));
    }

    [RelayCommand]
    private void Stop(TerminalSession session) => session.Stop();

    [RelayCommand]
    private void Restart(TerminalSession session) => notifier.Try(session.Restart);

    public void Dispose()
    {
        foreach (var session in Sessions)
        {
            session.Dispose();
        }

        Sessions.Clear();
    }
}
