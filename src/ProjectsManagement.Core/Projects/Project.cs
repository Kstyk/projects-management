using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Core.Projects;

public class Project
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Absolute path of the project folder on this computer.</summary>
    public required string Path { get; set; }

    public List<string> Tags { get; set; } = [];

    public string? Notes { get; set; }

    public bool IsFavorite { get; set; }

    /// <summary>Shell used by the "Open terminal" button.</summary>
    public ShellKind DefaultShell { get; set; } = ShellKind.WindowsTerminal;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LastOpenedAtUtc { get; set; }

    public List<ProjectCommand> Commands { get; set; } = [];

    public bool FolderExists => Directory.Exists(Path);

    public string TagsText => string.Join(", ", Tags);

    public static List<string> ParseTags(string? text) =>
        (text ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
