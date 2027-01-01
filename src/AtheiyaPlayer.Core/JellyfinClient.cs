using System.Net;
using System.Text;
using System.Text.Json;

namespace AtheiyaPlayer.Core;

/// <summary>
/// Talks to the Jellyfin server at <c>http.BaseAddress</c>. JSON is read with JsonDocument and written with
/// Utf8JsonWriter: the WinUI app disables reflection-based System.Text.Json.
/// </summary>
public sealed class JellyfinClient(HttpClient http, string deviceId)
{
    readonly Dictionary<string, (string? Primary, string? Backdrop)> images = new();

    public string ServerUrl => http.BaseAddress!.ToString().TrimEnd('/');

    public string DeviceId => deviceId;

    public JellyfinSession? Session { get; set; }

    /// <summary>Throws SessionExpiredException when the current token is no longer accepted.</summary>
    public async Task ValidateSessionAsync(CancellationToken ct)
    {
        RequireSession();
        using var _ = await SendAsync(HttpMethod.Get, "/Users/Me", null, false, ct);
    }

    public async Task<string> GetServerNameAsync(CancellationToken ct)
    {
        using var d = await SendAsync(HttpMethod.Get, "/System/Info/Public", null, false, ct);
        return d.RootElement.GetProperty("ServerName").GetString() ?? "";
    }

    public async Task<JellyfinSession> LoginAsync(string user, string password, CancellationToken ct)
    {
        var body = Json(w => { w.WriteString("Username", user); w.WriteString("Pw", password); });
        using var d = await SendAsync(HttpMethod.Post, "/Users/AuthenticateByName", body, true, ct);
        return ReadAuthentication(d);
    }

    public async Task<QuickConnectTicket> StartQuickConnectAsync(CancellationToken ct)
    {
        using var d = await SendAsync(HttpMethod.Post, "/QuickConnect/Initiate", null, false, ct);
        return new QuickConnectTicket(d.RootElement.GetProperty("Code").GetString()!, d.RootElement.GetProperty("Secret").GetString()!);
    }

    /// <summary>Null while the user has not yet approved the code in Jellyfin web.</summary>
    public async Task<JellyfinSession?> PollQuickConnectAsync(QuickConnectTicket ticket, CancellationToken ct)
    {
        using (var state = await SendAsync(HttpMethod.Get, "/QuickConnect/Connect?secret=" + Uri.EscapeDataString(ticket.Secret), null, false, ct))
            if (!state.RootElement.GetProperty("Authenticated").GetBoolean()) return null;
        var body = Json(w => w.WriteString("Secret", ticket.Secret));
        using var d = await SendAsync(HttpMethod.Post, "/Users/AuthenticateWithQuickConnect", body, true, ct);
        return ReadAuthentication(d);
    }

    public async Task<IReadOnlyList<MediaItem>> GetResumeAsync(CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get,
            $"/UserItems/Resume?userId={s.UserId}&limit=12&mediaTypes=Video&enableImageTypes=Primary,Backdrop", null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray().Select(ReadItem).ToList();
    }

    public Task<IReadOnlyList<MediaItem>> GetLatestAsync(CancellationToken ct) => GetLatestAsync(null, ct);

