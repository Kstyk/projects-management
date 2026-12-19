using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Resources;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// One program on the Resources page. Kept between refreshes (only its numbers change), so a dropdown
/// the user is using does not disappear. Choosing a value in a dropdown applies it to every process of the program.
/// </summary>
public sealed partial class AppResourceRow : ObservableObject
{
    private readonly ResourcesViewModel _page;
    private ProcessPriority? _priority;
    private bool _efficiencyMode;
    private MemoryPriority? _memoryPriority;
    private GpuChoice _gpu;

    public AppResourceRow(string name, string displayName, string? path, ResourcesViewModel page)
    {
        Name = name;
        DisplayName = displayName;
        Path = path;
        _page = page;
    }

    /// <summary>Executable name, e.g. "chrome".</summary>
    public string Name { get; }

    /// <summary>The program's own description, e.g. "Google Chrome"; the executable name when it has none.</summary>
    public string DisplayName { get; }

    public string? Path { get; }

    public bool CanChooseGpu => Path is not null;

    [ObservableProperty]
    public partial AppUsage Usage { get; private set; } = null!;

    [ObservableProperty]
    public partial string MemoryText { get; private set; } = "";

    [ObservableProperty]
    public partial string CpuText { get; private set; } = "";

    [ObservableProperty]
    public partial string ProcessCountText { get; private set; } = "";

    /// <summary>Settings could be read, so they can most likely be changed too (same access).</summary>
    [ObservableProperty]
    public partial bool CanControl { get; private set; }

    /// <summary>A rule sets this program's settings whenever it starts.</summary>
    [ObservableProperty]
    public partial ResourceRule? Rule { get; private set; }

    public bool HasRule => Rule is not null;

    public string RuleToolTip => Rule is null ? Strings.Resources_AddRule : Strings.FormatResources_RuleTip(ResourceChoices.Describe(Rule));

    public ProcessPriority? Priority
    {
        get => _priority;
        set
        {
            if (value is { } priority && value != _priority)
            {
                _priority = value;
                OnPropertyChanged();
                _page.ApplyPriority(this, priority);
            }
        }
    }

    public bool EfficiencyMode
    {
        get => _efficiencyMode;
        set
        {
            if (value != _efficiencyMode)
            {
                _efficiencyMode = value;
                OnPropertyChanged();
                _page.ApplyEfficiencyMode(this, value);
            }
        }
    }

    public MemoryPriority? MemoryPriority
    {
        get => _memoryPriority;
        set
        {
            if (value is { } memoryPriority && value != _memoryPriority)
            {
                _memoryPriority = value;
                OnPropertyChanged();
                _page.ApplyMemoryPriority(this, memoryPriority);
            }
        }
    }

    public GpuChoice Gpu
    {
        get => _gpu;
        set
        {
            if (value != _gpu)
            {
                _gpu = value;
                OnPropertyChanged();
                _page.ApplyGpu(this, value);
            }
        }
    }

    /// <summary>New numbers and the current settings, without applying anything.</summary>
    public void Update(AppUsage usage, ProcessSettings settings, GpuChoice gpu, ResourceRule? rule)
    {
        Usage = usage;
        MemoryText = Describe.Bytes(usage.MemoryBytes);
        CpuText = usage.CpuPercent >= 0.05 ? usage.CpuPercent.ToString("0.0") + " %" : "0 %";
        ProcessCountText = usage.ProcessIds.Count.ToString();
        CanControl = settings.Priority is not null;

        if (Rule != rule)
        {
            Rule = rule;
            OnPropertyChanged(nameof(HasRule));
            OnPropertyChanged(nameof(RuleToolTip));
        }

        SetSilently(ref _priority, settings.Priority, nameof(Priority));
        SetSilently(ref _efficiencyMode, settings.EfficiencyMode ?? false, nameof(EfficiencyMode));
        SetSilently(ref _memoryPriority, settings.MemoryPriority, nameof(MemoryPriority));
        SetSilently(ref _gpu, gpu, nameof(Gpu));
    }

    // Changes the shown value without applying it to the program (it already has it).
    private void SetSilently<T>(ref T field, T value, string propertyName)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            OnPropertyChanged(propertyName);
        }
    }
}
