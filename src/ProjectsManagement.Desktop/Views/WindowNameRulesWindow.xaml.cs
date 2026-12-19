using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

public partial class WindowNameRulesWindow
{
    public WindowNameRulesWindow(WindowNameRulesViewModel rules)
    {
        DataContext = rules;
        InitializeComponent();
    }
}
