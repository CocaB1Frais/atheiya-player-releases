using Velopack;
using Velopack.Sources;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// Checks for a newer version and installs it (Velopack): the login and settings live outside the install folder, so they survive.
/// Everything is silent when the app is not installed (a dev build), when there is no network, or when nothing is published.
/// </summary>
static class Updater
{
    /// <summary>Where releases are published. Empty disables updates until the repository exists (docs/RELEASING.md).</summary>
    const string GithubRepoUrl = "https://github.com/CocaB1Frais/atheiya-player-releases";

    /// <summary>For tests: a folder or address holding the packed releases, replaces <see cref="GithubRepoUrl"/>.</summary>
    const string FeedOverrideVariable = "ATHEIYA_UPDATE_FEED";

    static UpdateManager? manager;
    static UpdateInfo? found;

    static UpdateManager? Manager
    {
        get
        {
            if (manager is not null) return manager;
            var feed = Environment.GetEnvironmentVariable(FeedOverrideVariable);
            IUpdateSource? source = !string.IsNullOrWhiteSpace(feed)
                ? (Directory.Exists(feed) ? new SimpleFileSource(new DirectoryInfo(feed)) : new SimpleWebSource(feed))
                : GithubRepoUrl.Length > 0 ? new GithubSource(GithubRepoUrl, null, false) : null;
            if (source is null) return null;
            var m = new UpdateManager(source);
            return m.IsInstalled ? manager = m : null;
        }
    }

    /// <summary>The installed version, or the build's own when running from source.</summary>
    public static string Version =>
        Manager?.CurrentVersion?.ToString() ?? System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "?";

    /// <summary>The newer version that is available, or null (also null on any failure).</summary>
    public static async Task<string?> CheckAsync()
    {
        try
        {
            if (Manager is not { } m) return null;
            found = await m.CheckForUpdatesAsync();
            return found?.TargetFullRelease.Version.ToString();
        }
        catch (Exception) { found = null; return null; }
    }

    /// <summary>Downloads the version found by <see cref="CheckAsync"/>. Returns false when it could not.</summary>
    public static async Task<bool> DownloadAsync(Action<int> progress)
    {
        try
        {
            if (Manager is not { } m || found is not { } update) return false;
            await m.DownloadUpdatesAsync(update, progress);
            return true;
        }
        catch (Exception) { return false; }
    }

    /// <summary>Closes the app and starts it again on the downloaded version. Does not return when it works.</summary>
    public static void ApplyAndRestart()
    {
        if (Manager is { } m && found is { } update) m.ApplyUpdatesAndRestart(update);
    }
}
