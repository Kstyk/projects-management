using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

public partial class ResourceRulesWindow
{
    public ResourceRulesWindow(ResourceRulesViewModel rules)
    {
        DataContext = rules;
        InitializeComponent();
    }
}
