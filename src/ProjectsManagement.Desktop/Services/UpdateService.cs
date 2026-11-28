using Velopack;
using Velopack.Sources;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Checks GitHub Releases for a newer version and installs it.
/// Only works in an installed copy; when running from Visual Studio there is nothing to update.
/// </summary>
public sealed class UpdateService
{
    private readonly UpdateManager _manager =
        new(new GithubSource(AppInfo.RepositoryUrl, accessToken: null, prerelease: false));

    public bool IsInstalled => _manager.IsInstalled;

    public string CurrentVersion => _manager.CurrentVersion?.ToString() ?? AppInfo.Version;

    /// <returns>The available update, or <c>null</c> when already up to date (or not installed).</returns>
    public async Task<UpdateInfo?> CheckForUpdateAsync()
    {
        if (!IsInstalled)
        {
            return null;
        }

        return await _manager.CheckForUpdatesAsync();
    }

    /// <summary>Downloads the update, then closes the app, installs it and starts the new version.</summary>
    public async Task InstallAndRestartAsync(UpdateInfo update, Action<int>? reportProgress = null)
    {
        await _manager.DownloadUpdatesAsync(update, reportProgress);
        _manager.ApplyUpdatesAndRestart(update);
    }
}
