namespace ProjectsManagement.Core.OpenWindows;

/// <summary>Decides which windows belong in the "Open windows" list.</summary>
public static class WindowListing
{
    /// <summary>
    /// The shell "cloaks" (hides) windows for two very different reasons: they sit on another
    /// virtual desktop (real windows, show them) or they are leftovers such as suspended Store apps
    /// (ghosts, hide them). The desktop a window belongs to tells the two apart.
    /// </summary>
    /// <param name="isCloaked">The shell hides the window right now.</param>
    /// <param name="isPinned">The window is shown on all desktops.</param>
    /// <param name="desktopId">Desktop the window belongs to, if any.</param>
    /// <param name="currentDesktopId">Desktop the user is looking at.</param>
    public static bool ShouldList(bool isCloaked, bool isPinned, Guid? desktopId, Guid currentDesktopId)
    {
        if (!isCloaked || isPinned)
        {
            return true;
        }

        // Hidden although it belongs to the visible desktop (or to none): a ghost.
        return desktopId is { } id && id != Guid.Empty && id != currentDesktopId;
    }
}
