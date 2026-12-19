using System.Runtime.InteropServices;

namespace ProjectsManagement.Core.Interop;

/// <summary>Memory and CPU usage of processes, and the knobs that change how Windows treats them.</summary>
internal static partial class NativeMethods
{
    public const int SystemProcessInformation = 5;

    public const uint ProcessSetInformation = 0x0200;
    public const uint ProcessSetQuota = 0x0100;
    public const uint ProcessQueryInformation = 0x0400;

    // SetProcessInformation classes.
    public const int ProcessMemoryPriority = 0;
    public const int ProcessPowerThrottling = 4;

    public const uint ProcessPowerThrottlingCurrentVersion = 1;
    public const uint ProcessPowerThrottlingExecutionSpeed = 0x1;

    // Job object CPU limits.
    public const int JobObjectCpuRateControlInformation = 15;
    public const uint JobObjectCpuRateControlEnable = 0x1;
    public const uint JobObjectCpuRateControlHardCap = 0x4;
    public const uint JobObjectLimitJobMemory = 0x00000200;

    /// <summary>
    /// One entry of the list NtQuerySystemInformation(SystemProcessInformation) returns.
    /// Only the leading fields are declared; the entries are walked with <see cref="NextEntryOffset"/>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SystemProcessInformationEntry
    {
        public uint NextEntryOffset;
        public uint NumberOfThreads;
        public long WorkingSetPrivateSize; // what Task Manager shows as "Memory"
        public uint HardFaultCount;
        public uint NumberOfThreadsHighWatermark;
        public ulong CycleTime;
        public long CreateTime;
        public long UserTime;   // 100 ns units
        public long KernelTime; // 100 ns units
        public UnicodeString ImageName;
        public int BasePriority;
        public nint UniqueProcessId;
        public nint InheritedFromUniqueProcessId;
        public uint HandleCount;
        public uint SessionId;
        public nuint UniqueProcessKey;
        public nuint PeakVirtualSize;
        public nuint VirtualSize;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ProcessPowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryPriorityInformation
    {
        public uint MemoryPriority;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct JobObjectCpuRateControl
    {
        public uint ControlFlags;
        public uint CpuRate; // percent × 100
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [LibraryImport("ntdll.dll")]
    public static partial int NtQuerySystemInformation(int informationClass, nint buffer, int length, out int returnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial uint GetPriorityClass(nint process);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetPriorityClass(nint process, uint priorityClass);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetProcessInformation(nint process, int informationClass, nint information, int size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetProcessInformation(nint process, int informationClass, nint information, int size);

    [LibraryImport("kernel32.dll", EntryPoint = "K32EmptyWorkingSet", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EmptyWorkingSet(nint process);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [LibraryImport("kernel32.dll", EntryPoint = "SetInformationJobObject", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetJobCpuRate(nint job, int infoClass, ref JobObjectCpuRateControl info, int size);
}
