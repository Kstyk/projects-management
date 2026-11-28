using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ProjectsManagement.Core.Ports;

public enum PortProtocol
{
    Tcp,
    Udp,
}

/// <summary>One row of the "who is using which port" table.</summary>
public sealed record PortEntry(
    PortProtocol Protocol,
    IPAddress LocalAddress,
    int LocalPort,
    IPAddress? RemoteAddress,
    int? RemotePort,
    TcpState? State,
    int ProcessId,
    string ProcessName,
    string? ProcessPath)
{
    /// <summary>Project the owning process belongs to, when it can be told (see <c>ProjectProcessMatcher</c>).</summary>
    public int? ProjectId { get; init; }

    public bool IsIPv6 => LocalAddress.AddressFamily == AddressFamily.InterNetworkV6;

    /// <summary>UDP has no connection state, so every bound UDP port counts as listening.</summary>
    public bool IsListening => Protocol == PortProtocol.Udp || State == TcpState.Listen;

    /// <summary>Only a listening TCP socket can be a web server worth opening in the browser.</summary>
    public bool CanOpenInBrowser => Protocol == PortProtocol.Tcp && State == TcpState.Listen;

    /// <summary>PID 0 and 4 belong to the Windows kernel and can never be killed.</summary>
    public bool CanKill => ProcessId is not (0 or 4);

    public string ProtocolLabel => (Protocol, IsIPv6) switch
    {
        (PortProtocol.Tcp, false) => "TCP",
        (PortProtocol.Tcp, true) => "TCPv6",
        (PortProtocol.Udp, false) => "UDP",
        _ => "UDPv6",
    };

    public string StateLabel => State?.ToString() ?? "";

    public string Local => $"{FormatAddress(LocalAddress)}:{LocalPort}";

    public string Remote => RemoteAddress is null ? "" : $"{FormatAddress(RemoteAddress)}:{RemotePort}";

    private static string FormatAddress(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{address}]" : address.ToString();
}
