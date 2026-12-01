using AtheiyaPlayer.Core;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>
/// What the detail page hands to the player. The stream indexes are the server's (<see cref="Track.Index"/>); null means the default
/// audio / no subtitles. <paramref name="ResumePercent"/> is 0 to start from the beginning.
/// <paramref name="LocalPath"/> is a downloaded file to play from the disk (no server involved) instead of streaming.
/// </summary>
public sealed record PlayerArgs(ItemDetail Detail, StreamQuality Quality, int? AudioStreamIndex, int? SubtitleStreamIndex, double ResumePercent, string? LocalPath = null);
