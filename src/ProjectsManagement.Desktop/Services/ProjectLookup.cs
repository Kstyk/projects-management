using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// The current computer's projects by id, so ports, windows and processes tagged with a
/// project id can show the project's line and be found by its code or name.
/// </summary>
public sealed class ProjectLookup
{
    public static readonly ProjectLookup Empty = new([]);

    private readonly Dictionary<int, Project> _projectsById;

    private ProjectLookup(Dictionary<int, Project> projectsById) => _projectsById = projectsById;

    /// <summary>Loads the projects of the machine; machines without projects (servers) give an empty lookup.</summary>
    public static async Task<ProjectLookup> LoadAsync(IMachine machine) =>
        machine.Supports(MachineCapabilities.Projects)
            ? new ProjectLookup((await machine.GetProjectsAsync()).ToDictionary(project => project.Id))
            : Empty;

    public Project? Find(int? projectId) =>
        projectId is { } id ? _projectsById.GetValueOrDefault(id) : null;

    /// <summary>The search text is the project's line code ("SHP") or part of its name.</summary>
    public static bool Matches(Project? project, string search) =>
        project is not null
        && (project.LineCode.Equals(search, StringComparison.OrdinalIgnoreCase)
            || project.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase));
}
