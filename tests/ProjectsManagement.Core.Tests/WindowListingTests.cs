using ProjectsManagement.Core.OpenWindows;

namespace ProjectsManagement.Core.Tests;

public class WindowListingTests
{
    private static readonly Guid Current = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    [Fact]
    public void Visible_windows_are_always_listed()
    {
        Assert.True(WindowListing.ShouldList(isCloaked: false, isPinned: false, desktopId: Current, Current));
    }

    [Fact]
    public void Hidden_window_on_another_desktop_is_listed()
    {
        Assert.True(WindowListing.ShouldList(isCloaked: true, isPinned: false, desktopId: Other, Current));
    }

    [Theory]
    [InlineData(false)] // hidden although it belongs to the desktop the user is looking at
    [InlineData(true)]  // hidden and belongs to no desktop at all
    public void Hidden_leftover_windows_are_not_listed(bool belongsToNoDesktop)
    {
        Guid? desktop = belongsToNoDesktop ? null : Current;

        Assert.False(WindowListing.ShouldList(isCloaked: true, isPinned: false, desktop, Current));
    }

    [Fact]
    public void Windows_pinned_to_all_desktops_are_listed()
    {
        Assert.True(WindowListing.ShouldList(isCloaked: true, isPinned: true, desktopId: null, Current));
    }
}
