using System.Diagnostics;

namespace AtheiyaPlayer.Core;

public enum SignInOutcome { Success, Cancelled, Failed }

/// <summary>The three ways in (Atheiya SSO, password, Quick Connect) and restoring the saved session at launch.</summary>
public sealed class AuthService(JellyfinClient client, ITokenStore store, TimeSpan? pollEvery = null)
{
    static readonly TimeSpan QuickConnectTimeout = TimeSpan.FromMinutes(5);
    readonly TimeSpan poll = pollEvery ?? TimeSpan.FromSeconds(2);

    /// <param name="openSsoWindow">Opens the Atheiya window and returns the credentials JSON, or null if the user closed it.</param>
    public async Task<SignInOutcome> SignInWithAtheiyaAsync(Func<Task<string?>> openSsoWindow, CancellationToken ct)
    {
        string? json;
        try { json = await openSsoWindow(); }
        catch (OperationCanceledException) { return SignInOutcome.Cancelled; }
        catch { return SignInOutcome.Failed; }
        if (json is null) return SignInOutcome.Cancelled;
        var session = SsoSession.TryParse(json, client.ServerUrl, client.DeviceId);
        if (session is null) return SignInOutcome.Failed;
        client.Session = session;
        store.Save(session);
        return SignInOutcome.Success;
    }

    public async Task<SignInOutcome> SignInWithPasswordAsync(string user, string password, CancellationToken ct)
    {
        try { store.Save(await client.LoginAsync(user, password, ct)); return SignInOutcome.Success; }
        catch (Exception e) when (e is LoginFailedException or ServerUnreachableException) { return SignInOutcome.Failed; }
    }

    /// <param name="showCode">Called once with the 6-digit code the user must approve in Jellyfin web.</param>
    public async Task<SignInOutcome> SignInWithQuickConnectAsync(Func<string, Task> showCode, CancellationToken ct)
    {
        try
        {
            var ticket = await client.StartQuickConnectAsync(ct);
            await showCode(ticket.Code);
            var clock = Stopwatch.StartNew();
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                if (await client.PollQuickConnectAsync(ticket, ct) is { } session) { store.Save(session); return SignInOutcome.Success; }
                if (clock.Elapsed > QuickConnectTimeout) return SignInOutcome.Failed;
                await Task.Delay(poll, ct);
            }
        }
        catch (OperationCanceledException) { return SignInOutcome.Cancelled; }
        // 401 on /QuickConnect/Initiate means the server has Quick Connect turned off.
        catch (Exception e) when (e is LoginFailedException or ServerUnreachableException or SessionExpiredException) { return SignInOutcome.Failed; }
    }

    /// <summary>Loads the saved session and checks its token. Null when none or refused; throws ServerUnreachableException
    /// (keeping the saved session) when the server cannot be reached.</summary>
    public async Task<JellyfinSession?> RestoreAsync(CancellationToken ct)
    {
        if (store.Load() is not { } session) return null;
        client.Session = session;
        try { await client.ValidateSessionAsync(ct); return session; }
        catch (SessionExpiredException) { SignOut(); return null; }
    }

    public void SignOut()
    {
        store.Clear();
        client.Session = null;
    }
}
