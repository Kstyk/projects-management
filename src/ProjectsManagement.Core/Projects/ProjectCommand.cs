using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Core.Projects;

/// <summary>A saved command for a project, e.g. "Dev server" = <c>npm run dev</c>.</summary>
public class ProjectCommand
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public required string Name { get; set; }

    /// <summary>One command, or several lines run one after another like a .bat file (see <see cref="CommandScript"/>).</summary>
    public required string CommandText { get; set; }

    /// <summary>First line, for the one-line command list.</summary>
    public string FirstLine => CommandText.TrimStart().Split('\n')[0].TrimEnd('\r');

    /// <summary>"+3" when the command has more lines than the first; empty otherwise.</summary>
    public string MoreLinesLabel
    {
        get
        {
            var lines = CommandText.Trim().Split('\n').Length;
            return lines > 1 ? $"+{lines - 1}" : "";
        }
    }

    public ShellKind Shell { get; set; } = ShellKind.PowerShell;

    /// <summary>
    /// Optional folder relative to the project root (e.g. <c>frontend</c>).
    /// Empty means the project root.
    /// </summary>
    public string? WorkingDirectory { get; set; }

    public int SortOrder { get; set; }

    public string ResolveWorkingDirectory(string projectPath) =>
        string.IsNullOrWhiteSpace(WorkingDirectory)
            ? projectPath
            : System.IO.Path.GetFullPath(System.IO.Path.Combine(projectPath, WorkingDirectory));
}
