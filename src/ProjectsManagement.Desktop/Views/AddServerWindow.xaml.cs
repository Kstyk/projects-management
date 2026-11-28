using System.Windows;
using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

public partial class AddServerWindow
{
    private readonly AddServerViewModel _form;

    public AddServerWindow(AddServerViewModel form)
    {
        _form = form;
        DataContext = form;

        InitializeComponent();
        Loaded += (_, _) => HostBox.Focus();
    }

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        // PasswordBox cannot be data-bound, so the password is copied when the user confirms.
        _form.Password = PasswordInput.Password;

        var error = _form.Validate();
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }
}
