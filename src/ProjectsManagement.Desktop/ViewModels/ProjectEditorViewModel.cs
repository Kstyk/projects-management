using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Form data for the "Add / edit project" dialog.</summary>
public partial class ProjectEditorViewModel : ObservableObject
{
    public ProjectEditorViewModel(Project project, bool isNew)
    {
        IsNew = isNew;
        Name = project.Name;
        Path = project.Path;
        TagsText = project.TagsText;
        Notes = project.Notes ?? "";
        IsFavorite = project.IsFavorite;
        DefaultShell = project.DefaultShell;
    }

    public bool IsNew { get; }

    public string DialogTitle => IsNew ? Strings.ProjectEditor_AddTitle : Strings.ProjectEditor_EditTitle;

    public IReadOnlyList<ShellKind> Shells { get; } = Enum.GetValues<ShellKind>();

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string Path { get; set; }

    [ObservableProperty]
    public partial string TagsText { get; set; }

    [ObservableProperty]
    public partial string Notes { get; set; }

    [ObservableProperty]
    public partial bool IsFavorite { get; set; }

    [ObservableProperty]
    public partial ShellKind DefaultShell { get; set; }

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            return Strings.Validation_NameRequired;
        }

        if (string.IsNullOrWhiteSpace(Path))
        {
            return Strings.Validation_FolderRequired;
        }

        if (!Directory.Exists(Path))
        {
            return Strings.Validation_FolderMissing;
        }

        return null;
    }

    /// <summary>Copies the form values onto the given project.</summary>
    public void ApplyTo(Project project)
    {
        project.Name = Name.Trim();
        project.Path = Path.Trim();
        project.Tags = Project.ParseTags(TagsText);
        project.Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
        project.IsFavorite = IsFavorite;
        project.DefaultShell = DefaultShell;
    }
}
