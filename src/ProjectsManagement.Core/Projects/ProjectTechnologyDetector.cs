using System.Collections.Concurrent;
using System.Text.Json;

namespace ProjectsManagement.Core.Projects;

/// <summary>
/// Works out what a project is built with from the files in its folder: dependencies in
/// <c>package.json</c>, <c>requirements.txt</c>, <c>composer.json</c>..., and marker files like
/// <c>*.csproj</c> or <c>Cargo.toml</c>. Folders one level down count too, so a repository with
/// <c>frontend</c> and <c>backend</c> folders shows both halves.
/// </summary>
public static class ProjectTechnologyDetector
{
    /// <summary>Folder contents rarely change; re-reading them on every refresh would be wasted work.</summary>
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);

    private static readonly ConcurrentDictionary<string, (DateTime ReadAtUtc, IReadOnlyList<string> Slugs)> Cache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Only small text files are read; anything bigger is not a manifest worth parsing.</summary>
    private const long MaxFileBytes = 512 * 1024;

    private const int MaxSubfolders = 30;

    private static readonly HashSet<string> IgnoredFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "bin", "obj", ".git", ".vs", ".idea", ".vscode", "dist", "build", "out", "target",
        "venv", ".venv", "env", "__pycache__", "vendor", "packages", ".next", ".nuxt",
    };

    /// <summary>When the first technology is found, the second one says nothing new.</summary>
    private static readonly (string Specific, string General)[] Implied =
    [
        ("nextdotjs", "react"), ("nuxt", "vuedotjs"),
        ("django", "python"), ("flask", "python"), ("fastapi", "python"),
        ("laravel", "php"), ("rubyonrails", "ruby"), ("flutter", "dart"), ("spring", "openjdk"),
    ];

    private static readonly string[] JavaScriptFrameworks =
        ["nextdotjs", "nuxt", "react", "vuedotjs", "angular", "svelte", "electron", "nestjs", "express"];

    /// <returns>Slugs of <see cref="ProjectTechnology.All"/>, most specific first; empty when the folder is missing.</returns>
    public static IReadOnlyList<string> Detect(string folder)
    {
        if (Cache.TryGetValue(folder, out var cached) && DateTime.UtcNow - cached.ReadAtUtc < CacheTime)
        {
            return cached.Slugs;
        }

        var slugs = DetectUncached(folder);
        Cache[folder] = (DateTime.UtcNow, slugs);
        return slugs;
    }

    private static IReadOnlyList<string> DetectUncached(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var found = new HashSet<string>();
        Inspect(folder, found);

        foreach (var subfolder in SafeEnumerate(() => Directory.EnumerateDirectories(folder))
            .Where(path => !IgnoredFolderNames.Contains(Path.GetFileName(path)) && !Path.GetFileName(path).StartsWith('.'))
            .Take(MaxSubfolders))
        {
            Inspect(subfolder, found);
        }

        foreach (var (specific, general) in Implied)
        {
            if (found.Contains(specific))
            {
                found.Remove(general);
            }
        }

        // "Node.js" only matters when nothing more telling was found.
        if (JavaScriptFrameworks.Any(found.Contains))
        {
            found.Remove("nodedotjs");
        }

        return ProjectTechnology.All.Where(technology => found.Contains(technology.Slug)).Select(technology => technology.Slug).ToList();
    }

    private static void Inspect(string folder, HashSet<string> found)
    {
        var files = SafeEnumerate(() => Directory.EnumerateFiles(folder))
            .ToDictionary(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);

        if (files.TryGetValue("package.json", out var packageJson))
        {
            InspectPackageJson(packageJson, found);
        }

        var pythonManifests = files.Keys
            .Where(name => name.StartsWith("requirements", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                || name is "pyproject.toml" or "Pipfile" or "setup.py" or "setup.cfg")
            .ToList();
        if (pythonManifests.Count > 0 || files.ContainsKey("manage.py"))
        {
            found.Add("python");
            var text = string.Join('\n', pythonManifests.Select(name => ReadSmall(files[name]))).ToLowerInvariant();
            AddIf(found, "django", files.ContainsKey("manage.py") || text.Contains("django"));
            AddIf(found, "flask", text.Contains("flask"));
            AddIf(found, "fastapi", text.Contains("fastapi"));
        }

        AddIf(found, "dotnet", files.Keys.Any(name => Path.GetExtension(name).ToLowerInvariant() is ".sln" or ".slnx" or ".csproj" or ".fsproj"));
        AddIf(found, "rust", files.ContainsKey("Cargo.toml"));
        AddIf(found, "go", files.ContainsKey("go.mod"));

        if (files.TryGetValue("composer.json", out var composer))
        {
            found.Add("php");
            AddIf(found, "laravel", ReadSmall(composer).Contains("laravel/framework", StringComparison.OrdinalIgnoreCase));
        }

        if (files.TryGetValue("Gemfile", out var gemfile))
        {
            found.Add("ruby");
            AddIf(found, "rubyonrails", ReadSmall(gemfile).Contains("rails", StringComparison.OrdinalIgnoreCase));
        }

        if (files.TryGetValue("pubspec.yaml", out var pubspec))
        {
            found.Add("dart");
            AddIf(found, "flutter", ReadSmall(pubspec).Contains("flutter", StringComparison.OrdinalIgnoreCase));
        }

        var javaBuild = new[] { "pom.xml", "build.gradle", "build.gradle.kts" }.Where(files.ContainsKey).ToList();
        if (javaBuild.Count > 0)
        {
            var text = string.Join('\n', javaBuild.Select(name => ReadSmall(files[name])));
            var isKotlin = files.ContainsKey("build.gradle.kts") || text.Contains("kotlin", StringComparison.OrdinalIgnoreCase);
            found.Add(isKotlin ? "kotlin" : "openjdk");
            AddIf(found, "spring", text.Contains("springframework", StringComparison.OrdinalIgnoreCase));
        }

        AddIf(found, "docker", files.Keys.Any(name =>
            name.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("docker-compose", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("compose.y", StringComparison.OrdinalIgnoreCase)));
    }

    private static void InspectPackageJson(string path, HashSet<string> found)
    {
        found.Add("nodedotjs");

        HashSet<string> dependencies;
        try
        {
            using var document = JsonDocument.Parse(ReadSmall(path));
            dependencies = new[] { "dependencies", "devDependencies", "peerDependencies" }
                .Where(section => document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty(section, out var value) && value.ValueKind == JsonValueKind.Object)
                .SelectMany(section => document.RootElement.GetProperty(section).EnumerateObject().Select(dependency => dependency.Name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return; // a broken package.json still says "Node.js"
        }

        AddIf(found, "nextdotjs", dependencies.Contains("next"));
        AddIf(found, "nuxt", dependencies.Contains("nuxt"));
        AddIf(found, "react", dependencies.Contains("react"));
        AddIf(found, "vuedotjs", dependencies.Contains("vue"));
        AddIf(found, "angular", dependencies.Contains("@angular/core"));
        AddIf(found, "svelte", dependencies.Contains("svelte") || dependencies.Contains("@sveltejs/kit"));
        AddIf(found, "electron", dependencies.Contains("electron"));
        AddIf(found, "nestjs", dependencies.Contains("@nestjs/core"));
        AddIf(found, "express", dependencies.Contains("express"));
        AddIf(found, "typescript", dependencies.Contains("typescript"));
    }

    private static void AddIf(HashSet<string> found, string slug, bool condition)
    {
        if (condition)
        {
            found.Add(slug);
        }
    }

    private static string ReadSmall(string path)
    {
        try
        {
            return new FileInfo(path).Length <= MaxFileBytes ? File.ReadAllText(path) : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    private static List<string> SafeEnumerate(Func<IEnumerable<string>> enumerate)
    {
        try
        {
            return enumerate().ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
