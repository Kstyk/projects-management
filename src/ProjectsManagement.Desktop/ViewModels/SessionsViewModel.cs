using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Who is logged in (console, Remote Desktop) and what runs in each session.</summary>
public partial class SessionsViewModel(MachineContext machines, DialogService dialogs, Notifier notifier) : PageViewModel
{
    private IReadOnlyList<SessionProcess> _allProcesses = [];
    private ProjectLookup _projects = ProjectLookup.Empty;

    public override string Title => Strings.Page_Sessions;

    public override SymbolRegular Icon => SymbolRegular.People24;

    public override MachineCapabilities RequiredCapability => MachineCapabilities.Sessions;

    private IMachine Machine => machines.Current;

    [ObservableProperty]
    public partial IReadOnlyList<SessionRow> Sessions { get; set; } = [];

    [ObservableProperty]
    public partial SessionRow? SelectedSession { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<SessionProcessRow> VisibleProcesses { get; set; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial string ProcessSummary { get; set; } = "";

    /// <summary>Without administrator rights Windows only lists your own processes.</summary>
    public bool ShowAdministratorHint => Machine is LocalMachine && !Elevation.IsAdministrator;

    public override Task OnActivatedAsync()
    {
        OnPropertyChanged(nameof(ShowAdministratorHint));
        return RefreshAsync();
    }

    partial void OnSelectedSessionChanged(SessionRow? value) => ApplyFilter();

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await notifier.TryAsync(async () =>
        {
            var selectedId = SelectedSession?.Session.SessionId;

            var sessions = await Machine.GetSessionsAsync();
            _allProcesses = await Machine.GetSessionProcessesAsync();
            _projects = await ProjectLookup.LoadAsync(Machine);

            // Sessions with a user first: those are the ones you act on.
            Sessions = sessions
                .OrderByDescending(session => session.HasUser)
                .ThenBy(session => session.SessionId)
                .Select(session => new SessionRow(session, _allProcesses.Count(p => p.SessionId == session.SessionId)))
                .ToList();

            SelectedSession = Sessions.FirstOrDefault(row => row.Session.SessionId == selectedId)
                ?? Sessions.FirstOrDefault(row => row.Session.HasUser)
                ?? Sessions.FirstOrDefault();
        });
    }

    [RelayCommand]
    private async Task SendMessageAsync(SessionRow row)
    {
        var message = dialogs.PromptText(Strings.Sessions_MessageTitle, Strings.FormatSessions_MessageLabel(row.UserLabel), Strings.Sessions_Send);
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            await Machine.SendSessionMessageAsync(row.Session.SessionId, AppInfo.Name, message.Trim());
            notifier.Success(Strings.Sessions_MessageSent);
        });
    }

    [RelayCommand]
    private async Task DisconnectAsync(SessionRow row)
    {
        var confirmed = await dialogs.ConfirmAsync(
            Strings.Sessions_Disconnect,
            Strings.FormatSessions_DisconnectMessage(row.UserLabel),
            Strings.Sessions_Disconnect);

        if (confirmed)
        {
            await notifier.TryAsync(async () =>
            {
                await Machine.DisconnectSessionAsync(row.Session.SessionId);
                await RefreshAsync();
            });
        }
    }

    [RelayCommand]
    private async Task LogOffAsync(SessionRow row)
    {
        var confirmed = await dialogs.ConfirmAsync(
            Strings.Sessions_LogOff,
            Strings.FormatSessions_LogOffMessage(row.UserLabel),
            Strings.Sessions_LogOff,
            isDestructive: true);

        if (confirmed)
        {
            await notifier.TryAsync(async () =>
            {
                await Machine.LogOffSessionAsync(row.Session.SessionId);
                await RefreshAsync();
            });
        }
    }

    [RelayCommand]
    private async Task KillProcessAsync(SessionProcessRow row)
    {
        var process = row.Process;
        var confirmed = await dialogs.ConfirmAsync(
            Strings.Common_KillProcessTitle,
            Strings.FormatWindows_KillMessage(process.Name, process.ProcessId),
            Strings.Common_Kill,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            var result = await Machine.KillProcessAsync(process.ProcessId);
            if (result.Succeeded)
            {
                notifier.Success(Describe.KillResult(result));
            }
            else
            {
                notifier.Error(Describe.KillResult(result));
            }

            await RefreshAsync();
        });
    }

    private void ApplyFilter()
    {
        var search = SearchText.Trim();
        var sessionProcesses = _allProcesses.Where(p => p.SessionId == SelectedSession?.Session.SessionId).ToList();

        VisibleProcesses = sessionProcesses
            .Select(p => new SessionProcessRow(p, _projects.Find(p.ProjectId)))
            .Where(row => search.Length == 0
                || row.Process.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || row.Process.ProcessId.ToString(CultureInfo.InvariantCulture) == search
                || ProjectLookup.Matches(row.Project, search))
            .OrderBy(row => row.Project is null) // your own projects first; stable, so the rest keeps its order
            .ToList();

        ProcessSummary = Strings.FormatSessions_ProcessSummary(VisibleProcesses.Count, sessionProcesses.Count);
    }
}

/// <summary>A process of a session with the project it belongs to (if any), for the table.</summary>
public sealed record SessionProcessRow(SessionProcess Process, Project? Project);

/// <summary>A session with its texts ready for display.</summary>
public sealed record SessionRow(SessionEntry Session, int ProcessCount)
{
    public string UserLabel => Session.FullUserName ?? Strings.Sessions_NoUser;

    public string Details
    {
        get
        {
            var parts = new List<string> { Session.Name, Describe.SessionState(Session.State) };

            if (Session.ClientName is { } client)
            {
                parts.Add(Strings.FormatSessions_From(client));
            }

            if (Session.LogonTimeUtc is { } logon)
            {
                parts.Add(Strings.FormatSessions_LoggedOn(logon.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)));
            }

            if (Session.IdleTime is { } idle && idle >= TimeSpan.FromMinutes(1))
            {
                parts.Add(Strings.FormatSessions_Idle(Describe.Duration(idle)));
            }

            return string.Join("  ·  ", parts);
        }
    }

    public bool CanAct => Session.HasUser;
}
