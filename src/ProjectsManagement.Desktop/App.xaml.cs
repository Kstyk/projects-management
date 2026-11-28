using System.Windows;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Desktop.ViewModels;
using ProjectsManagement.Desktop.Views;
using Wpf.Ui;

namespace ProjectsManagement.Desktop;

public partial class App : Application
{
    private ServiceProvider? _services;

    // Deliberately synchronous: the UI language set here must stay in effect for the whole app,
    // and .NET resets a culture set inside an async method once that method completes.
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            _services = ConfigureServices();
            PrepareDatabase(_services);

            // Before any window exists: views read their texts once, when they are created.
            Languages.Apply(_services.GetRequiredService<SettingsStore>().Current.Language);

            var mainWindow = _services.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                Strings.FormatApp_StartupFailed(ex.Message),
                AppInfo.Name,
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Data
        AppDataPaths.EnsureDataFolderExists();
        services.AddDbContextFactory<AppDbContext>(options => options.UseSqlite(AppDataPaths.ConnectionString));
        services.AddSingleton<ProjectRepository>();
        services.AddSingleton<SettingsStore>();
        services.AddSingleton<ProjectTransferService>();

        // System integration
        services.AddSingleton(provider =>
        {
            var settings = provider.GetRequiredService<SettingsStore>();
            return new ShellLocator(() => settings.Current.GitInstallFolder);
        });
        services.AddSingleton<ShellLauncher>();
        services.AddSingleton<VirtualDesktopService>();
        services.AddSingleton<LocalMachine>();
        services.AddSingleton<MachineContext>();
        services.AddSingleton<UpdateService>();

        // UI services
        services.AddSingleton<ISnackbarService, SnackbarService>();
        services.AddSingleton<Notifier>();
        services.AddSingleton<DialogService>();

        // Pages and window
        services.AddSingleton<ProjectsViewModel>();
        services.AddSingleton<PortsViewModel>();
        services.AddSingleton<OpenWindowsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }

    /// <summary>Creates the database on first run and applies schema changes after an update.</summary>
    private static void PrepareDatabase(IServiceProvider services)
    {
        var contextFactory = services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        using (var db = contextFactory.CreateDbContext())
        {
            db.Database.Migrate();
        }

        services.GetRequiredService<SettingsStore>().Load();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Last line of defence: show the error instead of silently crashing.
        System.Windows.MessageBox.Show(
            Strings.FormatApp_UnexpectedError(e.Exception.Message),
            AppInfo.Name,
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }
}
