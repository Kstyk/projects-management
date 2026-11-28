using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Form data for the "Add / edit command" dialog.</summary>
public partial class CommandEditorViewModel : ObservableObject
{
    public CommandEditorViewModel(ProjectCommand command, bool isNew)
    {
        IsNew = isNew;
        Name = command.Name;
        CommandText = command.CommandText;
        Shell = command.Shell;
        WorkingDirectory = command.WorkingDirectory ?? "";
    }

    public bool IsNew { get; }

    public string DialogTitle => IsNew ? Strings.CommandEditor_AddTitle : Strings.CommandEditor_EditTitle;

    public IReadOnlyList<ShellKind> Shells { get; } = Enum.GetValues<ShellKind>();

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string CommandText { get; set; }

    [ObservableProperty]
    public partial ShellKind Shell { get; set; }

    [ObservableProperty]
    public partial string WorkingDirectory { get; set; }

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            return Strings.Validation_NameRequired;
        }

        if (string.IsNullOrWhiteSpace(CommandText))
        {
            return Strings.Validation_CommandRequired;
        }

        if (System.IO.Path.IsPathRooted(WorkingDirectory))
        {
            return Strings.Validation_WorkingFolderRelative;
        }

        return null;
    }

    public void ApplyTo(ProjectCommand command)
    {
        command.Name = Name.Trim();
        command.CommandText = CommandText.Trim();
        command.Shell = Shell;
        command.WorkingDirectory = string.IsNullOrWhiteSpace(WorkingDirectory) ? null : WorkingDirectory.Trim();
    }
}