    /// <summary>The newest titles, of one library when <paramref name="parentId"/> is given.</summary>
    public async Task<IReadOnlyList<MediaItem>> GetLatestAsync(string? parentId, CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get,
            $"/Items/Latest?userId={s.UserId}&limit=16&includeItemTypes=Movie,Series&enableImageTypes=Primary,Backdrop"
            + (parentId is null ? "" : "&parentId=" + Uri.EscapeDataString(parentId)), null, false, ct);
        return d.RootElement.EnumerateArray().Select(ReadItem).ToList();
    }

    public async Task<ItemDetail> GetDetailAsync(string itemId, CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get, $"/Items/{Uri.EscapeDataString(itemId)}?userId={s.UserId}", null, false, ct);
        var e = d.RootElement;
        var item = ReadItem(e);
        var src = e.TryGetProperty("MediaSources", out var srcs) && srcs.GetArrayLength() > 0 ? srcs[0] : default;
        var audio = new List<Track>();
        var subs = new List<Track>();
        string? video = null;
        if (src.ValueKind == JsonValueKind.Object && src.TryGetProperty("MediaStreams", out var streams))
            foreach (var st in streams.EnumerateArray())
                switch (Str(st, "Type"))
                {
                    case "Video" when video is null: video = VideoLabel(st); break;
                    case "Audio": audio.Add(ReadTrack(st)); break;
                    case "Subtitle": subs.Add(ReadTrack(st)); break;
                }
        var ticks = e.TryGetProperty("RunTimeTicks", out var rt) && rt.ValueKind == JsonValueKind.Number ? rt.GetInt64() : (long?)null;
        return new ItemDetail(
            item.Id, item.Name, Str(e, "Overview"), item.Year, ticks is { } t ? (int)(t / 600_000_000) : null,
            src.ValueKind == JsonValueKind.Object && src.TryGetProperty("SupportsDirectPlay", out var dp) && dp.ValueKind == JsonValueKind.True,
            video, audio, subs, src.ValueKind == JsonValueKind.Object ? Str(src, "Id") ?? "" : "", item.ResumePercent,
            OriginalTitle: Str(e, "OriginalTitle"),
            Tagline: e.TryGetProperty("Taglines", out var tl) && tl.ValueKind == JsonValueKind.Array && tl.GetArrayLength() > 0 ? tl[0].GetString() : null,
            CommunityRating: Num(e, "CommunityRating"), CriticRating: Num(e, "CriticRating"), OfficialRating: Str(e, "OfficialRating"),
            Genres: Strings(e, "Genres"), Tags: Strings(e, "Tags"), Studios: Objects(e, "Studios", st => Str(st, "Name")),
            People: Objects(e, "People", pe => pe.TryGetProperty("Id", out _) ? new Person(Str(pe, "Id")!, Str(pe, "Name") ?? "", Str(pe, "Role"), Str(pe, "Type") ?? "", Str(pe, "PrimaryImageTag")) : null),
            Links: Objects(e, "ExternalUrls", l => Str(l, "Url") is { } url ? new ExternalLink(Str(l, "Name") ?? url, url) : null),
            IsFavorite: item.IsFavorite, Played: item.Played,
            ChildCount: e.TryGetProperty("ChildCount", out var cc) && cc.ValueKind == JsonValueKind.Number ? cc.GetInt32() : null,
            RuntimeTicks: ticks,
            Kind: Str(e, "Type"), SeriesName: Str(e, "SeriesName"), SeasonNumber: Int(e, "ParentIndexNumber"), EpisodeNumber: Int(e, "IndexNumber"),
            SeriesId: Str(e, "SeriesId"), Trickplay: ReadTrickplay(e, src.ValueKind == JsonValueKind.Object ? Str(src, "Id") : null));
    }

    public async Task<IReadOnlyList<Season>> GetSeasonsAsync(string seriesId, CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get, $"/Shows/{Uri.EscapeDataString(seriesId)}/Seasons?userId={s.UserId}&enableImageTypes=Primary", null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray()
            .Select(x => new Season(ReadItem(x).Id, Str(x, "Name") ?? "", Int(x, "IndexNumber") ?? 0)).ToList();
    }

    public async Task<IReadOnlyList<Episode>> GetEpisodesAsync(string seriesId, string seasonId, CancellationToken ct)
    {
        var s = RequireSession();
        var query = QueryString([("userId", s.UserId), ("seasonId", seasonId), ("fields", "Overview"), ("enableImageTypes", "Primary")]);
        using var d = await SendAsync(HttpMethod.Get, $"/Shows/{Uri.EscapeDataString(seriesId)}/Episodes?{query}", null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray().Select(ReadEpisode).ToList();
    }

    /// <summary>The episode to watch next in a series, or null when there is none (never started, or everything watched).</summary>
    public async Task<Episode?> GetNextUpAsync(string seriesId, CancellationToken ct)
    {
        var s = RequireSession();
        var query = QueryString([("userId", s.UserId), ("seriesId", seriesId), ("limit", "1"), ("fields", "Overview"), ("enableImageTypes", "Primary")]);
        using var d = await SendAsync(HttpMethod.Get, "/Shows/NextUp?" + query, null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray().Select(ReadEpisode).FirstOrDefault();
    }

    /// <summary>The episodes just before and after this one, across seasons; null at either end of the series.</summary>
    public async Task<(Episode? Previous, Episode? Next)> GetNeighboursAsync(string seriesId, string episodeId, CancellationToken ct)
    {
        var s = RequireSession();
        var query = QueryString([("userId", s.UserId), ("adjacentTo", episodeId), ("isMissing", "false"), ("enableImageTypes", "Primary")]);
        using var d = await SendAsync(HttpMethod.Get, $"/Shows/{Uri.EscapeDataString(seriesId)}/Episodes?{query}", null, false, ct);
        var episodes = d.RootElement.GetProperty("Items").EnumerateArray().Select(ReadEpisode).ToList();
        var at = episodes.FindIndex(e => e.Id == episodeId);
        return at < 0 ? (null, null) : (episodes.ElementAtOrDefault(at - 1), episodes.ElementAtOrDefault(at + 1));
    }

    /// <summary>The seek pictures of this file; of the sizes the server made, the largest. Null when it has none.</summary>
    static Trickplay? ReadTrickplay(JsonElement item, string? mediaSourceId)
    {
        if (mediaSourceId is null || !item.TryGetProperty("Trickplay", out var all) || all.ValueKind != JsonValueKind.Object
            || !all.TryGetProperty(mediaSourceId, out var sizes) || sizes.ValueKind != JsonValueKind.Object) return null;
        return sizes.EnumerateObject().Select(p => p.Value)
            .Select(v => new Trickplay(Int(v, "Width") ?? 0, Int(v, "Height") ?? 0, Int(v, "TileWidth") ?? 0, Int(v, "TileHeight") ?? 0, Int(v, "ThumbnailCount") ?? 0, Int(v, "Interval") ?? 0))
            .Where(t => t is { Width: > 0, Height: > 0, Columns: > 0, Rows: > 0, Count: > 0, IntervalMs: > 0 })
            .MaxBy(t => t.Width);
    }

    /// <summary>One sheet of <see cref="Trickplay"/> pictures. The address carries the token: an image control sends no header.</summary>
    public Uri TrickplayUrl(string itemId, string mediaSourceId, Trickplay t, int sheet) =>
        new($"{ServerUrl}/Videos/{Uri.EscapeDataString(itemId)}/Trickplay/{t.Width}/{sheet}.jpg?" + QueryString([("mediaSourceId", mediaSourceId), ("ApiKey", RequireSession().AccessToken)]));

    /// <summary>
    /// The next episode of each series being watched, as cards for the home page: named after the series, numbered "S2 · É4",
    /// and opening the episode itself.
    /// </summary>
    public async Task<IReadOnlyList<MediaItem>> GetNextUpEpisodesAsync(int limit, CancellationToken ct)
    {
        var s = RequireSession();
        var query = QueryString([("userId", s.UserId), ("limit", limit.ToString()), ("enableImageTypes", "Primary,Backdrop")]);
        using var d = await SendAsync(HttpMethod.Get, "/Shows/NextUp?" + query, null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray().Select(e =>
        {
            var item = ReadItem(e);
            var season = Int(e, "ParentIndexNumber");
            var number = Int(e, "IndexNumber");
            return item with
            {
                Name = Str(e, "SeriesName") ?? item.Name,
                Year = season is { } sn && number is { } en ? $"S{sn} · É{en}" : null,
                Kind = "Episode",
            };
        }).ToList();
    }

    Episode ReadEpisode(JsonElement e)
    {
        var item = ReadItem(e);
        var ticks = e.TryGetProperty("RunTimeTicks", out var rt) && rt.ValueKind == JsonValueKind.Number ? rt.GetInt64() : (long?)null;
        return new Episode(item.Id, Int(e, "ParentIndexNumber") ?? 0, Int(e, "IndexNumber") ?? 0, item.Name, Str(e, "Overview"),
            ticks is { } t ? (int)(t / 600_000_000) : null, item.ResumePercent, item.Played);
    }

    static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    public async Task<IReadOnlyList<MediaItem>> GetSimilarAsync(string itemId, CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get, $"/Items/{Uri.EscapeDataString(itemId)}/Similar?userId={s.UserId}&limit=12", null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray().Select(ReadItem).ToList();
    }

    public async Task SetFavoriteAsync(string itemId, bool favorite, CancellationToken ct)
    {
        var s = RequireSession();
        using var _ = await SendCoreAsync(favorite ? HttpMethod.Post : HttpMethod.Delete,
            $"/UserFavoriteItems/{Uri.EscapeDataString(itemId)}?userId={s.UserId}", null, false, ct);
    }

    public async Task SetPlayedAsync(string itemId, bool played, CancellationToken ct)
    {
        var s = RequireSession();
        using var _ = await SendCoreAsync(played ? HttpMethod.Post : HttpMethod.Delete,
            $"/UserPlayedItems/{Uri.EscapeDataString(itemId)}?userId={s.UserId}", null, false, ct);
    }

    /// <summary>Null when the person has no photo.</summary>
    public Uri? PersonImageUrl(Person p, int maxHeight) =>
        p.ImageTag is null ? null : new Uri($"{ServerUrl}/Items/{Uri.EscapeDataString(p.Id)}/Images/Primary?maxHeight={maxHeight}&tag={Uri.EscapeDataString(p.ImageTag)}");

    static double? Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    static IReadOnlyList<string> Strings(JsonElement e, string name) =>
        e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array
            ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList() : [];

    /// <summary>Maps each object of an array property; elements the mapper returns null for are dropped.</summary>
    static IReadOnlyList<T> Objects<T>(JsonElement e, string name, Func<JsonElement, T?> map) where T : class =>
        e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array
            ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).Select(map).Where(x => x is not null).Select(x => x!).ToList() : [];

    /// <summary>Null when the item (as last fetched) has no such image.</summary>
    public Uri? ImageUrl(string itemId, ImageKind kind, int maxHeight)
    {
        if (!images.TryGetValue(itemId, out var tags)) return null;
        var tag = kind == ImageKind.Primary ? tags.Primary : tags.Backdrop;
        return tag is null ? null : new Uri($"{ServerUrl}/Items/{Uri.EscapeDataString(itemId)}/Images/{kind}?maxHeight={maxHeight}&tag={Uri.EscapeDataString(tag)}");
    }

    public Uri DirectPlayUrl(string itemId, string mediaSourceId)
    {
        var s = RequireSession();
        return new Uri($"{ServerUrl}/Videos/{Uri.EscapeDataString(itemId)}/stream?static=true&mediaSourceId={Uri.EscapeDataString(mediaSourceId)}&api_key={Uri.EscapeDataString(s.AccessToken)}");
    }

    /// <summary>
    /// Original quality: the Direct Play address (the player seeks and picks tracks itself). Any other quality: an HLS address the
    /// server converts on the fly, with the chosen tracks; a subtitle is burned into the picture. The playlist covers the whole film (no start
    /// time: the server answers 400 to the segments of a stream that has one), so the player seeks in it like in a file.
    /// </summary>
    public Uri StreamUrl(string itemId, string mediaSourceId, StreamQuality quality, int? audioStreamIndex, int? subtitleStreamIndex)
    {
        if (quality.MaxBitrate is not { } bitrate) return DirectPlayUrl(itemId, mediaSourceId);
        var s = RequireSession();
        var query = QueryString(
        [
            ("MediaSourceId", mediaSourceId), ("VideoCodec", "h264"), ("AudioCodec", "aac"), ("MaxStreamingBitrate", bitrate.ToString()),
            ("TranscodingMaxAudioChannels", "2"), ("SegmentContainer", "ts"), ("MinSegments", "1"), ("BreakOnNonKeyFrames", "true"),
            ("AudioStreamIndex", audioStreamIndex?.ToString()),
            ("SubtitleStreamIndex", subtitleStreamIndex?.ToString()), ("SubtitleMethod", subtitleStreamIndex is null ? null : "Encode"),
            ("ApiKey", s.AccessToken), // the HLS route answers 401 to "api_key" on this server and 200 to "ApiKey"; its playlists copy this query
        ]);
        return new Uri($"{ServerUrl}/Videos/{Uri.EscapeDataString(itemId)}/master.m3u8?{query}");
    }

    /// <summary>
    /// Saves the original file of a title as <c>folder/baseName.ext</c> (the extension comes from the server's file name, else .mkv).
    /// The bytes land in <c>baseName.part</c> first: calling again after a stop or a failure carries on from the bytes already there.
    /// </summary>
    public async Task<string> DownloadOriginalAsync(string itemId, string mediaSourceId, string folder, string baseName,
        IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        const long ReportEvery = 512 * 1024;
        Directory.CreateDirectory(folder);
        var part = Path.Combine(folder, baseName + ".part");
        var url = DirectPlayUrl(itemId, mediaSourceId).ToString();
        var have = File.Exists(part) ? new FileInfo(part).Length : 0;

        HttpResponseMessage res;
        try { res = await SendCoreAsync(HttpMethod.Get, url, null, false, ct, have > 0 ? have : null, HttpCompletionOption.ResponseHeadersRead); }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // The partial file is not a start of what the server has now (the file changed): begin again.
            File.Delete(part);
            have = 0;
            res = await SendCoreAsync(HttpMethod.Get, url, null, false, ct, null, HttpCompletionOption.ResponseHeadersRead);
        }
        using (res)
        {
            var resumed = res.StatusCode == HttpStatusCode.PartialContent;
            if (!resumed) have = 0; // the server sent the whole file again
            var total = res.Content.Headers.ContentRange?.Length ?? (res.Content.Headers.ContentLength is { } len ? have + len : 0);
            var extension = Path.GetExtension(res.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "");
            if (extension.Length is 0 or > 6 || extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) extension = ".mkv";

            await using (var file = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                await using var source = await res.Content.ReadAsStreamAsync(ct);
                var buffer = new byte[81920];
                var sinceReport = 0L;
                int read;
                while ((read = await ReadNetworkAsync(source, buffer, ct)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                    have += read;
                    sinceReport += read;
                    if (sinceReport >= ReportEvery) { sinceReport = 0; progress?.Report(new DownloadProgress(have, total)); }
                }
            }
            if (total > 0 && have < total) throw new ServerUnreachableException(new IOException("the connection closed before the end of the file"));
            progress?.Report(new DownloadProgress(have, Math.Max(total, have)));
            var final = Path.Combine(folder, baseName + extension);
            File.Move(part, final, overwrite: true);
            return final;
        }
    }

    static async Task<int> ReadNetworkAsync(Stream source, byte[] buffer, CancellationToken ct)
    {
        try { return await source.ReadAsync(buffer, ct); }
        catch (IOException e) { throw new ServerUnreachableException(e); }
    }

    // No session means we signed out (a 401 elsewhere): pages still loading get the error the app already maps to "back to sign-in".
    JellyfinSession RequireSession() => Session ?? throw new SessionExpiredException();

    JellyfinSession ReadAuthentication(JsonDocument d)
    {
        var e = d.RootElement;
        return Session = new JellyfinSession(ServerUrl, e.GetProperty("User").GetProperty("Id").GetString()!, e.GetProperty("AccessToken").GetString()!, deviceId);
    }

    MediaItem ReadItem(JsonElement e)
    {
        var id = Str(e, "Id")!;
        string? primary = null, backdrop = null;
        if (e.TryGetProperty("ImageTags", out var tags) && tags.ValueKind == JsonValueKind.Object && tags.TryGetProperty("Primary", out var p))
            primary = p.GetString();
        if (e.TryGetProperty("BackdropImageTags", out var bd) && bd.ValueKind == JsonValueKind.Array && bd.GetArrayLength() > 0)
            backdrop = bd[0].GetString();
        images[id] = (primary, backdrop);
        var year = e.TryGetProperty("ProductionYear", out var y) && y.ValueKind == JsonValueKind.Number ? y.GetInt32().ToString() : null;
        var pct = e.TryGetProperty("UserData", out var ud) && ud.TryGetProperty("PlayedPercentage", out var pp) && pp.ValueKind == JsonValueKind.Number ? pp.GetDouble() : (double?)null;
        return new MediaItem(id, Str(e, "Name") ?? "", year, Str(e, "Type") ?? "", pct,
            Flag(e, "UserData", "Played"), Flag(e, "UserData", "IsFavorite"));
    }

    static bool Flag(JsonElement e, string parent, string name) =>
        e.TryGetProperty(parent, out var p) && p.ValueKind == JsonValueKind.Object && p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    /// <summary>Joins name=value pairs into a query string, escaping every value.</summary>
    static string QueryString(IEnumerable<(string Name, string? Value)> pairs) =>
        string.Join("&", pairs.Where(p => p.Value is not null).Select(p => p.Name + "=" + Uri.EscapeDataString(p.Value!)));

    /// <summary>The libraries of the user, as the server shows them (collection type "" when it has none).</summary>
    public async Task<IReadOnlyList<Library>> GetLibrariesAsync(CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get, $"/UserViews?userId={s.UserId}", null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray()
            .Select(v => new Library(Str(v, "Id")!, Str(v, "Name") ?? "", Str(v, "CollectionType") ?? "")).ToList();
    }

    /// <summary>One page of titles, filtered and sorted by the server.</summary>
    public async Task<ItemPage> GetItemsAsync(ItemQuery q, CancellationToken ct)
    {
        var s = RequireSession();
        var filters = string.Join(",", new[] { q.OnlyUnplayed ? "IsUnplayed" : null, q.OnlyFavorites ? "IsFavorite" : null }.Where(f => f is not null));
        var query = QueryString(
        [
            ("userId", s.UserId), ("recursive", "true"), ("enableTotalRecordCount", "true"), ("enableUserData", "true"),
            ("enableImageTypes", "Primary,Backdrop"),
            ("parentId", q.ParentId), ("searchTerm", q.SearchTerm), ("sortBy", q.SortBy),
            ("sortOrder", q.Descending ? "Descending" : "Ascending"),
            ("filters", filters.Length > 0 ? filters : null),
            ("genres", q.Genre), ("nameStartsWith", q.NameStartsWith),
            ("includeItemTypes", q.Types is { Count: > 0 } ? string.Join(",", q.Types) : null),
            ("ids", q.Ids is { Count: > 0 } ? string.Join(",", q.Ids) : null),
            ("startIndex", q.StartIndex.ToString()), ("limit", q.Limit.ToString()),
        ]);
        using var d = await SendAsync(HttpMethod.Get, "/Items?" + query, null, false, ct);
        var items = d.RootElement.GetProperty("Items").EnumerateArray().Select(ReadItem).ToList();
        var total = d.RootElement.TryGetProperty("TotalRecordCount", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt32() : items.Count;
        return new ItemPage(items, total);
    }

    /// <summary>One title of the library picked by the server at random, or null when it has none. The Favoris pseudo-library draws among favorites of every library.</summary>
    public async Task<MediaItem?> GetRandomAsync(Library library, bool onlyUnplayed, bool onlyFavorites, CancellationToken ct) =>
        (await GetRandomPoolAsync(library, onlyUnplayed, onlyFavorites, 1, ct)).FirstOrDefault();

    /// <summary>Up to <paramref name="count"/> titles of the library in an order the server draws at random (the draw's winner is the first).</summary>
    public async Task<IReadOnlyList<MediaItem>> GetRandomPoolAsync(Library library, bool onlyUnplayed, bool onlyFavorites, int count, CancellationToken ct)
    {
        var page = await GetItemsAsync(new ItemQuery(
            ParentId: library.IsFavorites ? null : library.Id, SortBy: "Random", OnlyUnplayed: onlyUnplayed, OnlyFavorites: library.IsFavorites || onlyFavorites,
            Types: library.ItemTypes, Limit: count), ct);
        return page.Items;
    }

    /// <summary>
    /// A draw across several libraries (none = everything: films and shows of the whole server). The winner is first: a library is
    /// chosen with the weight of its size, so every title has the same chance, then the first title the server drew in it.
    /// <paramref name="pick"/> turns the total number of titles into the chosen position (the default is random).
    /// </summary>
    public async Task<IReadOnlyList<MediaItem>> GetRandomPoolAsync(IReadOnlyList<Library> libraries, bool onlyUnplayed, bool onlyFavorites, int count, CancellationToken ct,
        Func<long, long>? pick = null)
    {
        if (libraries.Count == 0)
            return (await GetItemsAsync(new ItemQuery(SortBy: "Random", OnlyUnplayed: onlyUnplayed, OnlyFavorites: onlyFavorites, Types: ["Movie", "Series"], Limit: count), ct)).Items;
        if (libraries.Count == 1) return await GetRandomPoolAsync(libraries[0], onlyUnplayed, onlyFavorites, count, ct);

        var pages = new List<ItemPage>();
        foreach (var library in libraries)
            pages.Add(await GetItemsAsync(new ItemQuery(
                ParentId: library.IsFavorites ? null : library.Id, SortBy: "Random", OnlyUnplayed: onlyUnplayed, OnlyFavorites: library.IsFavorites || onlyFavorites,
                Types: library.ItemTypes, Limit: count), ct));
        pages = pages.Where(p => p.Items.Count > 0).ToList();
        if (pages.Count == 0) return [];

        var total = pages.Sum(p => (long)Math.Max(p.Total, p.Items.Count));
        var at = Math.Clamp((pick ?? (t => Random.Shared.NextInt64(t)))(total), 0, total - 1);
        var winnerPage = pages[^1];
        foreach (var page in pages)
        {
            var size = Math.Max(page.Total, page.Items.Count);
            if (at < size) { winnerPage = page; break; }
            at -= size;
        }
        var winner = winnerPage.Items[0];
        var others = pages.SelectMany(p => p.Items).Where(i => i.Id != winner.Id).DistinctBy(i => i.Id).OrderBy(_ => Random.Shared.Next()).Take(count - 1);
        return [winner, .. others];
    }

    // ----- Seerr, through the Jellyfin Enhanced plugin (the answers are Seerr's own) -----

    const string SeerrBase = "/JellyfinEnhanced/jellyseerr";

    /// <summary>Whether requests can be made at all: the plugin's Seerr link is on and this user is known to Seerr.</summary>
    public async Task<SeerrStatus> GetSeerrStatusAsync(CancellationToken ct)
    {
        RequireSession();
        using var d = await SendAsync(HttpMethod.Get, SeerrBase + "/user-status", null, false, ct);
        var r = d.RootElement;
        var active = r.TryGetProperty("active", out var a) && a.ValueKind == JsonValueKind.True;
        var known = r.TryGetProperty("userFound", out var u) && u.ValueKind == JsonValueKind.True;
        return new SeerrStatus(active && known, Str(r, "reason"));
    }

    /// <summary>Films and series matching the words (people are left out), with what Seerr says about each.</summary>
    public async Task<IReadOnlyList<SeerrItem>> SearchSeerrAsync(string query, CancellationToken ct)
    {
        RequireSession();
        using var d = await SendAsync(HttpMethod.Get, SeerrBase + "/search?" + QueryString([("query", query), ("page", "1")]), null, false, ct);
        return ReadSeerrItems(d.RootElement);
    }

    /// <summary>What is trending, shown when nothing is typed.</summary>
    public async Task<IReadOnlyList<SeerrItem>> GetSeerrTrendingAsync(CancellationToken ct)
    {
        RequireSession();
        using var d = await SendAsync(HttpMethod.Get, SeerrBase + "/discover/trending?page=1", null, false, ct);
        return ReadSeerrItems(d.RootElement);
    }

    /// <summary>Asks for a film, or for every season of a series. A 409 means it was already asked for, a 403 a refusal (quota, rights).</summary>
    public async Task<SeerrRequestResult> RequestSeerrAsync(string mediaType, int tmdbId, CancellationToken ct)
    {
        RequireSession();
        if (mediaType is not ("movie" or "tv")) throw new ArgumentException("movie or tv", nameof(mediaType));
        var body = mediaType == "tv"
            ? $"{{\"mediaType\":\"tv\",\"mediaId\":{tmdbId},\"seasons\":\"all\"}}"
            : $"{{\"mediaType\":\"movie\",\"mediaId\":{tmdbId}}}";
        try
        {
            using var _ = await SendCoreAsync(HttpMethod.Post, SeerrBase + "/request", body, false, ct);
            return SeerrRequestResult.Requested;
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Conflict) { return SeerrRequestResult.AlreadyRequested; }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Forbidden) { return SeerrRequestResult.Refused; }
    }

    static IReadOnlyList<SeerrItem> ReadSeerrItems(JsonElement root)
    {
        if (!root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) return [];
        var items = new List<SeerrItem>();
        foreach (var e in results.EnumerateArray())
        {
            var type = Str(e, "mediaType");
            if (type is not ("movie" or "tv") || !e.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number) continue;
            var date = Str(e, type == "movie" ? "releaseDate" : "firstAirDate");
            var availability = SeerrAvailability.None;
            if (e.TryGetProperty("mediaInfo", out var info) && info.ValueKind == JsonValueKind.Object && Int(info, "status") is { } status)
                availability = status switch { 2 => SeerrAvailability.Pending, 3 => SeerrAvailability.Processing, 4 => SeerrAvailability.Partial, 5 => SeerrAvailability.Available, _ => SeerrAvailability.None };
            items.Add(new SeerrItem(id.GetInt32(), type, Str(e, type == "movie" ? "title" : "name") ?? "", date is { Length: >= 4 } ? date[..4] : null,
                Str(e, "overview"), Str(e, "posterPath"), availability));
        }
        return items;
    }

    public async Task<IReadOnlyList<string>> GetGenresAsync(string? parentId, CancellationToken ct)
    {
        var s = RequireSession();
        using var d = await SendAsync(HttpMethod.Get, "/Genres?" + QueryString([("userId", s.UserId), ("parentId", parentId)]), null, false, ct);
        return d.RootElement.GetProperty("Items").EnumerateArray().Select(g => Str(g, "Name") ?? "").Where(n => n.Length > 0).ToList();
    }

    static Track ReadTrack(JsonElement st) => new(
        st.GetProperty("Index").GetInt32(),
        Str(st, "DisplayTitle") ?? Str(st, "Title") ?? Str(st, "Language") ?? $"Piste {st.GetProperty("Index").GetInt32()}",
        st.TryGetProperty("IsDefault", out var d) && d.ValueKind == JsonValueKind.True,
        Str(st, "LocalizedLanguage") ?? Str(st, "DisplayLanguage"), Str(st, "Language"));

    static string VideoLabel(JsonElement st)
    {
        var codec = (Str(st, "Codec") ?? "").ToUpperInvariant();
        var width = st.TryGetProperty("Width", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetInt32() : 0;
        var height = st.TryGetProperty("Height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetInt32() : 0;
        var range = Str(st, "VideoRangeType");
        // By width: a 1920 x 800 widescreen file is a 1080p file with the black bars cropped.
        var size = width >= 3500 ? "4K" : width >= 1800 ? "1080p" : width >= 1200 ? "720p" : height > 0 ? height + "p" : "";
        return string.Join(" ", new[] { codec, size, range is null or "SDR" ? "" : range }.Where(x => x.Length > 0));
    }

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static string Json(Action<Utf8JsonWriter> write)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) { w.WriteStartObject(); write(w); w.WriteEndObject(); }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    string AuthHeader() =>
        $"MediaBrowser Client=\"Atheiya Player\", Device=\"Windows PC\", DeviceId=\"{deviceId}\", Version=\"0.1\"" +
        (Session is { } s ? $", Token=\"{s.AccessToken}\"" : "");

    async Task<JsonDocument> SendAsync(HttpMethod method, string pathAndQuery, string? jsonBody, bool signInCall, CancellationToken ct)
    {
        using var res = await SendCoreAsync(method, pathAndQuery, jsonBody, signInCall, ct);
        return await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    /// <summary>Sends the request and maps failures to our exceptions. The caller disposes the successful response.</summary>
    async Task<HttpResponseMessage> SendCoreAsync(HttpMethod method, string pathAndQuery, string? jsonBody, bool signInCall, CancellationToken ct,
        long? rangeFrom = null, HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead)
    {
        using var req = new HttpRequestMessage(method, pathAndQuery);
        req.Headers.TryAddWithoutValidation("Authorization", AuthHeader());
        if (rangeFrom is { } from) req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(from, null);
        if (jsonBody is not null) req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        HttpResponseMessage res;
        try { res = await http.SendAsync(req, completion, ct); }
        catch (HttpRequestException e) { throw new ServerUnreachableException(e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested) { throw new ServerUnreachableException(e); }
        try
        {
            if (res.StatusCode == HttpStatusCode.Unauthorized)
                throw signInCall ? new LoginFailedException() : new SessionExpiredException();
            // The proxy answers while Jellyfin is down or restarting: that is "server unreachable", not a failure to show as an error page.
            if ((int)res.StatusCode >= 500) throw new ServerUnreachableException(new HttpRequestException($"HTTP {(int)res.StatusCode}"));
            res.EnsureSuccessStatusCode();
            return res;
        }
        catch { res.Dispose(); throw; }
    }

    /// <summary>Tells the server what is playing (it drives "continue watching" and the activity list). Response has no body.</summary>
    public async Task ReportPlaybackAsync(PlaybackEvent kind, string itemId, string mediaSourceId, long positionTicks, bool paused, CancellationToken ct,
        string playMethod = "DirectPlay")
    {
        RequireSession();
        var path = kind switch
        {
            PlaybackEvent.Start => "/Sessions/Playing",
            PlaybackEvent.Progress => "/Sessions/Playing/Progress",
            _ => "/Sessions/Playing/Stopped",
        };
        var body = Json(w =>
        {
            w.WriteString("ItemId", itemId);
            w.WriteString("MediaSourceId", mediaSourceId);
            w.WriteNumber("PositionTicks", positionTicks);
            if (kind == PlaybackEvent.Stop) return;
            w.WriteBoolean("IsPaused", paused);
            w.WriteBoolean("CanSeek", true);
            w.WriteString("PlayMethod", playMethod);
        });
        using var _ = await SendCoreAsync(HttpMethod.Post, path, body, false, ct);
    }
}
