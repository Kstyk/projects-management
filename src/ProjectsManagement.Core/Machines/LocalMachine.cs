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
        | MachineCapabilities.Resources
        | (virtualDesktops.IsSupported ? MachineCapabilities.VirtualDesktops : MachineCapabilities.None);

    public Task ConnectAsync() => Task.CompletedTask;

    /// <summary>Ports, each tagged with the project its process belongs to (if any).</summary>
    public async Task<IReadOnlyList<PortEntry>> GetPortsAsync()
    {
        var ports = Task.Run(PortScanner.GetPorts);
        var projectByProcess = await MatchProjectsAsync();

        return (await ports)
            .Select(port => projectByProcess.TryGetValue(port.ProcessId, out var projectId) ? port with { ProjectId = projectId } : port)
            .ToList();
    }

    public Task<KillResult> KillProcessAsync(int processId) => Task.Run(() => ProcessKiller.Kill(processId));

    public async Task<IReadOnlyList<WindowEntry>> GetWindowsAsync()
    {
        var windows = Task.Run(WindowManager.GetWindows);
        var projectByProcess = await MatchProjectsAsync();
        var tagged = (await windows)
            .Select(window => projectByProcess.TryGetValue(window.ProcessId, out var projectId) ? window with { ProjectId = projectId } : window)
            .ToList();

        // Back on the caller's (UI) thread here: the virtual desktop API needs an STA thread.
        return virtualDesktops.AttachDesktops(tagged);
    }

    public Task<bool> FocusWindowAsync(long windowHandle) => Task.FromResult(WindowManager.Focus((nint)windowHandle));

    public Task<bool> MinimizeWindowAsync(long windowHandle) => Task.FromResult(WindowManager.Minimize((nint)windowHandle));

    public Task<bool> CloseWindowAsync(long windowHandle) => Task.FromResult(WindowManager.RequestClose((nint)windowHandle));

    public Task<IReadOnlyList<VirtualDesktopInfo>> GetDesktopsAsync() => Task.FromResult(virtualDesktops.GetDesktops());

    public Task<bool> MoveWindowToDesktopAsync(long windowHandle, Guid desktopId) =>
        Task.FromResult(virtualDesktops.MoveWindow((nint)windowHandle, desktopId));

    public Task<bool> SwitchToDesktopAsync(Guid desktopId) => Task.FromResult(virtualDesktops.SwitchTo(desktopId));

    /// <summary>Saved projects, each with the technologies found in its folder.</summary>
    public async Task<IReadOnlyList<Project>> GetProjectsAsync()
    {
        var savedProjects = await projects.GetAllAsync();

        await Task.Run(() =>
        {
            foreach (var project in savedProjects)
            {
                project.Technologies = [.. ProjectTechnologyDetector.Detect(project.Path)];
            }
        });

        return savedProjects;
    }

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

    public async Task<IReadOnlyList<SessionProcess>> GetSessionProcessesAsync()
    {
        var processes = Task.Run(TerminalServer.Local.GetProcesses);
        var projectByProcess = await MatchProjectsAsync();

        return (await processes)
            .Select(process => projectByProcess.TryGetValue(process.ProcessId, out var projectId) ? process with { ProjectId = projectId } : process)
            .ToList();
    }

    public Task DisconnectSessionAsync(int sessionId) => Task.Run(() => TerminalServer.Local.Disconnect(sessionId));

    public Task LogOffSessionAsync(int sessionId) => Task.Run(() => TerminalServer.Local.LogOff(sessionId));

    public Task SendSessionMessageAsync(int sessionId, string title, string message) =>
        Task.Run(() => TerminalServer.Local.SendMessage(sessionId, title, message));

    /// <summary>Process id → project id for every process that belongs to a saved project.</summary>
    private async Task<Dictionary<int, int>> MatchProjectsAsync()
    {
        var savedProjects = await projects.GetAllAsync();
        if (savedProjects.Count == 0)
        {
            return [];
        }

        return await Task.Run(() => ProjectProcessMatcher.Match(ProcessTree.Snapshot(), savedProjects, ProjectProcessHints.Snapshot()));
    }
}
