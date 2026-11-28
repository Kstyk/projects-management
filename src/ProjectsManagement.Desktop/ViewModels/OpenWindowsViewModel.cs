using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class OpenWindowsViewModel(VirtualDesktopService virtualDesktops, DialogService dialogs, Notifier notifier) : PageViewModel
{
    private IReadOnlyList<WindowEntry> _allWindows = [];

    public override string Title => Strings.Page_Windows;

    public override SymbolRegular Icon => SymbolRegular.WindowApps24;

    public bool AreDesktopsSupported => virtualDesktops.IsSupported;

    [ObservableProperty]
    public partial IReadOnlyList<OpenWindowRow> VisibleWindows { get; set; } = [];

    /// <summary>Real desktops, used by the per-row "move to" dropdown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DesktopOption> Desktops { get; set; } = [];

    /// <summary>"All desktops" followed by the real ones, used by the filter.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DesktopOption> DesktopFilters { get; set; } = [DesktopOption.AllDesktops];

    [ObservableProperty]
    public partial DesktopOption SelectedDesktopFilter { get; set; } = DesktopOption.AllDesktops;

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    public override Task OnActivatedAsync() => RefreshAsync();

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedDesktopFilterChanged(DesktopOption value) => ApplyFilter();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            var windows = await Task.Run(WindowManager.GetWindows);

            // Back on the UI thread: the virtual desktop API only works on an STA thread.
            _allWindows = virtualDesktops.AttachDesktops(windows);
            RefreshDesktops();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            notifier.Error(Strings.FormatWindows_ListError(ex.Message));
        }
    }

    /// <summary>Brings the window to the front, switching to its desktop first when needed.</summary>
    [RelayCommand]
    private void Focus(OpenWindowRow row)
    {
        if (row.IsOnOtherDesktop && row.Window.DesktopId is { } desktopId)
        {
            virtualDesktops.SwitchTo(desktopId);
        }

        if (!WindowManager.Focus(row.Window.Handle))
        {
            notifier.Error(Strings.Windows_Gone);
        }
    }

    [RelayCommand]
    private async Task GoToDesktopAsync(OpenWindowRow row)
    {
        if (row.Window.DesktopId is { } desktopId)
        {
            virtualDesktops.SwitchTo(desktopId);
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task MinimizeAsync(OpenWindowRow row)
    {
        WindowManager.Minimize(row.Window.Handle);
        await RefreshAsync();
    }

    /// <summary>Polite close: the app gets a chance to ask about unsaved changes.</summary>
    [RelayCommand]
    private async Task CloseWindowAsync(OpenWindowRow row)
    {
        if (!WindowManager.RequestClose(row.Window.Handle))
        {
            notifier.Error(Strings.Windows_Gone);
        }

        // Give the application a moment to actually close before refreshing the list.
        await Task.Delay(500);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task KillProcessAsync(OpenWindowRow row)
    {
        var window = row.Window;
        var confirmed = await dialogs.ConfirmAsync(
            Strings.Common_KillProcessTitle,
            Strings.FormatWindows_KillMessage(window.ProcessName, window.ProcessId),
            Strings.Common_Kill,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        var result = await Task.Run(() => ProcessKiller.Kill(window.ProcessId));
        if (result.Succeeded)
        {
            notifier.Success(Describe.KillResult(result));
        }
        else
        {
            notifier.Error(Describe.KillResult(result));
        }

        await RefreshAsync();
    }

    private async void MoveToDesktop(OpenWindowRow row, DesktopOption desktop)
    {
        if (desktop.Id is not { } desktopId)
        {
            return;
        }

        if (virtualDesktops.MoveWindow(row.Window.Handle, desktopId))
        {
            notifier.Success(Strings.FormatWindows_MovedTo(row.Window.Title, desktop.Label));
        }
        else
        {
            notifier.Error(Strings.Windows_MoveFailed);
        }

        await RefreshAsync();
    }

    private void RefreshDesktops()
    {
        var desktops = virtualDesktops.GetDesktops().Select(DesktopOption.From).ToList();
        Desktops = desktops;

        // Keep the chosen filter when its desktop still exists.
        var previousFilter = SelectedDesktopFilter;
        DesktopFilters = [DesktopOption.AllDesktops, .. desktops];
        SelectedDesktopFilter = DesktopFilters.FirstOrDefault(option => option.Id == previousFilter.Id) ?? DesktopOption.AllDesktops;
    }

    private void ApplyFilter()
    {
        var search = SearchText.Trim();
        var currentDesktopId = virtualDesktops.GetDesktops().FirstOrDefault(desktop => desktop.IsCurrent)?.Id;
        var filterId = SelectedDesktopFilter.Id;

        VisibleWindows = _allWindows
            .Where(window => filterId is null || window.IsPinnedToAllDesktops || window.DesktopId == filterId)
            .Where(window => search.Length == 0
                || window.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || window.ProcessName.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(window => new OpenWindowRow(
                window,
                Desktops.FirstOrDefault(desktop => desktop.Id == window.DesktopId),
                isOnOtherDesktop: window.DesktopId is not null && window.DesktopId != currentDesktopId,
                MoveToDesktop))
            .ToList();

        Summary = Strings.FormatWindows_Summary(VisibleWindows.Count, _allWindows.Count);
    }
}
