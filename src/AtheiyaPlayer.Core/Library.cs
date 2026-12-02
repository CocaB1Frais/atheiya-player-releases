namespace AtheiyaPlayer.Core;

/// <param name="Kind">The server's collection type ("movies", "tvshows", "music", ...), or "" when it has none.</param>
public sealed record Library(string Id, string Name, string Kind)
{
    /// <summary>Id of the Favoris pseudo-library: no parent on the server, favorites of every library.</summary>
    public const string FavoritesId = "favorites";

    public bool IsFavorites => Id == FavoritesId;

    /// <summary>Id of the "À regarder" pseudo-library: the titles the user put aside (kept on this PC, see <see cref="Watchlist"/>).</summary>
    public const string WatchlistId = "watchlist";

    public bool IsWatchlist => Id == WatchlistId;

    /// <summary>Films and shows (and anything untyped) are browsable; music, books, live TV, photos and collections are not (yet).</summary>
    public bool IsBrowsable => Kind is "movies" or "tvshows" or "homevideos" or "mixed" or "";

    /// <summary>What to list in it: shows in a show library (not their episodes), films in a film library, both otherwise.</summary>
    public IReadOnlyList<string> ItemTypes => Kind switch { "tvshows" => ["Series"], "movies" => ["Movie"], _ => ["Movie", "Series"] };
}

/// <summary>What to list: one library or everything, filtered and sorted by the server, one page at a time.</summary>
public sealed record ItemQuery(
    string? ParentId = null, string? SearchTerm = null, string SortBy = "SortName", bool Descending = false,
    bool OnlyUnplayed = false, bool OnlyFavorites = false, string? Genre = null, string? NameStartsWith = null,
    IReadOnlyList<string>? Types = null, int StartIndex = 0, int Limit = 60, IReadOnlyList<string>? Ids = null);

/// <param name="Total">How many titles match in all, not just on this page.</param>
public sealed record ItemPage(IReadOnlyList<MediaItem> Items, int Total);
