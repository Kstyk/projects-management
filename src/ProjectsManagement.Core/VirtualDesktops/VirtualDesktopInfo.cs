namespace ProjectsManagement.Core.VirtualDesktops;

/// <summary>One of the virtual desktops from Win+Tab.</summary>
/// <param name="Number">Position in Win+Tab, starting at 1.</param>
/// <param name="Name">Name given by the user, or <c>null</c> when the desktop was never renamed.</param>
public sealed record VirtualDesktopInfo(Guid Id, int Number, string? Name, bool IsCurrent);
