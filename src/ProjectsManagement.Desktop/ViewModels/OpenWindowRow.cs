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

    public OpenWindowRow(WindowEntry window, string? name, WindowNameRule? nameRule, Project? project, DesktopOption? desktop, bool isOnOtherDesktop, Action<OpenWindowRow, DesktopOption> moveToDesktop)
    {
        Window = window;
        OwnName = name;
        NameRule = nameRule;
        Project = project;
        _desktop = desktop;
        IsOnOtherDesktop = isOnOtherDesktop;
        _moveToDesktop = moveToDesktop;
    }

    public WindowEntry Window { get; }

    /// <summary>Name the user gave this one window, or <c>null</c>.</summary>
    public string? OwnName { get; }

    /// <summary>Rule that fits this window, or <c>null</c>. A name given to the window itself wins over it.</summary>
    public WindowNameRule? NameRule { get; }

    /// <summary>Name shown in front of the title: the window's own name, else the rule's.</summary>
    public string? Name => OwnName ?? NameRule?.Name;

    public bool HasOwnName => OwnName is not null;

    public bool HasRuleName => OwnName is null && NameRule is not null;

    /// <summary>The user's name when there is one, otherwise the window title. Used for sorting and messages.</summary>
    public string DisplayName => Name ?? Window.Title;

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
