using System.Diagnostics;
using ProjectsManagement.Core.Processes;

namespace ProjectsManagement.Core.Tests;

public class ProcessKillerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Refuses_to_kill_system_processes(int processId)
    {
        Assert.Equal(KillOutcome.RefusedSystemProcess, ProcessKiller.Kill(processId).Outcome);
    }

    [Fact]
    public void Refuses_to_kill_itself()
    {
        Assert.Equal(KillOutcome.RefusedSelf, ProcessKiller.Kill(Environment.ProcessId).Outcome);
    }

    [Fact]
    public void Kills_a_running_process()
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;

        var result = ProcessKiller.Kill(process.Id);

        Assert.Equal(KillOutcome.Killed, result.Outcome);
        Assert.True(process.HasExited);
    }
}
