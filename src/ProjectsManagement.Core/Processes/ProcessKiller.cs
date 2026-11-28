using System.ComponentModel;
using System.Diagnostics;

namespace ProjectsManagement.Core.Processes;

public enum KillOutcome
{
    Killed,
    NotRunning,
    AccessDenied,
    RefusedSystemProcess,
    RefusedSelf,
    Failed,
}

/// <summary>
/// What happened when killing a process. Contains data, not a sentence,
/// so the UI can describe it in the user's language.
/// </summary>
public sealed record KillResult(KillOutcome Outcome, int ProcessId, string? ProcessName = null, string? ErrorDetail = null)
{
    public bool Succeeded => Outcome is KillOutcome.Killed or KillOutcome.NotRunning;
}

public static class ProcessKiller
{
    private const int ErrorAccessDenied = 5;

    /// <summary>
    /// Terminates a process, and by default everything it started (e.g. a dev server's workers).
    /// Never throws: the result says what happened so the UI can show it.
    /// </summary>
    public static KillResult Kill(int processId, bool includeChildren = true)
    {
        if (processId is 0 or 4)
        {
            return new KillResult(KillOutcome.RefusedSystemProcess, processId);
        }

        if (processId == Environment.ProcessId)
        {
            return new KillResult(KillOutcome.RefusedSelf, processId);
        }

        string? name = null;
        try
        {
            using var process = Process.GetProcessById(processId);
            name = process.ProcessName;

            process.Kill(includeChildren);
            process.WaitForExit(TimeSpan.FromSeconds(3));

            return new KillResult(KillOutcome.Killed, processId, name);
        }
        catch (ArgumentException)
        {
            return new KillResult(KillOutcome.NotRunning, processId, name);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorAccessDenied)
        {
            return new KillResult(KillOutcome.AccessDenied, processId, name);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or AggregateException)
        {
            return new KillResult(KillOutcome.Failed, processId, name, ex.Message);
        }
    }
}
