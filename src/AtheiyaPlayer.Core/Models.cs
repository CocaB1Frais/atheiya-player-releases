namespace AtheiyaPlayer.Core;

public enum ImageKind { Primary, Backdrop }

public enum PlaybackEvent { Start, Progress, Stop }

public sealed record MediaItem(string Id, string Name, string? Year, string Kind, double? ResumePercent, bool Played = false, bool IsFavorite = false);

/// <param name="Language">The language as the server names it ("French"), or null when the stream does not say.</param>
/// <param name="Code">The language code the file carries ("fre", "eng", "jpn"), or null when the stream does not say.</param>
public sealed record Track(int Index, string Label, bool IsDefault, string? Language = null, string? Code = null);

public sealed record ItemDetail(
    string Id, string Name, string? Overview, string? Year, int? RuntimeMinutes,
    bool DirectPlayable, string? Video, IReadOnlyList<Track> Audio, IReadOnlyList<Track> Subtitles,
    string MediaSourceId, double? ResumePercent,
    string? OriginalTitle = null, string? Tagline = null, double? CommunityRating = null, double? CriticRating = null,
    string? OfficialRating = null, IReadOnlyList<string>? Genres = null, IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? Studios = null, IReadOnlyList<Person>? People = null, IReadOnlyList<ExternalLink>? Links = null,
    bool IsFavorite = false, bool Played = false, int? ChildCount = null, long? RuntimeTicks = null,
    string? Kind = null, string? SeriesName = null, int? SeasonNumber = null, int? EpisodeNumber = null, string? SeriesId = null, Trickplay? Trickplay = null)
{
    public bool IsEpisode => Kind == "Episode";

    /// <summary>The audio track marked default, else the first one; null when there is none.</summary>
    public int? DefaultAudioIndex => (Audio.FirstOrDefault(t => t.IsDefault) ?? Audio.FirstOrDefault())?.Index;

    /// <summary>The subtitle track marked default (forced subtitles); null means no subtitles.</summary>
    public int? DefaultSubtitleIndex => Subtitles.FirstOrDefault(t => t.IsDefault)?.Index;

    /// <summary>The audio track in the preferred language ("fr", "en", "ja"), else the default one. Null preference means automatic.</summary>
    public int? AudioIndexFor(string? preference) =>
        Audio.FirstOrDefault(t => Languages.Matches(t.Code, preference))?.Index ?? DefaultAudioIndex;

    /// <summary>
    /// The subtitle track for the preference: "none" turns them off; a language picks its default track, else its first; otherwise
    /// (automatic, or a language the file lacks) the server's default.
    /// </summary>
    public int? SubtitleIndexFor(string? preference)
    {
        if (preference == Languages.None) return null;
        var matches = Subtitles.Where(t => Languages.Matches(t.Code, preference)).ToList();
        return (matches.FirstOrDefault(t => t.IsDefault) ?? matches.FirstOrDefault())?.Index ?? DefaultSubtitleIndex;
    }
}

/// <param name="Type">"Actor", "Director", "Writer", ...</param>
public sealed record Person(string Id, string Name, string? Role, string Type, string? ImageTag);

public sealed record ExternalLink(string Name, string Url);

public sealed record QuickConnectTicket(string Code, string Secret);
