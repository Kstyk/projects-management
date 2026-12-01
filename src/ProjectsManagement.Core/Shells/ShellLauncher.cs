using System.Diagnostics;

namespace ProjectsManagement.Core.Shells;

/// <summary>Thrown when the user asks for a shell or tool that is not installed on this computer.</summary>
/// <param name="toolName">Name of the missing program, e.g. "Visual Studio Code".</param>
/// <param name="shell">Set when the missing program is one of the supported shells.</param>
public sealed class ToolNotFoundException(string toolName, ShellKind? shell = null)
    : Exception($"{toolName} was not found on this computer.")
{
    public string ToolName => toolName;

    public ShellKind? Shell => shell;
}

/// <summary>Thrown when a project's folder no longer exists (moved, deleted, or a different computer).</summary>
public sealed class FolderNotFoundException(string folder) : Exception($"Folder does not exist: {folder}")
{
    public string Folder => folder;
}

/// <summary>Opens terminals, editors and folders for a project.</summary>
public sealed class ShellLauncher(ShellLocator locator)
{
    public void OpenTerminal(ShellKind shell, string folder) => Start(shell, folder, command: null);

    /// <summary>Runs a saved command; several lines run as a script in the shell's own format (see <see cref="CommandScript"/>).</summary>
    public void RunCommand(ShellKind shell, string folder, string command)
    {
        EnsureFolderExists(folder);
        Start(shell, folder, CommandScript.ToShellCommand(shell, command));
    }

    public void OpenInExplorer(string folder)
    {
        EnsureFolderExists(folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }

    public void OpenInVisualStudioCode(string folder)
    {
        EnsureFolderExists(folder);

        var code = locator.FindVisualStudioCode()
            ?? throw new ToolNotFoundException("Visual Studio Code");

        var startInfo = new ProcessStartInfo(code)
        {
            UseShellExecute = false,
            CreateNoWindow = true, // code.cmd would otherwise flash a console window
        };
        startInfo.ArgumentList.Add(folder);

        Process.Start(startInfo);
    }

    public static void OpenUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private void Start(ShellKind shell, string folder, string? command)
    {
        EnsureFolderExists(folder);

        var executable = locator.Find(shell);
        if (executable is null || !File.Exists(executable))
        {
            throw new ToolNotFoundException(shell.ToString(), shell);
        }

        Process.Start(ShellStartInfoBuilder.Build(shell, executable, folder, command));
    }

    private static void EnsureFolderExists(string folder)
    {
        if (!Directory.Exists(folder))
        {
            throw new FolderNotFoundException(folder);
        }
    }
}
