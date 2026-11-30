namespace AtheiyaPlayer.Core;

public enum ImageKind { Primary, Backdrop }

public enum PlaybackEvent { Start, Progress, Stop }

public sealed record MediaItem(string Id, string Name, string? Year, string Kind, double? ResumePercent, bool Played = false, bool IsFavorite = false);

public sealed record Track(int Index, string Label, bool IsDefault);

public sealed record ItemDetail(
    string Id, string Name, string? Overview, string? Year, int? RuntimeMinutes,
    bool DirectPlayable, string? Video, IReadOnlyList<Track> Audio, IReadOnlyList<Track> Subtitles,
    string MediaSourceId, double? ResumePercent);

public sealed record QuickConnectTicket(string Code, string Secret);
