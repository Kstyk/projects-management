namespace ProjectsManagement.Data;

/// <summary>
/// A name the user gave a window inside this app, e.g. "Work" for one of several Chrome windows.
/// Windows have no lasting identity, so the name is tied to the window handle and its process:
/// it lives as long as that window does.
/// </summary>
public class WindowName
{
    public int Id { get; set; }

    /// <summary>Which machine the window is on, see <c>WindowNameStore</c> callers.</summary>
    public required string MachineKey { get; set; }

    public long Handle { get; set; }

    public int ProcessId { get; set; }

    public required string Name { get; set; }

    /// <summary>Last time the window was on the list; names of windows gone for long are removed.</summary>
    public DateTime LastSeenUtc { get; set; }
}
