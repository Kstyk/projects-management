using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>A virtual desktop as shown in pickers: "Desktop 2" or the name the user gave it.</summary>
public sealed record DesktopOption(Guid? Id, string Label)
{
    public static DesktopOption AllDesktops { get; } = new(null, Strings.Desktops_All);

    public static DesktopOption From(VirtualDesktopInfo desktop) =>
        new(desktop.Id, desktop.Name ?? Strings.FormatDesktops_Numbered(desktop.Number));
}

/// <summary>
/// One row of the "Open windows" table. Picking another desktop in the row's dropdown
/// moves the window there.
/// </summary>
public sealed partial class OpenWindowRow : ObservableObject
{
    private readonly Action<OpenWindowRow, DesktopOption> _moveToDesktop;
    private DesktopOption? _desktop;

    public OpenWindowRow(WindowEntry window, Project? project, DesktopOption? desktop, bool isOnOtherDesktop, Action<OpenWindowRow, DesktopOption> moveToDesktop)
    {
        Window = window;
        Project = project;
        _desktop = desktop;
        IsOnOtherDesktop = isOnOtherDesktop;
        _moveToDesktop = moveToDesktop;
    }

    public WindowEntry Window { get; }

    /// <summary>Project the window's process belongs to, if any.</summary>
    public Project? Project { get; }

    public bool IsOnOtherDesktop { get; }

    /// <summary>Pinned windows show on every desktop, so there is nothing to move.</summary>
    public bool CanMoveBetweenDesktops => !Window.IsPinnedToAllDesktops;

    public string DesktopToolTip => Window.IsPinnedToAllDesktops ? Strings.Windows_Pinned : "";

    /// <summary>Desktop shown in the row. Setting it from the UI moves the window.</summary>
    public DesktopOption? Desktop
    {
        get => _desktop;
        set
        {
            if (value is null || value == _desktop)
            {
                return;
            }

            _desktop = value;
            OnPropertyChanged();
            _moveToDesktop(this, value);
        }
    }
}
