using System.Net;

namespace AtheiyaPlayer.Core.Tests;

sealed class MemoryTokenStore : ITokenStore
{
    public JellyfinSession? Saved { get; private set; }
    public JellyfinSession? Load() => Saved;
    public void Save(JellyfinSession s) => Saved = s;
    public void Clear() => Saved = null;
}

public class AuthServiceTests
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";
    const string Credentials = """{"Servers":[{"AccessToken":"tok123","UserId":"usr456"}]}""";
    static readonly JellyfinSession Stored = new("https://jf.test", "u9", "old", "dev1");

    static (AuthService auth, MemoryTokenStore store, JellyfinClient client) Make(FakeServer server)
    {
        var store = new MemoryTokenStore();
        var client = FakeServer.Client(server);
        return (new AuthService(client, store, TimeSpan.Zero), store, client);
    }

    [Fact]
    public async Task SignInWithAtheiya_returns_Cancelled_when_window_closed_without_credentials()
    {
        var (auth, store, _) = Make(new FakeServer());

        var outcome = await auth.SignInWithAtheiyaAsync(() => Task.FromResult<string?>(null), CancellationToken.None);

        Assert.Equal(SignInOutcome.Cancelled, outcome);
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task SignInWithAtheiya_returns_Failed_when_json_unparseable()
    {
        var (auth, store, _) = Make(new FakeServer());

        var outcome = await auth.SignInWithAtheiyaAsync(() => Task.FromResult<string?>("not json"), CancellationToken.None);

        Assert.Equal(SignInOutcome.Failed, outcome);
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task SignInWithAtheiya_saves_session_on_success()
    {
        var (auth, store, client) = Make(new FakeServer());

        var outcome = await auth.SignInWithAtheiyaAsync(() => Task.FromResult<string?>(Credentials), CancellationToken.None);

        var expected = new JellyfinSession("https://jf.test", "usr456", "tok123", "dev1");
        Assert.Equal(SignInOutcome.Success, outcome);
        Assert.Equal(expected, store.Saved);
        Assert.Equal(expected, client.Session);
    }

    [Fact]
    public async Task SignInWithAtheiya_returns_Failed_when_the_window_throws()
    {
        var (auth, _, _) = Make(new FakeServer());

        var outcome = await auth.SignInWithAtheiyaAsync(() => throw new InvalidOperationException("webview crashed"), CancellationToken.None);

        Assert.Equal(SignInOutcome.Failed, outcome);
    }

    [Fact]
    public async Task SignInWithPassword_saves_session_on_success()
    {
        var (auth, store, _) = Make(new FakeServer().On("POST", "/Users/AuthenticateByName", Auth));

        var outcome = await auth.SignInWithPasswordAsync("willy", "pw", CancellationToken.None);

        Assert.Equal(SignInOutcome.Success, outcome);
        Assert.Equal(new JellyfinSession("https://jf.test", "u1", "t1", "dev1"), store.Saved);
    }

    [Fact]
    public async Task SignInWithPassword_returns_Failed_for_wrong_password()
    {
        var (auth, store, _) = Make(new FakeServer().On("POST", "/Users/AuthenticateByName", "{}", HttpStatusCode.Unauthorized));

        Assert.Equal(SignInOutcome.Failed, await auth.SignInWithPasswordAsync("willy", "bad", CancellationToken.None));
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task SignInWithPassword_returns_Failed_when_the_server_errors()
    {
        var (auth, store, _) = Make(new FakeServer().On("POST", "/Users/AuthenticateByName", "{}", HttpStatusCode.BadGateway));

        Assert.Equal(SignInOutcome.Failed, await auth.SignInWithPasswordAsync("willy", "pw", CancellationToken.None));
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task SignInWithQuickConnect_returns_Failed_when_quick_connect_is_turned_off()
    {
        // Jellyfin answers 401 to /QuickConnect/Initiate when the feature is off.
        var (auth, store, _) = Make(new FakeServer().On("POST", "/QuickConnect/Initiate", "{}", HttpStatusCode.Unauthorized));

        var outcome = await auth.SignInWithQuickConnectAsync(_ => Task.CompletedTask, CancellationToken.None);

        Assert.Equal(SignInOutcome.Failed, outcome);
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task SignInWithQuickConnect_shows_code_then_saves_session_after_approval()
    {
        var server = new FakeServer()
            .On("POST", "/QuickConnect/Initiate", """{"Code":"123456","Secret":"sec","Authenticated":false}""")
            .Sequence("GET", "/QuickConnect/Connect", """{"Authenticated":false}""", """{"Authenticated":false}""", """{"Authenticated":true}""")
            .On("POST", "/Users/AuthenticateWithQuickConnect", Auth);
        var (auth, store, _) = Make(server);
        string? shown = null;

        var outcome = await auth.SignInWithQuickConnectAsync(code => { shown = code; return Task.CompletedTask; }, CancellationToken.None);

        Assert.Equal(SignInOutcome.Success, outcome);
        Assert.Equal("123456", shown);
        Assert.Equal("t1", store.Saved!.AccessToken);
    }

    [Fact]
    public async Task SignInWithQuickConnect_returns_Cancelled_when_cancelled()
    {
        var server = new FakeServer()
            .On("POST", "/QuickConnect/Initiate", """{"Code":"123456","Secret":"sec","Authenticated":false}""")
            .On("GET", "/QuickConnect/Connect", """{"Authenticated":false}""");
        var (auth, store, _) = Make(server);
        using var cts = new CancellationTokenSource();

        var outcome = await auth.SignInWithQuickConnectAsync(_ => { cts.Cancel(); return Task.CompletedTask; }, cts.Token);

        Assert.Equal(SignInOutcome.Cancelled, outcome);
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task Restore_returns_session_when_token_is_valid()
    {
        var (auth, store, client) = Make(new FakeServer().On("GET", "/Users/Me", """{"Id":"u9"}"""));
        store.Save(Stored);

        Assert.Equal(Stored, await auth.RestoreAsync(CancellationToken.None));
        Assert.Equal(Stored, client.Session);
    }

    [Fact]
    public async Task Restore_returns_null_and_clears_store_when_stored_token_is_rejected()
    {
        var (auth, store, client) = Make(new FakeServer().On("GET", "/Users/Me", "{}", HttpStatusCode.Unauthorized));
        store.Save(Stored);

        Assert.Null(await auth.RestoreAsync(CancellationToken.None));
        Assert.Null(store.Saved);
        Assert.Null(client.Session);
    }

    [Fact]
    public async Task Restore_keeps_stored_session_when_server_unreachable()
    {
        var (auth, store, _) = Make(new FakeServer { Refuse = true });
        store.Save(Stored);

        await Assert.ThrowsAsync<ServerUnreachableException>(() => auth.RestoreAsync(CancellationToken.None));
        Assert.Equal(Stored, store.Saved);
    }

    [Fact]
    public async Task Restore_returns_null_when_nothing_is_stored()
    {
        var (auth, _, _) = Make(new FakeServer());

        Assert.Null(await auth.RestoreAsync(CancellationToken.None));
    }

    [Fact]
    public void SignOut_clears_store_and_session()
    {
        var (auth, store, client) = Make(new FakeServer());
        store.Save(Stored);
        client.Session = Stored;

        auth.SignOut();

        Assert.Null(store.Saved);
        Assert.Null(client.Session);
    }
}
