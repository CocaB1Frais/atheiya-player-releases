namespace AtheiyaPlayer.Core;

/// <summary>The language choices of the settings and how they match the codes found in video files.</summary>
public static class Languages
{
    /// <summary>The "no subtitles" choice.</summary>
    public const string None = "none";

    /// <summary>Settings keys: "" is automatic, then a two-letter language.</summary>
    public static readonly IReadOnlyList<string> Keys = ["fr", "en", "ja"];

    static readonly Dictionary<string, string[]> codes = new()
    {
        ["fr"] = ["fr", "fre", "fra"], ["en"] = ["en", "eng"], ["ja"] = ["ja", "jpn"],
    };

    /// <summary>True when the stream's language code belongs to the preferred language. False for automatic, "none" or no code.</summary>
    public static bool Matches(string? code, string? preference)
    {
        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(preference) || preference == None) return false;
        return codes.TryGetValue(preference, out var all)
            ? all.Contains(code, StringComparer.OrdinalIgnoreCase)
            : string.Equals(code, preference, StringComparison.OrdinalIgnoreCase);
    }
}
