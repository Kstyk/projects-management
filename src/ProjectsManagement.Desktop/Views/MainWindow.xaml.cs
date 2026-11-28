using System.Windows;
using ProjectsManagement.Desktop.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Appearance;

namespace ProjectsManagement.Desktop.Views;

public partial class MainWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel, ISnackbarService snackbarService)
    {
        _viewModel = viewModel;
        DataContext = viewModel;

        InitializeComponent();

        snackbarService.SetSnackbarPresenter(SnackbarPresenter);
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Follow the Windows light/dark setting, also when it changes while the app is running.
        ApplicationThemeManager.ApplySystemTheme();
        SystemThemeWatcher.Watch(this);

        await _viewModel.InitializeAsync();
    }
}
