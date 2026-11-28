namespace ProjectsManagement.Core.Projects;

/// <summary>
/// Walks a folder (e.g. <c>D:\Programowanie</c>) and finds subfolders that look like projects.
/// Once a project is found, its subfolders are not searched, so monorepos show up once.
/// </summary>
public static class ProjectScanner
{
    /// <summary>Files or folders whose presence marks a project root.</summary>
    private static readonly string[] MarkerNames =
    [
        ".git",
        "package.json",
        "pyproject.toml",
        "requirements.txt",
        "Cargo.toml",
        "go.mod",
        "composer.json",
        "pom.xml",
        "build.gradle",
    ];

    private static readonly string[] MarkerExtensions = [".sln", ".slnx", ".csproj"];

    /// <summary>Folders that are never worth descending into.</summary>
    private static readonly HashSet<string> IgnoredFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "bin", "obj", ".vs", ".idea", ".vscode", "dist", "build", "venv", ".venv", "$RECYCLE.BIN",
    };

    public static IReadOnlyList<string> FindProjectFolders(string root, int maxDepth = 3)
    {
        var found = new List<string>();
        Search(new DirectoryInfo(root), depth: 0, maxDepth, found);
        return found;
    }

    public static bool LooksLikeProject(string folder)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(folder).Any(entry =>
            {
                var name = Path.GetFileName(entry);
                return MarkerNames.Contains(name, StringComparer.OrdinalIgnoreCase)
                    || MarkerExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);
            });
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static void Search(DirectoryInfo folder, int depth, int maxDepth, List<string> found)
    {
        // The root itself counts too: scanning a single project folder should find it.
        if (LooksLikeProject(folder.FullName))
        {
            found.Add(folder.FullName);
            return;
        }

        if (depth >= maxDepth)
        {
            return;
        }

        IEnumerable<DirectoryInfo> children;
        try
        {
            children = folder.EnumerateDirectories()
                .Where(child => !IgnoredFolderNames.Contains(child.Name)
                    && !child.Attributes.HasFlag(FileAttributes.Hidden)
                    && !child.Attributes.HasFlag(FileAttributes.System))
                .OrderBy(child => child.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        foreach (var child in children)
        {
            Search(child, depth + 1, maxDepth, found);
        }
    }
}
