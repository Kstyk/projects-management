using Microsoft.Win32;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// "Start with Windows": an entry in the current user's Run key that launches the app
/// in the background. The registry is the only place this setting is stored.
/// </summary>
public static class StartupRegistration
{
    /// <summary>Command-line flag: start hidden, with only the tray icon.</summary>
    public const string BackgroundArgument = "--background";

    /// <summary>Command-line flag set when the app restarts itself.</summary>
    public const string RestartedArgument = "--restarted";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ProjectsManagement";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is string;
        }
    }

    public static void Enable()
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {BackgroundArgument}");
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
