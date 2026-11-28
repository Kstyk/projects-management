using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Sessions;

/// <summary>
/// Sessions and their processes on this computer or on a Remote Desktop server, through the
/// Terminal Services API. Seeing other users' processes and acting on their sessions needs
/// administrator rights; failures throw <see cref="Win32Exception"/> (5 = access denied).
/// </summary>
public sealed class TerminalServer : IDisposable
{
    private const uint MessageBoxOkInformation = 0x00000040; // MB_OK | MB_ICONINFORMATION

    private readonly nint _handle;
    private readonly bool _ownsHandle;

    private TerminalServer(nint handle, bool ownsHandle)
    {
        _handle = handle;
        _ownsHandle = ownsHandle;
    }

    /// <summary>This computer. Never needs disposing, but disposing it is harmless.</summary>
    public static TerminalServer Local { get; } = new(NativeMethods.WtsCurrentServerHandle, ownsHandle: false);

    /// <summary>Connects to a remote server with the credentials of the current thread.</summary>
    public static TerminalServer Open(string serverName)
    {
        var handle = NativeMethods.WTSOpenServerEx(serverName);
        return handle == 0 ? throw new Win32Exception(Marshal.GetLastPInvokeError()) : new TerminalServer(handle, ownsHandle: true);
    }

    public IReadOnlyList<SessionEntry> GetSessions()
    {
        uint level = 1;
        if (!NativeMethods.WTSEnumerateSessionsEx(_handle, ref level, 0, out var buffer, out var count))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            return ReadArray<NativeMethods.WtsSessionInfo1>(buffer, count)
                .Select(session => CreateSessionEntry(session))
                .OrderBy(session => session.SessionId)
                .ToList();
        }
        finally
        {
            NativeMethods.WTSFreeMemoryEx(NativeMethods.WtsTypeClass.SessionInfoLevel1, buffer, count);
        }
    }

    /// <summary>Processes of all sessions (only your own, unless running as administrator).</summary>
    public IReadOnlyList<SessionProcess> GetProcesses()
    {
        uint level = 1;
        if (!NativeMethods.WTSEnumerateProcessesEx(_handle, ref level, NativeMethods.WtsAnySession, out var buffer, out var count))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            var accounts = new Dictionary<string, string?>();
            return ReadArray<NativeMethods.WtsProcessInfoEx>(buffer, count)
                .Select(process => new SessionProcess(
                    (int)process.ProcessId,
                    (int)process.SessionId,
                    Marshal.PtrToStringUni(process.ProcessName) ?? "",
                    ResolveAccount(process.UserSid, accounts),
                    process.WorkingSetSize))
                .OrderBy(process => process.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        finally
        {
            NativeMethods.WTSFreeMemoryEx(NativeMethods.WtsTypeClass.ProcessInfoLevel1, buffer, count);
        }
    }

    /// <summary>Disconnects the session; the user's programs keep running and they can reconnect later.</summary>
    public void Disconnect(int sessionId) =>
        ThrowOnFailure(NativeMethods.WTSDisconnectSession(_handle, (uint)sessionId, wait: false));

    /// <summary>Signs the user out. Unsaved work in their programs is lost.</summary>
    public void LogOff(int sessionId) =>
        ThrowOnFailure(NativeMethods.WTSLogoffSession(_handle, (uint)sessionId, wait: false));

    /// <summary>Shows a message box on the session's screen without waiting for an answer.</summary>
    public void SendMessage(int sessionId, string title, string message) =>
        ThrowOnFailure(NativeMethods.WTSSendMessage(
            _handle,
            (uint)sessionId,
            title,
            (uint)title.Length * sizeof(char),
            message,
            (uint)message.Length * sizeof(char),
            MessageBoxOkInformation,
            timeoutSeconds: 0,
            out _,
            wait: false));

    public void TerminateProcess(int processId) =>
        ThrowOnFailure(NativeMethods.WTSTerminateProcess(_handle, (uint)processId, exitCode: 1));

    public void Dispose()
    {
        if (_ownsHandle)
        {
            NativeMethods.WTSCloseServer(_handle);
        }
    }

    private SessionEntry CreateSessionEntry(NativeMethods.WtsSessionInfo1 session)
    {
        var (logonTime, idleTime) = QueryTimes(session.SessionId);

        return new SessionEntry(
            (int)session.SessionId,
            Marshal.PtrToStringUni(session.SessionName) ?? "",
            EmptyToNull(Marshal.PtrToStringUni(session.UserName)),
            EmptyToNull(Marshal.PtrToStringUni(session.DomainName)),
            (SessionState)session.State,
            EmptyToNull(Marshal.PtrToStringUni(session.HostName)),
            logonTime,
            idleTime);
    }

    /// <summary>Logon time and how long the user has not touched mouse or keyboard, when Windows knows.</summary>
    private (DateTime? LogonTime, TimeSpan? IdleTime) QueryTimes(uint sessionId)
    {
        if (!NativeMethods.WTSQuerySessionInformation(_handle, sessionId, NativeMethods.WtsSessionInfo, out var buffer, out _))
        {
            return (null, null);
        }

        try
        {
            var info = Marshal.PtrToStructure<NativeMethods.WtsInfo>(buffer);
            DateTime? logon = info.LogonTime > 0 ? DateTime.FromFileTimeUtc(info.LogonTime) : null;
            TimeSpan? idle = info.LastInputTime > 0 && info.CurrentTime > info.LastInputTime
                ? TimeSpan.FromTicks(info.CurrentTime - info.LastInputTime)
                : null;

            return (logon, idle);
        }
        finally
        {
            NativeMethods.WTSFreeMemory(buffer);
        }
    }

    private static string? ResolveAccount(nint sid, Dictionary<string, string?> cache)
    {
        if (sid == 0)
        {
            return null;
        }

        var identifier = new SecurityIdentifier(sid);
        var key = identifier.Value;

        if (!cache.TryGetValue(key, out var account))
        {
            try
            {
                account = identifier.Translate(typeof(NTAccount)).Value;
            }
            catch (IdentityNotMappedException)
            {
                account = key; // e.g. a local account of a remote server: show the SID
            }

            cache[key] = account;
        }

        return account;
    }

    private static List<T> ReadArray<T>(nint buffer, uint count) where T : struct
    {
        var size = Marshal.SizeOf<T>();
        var items = new List<T>((int)count);

        for (var i = 0; i < count; i++)
        {
            items.Add(Marshal.PtrToStructure<T>(buffer + (i * size)));
        }

        return items;
    }

    private static string? EmptyToNull(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static void ThrowOnFailure(bool succeeded)
    {
        if (!succeeded)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }
}
