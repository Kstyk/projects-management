using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.VirtualDesktops;

namespace ProjectsManagement.Core.Machines;

/// <summary>The computer the app runs on.</summary>
public sealed class LocalMachine(VirtualDesktopService virtualDesktops) : IMachine
{
    public string DisplayName => Environment.MachineName;

    public string HostAddress => "localhost";

    public MachineCapabilities Capabilities =>
        MachineCapabilities.Ports
        | MachineCapabilities.Processes
        | MachineCapabilities.Windows
        | (virtualDesktops.IsSupported ? MachineCapabilities.VirtualDesktops : MachineCapabilities.None);

    public Task ConnectAsync() => Task.CompletedTask;

    public Task<IReadOnlyList<PortEntry>> GetPortsAsync() => Task.Run(PortScanner.GetPorts);

    public Task<KillResult> KillProcessAsync(int processId) => Task.Run(() => ProcessKiller.Kill(processId));

    public async Task<IReadOnlyList<WindowEntry>> GetWindowsAsync()
    {
        var windows = await Task.Run(WindowManager.GetWindows);

        // Back on the caller's (UI) thread here: the virtual desktop API needs an STA thread.
        return virtualDesktops.AttachDesktops(windows);
    }

    public Task<bool> FocusWindowAsync(long windowHandle) => Task.FromResult(WindowManager.Focus((nint)windowHandle));

    public Task<bool> MinimizeWindowAsync(long windowHandle) => Task.FromResult(WindowManager.Minimize((nint)windowHandle));

    public Task<bool> CloseWindowAsync(long windowHandle) => Task.FromResult(WindowManager.RequestClose((nint)windowHandle));

    public Task<IReadOnlyList<VirtualDesktopInfo>> GetDesktopsAsync() => Task.FromResult(virtualDesktops.GetDesktops());

    public Task<bool> MoveWindowToDesktopAsync(long windowHandle, Guid desktopId) =>
        Task.FromResult(virtualDesktops.MoveWindow((nint)windowHandle, desktopId));

    public Task<bool> SwitchToDesktopAsync(Guid desktopId) => Task.FromResult(virtualDesktops.SwitchTo(desktopId));
}
