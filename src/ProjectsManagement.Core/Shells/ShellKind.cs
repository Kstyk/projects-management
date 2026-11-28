namespace ProjectsManagement.Core.Shells;

/// <summary>
/// Shells (and terminal hosts) a project can be opened in.
/// Stored by name in the database and in export files, so never rename existing values.
/// </summary>
public enum ShellKind
{
    Cmd,
    WindowsPowerShell,
    PowerShell,
    GitBash,
    WindowsTerminal,
}
