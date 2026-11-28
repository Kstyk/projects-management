using System.Net;
using System.Net.Sockets;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.VirtualDesktops;

namespace ProjectsManagement.Core.Tests;

public class LocalMachineTests
{
    private readonly LocalMachine _machine = new(new VirtualDesktopService(), new NoProjects(), new ShellLauncher(new ShellLocator()));

    [Fact]
    public void Supports_the_basics_of_this_computer()
    {
        Assert.True(_machine.Supports(MachineCapabilities.Ports | MachineCapabilities.Processes | MachineCapabilities.Windows));
        Assert.Equal("localhost", _machine.HostAddress);
    }

    [Fact]
    public void Every_machine_supports_pages_that_require_nothing()
    {
        Assert.True(_machine.Supports(MachineCapabilities.None));
    }

    [Fact]
    public async Task Lists_a_port_opened_by_this_process()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var ports = await _machine.GetPortsAsync();

        Assert.Contains(ports, entry => entry.LocalPort == port && entry.ProcessId == Environment.ProcessId);
    }

    [Fact]
    public async Task Kill_goes_through_the_same_safety_checks()
    {
        var result = await _machine.KillProcessAsync(Environment.ProcessId);

        Assert.Equal(KillOutcome.RefusedSelf, result.Outcome);
    }

    [Fact]
    public async Task Lists_windows_without_crashing_off_the_ui_thread()
    {
        // Test threads are not STA, so virtual desktops are unavailable here;
        // the machine must still return the visible windows.
        var windows = await _machine.GetWindowsAsync();

        Assert.All(windows, window => Assert.False(window.IsCloaked));
    }

    [Fact]
    public async Task Launching_an_unknown_project_fails_without_running_anything()
    {
        await Assert.ThrowsAsync<ProjectNotFoundException>(() =>
            _machine.LaunchAsync(new ProjectLaunchRequest(ProjectId: 999, ProjectLaunchKind.Terminal)));
    }

    private sealed class NoProjects : IProjectSource
    {
        public Task<List<Project>> GetAllAsync() => Task.FromResult(new List<Project>());

        public Task MarkOpenedAsync(int projectId) => Task.CompletedTask;
    }
}
