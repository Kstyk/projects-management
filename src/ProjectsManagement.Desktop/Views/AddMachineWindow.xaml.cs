using System.Windows;
using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

public partial class AddMachineWindow
{
    private readonly AddMachineViewModel _form;

    public AddMachineWindow(AddMachineViewModel form)
    {
        _form = form;
        DataContext = form;

        InitializeComponent();
        Loaded += (_, _) =>
        {
            AddressBox.Focus();
            form.SearchCommand.Execute(null);
        };
    }

    private void OnPairClick(object sender, RoutedEventArgs e)
    {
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
