namespace ProjectsManagement.Data.Remote;

/// <summary>Another computer this app controls through its agent.</summary>
public class RemoteMachine
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Agent address, e.g. <c>https://192.168.1.20:47800</c>.</summary>
    public required string BaseUrl { get; set; }

    /// <summary>
    /// SHA-256 thumbprint of the agent's certificate, remembered when pairing.
    /// Later connections are refused if the agent presents a different certificate.
    /// </summary>
    public required string CertificateThumbprint { get; set; }

    /// <summary>Access token, encrypted for the current Windows user (DPAPI).</summary>
    public required byte[] EncryptedToken { get; set; }

    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
}
