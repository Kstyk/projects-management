using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    private readonly ShellLauncher _launcher;
    private readonly DialogService _dialogs;
    private readonly Notifier _notifier;

    public ProjectsViewModel(ProjectRepository repository, ShellLauncher launcher, DialogService dialogs, Notifier notifier)
    {
        _repository = repository;
        _launcher = launcher;
        _dialogs = dialogs;
        _notifier = notifier;

        ProjectsView = CollectionViewSource.GetDefaultView(Projects);
        ProjectsView.Filter = item => item is Project project && MatchesSearch(project);
    }

    public override string Title => Strings.Page_Projects;

    public override SymbolRegular Icon => SymbolRegular.FolderOpen24;

    public ObservableCollection<Project> Projects { get; } = [];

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

    public bool HasNoProjects => Projects.Count == 0;

    public override Task OnActivatedAsync() => _notifier.TryAsync(() => ReloadAsync(SelectedProject?.Id));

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
    private void OpenInExplorer() => RunForSelected(project => _launcher.OpenInExplorer(project.Path));

    [RelayCommand]
    private void OpenInVisualStudioCode() => RunForSelected(project => _launcher.OpenInVisualStudioCode(project.Path));

    [RelayCommand]
    private void OpenTerminal(ShellKind shell) => RunForSelected(project => _launcher.OpenTerminal(shell, project.Path));

    [RelayCommand]
    private void OpenDefaultTerminal() => RunForSelected(project => _launcher.OpenTerminal(project.DefaultShell, project.Path));

    // ------------------------------------------------------------------ saved commands

    [RelayCommand]
    private void RunCommand(ProjectCommand command) => RunForSelected(project =>
        _launcher.RunCommand(command.Shell, command.ResolveWorkingDirectory(project.Path), command.CommandText));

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

    private void RunForSelected(Action<Project> action)
    {
        if (SelectedProject is not { } project)
        {
            return;
        }

        _notifier.Try(() => action(project));
        _ = _repository.MarkOpenedAsync(project.Id);
    }

    /// <summary>
    /// Reloads everything from the database and reselects a project.
    /// The list is small, so a full reload keeps the code simple and the screen always in sync.
    /// </summary>
    private async Task ReloadAsync(int? selectProjectId)
    {
        var projects = await _repository.GetAllAsync();

        Projects.Clear();
        foreach (var project in projects)
        {
            Projects.Add(project);
        }

        OnPropertyChanged(nameof(HasNoProjects));
        SelectedProject = Projects.FirstOrDefault(project => project.Id == selectProjectId) ?? Projects.FirstOrDefault();
    }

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
