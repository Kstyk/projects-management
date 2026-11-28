using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace ProjectsManagement.Data;

/// <summary>Light or dark look of the app.</summary>
public enum ThemePreference
{
    /// <summary>Follow the Windows setting, including when it changes.</summary>
    System,
    Dark,
    Light,
}

/// <summary>User preferences for this computer.</summary>
public sealed record AppSettings
{
    /// <summary>Git for Windows install folder; <c>null</c> means "detect automatically".</summary>
    public string? GitInstallFolder { get; init; }

    public bool CheckForUpdatesOnStartup { get; init; } = true;

    /// <summary>UI language as a culture name ("en", "pl"); <c>null</c> follows the Windows language.</summary>
    public string? Language { get; init; }

    /// <summary>Lets paired devices control this computer over the network. Off by default.</summary>
    public bool AgentEnabled { get; init; }

    /// <summary>TCP port the agent listens on.</summary>
    public int AgentPort { get; init; } = DefaultAgentPort;

    /// <summary>Closing the window keeps the app (and the agent) running in the notification area.</summary>
    public bool RunInBackground { get; init; }

    public ThemePreference Theme { get; init; } = ThemePreference.System;

    public const int DefaultAgentPort = 47800;
}

/// <summary>
/// Persists <see cref="AppSettings"/> as rows in the key/value Settings table,
/// so adding a new setting never needs a database migration.
/// </summary>
public sealed class SettingsStore(IDbContextFactory<AppDbContext> contextFactory)
{
    private const string GitInstallFolderKey = "GitInstallFolder";
    private const string CheckForUpdatesOnStartupKey = "CheckForUpdatesOnStartup";
    private const string LanguageKey = "Language";
    private const string AgentEnabledKey = "AgentEnabled";
    private const string AgentPortKey = "AgentPort";
    private const string RunInBackgroundKey = "RunInBackground";
    private const string ThemeKey = "Theme";

    /// <summary>Last loaded or saved settings, for code that cannot await (e.g. shell lookup).</summary>
    public AppSettings Current { get; private set; } = new();

    /// <summary>
    /// Reads the settings. Called once at startup, before any window exists, so it is synchronous:
    /// the UI language must be set on the main thread outside any async method,
    /// otherwise .NET restores the previous culture when that method completes.
    /// </summary>
    public AppSettings Load()
    {
        using var db = contextFactory.CreateDbContext();
        var values = db.Settings.ToDictionary(setting => setting.Key, setting => setting.Value);

        var defaults = new AppSettings();
        Current = new AppSettings
        {
            GitInstallFolder = values.GetValueOrDefault(GitInstallFolderKey),
            CheckForUpdatesOnStartup = bool.TryParse(values.GetValueOrDefault(CheckForUpdatesOnStartupKey), out var check)
                ? check
                : defaults.CheckForUpdatesOnStartup,
            Language = values.GetValueOrDefault(LanguageKey),
            AgentEnabled = bool.TryParse(values.GetValueOrDefault(AgentEnabledKey), out var agentEnabled) && agentEnabled,
            AgentPort = int.TryParse(values.GetValueOrDefault(AgentPortKey), out var agentPort) ? agentPort : defaults.AgentPort,
            RunInBackground = bool.TryParse(values.GetValueOrDefault(RunInBackgroundKey), out var runInBackground) && runInBackground,
            Theme = Enum.TryParse<ThemePreference>(values.GetValueOrDefault(ThemeKey), out var theme) ? theme : defaults.Theme,
        };

        return Current;
    }

    public async Task SaveAsync(AppSettings settings)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        await SetAsync(db, GitInstallFolderKey, string.IsNullOrWhiteSpace(settings.GitInstallFolder) ? null : settings.GitInstallFolder);
        await SetAsync(db, CheckForUpdatesOnStartupKey, settings.CheckForUpdatesOnStartup.ToString());
        await SetAsync(db, LanguageKey, string.IsNullOrWhiteSpace(settings.Language) ? null : settings.Language);
        await SetAsync(db, AgentEnabledKey, settings.AgentEnabled.ToString());
        await SetAsync(db, AgentPortKey, settings.AgentPort.ToString(CultureInfo.InvariantCulture));
        await SetAsync(db, RunInBackgroundKey, settings.RunInBackground.ToString());
        await SetAsync(db, ThemeKey, settings.Theme.ToString());

        await db.SaveChangesAsync();
        Current = settings;
    }

    private static async Task SetAsync(AppDbContext db, string key, string? value)
    {
        var setting = await db.Settings.FindAsync(key);

        if (setting is null)
        {
            db.Settings.Add(new AppSetting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }
    }
}
