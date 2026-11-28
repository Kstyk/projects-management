using ProjectsManagement.Desktop.Services;
using Velopack;

namespace ProjectsManagement.Desktop;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must run before anything else: when the installer or updater starts the app with
        // special arguments (install, update, uninstall), Velopack handles them and exits.
        VelopackApp.Build().Run();

        using var instance = new SingleInstance();
        if (!instance.IsFirstInstance)
        {
            var isRestart = args.Contains(StartupRegistration.RestartedArgument);
            if (!isRestart)
            {
                instance.AskFirstInstanceToShow();
                return;
            }

            if (!instance.WaitForPreviousInstanceToExit(TimeSpan.FromSeconds(15)))
            {
                return;
            }
        }

        var app = new App
        {
            StartInBackground = args.Contains(StartupRegistration.BackgroundArgument),
        };
        instance.ListenForShowRequests(() => app.Dispatcher.InvokeAsync(app.ShowMainWindow));

        app.InitializeComponent();
        app.Run();
    }
}
