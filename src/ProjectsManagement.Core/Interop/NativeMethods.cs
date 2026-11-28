using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ProjectsManagement.Core.Interop;

/// <summary>
/// Win32 functions used by the app. Kept in one place so the rest of the code
/// never has to deal with handles, buffers or error codes directly.
/// </summary>
internal static partial class NativeMethods
{
    public const int ErrorSuccess = 0;
    public const int ErrorInsufficientBuffer = 122;

    public const int AfInet = 2;
    public const int AfInet6 = 23;

    // ---------------------------------------------------------------- iphlpapi.dll

    public enum TcpTableClass
    {
        OwnerPidAll = 5,
    }

    public enum UdpTableClass
    {
        OwnerPid = 1,
    }

    [LibraryImport("iphlpapi.dll")]
    public static partial int GetExtendedTcpTable(
        [Out] byte[] table,
        ref int size,
        [MarshalAs(UnmanagedType.Bool)] bool sorted,
        int addressFamily,
        TcpTableClass tableClass,
        int reserved);

    [LibraryImport("iphlpapi.dll")]
    public static partial int GetExtendedUdpTable(
        [Out] byte[] table,
        ref int size,
        [MarshalAs(UnmanagedType.Bool)] bool sorted,
        int addressFamily,
        UdpTableClass tableClass,
        int reserved);

    /// <summary>16 raw bytes of an IPv6 address, laid out inline inside a row struct.</summary>
    [InlineArray(16)]
    public struct IPv6AddressBytes
    {
        private byte _first;
    }

    // Row layouts below mirror MIB_*ROW_OWNER_PID from iphlpapi.h.
    // Ports are stored in network byte order in the low 16 bits of a DWORD.

    [StructLayout(LayoutKind.Sequential)]
    public struct TcpRowIPv4
    {
        public uint State;
        public uint LocalAddress;
        public uint LocalPort;
        public uint RemoteAddress;
        public uint RemotePort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TcpRowIPv6
    {
        public IPv6AddressBytes LocalAddress;
        public uint LocalScopeId;
        public uint LocalPort;
        public IPv6AddressBytes RemoteAddress;
        public uint RemoteScopeId;
        public uint RemotePort;
        public uint State;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct UdpRowIPv4
    {
        public uint LocalAddress;
        public uint LocalPort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct UdpRowIPv6
    {
        public IPv6AddressBytes LocalAddress;
        public uint LocalScopeId;
        public uint LocalPort;
        public uint OwningPid;
    }

    // ---------------------------------------------------------------- kernel32.dll

    public const uint ProcessQueryLimitedInformation = 0x1000;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        int processId);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool QueryFullProcessImageName(
        nint process,
        int flags,
        [Out] char[] exeName,
        ref int size);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CloseHandle(nint handle);

    // ---------------------------------------------------------------- user32.dll

    public const int GwlExStyle = -20;
    public const int WsExToolWindow = 0x00000080;
    public const uint GwOwner = 4;
    public const int SwMinimize = 6;
    public const int SwRestore = 9;
    public const uint WmClose = 0x0010;

    public delegate bool EnumWindowsCallback(nint windowHandle, nint lParam);

    // EnumWindows takes a callback, which [LibraryImport] cannot marshal as a delegate.
    // Classic [DllImport] keeps this readable.
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumWindows(EnumWindowsCallback callback, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint windowHandle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint windowHandle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    public static partial int GetWindowTextLength(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int GetWindowText(nint windowHandle, [Out] char[] text, int maxCount);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    public static partial int GetWindowLong(nint windowHandle, int index);

    [LibraryImport("user32.dll")]
    public static partial nint GetWindow(nint windowHandle, uint command);

    [LibraryImport("user32.dll")]
    public static partial uint GetWindowThreadProcessId(nint windowHandle, out int processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(nint windowHandle, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessage(nint windowHandle, uint message, nint wParam, nint lParam);

    // ---------------------------------------------------------------- dwmapi.dll

    public const int DwmwaCloaked = 14;

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmGetWindowAttribute(nint windowHandle, int attribute, out int value, int size);
}
