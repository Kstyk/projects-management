using System.Net;
using System.Net.Sockets;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.VirtualDesktops;

namespace ProjectsManagement.Core.Tests;

public class ProjectProcessMatcherTests
{
    private static readonly Project Shop = new() { Id = 1, Name = "Shop", Path = @"C:\Code\shop" };
    private static readonly Project ShopAdmin = new() { Id = 2, Name = "Shop admin", Path = @"C:\Code\shop-admin" };
    private static readonly Project ShopUi = new() { Id = 3, Name = "Shop UI", Path = @"C:\Code\shop\packages\ui" };

    [Fact]
    public void Process_mentioning_the_project_folder_belongs_to_it()
    {
        var processes = new[] { Process(10, 1, "node.exe", @"""C:\Program Files\nodejs\node.exe"" C:\code\SHOP\node_modules\vite\bin\vite.js") };

        var result = ProjectProcessMatcher.Match(processes, [Shop]);

        Assert.Equal(1, result[10]);
    }

    [Fact]
    public void Similar_folder_names_are_not_confused()
    {
        var processes = new[] { Process(10, 1, "node.exe", @"node C:\Code\shop-admin\server.js") };

        var result = ProjectProcessMatcher.Match(processes, [Shop, ShopAdmin]);

        Assert.Equal(2, result[10]);
    }

    [Fact]
    public void Deepest_project_wins_for_nested_folders()
    {
        var processes = new[] { Process(10, 1, "node.exe", @"node C:/Code/shop/packages/ui/storybook.js") };

        var result = ProjectProcessMatcher.Match(processes, [Shop, ShopUi]);

        Assert.Equal(3, result[10]);
    }

    [Fact]
    public void Child_processes_inherit_the_project_of_their_parent()
    {
        var processes = new[]
        {
            Process(10, 1, "cmd.exe", @"cmd.exe /K ""cd C:\Code\shop && npm run dev"""),
            Process(11, 10, "node.exe", "node worker.js"),
            Process(12, 11, "esbuild.exe", "esbuild --service"),
        };

        var result = ProjectProcessMatcher.Match(processes, [Shop]);

        Assert.Equal(1, result[11]);
        Assert.Equal(1, result[12]);
    }

    [Fact]
    public void Unrelated_processes_are_left_out()
    {
        var processes = new[] { Process(10, 1, "Spotify.exe", @"C:\Users\me\AppData\Roaming\Spotify\Spotify.exe") };

        Assert.Empty(ProjectProcessMatcher.Match(processes, [Shop]));
    }

    [Fact]
    public void A_project_at_a_drive_root_never_claims_every_process()
    {
        var root = new Project { Id = 9, Name = "Everything", Path = @"C:\" };
        var processes = new[] { Process(10, 1, "notepad.exe", @"C:\Windows\notepad.exe") };

        Assert.Empty(ProjectProcessMatcher.Match(processes, [root]));
    }

    [Fact]
    public void Reads_the_real_command_line_of_this_process()
    {
        var self = Assert.Single(ProcessTree.Snapshot(), process => process.ProcessId == Environment.ProcessId);

        Assert.NotNull(self.CommandLine);
        Assert.Equal(Environment.ProcessPath, self.ExecutablePath, ignoreCase: true);
    }

    [Fact]
    public async Task Ports_of_a_project_process_carry_the_project()
    {
        // The test runner's own folder plays the project: this process' .exe lives inside it.
        var project = new Project { Id = 5, Name = "Tests", Path = Path.GetDirectoryName(Environment.ProcessPath)! };
        var machine = new LocalMachine(new VirtualDesktopService(), new FixedProjects(project), new ShellLauncher(new ShellLocator()));

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var entry = Assert.Single(await machine.GetPortsAsync(), p => p.LocalPort == port);

        Assert.Equal(5, entry.ProjectId);
    }

    [Fact]
    public async Task Session_processes_of_a_project_carry_the_project()
    {
        var project = new Project { Id = 6, Name = "Tests", Path = Path.GetDirectoryName(Environment.ProcessPath)! };
        var machine = new LocalMachine(new VirtualDesktopService(), new FixedProjects(project), new ShellLauncher(new ShellLocator()));

        var self = Assert.Single(await machine.GetSessionProcessesAsync(), p => p.ProcessId == Environment.ProcessId);

        Assert.Equal(6, self.ProjectId);
    }

    private static ProcessInfo Process(int id, int parent, string name, string commandLine) =>
        new(id, parent, name, ExecutablePath: null, commandLine);

    private sealed class FixedProjects(params Project[] projects) : IProjectSource
    {
        public Task<List<Project>> GetAllAsync() => Task.FromResult(projects.ToList());

        public Task MarkOpenedAsync(int projectId) => Task.CompletedTask;
    }
}
