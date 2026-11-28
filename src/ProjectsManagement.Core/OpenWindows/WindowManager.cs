using ProjectsManagement.Core.Interop;
using ProjectsManagement.Core.Processes;

namespace ProjectsManagement.Core.OpenWindows;

/// <summary>Lists and controls top-level windows of other applications.</summary>
public static class WindowManager
{
    /// <summary>
    /// Top-level windows of other applications. Includes windows the shell currently hides
    /// (<see cref="WindowEntry.IsCloaked"/>); <c>VirtualDesktopService.AttachDesktops</c> sorts out
    /// which of them are on another virtual desktop and which are leftovers.
    /// </summary>
    public static IReadOnlyList<WindowEntry> GetWindows()
    {
        var processes = ProcessDirectory.Snapshot();
        var windows = new List<WindowEntry>();

        NativeMethods.EnumWindows((handle, _) =>
        {
            if (IsUserFacingWindow(handle))
            {
                NativeMethods.GetWindowThreadProcessId(handle, out var processId);

                if (processId != Environment.ProcessId)
                {
                    windows.Add(new WindowEntry(
                        handle.ToInt64(),
                        GetTitle(handle),
                        processId,
                        processes.GetName(processId),
                        processes.GetPath(processId),
                        NativeMethods.IsIconic(handle),
                        IsCloaked(handle)));
                }
            }

            return true; // keep enumerating
        }, 0);

        return windows
            .OrderBy(window => window.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(window => window.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Brings the window to the front, restoring it first if it is minimized.</summary>
    public static bool Focus(nint handle)
    {
        if (!NativeMethods.IsWindow(handle))
        {
            return false;
        }

        if (NativeMethods.IsIconic(handle))
        {
            NativeMethods.ShowWindow(handle, NativeMethods.SwRestore);
        }

        return NativeMethods.SetForegroundWindow(handle);
    }

    public static bool Minimize(nint handle) =>
        NativeMethods.IsWindow(handle) && NativeMethods.ShowWindow(handle, NativeMethods.SwMinimize);

    /// <summary>
    /// Asks the window to close, exactly like clicking its X button.
    /// The application may still show a "save changes?" prompt or ignore the request.
    /// </summary>
    public static bool RequestClose(nint handle) =>
        NativeMethods.IsWindow(handle) && NativeMethods.PostMessage(handle, NativeMethods.WmClose, 0, 0);

    /// <summary>
    /// Filters out the hundreds of invisible, tool and helper windows every Windows session has,
    /// keeping roughly what the taskbar shows.
    /// </summary>
    private static bool IsUserFacingWindow(nint handle)
    {
        if (!NativeMethods.IsWindowVisible(handle) || NativeMethods.GetWindowTextLength(handle) == 0)
        {
            return false;
        }

        if (NativeMethods.GetWindow(handle, NativeMethods.GwOwner) != 0)
        {
            return false; // dialogs and popups owned by another window
        }

        var extendedStyle = NativeMethods.GetWindowLong(handle, NativeMethods.GwlExStyle);
        return (extendedStyle & NativeMethods.WsExToolWindow) == 0;
    }

    /// <summary>
    /// "Cloaked" windows exist but the shell hides them: windows on another virtual desktop,
    /// but also leftovers such as suspended Store apps.
    /// </summary>
    private static bool IsCloaked(nint handle)
    {
        var hr = NativeMethods.DwmGetWindowAttribute(handle, NativeMethods.DwmwaCloaked, out var cloaked, sizeof(int));
        return hr == 0 && cloaked != 0;
    }

    private static string GetTitle(nint handle)
    {
        var length = NativeMethods.GetWindowTextLength(handle);
        var buffer = new char[length + 1];
        var copied = NativeMethods.GetWindowText(handle, buffer, buffer.Length);
        return new string(buffer, 0, copied);
    }
}
