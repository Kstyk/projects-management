using System.Diagnostics;
using ProjectsManagement.Core.Health;
using ProjectsManagement.Core.Resources;

namespace ProjectsManagement.Core.Tests;

public sealed class ResourceTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    private static ProcessSample Sample(int id, string name, long start = 1, double cpuSeconds = 0, long memory = 100, int session = 1) =>
        new(id, 0, name, start, TimeSpan.FromSeconds(cpuSeconds), memory, session);

    [Fact]
    public void Sampler_sees_this_test_process_with_its_memory()
    {
        var self = ProcessSampler.TakeAll().Single(process => process.ProcessId == Environment.ProcessId);

        Assert.True(self.MemoryBytes > 0);
        Assert.Equal(Process.GetCurrentProcess().ProcessName, self.Name, ignoreCase: true);
    }

    [Fact]
    public void Processes_of_one_program_are_one_app_and_the_oldest_is_the_main_one()
    {
        var apps = ResourceMonitor.Group(
            [Sample(10, "chrome", start: 5, memory: 300), Sample(11, "Chrome", start: 2, memory: 200), Sample(20, "code", memory: 400)],
            new Dictionary<int, double> { [10] = 3, [11] = 2 });

        Assert.Equal(["chrome", "code"], apps.Select(app => app.Name.ToLowerInvariant()));
        var chrome = apps[0];
        Assert.Equal(500, chrome.MemoryBytes);
        Assert.Equal(5, chrome.CpuPercent);
        Assert.Equal(11, chrome.MainProcessId);
        Assert.Equal([10, 11], chrome.ProcessIds.Order());
    }

    [Fact]
    public void Cpu_percent_is_the_cpu_time_used_since_the_previous_measurement_over_all_cores()
    {
        var monitor = new ResourceMonitor();
        var start = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        monitor.Measure([Sample(1, "build", cpuSeconds: 10)], start);

        // One core busy for the whole second.
        var apps = monitor.Measure([Sample(1, "build", cpuSeconds: 11)], start.AddSeconds(1));

        Assert.Equal(100.0 / Environment.ProcessorCount, apps.Single().CpuPercent, precision: 3);
    }

    [Fact]
    public void A_reused_process_id_starts_its_cpu_count_from_zero()
    {
        var monitor = new ResourceMonitor();
        var start = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        monitor.Measure([Sample(1, "old", start: 1, cpuSeconds: 500)], start);

        var apps = monitor.Measure([Sample(1, "new", start: 2, cpuSeconds: 1)], start.AddSeconds(1));

        Assert.Equal(0, apps.Single().CpuPercent);
    }

    [Fact]
    public void Rule_tracker_reports_each_new_process_once_and_again_after_a_reset()
    {
        var tracker = new ResourceRuleTracker();
        ResourceRule[] rules = [new() { ProcessName = "Teams", EfficiencyMode = true }];
        ProcessSample[] running = [Sample(1, "teams"), Sample(2, "code")];

        Assert.Single(tracker.NewMatches(running, rules));
        Assert.Empty(tracker.NewMatches(running, rules));
        Assert.Single(tracker.NewMatches([.. running, Sample(3, "teams")], rules));

        tracker.Reset();
        Assert.Equal(2, tracker.NewMatches([.. running, Sample(3, "teams")], rules).Count);
    }

    [Fact]
    public void Gpu_choice_is_read_and_replaced_without_losing_other_settings()
    {
        Assert.Equal(GpuChoice.HighPerformance, GpuPreference.Parse("SwapEffectUpgradeEnable=1;GpuPreference=2;"));
        Assert.Equal(GpuChoice.Default, GpuPreference.Parse(null));

        Assert.Equal("GpuPreference=1;SwapEffectUpgradeEnable=1;", GpuPreference.WithChoice("SwapEffectUpgradeEnable=1;GpuPreference=2;", GpuChoice.PowerSaving));
        Assert.Equal("SwapEffectUpgradeEnable=1;", GpuPreference.WithChoice("GpuPreference=2;SwapEffectUpgradeEnable=1;", GpuChoice.Default));
        Assert.Equal("", GpuPreference.WithChoice("GpuPreference=2;", GpuChoice.Default));
    }

    [Fact]
    public void Priority_and_memory_settings_change_a_running_process()
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            Assert.True(ProcessControl.SetPriority(process.Id, ProcessPriority.BelowNormal));
            Assert.True(ProcessControl.SetMemoryPriority(process.Id, MemoryPriority.Low));
            Assert.True(ProcessControl.TrimMemory(process.Id));

            var settings = ProcessControl.ReadSettings(process.Id);
            Assert.Equal(ProcessPriority.BelowNormal, settings.Priority);
            Assert.Equal(MemoryPriority.Low, settings.MemoryPriority);

            Assert.True(ProcessControl.SetEfficiencyMode(process.Id, true));
            settings = ProcessControl.ReadSettings(process.Id);
            Assert.True(settings.EfficiencyMode);
            Assert.Equal(ProcessPriority.Low, settings.Priority);
        }
        finally
        {
            process.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public void Gone_process_is_reported_as_refused_not_as_an_exception()
    {
        Assert.False(ProcessControl.SetPriority(int.MaxValue - 1, ProcessPriority.High));
        Assert.Null(ProcessControl.ReadSettings(int.MaxValue - 1).Priority);
    }

    [Fact]
    public void Health_check_reports_a_program_using_a_large_share_of_ram_but_not_services()
    {
        AppUsage browser = new("chrome", 10, [10, 11], 5 * Gigabyte, 0, IsInUserSession: true);
        AppUsage small = new("code", 20, [20], 1 * Gigabyte, 0, IsInUserSession: true);
        AppUsage service = new("sqlservr", 30, [30], 6 * Gigabyte, 0, IsInUserSession: false);

        var report = HealthCheck.Run([], [], [], DateTime.UtcNow, apps: [browser, small, service], totalMemoryBytes: 16 * Gigabyte);

        var finding = Assert.Single(report.Findings);
        Assert.Equal(FindingKind.HighMemory, finding.Kind);
        Assert.Equal("chrome", finding.ProcessName);
        Assert.False(finding.IsProblem);

        var skipped = HealthCheck.Run([], [], [], DateTime.UtcNow, new HashSet<int> { 10 }, [browser], 16 * Gigabyte);
        Assert.Empty(skipped.Findings);
    }
}
