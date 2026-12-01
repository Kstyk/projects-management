using System.Text;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.Terminals;

namespace ProjectsManagement.Core.Tests;

public class CommandScriptTests
{
    private static readonly ShellLocator Locator = new();

    [Fact]
    public void A_single_line_is_run_as_it_is()
    {
        Assert.Equal("npm run dev", CommandScript.ToShellCommand(ShellKind.Cmd, "  npm run dev\r\n\r\n"));
        Assert.False(CommandScript.IsScript("npm run dev\n"));
    }

    [Fact]
    public void Several_lines_become_a_script_in_the_shells_format()
    {
        Assert.StartsWith("call \"", CommandScript.ToShellCommand(ShellKind.Cmd, "echo a\necho b"));
        Assert.StartsWith(". ([ScriptBlock]::Create(", CommandScript.ToShellCommand(ShellKind.PowerShell, "echo a\necho b"));
        Assert.StartsWith("source '", CommandScript.ToShellCommand(ShellKind.GitBash, "echo a\necho b"));
    }

    [Theory]
    [InlineData(ShellKind.Cmd, "set GREETING=zażółć\r\necho line-one\r\necho %GREETING%-line-two")]
    [InlineData(ShellKind.WindowsPowerShell, "$greeting = 'zażółć'\r\nWrite-Output 'line-one'\r\nWrite-Output \"$greeting-line-two\"")]
    [InlineData(ShellKind.GitBash, "GREETING=zażółć\necho line-one\necho \"$GREETING-line-two\"")]
    public async Task Every_line_runs_in_the_chosen_shell(ShellKind shell, string script)
    {
        if (!Locator.IsAvailable(shell))
        {
            return; // e.g. no Git on this computer
        }

        var output = await RunAndReadAsync(shell, script);

        Assert.Contains("line-one", output);
        Assert.Contains("zażółć-line-two", output);
    }

    [Fact]
    public async Task Cmd_scripts_keep_letters_outside_the_console_code_page()
    {
        // An English Windows uses code page 437, which has no Polish letters; the script must still work.
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
        try
        {
            var output = await RunAndReadAsync(ShellKind.Cmd, "set GREETING=zażółć\r\necho %GREETING%-line-two");
            Assert.Contains("zażółć-line-two", output);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>Runs the command in the built-in terminal's shell and ends the shell afterwards.</summary>
    private static async Task<string> RunAndReadAsync(ShellKind shell, string script)
    {
        var exitCommand = shell == ShellKind.GitBash ? "exit 0" : "exit";
        var command = CommandScript.ToShellCommand(shell, script) + (shell == ShellKind.Cmd ? " & exit" : $"; {exitCommand}");
        var startInfo = TerminalCommandLine.Build(shell, Locator, Path.GetTempPath(), command);

        var output = new StringBuilder();
        var exited = new TaskCompletionSource<int>();
        using var terminal = PseudoTerminal.Start(startInfo, 200, 40, text => { lock (output) { output.Append(text); } }, code => exited.TrySetResult(code));

        await exited.Task.WaitAsync(TimeSpan.FromSeconds(30));
        lock (output)
        {
            return output.ToString();
        }
    }
}
