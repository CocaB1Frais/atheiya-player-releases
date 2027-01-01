using Velopack;
using Velopack.Sources;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// Keeps the app up to date by itself (Velopack): at launch a newer version is downloaded in silence, and installed when the app closes,
/// so the next launch is on it. If the PC was switched off first, Velopack installs it at the next launch instead.
/// The login and settings live outside the install folder, so they survive.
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

    /// <summary>The newer version is on this PC: closing the app, or <see cref="ApplyAndRestart"/>, installs it.</summary>
    public static bool Ready { get; private set; }

    /// <summary>A phone's shared connection or a data plan: a version can weigh 260 MB, so it is not downloaded without asking.</summary>
    public static bool OnMeteredNetwork
    {
        get
        {
            try { return Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile()?.GetConnectionCost().NetworkCostType is not (null or Windows.Networking.Connectivity.NetworkCostType.Unrestricted or Windows.Networking.Connectivity.NetworkCostType.Unknown); }
            catch (Exception) { return false; }
        }
    }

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
            if (Ready) return found?.TargetFullRelease.Version.ToString(); // already here: nothing to ask again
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
            return Ready = true;
        }
        catch (Exception) { return false; }
    }

    /// <summary>Closes the app and starts it again on the downloaded version. Does not return when it works.</summary>
    public static void ApplyAndRestart()
    {
        if (Manager is { } m && found is { } update) m.ApplyUpdatesAndRestart(update);
    }

    /// <summary>To call as the app closes: the updater waits for it to be gone, then installs the downloaded version without opening anything.</summary>
    public static void InstallAfterExit()
    {
        if (!Ready) return;
        try { Manager?.WaitExitThenApplyUpdates(found, silent: true, restart: false); }
        catch (Exception) { /* it will be installed at the next launch */ }
    }
}
