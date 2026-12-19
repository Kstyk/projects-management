using System.Windows;
using Microsoft.Win32;
using ProjectsManagement.Desktop.ViewModels;
using ProjectsManagement.Desktop.Views;
using Wpf.Ui.Controls;
using FluentMessageBox = Wpf.Ui.Controls.MessageBox;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Everything that opens a modal window. View models call this instead of creating windows,
/// which keeps them free of UI code.
/// </summary>
public sealed class DialogService
{
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, bool isDestructive = false)
    {
        var dialog = new FluentMessageBox
        {
            Owner = Application.Current.MainWindow,
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["UiFont"],
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            PrimaryButtonAppearance = isDestructive ? ControlAppearance.Danger : ControlAppearance.Primary,
            CloseButtonText = "Cancel",
        };

        return await dialog.ShowDialogAsync() == Wpf.Ui.Controls.MessageBoxResult.Primary;
    }

    public string? PickFolder(string title, string? initialFolder = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            InitialDirectory = initialFolder ?? "",
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }

    public string? PickFileToOpen(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public string? PickFileToSave(string title, string filter, string defaultFileName)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, FileName = defaultFileName };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    /// <returns><c>true</c> when the user clicked Save.</returns>
    public bool EditProject(ProjectEditorViewModel editor) =>
        new ProjectEditorWindow(editor, this) { Owner = Application.Current.MainWindow }.ShowDialog() == true;

    /// <returns><c>true</c> when the user clicked Save.</returns>
    public bool EditCommand(CommandEditorViewModel editor) =>
        new CommandEditorWindow(editor) { Owner = Application.Current.MainWindow }.ShowDialog() == true;

    /// <returns><c>true</c> when the user clicked Save with a valid form.</returns>
    public bool EditWindowName(WindowNameEditorViewModel editor) =>
        new WindowNameEditorWindow(editor) { Owner = ActiveWindow }.ShowDialog() == true;

    /// <summary>Shows the list of window naming rules until the user closes it.</summary>
    public void ShowWindowNameRules(WindowNameRulesViewModel rules) =>
        new WindowNameRulesWindow(rules) { Owner = ActiveWindow }.ShowDialog();

    /// <returns><c>true</c> when the user clicked Save with a valid form.</returns>
    public bool EditResourceRule(ResourceRuleEditorViewModel editor) =>
        new ResourceRuleEditorWindow(editor) { Owner = ActiveWindow }.ShowDialog() == true;

    /// <summary>Shows the list of resource rules until the user closes it.</summary>
    public void ShowResourceRules(ResourceRulesViewModel rules) =>
        new ResourceRulesWindow(rules) { Owner = ActiveWindow }.ShowDialog();

    // The rule editor opens on top of the rule list, so the owner is whichever window is active.
    private static Window ActiveWindow =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive) ?? Application.Current.MainWindow;

    /// <returns>The text entered, or <c>null</c> when the user cancelled.</returns>
    public string? PromptText(string title, string label, string confirmText, string initialText = "", bool isMultiline = true)
    {
        var window = new TextPromptWindow(title, label, confirmText, initialText, isMultiline) { Owner = Application.Current.MainWindow };
        return window.ShowDialog() == true ? window.Text : null;
    }

    /// <returns><c>true</c> when the user confirmed a valid server address and login.</returns>
    public bool AddServer(AddServerViewModel form) =>
        new AddServerWindow(form) { Owner = Application.Current.MainWindow }.ShowDialog() == true;

    /// <returns><c>true</c> when the user clicked Pair with a valid address and code.</returns>
    public bool AddMachine(AddMachineViewModel form) =>
        new AddMachineWindow(form) { Owner = Application.Current.MainWindow }.ShowDialog() == true;
}
