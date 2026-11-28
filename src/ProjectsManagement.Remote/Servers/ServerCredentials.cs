using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace ProjectsManagement.Remote.Servers;

/// <summary>
/// Runs code with another account's network credentials, e.g. an administrator of a server
/// outside the domain. Local actions still run as you; only connections to other computers
/// use the given account (the same as <c>runas /netonly</c>).
/// </summary>
internal static partial class ServerCredentials
{
    private const int Logon32LogonNewCredentials = 9;
    private const int Logon32ProviderWinNt50 = 3;

    /// <param name="credential"><c>null</c> runs the action as the current Windows user.</param>
    public static T Run<T>(NetworkCredential? credential, Func<T> action)
    {
        if (credential is null)
        {
            return action();
        }

        if (!LogonUser(credential.UserName, credential.Domain ?? ".", credential.Password,
                Logon32LogonNewCredentials, Logon32ProviderWinNt50, out var token))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        using (token)
        {
            return WindowsIdentity.RunImpersonated(token, action);
        }
    }

    [LibraryImport("advapi32.dll", EntryPoint = "LogonUserW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LogonUser(
        string userName,
        string domain,
        string password,
        int logonType,
        int logonProvider,
        out SafeAccessTokenHandle token);
}
