using System.Text;
using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Core.Terminals;

/// <summary>
/// What to start in the built-in terminal for a shell, optionally running a command first
/// and keeping the shell open afterwards (so the output stays readable and Ctrl+C returns to a prompt).
/// </summary>
/// <remarks>
/// Like <see cref="ShellStartInfoBuilder"/> for separate windows, but the shell runs directly in our
/// pseudo console: Git Bash without mintty, and no Windows Terminal (the app is the terminal here).
/// </remarks>
public static class TerminalCommandLine
{
    /// <summary>
    /// Shells the built-in terminal can host. Windows Terminal is a terminal itself: a plain terminal opens
    /// PowerShell in its place, and saved commands run in cmd, exactly as Windows Terminal runs them in a window.
    /// </summary>
    public static ShellKind EmbeddedShellFor(ShellKind shell, ShellLocator locator, bool runsCommand = false) => shell switch
    {
        ShellKind.WindowsTerminal when runsCommand => ShellKind.Cmd,
        ShellKind.WindowsTerminal => locator.IsAvailable(ShellKind.PowerShell) ? ShellKind.PowerShell : ShellKind.WindowsPowerShell,
        _ => shell,
    };

    /// <exception cref="ToolNotFoundException">The shell is not installed.</exception>
    public static TerminalStartInfo Build(ShellKind shell, ShellLocator locator, string workingDirectory, string? command = null)
    {
        var hasCommand = !string.IsNullOrWhiteSpace(command);

        switch (shell)
        {
            case ShellKind.Cmd:
                // /S + outer quotes: cmd removes exactly the first and last quote, so the command's own quotes survive.
                return new(Executable(ShellKind.Cmd, locator), hasCommand ? $"/S /K \"{command}\"" : "", workingDirectory);

            case ShellKind.WindowsPowerShell:
            case ShellKind.PowerShell:
                var arguments = new List<string> { "-NoLogo", "-NoExit" };
                if (hasCommand)
                {
                    arguments.Add("-Command");
                    arguments.Add(command!);
                }

                return new(Executable(shell, locator), Join(arguments), workingDirectory);

            case ShellKind.GitBash:
                var gitFolder = locator.FindGitInstallFolder() ?? throw new ToolNotFoundException("Git Bash", ShellKind.GitBash);
                var bash = Path.Combine(gitFolder, "bin", "bash.exe");
                var bashArguments = new List<string> { "--login", "-i" };
                if (hasCommand)
                {
                    bashArguments.Add("-c");
                    bashArguments.Add($"{command}; exec bash -i");
                }

                // Without CHERE_INVOKING the login profile would jump to the home directory.
                return new(bash, Join(bashArguments), workingDirectory, new Dictionary<string, string>
                {
                    ["CHERE_INVOKING"] = "1",
                    ["MSYSTEM"] = "MINGW64",
                    ["TERM"] = "xterm-256color",
                });

            default:
                throw new ArgumentOutOfRangeException(nameof(shell), shell, "This shell cannot run inside the app.");
        }
    }

    private static string Executable(ShellKind shell, ShellLocator locator) =>
        locator.Find(shell) is { } path && File.Exists(path) ? path : throw new ToolNotFoundException(shell.ToString(), shell);

    /// <summary>Joins arguments with the quoting rules every C/C++ program on Windows uses to split its command line.</summary>
    public static string Join(IEnumerable<string> arguments) => string.Join(' ', arguments.Select(Quote));

    private static string Quote(string argument)
    {
        if (argument.Length > 0 && !argument.Any(character => character is ' ' or '\t' or '"'))
        {
            return argument;
        }

        var result = new StringBuilder("\"");
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            // Backslashes are only special right before a quote: double them, then escape the quote.
            result.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes);
            result.Append(character);
            backslashes = 0;
        }

        // Before the closing quote they must be doubled too.
        result.Append('\\', backslashes * 2).Append('"');
        return result.ToString();
    }
}
