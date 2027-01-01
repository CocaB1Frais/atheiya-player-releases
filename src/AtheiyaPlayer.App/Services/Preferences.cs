using AtheiyaPlayer.Core;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// What the user chose on the settings page. Each choice is a small file next to the other data, so it survives updates and
/// reinstalls; a missing file means the default.
/// </summary>
static class Preferences
{
    static readonly Dictionary<string, string> cache = [];

    static string Get(string name, string fallback = "")
    {
        if (!cache.TryGetValue(name, out var value))
        {
            var file = Path.Combine(AppServices.DataDir, name);
            try { value = File.Exists(file) ? File.ReadAllText(file).Trim() : ""; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { value = ""; }
            cache[name] = value;
        }
        return value.Length > 0 ? value : fallback;
    }

    static void Set(string name, string value)
    {
        cache[name] = value;
        try { File.WriteAllText(Path.Combine(AppServices.DataDir, name), value); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* the choice applies until the app closes */ }
    }

    static bool GetFlag(string name, bool fallback) => Get(name, fallback ? "on" : "off") == "on";

    static void SetFlag(string name, bool on) => Set(name, on ? "on" : "off");

    static int GetNumber(string name, int fallback, int min, int max) => int.TryParse(Get(name), out var n) ? Math.Clamp(n, min, max) : fallback;

    // ----- appearance -----

    /// <summary>Keys of <see cref="Appearance.Themes"/> and <see cref="Appearance.Accents"/>; unknown ones fall back to the first.</summary>
    public static string Theme { get => Get("theme"); set => Set("theme", value); }
    public static string Accent { get => Get("accent"); set => Set("accent", value); }

    /// <summary>"small", "medium" or "large".</summary>
    public static string PosterSize { get => Get("poster-size", "medium"); set => Set("poster-size", value); }

    /// <summary>The page of a title takes the colour of its poster.</summary>
    public static bool FilmColor { get => GetFlag("film-color", true); set => SetFlag("film-color", value); }

    // ----- playback -----

    /// <summary>A <see cref="StreamQuality.Key"/>, or "" for automatic.</summary>
    public static string Quality { get => Get("quality"); set => Set("quality", value); }

    public static StreamQuality QualityFor(ItemDetail d) => StreamQualities.For(Quality, d.DirectPlayable);

    /// <summary>"" = automatic, "fr", "en", "ja"; for subtitles also "none".</summary>
    public static string AudioLanguage { get => Get("audio-language"); set => Set("audio-language", value); }
    public static string SubtitleLanguage { get => Get("subtitle-language"); set => Set("subtitle-language", value); }

    /// <summary>The audio track to start with for this title, following the preference.</summary>
    public static int? AudioFor(ItemDetail d) => d.AudioIndexFor(AudioLanguage);

    /// <summary>The subtitle track to start with for this title (null = none), following the preference.</summary>
    public static int? SubtitleFor(ItemDetail d) => d.SubtitleIndexFor(SubtitleLanguage);

    /// <summary>Percent of the player's normal size.</summary>
    public static int SubtitleScale { get => GetNumber("subtitle-scale", 100, 50, 300); set => Set("subtitle-scale", value.ToString()); }

    /// <summary>RRGGBB.</summary>
    public static string SubtitleColor { get => Get("subtitle-color", "FFFFFF"); set => Set("subtitle-color", value); }

    public static int SkipSeconds { get => GetNumber("skip-seconds", 10, 1, 120); set => Set("skip-seconds", value.ToString()); }

    public static int Volume { get => GetNumber("volume", 100, 0, 100); set => Set("volume", value.ToString()); }

    public static bool StartFullscreen { get => GetFlag("start-fullscreen", false); set => SetFlag("start-fullscreen", value); }

    /// <summary>Seconds before the next episode starts by itself; 0 = it never does. (1.7 only had on and off, in "auto-next".)</summary>
    public static int NextDelay { get => GetNumber("next-delay", GetFlag("auto-next", true) ? 10 : 0, 0, 120); set => Set("next-delay", value.ToString()); }

    // ----- start and downloads -----

    /// <summary>"" = home, "favorites", "watchlist", "random", or the id of a library.</summary>
    public static string StartPage { get => Get("start-page"); set => Set("start-page", value); }

    /// <summary>Where new downloads are kept; "" for the app's own folder.</summary>
    public static string DownloadFolder { get => Get("download-folder"); set => Set("download-folder", value); }
}
