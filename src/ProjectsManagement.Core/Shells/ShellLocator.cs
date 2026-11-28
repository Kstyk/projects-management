using Microsoft.Win32;

namespace ProjectsManagement.Core.Shells;

/// <summary>
/// Finds shells and tools on this machine. Install locations differ between computers,
/// so nothing is hardcoded to a single path; a user-provided path always wins.
/// </summary>
public sealed class ShellLocator
{
    private readonly Func<string?> _gitBashOverride;

    /// <param name="gitBashOverride">Returns the Git install folder chosen in settings, if any.</param>
    public ShellLocator(Func<string?>? gitBashOverride = null)
    {
        _gitBashOverride = gitBashOverride ?? (() => null);
    }

    /// <summary>Executable for the given shell, or <c>null</c> when it is not installed.</summary>
    public string? Find(ShellKind shell) => shell switch
    {
        ShellKind.Cmd => SystemExecutable("cmd.exe"),
        ShellKind.WindowsPowerShell => SystemExecutable(@"WindowsPowerShell\v1.0\powershell.exe"),
        ShellKind.PowerShell => FindPowerShell7(),
        ShellKind.GitBash => FindGitInstallFolder() is { } git ? Path.Combine(git, "usr", "bin", "mintty.exe") : null,
        ShellKind.WindowsTerminal => FindOnPath("wt.exe"),
        _ => null,
    };

    public bool IsAvailable(ShellKind shell) => Find(shell) is { } path && File.Exists(path);

    /// <summary>Root of the Git for Windows installation, e.g. <c>C:\Program Files\Git</c>.</summary>
    public string? FindGitInstallFolder()
    {
        var candidates = new[]
        {
            _gitBashOverride(),
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\GitForWindows", "InstallPath", null) as string,
            Registry.GetValue(@"HKEY_CURRENT_USER\SOFTWARE\GitForWindows", "InstallPath", null) as string,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Git"),
            GitFolderFromPath(),
        };

        return candidates.FirstOrDefault(folder =>
            !string.IsNullOrWhiteSpace(folder) && File.Exists(Path.Combine(folder, "usr", "bin", "mintty.exe")));
    }

    public string? FindVisualStudioCode()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
        };

        return candidates.FirstOrDefault(File.Exists) ?? FindOnPath("code.cmd");
    }

    public static string? FindOnPath(string fileName)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";

        return path
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => Path.Combine(folder, fileName))
            .FirstOrDefault(File.Exists);
    }

    private static string SystemExecutable(string relativePath) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), relativePath);

    private static string? FindPowerShell7()
    {
        var installed = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell", "7", "pwsh.exe");

        return File.Exists(installed) ? installed : FindOnPath("pwsh.exe");
    }

    /// <summary>git.exe usually lives in <c>&lt;Git&gt;\cmd</c>, so its parent is the install folder.</summary>
    private static string? GitFolderFromPath()
    {
        var gitExe = FindOnPath("git.exe");
        return gitExe is null ? null : Directory.GetParent(Path.GetDirectoryName(gitExe)!)?.FullName;
    }
}
