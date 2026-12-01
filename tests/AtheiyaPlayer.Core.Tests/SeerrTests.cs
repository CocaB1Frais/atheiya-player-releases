using System.Net;

namespace AtheiyaPlayer.Core.Tests;

/// <summary>Seerr through the Jellyfin Enhanced plugin: Jellyfin relays Seerr's own answers, so the shapes below are Seerr's.</summary>
public class SeerrTests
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

    const string Search = """
    {"page":1,"totalPages":1,"totalResults":4,"results":[
      {"id":603,"mediaType":"movie","title":"Matrix","releaseDate":"1999-03-30","posterPath":"/p603.jpg","overview":"Neo","mediaInfo":{"status":5}},
      {"id":1399,"mediaType":"tv","name":"Game of Thrones","firstAirDate":"2011-04-17","posterPath":"/p1399.jpg","mediaInfo":{"status":2}},
      {"id":500,"mediaType":"person","name":"Tom Cruise"},
      {"id":27205,"mediaType":"movie","title":"Inception","releaseDate":"","overview":null}]}
    """;

    [Fact]
    public async Task GetSeerrStatusAsync_reads_whether_requests_can_be_made()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/JellyfinEnhanced/jellyseerr/user-status", """{"active":true,"userFound":true}"""));

        var status = await client.GetSeerrStatusAsync(CancellationToken.None);

        Assert.True(status.Usable);
        Assert.Contains("Token=\"t1\"", server.Requests.Last().Headers.GetValues("Authorization").Single());
    }

    [Theory]
    [InlineData("""{"active":false,"userFound":false,"reason":"disabled"}""", "disabled")]
    [InlineData("""{"active":true,"userFound":false,"reason":"not-found"}""", "not-found")]
    [InlineData("""{}""", null)]
    public async Task GetSeerrStatusAsync_is_not_usable_when_off_or_the_user_is_unknown(string json, string? reason)
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/JellyfinEnhanced/jellyseerr/user-status", json));

        var status = await client.GetSeerrStatusAsync(CancellationToken.None);

        Assert.False(status.Usable);
        Assert.Equal(reason, status.Reason);
    }

    [Fact]
    public async Task SearchSeerrAsync_keeps_films_and_series_with_year_and_availability()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/JellyfinEnhanced/jellyseerr/search", Search));

        var items = await client.SearchSeerrAsync("L'été & co", CancellationToken.None);

        Assert.Equal(["Matrix", "Game of Thrones", "Inception"], items.Select(i => i.Title)); // the person is left out
        Assert.Equal(["movie", "tv", "movie"], items.Select(i => i.MediaType));
        Assert.Equal(["1999", "2011", null], items.Select(i => i.Year));
        Assert.Equal([SeerrAvailability.Available, SeerrAvailability.Pending, SeerrAvailability.None], items.Select(i => i.Availability));
        Assert.Equal(603, items[0].TmdbId);
        Assert.Equal("/p603.jpg", items[0].PosterPath);
        Assert.Null(items[2].PosterPath);
        Assert.Contains("query=L%27%C3%A9t%C3%A9%20%26%20co", server.Requests.Last().RequestUri!.Query);
    }

    [Theory]
    [InlineData(1, SeerrAvailability.None)]
    [InlineData(2, SeerrAvailability.Pending)]
    [InlineData(3, SeerrAvailability.Processing)]
    [InlineData(4, SeerrAvailability.Partial)]
    [InlineData(5, SeerrAvailability.Available)]
    [InlineData(9, SeerrAvailability.None)]
    public async Task Availability_follows_the_status_number_of_the_media(int status, SeerrAvailability expected)
    {
        var json = """{"results":[{"id":1,"mediaType":"movie","title":"A","mediaInfo":{"status":""" + status + """}}]}""";
        var (client, _) = await SignedIn(s => s.On("GET", "/JellyfinEnhanced/jellyseerr/search", json));

        Assert.Equal(expected, (await client.SearchSeerrAsync("a", CancellationToken.None)).Single().Availability);
    }

    [Fact]
    public async Task SearchSeerrAsync_with_no_result_returns_an_empty_list()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/JellyfinEnhanced/jellyseerr/search", """{"results":[]}"""));

        Assert.Empty(await client.SearchSeerrAsync("zzzz", CancellationToken.None));
    }

    [Fact]
    public async Task GetSeerrTrendingAsync_reads_the_same_cards()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/JellyfinEnhanced/jellyseerr/discover/trending", Search));

        var items = await client.GetSeerrTrendingAsync(CancellationToken.None);

        Assert.Equal(3, items.Count);
        Assert.Equal("/JellyfinEnhanced/jellyseerr/discover/trending", server.Requests.Last().RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task RequestSeerrAsync_posts_a_film_by_its_tmdb_id()
    {
        var (client, server) = await SignedIn(s => s.On("POST", "/JellyfinEnhanced/jellyseerr/request", """{"id":7}"""));

        var result = await client.RequestSeerrAsync("movie", 603, CancellationToken.None);

        Assert.Equal(SeerrRequestResult.Requested, result);
        Assert.Equal("""{"mediaType":"movie","mediaId":603}""", server.Bodies.Last());
    }

    [Fact]
    public async Task RequestSeerrAsync_asks_for_every_season_of_a_series()
    {
        var (client, server) = await SignedIn(s => s.On("POST", "/JellyfinEnhanced/jellyseerr/request", """{"id":8}"""));

        await client.RequestSeerrAsync("tv", 1399, CancellationToken.None);

        Assert.Equal("""{"mediaType":"tv","mediaId":1399,"seasons":"all"}""", server.Bodies.Last());
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, SeerrRequestResult.AlreadyRequested)]
    [InlineData(HttpStatusCode.Forbidden, SeerrRequestResult.Refused)]
    public async Task RequestSeerrAsync_tells_apart_already_requested_and_refused(HttpStatusCode status, SeerrRequestResult expected)
    {
        var (client, _) = await SignedIn(s => s.On("POST", "/JellyfinEnhanced/jellyseerr/request", "{}", status));

        Assert.Equal(expected, await client.RequestSeerrAsync("movie", 603, CancellationToken.None));
    }

    [Fact]
    public async Task RequestSeerrAsync_still_maps_an_expired_token_to_SessionExpired()
    {
        var (client, _) = await SignedIn(s => s.On("POST", "/JellyfinEnhanced/jellyseerr/request", "{}", HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<SessionExpiredException>(() => client.RequestSeerrAsync("movie", 603, CancellationToken.None));
    }
}
