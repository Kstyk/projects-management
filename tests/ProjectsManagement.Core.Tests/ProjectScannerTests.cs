using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Core.Tests;

public sealed class ProjectScannerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("pm-scan-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Finds_projects_by_their_marker_files()
    {
        CreateFile(@"web\package.json");
        CreateFile(@"api\Api.sln");
        CreateFolder(@"tool\.git");
        CreateFile(@"notes\readme.txt");

        var found = ProjectScanner.FindProjectFolders(_root).Select(Path.GetFileName);

        Assert.Equal(["api", "tool", "web"], found);
    }

    [Fact]
    public void Does_not_report_subfolders_of_a_project()
    {
        CreateFolder(@"monorepo\.git");
        CreateFile(@"monorepo\packages\ui\package.json");

        var found = ProjectScanner.FindProjectFolders(_root).Select(Path.GetFileName);

        Assert.Equal(["monorepo"], found);
    }

    [Fact]
    public void Skips_node_modules()
    {
        CreateFile(@"node_modules\left-pad\package.json");

        Assert.Empty(ProjectScanner.FindProjectFolders(_root));
    }

    [Fact]
    public void Respects_maximum_depth()
    {
        CreateFile(@"a\b\c\d\package.json");

        Assert.Empty(ProjectScanner.FindProjectFolders(_root, maxDepth: 3));
        Assert.Single(ProjectScanner.FindProjectFolders(_root, maxDepth: 4));
    }

    private void CreateFolder(string relativePath) => Directory.CreateDirectory(Path.Combine(_root, relativePath));

    private void CreateFile(string relativePath)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
    }
}
