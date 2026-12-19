using System.ComponentModel;
using System.IO;
using System.Net.Sockets;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Remote;
using ProjectsManagement.Remote.Servers;

namespace ProjectsManagement.Desktop.Localization;

/// <summary>
/// Turns results and errors from the Core and Data projects into user-facing text.
/// Those projects return data, not sentences, so all wording lives in Strings.resx.
/// </summary>
public static class Describe
{
    public static string Shell(ShellKind shell) => shell switch
    {
        ShellKind.Cmd => Strings.Shell_Cmd,
        ShellKind.WindowsPowerShell => Strings.Shell_WindowsPowerShell,
        ShellKind.PowerShell => Strings.Shell_PowerShell,
        ShellKind.GitBash => Strings.Shell_GitBash,
        ShellKind.WindowsTerminal => Strings.Shell_WindowsTerminal,
        _ => shell.ToString(),
    };

    public static string KillResult(KillResult result) => result.Outcome switch
    {
        KillOutcome.Killed => Strings.FormatKill_Killed(result.ProcessName, result.ProcessId),
        KillOutcome.NotRunning => Strings.FormatKill_NotRunning(result.ProcessId),
        KillOutcome.AccessDenied => Strings.FormatKill_AccessDenied(result.ProcessId),
        KillOutcome.RefusedSystemProcess => Strings.Kill_RefusedSystemProcess,
        KillOutcome.RefusedSelf => Strings.Kill_RefusedSelf,
        _ => Strings.FormatKill_Failed(result.ProcessId, result.ErrorDetail),
    };

    /// <summary>Message for an exception thrown by a user action. Unknown errors fall back to their own message.</summary>
    public static string Error(Exception exception) => exception switch
    {
        ToolNotFoundException { Shell: { } shell } => Strings.FormatError_ToolNotFound(Shell(shell)),
        ToolNotFoundException missing => Strings.FormatError_ToolNotFound(missing.ToolName),
        FolderNotFoundException missing => Strings.FormatError_FolderNotFound(missing.Folder),
        UnsupportedExportFormatException => Strings.Settings_ImportNewerFormat,
        System.Text.Json.JsonException or System.IO.InvalidDataException => Strings.Settings_ImportInvalidFile,
        MachineUnreachableException unreachable => Strings.FormatError_MachineUnreachable(unreachable.MachineName),
        MachineAccessRevokedException revoked => Strings.FormatError_MachineRevoked(revoked.MachineName),
        ServerNotTrustedException notTrusted => Strings.FormatError_ServerNotTrusted(notTrusted.ServerName, WinRmTrustedHosts.ManualCommand(notTrusted.HostName)),
        ServerUnreachableException server => Strings.FormatError_ServerUnreachable(server.ServerName, server.Protocol, server.InnerException?.Message),
        PairingRejectedException => Strings.Error_PairingRejected,
        ProjectNotFoundException => Strings.Error_ProjectNotFound,
        IOException { InnerException: SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse } } => Strings.Error_PortInUse,
        Win32Exception { NativeErrorCode: ErrorAccessDenied } => Strings.Error_AccessDenied,
        _ => exception.Message,
    };

    public static string SessionState(SessionState state) => state switch
    {
        Core.Sessions.SessionState.Active => Strings.SessionState_Active,
        Core.Sessions.SessionState.Disconnected => Strings.SessionState_Disconnected,
        Core.Sessions.SessionState.Idle => Strings.SessionState_Idle,
        Core.Sessions.SessionState.Listening => Strings.SessionState_Listening,
        Core.Sessions.SessionState.Connected => Strings.SessionState_Connected,
        _ => state.ToString(),
    };

    /// <summary>A rough duration: "5 min", "2 h 10 min", "3 d 4 h".</summary>
    public static string Duration(TimeSpan duration) => duration switch
    {
        { TotalDays: >= 1 } => Strings.FormatDuration_DaysHours((int)duration.TotalDays, duration.Hours),
        { TotalHours: >= 1 } => Strings.FormatDuration_HoursMinutes((int)duration.TotalHours, duration.Minutes),
        _ => Strings.FormatDuration_Minutes((int)duration.TotalMinutes),
    };

    /// <summary>Memory size the way Task Manager shows it: "350 MB", "1.2 GB" (decimal separator of the UI language).</summary>
    public static string Bytes(long bytes)
    {
        const double megabyte = 1024 * 1024;
        var megabytes = bytes / megabyte;
        return megabytes >= 1024
            ? (megabytes / 1024).ToString("0.0", System.Globalization.CultureInfo.CurrentUICulture) + " GB"
            : megabytes.ToString("0", System.Globalization.CultureInfo.CurrentUICulture) + " MB";
    }

    private const int ErrorAccessDenied = 5;
}
