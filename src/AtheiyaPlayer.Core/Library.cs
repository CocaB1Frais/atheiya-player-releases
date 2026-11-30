namespace AtheiyaPlayer.Core;

/// <param name="Kind">The server's collection type ("movies", "tvshows", "music", ...), or "" when it has none.</param>
public sealed record Library(string Id, string Name, string Kind);

/// <summary>What to list: one library or everything, filtered and sorted by the server, one page at a time.</summary>
public sealed record ItemQuery(
    string? ParentId = null, string? SearchTerm = null, string SortBy = "SortName", bool Descending = false,
    bool OnlyUnplayed = false, bool OnlyFavorites = false, string? Genre = null, string? NameStartsWith = null,
    IReadOnlyList<string>? Types = null, int StartIndex = 0, int Limit = 60);

/// <param name="Total">How many titles match in all, not just on this page.</param>
public sealed record ItemPage(IReadOnlyList<MediaItem> Items, int Total);
