using System.Windows;
using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

public partial class ResourceRuleEditorWindow
{
    private readonly ResourceRuleEditorViewModel _editor;

    public ResourceRuleEditorWindow(ResourceRuleEditorViewModel editor)
    {
        _editor = editor;
        DataContext = editor;

        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (editor.CanChangeProgram)
            {
                ProgramBox.Focus();
            }
        };
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var error = _editor.Validate();
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }
}
