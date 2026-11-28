using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;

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

public sealed record SessionMessage(string Title, string Message);

/// <summary>
/// A Windows error (e.g. 5 = access denied) from a session action on the agent.
/// The client rethrows it as <see cref="System.ComponentModel.Win32Exception"/> with the same code.
/// </summary>
public sealed record WindowsErrorResponse(int ErrorCode);

public enum LaunchError
{
    ProjectNotFound,
    ToolNotFound,
    FolderNotFound,
}

/// <summary>
/// Why opening a project or running a command failed on the agent. Sent as data so the
/// client can show the message in its own language, and rethrown there as the same exception.
/// </summary>
public sealed record LaunchFailure(LaunchError Error, string? ToolName = null, ShellKind? Shell = null, string? Folder = null, int? ProjectId = null)
{
    /// <returns>The failure for a known launch exception, or <c>null</c> for anything else.</returns>
    public static LaunchFailure? From(Exception exception) => exception switch
    {
        ProjectNotFoundException missing => new LaunchFailure(LaunchError.ProjectNotFound, ProjectId: missing.ProjectId),
        ToolNotFoundException missing => new LaunchFailure(LaunchError.ToolNotFound, missing.ToolName, missing.Shell),
        FolderNotFoundException missing => new LaunchFailure(LaunchError.FolderNotFound, Folder: missing.Folder),
        _ => null,
    };

    public Exception ToException() => Error switch
    {
        LaunchError.ProjectNotFound => new ProjectNotFoundException(ProjectId ?? 0),
        LaunchError.ToolNotFound => new ToolNotFoundException(ToolName ?? "", Shell),
        _ => new FolderNotFoundException(Folder ?? ""),
    };
}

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
    string? ProcessPath,
    int? ProjectId = null)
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
        port.ProcessPath,
        port.ProjectId);

    public PortEntry ToPortEntry() => new(
        Protocol,
        IPAddress.Parse(LocalAddress),
        LocalPort,
        RemoteAddress is null ? null : IPAddress.Parse(RemoteAddress),
        RemotePort,
        State,
        ProcessId,
        ProcessName,
        ProcessPath)
    {
        ProjectId = ProjectId,
    };
}
