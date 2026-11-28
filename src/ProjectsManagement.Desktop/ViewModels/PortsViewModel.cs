using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;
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
    public partial IReadOnlyList<PortEntry> VisiblePorts { get; set; } = [];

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
            _allPorts = await _machines.Current.GetPortsAsync();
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
    private async Task KillProcessAsync(PortEntry port)
    {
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
    private void OpenInBrowser(PortEntry port) =>
        _notifier.Try(() => ShellLauncher.OpenUrl($"http://{_machines.Current.HostAddress}:{port.LocalPort}"));

    private void ApplyFilter()
    {
        var search = SearchText.Trim();

        VisiblePorts = _allPorts
            .Where(port => !ListeningOnly || port.IsListening)
            .Where(port => search.Length == 0
                || port.LocalPort.ToString().StartsWith(search, StringComparison.Ordinal)
                || port.ProcessId.ToString() == search
                || port.ProcessName.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Summary = Strings.FormatPorts_Summary(VisiblePorts.Count, _allPorts.Count);
    }
}
