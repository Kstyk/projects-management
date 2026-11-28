using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Core.Projects;

/// <summary>A saved command for a project, e.g. "Dev server" = <c>npm run dev</c>.</summary>
public class ProjectCommand
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public required string Name { get; set; }

    public required string CommandText { get; set; }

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
