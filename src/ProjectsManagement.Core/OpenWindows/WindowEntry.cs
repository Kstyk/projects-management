namespace ProjectsManagement.Core.OpenWindows;

/// <summary>A top-level window, as it would appear in the Alt+Tab switcher.</summary>
public sealed record WindowEntry(
    nint Handle,
    string Title,
    int ProcessId,
    string ProcessName,
    string? ProcessPath,
    bool IsMinimized);
