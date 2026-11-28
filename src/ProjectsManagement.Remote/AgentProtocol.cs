using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;

namespace ProjectsManagement.Remote;

/// <summary>
/// Everything the agent and its clients must agree on: JSON settings, message shapes and helpers.
/// Changing anything here changes the network protocol, so keep it backwards compatible.
/// </summary>
public static class AgentProtocol
{
    public static JsonSerializerOptions JsonOptions { get; } = Configure(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    /// <summary>SHA-256 fingerprint of a certificate, used to recognise an agent we paired with.</summary>
    public static string Thumbprint(X509Certificate certificate) =>
        Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));
}

public sealed record PairRequest(string Code, string DeviceName);

public sealed record PairResponse(string Token, string MachineName);

public sealed record MachineInfo(string Name, MachineCapabilities Capabilities);

/// <summary>
/// <see cref="PortEntry"/> as sent over the network: addresses as text, since
/// <see cref="IPAddress"/> has no JSON representation.
/// </summary>
public sealed record PortDto(
    PortProtocol Protocol,
    string LocalAddress,
    int LocalPort,
    string? RemoteAddress,
    int? RemotePort,
    TcpState? State,
    int ProcessId,
    string ProcessName,
    string? ProcessPath)
{
    public static PortDto From(PortEntry port) => new(
        port.Protocol,
        port.LocalAddress.ToString(),
        port.LocalPort,
        port.RemoteAddress?.ToString(),
        port.RemotePort,
        port.State,
        port.ProcessId,
        port.ProcessName,
        port.ProcessPath);

    public PortEntry ToPortEntry() => new(
        Protocol,
        IPAddress.Parse(LocalAddress),
        LocalPort,
        RemoteAddress is null ? null : IPAddress.Parse(RemoteAddress),
        RemotePort,
        State,
        ProcessId,
        ProcessName,
        ProcessPath);
}
