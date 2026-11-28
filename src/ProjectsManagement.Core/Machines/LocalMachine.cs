using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.VirtualDesktops;

namespace ProjectsManagement.Core.Machines;

/// <summary>The computer the app runs on.</summary>
public sealed class LocalMachine(VirtualDesktopService virtualDesktops, IProjectSource projects, ShellLauncher launcher) : IMachine
{
    public string DisplayName => Environment.MachineName;

    public string HostAddress => "localhost";

    public MachineCapabilities Capabilities =>
        MachineCapabilities.Ports
        | MachineCapabilities.Processes
        | MachineCapabilities.Windows
        | MachineCapabilities.Projects
        | MachineCapabilities.Sessions
        | (virtualDesktops.IsSupported ? MachineCapabilities.VirtualDesktops : MachineCapabilities.None);

    public Task ConnectAsync() => Task.CompletedTask;

    /// <summary>Ports, each tagged with the project its process belongs to (if any).</summary>
    public async Task<IReadOnlyList<PortEntry>> GetPortsAsync()
    {
        var savedProjects = await projects.GetAllAsync();

        return await Task.Run(() =>
        {
            var ports = PortScanner.GetPorts();
            if (savedProjects.Count == 0)
            {
                return ports;
            }

            var projectByProcess = ProjectProcessMatcher.Match(ProcessTree.Snapshot(), savedProjects);
            return (IReadOnlyList<PortEntry>)ports
                .Select(port => projectByProcess.TryGetValue(port.ProcessId, out var projectId) ? port with { ProjectId = projectId } : port)
                .ToList();
        });
    }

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

    public async Task<IReadOnlyList<Project>> GetProjectsAsync() => await projects.GetAllAsync();

    public async Task LaunchAsync(ProjectLaunchRequest request)
    {
        // Paths and command lines always come from this computer's own database, never from the request.
        var project = (await projects.GetAllAsync()).FirstOrDefault(p => p.Id == request.ProjectId)
            ?? throw new ProjectNotFoundException(request.ProjectId);

        switch (request.Kind)
        {
            case ProjectLaunchKind.Explorer:
                launcher.OpenInExplorer(project.Path);
                break;

            case ProjectLaunchKind.VisualStudioCode:
                launcher.OpenInVisualStudioCode(project.Path);
                break;

            case ProjectLaunchKind.Terminal:
                launcher.OpenTerminal(request.Shell ?? project.DefaultShell, project.Path);
                break;

            case ProjectLaunchKind.Command:
                var command = project.Commands.FirstOrDefault(c => c.Id == request.CommandId)
                    ?? throw new ProjectNotFoundException(request.ProjectId);
                launcher.RunCommand(command.Shell, command.ResolveWorkingDirectory(project.Path), command.CommandText);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Kind, "Unknown launch kind.");
        }

        await projects.MarkOpenedAsync(project.Id);
    }

    public Task<IReadOnlyList<SessionEntry>> GetSessionsAsync() => Task.Run(TerminalServer.Local.GetSessions);

    public Task<IReadOnlyList<SessionProcess>> GetSessionProcessesAsync() => Task.Run(TerminalServer.Local.GetProcesses);

    public Task DisconnectSessionAsync(int sessionId) => Task.Run(() => TerminalServer.Local.Disconnect(sessionId));

    public Task LogOffSessionAsync(int sessionId) => Task.Run(() => TerminalServer.Local.LogOff(sessionId));

    public Task SendSessionMessageAsync(int sessionId, string title, string message) =>
        Task.Run(() => TerminalServer.Local.SendMessage(sessionId, title, message));
}
