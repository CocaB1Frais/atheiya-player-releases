using System.Text;
using System.Text.Json;

namespace AtheiyaPlayer.Core;

public sealed record DownloadProgress(long Received, long Total);

/// <summary>Queued: waits its turn (or restarts with the app). Paused: stopped by the user. Failed: stopped by a problem, can be retried.</summary>
public enum DownloadState { Queued, Paused, Done, Failed }

/// <summary>
/// One title kept on this PC. Carries what the player needs to play it with no server: names, length and the tracks of the file.
/// </summary>
/// <param name="Subtitle">The line under the title: "2019" for a film, "S1 · É3 · Name" for an episode.</param>
/// <param name="FileName">The finished file inside the downloads folder; null until it is complete.</param>
/// <param name="Folder">Where its video is kept, when the user chose another folder than the app's own; null for the app's own.</param>
public sealed record DownloadEntry(
    string ItemId, string Title, string? Subtitle, string Kind, string? Year, int? RuntimeMinutes, string MediaSourceId, string? Video,
    IReadOnlyList<Track> Audio, IReadOnlyList<Track> Subtitles, DownloadState State = DownloadState.Queued,
    long ReceivedBytes = 0, long TotalBytes = 0, string? FileName = null, bool HasPoster = false, string? Folder = null)
{
    public double Percent => TotalBytes > 0 ? Math.Clamp(ReceivedBytes * 100.0 / TotalBytes, 0, 100) : 0;

    /// <summary>The title as the player expects it, to play the local file with the usual track pickers.</summary>
    public ItemDetail ToDetail() =>
        new(ItemId, Kind == "Episode" && Subtitle is not null ? $"{Title} · {Subtitle}" : Title, null, Year, RuntimeMinutes, DirectPlayable: true, Video, Audio, Subtitles,
            MediaSourceId, ResumePercent: null);

    /// <summary>A title ready to queue: an episode is named after its series, with "S1 · É3 · name" under it.</summary>
    public static DownloadEntry For(ItemDetail d) => new(
        d.Id, d.IsEpisode && d.SeriesName is { Length: > 0 } series ? series : d.Name,
        d.IsEpisode && d.SeasonNumber is { } s && d.EpisodeNumber is { } n ? $"S{s} · É{n} · {d.Name}" : d.Year,
        d.IsEpisode ? "Episode" : "Movie", d.Year, d.RuntimeMinutes, d.MediaSourceId, d.Video, d.Audio, d.Subtitles);
}

/// <summary>The list of downloads, kept as one small JSON file next to the downloaded files (JsonDocument: the app has no reflection).</summary>
public sealed class DownloadIndex(string path)
{
    public IReadOnlyList<DownloadEntry> Load()
    {
        try
        {
            if (!File.Exists(path)) return [];
            using var d = JsonDocument.Parse(File.ReadAllBytes(path));
            return d.RootElement.EnumerateArray().Select(Read).ToList();
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return []; // an unreadable list must not stop the app: the files stay on disk
        }
    }

    public void Save(IEnumerable<DownloadEntry> entries)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartArray();
            foreach (var e in entries) Write(w, e);
            w.WriteEndArray();
        }
        var tmp = path + ".tmp"; // written whole then swapped in: a crash never leaves half a list
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(tmp, ms.ToArray());
        File.Move(tmp, path, overwrite: true);
    }

    static void Write(Utf8JsonWriter w, DownloadEntry e)
    {
        w.WriteStartObject();
        w.WriteString("itemId", e.ItemId);
        w.WriteString("title", e.Title);
        w.WriteString("subtitle", e.Subtitle);
        w.WriteString("kind", e.Kind);
        w.WriteString("year", e.Year);
        if (e.RuntimeMinutes is { } r) w.WriteNumber("runtimeMinutes", r);
        w.WriteString("mediaSourceId", e.MediaSourceId);
        w.WriteString("video", e.Video);
        w.WriteString("state", e.State.ToString());
        w.WriteNumber("receivedBytes", e.ReceivedBytes);
        w.WriteNumber("totalBytes", e.TotalBytes);
        w.WriteString("fileName", e.FileName);
        w.WriteBoolean("hasPoster", e.HasPoster);
        w.WriteString("folder", e.Folder);
        WriteTracks(w, "audio", e.Audio);
        WriteTracks(w, "subtitles", e.Subtitles);
        w.WriteEndObject();
    }

    static void WriteTracks(Utf8JsonWriter w, string name, IReadOnlyList<Track> tracks)
    {
        w.WriteStartArray(name);
        foreach (var t in tracks)
        {
            w.WriteStartObject();
            w.WriteNumber("index", t.Index);
            w.WriteString("label", t.Label);
            w.WriteBoolean("isDefault", t.IsDefault);
            w.WriteString("language", t.Language);
            w.WriteString("code", t.Code);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    static DownloadEntry Read(JsonElement e) => new(
        e.GetProperty("itemId").GetString()!, e.GetProperty("title").GetString() ?? "", Str(e, "subtitle"), Str(e, "kind") ?? "Movie", Str(e, "year"),
        e.TryGetProperty("runtimeMinutes", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetInt32() : null,
        Str(e, "mediaSourceId") ?? "", Str(e, "video"), ReadTracks(e, "audio"), ReadTracks(e, "subtitles"),
        Enum.TryParse<DownloadState>(Str(e, "state"), out var state) ? state : DownloadState.Queued,
        e.TryGetProperty("receivedBytes", out var rb) && rb.ValueKind == JsonValueKind.Number ? rb.GetInt64() : 0,
        e.TryGetProperty("totalBytes", out var tb) && tb.ValueKind == JsonValueKind.Number ? tb.GetInt64() : 0,
        Str(e, "fileName"), e.TryGetProperty("hasPoster", out var hp) && hp.ValueKind == JsonValueKind.True, Str(e, "folder"));

    static IReadOnlyList<Track> ReadTracks(JsonElement e, string name) =>
        e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array
            ? a.EnumerateArray().Select(t => new Track(t.GetProperty("index").GetInt32(), t.GetProperty("label").GetString() ?? "",
                t.TryGetProperty("isDefault", out var d) && d.ValueKind == JsonValueKind.True, Str(t, "language"), Str(t, "code"))).ToList()
            : [];

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
