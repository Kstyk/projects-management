using System.Runtime.InteropServices;

namespace ProjectsManagement.Core.Interop;

/// <summary>Process tree (parent of each process) and command lines.</summary>
internal static partial class NativeMethods
{
    public const uint Th32csSnapProcess = 0x00000002;
    public const int ProcessCommandLineInformation = 60;
    public const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExeFile;
    }

    /// <summary>UNICODE_STRING: a length in bytes and a pointer to the characters.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public nint Buffer;
    }

    // Toolhelp32 structs contain a fixed character array, which [LibraryImport] cannot marshal;
    // classic [DllImport] with CharSet.Unicode handles it.
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Process32First(nint snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Process32Next(nint snapshot, ref ProcessEntry32 entry);

    /// <summary>
    /// With <see cref="ProcessCommandLineInformation"/> (Windows 8.1+) returns the process' command line
    /// as a UNICODE_STRING followed by the characters. Needs only "query limited information" access.
    /// </summary>
    [LibraryImport("ntdll.dll")]
    public static partial int NtQueryInformationProcess(nint process, int informationClass, nint buffer, int length, out int returnLength);
}
