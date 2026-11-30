namespace AtheiyaPlayer.Core;

/// <summary>
/// Reports one playback to the server. A network problem or a refused token while a film plays must never interrupt the film,
/// so those errors are swallowed here; cancellation is not.
/// </summary>
/// <param name="playMethod">"DirectPlay" for the original file, "Transcode" when the server converts the video.</param>
public sealed class PlaybackReporter(JellyfinClient client, string itemId, string mediaSourceId, string playMethod = "DirectPlay")
{
    public Task StartAsync(long positionTicks, CancellationToken ct) => SendAsync(PlaybackEvent.Start, positionTicks, false, ct);

    public Task ProgressAsync(long positionTicks, bool paused, CancellationToken ct) => SendAsync(PlaybackEvent.Progress, positionTicks, paused, ct);

    public Task StopAsync(long positionTicks, CancellationToken ct) => SendAsync(PlaybackEvent.Stop, positionTicks, false, ct);

    async Task SendAsync(PlaybackEvent kind, long positionTicks, bool paused, CancellationToken ct)
    {
        try { await client.ReportPlaybackAsync(kind, itemId, mediaSourceId, positionTicks, paused, ct, playMethod); }
        catch (Exception e) when (e is ServerUnreachableException or SessionExpiredException or HttpRequestException) { }
    }
}
