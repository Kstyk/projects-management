using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Desktop.ViewModels;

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

    /// <summary>ListBox.SelectedItems cannot be bound, so the view hands the selection to the view model.</summary>
    private void OnProjectSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is ProjectsViewModel viewModel)
        {
            viewModel.SelectedProjects = ProjectList.SelectedItems.Cast<Project>().ToList();
        }
    }

    private void OnClearSelectionClick(object sender, RoutedEventArgs e) => ProjectList.UnselectAll();
}
