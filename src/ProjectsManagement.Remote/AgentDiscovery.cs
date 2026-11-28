using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ProjectsManagement.Remote;

/// <summary>A computer on the local network whose agent answered a discovery broadcast.</summary>
/// <param name="Address">IP address the answer came from, e.g. <c>192.168.1.20</c>.</param>
public sealed record DiscoveredAgent(string Name, string Address, int Port)
{
    /// <summary>What the user would type in the "Add computer" dialog.</summary>
    public string AddressWithPort => $"{Address}:{Port}";
}

/// <summary>
/// Finds agents on the local network without typing addresses.
/// The client broadcasts a short question on UDP; every running agent answers with its name and port.
/// </summary>
/// <remarks>
/// Only the name and the HTTPS port are revealed, both of which anyone on the network can already
/// see by connecting to the port. Pairing still needs the 6-digit code shown on the other computer.
/// Broadcasts do not cross routers, so this finds computers in the same network only (not over a VPN).
/// </remarks>
public static class AgentDiscovery
{
    /// <summary>UDP port the agents listen on for discovery questions.</summary>
    public const int Port = 47801;

    private const string Question = "ProjectsManagement/discover/1";

    private sealed record Answer(string Name, int Port);

    /// <summary>Asks the local network who is there and collects the answers for <paramref name="wait"/>.</summary>
    /// <param name="includeThisComputer">Also list this computer's own agent (useful for tests only).</param>
    public static async Task<IReadOnlyList<DiscoveredAgent>> FindAsync(TimeSpan wait, bool includeThisComputer = false, CancellationToken cancellationToken = default)
    {
        using var client = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        var question = Encoding.UTF8.GetBytes(Question);

        foreach (var target in BroadcastAddresses())
        {
            try
            {
                await client.SendAsync(question, new IPEndPoint(target, Port), cancellationToken);
            }
            catch (SocketException)
            {
                // A network that went down in the meantime; the others still get the question.
            }
        }

        var found = new Dictionary<string, DiscoveredAgent>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(wait);

        try
        {
            while (true)
            {
                var result = await client.ReceiveAsync(timeout.Token);
                if (TryReadAnswer(result.Buffer) is { } answer && (includeThisComputer || answer.Name != Environment.MachineName))
                {
                    var agent = new DiscoveredAgent(answer.Name, result.RemoteEndPoint.Address.ToString(), answer.Port);
                    // A computer with several network adapters answers once per adapter;
                    // the first answer came over the quickest route, so keep that one.
                    found.TryAdd($"{agent.Name}:{agent.Port}", agent);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Waited long enough.
        }

        return found.Values.OrderBy(agent => agent.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Answers discovery questions while the agent runs. Dispose to stop.</summary>
    public static IDisposable StartResponder(Func<int> agentPort)
    {
        var client = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        client.Client.Bind(new IPEndPoint(IPAddress.Any, Port));

        var stop = new CancellationTokenSource();
        _ = RespondAsync(client, agentPort, stop.Token);

        return new Responder(client, stop);
    }

    private static async Task RespondAsync(UdpClient client, Func<int> agentPort, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var request = await client.ReceiveAsync(cancellationToken);
                if (Encoding.UTF8.GetString(request.Buffer) != Question)
                {
                    continue;
                }

                var answer = JsonSerializer.SerializeToUtf8Bytes(new Answer(Environment.MachineName, agentPort()));
                await client.SendAsync(answer, request.RemoteEndPoint, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                // One bad packet or a vanished sender must not stop the responder.
            }
        }
    }

    private static Answer? TryReadAnswer(byte[] buffer)
    {
        try
        {
            return JsonSerializer.Deserialize<Answer>(buffer) is { Name.Length: > 0, Port: > 0 and <= 65535 } answer ? answer : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The broadcast address of every IPv4 network this computer is on, plus the global one.</summary>
    private static IEnumerable<IPAddress> BroadcastAddresses()
    {
        var addresses = new HashSet<IPAddress> { IPAddress.Broadcast };

        var networks = NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up
                && network.NetworkInterfaceType != NetworkInterfaceType.Loopback);

        foreach (var unicast in networks.SelectMany(network => network.GetIPProperties().UnicastAddresses))
        {
            if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.IPv4Mask is null)
            {
                continue;
            }

            var address = unicast.Address.GetAddressBytes();
            var mask = unicast.IPv4Mask.GetAddressBytes();
            var broadcast = new byte[4];
            for (var i = 0; i < 4; i++)
            {
                broadcast[i] = (byte)(address[i] | ~mask[i]);
            }

            addresses.Add(new IPAddress(broadcast));
        }

        return addresses;
    }

    private sealed class Responder(UdpClient client, CancellationTokenSource stop) : IDisposable
    {
        public void Dispose()
        {
            stop.Cancel();
            client.Dispose();
            stop.Dispose();
        }
    }
}
