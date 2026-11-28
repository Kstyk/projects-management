using System.Runtime.InteropServices;
using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Processes;

/// <summary>A running process with what is needed to tell which project it belongs to.</summary>
/// <param name="ExecutablePath">Full path of the .exe, or <c>null</c> when Windows does not allow reading it.</param>
/// <param name="CommandLine">Full command line, or <c>null</c> when Windows does not allow reading it.</param>
public sealed record ProcessInfo(int ProcessId, int ParentProcessId, string Name, string? ExecutablePath, string? CommandLine);

/// <summary>All processes of this computer with their parents and command lines.</summary>
public static class ProcessTree
{
    public static IReadOnlyList<ProcessInfo> Snapshot()
    {
        var snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.Th32csSnapProcess, 0);
        if (snapshot == -1)
        {
            return [];
        }

        try
        {
            var processes = new List<ProcessInfo>();
            var entry = new NativeMethods.ProcessEntry32 { Size = (uint)Marshal.SizeOf<NativeMethods.ProcessEntry32>() };

            for (var found = NativeMethods.Process32First(snapshot, ref entry); found; found = NativeMethods.Process32Next(snapshot, ref entry))
            {
                var processId = (int)entry.ProcessId;
                var (path, commandLine) = ReadDetails(processId);
                processes.Add(new ProcessInfo(processId, (int)entry.ParentProcessId, entry.ExeFile, path, commandLine));
            }

            return processes;
        }
        finally
        {
            NativeMethods.CloseHandle(snapshot);
        }
    }

    private static (string? Path, string? CommandLine) ReadDetails(int processId)
    {
        if (processId is 0 or 4)
        {
            return (null, null);
        }

        var handle = NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, false, processId);
        if (handle == 0)
        {
            return (null, null); // other users' or protected processes
        }

        try
        {
            return (ReadPath(handle), ReadCommandLine(handle));
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private static string? ReadPath(nint handle)
    {
        var buffer = new char[1024];
        var size = buffer.Length;
        return NativeMethods.QueryFullProcessImageName(handle, 0, buffer, ref size) ? new string(buffer, 0, size) : null;
    }

    private static string? ReadCommandLine(nint handle)
    {
        // First call asks for the size, second call fills the buffer.
        NativeMethods.NtQueryInformationProcess(handle, NativeMethods.ProcessCommandLineInformation, 0, 0, out var length);
        if (length <= 0)
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            if (NativeMethods.NtQueryInformationProcess(handle, NativeMethods.ProcessCommandLineInformation, buffer, length, out _) != 0)
            {
                return null;
            }

            var text = Marshal.PtrToStructure<NativeMethods.UnicodeString>(buffer);
            return Marshal.PtrToStringUni(text.Buffer, text.Length / sizeof(char));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
