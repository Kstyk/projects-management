using ProjectsManagement.Core.Resources;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Dropdown items for resource settings, shared by the Resources page and the rule editor.</summary>
public static class ResourceChoices
{
    public static IReadOnlyList<Choice<ProcessPriority?>> Priorities { get; } =
    [
        new(ProcessPriority.High, Strings.Priority_High),
        new(ProcessPriority.AboveNormal, Strings.Priority_AboveNormal),
        new(ProcessPriority.Normal, Strings.Priority_Normal),
        new(ProcessPriority.BelowNormal, Strings.Priority_BelowNormal),
        new(ProcessPriority.Low, Strings.Priority_Low),
    ];

    public static IReadOnlyList<Choice<MemoryPriority?>> MemoryPriorities { get; } =
    [
        new(MemoryPriority.Normal, Strings.MemoryPriority_Normal),
        new(MemoryPriority.BelowNormal, Strings.MemoryPriority_BelowNormal),
        new(MemoryPriority.Medium, Strings.MemoryPriority_Medium),
        new(MemoryPriority.Low, Strings.MemoryPriority_Low),
        new(MemoryPriority.VeryLow, Strings.MemoryPriority_VeryLow),
    ];

    public static IReadOnlyList<Choice<GpuChoice>> Gpus { get; } =
    [
        new(GpuChoice.Default, Strings.Gpu_Default),
        new(GpuChoice.PowerSaving, Strings.Gpu_PowerSaving),
        new(GpuChoice.HighPerformance, Strings.Gpu_HighPerformance),
    ];

    /// <summary>For rules: "leave as it is" first, then the real values.</summary>
    public static IReadOnlyList<Choice<ProcessPriority?>> PrioritiesOrUnchanged { get; } =
        [new(null, Strings.Rule_Unchanged), .. Priorities];

    public static IReadOnlyList<Choice<MemoryPriority?>> MemoryPrioritiesOrUnchanged { get; } =
        [new(null, Strings.Rule_Unchanged), .. MemoryPriorities];

    public static IReadOnlyList<Choice<bool?>> EfficiencyOrUnchanged { get; } =
    [
        new(null, Strings.Rule_Unchanged),
        new(true, Strings.Efficiency_On),
        new(false, Strings.Efficiency_Off),
    ];

    public static string Describe(ResourceRule rule)
    {
        var parts = new List<string>();
        if (rule.EfficiencyMode is { } efficiency)
        {
            parts.Add(efficiency ? Strings.Efficiency_On : Strings.Efficiency_Off);
        }

        if (rule.Priority is { } priority)
        {
            parts.Add(Strings.FormatRule_PriorityPart(Priorities.First(choice => choice.Value == priority).Label));
        }

        if (rule.MemoryPriority is { } memory)
        {
            parts.Add(Strings.FormatRule_MemoryPart(MemoryPriorities.First(choice => choice.Value == memory).Label));
        }

        return string.Join(" · ", parts);
    }
}
