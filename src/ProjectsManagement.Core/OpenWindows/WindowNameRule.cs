namespace ProjectsManagement.Core.OpenWindows;

/// <summary>
/// Names every window that fits, e.g. "Chrome windows whose title contains Gmail" = "Work".
/// Unlike a name given to one window, a rule keeps working after the program is restarted.
/// </summary>
public class WindowNameRule
{
    public int Id { get; set; }

    /// <summary>Process name without ".exe" (e.g. "chrome"); <c>null</c> matches every program.</summary>
    public string? ProcessName { get; set; }

    /// <summary>Text the window title must contain, ignoring letter case.</summary>
    public required string TitleContains { get; set; }

    public required string Name { get; set; }

    public bool Matches(string processName, string title) =>
        (ProcessName is null || string.Equals(ProcessName, processName, StringComparison.OrdinalIgnoreCase))
        && title.Contains(TitleContains, StringComparison.CurrentCultureIgnoreCase);
}

/// <summary>Picks the rule that names a window.</summary>
public static class WindowNaming
{
    /// <summary>
    /// The most specific matching rule wins: one tied to a program beats one for every program,
    /// then the longer title text wins (so "Gmail - Work" beats "Gmail"). Returns <c>null</c> when none fits.
    /// </summary>
    public static WindowNameRule? FindRule(IEnumerable<WindowNameRule> rules, string processName, string title) =>
        rules
            .Where(rule => rule.Matches(processName, title))
            .OrderByDescending(rule => rule.ProcessName is not null)
            .ThenByDescending(rule => rule.TitleContains.Length)
            .ThenBy(rule => rule.Id)
            .FirstOrDefault();
}
