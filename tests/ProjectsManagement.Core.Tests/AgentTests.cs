using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Data;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Core.Tests;

/// <summary>
/// Runs a real agent (HTTPS on a free local port) against a fake machine
/// and talks to it with the real client, exactly like two computers would.
/// </summary>
public sealed class AgentTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly string _certificateFolder = Directory.CreateTempSubdirectory("pm-agent-").FullName;
    private readonly PairingCodes _pairingCodes = new();
    private PairedDeviceStore _devices = null!;
    private AgentServer _server = null!;
    private Uri _baseUrl = null!;

    public async Task InitializeAsync()
    {
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        var factory = new TestContextFactory(options);
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        _devices = new PairedDeviceStore(factory);
        _server = new AgentServer(new FakeMachine(), new ImmediateMainThread(), _devices, _pairingCodes);

        var port = FreePort();
        await _server.StartAsync(port, AgentCertificate.LoadOrCreate(_certificateFolder));
        _baseUrl = new Uri($"https://localhost:{port}");
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        _connection.Dispose();
        Directory.Delete(_certificateFolder, recursive: true);
    }

    [Fact]
    public async Task Paired_client_can_read_the_machine()
    {
        var pairing = await AgentPairing.PairAsync(_baseUrl, _pairingCodes.CreateCode(), "Test laptop");
        using var machine = Connect(pairing);

        await machine.ConnectAsync();
        var ports = await machine.GetPortsAsync();

        Assert.Equal(FakeMachine.Name, pairing.MachineName);
        Assert.True(machine.Supports(MachineCapabilities.Ports));
        var port = Assert.Single(ports);
        Assert.Equal(IPAddress.Loopback, port.LocalAddress);
        Assert.Equal(TcpState.Listen, port.State);
    }

    [Fact]
    public async Task Remote_projects_keep_the_state_of_the_other_computer()
    {
        using var machine = Connect(await AgentPairing.PairAsync(_baseUrl, _pairingCodes.CreateCode(), "Laptop"));

        var project = Assert.Single(await machine.GetProjectsAsync());

        Assert.Equal("Shop", project.Name);
        Assert.False(project.FolderExists); // as reported by the agent, not checked on this computer
    }

    [Fact]
    public async Task Launch_errors_on_the_other_computer_arrive_as_the_same_exceptions()
    {
        using var machine = Connect(await AgentPairing.PairAsync(_baseUrl, _pairingCodes.CreateCode(), "Laptop"));

        var missingFolder = await Assert.ThrowsAsync<FolderNotFoundException>(() =>
            machine.LaunchAsync(new ProjectLaunchRequest(7, ProjectLaunchKind.Explorer)));
        await Assert.ThrowsAsync<ProjectNotFoundException>(() =>
            machine.LaunchAsync(new ProjectLaunchRequest(8, ProjectLaunchKind.Explorer)));

        Assert.Equal(@"C:\Code\shop", missingFolder.Folder);
    }

    [Fact]
    public async Task Sessions_and_windows_errors_travel_over_the_agent()
    {
        using var machine = Connect(await AgentPairing.PairAsync(_baseUrl, _pairingCodes.CreateCode(), "Laptop"));

        var session = Assert.Single(await machine.GetSessionsAsync());
        await machine.SendSessionMessageAsync(session.SessionId, "Title", "Hello");
        var denied = await Assert.ThrowsAsync<System.ComponentModel.Win32Exception>(() => machine.LogOffSessionAsync(session.SessionId));

        Assert.Equal(@"OFFICE\anna", session.FullUserName);
        Assert.Equal(TimeSpan.FromMinutes(5), session.IdleTime);
        Assert.Equal(5, denied.NativeErrorCode);
    }

    [Fact]
    public async Task Wrong_pairing_code_is_rejected()
    {
        var code = _pairingCodes.CreateCode();
        var wrongCode = code == "000000" ? "111111" : "000000";

        await Assert.ThrowsAsync<PairingRejectedException>(() => AgentPairing.PairAsync(_baseUrl, wrongCode, "Intruder"));
    }

    [Fact]
    public async Task Pairing_code_works_only_once()
    {
        var code = _pairingCodes.CreateCode();
        await AgentPairing.PairAsync(_baseUrl, code, "First");

        await Assert.ThrowsAsync<PairingRejectedException>(() => AgentPairing.PairAsync(_baseUrl, code, "Second"));
    }

    [Fact]
    public async Task Revoked_device_loses_access()
    {
        var pairing = await AgentPairing.PairAsync(_baseUrl, _pairingCodes.CreateCode(), "Old phone");
        using var machine = Connect(pairing);

        var device = Assert.Single(await _devices.GetAllAsync());
        await _devices.RevokeAsync(device.Id);

        await Assert.ThrowsAsync<MachineAccessRevokedException>(machine.ConnectAsync);
    }

    [Fact]
    public async Task Client_refuses_an_agent_with_a_different_certificate()
    {
        var pairing = await AgentPairing.PairAsync(_baseUrl, _pairingCodes.CreateCode(), "Laptop");
        using var machine = new AgentMachine(1, pairing.MachineName, _baseUrl, certificateThumbprint: new string('0', 64), pairing.Token);

        await Assert.ThrowsAsync<MachineUnreachableException>(machine.ConnectAsync);
    }

    private AgentMachine Connect(PairingResult pairing) =>
        new(1, pairing.MachineName, _baseUrl, pairing.CertificateThumbprint, pairing.Token);

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class ImmediateMainThread : IMainThread
    {
        public Task<T> RunAsync<T>(Func<Task<T>> action) => action();
    }

    private sealed class TestContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }

    private sealed class FakeMachine : IMachine
    {
        public const string Name = "FAKE-PC";

        public string DisplayName => Name;

        public string HostAddress => "localhost";

        public MachineCapabilities Capabilities => MachineCapabilities.Ports | MachineCapabilities.Processes;

        public Task ConnectAsync() => Task.CompletedTask;

        public Task<IReadOnlyList<PortEntry>> GetPortsAsync() => Task.FromResult<IReadOnlyList<PortEntry>>(
        [
            new PortEntry(PortProtocol.Tcp, IPAddress.Loopback, 3000, null, null, TcpState.Listen, 42, "node", null),
        ]);

        public Task<KillResult> KillProcessAsync(int processId) => Task.FromResult(new KillResult(KillOutcome.Killed, processId, "node"));

        public Task<IReadOnlyList<WindowEntry>> GetWindowsAsync() => Task.FromResult<IReadOnlyList<WindowEntry>>([]);

        public Task<bool> FocusWindowAsync(long windowHandle) => Task.FromResult(true);

        public Task<bool> MinimizeWindowAsync(long windowHandle) => Task.FromResult(true);

        public Task<bool> CloseWindowAsync(long windowHandle) => Task.FromResult(true);

        public Task<IReadOnlyList<VirtualDesktopInfo>> GetDesktopsAsync() => Task.FromResult<IReadOnlyList<VirtualDesktopInfo>>([]);

        public Task<bool> MoveWindowToDesktopAsync(long windowHandle, Guid desktopId) => Task.FromResult(true);

        public Task<bool> SwitchToDesktopAsync(Guid desktopId) => Task.FromResult(true);

        public Task<IReadOnlyList<Project>> GetProjectsAsync() => Task.FromResult<IReadOnlyList<Project>>(
        [
            new Project { Id = 7, Name = "Shop", Path = @"C:\Code\shop", FolderExists = false },
        ]);

        public Task<IReadOnlyList<SessionEntry>> GetSessionsAsync() => Task.FromResult<IReadOnlyList<SessionEntry>>(
        [
            new SessionEntry(2, "RDP-Tcp#1", "anna", "OFFICE", SessionState.Active, "LAPTOP-ANNA", DateTime.UtcNow.AddHours(-1), TimeSpan.FromMinutes(5)),
        ]);

        public Task<IReadOnlyList<SessionProcess>> GetSessionProcessesAsync() => Task.FromResult<IReadOnlyList<SessionProcess>>([]);

        public Task DisconnectSessionAsync(int sessionId) => Task.CompletedTask;

        /// <summary>Logging users off needs administrator rights this fake agent does not have.</summary>
        public Task LogOffSessionAsync(int sessionId) => throw new System.ComponentModel.Win32Exception(5);

        public Task SendSessionMessageAsync(int sessionId, string title, string message) => Task.CompletedTask;

        /// <summary>Project 7 has no folder on this fake machine; anything else does not exist.</summary>
        public Task LaunchAsync(ProjectLaunchRequest request) => request.ProjectId == 7
            ? throw new FolderNotFoundException(@"C:\Code\shop")
            : throw new ProjectNotFoundException(request.ProjectId);
    }
}
