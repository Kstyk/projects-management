using System.Globalization;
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
        Code = project.Code ?? "";
        PortText = project.Port?.ToString(CultureInfo.InvariantCulture) ?? "";
        MemoryLimitText = project.MemoryLimitMegabytes is { } megabytes
            ? (megabytes / 1024.0).ToString("0.##", CultureInfo.CurrentCulture)
            : "";
        CpuLimitText = project.CpuLimitPercent?.ToString(CultureInfo.InvariantCulture) ?? "";
        SelectedColor = ColorOptions[(project.ColorIndex ?? ProjectLine.DefaultColorIndex(project.Id)) % ColorOptions.Count];
    }

    public bool IsNew { get; }

    public string DialogTitle => IsNew ? Strings.ProjectEditor_AddTitle : Strings.ProjectEditor_EditTitle;

    public IReadOnlyList<ShellKind> Shells { get; } = Enum.GetValues<ShellKind>();

    public IReadOnlyList<LineColorOption> ColorOptions { get; } =
        [.. ProjectLine.Palette.Select((hex, index) => new LineColorOption(index, hex))];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GeneratedCode))]
    public partial string Name { get; set; }

    /// <summary>Line code typed by the user; empty means "generate it from the name".</summary>
    [ObservableProperty]
    public partial string Code { get; set; }

    /// <summary>Shown as the placeholder of the code box, so the user sees what empty means.</summary>
    public string GeneratedCode => ProjectLine.CodeFor(Name ?? "");

    [ObservableProperty]
    public partial LineColorOption SelectedColor { get; set; }

    [ObservableProperty]
    public partial string Path { get; set; }

    [ObservableProperty]
    public partial string TagsText { get; set; }

    [ObservableProperty]
    public partial string Notes { get; set; }

    [ObservableProperty]
    public partial bool IsFavorite { get; set; }

    /// <summary>The dev server's port as typed; empty when the project has none.</summary>
    [ObservableProperty]
    public partial string PortText { get; set; }

    [ObservableProperty]
    public partial ShellKind DefaultShell { get; set; }

    /// <summary>Memory limit per terminal tab in GB as typed (e.g. "2" or "1,5"); empty for none.</summary>
    [ObservableProperty]
    public partial string MemoryLimitText { get; set; }

    /// <summary>CPU limit per terminal tab in percent as typed; empty for none.</summary>
    [ObservableProperty]
    public partial string CpuLimitText { get; set; }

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

        var code = Code.Trim();
        if (code.Length > ProjectLine.MaxCodeLength || !code.All(char.IsLetterOrDigit))
        {
            return Strings.Validation_LineCode;
        }

        if (PortText.Trim().Length > 0 && ParsePort() is null)
        {
            return Strings.Validation_Port;
        }

        if (MemoryLimitText.Trim().Length > 0 && ParseMemoryLimit() is null)
        {
            return Strings.Validation_MemoryLimit;
        }

        if (CpuLimitText.Trim().Length > 0 && ParseCpuLimit() is null)
        {
            return Strings.Validation_CpuLimit;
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
        project.Code = string.IsNullOrWhiteSpace(Code) ? null : Code.Trim().ToUpperInvariant();
        project.ColorIndex = SelectedColor.Index;
        project.Port = ParsePort();
        project.MemoryLimitMegabytes = ParseMemoryLimit();
        project.CpuLimitPercent = ParseCpuLimit();
    }

    /// <summary>At least 256 MB: less would stop even an empty shell from starting.</summary>
    private int? ParseMemoryLimit()
    {
        var text = MemoryLimitText.Trim().Replace(',', '.');
        return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var gigabytes)
            && gigabytes is >= 0.25 and <= 1024
                ? (int)Math.Round(gigabytes * 1024)
                : null;
    }

    private int? ParseCpuLimit() =>
        int.TryParse(CpuLimitText.Trim().TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var percent)
        && percent is >= 1 and <= 100
            ? percent
            : null;

    private int? ParsePort() =>
        int.TryParse(PortText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is >= 1 and <= 65535
            ? port
            : null;
}

/// <summary>A colour in the line colour picker.</summary>
public sealed record LineColorOption(int Index, string Hex);
