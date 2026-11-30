namespace AtheiyaPlayer.Core.Tests;

public class SeriesTests
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";

    static async Task<(JellyfinClient client, FakeServer server)> SignedIn(Action<FakeServer> routes)
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", Auth);
        routes(server);
        var client = FakeServer.Client(server);
        await client.LoginAsync("willy", "pw", CancellationToken.None);
        return (client, server);
    }

    [Fact]
    public async Task GetSeasonsAsync_reads_number_and_name()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Shows/s1/Seasons",
            """{"Items":[{"Id":"a","Name":"Spéciaux","IndexNumber":0},{"Id":"b","Name":"Saison 1","IndexNumber":1},{"Id":"c","Name":"Saison 2","IndexNumber":2}]}"""));

        var seasons = await client.GetSeasonsAsync("s1", CancellationToken.None);

        Assert.Equal([new Season("a", "Spéciaux", 0), new Season("b", "Saison 1", 1), new Season("c", "Saison 2", 2)], seasons);
        Assert.Contains("userId=u1", server.Requests.Last().RequestUri!.Query);
    }

    [Fact]
    public async Task GetEpisodesAsync_reads_numbers_overview_runtime_progress_and_played()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Shows/s1/Episodes", """
        {"Items":[
          {"Id":"e1","Name":"Les premières vagues","ParentIndexNumber":2,"IndexNumber":1,"Overview":"Résumé","RunTimeTicks":25200000000,"UserData":{"Played":true},"ImageTags":{"Primary":"x"}},
          {"Id":"e4","Name":"Le retour des eaux","ParentIndexNumber":2,"IndexNumber":4,"RunTimeTicks":27600000000,"UserData":{"PlayedPercentage":38.2,"Played":false}}]}
        """));

        var eps = await client.GetEpisodesAsync("s1", "season2", CancellationToken.None);

        Assert.Equal(new Episode("e1", 2, 1, "Les premières vagues", "Résumé", 42, null, true), eps[0]);
        Assert.Equal(new Episode("e4", 2, 4, "Le retour des eaux", null, 46, 38.2, false), eps[1]);
        var q = server.Requests.Last().RequestUri!.Query;
        Assert.Contains("seasonId=season2", q);
        Assert.Contains("fields=Overview", q);
        Assert.NotNull(client.ImageUrl("e1", ImageKind.Primary, 112));
    }

    [Fact]
    public async Task GetEpisodesAsync_returns_empty_for_a_season_without_episodes()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Shows/s1/Episodes", """{"Items":[]}"""));

        Assert.Empty(await client.GetEpisodesAsync("s1", "season9", CancellationToken.None));
    }

    [Fact]
    public async Task GetNextUpAsync_returns_the_first_episode()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Shows/NextUp",
            """{"Items":[{"Id":"e4","Name":"Le retour des eaux","ParentIndexNumber":2,"IndexNumber":4}]}"""));

        var next = await client.GetNextUpAsync("s1", CancellationToken.None);

        Assert.Equal("e4", next!.Id);
        Assert.Equal(2, next.Season);
        Assert.Equal(4, next.Number);
        var q = server.Requests.Last().RequestUri!.Query;
        Assert.Contains("seriesId=s1", q);
        Assert.Contains("limit=1", q);
    }

    [Fact]
    public async Task GetNextUpAsync_returns_null_when_nothing_is_left()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Shows/NextUp", """{"Items":[]}"""));

        Assert.Null(await client.GetNextUpAsync("s1", CancellationToken.None));
    }
}
