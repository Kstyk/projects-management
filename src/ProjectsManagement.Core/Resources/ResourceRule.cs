namespace ProjectsManagement.Core.Resources;

/// <summary>
/// Settings applied automatically to a program every time it starts, e.g.
/// "Teams: efficiency mode, low memory priority". <c>null</c> means "leave as it is".
/// </summary>
public class ResourceRule
{
    public int Id { get; set; }

    /// <summary>Executable name without ".exe", e.g. "chrome".</summary>
    public required string ProcessName { get; set; }

    public ProcessPriority? Priority { get; set; }

    public bool? EfficiencyMode { get; set; }

    public MemoryPriority? MemoryPriority { get; set; }

    public bool Matches(string processName) => string.Equals(ProcessName, processName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Applies the rule to one process; returns <c>false</c> when any setting was refused.
    /// Efficiency mode comes first because it also changes the priority.
    /// </summary>
    public bool ApplyTo(int processId)
    {
        var succeeded = true;
        if (EfficiencyMode is { } efficiency)
        {
            succeeded &= ProcessControl.SetEfficiencyMode(processId, efficiency);
        }

        if (Priority is { } priority)
        {
            succeeded &= ProcessControl.SetPriority(processId, priority);
        }

        if (MemoryPriority is { } memoryPriority)
        {
            succeeded &= ProcessControl.SetMemoryPriority(processId, memoryPriority);
        }

        return succeeded;
    }
}

/// <summary>Decides which processes still need their rule applied.</summary>
public sealed class ResourceRuleTracker
{
    // Processes already handled, by id and start time (ids are reused).
    private HashSet<(int ProcessId, long StartTime)> _handled = [];

    /// <summary>
    /// New processes that match a rule since the last call. Processes that ended are forgotten,
    /// so the list of handled ones does not grow forever.
    /// </summary>
    public IReadOnlyList<(ProcessSample Process, ResourceRule Rule)> NewMatches(
        IReadOnlyList<ProcessSample> processes,
        IReadOnlyList<ResourceRule> rules)
    {
        var current = processes.Select(process => (process.ProcessId, process.StartTime)).ToHashSet();
        var matches = new List<(ProcessSample, ResourceRule)>();

        foreach (var process in processes)
        {
            if (_handled.Contains((process.ProcessId, process.StartTime)))
            {
                continue;
            }

            var rule = rules.FirstOrDefault(candidate => candidate.Matches(process.Name));
            if (rule is not null)
            {
                matches.Add((process, rule));
            }
        }

        _handled.IntersectWith(current);
        _handled.UnionWith(matches.Select(match => (match.Item1.ProcessId, match.Item1.StartTime)));
        return matches;
    }

    /// <summary>Applies rules again to everything running, e.g. after a rule was changed.</summary>
    public void Reset() => _handled = [];
}
