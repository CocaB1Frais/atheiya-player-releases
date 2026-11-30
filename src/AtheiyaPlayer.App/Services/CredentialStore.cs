using AtheiyaPlayer.Core;
using Windows.Security.Credentials;

namespace AtheiyaPlayer_App.Services;

/// <summary>Keeps the session in the Windows Credential Locker: user id as name, access token as secret.</summary>
sealed class CredentialStore(string serverUrl, string deviceId) : ITokenStore
{
    const string Resource = "AtheiyaPlayer";
    readonly PasswordVault vault = new();

    public JellyfinSession? Load()
    {
        try
        {
            var c = vault.FindAllByResource(Resource).FirstOrDefault();
            if (c is null) return null;
            c.RetrievePassword();
            return new JellyfinSession(serverUrl, c.UserName, c.Password, deviceId);
        }
        catch (Exception) { return null; } // FindAllByResource throws when nothing is stored
    }

    public void Save(JellyfinSession session)
    {
        Clear();
        vault.Add(new PasswordCredential(Resource, session.UserId, session.AccessToken));
    }

    public void Clear()
    {
        try { foreach (var c in vault.FindAllByResource(Resource).ToList()) vault.Remove(c); }
        catch (Exception) { /* nothing stored */ }
    }
}
