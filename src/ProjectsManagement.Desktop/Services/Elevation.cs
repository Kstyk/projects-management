using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;

namespace ProjectsManagement.Desktop.Services;

/// <summary>Restarting the app, optionally with administrator rights.</summary>
/// <remarks>
/// Administrator rights are only needed to kill processes owned by other users or by Windows.
/// </remarks>
public static class Elevation
{
    public static bool IsAdministrator { get; } =
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    /// <summary>Starts a new copy of the app and closes this one.</summary>
    /// <returns><c>false</c> when the new copy could not start, e.g. the user declined the UAC prompt.</returns>
    public static bool Restart(bool asAdministrator = false)
    {
        // --restarted: the new copy waits for this one to quit instead of handing over to it.
        var startInfo = new ProcessStartInfo(Environment.ProcessPath!, StartupRegistration.RestartedArgument) { UseShellExecute = true };

        // Keep administrator rights when restarting an elevated copy (e.g. after changing the language).
        if (asAdministrator || IsAdministrator)
        {
            startInfo.Verb = "runas";
        }

        try
        {
            Process.Start(startInfo);
        }
        catch (Win32Exception)
        {
            return false;
        }

        ((App)Application.Current).ExitApplication();
        return true;
    }
}
