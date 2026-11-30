using AtheiyaPlayer.Core;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// The default audio and subtitle languages ("" = automatic, "fr", "en", "ja"; for subtitles also "none").
/// Each is a small file next to the other data, so the choice survives updates and reinstalls.
/// </summary>
static class Preferences
{
    static string FileFor(string name) => Path.Combine(AppServices.DataDir, name);

    static string Read(string name)
    {
        try { return File.Exists(FileFor(name)) ? File.ReadAllText(FileFor(name)).Trim() : ""; }
        catch (IOException) { return ""; }
    }

    static void Write(string name, string value)
    {
        try { File.WriteAllText(FileFor(name), value); }
        catch (IOException) { /* the choice applies until the app closes */ }
    }

    public static string AudioLanguage { get; set; } = Read("audio-language");
    public static string SubtitleLanguage { get; set; } = Read("subtitle-language");

    public static void SaveAudioLanguage(string value) { AudioLanguage = value; Write("audio-language", value); }

    public static void SaveSubtitleLanguage(string value) { SubtitleLanguage = value; Write("subtitle-language", value); }

    /// <summary>The audio track to start with for this title, following the preference.</summary>
    public static int? AudioFor(ItemDetail d) => d.AudioIndexFor(AudioLanguage);

    /// <summary>The subtitle track to start with for this title (null = none), following the preference.</summary>
    public static int? SubtitleFor(ItemDetail d) => d.SubtitleIndexFor(SubtitleLanguage);
}
