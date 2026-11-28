using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

public partial class SettingsViewModel(
    SettingsStore settings,
    ShellLocator shellLocator,
    ProjectTransferService transfer,
    UpdateService updates,
    DialogService dialogs,
    AppThemeService theme,
    Notifier notifier) : PageViewModel
{
    public override string Title => Strings.Page_Settings;

    public override SymbolRegular Icon => SymbolRegular.Settings24;

    public string Version => updates.CurrentVersion;

    public string DataFolder => AppDataPaths.DataFolder;

    public bool IsAdministrator => Elevation.IsAdministrator;

    public bool IsInstalled => updates.IsInstalled;

    public IReadOnlyList<LanguageOption> AvailableLanguages => Languages.All;

    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new(ThemePreference.System, Strings.Theme_System),
        new(ThemePreference.Dark, Strings.Theme_Dark),
        new(ThemePreference.Light, Strings.Theme_Light),
    ];

    [ObservableProperty]
    public partial ThemeOption? SelectedTheme { get; set; }

    [ObservableProperty]
    public partial LanguageOption? SelectedLanguage { get; set; }

    [ObservableProperty]
    public partial string GitInstallFolder { get; set; } = "";

    [ObservableProperty]
    public partial bool CheckForUpdatesOnStartup { get; set; }

    [ObservableProperty]
    public partial bool RunInBackground { get; set; }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial string DetectedGitFolder { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<DetectedTool> DetectedTools { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    public partial bool IsCheckingForUpdates { get; set; }

    public override Task OnActivatedAsync()
    {
        GitInstallFolder = settings.Current.GitInstallFolder ?? "";
        CheckForUpdatesOnStartup = settings.Current.CheckForUpdatesOnStartup;
        RunInBackground = settings.Current.RunInBackground;
        StartWithWindows = StartupRegistration.IsEnabled;
        SelectedTheme = ThemeOptions.First(option => option.Preference == settings.Current.Theme);
        SelectedLanguage = Languages.All.FirstOrDefault(language => language.CultureName == settings.Current.Language)
            ?? Languages.All[0];

        RefreshDetectedTools();
        return Task.CompletedTask;
    }

    /// <summary>The theme changes and is saved right away: unlike the language, it needs no restart.</summary>
    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value is null || value.Preference == settings.Current.Theme)
        {
            return;
        }

        theme.Apply(value.Preference);
        _ = notifier.TryAsync(() => settings.SaveAsync(settings.Current with { Theme = value.Preference }));
    }

    // Starting hidden with Windows only makes sense if closing the window keeps the app running.
    partial void OnStartWithWindowsChanged(bool value)
    {
        if (value)
        {
            RunInBackground = true;
        }
    }

    partial void OnRunInBackgroundChanged(bool value)
    {
        if (!value)
        {
            StartWithWindows = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var newLanguage = SelectedLanguage?.CultureName;
        var languageChanged = newLanguage != settings.Current.Language;

        await notifier.TryAsync(async () =>
        {
            await settings.SaveAsync(settings.Current with
            {
                GitInstallFolder = string.IsNullOrWhiteSpace(GitInstallFolder) ? null : GitInstallFolder.Trim(),
                CheckForUpdatesOnStartup = CheckForUpdatesOnStartup,
                Language = newLanguage,
                RunInBackground = RunInBackground,
            });

            if (StartWithWindows)
            {
                StartupRegistration.Enable();
            }
            else
            {
                StartupRegistration.Disable();
            }

            RefreshDetectedTools();
            notifier.Success(Strings.Settings_Saved);
        });

        if (languageChanged && await dialogs.ConfirmAsync(
                Strings.Settings_RestartRequiredTitle,
                Strings.Settings_RestartForLanguage,
                Strings.Settings_RestartNow))
        {
            Elevation.Restart();
        }
    }

    [RelayCommand]
    private void BrowseGitFolder()
    {
        var folder = dialogs.PickFolder(Strings.Settings_PickGitFolder);
        if (folder is not null)
        {
            GitInstallFolder = folder;
        }
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        var file = dialogs.PickFileToSave(Strings.Settings_ExportTitle, Strings.Settings_JsonFilter, $"projects-{Environment.MachineName}.json");
        if (file is null)
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            await using var stream = File.Create(file);
            await transfer.ExportAsync(stream);
            notifier.Success(Strings.FormatSettings_Exported(file));
        });
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        var file = dialogs.PickFileToOpen(Strings.Settings_ImportTitle, Strings.Settings_JsonFilter);
        if (file is null)
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            await using var stream = File.OpenRead(file);
            var result = await transfer.ImportAsync(stream);

            notifier.Success(result.Skipped == 0
                ? Strings.FormatSettings_Imported(result.Added)
                : Strings.FormatSettings_ImportedWithSkipped(result.Added, result.Skipped));
        });
    }

    [RelayCommand]
    private void OpenDataFolder() =>
        notifier.Try(() => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{DataFolder}\"") { UseShellExecute = true }));

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private async Task CheckForUpdatesAsync()
    {
        if (!updates.IsInstalled)
        {
            notifier.Info(Strings.Settings_UpdatesOnlyInstalled);
            return;
        }

        IsCheckingForUpdates = true;
        try
        {
            var update = await updates.CheckForUpdateAsync();
            if (update is null)
            {
                notifier.Success(Strings.Settings_UpToDate);
                return;
            }

            var install = await dialogs.ConfirmAsync(
                Strings.Settings_UpdateAvailableTitle,
                Strings.FormatSettings_UpdateAvailableMessage(update.TargetFullRelease.Version),
                Strings.Update_InstallButton);

            if (install)
            {
                await updates.InstallAndRestartAsync(update);
            }
        }
        catch (Exception ex)
        {
            notifier.Error(Strings.FormatSettings_UpdateCheckFailed(ex.Message));
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    private bool CanCheckForUpdates() => !IsCheckingForUpdates;

    [RelayCommand]
    private void RestartAsAdministrator()
    {
        if (!Elevation.Restart(asAdministrator: true))
        {
            notifier.Info(Strings.Settings_RestartCancelled);
        }
    }

    private void RefreshDetectedTools()
    {
        DetectedGitFolder = shellLocator.FindGitInstallFolder() ?? Strings.Common_NotFound;

        DetectedTools =
        [
            .. Enum.GetValues<ShellKind>().Select(shell => new DetectedTool(Describe.Shell(shell), shellLocator.Find(shell))),
            new DetectedTool("Visual Studio Code", shellLocator.FindVisualStudioCode()),
        ];
    }
}

/// <summary>A shell or editor and where it was found, shown on the Settings page.</summary>
public sealed record DetectedTool(string Name, string? Path)
{
    public bool IsFound => Path is not null && File.Exists(Path);

    public string Location => IsFound ? Path! : Strings.Common_NotFound;
}

/// <summary>An entry of the theme picker.</summary>
public sealed record ThemeOption(ThemePreference Preference, string Label);
