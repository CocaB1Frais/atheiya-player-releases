namespace AtheiyaPlayer_App.ViewModels;

/// <summary>What the detail page hands to the player. Indexes are Jellyfin stream indexes; null means the server default / no subtitles.</summary>
public sealed record PlayerArgs(
    string ItemId, string Title, string MediaSourceId, int? AudioIndex, int? SubtitleIndex, double ResumePercent);
