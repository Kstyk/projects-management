using ProjectsManagement.Core.Resources;
using ProjectsManagement.Data;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Applies resource rules (priority, efficiency mode, memory priority) to programs as they start.
/// Windows forgets these settings when a program ends, so the app looks for new processes every few seconds.
/// Runs on a background thread for as long as the app runs, including in the notification area.
/// </summary>
public sealed class ResourceRuleService(ResourceRuleStore store) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

    private readonly ResourceRuleTracker _tracker = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IReadOnlyList<ResourceRule> _rules = [];

    public async Task StartAsync()
    {
        await ReloadAsync();
        _ = Task.Run(RunAsync);
    }

    /// <summary>Reads the rules again and applies them to everything running, e.g. after a rule was saved.</summary>
    public async Task ReloadAsync()
    {
        var rules = await store.GetAllAsync();
        await _lock.WaitAsync();
        try
        {
            _rules = rules;
            _tracker.Reset();
            ApplyToNewProcesses();
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _stop.Cancel();

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(_stop.Token))
            {
                await _lock.WaitAsync(_stop.Token);
                try
                {
                    ApplyToNewProcesses();
                }
                catch (Exception)
                {
                    // A failed round is retried on the next tick; nothing to show the user here.
                }
                finally
                {
                    _lock.Release();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    private void ApplyToNewProcesses()
    {
        if (_rules.Count == 0)
        {
            return;
        }

        foreach (var (process, rule) in _tracker.NewMatches(ProcessSampler.TakeAll(), _rules))
        {
            // Refused for system or other users' processes without admin rights; those are simply skipped.
            rule.ApplyTo(process.ProcessId);
        }
    }
}
