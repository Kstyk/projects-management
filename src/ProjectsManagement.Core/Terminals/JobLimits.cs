namespace ProjectsManagement.Core.Terminals;

/// <summary>
/// Limits for everything started in one terminal tab together (the shell and all its children).
/// </summary>
/// <param name="MemoryLimitMegabytes">Above this, new memory requests fail: the program usually reports "out of memory" and stops.</param>
/// <param name="CpuLimitPercent">Share of the whole computer's CPU the tab may use, 1–100.</param>
public sealed record JobLimits(int? MemoryLimitMegabytes, int? CpuLimitPercent)
{
    public bool IsEmpty => MemoryLimitMegabytes is null && CpuLimitPercent is null;
}
