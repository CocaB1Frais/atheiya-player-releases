namespace AtheiyaPlayer.Core;

/// <param name="Number">0 is the "Specials" season.</param>
public sealed record Season(string Id, string Name, int Number);

/// <param name="ResumePercent">Null when the episode was not started.</param>
public sealed record Episode(string Id, int Season, int Number, string Name, string? Overview, int? RuntimeMinutes, double? ResumePercent, bool Played);
