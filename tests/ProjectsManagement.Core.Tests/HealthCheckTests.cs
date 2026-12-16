using System.Net;
using System.Net.NetworkInformation;
using ProjectsManagement.Core.Health;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Core.Tests;

public class HealthCheckTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 14, 0, 0, DateTimeKind.Utc);

    private static readonly Project Shop = new() { Id = 1, Name = "Shop", Path = @"C:\Code\shop", Port = 5173 };
    private static readonly Project Api = new() { Id = 2, Name = "API", Path = @"C:\Code\api" };

    [Fact]
    public void A_tidy_computer_has_no_findings()
    {
        var report = HealthCheck.Run([Shop, Api], [Listen(5173, 100, "node", projectId: 1)], [], Now);

        Assert.Empty(report.Findings);
        Assert.Equal([1], report.RunningProjectIds);
    }

    [Fact]
    public void Foreign_process_on_a_dev_port_is_reported_once_with_all_its_ports()
    {
        var ports = new[] { Listen(3000, 4412, "node"), Listen(9229, 4412, "node"), Listen(3001, 77, "dotnet", projectId: 2) };

        var finding = Assert.Single(HealthCheck.Run([Shop, Api], ports, [], Now).Findings);

        Assert.Equal(FindingKind.ForeignPort, finding.Kind);
        Assert.Equal(4412, finding.ProcessId);
        Assert.Equal([3000, 9229], finding.Ports);
    }

    [Fact]
    public void Foreign_processes_on_other_ports_and_system_processes_are_not_our_business()
    {
        var ports = new[] { Listen(5432, 10, "postgres"), Listen(8080, 1840, "svchost"), Listen(445, 4, "System") };

        Assert.Empty(HealthCheck.Run([Shop], ports, [], Now).Findings);
    }

    [Fact]
    public void A_projects_own_port_taken_by_something_else_is_reported_for_the_project()
    {
        var finding = Assert.Single(HealthCheck.Run([Shop], [Listen(5173, 9120, "java")], [], Now).Findings);

        Assert.Equal(FindingKind.ProjectPortTaken, finding.Kind);
        Assert.Same(Shop, finding.Project);
        Assert.Equal(9120, finding.ProcessId);
    }

    [Fact]
    public void Missing_folders_come_first()
    {
        var gone = new Project { Id = 3, Name = "Gone", Path = @"X:\gone", FolderExists = false };

        var report = HealthCheck.Run([Shop, gone], [Listen(3000, 4412, "node")], [], Now);

        Assert.Equal(FindingKind.MissingFolder, report.Findings[0].Kind);
        Assert.Equal(1, report.ProblemCount);
        Assert.Equal(1, report.WarningCount);
        Assert.False(report.Findings[0].CanFixAutomatically);
    }

    [Fact]
    public void A_terminal_silent_for_two_hours_is_forgotten()
    {
        var terminals = new[]
        {
            new RunningTerminal(1, "Dev server", 1, Now.AddMinutes(-5)),
            new RunningTerminal(2, "PowerShell", 1, Now.AddHours(-3)),
        };

        var finding = Assert.Single(HealthCheck.Run([Shop], [], terminals, Now).Findings);

        Assert.Equal(FindingKind.ForgottenTerminal, finding.Kind);
        Assert.Equal(2, finding.TerminalId);
        Assert.Equal(TimeSpan.FromHours(3), finding.Idle);
    }

    [Fact]
    public void Skipped_processes_are_left_out()
    {
        var report = HealthCheck.Run([Shop], [Listen(3000, 4412, "node")], [], Now, new HashSet<int> { 4412 });

        Assert.Empty(report.Findings);
    }

    private static PortEntry Listen(int port, int processId, string processName, int? projectId = null) =>
        new(PortProtocol.Tcp, IPAddress.Loopback, port, null, null, TcpState.Listen, processId, processName, null) { ProjectId = projectId };
}
