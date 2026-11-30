namespace AtheiyaPlayer.Core.Tests;

public class DetailInfoTests
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";

    // Shape of "À la recherche du bonheur" as Jellyfin web shows it.
    const string Film = """
    {"Id":"i1","Name":"À la recherche du bonheur","OriginalTitle":"The Pursuit of Happyness","Type":"Movie","ProductionYear":2006,
     "Taglines":["Pour son fils, un homme tentera l'impossible."],"CommunityRating":7.9,"CriticRating":67,"OfficialRating":"FR-TP",
     "Overview":"Résumé","RunTimeTicks":70200000000,"Genres":["Drame"],"Tags":["biography","happiness"],
     "Studios":[{"Name":"Columbia Pictures"},{"Name":"Relativity Media"}],
     "People":[{"Id":"p1","Name":"Will Smith","Role":"Chris Gardner","Type":"Actor","PrimaryImageTag":"tag1"},
               {"Id":"p2","Name":"Gabriele Muccino","Type":"Director"}],
     "ExternalUrls":[{"Name":"IMDb","Url":"https://imdb.test/x"},{"Name":"TheMovieDb","Url":"https://tmdb.test/y"}],
     "UserData":{"IsFavorite":true,"Played":true},"ImageTags":{},"BackdropImageTags":[],
     "MediaSources":[{"Id":"m1","SupportsDirectPlay":true,"MediaStreams":[{"Type":"Video","Index":0,"Codec":"h264","Width":1920,"Height":800}]}]}
    """;

    static async Task<(JellyfinClient client, FakeServer server)> SignedIn(Action<FakeServer> routes)
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", Auth);
        routes(server);
        var client = FakeServer.Client(server);
        await client.LoginAsync("willy", "pw", CancellationToken.None);
        return (client, server);
    }

    [Fact]
    public async Task GetDetailAsync_reads_titles_ratings_and_lists()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i1", Film));

        var d = await client.GetDetailAsync("i1", CancellationToken.None);

        Assert.Equal("The Pursuit of Happyness", d.OriginalTitle);
        Assert.Equal("Pour son fils, un homme tentera l'impossible.", d.Tagline);
        Assert.Equal(7.9, d.CommunityRating);
        Assert.Equal(67, d.CriticRating);
        Assert.Equal("FR-TP", d.OfficialRating);
        Assert.Equal(["Drame"], d.Genres);
        Assert.Equal(["biography", "happiness"], d.Tags);
        Assert.Equal(["Columbia Pictures", "Relativity Media"], d.Studios);
        Assert.Equal(117, d.RuntimeMinutes);
    }

    [Fact]
    public async Task GetDetailAsync_reads_people_and_external_links()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i1", Film));

        var d = await client.GetDetailAsync("i1", CancellationToken.None);

        Assert.Equal(new Person("p1", "Will Smith", "Chris Gardner", "Actor", "tag1"), d.People![0]);
        Assert.Equal(new Person("p2", "Gabriele Muccino", null, "Director", null), d.People[1]);
        Assert.Equal([new ExternalLink("IMDb", "https://imdb.test/x"), new ExternalLink("TheMovieDb", "https://tmdb.test/y")], d.Links);
    }

    [Fact]
    public async Task PersonImageUrl_is_null_without_a_tag_and_sized_with_one()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i1", Film));
        var d = await client.GetDetailAsync("i1", CancellationToken.None);

        Assert.Equal("https://jf.test/Items/p1/Images/Primary?maxHeight=200&tag=tag1", client.PersonImageUrl(d.People![0], 200)!.ToString());
        Assert.Null(client.PersonImageUrl(d.People[1], 200));
    }

    [Fact]
    public async Task GetDetailAsync_names_a_widescreen_1080p_file_by_its_width_not_its_height()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i1", Film));

        var d = await client.GetDetailAsync("i1", CancellationToken.None);

        Assert.Equal("H264 1080p", d.Video); // 1920 x 800 is a 1080p file with black bars cropped
    }

    [Theory]
    [InlineData(3840, 2160, "HEVC 4K")]
    [InlineData(1920, 1080, "HEVC 1080p")]
    [InlineData(1280, 534, "HEVC 720p")]
    [InlineData(720, 576, "HEVC 576p")]
    public async Task GetDetailAsync_names_the_video_size_by_width(int width, int height, string expected)
    {
        var json = $$"""{"Id":"i9","Name":"V","Type":"Movie","ImageTags":{},"BackdropImageTags":[],"MediaSources":[{"Id":"m","MediaStreams":[{"Type":"Video","Index":0,"Codec":"hevc","Width":{{width}},"Height":{{height}}}]}]}""";
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i9", json));

        Assert.Equal(expected, (await client.GetDetailAsync("i9", CancellationToken.None)).Video);
    }

    [Fact]
    public async Task GetDetailAsync_reads_the_language_of_each_audio_track()
    {
        const string json = """
        {"Id":"i8","Name":"L","Type":"Movie","ImageTags":{},"BackdropImageTags":[],"MediaSources":[{"Id":"m","MediaStreams":[
          {"Type":"Audio","Index":1,"DisplayTitle":"VFF 5.1","Language":"fre","LocalizedLanguage":"French","IsDefault":true},
          {"Type":"Audio","Index":2,"DisplayTitle":"English 5.1","Language":"eng","LocalizedLanguage":"English"},
          {"Type":"Audio","Index":3,"DisplayTitle":"Sans langue"}]}]}
        """;
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i8", json));

        var audio = (await client.GetDetailAsync("i8", CancellationToken.None)).Audio;

        Assert.Equal(["French", "English", null], audio.Select(t => t.Language));
    }

    [Fact]
    public async Task GetDetailAsync_reads_the_language_code_of_each_track()
    {
        const string json = """
        {"Id":"i9","Name":"L","Type":"Movie","ImageTags":{},"BackdropImageTags":[],"MediaSources":[{"Id":"m","MediaStreams":[
          {"Type":"Audio","Index":1,"DisplayTitle":"VFF","Language":"fre","IsDefault":true},
          {"Type":"Audio","Index":2,"DisplayTitle":"Sans langue"},
          {"Type":"Subtitle","Index":3,"DisplayTitle":"English","Language":"eng"}]}]}
        """;
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i9", json));

        var d = await client.GetDetailAsync("i9", CancellationToken.None);

        Assert.Equal(["fre", null], d.Audio.Select(t => t.Code));
        Assert.Equal(["eng"], d.Subtitles.Select(t => t.Code));
    }

    static ItemDetail WithTracks(Track[] audio, Track[] subtitles) =>
        new("i", "Titre", null, null, null, true, null, audio, subtitles, "m", null);

    static readonly Track[] FrenchDefaultAudio =
        [new(1, "VFF", true, "French", "fre"), new(2, "VO", false, "English", "eng"), new(3, "JP", false, "Japanese", "jpn")];

    [Theory]
    [InlineData(null, 1)]    // automatic: the server's default
    [InlineData("", 1)]
    [InlineData("fr", 1)]
    [InlineData("en", 2)]
    [InlineData("ja", 3)]
    [InlineData("de", 1)]    // a language the file does not have: the default, never "no track"
    public void AudioIndexFor_picks_the_preferred_language_else_the_default(string? preference, int expected)
    {
        Assert.Equal(expected, WithTracks(FrenchDefaultAudio, []).AudioIndexFor(preference));
    }

    [Fact]
    public void AudioIndexFor_without_any_audio_track_is_null()
    {
        Assert.Null(WithTracks([], []).AudioIndexFor("fr"));
    }

    static readonly Track[] Subtitles =
        [new(10, "Forcés", true, "French", "fre"), new(11, "English", false, "English", "eng"), new(12, "Français", false, "French", "fre")];

    [Theory]
    [InlineData(null, 10)]   // automatic: the server's default (the forced track)
    [InlineData("", 10)]
    [InlineData("none", null)] // "Aucun": no subtitles even though the server marks one default
    [InlineData("en", 11)]
    [InlineData("fr", 10)]   // among several matches, the default one
    [InlineData("ja", 10)]   // not in the file: the server's default
    public void SubtitleIndexFor_follows_the_preference(string? preference, int? expected)
    {
        Assert.Equal(expected, WithTracks([], Subtitles).SubtitleIndexFor(preference));
    }

    [Fact]
    public void SubtitleIndexFor_prefers_the_default_track_among_matches_else_the_first()
    {
        var subs = new Track[] { new(20, "A", false, "French", "fre"), new(21, "B", false, "French", "fre") };

        Assert.Equal(20, WithTracks([], subs).SubtitleIndexFor("fr"));
    }

    [Fact]
    public async Task GetDetailAsync_reads_the_exact_runtime_in_ticks()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i1", Film));

        var d = await client.GetDetailAsync("i1", CancellationToken.None);

        Assert.Equal(70_200_000_000L, d.RuntimeTicks);
        Assert.Equal(117, d.RuntimeMinutes);
    }

    [Fact]
    public async Task GetDetailAsync_exposes_the_default_audio_and_subtitle_tracks()
    {
        const string withDefaults = """
        {"Id":"d1","Name":"D","Type":"Episode","ImageTags":{},"BackdropImageTags":[],"MediaSources":[{"Id":"m","MediaStreams":[
          {"Type":"Audio","Index":1,"DisplayTitle":"A1"},{"Type":"Audio","Index":2,"DisplayTitle":"A2","IsDefault":true},
          {"Type":"Subtitle","Index":3,"DisplayTitle":"S1","IsDefault":true},{"Type":"Subtitle","Index":4,"DisplayTitle":"S2"}]}]}
        """;
        const string noDefaults = """
        {"Id":"d2","Name":"D","Type":"Episode","ImageTags":{},"BackdropImageTags":[],"MediaSources":[{"Id":"m","MediaStreams":[
          {"Type":"Audio","Index":1,"DisplayTitle":"A1"},{"Type":"Audio","Index":2,"DisplayTitle":"A2"},{"Type":"Subtitle","Index":3,"DisplayTitle":"S1"}]}]}
        """;
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/d1", withDefaults).On("GET", "/Items/d2", noDefaults));

        var a = await client.GetDetailAsync("d1", CancellationToken.None);
        var b = await client.GetDetailAsync("d2", CancellationToken.None);

        Assert.Equal(2, a.DefaultAudioIndex);
        Assert.Equal(3, a.DefaultSubtitleIndex);
        Assert.Equal(1, b.DefaultAudioIndex);   // none marked: the first audio track
        Assert.Null(b.DefaultSubtitleIndex);    // none marked: no subtitles
    }

    [Fact]
    public async Task GetDetailAsync_has_no_default_tracks_for_an_item_without_streams()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i2", """{"Id":"i2","Name":"Minimal","Type":"Movie","ImageTags":{},"BackdropImageTags":[]}"""));

        var d = await client.GetDetailAsync("i2", CancellationToken.None);

        Assert.Null(d.DefaultAudioIndex);
        Assert.Null(d.DefaultSubtitleIndex);
    }

    [Fact]
    public async Task GetDetailAsync_reads_favorite_and_played()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i1", Film));

        var d = await client.GetDetailAsync("i1", CancellationToken.None);

        Assert.True(d.IsFavorite);
        Assert.True(d.Played);
    }

    [Fact]
    public async Task GetDetailAsync_tolerates_missing_optional_fields()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/i2", """{"Id":"i2","Name":"Minimal","Type":"Movie","ImageTags":{},"BackdropImageTags":[]}"""));

        var d = await client.GetDetailAsync("i2", CancellationToken.None);

        Assert.Null(d.OriginalTitle);
        Assert.Null(d.Tagline);
        Assert.Null(d.CommunityRating);
        Assert.Empty(d.Genres ?? []);
        Assert.Empty(d.People ?? []);
        Assert.Empty(d.Links ?? []);
        Assert.False(d.IsFavorite);
    }

    [Fact]
    public async Task GetDetailAsync_reads_the_season_count_of_a_series()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/s1", """{"Id":"s1","Name":"Série","Type":"Series","ChildCount":3,"ImageTags":{},"BackdropImageTags":[]}"""));

        Assert.Equal(3, (await client.GetDetailAsync("s1", CancellationToken.None)).ChildCount);
    }

    [Fact]
    public async Task GetSimilarAsync_returns_items()
    {
        var (client, server) = await SignedIn(s => s.On("GET", "/Items/i1/Similar", """{"Items":[{"Id":"a","Name":"A","Type":"Movie"},{"Id":"b","Name":"B","Type":"Movie"}]}"""));

        var items = await client.GetSimilarAsync("i1", CancellationToken.None);

        Assert.Equal(["a", "b"], items.Select(i => i.Id));
        Assert.Contains("userId=u1", server.Requests.Last().RequestUri!.Query);
    }

    [Fact]
    public async Task SetFavoriteAsync_posts_to_add_and_deletes_to_remove()
    {
        var (client, server) = await SignedIn(s => s.On("POST", "/UserFavoriteItems/i1", "{}").On("DELETE", "/UserFavoriteItems/i1", "{}"));

        await client.SetFavoriteAsync("i1", true, CancellationToken.None);
        Assert.Equal("POST", server.Requests.Last().Method.Method);
        await client.SetFavoriteAsync("i1", false, CancellationToken.None);

        Assert.Equal("DELETE", server.Requests.Last().Method.Method);
        Assert.Equal("/UserFavoriteItems/i1", server.Requests.Last().RequestUri!.AbsolutePath);
        Assert.Contains("userId=u1", server.Requests.Last().RequestUri!.Query);
    }

    [Fact]
    public async Task SetPlayedAsync_posts_to_mark_and_deletes_to_unmark()
    {
        var (client, server) = await SignedIn(s => s.On("POST", "/UserPlayedItems/i1", "{}").On("DELETE", "/UserPlayedItems/i1", "{}"));

        await client.SetPlayedAsync("i1", true, CancellationToken.None);
        Assert.Equal("POST", server.Requests.Last().Method.Method);
        await client.SetPlayedAsync("i1", false, CancellationToken.None);

        Assert.Equal("DELETE", server.Requests.Last().Method.Method);
        Assert.Equal("/UserPlayedItems/i1", server.Requests.Last().RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task SetFavoriteAsync_throws_SessionExpiredException_when_the_token_is_refused()
    {
        var (client, _) = await SignedIn(s => s.On("POST", "/UserFavoriteItems/i1", "{}", System.Net.HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<SessionExpiredException>(() => client.SetFavoriteAsync("i1", true, CancellationToken.None));
    }
}
