using System.Text.Json.Serialization;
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

    /// <summary>Line code chosen by the user; <c>null</c> uses the generated one (see <see cref="ProjectLine"/>).</summary>
    public string? Code { get; set; }

    /// <summary>Index into <see cref="ProjectLine.Palette"/> chosen by the user; <c>null</c> uses the default.</summary>
    public int? ColorIndex { get; set; }

    public string LineCode => string.IsNullOrWhiteSpace(Code) ? ProjectLine.CodeFor(Name) : Code;

    public string LineColor => ProjectLine.Palette[(ColorIndex ?? ProjectLine.DefaultColorIndex(Id)) % ProjectLine.Palette.Count];

    /// <summary>
    /// The port the project's dev server uses (e.g. 5173), if set. The Overview warns when something else holds it.
    /// </summary>
    public int? Port { get; set; }

    /// <summary>Most RAM all terminal tabs of the project may use together, per tab; <c>null</c> for no limit.</summary>
    public int? MemoryLimitMegabytes { get; set; }

    /// <summary>Share of the computer's CPU a terminal tab of the project may use, 1–100; <c>null</c> for no limit.</summary>
    public int? CpuLimitPercent { get; set; }

    public List<ProjectCommand> Commands { get; set; } = [];

    /// <summary>
    /// Whether <see cref="Path"/> exists on the computer the project belongs to. Filled in when the
    /// project is loaded (not stored), so it is also correct for projects of a remote computer.
    /// </summary>
    public bool FolderExists { get; set; } = true;

    /// <summary>
    /// Slugs of the technologies found in the folder (see <see cref="ProjectTechnologyDetector"/>).
    /// Filled in by the computer the project belongs to (not stored), so remote projects get theirs too.
    /// </summary>
    public List<string> Technologies { get; set; } = [];

    [JsonIgnore]
    public IReadOnlyList<ProjectTechnology> Stack => ProjectTechnology.FromSlugs(Technologies);

    public string TagsText => string.Join(", ", Tags);

    public static List<string> ParseTags(string? text) =>
        (text ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
