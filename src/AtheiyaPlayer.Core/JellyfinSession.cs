namespace AtheiyaPlayer.Core;

public sealed record JellyfinSession(string ServerUrl, string UserId, string AccessToken, string DeviceId);

/// <summary>Where the session survives between launches (Windows Credential Locker in the app).</summary>
public interface ITokenStore
{
    JellyfinSession? Load();
    void Save(JellyfinSession session);
    void Clear();
}

/// <summary>The server refused the token (HTTP 401) on a signed-in call: the user must sign in again.</summary>
public sealed class SessionExpiredException : Exception;

/// <summary>Wrong name or password, or the sign-in itself was refused (HTTP 401 on a sign-in call).</summary>
public sealed class LoginFailedException : Exception;

/// <summary>The server could not be reached (no network, refused, timed out).</summary>
public sealed class ServerUnreachableException(Exception inner) : Exception("Server unreachable", inner);
