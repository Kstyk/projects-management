using Velopack;

namespace ProjectsManagement.Desktop;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Must run before anything else: when the installer or updater starts the app with
        // special arguments (install, update, uninstall), Velopack handles them and exits.
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
