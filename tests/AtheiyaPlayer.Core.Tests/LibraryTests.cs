namespace AtheiyaPlayer.Core.Tests;

public class LibraryTests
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

    static string Query(FakeServer s) => s.Requests.Last().RequestUri!.Query;

    [Fact]
    public async Task GetLibrariesAsync_reads_id_name_and_collection_type()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/UserViews",
            """{"Items":[{"Id":"l1","Name":"Films","CollectionType":"movies"},{"Id":"l2","Name":"Séries TV","CollectionType":"tvshows"},{"Id":"l3","Name":"Mélange"}]}"""));

        var libs = await client.GetLibrariesAsync(CancellationToken.None);

        Assert.Equal([new Library("l1", "Films", "movies"), new Library("l2", "Séries TV", "tvshows"), new Library("l3", "Mélange", "")], libs);
        Assert.Contains("userId=u1", Query(server));
    }

    [Theory]
    [InlineData("movies", true)]
    [InlineData("tvshows", true)]
    [InlineData("homevideos", true)]
    [InlineData("mixed", true)]
    [InlineData("", true)]
    [InlineData("music", false)]
    [InlineData("books", false)]
    [InlineData("livetv", false)]
    [InlineData("photos", false)]
    [InlineData("playlists", false)]
    [InlineData("boxsets", false)]
    public void Library_IsBrowsable_only_for_film_and_show_kinds(string kind, bool expected)
    {
        Assert.Equal(expected, new Library("l", "Nom", kind).IsBrowsable);
    }

    [Theory]
    [InlineData("tvshows", "Series")]
    [InlineData("movies", "Movie")]
    [InlineData("homevideos", "Movie,Series")]
    [InlineData("", "Movie,Series")]
    public void Library_ItemTypes_follow_the_kind(string kind, string expected)
    {
        Assert.Equal(expected, string.Join(",", new Library("l", "Nom", kind).ItemTypes));
    }

    [Fact]
    public async Task GetRandomAsync_asks_for_one_random_title_of_the_library()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[{"Id":"m7","Name":"Hasard","Type":"Movie"}],"TotalRecordCount":346}"""));

        var item = await client.GetRandomAsync(new Library("l1", "Films", "movies"), onlyUnplayed: true, onlyFavorites: false, CancellationToken.None);

        Assert.Equal("m7", item!.Id);
        var q = Query(server);
        Assert.Contains("sortBy=Random", q);
        Assert.Contains("limit=1", q);
        Assert.Contains("parentId=l1", q);
        Assert.Contains("includeItemTypes=Movie", q);
        Assert.Contains("filters=IsUnplayed", q);
    }

    [Fact]
    public async Task GetRandomPoolAsync_asks_for_many_random_titles_for_the_draw_animation()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[{"Id":"a","Name":"A","Type":"Movie"},{"Id":"b","Name":"B","Type":"Movie"}],"TotalRecordCount":346}"""));

        var pool = await client.GetRandomPoolAsync(new Library("l1", "Films", "movies"), false, false, 40, CancellationToken.None);

        Assert.Equal(["a", "b"], pool.Select(i => i.Id));
        Assert.Contains("sortBy=Random", Query(server));
        Assert.Contains("limit=40", Query(server));
    }

    static string Items(string id, int total) => $$"""{"Items":[{"Id":"{{id}}1","Name":"{{id}}1","Type":"Movie"},{"Id":"{{id}}2","Name":"{{id}}2","Type":"Movie"}],"TotalRecordCount":{{total}}}""";

    [Fact]
    public async Task GetRandomPoolAsync_without_libraries_draws_in_the_whole_server()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", Items("a", 500)));

        var pool = await client.GetRandomPoolAsync([], true, false, 40, CancellationToken.None);

        Assert.Equal(["a1", "a2"], pool.Select(i => i.Id));
        var q = Query(server);
        Assert.DoesNotContain("parentId", q);
        Assert.Contains("includeItemTypes=Movie%2CSeries", q);
        Assert.Contains("filters=IsUnplayed", q);
    }

    [Theory]
    [InlineData(0, "a1")]    // the first position falls in the first library
    [InlineData(1500, "b1")] // the last one falls in the last library
    public async Task GetRandomPoolAsync_with_several_libraries_weights_each_by_its_size(long position, string winner)
    {
        var (client, server) = await SignedIn(s => s.Sequence("GET", "/Items", Items("a", 1000), Items("b", 600)));
        var libraries = new[] { new Library("l1", "Films", "movies"), new Library("l2", "Séries", "tvshows") };

        var pool = await client.GetRandomPoolAsync(libraries, false, false, 40, CancellationToken.None, pick: total => { Assert.Equal(1600, total); return position; });

        Assert.Equal(winner, pool[0].Id);
        Assert.Equal(4, pool.Count);
        Assert.Equal(pool.Count, pool.Select(i => i.Id).Distinct().Count());
        Assert.Contains("parentId=l1", server.Requests[^2].RequestUri!.Query);
        Assert.Contains("parentId=l2", Query(server));
    }

    [Fact]
    public async Task GetRandomPoolAsync_with_empty_libraries_returns_nothing()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        var libraries = new[] { new Library("l1", "Films", "movies"), new Library("l2", "Séries", "tvshows") };
        Assert.Empty(await client.GetRandomPoolAsync(libraries, false, false, 40, CancellationToken.None));
    }

    [Fact]
    public async Task GetItemsAsync_can_ask_for_titles_by_id()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", Items("a", 2)));

        await client.GetItemsAsync(new ItemQuery(Ids: ["x1", "x2"], Limit: 200), CancellationToken.None);

        Assert.Contains("ids=x1%2Cx2", Query(server));
    }

    [Fact]
    public async Task GetRandomAsync_with_the_favorites_chip_stays_in_the_library()
    {
        // In "Films" with the Favoris chip on, the grid shows that library's favorites: the random pick must come from there too.
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        await client.GetRandomAsync(new Library("l1", "Films", "movies"), false, onlyFavorites: true, CancellationToken.None);

        Assert.Contains("parentId=l1", Query(server));
        Assert.Contains("filters=IsFavorite", Query(server));
    }

    [Fact]
    public async Task GetRandomAsync_returns_null_for_an_empty_library()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        Assert.Null(await client.GetRandomAsync(new Library("l1", "Films", "movies"), false, false, CancellationToken.None));
    }

    [Fact]
    public async Task GetRandomAsync_in_favorites_ignores_the_library_and_keeps_favorites_only()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        await client.GetRandomAsync(new Library(Library.FavoritesId, "Favoris", ""), false, onlyFavorites: false, CancellationToken.None);

        Assert.DoesNotContain("parentId", Query(server));
        Assert.Contains("filters=IsFavorite", Query(server));
    }

    [Fact]
    public async Task GetItemsAsync_sends_paging_sort_and_filters()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        await client.GetItemsAsync(new ItemQuery(ParentId: "p1", SortBy: "DateCreated", Descending: true, OnlyUnplayed: true, OnlyFavorites: true,
            Genre: "Drame", NameStartsWith: "A", Types: ["Movie", "Series"], StartIndex: 60, Limit: 60), CancellationToken.None);

        var q = Query(server);
        Assert.Contains("startIndex=60", q);
        Assert.Contains("limit=60", q);
        Assert.Contains("sortBy=DateCreated", q);
        Assert.Contains("sortOrder=Descending", q);
        Assert.Contains("filters=IsUnplayed%2CIsFavorite", q);
        Assert.Contains("genres=Drame", q);
        Assert.Contains("nameStartsWith=A", q);
        Assert.Contains("parentId=p1", q);
        Assert.Contains("includeItemTypes=Movie%2CSeries", q);
        Assert.Contains("recursive=true", q);
        Assert.Contains("userId=u1", q);
    }

    [Fact]
    public async Task GetItemsAsync_leaves_out_filters_that_are_not_asked_for()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        await client.GetItemsAsync(new ItemQuery(), CancellationToken.None);

        var q = Query(server);
        Assert.DoesNotContain("filters=", q);
        Assert.DoesNotContain("genres=", q);
        Assert.DoesNotContain("parentId=", q);
        Assert.DoesNotContain("searchTerm=", q);
        Assert.Contains("sortOrder=Ascending", q);
    }

    [Fact]
    public async Task GetItemsAsync_returns_total_from_TotalRecordCount()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items",
            """{"Items":[{"Id":"a","Name":"A","Type":"Movie"},{"Id":"b","Name":"B","Type":"Series"}],"TotalRecordCount":130}"""));

        var page = await client.GetItemsAsync(new ItemQuery(), CancellationToken.None);

        Assert.Equal(130, page.Total);
        Assert.Equal(["a", "b"], page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task GetItemsAsync_escapes_the_search_term()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items", """{"Items":[],"TotalRecordCount":0}"""));

        await client.GetItemsAsync(new ItemQuery(SearchTerm: "L'été & co"), CancellationToken.None);

        Assert.Contains("searchTerm=L%27%C3%A9t%C3%A9%20%26%20co", Query(server));
    }

    [Fact]
    public async Task GetItemsAsync_reads_played_and_favorite_flags()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items",
            """{"Items":[{"Id":"a","Name":"Vu","Type":"Movie","UserData":{"Played":true,"IsFavorite":true}},{"Id":"b","Name":"Neuf","Type":"Movie"}],"TotalRecordCount":2}"""));

        var items = (await client.GetItemsAsync(new ItemQuery(), CancellationToken.None)).Items;

        Assert.True(items[0].Played);
        Assert.True(items[0].IsFavorite);
        Assert.False(items[1].Played);
        Assert.False(items[1].IsFavorite);
    }

    [Fact]
    public async Task GetGenresAsync_returns_names()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Genres", """{"Items":[{"Name":"Drame"},{"Name":"Comédie"}]}"""));

        var genres = await client.GetGenresAsync("p1", CancellationToken.None);

        Assert.Equal(["Drame", "Comédie"], genres);
        Assert.Contains("parentId=p1", Query(server));
    }

    [Fact]
    public async Task GetLatestAsync_with_parent_sends_parentId()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items/Latest",
            """[{"Id":"i1","Name":"Récent","Type":"Series","ImageTags":{"Primary":"x"}}]"""));

        var items = await client.GetLatestAsync("p1", CancellationToken.None);

        Assert.Equal("i1", items.Single().Id);
        Assert.Contains("parentId=p1", Query(server));
    }
}
