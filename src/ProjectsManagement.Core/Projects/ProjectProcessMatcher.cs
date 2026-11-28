using ProjectsManagement.Core.Processes;

namespace ProjectsManagement.Core.Projects;

/// <summary>
/// Works out which running processes belong to which project, so ports and windows
/// can show the project's line.
/// </summary>
/// <remarks>
/// A process belongs to a project when its .exe or its command line contains the project
/// folder, e.g. <c>node C:\Code\shop\node_modules\vite\bin\vite.js</c>. Processes that do not
/// mention a folder themselves inherit the project of the nearest parent that does.
/// When projects are nested, the deepest folder wins.
/// </remarks>
public static class ProjectProcessMatcher
{
    /// <summary>How far up the parent chain to look; dev servers are rarely deeper than this.</summary>
    private const int MaxParentLevels = 8;

    /// <param name="knownProcesses">
    /// Processes already known to belong to a project (see <see cref="ProjectProcessHints"/>); they count like
    /// a process that names the folder, so their children inherit the project.
    /// </param>
    /// <returns>Process id → project id, only for processes that belong to a project.</returns>
    public static Dictionary<int, int> Match(
        IReadOnlyList<ProcessInfo> processes,
        IReadOnlyList<Project> projects,
        IReadOnlyDictionary<int, int>? knownProcesses = null)
    {
        var result = new Dictionary<int, int>();
        if (projects.Count == 0)
        {
            return result;
        }

        // Longest paths first, so a nested project wins over the folder around it.
        var folders = projects
            .Select(project => (project.Id, Folder: Normalize(project.Path)))
            .Where(project => project.Folder.Length > 3) // never match a bare drive like "C:\"
            .OrderByDescending(project => project.Folder.Length)
            .ToList();

        var projectIds = projects.Select(project => project.Id).ToHashSet();
        var direct = (knownProcesses ?? new Dictionary<int, int>())
            .Where(known => projectIds.Contains(known.Value))
            .ToDictionary(known => known.Key, known => known.Value);

        foreach (var process in processes.Where(process => !direct.ContainsKey(process.ProcessId)))
        {
            var text = Normalize($"{process.ExecutablePath} {process.CommandLine}");
            foreach (var (projectId, folder) in folders)
            {
                if (ContainsFolder(text, folder))
                {
                    direct[process.ProcessId] = projectId;
                    break;
                }
            }
        }

        var parents = processes.ToDictionary(process => process.ProcessId, process => process.ParentProcessId);
        foreach (var process in processes)
        {
            var current = process.ProcessId;
            for (var level = 0; level <= MaxParentLevels; level++)
            {
                if (direct.TryGetValue(current, out var projectId))
                {
                    result[process.ProcessId] = projectId;
                    break;
                }

                if (!parents.TryGetValue(current, out var parent) || parent == current || parent is 0 or 4)
                {
                    break;
                }

                current = parent;
            }
        }

        return result;
    }

    /// <summary>
    /// "C:\Code\shop" must match "C:\Code\shop\vite.js" and "C:\Code\shop" but not "C:\Code\shop-admin".
    /// </summary>
    private static bool ContainsFolder(string text, string folder)
    {
        for (var index = text.IndexOf(folder, StringComparison.Ordinal); index >= 0; index = text.IndexOf(folder, index + 1, StringComparison.Ordinal))
        {
            var end = index + folder.Length;
            if (end == text.Length || text[end] is '\\' or '"' or ' ' or '\'')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lower case, backslashes, no trailing separator: the same folder always looks the same.</summary>
    private static string Normalize(string path) =>
        path.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant();
}
