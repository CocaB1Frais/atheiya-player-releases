namespace AtheiyaPlayer_App.ViewModels;

/// <summary>
/// What the detail page hands to the player. <paramref name="AudioIndex"/> and <paramref name="SubtitleIndex"/> are positions in the
/// audio / subtitle lists shown on the detail page (0-based); null means the default audio / no subtitles.
/// </summary>
public sealed record PlayerArgs(
    string ItemId, string Title, string MediaSourceId, int? AudioIndex, int? SubtitleIndex, double ResumePercent);
