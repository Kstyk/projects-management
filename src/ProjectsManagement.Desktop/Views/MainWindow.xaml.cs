using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Desktop.ViewModels;
using Wpf.Ui;

namespace ProjectsManagement.Desktop.Views;

public partial class MainWindow
{
    private readonly MainViewModel _viewModel;
    private readonly SettingsStore _settings;
    private readonly AppThemeService _theme;
    private bool _isInitialized;

    public MainWindow(MainViewModel viewModel, ISnackbarService snackbarService, SettingsStore settings, AppThemeService theme)
    {
        _viewModel = viewModel;
        _settings = settings;
        _theme = theme;
        DataContext = viewModel;

        InitializeComponent();

        snackbarService.SetSnackbarPresenter(SnackbarPresenter);
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private static App CurrentApp => (App)Application.Current;

    /// <summary>
    /// Starts with only the tray icon. The window gets a handle (needed by the tray icon)
    /// but is not shown until the user opens it.
    /// </summary>
    public void StartHidden()
    {
        new WindowInteropHelper(this).EnsureHandle();
        RegisterTrayIcon();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        RegisterTrayIcon();

        // Loaded fires again when the window is shown after being hidden; initialise only once.
        if (_isInitialized)
        {
            return;
        }

        _isInitialized = true;

        // With the "same as Windows" theme, follow Windows when it switches light/dark.
        _theme.Attach(this);

        await _viewModel.InitializeAsync();
    }

    /// <summary>With "keep running in the background" on, closing only hides the window.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_settings.Current.RunInBackground && !CurrentApp.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void RegisterTrayIcon()
    {
        if (!TrayIcon.IsRegistered)
        {
            TrayIcon.Register();
        }
    }

    private void OnTrayOpen(object sender, RoutedEventArgs e) => ShowFromTray();

    private void OnTrayExit(object sender, RoutedEventArgs e) => CurrentApp.ExitApplication();
}
