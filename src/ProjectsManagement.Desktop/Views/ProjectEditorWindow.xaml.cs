using System.Windows;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

public partial class ProjectEditorWindow
{
    private readonly ProjectEditorViewModel _editor;
    private readonly DialogService _dialogs;

    public ProjectEditorWindow(ProjectEditorViewModel editor, DialogService dialogs)
    {
        _editor = editor;
        _dialogs = dialogs;
        DataContext = editor;

        InitializeComponent();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var folder = _dialogs.PickFolder("Choose the project folder", _editor.Path);
        if (folder is not null)
        {
            _editor.Path = folder;
        }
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
