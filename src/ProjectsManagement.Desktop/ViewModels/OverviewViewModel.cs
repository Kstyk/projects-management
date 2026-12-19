using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Health;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Resources;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// The "Przegląd" page: checks the computer (see <see cref="HealthCheck"/>), shows what is worth tidying up
/// with a fix for each, and keeps the count on the menu tile up to date even while another page is open.
/// </summary>
public sealed partial class OverviewViewModel : PageViewModel
{
    /// <summary>Dash length of a full ring in stroke-thickness units: π × (150 − 14) / 14.</summary>
    private const double RingLength = 30.52;

    private readonly MachineContext _machines;
    private readonly TerminalsViewModel _terminals;
    private readonly ProjectRepository _repository;
    private readonly DialogService _dialogs;
    private readonly Notifier _notifier;
    private readonly DispatcherTimer _backgroundCheck = new() { Interval = TimeSpan.FromMinutes(1) };

    /// <summary>Processes the user chose to skip; forgotten when the app restarts.</summary>
    private readonly HashSet<int> _skippedProcesses = [];

    private IReadOnlyList<PortEntry> _ports = [];
    private bool _isChecking;

    public OverviewViewModel(MachineContext machines, TerminalsViewModel terminals, ProjectRepository repository, DialogService dialogs, Notifier notifier)
    {
        _machines = machines;
        _terminals = terminals;
        _repository = repository;
        _dialogs = dialogs;
        _notifier = notifier;

        _backgroundCheck.Tick += async (_, _) => await CheckQuietlyAsync();
        _backgroundCheck.Start();
    }

    public override string Title => Strings.Page_Overview;

    public override SymbolRegular Icon => SymbolRegular.Gauge24;

    public override MachineCapabilities RequiredCapability => MachineCapabilities.Ports;

    [ObservableProperty]
    public partial IReadOnlyList<FindingRow> Findings { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RunningProjectRow> Running { get; set; } = [];

    [ObservableProperty]
    public partial string Verdict { get; set; } = "";

    [ObservableProperty]
    public partial string VerdictHint { get; set; } = "";

    [ObservableProperty]
    public partial string CheckedAt { get; set; } = "";

    [ObservableProperty]
    public partial int RunningCount { get; set; }

    [ObservableProperty]
    public partial int WarningCount { get; set; }

    [ObservableProperty]
    public partial int ProblemCount { get; set; }

    public bool HasFindings => Findings.Count > 0;

    public bool CanFixAll => Findings.Any(finding => finding.Finding.CanFixAutomatically);

    /// <summary>Ring segments, in the order green (running), amber (warnings), red (problems).</summary>
    [ObservableProperty]
    public partial RingSegment GreenSegment { get; set; } = RingSegment.Full;

    [ObservableProperty]
    public partial RingSegment AmberSegment { get; set; } = RingSegment.Empty;

    [ObservableProperty]
    public partial RingSegment RedSegment { get; set; } = RingSegment.Empty;

    public override Task OnActivatedAsync() => CheckAsync();

    [RelayCommand]
    private Task CheckAsync() => _notifier.TryAsync(RunCheckAsync);

    /// <summary>"Uporządkuj wszystko": every fix that needs no decision, after one confirmation.</summary>
    [RelayCommand]
    private async Task FixAllAsync()
    {
        var fixable = Findings.Where(row => row.Finding.CanFixAutomatically).ToList();
        if (fixable.Count == 0)
        {
            return;
        }

        var steps = string.Join("\n", fixable.Select(row => "• " + row.FixDescription));
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Overview_FixAllTitle,
            Strings.FormatOverview_FixAllMessage(steps),
            Strings.Overview_FixAll,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        var fixedCount = 0;
        foreach (var row in fixable)
        {
            if (await ApplyFixAsync(row.Finding))
            {
                fixedCount++;
            }
        }

        _notifier.Success(Strings.FormatOverview_FixedCount(fixedCount));
        await CheckAsync();
    }

    /// <summary>The red button of a row: kill, free the port, stop the terminal or remove the project.</summary>
    [RelayCommand]
    private async Task FixAsync(FindingRow row)
    {
        if (row.Finding.Kind == FindingKind.MissingFolder)
        {
            var project = row.Finding.Project!;
            var confirmed = await _dialogs.ConfirmAsync(
                Strings.Projects_RemoveTitle,
                Strings.FormatProjects_RemoveMessage(project.Name),
                Strings.Projects_RemoveButton,
                isDestructive: true);

            if (confirmed)
            {
                await _notifier.TryAsync(() => _repository.DeleteAsync(project.Id));
            }
        }
        else if (await ConfirmKillAsync(row))
        {
            await ApplyFixAsync(row.Finding);
        }

        await CheckAsync();
    }

    /// <summary>The grey button of a row: skip, choose the moved folder, or show the terminal.</summary>
    [RelayCommand]
    private async Task SecondaryAsync(FindingRow row)
    {
        var finding = row.Finding;
        switch (finding.Kind)
        {
            case FindingKind.ForeignPort:
            case FindingKind.ProjectPortTaken:
            case FindingKind.HighMemory:
                _skippedProcesses.Add(finding.ProcessId!.Value);
                break;

            case FindingKind.MissingFolder:
                var project = finding.Project!;
                if (_dialogs.PickFolder(Strings.FormatOverview_PickFolderTitle(project.Name)) is { } folder)
                {
                    project.Path = folder;
                    await _notifier.TryAsync(() => _repository.UpdateAsync(project));
                }

                break;

            case FindingKind.ForgottenTerminal:
                if (_terminals.Find(finding.TerminalId!.Value) is { } session)
                {
                    _terminals.SelectedSession = session;
                    _notifier.Success(Strings.Overview_TerminalShown);
                }

                return;
        }

        await CheckAsync();
    }

    /// <summary>"Stop" next to a running project: ends what listens on its ports and its terminal tabs.</summary>
    [RelayCommand]
    private async Task StopProjectAsync(RunningProjectRow row)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.FormatOverview_StopProjectTitle(row.Project.Name),
            Strings.FormatOverview_StopProjectMessage(row.PortsText),
            Strings.Terminal_Stop,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        foreach (var session in _terminals.Sessions.Where(session => session.Project.Id == row.Project.Id && session.IsRunning))
        {
            session.Stop();
        }

        foreach (var processId in row.ProcessIds)
        {
            await KillAsync(processId);
        }

        await Task.Delay(500); // give the processes a moment to let go of their ports
        await CheckAsync();
    }

