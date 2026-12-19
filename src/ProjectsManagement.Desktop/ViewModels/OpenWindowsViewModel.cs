using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class OpenWindowsViewModel(
    MachineContext machines,
    WindowNameStore windowNames,
    WindowNameRuleStore nameRules,
    DialogService dialogs,
    Notifier notifier) : PageViewModel
{
    private List<WindowNameRule> _rules = [];
    private IReadOnlyList<WindowEntry> _allWindows = [];
    private IReadOnlyDictionary<(long Handle, int ProcessId), string> _names = new Dictionary<(long, int), string>();
    private IReadOnlyList<VirtualDesktopInfo> _desktops = [];
    private ProjectLookup _projects = ProjectLookup.Empty;

    public override string Title => Strings.Page_Windows;

    public override SymbolRegular Icon => SymbolRegular.WindowApps24;

    public override MachineCapabilities RequiredCapability => MachineCapabilities.Windows;

    private IMachine Machine => machines.Current;

    [ObservableProperty]
    public partial bool AreDesktopsSupported { get; set; }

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RulesButtonText))]
    public partial int RuleCount { get; set; }

    public string RulesButtonText => Strings.FormatWindows_Rules(RuleCount);

    public override Task OnActivatedAsync() => RefreshAsync();

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedDesktopFilterChanged(DesktopOption value) => ApplyFilter();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            AreDesktopsSupported = Machine.Supports(MachineCapabilities.VirtualDesktops);
            _allWindows = await Machine.GetWindowsAsync();
            _desktops = AreDesktopsSupported ? await Machine.GetDesktopsAsync() : [];
            _projects = await ProjectLookup.LoadAsync(Machine);
            _names = await windowNames.LoadForWindowsAsync(
                MachineContext.KeyOf(Machine),
                _allWindows.Select(window => (window.Handle, window.ProcessId)),
                DateTime.UtcNow);
            _rules = await nameRules.GetAllAsync();
            RuleCount = _rules.Count;

            RefreshDesktopOptions();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            notifier.Error(Strings.FormatWindows_ListError(Describe.Error(ex)));
        }
    }

    /// <summary>Brings the window to the front, switching to its desktop first when needed.</summary>
    [RelayCommand]
    private async Task FocusAsync(OpenWindowRow row)
    {
        if (row.IsOnOtherDesktop && row.Window.DesktopId is { } desktopId)
        {
            await Machine.SwitchToDesktopAsync(desktopId);
        }

        if (!await Machine.FocusWindowAsync(row.Window.Handle))
        {
            notifier.Error(Strings.Windows_Gone);
        }
    }

    [RelayCommand]
    private async Task GoToDesktopAsync(OpenWindowRow row)
    {
        if (row.Window.DesktopId is { } desktopId)
        {
            await Machine.SwitchToDesktopAsync(desktopId);
            await RefreshAsync();
        }
    }

    /// <summary>
    /// Names the window, shown only in this app: either this window alone, or every window
    /// matching a rule (program + text in the title), which also works after the program restarts.
    /// </summary>
    [RelayCommand]
    private async Task RenameAsync(OpenWindowRow row)
    {
        var editor = new WindowNameEditorViewModel(row.Window, row.OwnName, row.HasOwnName ? null : row.NameRule);
        if (!dialogs.EditWindowName(editor))
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            var machineKey = MachineContext.KeyOf(Machine);
            if (editor.IsRule)
            {
                await nameRules.SaveAsync(editor.ToRule());

                // The window's own name would hide the rule's, so it goes.
                await windowNames.SetAsync(machineKey, row.Window.Handle, row.Window.ProcessId, null, DateTime.UtcNow);
            }
            else
            {
                await windowNames.SetAsync(machineKey, row.Window.Handle, row.Window.ProcessId, editor.Name, DateTime.UtcNow);
            }

            await RefreshAsync();
        });
    }

    [RelayCommand]
    private async Task ManageRulesAsync()
    {
        var rules = new WindowNameRulesViewModel(nameRules, dialogs, notifier);
        await rules.LoadAsync();
        dialogs.ShowWindowNameRules(rules);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task MinimizeAsync(OpenWindowRow row)
    {
        await Machine.MinimizeWindowAsync(row.Window.Handle);
        await RefreshAsync();
    }

    /// <summary>Polite close: the app gets a chance to ask about unsaved changes.</summary>
    [RelayCommand]
    private async Task CloseWindowAsync(OpenWindowRow row)
    {
        if (!await Machine.CloseWindowAsync(row.Window.Handle))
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

        var result = await Machine.KillProcessAsync(window.ProcessId);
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

    // Called by a row when the user picks another desktop in its dropdown.
    // async void is fine here: it is an event-style callback and every await is guarded.
    private async void MoveToDesktop(OpenWindowRow row, DesktopOption desktop)
    {
        if (desktop.Id is not { } desktopId)
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            if (await Machine.MoveWindowToDesktopAsync(row.Window.Handle, desktopId))
            {
                notifier.Success(Strings.FormatWindows_MovedTo(row.DisplayName, desktop.Label));
            }
            else
            {
                notifier.Error(Strings.Windows_MoveFailed);
            }

            await RefreshAsync();
        });
    }

    private void RefreshDesktopOptions()
    {
        var desktops = _desktops.Select(DesktopOption.From).ToList();
        Desktops = desktops;

        // Keep the chosen filter when its desktop still exists.
        var previousFilter = SelectedDesktopFilter;
        DesktopFilters = [DesktopOption.AllDesktops, .. desktops];
        SelectedDesktopFilter = DesktopFilters.FirstOrDefault(option => option.Id == previousFilter.Id) ?? DesktopOption.AllDesktops;
    }

    private void ApplyFilter()
    {
        var search = SearchText.Trim();
        var currentDesktopId = _desktops.FirstOrDefault(desktop => desktop.IsCurrent)?.Id;
        var filterId = SelectedDesktopFilter.Id;

        VisibleWindows = _allWindows
            .Where(window => filterId is null || window.IsPinnedToAllDesktops || window.DesktopId == filterId)
            .Select(window => new OpenWindowRow(
                window,
                _names.GetValueOrDefault((window.Handle, window.ProcessId)),
                WindowNaming.FindRule(_rules, window.ProcessName, window.Title),
                _projects.Find(window.ProjectId),
                Desktops.FirstOrDefault(desktop => desktop.Id == window.DesktopId),
                isOnOtherDesktop: window.DesktopId is not null && window.DesktopId != currentDesktopId,
                MoveToDesktop))
            .Where(row => search.Length == 0
                || (row.Name?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
                || row.Window.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || row.Window.ProcessName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || ProjectLookup.Matches(row.Project, search))
            .OrderBy(row => row.Project is null) // your own projects first; stable, so the rest keeps its order
            .ToList();

        Summary = Strings.FormatWindows_Summary(VisibleWindows.Count, _allWindows.Count);
    }
}
