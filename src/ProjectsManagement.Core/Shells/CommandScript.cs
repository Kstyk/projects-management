using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ProjectsManagement.Core.Shells;

/// <summary>
/// Saved commands may have several lines, like a .bat file. Those are written to a script file in the
/// chosen shell's own format and run from there; a one-line command is passed to the shell as it is.
/// </summary>
/// <remarks>
/// Scripts go to <c>%TEMP%\ProjectsManagement\scripts</c>, named after their content, so running the same
/// command again reuses the file. Files older than a week are removed.
/// </remarks>
public static class CommandScript
{
    private static readonly TimeSpan KeepScriptsFor = TimeSpan.FromDays(7);

    static CommandScript() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static string ScriptFolder { get; set; } = Path.Combine(Path.GetTempPath(), "ProjectsManagement", "scripts");

    public static bool IsScript(string commandText) => SplitLines(commandText).Count > 1;

    /// <summary>
    /// The one-line command that runs <paramref name="commandText"/> in <paramref name="shell"/>:
    /// the text itself, or a call of the script file written for it.
    /// </summary>
    public static string ToShellCommand(ShellKind shell, string commandText)
    {
        var lines = SplitLines(commandText);
        if (lines.Count <= 1)
        {
            return commandText.Trim();
        }

        switch (shell)
        {
            // Windows Terminal runs saved commands through cmd (see ShellStartInfoBuilder).
            case ShellKind.Cmd:
            case ShellKind.WindowsTerminal:
                // cmd reads batch files in the console's OEM code page, not UTF-8.
                var oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                var batch = Write(".cmd", string.Join("\r\n", lines) + "\r\n", oem);
                return $"call \"{batch}\"";

            case ShellKind.PowerShell:
            case ShellKind.WindowsPowerShell:
                // Windows PowerShell needs the BOM to read UTF-8. Running the text as a script block, instead of
                // the file itself, also works where the execution policy forbids script files.
                var script = Write(".ps1", string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                return $". ([ScriptBlock]::Create([IO.File]::ReadAllText('{script.Replace("'", "''")}')))";

            case ShellKind.GitBash:
                // Unix line endings, forward slashes (Git Bash understands C:/...), sourced so cd and variables stay.
                var shellScript = Write(".sh", string.Join("\n", lines) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                return $"source '{shellScript.Replace('\\', '/').Replace("'", "'\\''")}'";

            default:
                throw new ArgumentOutOfRangeException(nameof(shell), shell, "Unknown shell.");
        }
    }

    /// <summary>Lines of the command without trailing empty ones; Windows and Unix line breaks both count.</summary>
    private static List<string> SplitLines(string commandText)
    {
        var lines = commandText.Replace("\r\n", "\n").Split('\n').Select(line => line.TrimEnd()).ToList();
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        while (lines.Count > 0 && lines[0].Length == 0)
        {
            lines.RemoveAt(0);
        }

        return lines;
    }

    private static string Write(string extension, string content, Encoding encoding)
    {
        Directory.CreateDirectory(ScriptFolder);
        RemoveOldScripts();

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(extension + content)))[..12].ToLowerInvariant();
        var path = Path.Combine(ScriptFolder, $"command-{hash}{extension}");

        File.WriteAllText(path, content, encoding);
        return path;
    }

    private static void RemoveOldScripts()
    {
        foreach (var file in new DirectoryInfo(ScriptFolder).EnumerateFiles("command-*"))
        {
            try
            {
                if (DateTime.UtcNow - file.LastWriteTimeUtc > KeepScriptsFor)
                {
                    file.Delete();
                }
            }
            catch (IOException)
            {
                // In use right now (e.g. a script still running); next time.
            }
        }
    }
}
