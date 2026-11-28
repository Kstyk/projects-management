using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using ProjectsManagement.Data;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Starts and stops this computer's agent according to the settings,
/// and holds what the UI shows about it (addresses, pairing code).
/// </summary>
public sealed class AgentHost(AgentServer server, PairingCodes pairingCodes, SettingsStore settings)
{
    private const string FirewallRuleName = "Projects Management agent";
    private const string DiscoveryFirewallRuleName = "Projects Management discovery";

    private IDisposable? _discoveryResponder;

    /// <summary>Raised on the UI thread after a new device has been paired.</summary>
    public event Action? DevicePaired;

    public bool IsRunning => server.IsRunning;

    public int Port => settings.Current.AgentPort;

    public PairingCodes PairingCodes => pairingCodes;

    /// <summary>Starts the agent if it is enabled in the settings; stops it otherwise.</summary>
    public async Task ApplySettingsAsync()
    {
        if (!settings.Current.AgentEnabled)
        {
            pairingCodes.Cancel();
            StopDiscoveryResponder();
            await server.StopAsync();
            return;
        }

        server.DevicePaired -= OnDevicePaired;
        server.DevicePaired += OnDevicePaired;

        var certificate = AgentCertificate.LoadOrCreate(AppDataPaths.DataFolder);
        await server.StartAsync(settings.Current.AgentPort, certificate);
        StartDiscoveryResponder();
    }

    public Task StopAsync()
    {
        StopDiscoveryResponder();
        return server.StopAsync();
    }

    /// <summary>Addresses other devices can use to reach this computer, e.g. <c>192.168.1.20:47800</c>.</summary>
    public IReadOnlyList<string> GetAddresses()
    {
        var hosts = NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up
                && network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(address => address.Address.ToString())
            .Prepend(Environment.MachineName)
            .Distinct();

        return hosts.Select(host => $"{host}:{Port}").ToList();
    }

    /// <summary>
    /// Allows incoming connections to the agent port (and discovery questions) on private networks only.
    /// Needs administrator rights, so Windows asks for confirmation.
    /// </summary>
    /// <returns><c>false</c> when the user declined the prompt.</returns>
    public bool AddFirewallRule()
    {
        var command =
            $"netsh advfirewall firewall delete rule name=\"{FirewallRuleName}\" & " +
            $"netsh advfirewall firewall add rule name=\"{FirewallRuleName}\" dir=in action=allow protocol=TCP localport={Port} profile=private & " +
            $"netsh advfirewall firewall delete rule name=\"{DiscoveryFirewallRuleName}\" & " +
            $"netsh advfirewall firewall add rule name=\"{DiscoveryFirewallRuleName}\" dir=in action=allow protocol=UDP localport={AgentDiscovery.Port} profile=private";

        try
        {
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c {command}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            process?.WaitForExit();
            return process?.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Lets other computers on the network find this one in "Add computer".
    /// Failing to listen (port taken by another copy) only means this computer is not found automatically.
    /// </summary>
    private void StartDiscoveryResponder()
    {
        if (_discoveryResponder is not null)
        {
            return;
        }

        try
        {
            _discoveryResponder = AgentDiscovery.StartResponder(() => settings.Current.AgentPort);
        }
        catch (SocketException)
        {
            _discoveryResponder = null;
        }
    }

    private void StopDiscoveryResponder()
    {
        _discoveryResponder?.Dispose();
        _discoveryResponder = null;
    }

    private void OnDevicePaired() => Application.Current.Dispatcher.InvokeAsync(() => DevicePaired?.Invoke());
}
