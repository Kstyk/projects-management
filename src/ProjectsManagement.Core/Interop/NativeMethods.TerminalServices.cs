using System.Runtime.InteropServices;

namespace ProjectsManagement.Core.Interop;

/// <summary>
/// Windows Terminal Services (wtsapi32.dll): sessions of users logged in at the console
/// or over Remote Desktop, and their processes. Works for this computer and, with the
/// right permissions, for a remote server.
/// </summary>
internal static partial class NativeMethods
{
    /// <summary>"This computer" for every WTS function that takes a server handle.</summary>
    public static readonly nint WtsCurrentServerHandle = 0;

    public const uint WtsAnySession = 0xFFFFFFFE;
    public const int WtsSessionInfo = 24; // WTS_INFO_CLASS.WTSSessionInfo

    public enum WtsTypeClass
    {
        ProcessInfoLevel1 = 1,
        SessionInfoLevel1 = 2,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WtsSessionInfo1
    {
        public uint ExecEnvId;
        public int State;
        public uint SessionId;
        public nint SessionName;
        public nint HostName;
        public nint UserName;
        public nint DomainName;
        public nint FarmName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WtsProcessInfoEx
    {
        public uint SessionId;
        public uint ProcessId;
        public nint ProcessName;
        public nint UserSid;
        public uint NumberOfThreads;
        public uint HandleCount;
        public uint PagefileUsage;
        public uint PeakPagefileUsage;
        public uint WorkingSetSize;
        public uint PeakWorkingSetSize;
        public long UserTime;
        public long KernelTime;
    }

    /// <summary>
    /// The time fields of WTSINFOW. Times are FILETIMEs (UTC, 100 ns ticks since 1601); 0 means "not set".
    /// </summary>
    /// <remarks>
    /// Explicit offsets because the struct starts with fixed-size character arrays
    /// (8 DWORDs = 32 bytes, then WCHAR[32] + WCHAR[17] + WCHAR[21] = 140 bytes, padded to 176).
    /// </remarks>
    [StructLayout(LayoutKind.Explicit, Size = 216)]
    public struct WtsInfo
    {
        [FieldOffset(0)] public int State;
        [FieldOffset(4)] public uint SessionId;
        [FieldOffset(176)] public long ConnectTime;
        [FieldOffset(184)] public long DisconnectTime;
        [FieldOffset(192)] public long LastInputTime;
        [FieldOffset(200)] public long LogonTime;
        [FieldOffset(208)] public long CurrentTime;
    }

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSOpenServerExW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint WTSOpenServerEx(string serverName);

    [LibraryImport("wtsapi32.dll")]
    public static partial void WTSCloseServer(nint server);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSEnumerateSessionsExW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSEnumerateSessionsEx(nint server, ref uint level, uint filter, out nint sessions, out uint count);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSEnumerateProcessesExW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSEnumerateProcessesEx(nint server, ref uint level, uint sessionId, out nint processes, out uint count);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSFreeMemoryExW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSFreeMemoryEx(WtsTypeClass type, nint memory, uint count);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSQuerySessionInformation(nint server, uint sessionId, int infoClass, out nint buffer, out uint bytes);

    [LibraryImport("wtsapi32.dll")]
    public static partial void WTSFreeMemory(nint memory);

    [LibraryImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSDisconnectSession(nint server, uint sessionId, [MarshalAs(UnmanagedType.Bool)] bool wait);

    [LibraryImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSLogoffSession(nint server, uint sessionId, [MarshalAs(UnmanagedType.Bool)] bool wait);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSSendMessageW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSSendMessage(
        nint server,
        uint sessionId,
        string title,
        uint titleLengthInBytes,
        string message,
        uint messageLengthInBytes,
        uint style,
        uint timeoutSeconds,
        out uint response,
        [MarshalAs(UnmanagedType.Bool)] bool wait);

    [LibraryImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSTerminateProcess(nint server, uint processId, uint exitCode);
}
