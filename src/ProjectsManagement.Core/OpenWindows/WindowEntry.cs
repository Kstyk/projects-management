namespace ProjectsManagement.Core.OpenWindows;

/// <summary>A top-level window, as it would appear in the Alt+Tab switcher.</summary>
/// <param name="Handle">The native window handle (HWND), kept as a number so it can travel over the network.</param>
/// <param name="IsCloaked">
/// The shell hides the window right now, e.g. because it is on another virtual desktop.
/// </param>
public sealed record WindowEntry(
    long Handle,
    string Title,
    int ProcessId,
    string ProcessName,
    string? ProcessPath,
    bool IsMinimized,
    bool IsCloaked = false)
{
    /// <summary>Virtual desktop the window is on. Filled in by <c>VirtualDesktopService.AttachDesktops</c>.</summary>
    public Guid? DesktopId { get; init; }

    /// <summary>The window is shown on every virtual desktop.</summary>
    public bool IsPinnedToAllDesktops { get; init; }

    /// <summary>Project the window's process belongs to, when it can be told (see <c>ProjectProcessMatcher</c>).</summary>
    public int? ProjectId { get; init; }
}
