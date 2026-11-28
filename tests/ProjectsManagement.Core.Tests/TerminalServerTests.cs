using System.Diagnostics;
using ProjectsManagement.Core.Sessions;

namespace ProjectsManagement.Core.Tests;

public class TerminalServerTests
{
    private static readonly int CurrentSessionId = Process.GetCurrentProcess().SessionId;

    [Fact]
    public void Lists_the_session_this_test_runs_in_with_its_user()
    {
        var sessions = TerminalServer.Local.GetSessions();

        var current = Assert.Single(sessions, session => session.SessionId == CurrentSessionId);
        Assert.Equal(Environment.UserName, current.UserName, ignoreCase: true);
        Assert.True(current.HasUser);
        Assert.NotNull(current.LogonTimeUtc);
        // Logged on after Windows started and before now (a wrong struct layout gives dates centuries off).
        var bootTimeUtc = DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
        Assert.InRange(current.LogonTimeUtc!.Value, bootTimeUtc.AddMinutes(-1), DateTime.UtcNow);
    }

    [Fact]
    public void Lists_this_process_in_its_session()
    {
        var processes = TerminalServer.Local.GetProcesses();

        var self = Assert.Single(processes, process => process.ProcessId == Environment.ProcessId);
        Assert.Equal(CurrentSessionId, self.SessionId);
        Assert.EndsWith($@"\{Environment.UserName}", self.UserName, StringComparison.OrdinalIgnoreCase);
        Assert.True(self.WorkingSetBytes > 0);
    }

    [Fact]
    public void Full_user_name_includes_the_domain_when_known()
    {
        var withDomain = new SessionEntry(1, "Console", "anna", "OFFICE", SessionState.Active, null, null, null);
        var withoutUser = new SessionEntry(0, "Services", null, null, SessionState.Disconnected, null, null, null);

        Assert.Equal(@"OFFICE\anna", withDomain.FullUserName);
        Assert.Null(withoutUser.FullUserName);
        Assert.False(withoutUser.HasUser);
    }
}
