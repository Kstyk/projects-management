using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.VirtualDesktops;

namespace ProjectsManagement.Core.Machines;

/// <summary>What a machine can do. The UI hides pages and buttons for anything missing.</summary>
[Flags]
public enum MachineCapabilities
{
    None = 0,
    Ports = 1 << 0,
    Processes = 1 << 1,
    Windows = 1 << 2,
    VirtualDesktops = 1 << 3,
    Projects = 1 << 4,
    Sessions = 1 << 5,

    /// <summary>Resource usage and control (priority, memory). Only this computer for now.</summary>
    Resources = 1 << 6,
}

/// <summary>
/// A computer the app manages: this one, or (later) another one reached over the network.
/// Pages talk to this interface, so the same screen works for every kind of machine.
/// </summary>
/// <remarks>Call from the UI thread; implementations switch to background threads themselves.</remarks>
public interface IMachine
{
    string DisplayName { get; }

    /// <summary>Host name used for links such as <c>http://host:port</c>.</summary>
    string HostAddress { get; }

    /// <summary>What the machine supports. Up to date after <see cref="ConnectAsync"/>.</summary>
    MachineCapabilities Capabilities { get; }

    /// <summary>
    /// Checks the machine can be reached and reads what it supports.
    /// Called before the user switches to the machine; throws when it is unreachable.
    /// </summary>
    Task ConnectAsync();

    Task<IReadOnlyList<PortEntry>> GetPortsAsync();

    Task<KillResult> KillProcessAsync(int processId);

    /// <summary>Open windows, with their virtual desktop filled in when desktops are supported.</summary>
    Task<IReadOnlyList<WindowEntry>> GetWindowsAsync();

    Task<bool> FocusWindowAsync(long windowHandle);

    Task<bool> MinimizeWindowAsync(long windowHandle);

    /// <summary>Asks the window to close, like clicking its X button.</summary>
    Task<bool> CloseWindowAsync(long windowHandle);

    Task<IReadOnlyList<VirtualDesktopInfo>> GetDesktopsAsync();

    Task<bool> MoveWindowToDesktopAsync(long windowHandle, Guid desktopId);

    Task<bool> SwitchToDesktopAsync(Guid desktopId);

    /// <summary>Projects saved on that machine, with their commands.</summary>
    Task<IReadOnlyList<Project>> GetProjectsAsync();

    /// <summary>
    /// Opens a project (terminal, Explorer, VS Code) or runs one of its saved commands.
    /// Windows open on that machine's screen.
    /// </summary>
    /// <exception cref="ProjectNotFoundException">The project or command does not exist there.</exception>
    /// <exception cref="Shells.ToolNotFoundException">The shell or editor is not installed there.</exception>
    /// <exception cref="Shells.FolderNotFoundException">The project folder does not exist there.</exception>
    Task LaunchAsync(ProjectLaunchRequest request);

    /// <summary>Console and Remote Desktop sessions.</summary>
    Task<IReadOnlyList<SessionEntry>> GetSessionsAsync();

    /// <summary>Processes of all sessions. Without administrator rights, only your own.</summary>
    Task<IReadOnlyList<SessionProcess>> GetSessionProcessesAsync();

    /// <exception cref="System.ComponentModel.Win32Exception">E.g. access denied (5).</exception>
    Task DisconnectSessionAsync(int sessionId);

    /// <exception cref="System.ComponentModel.Win32Exception">E.g. access denied (5).</exception>
    Task LogOffSessionAsync(int sessionId);

    /// <summary>Shows a message box on the session's screen.</summary>
    /// <exception cref="System.ComponentModel.Win32Exception">E.g. access denied (5).</exception>
    Task SendSessionMessageAsync(int sessionId, string title, string message);
}

public static class MachineExtensions
{
    public static bool Supports(this IMachine machine, MachineCapabilities capability) =>
        (machine.Capabilities & capability) == capability;
}
