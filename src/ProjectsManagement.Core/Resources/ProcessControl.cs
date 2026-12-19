using System.Runtime.InteropServices;
using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Resources;

/// <summary>CPU priority, as in Task Manager's "Set priority". Values are the Win32 priority classes.</summary>
public enum ProcessPriority : uint
{
    Low = 0x40,          // IDLE_PRIORITY_CLASS
    BelowNormal = 0x4000,
    Normal = 0x20,
    AboveNormal = 0x8000,
    High = 0x80,
}

/// <summary>
/// Which programs lose RAM first when it runs short. Lower means its memory is taken
/// (moved to the page file) before that of programs with a higher priority.
/// </summary>
public enum MemoryPriority : uint
{
    VeryLow = 1,
    Low = 2,
    Medium = 3,
    BelowNormal = 4,
    Normal = 5,
}

/// <summary>The current settings of a process; <c>null</c> where it could not be read (no access).</summary>
public sealed record ProcessSettings(ProcessPriority? Priority, bool? EfficiencyMode, MemoryPriority? MemoryPriority);

/// <summary>
/// Changes how Windows treats a running process. Every setting lasts until the process ends.
/// Each call returns <c>false</c> when the process is gone or belongs to another user / the system
/// (that needs administrator rights).
/// </summary>
public static class ProcessControl
{
    public static bool SetPriority(int processId, ProcessPriority priority) =>
        With(processId, NativeMethods.ProcessSetInformation, process => NativeMethods.SetPriorityClass(process, (uint)priority));

    /// <summary>
    /// Task Manager's "Efficiency mode": the process runs on slower, power-saving cores at the lowest priority.
    /// Turning it off brings back normal priority.
    /// </summary>
    public static bool SetEfficiencyMode(int processId, bool enabled) =>
        With(processId, NativeMethods.ProcessSetInformation, process =>
        {
            var state = new NativeMethods.ProcessPowerThrottlingState
            {
                Version = NativeMethods.ProcessPowerThrottlingCurrentVersion,
                ControlMask = NativeMethods.ProcessPowerThrottlingExecutionSpeed,
                StateMask = enabled ? NativeMethods.ProcessPowerThrottlingExecutionSpeed : 0,
            };

            return SetInformation(process, NativeMethods.ProcessPowerThrottling, state)
                && NativeMethods.SetPriorityClass(process, (uint)(enabled ? ProcessPriority.Low : ProcessPriority.Normal));
        });

    public static bool SetMemoryPriority(int processId, MemoryPriority priority) =>
        With(processId, NativeMethods.ProcessSetInformation, process =>
            SetInformation(process, NativeMethods.ProcessMemoryPriority, new NativeMethods.MemoryPriorityInformation { MemoryPriority = (uint)priority }));

    /// <summary>
    /// Moves the memory the process is not using right now to the page file, freeing RAM at once.
    /// The process keeps working; it reads the memory back (a bit slower) when it needs it.
    /// </summary>
    public static bool TrimMemory(int processId) =>
        With(processId, NativeMethods.ProcessQueryLimitedInformation | NativeMethods.ProcessSetQuota, NativeMethods.EmptyWorkingSet);

    public static ProcessSettings ReadSettings(int processId)
    {
        var process = NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, false, processId);
        if (process == 0)
        {
            return new ProcessSettings(null, null, null);
        }

        try
        {
            var priorityClass = NativeMethods.GetPriorityClass(process);
            ProcessPriority? priority = Enum.IsDefined(typeof(ProcessPriority), priorityClass) ? (ProcessPriority)priorityClass : null;

            bool? efficiency = TryGetInformation<NativeMethods.ProcessPowerThrottlingState>(
                process,
                NativeMethods.ProcessPowerThrottling,
                new NativeMethods.ProcessPowerThrottlingState { Version = NativeMethods.ProcessPowerThrottlingCurrentVersion },
                out var throttling)
                ? (throttling.StateMask & NativeMethods.ProcessPowerThrottlingExecutionSpeed) != 0
                : null;

            MemoryPriority? memoryPriority = TryGetInformation<NativeMethods.MemoryPriorityInformation>(
                process, NativeMethods.ProcessMemoryPriority, default, out var memory)
                && Enum.IsDefined(typeof(MemoryPriority), memory.MemoryPriority)
                ? (MemoryPriority)memory.MemoryPriority
                : null;

            return new ProcessSettings(priority, efficiency, memoryPriority);
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }

    /// <summary>Applies an action to every process of a program; returns how many accepted it.</summary>
    public static int ForAll(IEnumerable<int> processIds, Func<int, bool> action) => processIds.Count(action);

    private static bool With(int processId, uint access, Func<nint, bool> action)
    {
        var process = NativeMethods.OpenProcess(access, false, processId);
        if (process == 0)
        {
            return false;
        }

        try
        {
            return action(process);
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }

    private static bool SetInformation<T>(nint process, int informationClass, T value)
        where T : struct
    {
        var size = Marshal.SizeOf<T>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(value, buffer, false);
            return NativeMethods.SetProcessInformation(process, informationClass, buffer, size);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool TryGetInformation<T>(nint process, int informationClass, T input, out T value)
        where T : struct
    {
        var size = Marshal.SizeOf<T>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(input, buffer, false);
            if (NativeMethods.GetProcessInformation(process, informationClass, buffer, size))
            {
                value = Marshal.PtrToStructure<T>(buffer);
                return true;
            }

            value = default;
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
