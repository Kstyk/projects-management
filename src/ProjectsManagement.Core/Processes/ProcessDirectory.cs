using System.Diagnostics;
using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Processes;

/// <summary>
/// A snapshot of running processes, used to turn a PID into a name and an executable path.
/// Take a new snapshot for every refresh; Windows reuses PIDs.
/// </summary>
public sealed class ProcessDirectory
{
    private readonly Dictionary<int, string> _namesById;
    private readonly Dictionary<int, string?> _pathsById = [];

    private ProcessDirectory(Dictionary<int, string> namesById)
    {
        _namesById = namesById;
    }

    public static ProcessDirectory Snapshot()
    {
        var names = new Dictionary<int, string>();

        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                names[process.Id] = process.ProcessName;
            }
        }

        return new ProcessDirectory(names);
    }

    public string GetName(int processId) => processId switch
    {
        0 => "System Idle Process",
        4 => "System",
        _ => _namesById.GetValueOrDefault(processId, "(exited)"),
    };

    /// <summary>
    /// Full path of the executable, or <c>null</c> when Windows does not let us read it
    /// (typically processes owned by another user or by the system).
    /// </summary>
    public string? GetPath(int processId)
    {
        if (!_pathsById.TryGetValue(processId, out var path))
        {
            path = QueryExecutablePath(processId);
            _pathsById[processId] = path;
        }

        return path;
    }

    /// <summary>Path of one process without taking a snapshot of all of them.</summary>
    public static string? QueryExecutablePath(int processId)
    {
        if (processId is 0 or 4)
        {
            return null;
        }

        var handle = NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, false, processId);
        if (handle == 0)
        {
            return null;
        }

        try
        {
            var buffer = new char[1024];
            var size = buffer.Length;
            return NativeMethods.QueryFullProcessImageName(handle, 0, buffer, ref size)
                ? new string(buffer, 0, size)
                : null;
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }
}
