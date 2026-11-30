using AtheiyaPlayer.Core;

namespace AtheiyaPlayer_App.Services;

/// <summary>Composition root: one client and one auth service for the whole app.</summary>
static class AppServices
{
    // Setting, not a screen: the app is tied to one server (design doc).
    public const string ServerUrl = "https://jellyfin.atheiya.com";

    public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtheiyaPlayer");

    public static readonly JellyfinClient Client;
    public static readonly AuthService Auth;
    public static readonly ImageCache Images;

    /// <summary>Forgets the session, and the Atheiya sign-in kept by the browser profile (else the next sign-in is automatic).</summary>
    public static void SignOut()
    {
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
        Images = new ImageCache(new HttpClient { Timeout = TimeSpan.FromSeconds(20) }, Path.Combine(DataDir, "images"));
    }
}
