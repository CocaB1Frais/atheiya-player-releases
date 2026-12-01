namespace AtheiyaPlayer.Core;

/// <summary>Whether requests can be made: the plugin relays Seerr and knows this Jellyfin user. <see cref="Reason"/> is the plugin's own word ("disabled", ...).</summary>
public sealed record SeerrStatus(bool Usable, string? Reason);

/// <summary>What Seerr says about a title: nothing yet, asked for, being fetched, some seasons there, or there.</summary>
public enum SeerrAvailability { None, Pending, Processing, Partial, Available }

/// <param name="MediaType">"movie" or "tv".</param>
/// <param name="PosterPath">A TMDB path such as "/abc.jpg", or null.</param>
public sealed record SeerrItem(int TmdbId, string MediaType, string Title, string? Year, string? Overview, string? PosterPath, SeerrAvailability Availability);

public enum SeerrRequestResult { Requested, AlreadyRequested, Refused }
