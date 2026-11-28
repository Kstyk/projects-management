using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Core.Tests;

public sealed class ProjectTechnologyDetectorTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pm-tech-" + Guid.NewGuid().ToString("N"));

    public ProjectTechnologyDetectorTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Reads_frameworks_from_package_json()
    {
        Write("package.json", """{ "dependencies": { "react": "^19.0.0" }, "devDependencies": { "typescript": "^5.6.0" } }""");

        Assert.Equal(["react", "typescript"], ProjectTechnologyDetector.Detect(_folder));
    }

    [Fact]
    public void Next_js_hides_react_it_is_built_on()
    {
        Write("package.json", """{ "dependencies": { "next": "15.0.0", "react": "19.0.0" } }""");

        Assert.Equal(["nextdotjs"], ProjectTechnologyDetector.Detect(_folder));
    }

    [Fact]
    public void Frontend_and_backend_folders_both_count()
    {
        Write(@"frontend\package.json", """{ "dependencies": { "vue": "3.5.0" } }""");
        Write(@"backend\requirements.txt", "Django==5.1\ndjangorestframework==3.15\n");
        Write("docker-compose.yml", "services: {}");

        Assert.Equal(["vuedotjs", "django", "docker"], ProjectTechnologyDetector.Detect(_folder));
    }

    [Fact]
    public void Dependencies_inside_node_modules_are_ignored()
    {
        Write("package.json", """{ "dependencies": { "express": "4.21.0" } }""");
        Write(@"node_modules\react\package.json", """{ "dependencies": { "react": "19.0.0" } }""");

        Assert.Equal(["express"], ProjectTechnologyDetector.Detect(_folder));
    }

    [Fact]
    public void Dotnet_rust_and_go_are_found_by_their_project_files()
    {
        Write("App.slnx", "<Solution />");
        Write(@"tools\Cargo.toml", "[package]");
        Write(@"cli\go.mod", "module example.com/cli");

        Assert.Equal(["dotnet", "rust", "go"], ProjectTechnologyDetector.Detect(_folder));
    }

    [Fact]
    public void A_broken_package_json_still_means_node()
    {
        Write("package.json", "{ not json");

        Assert.Equal(["nodedotjs"], ProjectTechnologyDetector.Detect(_folder));
    }

    [Fact]
    public void A_missing_folder_has_no_technologies()
    {
        Assert.Empty(ProjectTechnologyDetector.Detect(Path.Combine(_folder, "gone")));
    }

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
