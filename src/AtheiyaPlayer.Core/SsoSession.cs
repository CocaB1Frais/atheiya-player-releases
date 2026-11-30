using System.Text.Json;

namespace AtheiyaPlayer.Core;

/// <summary>Reads the session Jellyfin web writes in localStorage["jellyfin_credentials"] after the Atheiya SSO page.</summary>
public static class SsoSession
{
    public static JellyfinSession? TryParse(string? credentialsJson, string serverUrl, string deviceId)
    {
        if (string.IsNullOrWhiteSpace(credentialsJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(credentialsJson);
            if (!doc.RootElement.TryGetProperty("Servers", out var servers) || servers.ValueKind != JsonValueKind.Array || servers.GetArrayLength() == 0)
                return null;
            var s = servers[0];
            var token = s.TryGetProperty("AccessToken", out var t) ? t.GetString() : null;
            var user = s.TryGetProperty("UserId", out var u) ? u.GetString() : null;
            return string.IsNullOrEmpty(token) || string.IsNullOrEmpty(user) ? null : new JellyfinSession(serverUrl, user, token, deviceId);
        }
        catch (JsonException) { return null; }
    }
}
