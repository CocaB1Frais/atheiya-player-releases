namespace AtheiyaPlayer.Core;

/// <param name="MaxBitrate">Bits per second the server may use when converting; null means the original file, untouched.</param>
public sealed record StreamQuality(string Key, string Label, int? MaxBitrate);

public static class StreamQualities
{
    public static readonly StreamQuality Original = new("original", "Original", null);
    public static readonly StreamQuality P1080 = new("1080", "1080p", 8_000_000);
    public static readonly StreamQuality P720 = new("720", "720p", 4_000_000);
    public static readonly StreamQuality P480 = new("480", "480p", 1_500_000);

    public static IReadOnlyList<StreamQuality> All { get; } = [Original, P1080, P720, P480];

    /// <summary>The file as it is when the player can read it, else a 1080p conversion.</summary>
    public static StreamQuality Auto(bool directPlayable) => directPlayable ? Original : P1080;

    /// <summary>The quality set for every video: a <see cref="StreamQuality.Key"/>, or anything else (empty) for automatic.</summary>
    public static StreamQuality For(string preference, bool directPlayable) =>
        All.FirstOrDefault(q => q.Key == preference) ?? Auto(directPlayable);
}
