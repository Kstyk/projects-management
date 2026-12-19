using System.Text;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.Terminals;

namespace ProjectsManagement.Core.Tests;

public class TerminalTests
{
    private static readonly ShellLocator Locator = new();

    [Fact]
    public async Task Runs_a_command_and_reports_its_output_and_exit_code()
    {
        var cmd = Locator.Find(ShellKind.Cmd)!;
        var output = new StringBuilder();
        var exited = new TaskCompletionSource<int>();

        using var terminal = PseudoTerminal.Start(new TerminalStartInfo(cmd, "/c echo hello-from-conpty & exit 3", Path.GetTempPath()), 80, 25, text => { lock (output) { output.Append(text); } }, code => exited.TrySetResult(code));

        var exitCode = await exited.Task.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Equal(3, exitCode);
        lock (output)
        {
            Assert.Contains("hello-from-conpty", output.ToString());
        }
    }

    [Theory]
    [InlineData(null, "allocated")]
    [InlineData(256, "refused")]
    public async Task Memory_limit_of_a_tab_stops_programs_from_taking_more(int? limitMegabytes, string expected)
    {
        var powerShell = Locator.Find(ShellKind.WindowsPowerShell)!;
        var output = new StringBuilder();
        var exited = new TaskCompletionSource<int>();
        var script = "try { $block = [byte[]]::new(400MB); 'allocated' } catch { 'refused' }";
        var startInfo = new TerminalStartInfo(powerShell, $"-NoProfile -Command \"{script}\"", Path.GetTempPath())
        {
            Limits = new JobLimits(limitMegabytes, CpuLimitPercent: 50),
        };

        using var terminal = PseudoTerminal.Start(startInfo, 80, 25, text => { lock (output) { output.Append(text); } }, code => exited.TrySetResult(code));
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(30));

        lock (output)
        {
            Assert.Contains(expected, output.ToString());
        }
    }

    [Fact]
    public async Task Typed_input_reaches_the_shell()
    {
        var cmd = Locator.Find(ShellKind.Cmd)!;
        var output = new StringBuilder();
        var exited = new TaskCompletionSource<int>();

        using var terminal = PseudoTerminal.Start(new TerminalStartInfo(cmd, "/q /k", Path.GetTempPath()), 80, 25, text => { lock (output) { output.Append(text); } }, code => exited.TrySetResult(code));

        terminal.Write("echo typed-%USERNAME%-ok\r");
        terminal.Write("exit 0\r");

        Assert.Equal(0, await exited.Task.WaitAsync(TimeSpan.FromSeconds(15)));
        lock (output)
        {
            Assert.Contains($"typed-{Environment.UserName}-ok", output.ToString());
        }
    }

    [Fact]
    public async Task Stop_ends_the_shell_and_the_processes_it_started()
    {
        var cmd = Locator.Find(ShellKind.Cmd)!;
        var exited = new TaskCompletionSource<int>();

        // ping keeps running as a child of cmd for a minute unless something stops it.
        using var terminal = PseudoTerminal.Start(new TerminalStartInfo(cmd, "/c ping -n 60 127.0.0.1", Path.GetTempPath()), 80, 25, _ => { }, code => exited.TrySetResult(code));
        await Task.Delay(1000);

        var ping = ProcessTree.Snapshot().Single(process => process.ParentProcessId == terminal.ProcessId && process.Name == "PING.EXE");
        terminal.Stop();

        await exited.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await Task.Delay(500);
        Assert.DoesNotContain(ProcessTree.Snapshot(), process => process.ProcessId == ping.ProcessId && process.Name == "PING.EXE");
    }

    [Fact]
    public void Extra_environment_variables_reach_the_shell()
    {
        var info = TerminalCommandLine.Build(ShellKind.Cmd, Locator, Path.GetTempPath(), "echo %PM_TEST%");

        Assert.Equal("/S /K \"echo %PM_TEST%\"", info.Arguments);
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("two words", "\"two words\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData(@"C:\path with space\", "\"C:\\path with space\\\\\"")]
    [InlineData("", "\"\"")]
    public void Arguments_are_quoted_the_way_Windows_programs_split_them(string argument, string expected)
    {
        Assert.Equal(expected, TerminalCommandLine.Join([argument]));
    }

    [Fact]
    public void PowerShell_keeps_running_after_the_command()
    {
        if (!Locator.IsAvailable(ShellKind.WindowsPowerShell))
        {
            return;
        }

        var info = TerminalCommandLine.Build(ShellKind.WindowsPowerShell, Locator, @"C:\Code\shop", "npm run dev");

        Assert.Equal("-NoLogo -NoExit -Command \"npm run dev\"", info.Arguments);
        Assert.Equal(@"C:\Code\shop", info.WorkingDirectory);
    }

    [Fact]
    public void Children_of_a_registered_terminal_shell_belong_to_its_project()
    {
        var shop = new Project { Id = 1, Name = "Shop", Path = @"C:\Code\shop" };
        var processes = new[]
        {
            new ProcessInfo(100, 1, "pwsh.exe", null, "pwsh -NoLogo -NoExit"),
            new ProcessInfo(101, 100, "node.exe", null, "node server.js"),
        };

        var result = ProjectProcessMatcher.Match(processes, [shop], new Dictionary<int, int> { [100] = 1 });

        Assert.Equal(1, result[101]);
    }
}