    private async Task<bool> ConfirmKillAsync(FindingRow row)
    {
        if (row.Finding.Kind is FindingKind.ForgottenTerminal or FindingKind.HighMemory)
        {
            return true; // the tab stays with its output / the program keeps running: nothing is lost
        }

        return await _dialogs.ConfirmAsync(
            Strings.Common_KillProcessTitle,
            row.FixDescription,
            Strings.Common_Kill,
            isDestructive: true);
    }

    private async Task<bool> ApplyFixAsync(HealthFinding finding)
    {
        switch (finding.Kind)
        {
            case FindingKind.ForgottenTerminal:
                _terminals.Find(finding.TerminalId!.Value)?.Stop();
                return true;

            case FindingKind.ForeignPort:
            case FindingKind.ProjectPortTaken:
                return await KillAsync(finding.ProcessId!.Value);

            case FindingKind.HighMemory:
                var processIds = finding.App!.ProcessIds;
                return await Task.Run(() => ProcessControl.ForAll(processIds, ProcessControl.TrimMemory)) > 0;

            default:
                return false;
        }
    }

    private async Task<bool> KillAsync(int processId)
    {
        try
        {
            var result = await _machines.Current.KillProcessAsync(processId);
            if (!result.Succeeded)
            {
                _notifier.Error(Describe.KillResult(result));
            }

            return result.Succeeded;
        }
        catch (Exception ex)
        {
            _notifier.Error(Describe.Error(ex));
            return false;
        }
    }

    /// <summary>The minute timer: only the count on the menu tile changes, errors stay silent.</summary>
    private async Task CheckQuietlyAsync()
    {
        try
        {
            await RunCheckAsync();
        }
        catch (Exception)
        {
            // e.g. a remote computer went away; the next tick tries again
        }
    }

    private async Task RunCheckAsync()
    {
        if (_isChecking)
        {
            return;
        }

        _isChecking = true;
        try
        {
            var machine = _machines.Current;
            var projects = machine.Supports(MachineCapabilities.Projects) ? await machine.GetProjectsAsync() : [];
            _ports = await machine.GetPortsAsync();

            // Built-in terminals only run on this computer.
            var terminals = machine is LocalMachine ? _terminals.RunningTerminals() : [];

            // Memory use is read on this computer only (see MachineCapabilities.Resources).
            var (apps, totalMemory) = machine is LocalMachine
                ? await Task.Run(() => (ResourceMonitor.Group(ProcessSampler.TakeAll(), new Dictionary<int, double>()), SystemMemory.Read().TotalBytes))
                : ([], 0);
            var report = HealthCheck.Run(projects, _ports, terminals, DateTime.UtcNow, _skippedProcesses, apps, totalMemory);

            Show(report, projects, machine.DisplayName);
        }
        finally
        {
            _isChecking = false;
        }
    }

    private void Show(HealthReport report, IReadOnlyList<Project> projects, string machineName)
    {
        Findings = report.Findings.Select(finding => new FindingRow(finding)).ToList();
        Running = report.RunningProjectIds
            .Select(id => projects.First(project => project.Id == id))
            .Select(project => RunningProjectRow.From(project, _ports))
            .ToList();

        RunningCount = Running.Count;
        WarningCount = report.WarningCount;
        ProblemCount = report.ProblemCount;
        Badge = report.Findings.Count;

        Verdict = report.Findings.Count == 0 ? Strings.Overview_AllClear : Strings.FormatOverview_ToTidy(report.Findings.Count);
        VerdictHint = report.Findings.Count == 0 ? Strings.Overview_AllClearHint : Strings.Overview_ToTidyHint;
        CheckedAt = Strings.FormatOverview_CheckedAt(DateTime.Now.ToString("HH:mm"), machineName);

        UpdateRing();
        OnPropertyChanged(nameof(HasFindings));
        OnPropertyChanged(nameof(CanFixAll));
    }

