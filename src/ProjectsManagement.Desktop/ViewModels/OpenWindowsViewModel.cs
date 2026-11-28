using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class OpenWindowsViewModel(DialogService dialogs, Notifier notifier) : PageViewModel
{
    private IReadOnlyList<WindowEntry> _allWindows = [];

    public override string Title => Strings.Page_Windows;

    public override SymbolRegular Icon => SymbolRegular.WindowApps24;

    [ObservableProperty]
    public partial IReadOnlyList<WindowEntry> VisibleWindows { get; set; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    public override Task OnActivatedAsync() => RefreshAsync();

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            _allWindows = await Task.Run(WindowManager.GetWindows);
            ApplyFilter();
        }
        catch (Exception ex)
        {
            notifier.Error(Strings.FormatWindows_ListError(ex.Message));
        }
    }

    [RelayCommand]
    private void Focus(WindowEntry window)
    {
        if (!WindowManager.Focus(window.Handle))
        {
            notifier.Error(Strings.Windows_Gone);
        }
    }

    [RelayCommand]
    private async Task MinimizeAsync(WindowEntry window)
    {
        WindowManager.Minimize(window.Handle);
        await RefreshAsync();
    }

    /// <summary>Polite close: the app gets a chance to ask about unsaved changes.</summary>
    [RelayCommand]
    private async Task CloseWindowAsync(WindowEntry window)
    {
        if (!WindowManager.RequestClose(window.Handle))
        {
            notifier.Error(Strings.Windows_Gone);
        }

        // Give the application a moment to actually close before refreshing the list.
        await Task.Delay(500);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task KillProcessAsync(WindowEntry window)
    {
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

    private void ApplyFilter()
    {
        var search = SearchText.Trim();

        VisibleWindows = _allWindows
            .Where(window => search.Length == 0
                || window.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || window.ProcessName.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Summary = Strings.FormatWindows_Summary(VisibleWindows.Count, _allWindows.Count);
    }
}
