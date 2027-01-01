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

    [Theory]
    [InlineData("e1", null, "e2")]   // the first episode
    [InlineData("e2", "e1", "e3")]
    [InlineData("e3", "e2", null)]   // the last one
    [InlineData("e9", null, null)]   // not in the answer: no button rather than a wrong episode
    public async Task GetNeighboursAsync_gives_the_episodes_around(string episode, string? previous, string? next)
    {
        var (client, server) = await SignedIn("""{"Items":[{"Id":"e1","Name":"A"},{"Id":"e2","Name":"B"},{"Id":"e3","Name":"C"}]}""");

        var around = await client.GetNeighboursAsync("show", episode, CancellationToken.None);

        Assert.Equal((previous, next), (around.Previous?.Id, around.Next?.Id));
        Assert.Contains("adjacentTo=" + episode, server.Requests.Last().RequestUri!.Query);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(15_000, 0, 1, 0)]
    [InlineData(100_000, 0, 0, 1)]       // the eleventh picture starts the second row
    [InlineData(1_000_000, 1, 0, 0)]     // the hundred and first starts the second sheet
    [InlineData(99_000_000, 1, 1, 4)]    // past the end: the last of the 142 pictures
    [InlineData(-5, 0, 0, 0)]
    public void A_moment_of_the_film_has_its_picture(long ms, int sheet, int column, int row) =>
        Assert.Equal((sheet, column, row), new Trickplay(320, 180, 10, 10, 142, 10_000).At(ms));

    [Fact]
    public async Task GetDetailAsync_reads_the_seek_pictures_of_the_file_it_plays()
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""")
            .On("GET", "/Items/m1", """
            {"Id":"m1","Name":"Film","MediaSources":[{"Id":"ms"}],"Trickplay":{
              "other":{"320":{"Width":320,"Height":180,"TileWidth":1,"TileHeight":1,"ThumbnailCount":1,"Interval":1}},
              "ms":{"160":{"Width":160,"Height":90,"TileWidth":10,"TileHeight":10,"ThumbnailCount":142,"Interval":10000},
                    "320":{"Width":320,"Height":180,"TileWidth":10,"TileHeight":10,"ThumbnailCount":142,"Interval":10000},
                    "640":{"Width":640,"Height":360,"TileWidth":0,"TileHeight":10,"ThumbnailCount":142,"Interval":10000}}}}
            """)
            .On("GET", "/Items/m2", """{"Id":"m2","Name":"Sans","MediaSources":[{"Id":"ms"}]}""");
        var client = FakeServer.Client(server);
        await client.LoginAsync("someone", "pw", CancellationToken.None);

        var pictures = (await client.GetDetailAsync("m1", CancellationToken.None)).Trickplay;

        Assert.Equal(new Trickplay(320, 180, 10, 10, 142, 10_000), pictures); // the largest usable size, not the broken one
        Assert.Equal("https://jf.test/Videos/m1/Trickplay/320/1.jpg?mediaSourceId=ms&ApiKey=t1", client.TrickplayUrl("m1", "ms", pictures!, 1).ToString());
        Assert.Null((await client.GetDetailAsync("m2", CancellationToken.None)).Trickplay);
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
