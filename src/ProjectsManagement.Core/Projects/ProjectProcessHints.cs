using System.Collections.Concurrent;

namespace ProjectsManagement.Core.Projects;

/// <summary>
/// Processes this app started for a project (the shells of the built-in terminal). Their command lines
/// do not always name the project folder, so they are registered here and their children inherit the
/// project through <see cref="ProjectProcessMatcher"/> like any other child process.
/// </summary>
public static class ProjectProcessHints
{
    private static readonly ConcurrentDictionary<int, int> ProjectByProcess = new();

    public static void Register(int processId, int projectId) => ProjectByProcess[processId] = projectId;

    public static void Unregister(int processId) => ProjectByProcess.TryRemove(processId, out _);

    /// <summary>Process id → project id of every registered process.</summary>
    public static IReadOnlyDictionary<int, int> Snapshot() => new Dictionary<int, int>(ProjectByProcess);
}
