namespace AtheiyaPlayer.Core.Tests;

/// <summary>What the settings page relies on: the quality for every video, the next episode, the colour of a poster.</summary>
public class SettingsTests
{
    [Theory]
    [InlineData("", true, "original")]      // automatic: the file as it is when it can be played
    [InlineData("", false, "1080")]         // automatic: a conversion otherwise
    [InlineData("720", true, "720")]
    [InlineData("original", false, "original")]
    [InlineData("nonsense", true, "original")]
    public void The_chosen_quality_applies_to_every_video(string preference, bool directPlayable, string expected) =>
        Assert.Equal(expected, StreamQualities.For(preference, directPlayable).Key);

    static async Task<(JellyfinClient client, FakeServer server)> SignedIn(string episodes)
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""")
            .On("GET", "/Shows/show/Episodes", episodes);
        var client = FakeServer.Client(server);
        await client.LoginAsync("someone", "pw", CancellationToken.None);
        return (client, server);
    }

    [Fact]
    public async Task GetEpisodeAfterAsync_gives_the_episode_that_follows()
    {
        var (client, server) = await SignedIn("""{"Items":[{"Id":"e9","Name":"Fin","ParentIndexNumber":1,"IndexNumber":9},{"Id":"e10","Name":"Retour","ParentIndexNumber":2,"IndexNumber":1}]}""");

        var next = await client.GetEpisodeAfterAsync("show", "e9", CancellationToken.None);

        Assert.Equal(("e10", 2, 1), (next!.Id, next.Season, next.Number));
        Assert.Contains("startItemId=e9", server.Requests.Last().RequestUri!.Query);
    }

    [Theory]
    [InlineData("""{"Items":[{"Id":"e9","Name":"Fin"}]}""")]      // the last episode
    [InlineData("""{"Items":[]}""")]
    [InlineData("""{"Items":[{"Id":"e1","Name":"Pilote"}]}""")]   // a server that ignores startItemId must not send back to the start
    public async Task GetEpisodeAfterAsync_after_the_last_one_gives_nothing(string episodes)
    {
        var (client, _) = await SignedIn(episodes);

        Assert.Null(await client.GetEpisodeAfterAsync("show", "e9", CancellationToken.None));
    }

    static byte[] Pixels(params (byte R, byte G, byte B, int Count)[] parts) =>
        parts.SelectMany(p => Enumerable.Repeat(new[] { p.B, p.G, p.R, (byte)255 }, p.Count).SelectMany(x => x)).ToArray();

    [Theory]
    [InlineData(220, 30, 30, 0)]
    [InlineData(30, 200, 40, 124)]
    [InlineData(30, 60, 220, 231)]
    public void A_poster_is_remembered_by_its_vivid_colour_not_by_its_black(byte r, byte g, byte b, double hue)
    {
        var found = PosterColor.Hue(Pixels((10, 10, 12, 700), (240, 240, 240, 150), (r, g, b, 150)));

        Assert.NotNull(found);
        Assert.InRange(found.Value, hue - 2, hue + 2);
    }

    [Fact]
    public void A_black_and_white_poster_has_no_colour() => Assert.Null(PosterColor.Hue(Pixels((0, 0, 0, 500), (128, 128, 128, 300), (250, 250, 250, 200))));

    [Fact]
    public void An_empty_picture_has_no_colour() => Assert.Null(PosterColor.Hue([]));
}
