using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Velopack;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly UpdateService _updates;
    private readonly SettingsStore _settings;
    private readonly Notifier _notifier;
    private readonly MachineContext _machines;
    private readonly IReadOnlyList<PageViewModel> _allPages;
    private UpdateInfo? _availableUpdate;

    public MainViewModel(
        OverviewViewModel overview,
        ProjectsViewModel projects,
        PortsViewModel ports,
        OpenWindowsViewModel openWindows,
        ResourcesViewModel resources,
        SessionsViewModel sessions,
        MachinesViewModel machinesPage,
        SettingsViewModel settings,
        MachineContext machines,
        UpdateService updates,
        SettingsStore settingsStore,
        Notifier notifier)
    {
        _updates = updates;
        _settings = settingsStore;
        _notifier = notifier;
        _machines = machines;

        _allPages = [overview, projects, ports, openWindows, resources, sessions, machinesPage, settings];
        Pages = [.. _allPages];

        // Like a cleaner's health check: the app opens on what needs attention.
        CurrentPage = overview;
        SelectedMachine = machines.Current;
        machines.Machines.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRemoteMachines));

        _machines.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MachineContext.Current))
            {
                OnMachineChanged();
            }
        };
    }

    /// <summary>Machines in the switcher above the side menu.</summary>
    public ObservableCollection<IMachine> Machines => _machines.Machines;

    /// <summary>The switcher is only shown once another computer has been added.</summary>
    public bool HasRemoteMachines => _machines.Machines.Count > 1;

    /// <summary>Machine picked in the switcher; becomes current once it answers.</summary>
    [ObservableProperty]
    public partial IMachine SelectedMachine { get; set; }

    /// <summary>Pages in the side menu: only those the selected machine supports.</summary>
    public ObservableCollection<PageViewModel> Pages { get; }

    [ObservableProperty]
    public partial PageViewModel CurrentPage { get; set; }

    [ObservableProperty]
    public partial string? UpdateMessage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool IsInstallingUpdate { get; set; }

    public bool IsUpdateAvailable => UpdateMessage is not null;

    public string WindowTitle => Elevation.IsAdministrator ? Strings.FormatApp_AdministratorTitle(AppInfo.Name) : AppInfo.Name;

    /// <summary>Called once, after the main window is shown.</summary>
    public async Task InitializeAsync()
    {
        await CurrentPage.OnActivatedAsync();

        if (_settings.Current.CheckForUpdatesOnStartup)
        {
            await CheckForUpdateQuietlyAsync();
        }
    }

    partial void OnCurrentPageChanged(PageViewModel oldValue, PageViewModel newValue)
    {
        // The first assignment happens in the constructor; InitializeAsync activates that page.
        if (oldValue is null)
        {
            return;
        }

        oldValue.OnDeactivated();
        _ = newValue.OnActivatedAsync();
    }

    partial void OnUpdateMessageChanged(string? value) => OnPropertyChanged(nameof(IsUpdateAvailable));

    /// <summary>
    /// Shows only the pages the new machine supports and refreshes the visible page,
    /// which now reads from the new machine.
    /// </summary>
    partial void OnSelectedMachineChanged(IMachine value)
    {
        if (value is not null && value != _machines.Current)
        {
            _ = SwitchMachineAsync(value);
        }
    }

    private async Task SwitchMachineAsync(IMachine machine)
    {
        try
        {
            await _machines.SelectAsync(machine);
        }
        catch (Exception ex)
        {
            _notifier.Error(Describe.Error(ex));
            SelectedMachine = _machines.Current; // put the switcher back
        }
    }

    private void OnMachineChanged()
    {
        var machine = _machines.Current;
        SelectedMachine = machine;
        var supported = _allPages.Where(page => machine.Supports(page.RequiredCapability)).ToList();

        // Move away from a page that is about to disappear before removing it from the menu.
        if (!supported.Contains(CurrentPage))
        {
            CurrentPage = supported[0];
        }
        else
        {
            _ = CurrentPage.OnActivatedAsync();
        }

        // Update the menu item by item: clearing it would make the menu deselect the current page.
        foreach (var page in _allPages)
        {
            if (!supported.Contains(page))
            {
                Pages.Remove(page);
            }
            else if (!Pages.Contains(page))
            {
                Pages.Insert(supported.IndexOf(page), page);
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanInstallUpdate))]
    private async Task InstallUpdateAsync()
    {
        if (_availableUpdate is null)
        {
            return;
        }

        IsInstallingUpdate = true;
        try
        {
            await _updates.InstallAndRestartAsync(
                _availableUpdate,
                progress => UpdateMessage = Strings.FormatUpdate_Downloading(_availableUpdate.TargetFullRelease.Version, progress));
        }
        catch (Exception ex)
        {
            _notifier.Error(Strings.FormatUpdate_Failed(ex.Message));
            IsInstallingUpdate = false;
        }
    }

    private bool CanInstallUpdate() => !IsInstallingUpdate;

    [RelayCommand]
    private void DismissUpdate() => UpdateMessage = null;

    private async Task CheckForUpdateQuietlyAsync()
    {
        try
        {
            _availableUpdate = await _updates.CheckForUpdateAsync();
            if (_availableUpdate is not null)
            {
                UpdateMessage = Strings.FormatUpdate_Available(_availableUpdate.TargetFullRelease.Version);
            }
        }
        catch
        {
            // No internet or GitHub unavailable: not worth bothering the user at startup.
        }
    }
}
