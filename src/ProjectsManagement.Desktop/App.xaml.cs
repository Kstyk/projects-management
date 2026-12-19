using System.Windows;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Core.VirtualDesktops;
using ProjectsManagement.Data;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Desktop.ViewModels;
using ProjectsManagement.Desktop.Views;
using ProjectsManagement.Remote;
using Wpf.Ui;

namespace ProjectsManagement.Desktop;

public partial class App : Application
{
    private ServiceProvider? _services;

    /// <summary>Started with <c>--background</c> (e.g. with Windows): only the tray icon, no window.</summary>
    public bool StartInBackground { get; init; }

    /// <summary>Set while quitting for real, so closing the window no longer just hides it.</summary>
    public bool IsExiting { get; private set; }

    public void ShowMainWindow() => (MainWindow as MainWindow)?.ShowFromTray();

    /// <summary>Quits the app, including the agent, even when "keep running in the background" is on.</summary>
    public void ExitApplication()
    {
        IsExiting = true;
        Shutdown();
    }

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
            _services.GetRequiredService<AppThemeService>().Apply(_services.GetRequiredService<SettingsStore>().Current.Theme);

            var mainWindow = _services.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;

            if (StartInBackground)
            {
                mainWindow.StartHidden();
            }
            else
            {
                mainWindow.Show();
            }

            _ = StartRemoteControlAsync(_services);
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
        // Stops the agent's web server too. Disposed on a background thread: waiting for an async
        // shutdown on the UI thread could deadlock, because the UI thread is the one blocked.
        if (_services is not null)
        {
            // Terminals first and on this thread (their timers belong to it): ends everything they started.
            _services.GetService<TerminalsViewModel>()?.Dispose();
            Task.Run(() => _services.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(5));
        }

        base.OnExit(e);
    }

    /// <summary>Loads the saved remote computers and starts the agent if it is enabled.</summary>
    private static async Task StartRemoteControlAsync(IServiceProvider services)
    {
        var notifier = services.GetRequiredService<Notifier>();
        await notifier.TryAsync(services.GetRequiredService<MachineContext>().LoadRemoteMachinesAsync);
        await notifier.TryAsync(services.GetRequiredService<AgentHost>().ApplySettingsAsync);
        await notifier.TryAsync(services.GetRequiredService<ResourceRuleService>().StartAsync);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Data
        AppDataPaths.EnsureDataFolderExists();
        services.AddDbContextFactory<AppDbContext>(options => options.UseSqlite(AppDataPaths.ConnectionString));
        services.AddSingleton<ProjectRepository>();
        services.AddSingleton<IProjectSource>(provider => provider.GetRequiredService<ProjectRepository>());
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

        // Remote control: this computer as an agent, and other computers it controls
        services.AddSingleton<PairedDeviceStore>();
        services.AddSingleton<RemoteMachineStore>();
        services.AddSingleton<ServerStore>();
        services.AddSingleton<WindowNameStore>();
        services.AddSingleton<WindowNameRuleStore>();
        services.AddSingleton<ResourceRuleStore>();
        services.AddSingleton<ResourceRuleService>();
        services.AddSingleton<PairingCodes>();
        services.AddSingleton<IMainThread, WpfMainThread>();
        services.AddSingleton(provider => new AgentServer(
            provider.GetRequiredService<LocalMachine>(), // the agent always exposes this computer
            provider.GetRequiredService<IMainThread>(),
            provider.GetRequiredService<PairedDeviceStore>(),
            provider.GetRequiredService<PairingCodes>()));
        services.AddSingleton<AgentHost>();

        // UI services
        services.AddSingleton<ISnackbarService, SnackbarService>();
        services.AddSingleton<Notifier>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<AppThemeService>();

        // Pages and window
        services.AddSingleton<TerminalsViewModel>();
        services.AddSingleton<ProjectsViewModel>();
        services.AddSingleton<OverviewViewModel>();
        services.AddSingleton<PortsViewModel>();
        services.AddSingleton<OpenWindowsViewModel>();
        services.AddSingleton<ResourcesViewModel>();
        services.AddSingleton<SessionsViewModel>();
        services.AddSingleton<MachinesViewModel>();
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
