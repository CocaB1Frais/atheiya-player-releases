using System.Net;

namespace AtheiyaPlayer.Core.Tests;

public class PlaybackReporterTests
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";

    static async Task<(PlaybackReporter reporter, FakeServer server)> Make(Action<FakeServer>? more = null)
    {
        var server = new FakeServer()
            .On("POST", "/Users/AuthenticateByName", Auth)
            .On("POST", "/Sessions/Playing", "", HttpStatusCode.NoContent)
            .On("POST", "/Sessions/Playing/Progress", "", HttpStatusCode.NoContent)
            .On("POST", "/Sessions/Playing/Stopped", "", HttpStatusCode.NoContent);
        more?.Invoke(server);
        var client = FakeServer.Client(server);
        await client.LoginAsync("willy", "pw", CancellationToken.None);
        return (new PlaybackReporter(client, "i1", "m1"), server);
    }

    [Fact]
    public async Task StartAsync_posts_item_and_position()
    {
        var (reporter, server) = await Make();

        await reporter.StartAsync(123, CancellationToken.None);

        Assert.Equal("/Sessions/Playing", server.Requests.Last().RequestUri!.AbsolutePath);
        var body = server.Bodies.Last();
        Assert.Contains("\"ItemId\":\"i1\"", body);
        Assert.Contains("\"MediaSourceId\":\"m1\"", body);
        Assert.Contains("\"PositionTicks\":123", body);
        Assert.Contains("\"PlayMethod\":\"DirectPlay\"", body);
    }

    [Fact]
    public async Task Reporter_sends_the_play_method()
    {
        var (_, server) = await Make();
        var client = FakeServer.Client(server);
        await client.LoginAsync("willy", "pw", CancellationToken.None);

        await new PlaybackReporter(client, "i1", "m1", "Transcode").StartAsync(1, CancellationToken.None);

        Assert.Contains("\"PlayMethod\":\"Transcode\"", server.Bodies.Last());
    }

    [Fact]
    public async Task ProgressAsync_includes_paused_flag()
    {
        var (reporter, server) = await Make();

        await reporter.ProgressAsync(500, paused: true, CancellationToken.None);

        Assert.Equal("/Sessions/Playing/Progress", server.Requests.Last().RequestUri!.AbsolutePath);
        Assert.Contains("\"IsPaused\":true", server.Bodies.Last());
        Assert.Contains("\"PositionTicks\":500", server.Bodies.Last());
    }

    [Fact]
    public async Task StopAsync_posts_final_position()
    {
        var (reporter, server) = await Make();

        await reporter.StopAsync(9000, CancellationToken.None);

        Assert.Equal("/Sessions/Playing/Stopped", server.Requests.Last().RequestUri!.AbsolutePath);
        Assert.Contains("\"PositionTicks\":9000", server.Bodies.Last());
    }

    [Fact]
    public async Task Reporter_swallows_network_errors()
    {
        var (reporter, server) = await Make();
        server.Refuse = true;

        await reporter.StartAsync(1, CancellationToken.None);
        await reporter.ProgressAsync(2, false, CancellationToken.None);
        await reporter.StopAsync(3, CancellationToken.None);
    }

    [Fact]
    public async Task Reporter_swallows_a_refused_token_so_the_film_keeps_playing()
    {
        var (reporter, _) = await Make(s => s.On("POST", "/Sessions/Playing/Progress", "{}", HttpStatusCode.Unauthorized));

        await reporter.ProgressAsync(2, false, CancellationToken.None);
    }

    [Fact]
    public async Task Reporter_lets_cancellation_through()
    {
        var (reporter, _) = await Make();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reporter.ProgressAsync(2, false, cts.Token));
    }
}
