namespace ProjectsManagement.Data.Remote;

/// <summary>How the app talks to a server that has no agent installed.</summary>
public enum ServerProtocol
{
    /// <summary>WS-Management (port 5985), the standard for Windows servers. Needs <c>winrm quickconfig</c> on the server.</summary>
    WinRM,

    /// <summary>Classic WMI over DCOM/RPC. Common inside domains; harder to get through firewalls.</summary>
    Dcom,
}

/// <summary>A Windows server managed without an agent: ports, processes and Remote Desktop sessions.</summary>
public class ServerConnection
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public required string HostName { get; set; }

    public ServerProtocol Protocol { get; set; } = ServerProtocol.WinRM;

    /// <summary><c>DOMAIN\user</c> or <c>user</c>; <c>null</c> means "use my Windows account" (domain).</summary>
    public string? UserName { get; set; }

    /// <summary>Password encrypted for the current Windows user (DPAPI); <c>null</c> with <see cref="UserName"/>.</summary>
    public byte[]? EncryptedPassword { get; set; }

    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
}
