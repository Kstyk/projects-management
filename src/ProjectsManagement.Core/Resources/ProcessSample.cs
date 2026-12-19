using System.ComponentModel;
using System.Runtime.InteropServices;
using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Resources;

/// <param name="Name">Executable name without ".exe", like the rest of the app shows it.</param>
/// <param name="StartTime">Together with the id identifies the process; Windows reuses ids.</param>
/// <param name="CpuTime">CPU time used since the process started, all cores together.</param>
/// <param name="MemoryBytes">Private working set: the RAM only this process uses (Task Manager's "Memory").</param>
public sealed record ProcessSample(
    int ProcessId,
    int ParentProcessId,
    string Name,
    long StartTime,
    TimeSpan CpuTime,
    long MemoryBytes,
    int SessionId);

/// <summary>Reads every running process with its CPU time and memory in a single system call.</summary>
public static class ProcessSampler
{
    public static IReadOnlyList<ProcessSample> TakeAll()
    {
        var size = 512 * 1024;
        while (true)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NativeMethods.NtQuerySystemInformation(NativeMethods.SystemProcessInformation, buffer, size, out var needed);
                if (status == NativeMethods.StatusInfoLengthMismatch)
                {
                    // Processes started in between; leave room for a few more.
                    size = Math.Max(size * 2, needed + 64 * 1024);
                    continue;
                }

                if (status != 0)
                {
                    throw new Win32Exception($"NtQuerySystemInformation failed with 0x{status:X8}.");
                }

                return Read(buffer);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    private static List<ProcessSample> Read(nint buffer)
    {
        var samples = new List<ProcessSample>();
        var offset = 0L;
        while (true)
        {
            var entryAddress = buffer + (nint)offset;
            var entry = Marshal.PtrToStructure<NativeMethods.SystemProcessInformationEntry>(entryAddress);
            var processId = (int)entry.UniqueProcessId;

            if (processId != 0) // skip "System Idle Process": its CPU time is the idle time
            {
                samples.Add(new ProcessSample(
                    processId,
                    (int)entry.InheritedFromUniqueProcessId,
                    NameOf(entry.ImageName),
                    entry.CreateTime,
                    TimeSpan.FromTicks(entry.UserTime + entry.KernelTime),
                    entry.WorkingSetPrivateSize,
                    (int)entry.SessionId));
            }

            if (entry.NextEntryOffset == 0)
            {
                return samples;
            }

            offset += entry.NextEntryOffset;
        }
    }

    private static string NameOf(NativeMethods.UnicodeString image)
    {
        if (image.Buffer == 0 || image.Length == 0)
        {
            return "System";
        }

        var name = Marshal.PtrToStringUni(image.Buffer, image.Length / 2);
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
