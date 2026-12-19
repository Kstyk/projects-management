namespace ProjectsManagement.Core.Resources;

/// <summary>
/// One program as a person sees it: all its processes together (Chrome is dozens of processes,
/// but one line here), with the RAM and CPU they use.
/// </summary>
/// <param name="Name">Executable name without ".exe", e.g. "chrome".</param>
/// <param name="MainProcessId">The oldest process of the program; its path names the program and its settings are shown.</param>
/// <param name="CpuPercent">Share of the whole computer's CPU, 0–100.</param>
/// <param name="IsInUserSession">Runs in a user session; programs in session 0 are Windows services.</param>
public sealed record AppUsage(
    string Name,
    int MainProcessId,
    IReadOnlyList<int> ProcessIds,
    long MemoryBytes,
    double CpuPercent,
    bool IsInUserSession);

/// <summary>Turns two snapshots of processes into CPU percentages and groups processes per program.</summary>
public sealed class ResourceMonitor
{
    private Dictionary<(int ProcessId, long StartTime), TimeSpan> _previousCpu = [];
    private DateTime _previousTimeUtc;

    /// <summary>
    /// Programs with their usage, most memory first. CPU is measured since the previous call,
    /// so the first call reports 0 % everywhere.
    /// </summary>
    public IReadOnlyList<AppUsage> Measure(IReadOnlyList<ProcessSample> processes, DateTime nowUtc)
    {
        var cpuPercent = CpuPercentSincePrevious(processes, nowUtc);
        return Group(processes, cpuPercent);
    }

    private Dictionary<int, double> CpuPercentSincePrevious(IReadOnlyList<ProcessSample> processes, DateTime nowUtc)
    {
        var elapsed = nowUtc - _previousTimeUtc;
        var capacity = elapsed.TotalSeconds * Environment.ProcessorCount;
        var result = new Dictionary<int, double>();

        foreach (var process in processes)
        {
            if (capacity > 0 && _previousCpu.TryGetValue((process.ProcessId, process.StartTime), out var previous))
            {
                var used = (process.CpuTime - previous).TotalSeconds;
                result[process.ProcessId] = Math.Clamp(used / capacity * 100, 0, 100);
            }
        }

        _previousCpu = processes.ToDictionary(process => (process.ProcessId, process.StartTime), process => process.CpuTime);
        _previousTimeUtc = nowUtc;
        return result;
    }

    /// <summary>Groups processes by executable name. Public for tests.</summary>
    public static IReadOnlyList<AppUsage> Group(IReadOnlyList<ProcessSample> processes, IReadOnlyDictionary<int, double> cpuPercent) =>
        processes
            .GroupBy(process => process.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var main = group.MinBy(process => process.StartTime)!;
                return new AppUsage(
                    main.Name,
                    main.ProcessId,
                    group.Select(process => process.ProcessId).ToList(),
                    group.Sum(process => process.MemoryBytes),
                    group.Sum(process => cpuPercent.GetValueOrDefault(process.ProcessId)),
                    main.SessionId != 0);
            })
            .OrderByDescending(app => app.MemoryBytes)
            .ToList();
}
