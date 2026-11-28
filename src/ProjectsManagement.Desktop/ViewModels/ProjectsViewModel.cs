using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class ProjectsViewModel : PageViewModel
{
    private readonly ProjectRepository _repository;
    private readonly MachineContext _machines;
    private readonly DialogService _dialogs;
    private readonly Notifier _notifier;
    private readonly DispatcherTimer _portsTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private bool _isReadingPorts;

    public ProjectsViewModel(
        ProjectRepository repository, MachineContext machines, DialogService dialogs, Notifier notifier, TerminalsViewModel terminals)
    {
        _repository = repository;
        Terminals = terminals;
        _machines = machines;
        _dialogs = dialogs;
        _notifier = notifier;

        ProjectsView = CollectionViewSource.GetDefaultView(Projects);
        ProjectsView.Filter = item => item is Project project && MatchesSearch(project);
        _portsTimer.Tick += async (_, _) => await RefreshListeningPortsAsync();
    }

    public override string Title => Strings.Page_Projects;

    public override SymbolRegular Icon => SymbolRegular.FolderOpen24;

    public override MachineCapabilities RequiredCapability => MachineCapabilities.Projects;

    private IMachine Machine => _machines.Current;

    /// <summary>
    /// Projects can only be added and edited on the computer they belong to; for a remote computer
    /// the page shows its projects and can open them and run their saved commands.
    /// </summary>
    public bool IsEditable => Machine is LocalMachine;

    public string RemoteHint => Strings.FormatProjects_RemoteHint(Machine.DisplayName);

    public ObservableCollection<Project> Projects { get; } = [];

    /// <summary>The built-in terminal's tabs, shown at the bottom of the page.</summary>
    public TerminalsViewModel Terminals { get; }

    /// <summary>The project list as shown on screen, filtered by <see cref="SearchText"/>.</summary>
    public ICollectionView ProjectsView { get; }

    /// <summary>Terminal buttons shown on the project page, in this order.</summary>
    public IReadOnlyList<ShellKind> Shells { get; } = Enum.GetValues<ShellKind>();

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial Project? SelectedProject { get; set; }

    public bool HasSelection => SelectedProject is not null;

    /// <summary>All projects selected in the list (Ctrl/Shift+click), for removing several at once.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMultipleSelection), nameof(MultipleSelectionSummary))]
    public partial IReadOnlyList<Project> SelectedProjects { get; set; } = [];

    public bool HasMultipleSelection => SelectedProjects.Count > 1;

    public string MultipleSelectionSummary => Strings.FormatProjects_SelectedCount(SelectedProjects.Count);

    public bool HasNoProjects => Projects.Count == 0;

    public string ProjectSummary => Strings.FormatProjects_Summary(Projects.Count);

    /// <summary>Project id → its listening ports, e.g. "3000 · 5173"; projects with nothing running are left out.</summary>
    [ObservableProperty]
    public partial IReadOnlyDictionary<int, string> ListeningPorts { get; set; } = new Dictionary<int, string>();

    public override Task OnActivatedAsync()
    {
        OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(RemoteHint));
        _portsTimer.Start();
        return _notifier.TryAsync(async () =>
        {
            await ReloadAsync(SelectedProject?.Id);
            await RefreshListeningPortsAsync();
        });
    }

    public override void OnDeactivated() => _portsTimer.Stop();

    partial void OnSearchTextChanged(string value) => ProjectsView.Refresh();

    // ------------------------------------------------------------------ project list

    [RelayCommand]
    private async Task AddProjectAsync()
    {
        var folder = _dialogs.PickFolder(Strings.Projects_PickFolder);
        if (folder is null)
        {
            return;
        }

        if (await _repository.PathExistsAsync(folder))
        {
            _notifier.Info(Strings.Projects_AlreadyListed);
            SelectedProject = Projects.FirstOrDefault(p => string.Equals(p.Path, ProjectRepository.NormalizePath(folder), StringComparison.OrdinalIgnoreCase));
            return;
        }

        var project = new Project { Name = new DirectoryInfo(folder).Name, Path = folder };
        var editor = new ProjectEditorViewModel(project, isNew: true);

        if (!_dialogs.EditProject(editor))
        {
            return;
        }

        editor.ApplyTo(project);
        await _notifier.TryAsync(async () =>
        {
            await _repository.AddAsync(project);
            await ReloadAsync(project.Id);
        });
    }

    [RelayCommand]
    private async Task ScanFolderAsync()
    {
        var root = _dialogs.PickFolder(Strings.Projects_PickScanRoot);
        if (root is null)
        {
            return;
        }

        var found = await Task.Run(() => ProjectScanner.FindProjectFolders(root));
        var known = await _repository.GetAllPathsAsync();
        var newFolders = found.Where(folder => !known.Contains(ProjectRepository.NormalizePath(folder))).ToList();

        if (newFolders.Count == 0)
        {
            _notifier.Info(Strings.FormatProjects_ScanNothingNew(root));
            return;
        }

        var preview = string.Join("\n", newFolders.Take(15).Select(Path.GetFileName));
        if (newFolders.Count > 15)
        {
            preview += "\n" + Strings.FormatProjects_ScanMore(newFolders.Count - 15);
        }

        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Projects_ScanConfirmTitle,
            Strings.FormatProjects_ScanConfirmMessage(newFolders.Count, preview),
            Strings.Projects_ScanConfirmButton);

        if (!confirmed)
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            await _repository.AddRangeAsync(newFolders.Select(folder => new Project
            {
                Name = Path.GetFileName(folder),
                Path = folder,
            }));

            await ReloadAsync(SelectedProject?.Id);
            _notifier.Success(Strings.FormatProjects_ScanAdded(newFolders.Count));
        });
    }

    // ------------------------------------------------------------------ selected project

    [RelayCommand]
    private async Task EditProjectAsync()
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        var editor = new ProjectEditorViewModel(project, isNew: false);
        if (!_dialogs.EditProject(editor))
        {
            return;
        }

        if (await _repository.PathExistsAsync(editor.Path, exceptProjectId: project.Id))
        {
            _notifier.Error(Strings.Projects_PathTaken);
            return;
        }

        editor.ApplyTo(project);
        await _notifier.TryAsync(async () =>
        {
            await _repository.UpdateAsync(project);
            await ReloadAsync(project.Id);
        });
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync()
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        project.IsFavorite = !project.IsFavorite;
        await _notifier.TryAsync(async () =>
        {
            await _repository.UpdateAsync(project);
            await ReloadAsync(project.Id);
        });
    }

    [RelayCommand]
    private async Task DeleteProjectAsync()
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Projects_RemoveTitle,
            Strings.FormatProjects_RemoveMessage(project.Name),
            Strings.Projects_RemoveButton,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            await _repository.DeleteAsync(project.Id);
            await ReloadAsync(selectProjectId: null);
        });
    }

    [RelayCommand]
    private async Task DeleteSelectedProjectsAsync()
    {
        var selected = SelectedProjects;
        if (selected.Count == 0)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Projects_RemoveTitle,
            Strings.FormatProjects_RemoveManyMessage(selected.Count, ListNames(selected)),
            Strings.Projects_RemoveButton,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            foreach (var project in selected)
            {
                await _repository.DeleteAsync(project.Id);
            }

            await ReloadAsync(selectProjectId: null);
        });
    }

    [RelayCommand]
    private Task OpenInExplorerAsync() => LaunchAsync(ProjectLaunchKind.Explorer);

    [RelayCommand]
    private Task OpenInVisualStudioCodeAsync() => LaunchAsync(ProjectLaunchKind.VisualStudioCode);

    /// <summary>In the built-in terminal for this computer's projects; on the other computer's screen for remote ones.</summary>
    [RelayCommand]
    private Task OpenTerminalAsync(ShellKind shell) =>
        IsEditable ? OpenInAppAsync(project => Terminals.Open(project, shell)) : LaunchAsync(ProjectLaunchKind.Terminal, shell);

    [RelayCommand]
    private Task OpenDefaultTerminalAsync() =>
        IsEditable ? OpenInAppAsync(project => Terminals.Open(project, project.DefaultShell)) : LaunchAsync(ProjectLaunchKind.Terminal);

    /// <summary>The project's default shell in a window of its own, like before the built-in terminal.</summary>
    [RelayCommand]
    private Task OpenTerminalWindowAsync() => LaunchAsync(ProjectLaunchKind.Terminal);

    // ------------------------------------------------------------------ saved commands

    [RelayCommand]
    private Task RunCommandAsync(ProjectCommand command) =>
        IsEditable
            ? OpenInAppAsync(project => Terminals.Open(project, command.Shell, command))
            : LaunchAsync(ProjectLaunchKind.Command, commandId: command.Id);

    [RelayCommand]
    private Task RunCommandInWindowAsync(ProjectCommand command) => LaunchAsync(ProjectLaunchKind.Command, commandId: command.Id);

    [RelayCommand]
    private async Task AddCommandAsync()
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        var command = new ProjectCommand
        {
            ProjectId = project.Id,
            Name = "",
            CommandText = "",
            Shell = project.DefaultShell == ShellKind.WindowsTerminal ? ShellKind.PowerShell : project.DefaultShell,
        };

        await EditAndSaveCommandAsync(command, isNew: true);
    }

    [RelayCommand]
    private Task EditCommandAsync(ProjectCommand command) => EditAndSaveCommandAsync(command, isNew: false);

    [RelayCommand]
    private async Task DeleteCommandAsync(ProjectCommand command)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Commands_DeleteTitle,
            Strings.FormatCommands_DeleteMessage(command.Name),
            Strings.Common_Delete,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            await _repository.DeleteCommandAsync(command.Id);
            await ReloadAsync(SelectedProject?.Id);
        });
    }

    private async Task EditAndSaveCommandAsync(ProjectCommand command, bool isNew)
    {
        var editor = new CommandEditorViewModel(command, isNew);
        if (!_dialogs.EditCommand(editor))
        {
            return;
        }

        editor.ApplyTo(command);
        await _notifier.TryAsync(async () =>
        {
            await _repository.SaveCommandAsync(command);
            await ReloadAsync(SelectedProject?.Id);
        });
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Opens the selected project in the built-in terminal and remembers it as recently used.</summary>
    private async Task OpenInAppAsync(Action<Project> open)
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        open(project);
        await _notifier.TryAsync(() => _repository.MarkOpenedAsync(project.Id));
    }

    /// <summary>Opens the selected project or runs one of its commands, on the machine it belongs to.</summary>
    private async Task LaunchAsync(ProjectLaunchKind kind, ShellKind? shell = null, int? commandId = null)
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        try
        {
            await Machine.LaunchAsync(new ProjectLaunchRequest(project.Id, kind, shell, commandId));
        }
        catch (ProjectNotFoundException ex)
        {
            // Deleted meanwhile (possibly on the other computer): show the current list.
            _notifier.Error(Describe.Error(ex));
            await _notifier.TryAsync(() => ReloadAsync(selectProjectId: null));
        }
        catch (Exception ex)
        {
            _notifier.Error(Describe.Error(ex));
        }
    }

    /// <summary>
    /// Reloads the list from the current machine and reselects a project.
    /// The list is small, so a full reload keeps the code simple and the screen always in sync.
    /// </summary>
    private async Task ReloadAsync(int? selectProjectId)
    {
        var projects = await Machine.GetProjectsAsync();

        Projects.Clear();
        foreach (var project in projects)
        {
            Projects.Add(project);
        }

        OnPropertyChanged(nameof(HasNoProjects));
        OnPropertyChanged(nameof(ProjectSummary));
        SelectedProject = Projects.FirstOrDefault(project => project.Id == selectProjectId) ?? Projects.FirstOrDefault();
    }

    /// <summary>
    /// Shows which projects are running right now, from the ports their processes listen on.
    /// Runs on a timer, so a failure (e.g. the remote computer went away) is not worth a message.
    /// </summary>
    private async Task RefreshListeningPortsAsync()
    {
        if (!Machine.Supports(MachineCapabilities.Ports))
        {
            ListeningPorts = new Dictionary<int, string>();
            return;
        }

        // A slow (remote) scan may outlast the timer; skip instead of piling up.
        if (_isReadingPorts)
        {
            return;
        }

        _isReadingPorts = true;
        try
        {
            var ports = await Machine.GetPortsAsync();
            ListeningPorts = ports
                .Where(port => port is { ProjectId: not null, Protocol: PortProtocol.Tcp, IsListening: true })
                .GroupBy(port => port.ProjectId!.Value)
                .ToDictionary(
                    group => group.Key,
                    group => string.Join(" · ", group.Select(port => port.LocalPort).Distinct().Order()));
        }
        catch (Exception)
        {
            ListeningPorts = new Dictionary<int, string>();
        }
        finally
        {
            _isReadingPorts = false;
        }
    }

    /// <summary>Names for the confirmation, at most ten so the dialog stays readable.</summary>
    private static string ListNames(IReadOnlyList<Project> projects) =>
        string.Join(", ", projects.Take(10).Select(project => project.Name)) + (projects.Count > 10 ? ", …" : "");

    private bool MatchesSearch(Project project)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var search = SearchText.Trim();
        return project.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || project.Path.Contains(search, StringComparison.OrdinalIgnoreCase)
            || project.Tags.Any(tag => tag.Contains(search, StringComparison.CurrentCultureIgnoreCase));
    }
}
