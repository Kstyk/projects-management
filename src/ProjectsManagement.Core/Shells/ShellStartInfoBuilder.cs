using System.Diagnostics;

namespace ProjectsManagement.Core.Shells;

/// <summary>
/// Builds the <see cref="ProcessStartInfo"/> that opens a shell in a folder and, optionally,
/// runs a command in it while keeping the window open afterwards.
/// </summary>
/// <remarks>
/// Pure function on purpose: every shell has its own quoting rules,
/// and this is the one place where they are encoded and unit-tested.
/// </remarks>
public static class ShellStartInfoBuilder
{
    public static ProcessStartInfo Build(ShellKind shell, string executable, string workingDirectory, string? command = null)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
        };

        var hasCommand = !string.IsNullOrWhiteSpace(command);

        switch (shell)
        {
            case ShellKind.Cmd:
                // /S + outer quotes: cmd strips exactly the first and last quote and keeps the rest untouched,
                // so commands containing their own quotes survive.
                if (hasCommand)
                {
                    startInfo.Arguments = $"/S /K \"{command}\"";
                }
                break;

            case ShellKind.WindowsPowerShell:
            case ShellKind.PowerShell:
                startInfo.ArgumentList.Add("-NoLogo");
                startInfo.ArgumentList.Add("-NoExit");
                if (hasCommand)
                {
                    startInfo.ArgumentList.Add("-Command");
                    startInfo.ArgumentList.Add(command!);
                }
                break;

            case ShellKind.GitBash:
                ConfigureGitBash(startInfo, executable, hasCommand ? command : null);
                break;

            case ShellKind.WindowsTerminal:
                // Windows Terminal opens its own folder via -d; ';' separates wt sub-commands, so it must be escaped.
                startInfo.WorkingDirectory = "";
                startInfo.Arguments = hasCommand
                    ? $"-d \"{workingDirectory}\" cmd /S /K \"{command!.Replace(";", "\\;")}\""
                    : $"-d \"{workingDirectory}\"";
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(shell), shell, "Unknown shell.");
        }

        return startInfo;
    }

    /// <summary>
    /// Runs bash inside mintty, which is what git-bash.exe does under the hood,
    /// but lets us pass a command and keep the folder we start in.
    /// </summary>
    private static void ConfigureGitBash(ProcessStartInfo startInfo, string minttyPath, string? command)
    {
        // <Git>\usr\bin\mintty.exe -> <Git>\git-bash.exe, used only for the window icon.
        var gitFolder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(minttyPath)!, "..", ".."));
        var gitBashExe = Path.Combine(gitFolder, "git-bash.exe");

        startInfo.ArgumentList.Add("--icon");
        startInfo.ArgumentList.Add($"{gitBashExe},0");
        startInfo.ArgumentList.Add("/usr/bin/bash");
        startInfo.ArgumentList.Add("--login");
        startInfo.ArgumentList.Add("-i");

        if (command is not null)
        {
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add($"{command}; exec bash -i");
        }

        // Without CHERE_INVOKING the login profile would jump to the home directory.
        startInfo.Environment["CHERE_INVOKING"] = "1";
        startInfo.Environment["MSYSTEM"] = "MINGW64";
    }
}
