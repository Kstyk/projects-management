namespace ProjectsManagement.Data.Remote;

/// <summary>
/// A computer (or phone) that is allowed to control this one through the agent.
/// Only a hash of its access token is stored, so a copied database cannot be used to log in.
/// </summary>
public class PairedDevice
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>SHA-256 of the access token, as lowercase hex.</summary>
    public required string TokenHash { get; set; }

    public DateTime PairedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LastSeenAtUtc { get; set; }
}
