using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Resources;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// The "Resources" page: programs with the RAM and CPU they use, and the settings that decide
/// who gets them first (priority, efficiency mode, memory priority, graphics card).
/// </summary>
public partial class ResourcesViewModel(
    ResourceRuleStore ruleStore,
    ResourceRuleService ruleService,
    DialogService dialogs,
    Notifier notifier) : PageViewModel
{
    private readonly ResourceMonitor _monitor = new();
    private readonly Dictionary<string, AppResourceRow> _rows = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private List<ResourceRule> _rules = [];
    private bool _isRefreshing;

    public override string Title => Strings.Page_Resources;

    public override SymbolRegular Icon => SymbolRegular.DataUsage24;

    public override MachineCapabilities RequiredCapability => MachineCapabilities.Resources;

    public ObservableCollection<AppResourceRow> Apps { get; } = [];

    public IReadOnlyList<Choice<ProcessPriority?>> Priorities => ResourceChoices.Priorities;

    public IReadOnlyList<Choice<MemoryPriority?>> MemoryPriorities => ResourceChoices.MemoryPriorities;

    public IReadOnlyList<Choice<GpuChoice>> Gpus => ResourceChoices.Gpus;

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    /// <summary>Also list Windows services (session 0); changing them needs administrator rights.</summary>
    [ObservableProperty]
    public partial bool ShowServices { get; set; }

    [ObservableProperty]
    public partial bool AutoRefresh { get; set; } = true;

    [ObservableProperty]
    public partial string MemorySummary { get; set; } = "";

    [ObservableProperty]
    public partial double MemoryUsedPercent { get; set; }

    [ObservableProperty]
    public partial string CpuSummary { get; set; } = "";

    [ObservableProperty]
    public partial double CpuUsedPercent { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RulesButtonText))]
    public partial int RuleCount { get; set; }

    public string RulesButtonText => Strings.FormatResources_Rules(RuleCount);

    public override async Task OnActivatedAsync()
    {
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        await ReloadRulesAsync();
        await RefreshAsync();
        _timer.IsEnabled = AutoRefresh;
    }

    public override void OnDeactivated() => _timer.Stop();

    partial void OnAutoRefreshChanged(bool value) => _timer.IsEnabled = value;

    partial void OnSearchTextChanged(string value) => ShowRows();

    partial void OnShowServicesChanged(bool value) => ShowRows();

    private async void OnTick(object? sender, EventArgs e) => await RefreshAsync();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            var rules = _rules;
            var measured = await Task.Run(() => Measure(rules));
            Show(measured);
        }
        catch (Exception ex)
        {
            _timer.Stop();
            notifier.Error(Describe.Error(ex));
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    /// <summary>Moves the memory a program is not using right now to the page file.</summary>
    [RelayCommand]
    private async Task TrimAsync(AppResourceRow row)
    {
        var before = row.Usage.MemoryBytes;
        var ids = row.Usage.ProcessIds;
        var accepted = await Task.Run(() => ProcessControl.ForAll(ids, ProcessControl.TrimMemory));
        await RefreshAsync();

        if (accepted == 0)
        {
            notifier.Error(Strings.FormatResources_NoAccess(row.DisplayName));
            return;
        }

        var freed = Math.Max(0, before - row.Usage.MemoryBytes);
        notifier.Success(Strings.FormatResources_Trimmed(row.DisplayName, Describe.Bytes(freed)));
    }

    /// <summary>Opens the rule of a program, prefilled with what it has now when there is no rule yet.</summary>
    [RelayCommand]
    private async Task EditRuleAsync(AppResourceRow row)
    {
        var editor = row.Rule is { } rule
            ? new ResourceRuleEditorViewModel(rule, canChangeProgram: false)
            : new ResourceRuleEditorViewModel(
                new ResourceRule
                {
                    ProcessName = row.Name,
                    Priority = row.EfficiencyMode ? null : row.Priority,
                    EfficiencyMode = row.EfficiencyMode ? true : null,
                    MemoryPriority = row.MemoryPriority == Core.Resources.MemoryPriority.Normal ? null : row.MemoryPriority,
                },
                canChangeProgram: false);

        if (dialogs.EditResourceRule(editor))
        {
            await notifier.TryAsync(async () =>
            {
                await ruleStore.SaveAsync(editor.ToRule());
                await RulesChangedAsync();
            });
        }
    }

    [RelayCommand]
    private async Task ManageRulesAsync()
    {
        var rules = new ResourceRulesViewModel(ruleStore, dialogs, notifier);
        await rules.LoadAsync();
        dialogs.ShowResourceRules(rules);
        await RulesChangedAsync();
    }

    internal void ApplyPriority(AppResourceRow row, ProcessPriority priority) =>
        Apply(row, id => ProcessControl.SetPriority(id, priority));

    internal void ApplyEfficiencyMode(AppResourceRow row, bool enabled) =>
        Apply(row, id => ProcessControl.SetEfficiencyMode(id, enabled));

    internal void ApplyMemoryPriority(AppResourceRow row, MemoryPriority priority) =>
        Apply(row, id => ProcessControl.SetMemoryPriority(id, priority));

    internal async void ApplyGpu(AppResourceRow row, GpuChoice choice)
    {
        if (row.Path is not { } path)
        {
            return;
        }

        await notifier.TryAsync(() =>
        {
            GpuPreference.Set(path, choice);
            notifier.Success(Strings.FormatResources_GpuSaved(row.DisplayName));
            return Task.CompletedTask;
        });
    }

    // Called from a row when the user picks a value; async void is fine for this event-style callback.
    private async void Apply(AppResourceRow row, Func<int, bool> action)
    {
        var ids = row.Usage.ProcessIds;
        var accepted = await Task.Run(() => ProcessControl.ForAll(ids, action));
        if (accepted == 0)
        {
            notifier.Error(Strings.FormatResources_NoAccess(row.DisplayName));
        }
        else if (accepted < ids.Count)
        {
            notifier.Success(Strings.FormatResources_AppliedPartly(row.DisplayName, accepted, ids.Count));
        }

        await RefreshAsync();
    }

    private async Task RulesChangedAsync()
    {
        await ReloadRulesAsync();
        await ruleService.ReloadAsync();
        await RefreshAsync();
    }

    private async Task ReloadRulesAsync()
    {
        _rules = await ruleStore.GetAllAsync();
        RuleCount = _rules.Count;
    }

    /// <summary>Everything read from the system for one refresh. Runs on a background thread.</summary>
    private sealed record Measurement(
        IReadOnlyList<(AppUsage Usage, ProcessSettings Settings, GpuChoice Gpu, string? Path)> Apps,
        SystemMemory Memory);

    private Measurement Measure(IReadOnlyList<ResourceRule> rules)
    {
        var apps = _monitor.Measure(ProcessSampler.TakeAll(), DateTime.UtcNow);
        var result = apps
            .Select(app =>
            {
                var path = _rows.TryGetValue(app.Name, out var existing) ? existing.Path : ProcessDirectory.QueryExecutablePath(app.MainProcessId);
                var gpu = path is null ? GpuChoice.Default : GpuPreference.Get(path);
                return (app, ProcessControl.ReadSettings(app.MainProcessId), gpu, path);
            })
            .ToList();

        return new Measurement(result, SystemMemory.Read());
    }

    private void Show(Measurement measurement)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (usage, settings, gpu, path) in measurement.Apps)
        {
            seen.Add(usage.Name);
            if (!_rows.TryGetValue(usage.Name, out var row))
            {
                row = new AppResourceRow(usage.Name, DisplayNameOf(usage.Name, path), path, this);
                _rows[usage.Name] = row;
            }

            row.Update(usage, settings, gpu, _rules.FirstOrDefault(rule => rule.Matches(usage.Name)));
        }

        foreach (var gone in _rows.Keys.Where(name => !seen.Contains(name)).ToList())
        {
            _rows.Remove(gone);
        }

        var memory = measurement.Memory;
        MemoryUsedPercent = memory.TotalBytes > 0 ? memory.UsedBytes * 100.0 / memory.TotalBytes : 0;
        MemorySummary = Strings.FormatResources_MemorySummary(Describe.Bytes(memory.UsedBytes), Describe.Bytes(memory.TotalBytes), (int)MemoryUsedPercent);
        CpuUsedPercent = Math.Min(100, measurement.Apps.Sum(app => app.Usage.CpuPercent));
        CpuSummary = Strings.FormatResources_CpuSummary((int)Math.Round(CpuUsedPercent));

        ShowRows();
    }

    /// <summary>Filters the rows and puts them in order of memory, moving only what changed place.</summary>
    private void ShowRows()
    {
        var search = SearchText.Trim();
        var wanted = _rows.Values
            .Where(row => ShowServices || row.Usage.IsInUserSession)
            .Where(row => search.Length == 0
                || row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || row.DisplayName.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(row => row.Usage.MemoryBytes)
            .ToList();

        var wantedSet = wanted.ToHashSet();
        for (var index = Apps.Count - 1; index >= 0; index--)
        {
            if (!wantedSet.Contains(Apps[index]))
            {
                Apps.RemoveAt(index);
            }
        }

        for (var index = 0; index < wanted.Count; index++)
        {
            var current = Apps.IndexOf(wanted[index]);
            if (current < 0)
            {
                Apps.Insert(index, wanted[index]);
            }
            else if (current != index)
            {
                Apps.Move(current, index);
            }
        }
    }

    private static string DisplayNameOf(string name, string? path)
    {
        try
        {
            var description = path is null ? null : FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(description) ? name : description.Trim();
        }
        catch (Exception)
        {
            return name; // the file can be gone or unreadable; the name is good enough
        }
    }
}
