using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Resources;

namespace ProjectsManagement.Core.Health;

public enum FindingKind
{
    /// <summary>A process outside your projects listens on a typical development port (e.g. yesterday's node on 3000).</summary>
    ForeignPort,

    /// <summary>A project's own port (set in the project) is taken by something else, so the project would not start.</summary>
    ProjectPortTaken,

    /// <summary>The project folder is gone (deleted, moved, or on a drive that is not connected).</summary>
    MissingFolder,

    /// <summary>A built-in terminal keeps running without any output for a long time.</summary>
    ForgottenTerminal,

    /// <summary>One program holds a large share of the computer's RAM (e.g. a browser with many tabs).</summary>
    HighMemory,
}

/// <summary>Something worth tidying up, with what is needed to fix it. Texts are made by the UI.</summary>
public sealed record HealthFinding(
    FindingKind Kind,
    Project? Project = null,
    int? ProcessId = null,
    string? ProcessName = null,
    IReadOnlyList<int>? Ports = null,
    int? TerminalId = null,
    string? TerminalTitle = null,
    TimeSpan? Idle = null,
    AppUsage? App = null)
{
    /// <summary>A missing folder blocks the project; everything else only gets in the way.</summary>
    public bool IsProblem => Kind == FindingKind.MissingFolder;

    /// <summary>Fixed without asking anything more: killing a process or stopping a terminal.</summary>
    public bool CanFixAutomatically => Kind != FindingKind.MissingFolder;
}

/// <summary>A built-in terminal as the check sees it.</summary>
public sealed record RunningTerminal(int Id, string Title, int ProjectId, DateTime LastOutputUtc);

/// <param name="RunningProjectIds">Projects that listen on at least one port right now.</param>
public sealed record HealthReport(IReadOnlyList<HealthFinding> Findings, IReadOnlyList<int> RunningProjectIds)
{
    public int WarningCount => Findings.Count(finding => !finding.IsProblem);

    public int ProblemCount => Findings.Count(finding => finding.IsProblem);
}

/// <summary>
/// The "Przegląd" check: looks at projects, ports and terminals and lists what is worth tidying up.
/// Pure function of its inputs, so every rule is unit-tested.
/// </summary>
public static class HealthCheck
{
    /// <summary>A terminal silent for this long is probably forgotten.</summary>
    public static readonly TimeSpan ForgottenAfter = TimeSpan.FromHours(2);

    /// <summary>Ports dev servers and tools usually pick; foreign processes elsewhere are none of our business.</summary>
    public static bool IsDevelopmentPort(int port) => port is
        (>= 3000 and <= 3010) or 3333 or 4000 or 4173 or 4200 or 4321 or (>= 5000 and <= 5010) or (>= 5173 and <= 5180)
        or 5500 or 6006 or 7000 or (>= 8000 and <= 8010) or (>= 8080 and <= 8090) or 8443 or 8888 or 9000 or 9229
        or (>= 19000 and <= 19006) or 24678;

    /// <summary>Windows itself; never reported, it is not something a developer left running.</summary>
    private static readonly HashSet<string> SystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "svchost", "lsass", "services", "wininit", "spoolsv", "Idle",
    };

    /// <summary>A program using at least this share of all RAM is reported...</summary>
    public const double HighMemoryShare = 0.25;

    /// <summary>...but never below this, so small computers do not report every browser.</summary>
    public const long HighMemoryMinimumBytes = 1L * 1024 * 1024 * 1024;

    /// <param name="ignoredProcessIds">Processes the user chose to skip ("Pomiń") for now.</param>
    /// <param name="apps">Programs with their memory use; only for this computer, empty for others.</param>
    /// <param name="totalMemoryBytes">RAM of the computer the <paramref name="apps"/> run on.</param>
    public static HealthReport Run(
        IReadOnlyList<Project> projects,
        IReadOnlyList<PortEntry> ports,
        IReadOnlyList<RunningTerminal> terminals,
        DateTime nowUtc,
        IReadOnlySet<int>? ignoredProcessIds = null,
        IReadOnlyList<AppUsage>? apps = null,
        long totalMemoryBytes = 0)
    {
        var findings = new List<HealthFinding>();
        var ignored = ignoredProcessIds ?? new HashSet<int>();
        var projectsById = projects.ToDictionary(project => project.Id);

        var listening = ports
            .Where(port => port.Protocol == PortProtocol.Tcp && port.IsListening && port.CanKill)
            .Where(port => !SystemProcesses.Contains(port.ProcessName))
            .ToList();

        // A project's own port held by a process that is not the project.
        var reservedPorts = new Dictionary<int, Project>();
        foreach (var project in projects.Where(project => project.Port is not null))
        {
            reservedPorts.TryAdd(project.Port!.Value, project);
            var intruder = listening.FirstOrDefault(port => port.LocalPort == project.Port && port.ProjectId != project.Id);
            if (intruder is not null && !ignored.Contains(intruder.ProcessId))
            {
                findings.Add(new HealthFinding(
                    FindingKind.ProjectPortTaken,
                    project,
                    intruder.ProcessId,
                    intruder.ProcessName,
                    [project.Port.Value]));
            }
        }

        // Foreign processes on development ports, one finding per process.
        var foreign = listening
            .Where(port => port.ProjectId is null && IsDevelopmentPort(port.LocalPort) && !reservedPorts.ContainsKey(port.LocalPort))
            .Where(port => !ignored.Contains(port.ProcessId))
            .GroupBy(port => port.ProcessId);
        foreach (var process in foreign)
        {
            findings.Add(new HealthFinding(
                FindingKind.ForeignPort,
                ProcessId: process.Key,
                ProcessName: process.First().ProcessName,
                Ports: process.Select(port => port.LocalPort).Distinct().Order().ToList()));
        }

        findings.AddRange(projects
            .Where(project => !project.FolderExists)
            .Select(project => new HealthFinding(FindingKind.MissingFolder, project)));

        findings.AddRange(terminals
            .Where(terminal => nowUtc - terminal.LastOutputUtc >= ForgottenAfter)
            .Select(terminal => new HealthFinding(
                FindingKind.ForgottenTerminal,
                projectsById.GetValueOrDefault(terminal.ProjectId),
                TerminalId: terminal.Id,
                TerminalTitle: terminal.Title,
                Idle: nowUtc - terminal.LastOutputUtc)));

        if (apps is not null && totalMemoryBytes > 0)
        {
            var threshold = Math.Max(HighMemoryMinimumBytes, (long)(totalMemoryBytes * HighMemoryShare));
            findings.AddRange(apps
                .Where(app => app.IsInUserSession && app.MemoryBytes >= threshold && !ignored.Contains(app.MainProcessId))
                .Select(app => new HealthFinding(FindingKind.HighMemory, ProcessId: app.MainProcessId, ProcessName: app.Name, App: app)));
        }

        var running = listening
            .Where(port => port.ProjectId is { } id && projectsById.ContainsKey(id))
            .Select(port => port.ProjectId!.Value)
            .Distinct()
            .ToList();

        // Problems first, then the rest in a stable order.
        return new HealthReport(findings.OrderByDescending(finding => finding.IsProblem).ThenBy(finding => finding.Kind).ToList(), running);
    }
}
