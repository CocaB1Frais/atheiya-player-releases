using AtheiyaPlayer.Core;

namespace AtheiyaPlayer_App.Services;

/// <summary>Composition root: one client and one auth service for the whole app.</summary>
static class AppServices
{
    // Setting, not a screen: the app is tied to one server (design doc).
    public const string ServerUrl = "https://jellyfin.atheiya.com";

    /// <summary>Settings, pictures and downloads. ATHEIYA_DATA_DIR points a test run elsewhere, so it never touches the user's own.</summary>
    public static readonly string DataDir = Environment.GetEnvironmentVariable("ATHEIYA_DATA_DIR") is { Length: > 0 } other
        ? other : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtheiyaPlayer");

    public static readonly JellyfinClient Client;
    public static readonly AuthService Auth;
    public static readonly ImageCache Images;
    public static readonly Watchlist Watchlist;

    static Task<IReadOnlyList<Library>>? libraries;

    /// <summary>The libraries to show (films and shows), read from the server once per session.</summary>
    public static async Task<IReadOnlyList<Library>> GetLibrariesAsync(CancellationToken ct)
    {
        var task = libraries ??= LoadLibrariesAsync();
        try { return await task.WaitAsync(ct); }
        catch (Exception e) when (e is not OperationCanceledException) { libraries = null; throw; } // let the next call retry
    }

    static async Task<IReadOnlyList<Library>> LoadLibrariesAsync()
    {
        return (await Client.GetLibrariesAsync(CancellationToken.None)).Where(l => l.IsBrowsable).ToList();
    }

    /// <summary>Forgets the session, and the Atheiya sign-in kept by the browser profile (else the next sign-in is automatic).</summary>
    public static void SignOut()
    {
        libraries = null;
        Auth.SignOut();
        try { Directory.Delete(Path.Combine(DataDir, "webview"), true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* not created, or still in use: harmless */ }
    }

    static AppServices()
    {
        Directory.CreateDirectory(DataDir);
        var deviceIdFile = Path.Combine(DataDir, "device-id.txt");
        if (!File.Exists(deviceIdFile)) File.WriteAllText(deviceIdFile, Guid.NewGuid().ToString("N"));
        var deviceId = File.ReadAllText(deviceIdFile).Trim();
        Client = new JellyfinClient(new HttpClient { BaseAddress = new Uri(ServerUrl), Timeout = TimeSpan.FromSeconds(20) }, deviceId);
        Auth = new AuthService(Client, new CredentialStore(ServerUrl, deviceId));
        Watchlist = new Watchlist(Path.Combine(DataDir, "watchlist.txt"));
        Images = new ImageCache(new HttpClient { Timeout = TimeSpan.FromSeconds(20) }, Path.Combine(DataDir, "images"));
    }
}
