using System.ComponentModel;
using System.Net;
using System.Net.NetworkInformation;
using System.Security;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Data.Remote;

namespace ProjectsManagement.Remote.Servers;

/// <summary>The server did not answer over WinRM/DCOM, or refused the connection.</summary>
public sealed class ServerUnreachableException(string serverName, ServerProtocol protocol, Exception inner)
    : Exception($"{serverName} cannot be reached over {protocol}: {inner.Message}", inner)
{
    public string ServerName => serverName;

    public ServerProtocol Protocol => protocol;
}

/// <summary>
/// WinRM refused to connect because the server is reached outside a domain (e.g. by IP address)
/// and is not on this computer's TrustedHosts list, so its identity cannot be checked.
/// </summary>
public sealed class ServerNotTrustedException(string serverName, string hostName, Exception inner)
    : Exception($"{serverName} is not in the WinRM TrustedHosts list of this computer.", inner)
{
    public string ServerName => serverName;

    /// <summary>The name or address to add to TrustedHosts.</summary>
    public string HostName => hostName;
}

/// <summary>
/// A Windows server managed without installing anything on it:
/// ports and processes through CIM (WinRM or DCOM), sessions through Terminal Services.
/// Windows, desktops and projects need the agent and are not available here.
/// </summary>
public sealed class ServerMachine(int id, string name, string hostName, ServerProtocol protocol, NetworkCredential? credential)
    : IMachine
{
    private const string Cimv2 = @"root\cimv2";
    private const string NetworkNamespace = @"root\StandardCimv2";

    /// <summary>Id of the saved server in the local database.</summary>
    public int Id => id;

    public string DisplayName => name;

    public string HostAddress => hostName;

    public ServerProtocol Protocol => protocol;

    public MachineCapabilities Capabilities => MachineCapabilities.Ports | MachineCapabilities.Processes | MachineCapabilities.Sessions;

    public Task ConnectAsync() => Task.Run(() => Query(Cimv2, "SELECT CSName FROM Win32_OperatingSystem").Count);

    public Task<IReadOnlyList<PortEntry>> GetPortsAsync() => Task.Run<IReadOnlyList<PortEntry>>(() =>
    {
        var processNames = Query(Cimv2, "SELECT ProcessId, Name, ExecutablePath FROM Win32_Process")
            .ToDictionary(p => Int(p, "ProcessId"), p => (Name: Text(p, "Name") ?? "", Path: Text(p, "ExecutablePath")));

        PortEntry Create(CimInstance socket, PortProtocol portProtocol, bool isTcp)
        {
            var processId = Int(socket, "OwningProcess");
            var process = processNames.GetValueOrDefault(processId, (Name: "(exited)", Path: null));
            var state = isTcp ? ToTcpState(Int(socket, "State")) : (TcpState?)null;
            var hasRemote = isTcp && state != TcpState.Listen;

            return new PortEntry(
                portProtocol,
                IPAddress.Parse(Text(socket, "LocalAddress") ?? "0.0.0.0"),
                Int(socket, "LocalPort"),
                hasRemote ? IPAddress.Parse(Text(socket, "RemoteAddress") ?? "0.0.0.0") : null,
                hasRemote ? Int(socket, "RemotePort") : null,
                state,
                processId,
                Path.GetFileNameWithoutExtension(process.Name),
                process.Path);
        }

        var tcp = Query(NetworkNamespace, "SELECT LocalAddress, LocalPort, RemoteAddress, RemotePort, State, OwningProcess FROM MSFT_NetTCPConnection")
            .Select(socket => Create(socket, PortProtocol.Tcp, isTcp: true));
        var udp = Query(NetworkNamespace, "SELECT LocalAddress, LocalPort, OwningProcess FROM MSFT_NetUDPEndpoint")
            .Select(socket => Create(socket, PortProtocol.Udp, isTcp: false));

        return tcp.Concat(udp).OrderBy(p => p.LocalPort).ThenBy(p => p.Protocol).ToList();
    });

    public Task<KillResult> KillProcessAsync(int processId) => Task.Run(() =>
    {
        // Same safety rules as locally: never the system processes.
        if (processId is 0 or 4)
        {
            return new KillResult(KillOutcome.RefusedSystemProcess, processId);
        }

        return Use(session =>
        {
            var process = session.QueryInstances(Cimv2, "WQL", $"SELECT * FROM Win32_Process WHERE ProcessId = {processId}").FirstOrDefault();
            if (process is null)
            {
                return new KillResult(KillOutcome.NotRunning, processId);
            }

            var name = Text(process, "Name");
            var result = session.InvokeMethod(Cimv2, process, "Terminate", new CimMethodParametersCollection());

            // Win32_Process.Terminate: 0 = done, 2 = access denied, 3 = insufficient privilege.
            return Convert.ToUInt32(result.ReturnValue.Value) switch
            {
                0 => new KillResult(KillOutcome.Killed, processId, name),
                2 or 3 => new KillResult(KillOutcome.AccessDenied, processId, name),
                var code => new KillResult(KillOutcome.Failed, processId, name, $"WMI error {code}"),
            };
        });
    });

    public Task<IReadOnlyList<SessionEntry>> GetSessionsAsync() =>
        Task.Run(() => WithTerminalServer(server => server.GetSessions()));

    public Task<IReadOnlyList<SessionProcess>> GetSessionProcessesAsync() =>
        Task.Run(() => WithTerminalServer(server => server.GetProcesses()));

    public Task DisconnectSessionAsync(int sessionId) =>
        Task.Run(() => WithTerminalServer(server => { server.Disconnect(sessionId); return true; }));

    public Task LogOffSessionAsync(int sessionId) =>
        Task.Run(() => WithTerminalServer(server => { server.LogOff(sessionId); return true; }));

    public Task SendSessionMessageAsync(int sessionId, string title, string message) =>
        Task.Run(() => WithTerminalServer(server => { server.SendMessage(sessionId, title, message); return true; }));

    // ------------------------------------------------------------------ not available without the agent
    // The pages that use these are hidden through Capabilities.

    public Task<IReadOnlyList<WindowEntry>> GetWindowsAsync() => throw NeedsAgent();

    public Task<bool> FocusWindowAsync(long windowHandle) => throw NeedsAgent();

    public Task<bool> MinimizeWindowAsync(long windowHandle) => throw NeedsAgent();

    public Task<bool> CloseWindowAsync(long windowHandle) => throw NeedsAgent();

    public Task<IReadOnlyList<VirtualDesktopInfo>> GetDesktopsAsync() => throw NeedsAgent();

    public Task<bool> MoveWindowToDesktopAsync(long windowHandle, Guid desktopId) => throw NeedsAgent();

    public Task<bool> SwitchToDesktopAsync(Guid desktopId) => throw NeedsAgent();

    public Task<IReadOnlyList<Project>> GetProjectsAsync() => throw NeedsAgent();

    public Task LaunchAsync(ProjectLaunchRequest request) => throw NeedsAgent();

    // ------------------------------------------------------------------ helpers

    /// <summary>WinRM's ERROR_WSMAN_SERVER_NOT_TRUSTED (0x803380E4); the message itself is translated, the code is not.</summary>
    private const uint ServerNotTrustedErrorCode = 0x803380E4;

    private static uint? ErrorCode(CimException exception) =>
        exception.ErrorData?.CimInstanceProperties["error_Code"]?.Value is uint code ? code : null;

    private static NotSupportedException NeedsAgent() => new("This needs the Projects Management agent on the server.");

    private List<CimInstance> Query(string cimNamespace, string query) =>
        Use(session => session.QueryInstances(cimNamespace, "WQL", query).ToList());

    /// <summary>Opens a CIM session with the stored login and turns connection problems into clear exceptions.</summary>
    private T Use<T>(Func<CimSession, T> action)
    {
        try
        {
            using var session = CimSession.Create(hostName, CreateOptions());
            return action(session);
        }
        catch (CimException ex) when (ex.NativeErrorCode == NativeErrorCode.AccessDenied)
        {
            throw new Win32Exception(5);
        }
        catch (CimException ex) when (ErrorCode(ex) == ServerNotTrustedErrorCode)
        {
            throw new ServerNotTrustedException(name, hostName, ex);
        }
        catch (CimException ex)
        {
            throw new ServerUnreachableException(name, protocol, ex);
        }
    }

    private CimSessionOptions CreateOptions()
    {
        CimSessionOptions options = protocol == ServerProtocol.Dcom ? new DComSessionOptions() : new WSManSessionOptions();

        if (credential is not null)
        {
            var password = new SecureString();
            foreach (var character in credential.Password)
            {
                password.AppendChar(character);
            }

            options.AddDestinationCredentials(new CimCredential(
                PasswordAuthenticationMechanism.Default, credential.Domain ?? "", credential.UserName, password));
        }

        return options;
    }

    /// <summary>Terminal Services calls go over RPC with the stored login (or your own account).</summary>
    private T WithTerminalServer<T>(Func<TerminalServer, T> action) =>
        ServerCredentials.Run(credential, () =>
        {
            using var server = TerminalServer.Open(hostName);
            return action(server);
        });

    /// <summary>MSFT_NetTCPConnection uses the same numbers as <see cref="TcpState"/>, plus 100 = "bound".</summary>
    private static TcpState ToTcpState(int value) => Enum.IsDefined((TcpState)value) ? (TcpState)value : TcpState.Unknown;

    private static int Int(CimInstance instance, string property) =>
        Convert.ToInt32(instance.CimInstanceProperties[property]?.Value ?? 0);

    private static string? Text(CimInstance instance, string property) =>
        instance.CimInstanceProperties[property]?.Value as string;
}
