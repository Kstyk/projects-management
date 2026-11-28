using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Core.Projects;

/// <summary>Where the projects of a machine come from (its local database).</summary>
public interface IProjectSource
{
    Task<List<Project>> GetAllAsync();

    Task MarkOpenedAsync(int projectId);
}

public enum ProjectLaunchKind
{
    Explorer,
    VisualStudioCode,

    /// <summary>Opens a terminal in the project folder; <see cref="ProjectLaunchRequest.Shell"/> or the project's default shell.</summary>
    Terminal,

    /// <summary>Runs the saved command <see cref="ProjectLaunchRequest.CommandId"/>.</summary>
    Command,
}

/// <summary>
/// "Open project X in Y" or "run saved command Z of project X".
/// Refers to projects and commands only by id, so a remote device can never make
/// a computer run a path or command line that is not already saved there.
/// </summary>
public sealed record ProjectLaunchRequest(int ProjectId, ProjectLaunchKind Kind, ShellKind? Shell = null, int? CommandId = null);

/// <summary>The project or command no longer exists (deleted meanwhile, or a stale list on a remote device).</summary>
public sealed class ProjectNotFoundException(int projectId) : Exception($"Project {projectId} was not found.")
{
    public int ProjectId => projectId;
}
