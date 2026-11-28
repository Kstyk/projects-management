using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class PortsViewModel : PageViewModel
{
    private readonly DialogService _dialogs;
    private readonly Notifier _notifier;
    private readonly MachineContext _machines;
    private readonly DispatcherTimer _autoRefreshTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private IReadOnlyList<PortEntry> _allPorts = [];
    private Dictionary<int, Project> _projectsById = [];
    private bool _isRefreshing;

    public PortsViewModel(MachineContext machines, DialogService dialogs, Notifier notifier)
    {
        _dialogs = dialogs;
        _notifier = notifier;
        _machines = machines;
        _autoRefreshTimer.Tick += async (_, _) => await RefreshAsync();
    }

    public override string Title => Strings.Page_Ports;

    public override SymbolRegular Icon => SymbolRegular.PlugConnected24;

    public override MachineCapabilities RequiredCapability => MachineCapabilities.Ports;

    [ObservableProperty]
    public partial IReadOnlyList<PortRow> VisiblePorts { get; set; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    /// <summary>Hides established connections, which are rarely what you are looking for.</summary>
    [ObservableProperty]
    public partial bool ListeningOnly { get; set; } = true;

    [ObservableProperty]
    public partial bool AutoRefresh { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    public override Task OnActivatedAsync()
    {
        _autoRefreshTimer.IsEnabled = AutoRefresh;
        return RefreshAsync();
    }

    public override void OnDeactivated() => _autoRefreshTimer.Stop();

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnListeningOnlyChanged(bool value) => ApplyFilter();

    partial void OnAutoRefreshChanged(bool value) => _autoRefreshTimer.IsEnabled = value;

    [RelayCommand]
    private async Task RefreshAsync()
    {
        // The timer may tick while a slow scan is still running; skip instead of piling up.
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            var machine = _machines.Current;
            _allPorts = await machine.GetPortsAsync();
            _projectsById = machine.Supports(MachineCapabilities.Projects)
                ? (await machine.GetProjectsAsync()).ToDictionary(project => project.Id)
                : [];
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _notifier.Error(Strings.FormatPorts_ReadError(ex.Message));
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task KillProcessAsync(PortRow row)
    {
        var port = row.Port;
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Common_KillProcessTitle,
            Strings.FormatPorts_KillMessage(port.ProcessName, port.ProcessId, port.LocalPort),
            Strings.Common_Kill,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        var result = await _machines.Current.KillProcessAsync(port.ProcessId);
        if (result.Succeeded)
        {
            _notifier.Success(Describe.KillResult(result));
        }
        else
        {
            _notifier.Error(Describe.KillResult(result));
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private void OpenInBrowser(PortRow row) =>
        _notifier.Try(() => ShellLauncher.OpenUrl($"http://{_machines.Current.HostAddress}:{row.Port.LocalPort}"));

    private void ApplyFilter()
    {
        var search = SearchText.Trim();

        VisiblePorts = _allPorts
            .Where(port => !ListeningOnly || port.IsListening)
            .Select(port => new PortRow(port, port.ProjectId is { } id ? _projectsById.GetValueOrDefault(id) : null))
            .Where(row => search.Length == 0
                || row.Port.LocalPort.ToString().StartsWith(search, StringComparison.Ordinal)
                || row.Port.ProcessId.ToString() == search
                || row.Port.ProcessName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (row.Project is { } project
                    && (project.LineCode.Equals(search, StringComparison.OrdinalIgnoreCase)
                        || project.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))))
            .OrderBy(row => row.Project is null) // your own projects first; stable, so ports stay in order
            .ToList();

        Summary = Strings.FormatPorts_Summary(VisiblePorts.Count, _allPorts.Count);
    }
}

/// <summary>A port with the project its process belongs to (if any), for the table.</summary>
public sealed record PortRow(PortEntry Port, Project? Project);
