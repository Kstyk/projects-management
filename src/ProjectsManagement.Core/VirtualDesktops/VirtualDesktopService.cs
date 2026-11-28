using ProjectsManagement.Core.OpenWindows;
using WindowsDesktop;

namespace ProjectsManagement.Core.VirtualDesktops;

/// <summary>
/// Reads virtual desktops (Win+Tab) and moves windows between them.
/// </summary>
/// <remarks>
/// <para>
/// Windows only documents "which desktop is this window on". Listing desktops, switching and moving
/// other programs' windows use an undocumented API that changes between Windows builds; the
/// Slions.VirtualDesktop library adapts to it. Because of that, every call here treats a failure as
/// "feature not available" instead of crashing the app.
/// </para>
/// <para>Must be used from an STA thread, which in this app means the UI thread.</para>
/// </remarks>
public sealed class VirtualDesktopService
{
    private bool? _isSupported;

    /// <summary><c>false</c> when this Windows version is not supported by the library.</summary>
    public bool IsSupported => _isSupported ??= Probe();

    public IReadOnlyList<VirtualDesktopInfo> GetDesktops()
    {
        if (!IsSupported)
        {
            return [];
        }

        return Safely(() =>
        {
            var currentId = VirtualDesktop.Current.Id;
            return VirtualDesktop.GetDesktops()
                .Select((desktop, index) => new VirtualDesktopInfo(
                    desktop.Id,
                    index + 1,
                    string.IsNullOrWhiteSpace(desktop.Name) ? null : desktop.Name,
                    desktop.Id == currentId))
                .ToList();
        }, fallback: []);
    }

    /// <summary>
    /// Fills in <see cref="WindowEntry.DesktopId"/> and drops "ghost" windows,
    /// i.e. windows the shell hides that do not belong to another desktop.
    /// </summary>
    public IReadOnlyList<WindowEntry> AttachDesktops(IReadOnlyList<WindowEntry> windows)
    {
        if (!IsSupported)
        {
            // Without desktop information we cannot tell a hidden window from one on another desktop.
            return windows.Where(window => !window.IsCloaked).ToList();
        }

        return Safely(() =>
        {
            var currentId = VirtualDesktop.Current.Id;
            var result = new List<WindowEntry>();

            foreach (var window in windows)
            {
                var isPinned = VirtualDesktop.IsPinnedWindow((nint)window.Handle);
                var desktopId = isPinned ? (Guid?)null : VirtualDesktop.FromHwnd((nint)window.Handle)?.Id;

                if (WindowListing.ShouldList(window.IsCloaked, isPinned, desktopId, currentId))
                {
                    result.Add(window with { DesktopId = desktopId, IsPinnedToAllDesktops = isPinned });
                }
            }

            return result;
        }, fallback: windows.Where(window => !window.IsCloaked).ToList());
    }

    public bool MoveWindow(nint windowHandle, Guid desktopId) => Safely(() =>
    {
        var desktop = VirtualDesktop.FromId(desktopId);
        if (desktop is null)
        {
            return false;
        }

        VirtualDesktop.MoveToDesktop(windowHandle, desktop);
        return VirtualDesktop.FromHwnd(windowHandle)?.Id == desktopId;
    }, fallback: false);

    public bool SwitchTo(Guid desktopId) => Safely(() =>
    {
        var desktop = VirtualDesktop.FromId(desktopId);
        desktop?.Switch();
        return desktop is not null;
    }, fallback: false);

    private static bool Probe() => Safely(() => VirtualDesktop.IsSupported && VirtualDesktop.GetDesktops().Length > 0, fallback: false);

    // The library talks to an undocumented COM API; any exception from it means "not available right now".
    private static T Safely<T>(Func<T> action, T fallback)
    {
        try
        {
            return action();
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
