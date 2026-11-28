using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Adds a server to this computer's WinRM TrustedHosts list, which Windows requires before it connects
/// to a server outside a domain (e.g. by IP address) with a user name and password.
/// </summary>
/// <remarks>
/// Windows does not verify the identity of servers on this list, so the user is asked first
/// and only the one server is added (never <c>*</c>).
/// </remarks>
public static partial class WinRmTrustedHosts
{
    /// <summary>Host names and IPv4/IPv6 addresses only, so nothing else can end up in the command.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9.\-_:\[\]]{1,255}$")]
    private static partial Regex SafeHostName();

    /// <summary>The command a user can run themselves, shown when adding automatically did not work.</summary>
    public static string ManualCommand(string hostName) =>
        $"Set-Item WSMan:\\localhost\\Client\\TrustedHosts -Value \"{hostName}\" -Concatenate -Force";

    /// <summary>
    /// Runs the change as administrator; Windows shows its permission prompt unless the app already runs elevated.
    /// </summary>
    /// <returns><c>false</c> when the user declined the prompt or the change failed.</returns>
    public static bool Add(string hostName)
    {
        if (!SafeHostName().IsMatch(hostName))
        {
            return false;
        }

        // The WSMan: drive needs the WinRM service running on this computer (it does not open any port).
        var script =
            "$ErrorActionPreference = 'Stop'; try { " +
            "if ((Get-Service WinRM).Status -ne 'Running') { Start-Service WinRM }; " +
            $"Set-Item WSMan:\\localhost\\Client\\TrustedHosts -Value '{hostName}' -Concatenate -Force; exit 0 " +
            "} catch { exit 1 }";

        try
        {
            using var process = Process.Start(new ProcessStartInfo("powershell.exe",
                $"-NoProfile -NonInteractive -EncodedCommand {Convert.ToBase64String(Encoding.Unicode.GetBytes(script))}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            process?.WaitForExit();
            return process?.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false; // the user said no to the permission prompt
        }
    }
}