    /// <summary>Running projects, warnings and problems share the ring in proportion; a tidy computer gets a full green ring.</summary>
    private void UpdateRing()
    {
        var total = RunningCount + WarningCount + ProblemCount;
        if (WarningCount + ProblemCount == 0)
        {
            (GreenSegment, AmberSegment, RedSegment) = (RingSegment.Full, RingSegment.Empty, RingSegment.Empty);
            return;
        }

        const double gap = 0.35;
        var green = RingLength * RunningCount / total;
        var amber = RingLength * WarningCount / total;
        var red = RingLength * ProblemCount / total;

        GreenSegment = RingSegment.Create(green, 0, gap);
        AmberSegment = RingSegment.Create(amber, green, gap);
        RedSegment = RingSegment.Create(red, green + amber, gap);
    }
}

/// <summary>One coloured arc of the ring: an ellipse stroke dashed to the right length and turned to its start.</summary>
public sealed record RingSegment(DoubleCollection DashArray, double DashOffset, bool IsVisible)
{
    private const double RingLength = 30.52;

    public static RingSegment Full { get; } = new([RingLength, 0], 0, true);

    public static RingSegment Empty { get; } = new([0, RingLength], 0, false);

    public static RingSegment Create(double length, double start, double gap)
    {
        if (length <= 0)
        {
            return Empty;
        }

        var visible = Math.Max(0.1, length - gap);
        return new([visible, RingLength - visible], -start, true);
    }
}

/// <summary>A finding with its texts and button labels ready for the list.</summary>
public sealed class FindingRow(HealthFinding finding)
{
    public HealthFinding Finding { get; } = finding;

    public bool IsProblem => Finding.IsProblem;

    private string PortsText => string.Join(", ", Finding.Ports ?? []);

    public string Title => Finding.Kind switch
    {
        FindingKind.ForeignPort => Strings.FormatOverview_ForeignPortTitle(PortsText, Finding.ProcessName),
        FindingKind.ProjectPortTaken => Strings.FormatOverview_PortTakenTitle(PortsText, Finding.Project!.Name, Finding.ProcessName),
        FindingKind.MissingFolder => Strings.FormatOverview_MissingFolderTitle(Finding.Project!.Name),
        FindingKind.HighMemory => Strings.FormatOverview_HighMemoryTitle(Finding.ProcessName, Describe.Bytes(Finding.App!.MemoryBytes)),
        _ => Strings.FormatOverview_ForgottenTitle(Finding.TerminalTitle, Describe.Duration(Finding.Idle ?? TimeSpan.Zero)),
    };

    public string Detail => Finding.Kind switch
    {
        FindingKind.ForeignPort => Strings.FormatOverview_ForeignPortDetail(Finding.ProcessId),
        FindingKind.ProjectPortTaken => Strings.FormatOverview_PortTakenDetail(Finding.ProcessId, Finding.Project!.Name),
        FindingKind.MissingFolder => Finding.Project!.Path,
        FindingKind.HighMemory => Strings.FormatOverview_HighMemoryDetail(Finding.App!.ProcessIds.Count),
        _ => Finding.Project?.Name ?? "",
    };

    public string SecondaryText => Finding.Kind switch
    {
        FindingKind.MissingFolder => Strings.Overview_PickFolder,
        FindingKind.ForgottenTerminal => Strings.Overview_ShowTerminal,
        _ => Strings.Overview_Skip,
    };

    public string FixText => Finding.Kind switch
    {
        FindingKind.ForeignPort => Strings.Overview_KillProcess,
        FindingKind.ProjectPortTaken => Strings.Overview_FreePort,
        FindingKind.MissingFolder => Strings.Projects_Remove,
        FindingKind.HighMemory => Strings.Resources_Trim,
        _ => Strings.Terminal_Stop,
    };

    /// <summary>One line of the "Uporządkuj wszystko" confirmation, also used when fixing one row.</summary>
    public string FixDescription => Finding.Kind switch
    {
        FindingKind.ForgottenTerminal => Strings.FormatOverview_FixLineTerminal(Finding.TerminalTitle),
        FindingKind.HighMemory => Strings.FormatOverview_FixLineTrim(Finding.ProcessName),
        _ => Strings.FormatOverview_FixLineKill(Finding.ProcessName, Finding.ProcessId, PortsText),
    };
}

/// <summary>A project that listens on ports right now.</summary>
public sealed record RunningProjectRow(Project Project, string PortsText, IReadOnlyList<int> ProcessIds)
{
    public static RunningProjectRow From(Project project, IReadOnlyList<PortEntry> ports)
    {
        var own = ports.Where(port => port.ProjectId == project.Id && port.IsListening && port.Protocol == PortProtocol.Tcp).ToList();
        return new RunningProjectRow(
            project,
            string.Join(" · ", own.Select(port => port.LocalPort).Distinct().Order()),
            own.Select(port => port.ProcessId).Distinct().ToList());
    }
}
