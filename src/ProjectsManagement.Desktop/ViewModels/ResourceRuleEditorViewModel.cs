using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Resources;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Form data for the "Resource rule" dialog.</summary>
public partial class ResourceRuleEditorViewModel : ObservableObject
{
    private readonly int _id;

    /// <param name="rule">The rule to edit, or a prefilled new one (Id 0).</param>
    /// <param name="canChangeProgram">The program can be typed only when adding from the rule list.</param>
    public ResourceRuleEditorViewModel(ResourceRule rule, bool canChangeProgram)
    {
        _id = rule.Id;
        CanChangeProgram = canChangeProgram;
        ProcessName = rule.ProcessName;
        Priority = rule.Priority;
        EfficiencyMode = rule.EfficiencyMode;
        MemoryPriority = rule.MemoryPriority;
    }

    public bool CanChangeProgram { get; }

    public string DialogTitle => _id == 0 ? Strings.ResourceRule_AddTitle : Strings.ResourceRule_EditTitle;

    public IReadOnlyList<Choice<ProcessPriority?>> Priorities => ResourceChoices.PrioritiesOrUnchanged;

    public IReadOnlyList<Choice<MemoryPriority?>> MemoryPriorities => ResourceChoices.MemoryPrioritiesOrUnchanged;

    public IReadOnlyList<Choice<bool?>> EfficiencyModes => ResourceChoices.EfficiencyOrUnchanged;

    [ObservableProperty]
    public partial string ProcessName { get; set; }

    [ObservableProperty]
    public partial ProcessPriority? Priority { get; set; }

    [ObservableProperty]
    public partial bool? EfficiencyMode { get; set; }

    [ObservableProperty]
    public partial MemoryPriority? MemoryPriority { get; set; }

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(ProcessName))
        {
            return Strings.ResourceRule_ProgramRequired;
        }

        if (Priority is null && EfficiencyMode is null && MemoryPriority is null)
        {
            return Strings.ResourceRule_NothingSet;
        }

        return null;
    }

    public ResourceRule ToRule()
    {
        var name = ProcessName.Trim();
        return new ResourceRule
        {
            Id = _id,
            ProcessName = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name,
            Priority = Priority,
            EfficiencyMode = EfficiencyMode,
            MemoryPriority = MemoryPriority,
        };
    }
}
