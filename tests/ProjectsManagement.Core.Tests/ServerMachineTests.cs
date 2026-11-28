using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Remote.Servers;

namespace ProjectsManagement.Core.Tests;

/// <summary>
/// Talks to this computer as if it were a server without the agent: CIM over DCOM
/// (works on any Windows without setup) and Terminal Services by host name.
/// </summary>
public class ServerMachineTests
{
    private readonly ServerMachine _server = new(1, "This PC", "localhost", ServerProtocol.Dcom, credential: null);

    [Fact]
    public async Task Connects_and_lists_ports_with_their_processes()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        await _server.ConnectAsync();
        var ports = await _server.GetPortsAsync();

        var entry = Assert.Single(ports, p => p.Protocol == PortProtocol.Tcp && p.LocalPort == port);
        Assert.Equal(Environment.ProcessId, entry.ProcessId);
        Assert.True(entry.IsListening);
        Assert.Equal(Process.GetCurrentProcess().ProcessName, entry.ProcessName, ignoreCase: true);
    }

    [Fact]
    public async Task Kills_a_process_through_wmi()
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;

        var result = await _server.KillProcessAsync(process.Id);
        process.WaitForExit(5000);

        Assert.Equal(KillOutcome.Killed, result.Outcome);
        Assert.True(process.HasExited);
    }

    [Fact]
    public async Task Lists_sessions_by_host_name()
    {
        var sessions = await _server.GetSessionsAsync();

        Assert.Contains(sessions, session => session.SessionId == Process.GetCurrentProcess().SessionId);
    }

    [Fact]
    public void Offers_only_what_works_without_the_agent()
    {
        Assert.True(_server.Supports(MachineCapabilities.Ports | MachineCapabilities.Processes | MachineCapabilities.Sessions));
        Assert.False(_server.Supports(MachineCapabilities.Windows));
        Assert.False(_server.Supports(MachineCapabilities.Projects));
    }

    [Theory]
    [InlineData(@"OFFICE\admin", "admin", "OFFICE")]
    [InlineData("admin", "admin", "")]
    public void Splits_domain_and_user(string input, string user, string domain)
    {
        var credential = ServerStore.ParseUserName(input, "secret");

        Assert.Equal(user, credential.UserName);
        Assert.Equal(domain, credential.Domain);
    }
}
