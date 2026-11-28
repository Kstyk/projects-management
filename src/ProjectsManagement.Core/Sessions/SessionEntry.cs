namespace ProjectsManagement.Core.Sessions;

/// <summary>Values match WTS_CONNECTSTATE_CLASS.</summary>
public enum SessionState
{
    Active = 0,
    Connected = 1,
    ConnectQuery = 2,
    Shadow = 3,
    Disconnected = 4,
    Idle = 5,
    Listening = 6,
    Reset = 7,
    Down = 8,
    Initializing = 9,
}

/// <summary>A Windows session: the console, a Remote Desktop connection, or the services session.</summary>
/// <param name="Name">WinStation name, e.g. "Console" or "RDP-Tcp#3".</param>
/// <param name="ClientName">Computer the user connected from (Remote Desktop only).</param>
public sealed record SessionEntry(
    int SessionId,
    string Name,
    string? UserName,
    string? Domain,
    SessionState State,
    string? ClientName,
    DateTime? LogonTimeUtc,
    TimeSpan? IdleTime)
{
    public string? FullUserName => UserName is null or "" ? null : Domain is null or "" ? UserName : $@"{Domain}\{UserName}";

    /// <summary>Sessions without a user (services, listeners) cannot be messaged or logged off.</summary>
    public bool HasUser => !string.IsNullOrEmpty(UserName);
}

/// <summary>A process as listed per session.</summary>
/// <param name="UserName">Account that runs it, or <c>null</c> when it cannot be resolved.</param>
public sealed record SessionProcess(int ProcessId, int SessionId, string Name, string? UserName, long WorkingSetBytes)
{
    /// <summary>Project the process belongs to, when it can be told (see <c>ProjectProcessMatcher</c>).</summary>
    public int? ProjectId { get; init; }
}
