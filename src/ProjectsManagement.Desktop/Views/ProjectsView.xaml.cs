using System.Windows;
using System.Windows.Controls.Primitives;

namespace ProjectsManagement.Desktop.Views;

public partial class ProjectsView
{
    public ProjectsView()
    {
        InitializeComponent();
    }

    /// <summary>"Other shell" opens its menu on a normal click, not only on right-click.</summary>
    private void OnOtherShellClick(object sender, RoutedEventArgs e)
    {
        var menu = OtherShellButton.ContextMenu;
        menu.PlacementTarget = OtherShellButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
