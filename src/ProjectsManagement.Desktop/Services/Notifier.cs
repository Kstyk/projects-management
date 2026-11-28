using ProjectsManagement.Desktop.Localization;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.Services;

/// <summary>Short, non-blocking messages shown at the bottom of the main window.</summary>
public sealed class Notifier(ISnackbarService snackbar)
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(4);

    public void Success(string message) =>
        snackbar.Show(Strings.Notify_Done, message, ControlAppearance.Success, new SymbolIcon(SymbolRegular.CheckmarkCircle24), Duration);

    public void Info(string message) =>
        snackbar.Show(Strings.Notify_Info, message, ControlAppearance.Info, new SymbolIcon(SymbolRegular.Info24), Duration);

    public void Error(string message) =>
        snackbar.Show(Strings.Notify_Error, message, ControlAppearance.Danger, new SymbolIcon(SymbolRegular.DismissCircle24), Duration * 2);

    /// <summary>
    /// Runs a user action and turns any failure into an error message,
    /// so a missing folder or shell never crashes the app.
    /// </summary>
    public void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Error(Describe.Error(ex));
        }
    }

    public async Task TryAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Error(Describe.Error(ex));
        }
    }
}
