using System.Net;

namespace AtheiyaPlayer.Core.Tests;

public class DownloadTests : IDisposable
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";
    readonly string folder = Path.Combine(Path.GetTempPath(), "atheiya-dl-" + Guid.NewGuid().ToString("N"));
    static readonly byte[] Film = Enumerable.Range(0, 2_000_000).Select(i => (byte)(i % 251)).ToArray();

    public void Dispose() { try { Directory.Delete(folder, true); } catch (IOException) { } }

    async Task<(JellyfinClient client, FakeServer server)> SignedIn(Action<FakeServer> routes)
    {
        var server = new FakeServer().On("POST", "/Users/AuthenticateByName", Auth);
        routes(server);
        var client = FakeServer.Client(server);
        await client.LoginAsync("willy", "pw", CancellationToken.None);
        return (client, server);
    }

    sealed class Collect : IProgress<DownloadProgress>
    {
        public List<DownloadProgress> Reports { get; } = [];
        public void Report(DownloadProgress value) => Reports.Add(value);
    }

    [Fact]
    public async Task DownloadOriginalAsync_saves_the_original_file_under_the_server_s_extension()
    {
        var (client, server) = await SignedIn(s => s.OnFile("GET", "/Videos/i1/stream", Film, "Matrix.mp4"));
        var progress = new Collect();

        var path = await client.DownloadOriginalAsync("i1", "ms1", folder, "i1", progress, CancellationToken.None);

        Assert.Equal(Path.Combine(folder, "i1.mp4"), path);
        Assert.Equal(Film, await File.ReadAllBytesAsync(path));
        Assert.False(File.Exists(Path.Combine(folder, "i1.part")));
        Assert.Equal(new DownloadProgress(Film.Length, Film.Length), progress.Reports.Last());
        var request = server.Requests.Last();
        Assert.Contains("static=true", request.RequestUri!.Query);
        Assert.Contains("mediaSourceId=ms1", request.RequestUri.Query);
        Assert.Contains("Token=\"t1\"", request.Headers.GetValues("Authorization").Single());
        Assert.Null(request.Headers.Range);
    }

    [Fact]
    public async Task DownloadOriginalAsync_without_a_file_name_uses_mkv()
    {
        var (client, _) = await SignedIn(s => s.OnFile("GET", "/Videos/i1/stream", Film));

        Assert.EndsWith("i1.mkv", await client.DownloadOriginalAsync("i1", "ms1", folder, "i1", null, CancellationToken.None));
    }

    [Fact]
    public async Task DownloadOriginalAsync_carries_on_from_the_bytes_already_saved()
    {
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, "i1.part"), Film[..700_000]);
        var (client, server) = await SignedIn(s => s.OnFile("GET", "/Videos/i1/stream", Film, "Matrix.mkv"));

        var path = await client.DownloadOriginalAsync("i1", "ms1", folder, "i1", null, CancellationToken.None);

        Assert.Equal(700_000, server.Requests.Last().Headers.Range!.Ranges.Single().From);
        Assert.Equal(Film, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task DownloadOriginalAsync_starts_over_when_the_server_sends_the_whole_file_again()
    {
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, "i1.part"), Film[..700_000]);
        var (client, _) = await SignedIn(s => s.OnFile("GET", "/Videos/i1/stream", Film, "Matrix.mkv"));
        // a server that ignores Range answers 200 with everything
        var ignoring = new FakeServer { IgnoreRange = true }.On("POST", "/Users/AuthenticateByName", Auth).OnFile("GET", "/Videos/i1/stream", Film, "Matrix.mkv");
        var plain = FakeServer.Client(ignoring);
        await plain.LoginAsync("willy", "pw", CancellationToken.None);

        var path = await plain.DownloadOriginalAsync("i1", "ms1", folder, "i1", null, CancellationToken.None);

        Assert.Equal(Film, await File.ReadAllBytesAsync(path)); // not Film appended to the old 700 000 bytes
    }

    [Fact]
    public async Task DownloadOriginalAsync_stopped_keeps_the_partial_file_for_next_time()
    {
        var (client, _) = await SignedIn(s => s.OnFile("GET", "/Videos/i1/stream", Film, "Matrix.mkv"));
        using var stop = new CancellationTokenSource();
        var progress = new CancelAfterFirstReport(stop);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.DownloadOriginalAsync("i1", "ms1", folder, "i1", progress, stop.Token));

        var part = Path.Combine(folder, "i1.part");
        Assert.True(File.Exists(part));
        Assert.InRange(new FileInfo(part).Length, 1, Film.Length - 1);
        Assert.False(File.Exists(Path.Combine(folder, "i1.mkv")));
    }

    sealed class CancelAfterFirstReport(CancellationTokenSource source) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => source.Cancel();
    }

    [Fact]
    public async Task DownloadOriginalAsync_maps_an_unreachable_server()
    {
        var (client, server) = await SignedIn(_ => { });
        server.Refuse = true;

        await Assert.ThrowsAsync<ServerUnreachableException>(() => client.DownloadOriginalAsync("i1", "ms1", folder, "i1", null, CancellationToken.None));
    }

    [Fact]
    public async Task DownloadOriginalAsync_with_an_expired_token_throws_SessionExpired()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Videos/i1/stream", "{}", HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<SessionExpiredException>(() => client.DownloadOriginalAsync("i1", "ms1", folder, "i1", null, CancellationToken.None));
    }

    // ----- the list of downloads -----

    [Fact]
    public void DownloadIndex_keeps_entries_and_their_tracks_between_runs()
    {
        var index = new DownloadIndex(Path.Combine(folder, "downloads.json"));
        var entry = new DownloadEntry("i1", "Matrix", "1999", "Movie", "1999", 136, "ms1", "4K HEVC",
            [new Track(1, "Français 5.1", true, "French", "fre"), new Track(2, "English", false, "English", "eng")],
            [new Track(3, "Français", false, "French", "fre")],
            DownloadState.Paused, 700_000, 2_000_000, null, true);

        index.Save([entry, entry with { ItemId = "i2", State = DownloadState.Done, FileName = "i2.mkv", Folder = @"D:\Films" }]);
        var loaded = new DownloadIndex(Path.Combine(folder, "downloads.json")).Load();

        Assert.Equal(["i1", "i2"], loaded.Select(e => e.ItemId));
        var first = loaded[0];
        Assert.Equal((DownloadState.Paused, 700_000, 2_000_000, true), (first.State, first.ReceivedBytes, first.TotalBytes, first.HasPoster));
        Assert.Equal(["fre", "eng"], first.Audio.Select(t => t.Code));
        Assert.True(first.Audio[0].IsDefault);
        Assert.Equal("Français", first.Subtitles.Single().Label);
        Assert.Equal("i2.mkv", loaded[1].FileName);
        Assert.Equal((null, @"D:\Films"), (first.Folder, loaded[1].Folder)); // null: the app's own folder, as in lists saved before 1.7
        Assert.Equal(35.0, first.Percent);
    }

    [Fact]
    public void DownloadIndex_missing_or_unreadable_gives_an_empty_list()
    {
        Directory.CreateDirectory(folder);
        Assert.Empty(new DownloadIndex(Path.Combine(folder, "none.json")).Load());
        File.WriteAllText(Path.Combine(folder, "bad.json"), "{ not json");
        Assert.Empty(new DownloadIndex(Path.Combine(folder, "bad.json")).Load());
    }

    [Fact]
    public async Task An_episode_is_named_after_its_series_with_season_and_number_under_it()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/e1",
            """{"Id":"e1","Name":"Pilot","Type":"Episode","SeriesName":"Lost","ParentIndexNumber":1,"IndexNumber":3,"MediaSources":[{"Id":"ms","SupportsDirectPlay":true,"MediaStreams":[]}]}"""));

        var entry = DownloadEntry.For(await client.GetDetailAsync("e1", CancellationToken.None));

        Assert.Equal(("Lost", "S1 · É3 · Pilot", "Episode", "ms"), (entry.Title, entry.Subtitle, entry.Kind, entry.MediaSourceId));
        Assert.Equal("Lost · S1 · É3 · Pilot", entry.ToDetail().Name);
    }

    [Fact]
    public async Task A_film_keeps_its_name_with_the_year_under_it()
    {
        var (client, _) = await SignedIn(s => s.On("GET", "/Items/m1",
            """{"Id":"m1","Name":"Matrix","Type":"Movie","ProductionYear":1999,"MediaSources":[{"Id":"ms","MediaStreams":[]}]}"""));

        var entry = DownloadEntry.For(await client.GetDetailAsync("m1", CancellationToken.None));

        Assert.Equal(("Matrix", "1999", "Movie"), (entry.Title, entry.Subtitle, entry.Kind));
        Assert.Equal("Matrix", entry.ToDetail().Name);
    }

    [Fact]
    public void DownloadEntry_gives_the_player_a_playable_detail_with_its_tracks()
    {
        var entry = new DownloadEntry("i1", "Matrix", "1999", "Movie", "1999", 136, "ms1", null, [new Track(1, "FR", true, "French", "fre")], []);

        var detail = entry.ToDetail();

        Assert.Equal(("i1", "ms1", true), (detail.Id, detail.MediaSourceId, detail.DirectPlayable));
        Assert.Equal(1, detail.DefaultAudioIndex);
    }
}
