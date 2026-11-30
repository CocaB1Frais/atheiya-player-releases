using System.Net;

namespace AtheiyaPlayer.Core.Tests;

public class JellyfinClientTests
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";

    static async Task<(JellyfinClient client, FakeServer server)> SignedIn(Action<FakeServer>? more = null)
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", Auth);
        more?.Invoke(server);
        var client = FakeServer.Client(server);
        await client.LoginAsync("willy", "pw", CancellationToken.None);
        return (client, server);
    }

    [Fact]
    public async Task LoginAsync_stores_user_and_token()
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", Auth);
        var client = FakeServer.Client(server);

        var session = await client.LoginAsync("willy", "pw", CancellationToken.None);

        Assert.Equal(new JellyfinSession("https://jf.test", "u1", "t1", "dev1"), session);
        Assert.Equal(session, client.Session);
        Assert.Contains("\"Username\":\"willy\"", server.Bodies[0]);
        Assert.Contains("\"Pw\":\"pw\"", server.Bodies[0]);
    }

    [Fact]
    public async Task LoginAsync_with_wrong_password_throws_LoginFailedException()
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", "{}", HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<LoginFailedException>(() =>
            FakeServer.Client(server).LoginAsync("willy", "bad", CancellationToken.None));
    }

    [Fact]
    public async Task Request_sends_token_in_authorization_header()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/UserItems/Resume", """{"Items":[]}"""));

        await client.GetResumeAsync(CancellationToken.None);

        var header = server.Requests.Last().Headers.GetValues("Authorization").Single();
        Assert.StartsWith("MediaBrowser ", header);
        Assert.Contains("Token=\"t1\"", header);
        Assert.Contains("DeviceId=\"dev1\"", header);
    }

    [Fact]
    public async Task Http401_throws_SessionExpiredException()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/UserItems/Resume", "{}", HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<SessionExpiredException>(() => client.GetResumeAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Http5xx_throws_ServerUnreachableException(HttpStatusCode status)
    {
        // The proxy is up but Jellyfin is down or restarting: the app must show "serveur injoignable", not an empty window.
        var (client, _) = await SignedIn(s => s.On("GET", "/UserItems/Resume", "{}", status));

        await Assert.ThrowsAsync<ServerUnreachableException>(() => client.GetResumeAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Login_with_a_5xx_throws_ServerUnreachableException()
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", "{}", HttpStatusCode.BadGateway);

        await Assert.ThrowsAsync<ServerUnreachableException>(() =>
            FakeServer.Client(server).LoginAsync("willy", "pw", CancellationToken.None));
    }

    [Fact]
    public async Task Request_without_a_session_throws_SessionExpiredException()
    {
        // After a 401 the app signs out; a page still loading must get an error the app knows, not a crash.
        var client = FakeServer.Client(new FakeServer());

        await Assert.ThrowsAsync<SessionExpiredException>(() => client.GetResumeAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ConnectionRefused_throws_ServerUnreachableException()
    {
        var server = new FakeServer { Refuse = true };

        await Assert.ThrowsAsync<ServerUnreachableException>(() =>
            FakeServer.Client(server).GetServerNameAsync(CancellationToken.None));
    }

    [Fact]
    public async Task GetServerNameAsync_reads_public_info()
    {
        var server = new FakeServer().On("GET", "/System/Info/Public", """{"ServerName":"Atheiya"}""");

        Assert.Equal("Atheiya", await FakeServer.Client(server).GetServerNameAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ImageUrl_returns_null_when_item_has_no_image()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/Latest",
            """[{"Id":"i1","Name":"Sans affiche","Type":"Movie","ImageTags":{},"BackdropImageTags":[]}]"""));

        await client.GetLatestAsync(CancellationToken.None);

        Assert.Null(client.ImageUrl("i1", ImageKind.Primary, 300));
        Assert.Null(client.ImageUrl("i1", ImageKind.Backdrop, 300));
        Assert.Null(client.ImageUrl("never-fetched", ImageKind.Primary, 300));
    }

    [Fact]
    public async Task ImageUrl_includes_maxHeight_when_present()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/Latest",
            """[{"Id":"i1","Name":"Avec affiche","Type":"Movie","ProductionYear":2026,"ImageTags":{"Primary":"abc"},"BackdropImageTags":["bd1"]}]"""));

        var items = await client.GetLatestAsync(CancellationToken.None);

        Assert.Equal("2026", items[0].Year);
        Assert.Equal("https://jf.test/Items/i1/Images/Primary?maxHeight=300&tag=abc", client.ImageUrl("i1", ImageKind.Primary, 300)!.ToString());
        Assert.Equal("https://jf.test/Items/i1/Images/Backdrop?maxHeight=720&tag=bd1", client.ImageUrl("i1", ImageKind.Backdrop, 720)!.ToString());
    }

    [Fact]
    public async Task GetResumeAsync_reads_progress_percent()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/UserItems/Resume",
            """{"Items":[{"Id":"i2","Name":"Film","Type":"Movie","UserData":{"PlayedPercentage":42.5},"ImageTags":{},"BackdropImageTags":[]}]}"""));

        var items = await client.GetResumeAsync(CancellationToken.None);

        Assert.Equal(42.5, items.Single().ResumePercent);
    }

    [Fact]
    public async Task GetDetailAsync_marks_directplayable_and_lists_tracks()
    {
        const string item = """
        {"Id":"i3","Name":"Horizon 9","Overview":"Résumé","ProductionYear":2026,"RunTimeTicks":80400000000,"Type":"Movie",
         "ImageTags":{},"BackdropImageTags":[],
         "MediaSources":[{"Id":"m1","SupportsDirectPlay":true,"MediaStreams":[
           {"Type":"Video","Index":0,"Codec":"hevc","Width":3840,"Height":2160,"VideoRangeType":"HDR10"},
           {"Type":"Audio","Index":1,"DisplayTitle":"Français 5.1","IsDefault":true},
           {"Type":"Audio","Index":2,"DisplayTitle":"English 5.1","IsDefault":false},
           {"Type":"Subtitle","Index":3,"DisplayTitle":"Français (forcés)","IsDefault":false}]}]}
        """;
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i3", item));

        var d = await client.GetDetailAsync("i3", CancellationToken.None);

        Assert.True(d.DirectPlayable);
        Assert.Equal("m1", d.MediaSourceId);
        Assert.Equal(134, d.RuntimeMinutes);
        Assert.Equal("HEVC 4K HDR10", d.Video);
        Assert.Equal(2, d.Audio.Count);
        Assert.Equal(new Track(1, "Français 5.1", true), d.Audio[0]);
        Assert.Single(d.Subtitles);
    }

    [Fact]
    public async Task GetDetailAsync_reads_resume_percent_and_handles_an_item_without_media_sources()
    {
        var (client, _) = await SignedIn(s => s
            .On("GET", "/Items/i4", """{"Id":"i4","Name":"Reprise","Type":"Movie","UserData":{"PlayedPercentage":37.5},"ImageTags":{},"BackdropImageTags":[]}"""));

        var d = await client.GetDetailAsync("i4", CancellationToken.None);

        Assert.Equal(37.5, d.ResumePercent);
        Assert.False(d.DirectPlayable);
        Assert.Equal("", d.MediaSourceId);
        Assert.Empty(d.Audio);
    }

    [Fact]
    public async Task PollQuickConnectAsync_returns_null_until_authenticated()
    {
        var server = new FakeServer()
            .On("POST", "/QuickConnect/Initiate", """{"Code":"123456","Secret":"sec","Authenticated":false}""")
            .On("GET", "/QuickConnect/Connect", """{"Code":"123456","Secret":"sec","Authenticated":false}""");
        var client = FakeServer.Client(server);
        var ticket = await client.StartQuickConnectAsync(CancellationToken.None);

        Assert.Equal(new QuickConnectTicket("123456", "sec"), ticket);
        Assert.Null(await client.PollQuickConnectAsync(ticket, CancellationToken.None));

        server.On("GET", "/QuickConnect/Connect", """{"Code":"123456","Secret":"sec","Authenticated":true}""")
              .On("POST", "/Users/AuthenticateWithQuickConnect", Auth);
        var session = await client.PollQuickConnectAsync(ticket, CancellationToken.None);

        Assert.Equal(new JellyfinSession("https://jf.test", "u1", "t1", "dev1"), session);
    }

    [Fact]
    public async Task DirectPlayUrl_asks_for_the_original_file_with_token()
    {
        var (client, _) = await SignedIn();

        var url = client.DirectPlayUrl("i3", "m1").ToString();

        Assert.StartsWith("https://jf.test/Videos/i3/stream?", url);
        Assert.Contains("static=true", url);
        Assert.Contains("mediaSourceId=m1", url);
        Assert.Contains("api_key=t1", url);
    }
}
