using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.ViewModels;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// Titles kept on this PC. One download runs at a time, the others wait their turn; a stopped or interrupted one carries on from the bytes
/// already saved. The list is a small file in the downloads folder, next to the videos, so updates and reinstalls leave it alone.
/// Everything here runs on the interface thread (call <see cref="Initialize"/> from it first).
/// </summary>
static class DownloadManager
{
    /// <summary>The app's own folder: the list and the pictures, and the videos unless the user chose another place for them.</summary>
    public static readonly string Folder = Path.Combine(AppServices.DataDir, "Downloads");

    static string VideoFolder(DownloadEntry e) => e.Folder ?? Folder;

    /// <summary>The disk holding this video is not there (a USB drive unplugged): it is not lost, only out of reach.</summary>
    public static bool IsAway(DownloadEntry e) => e.Folder is { } f && !Directory.Exists(f);

    static readonly DownloadIndex index = new(Path.Combine(Folder, "downloads.json"));
    static List<DownloadEntry> entries = [];
    static CancellationTokenSource? running;
    static string? runningId;
    static DownloadEntry? removeAfter;

    /// <summary>Something changed (a state, a progress): pages refresh what they show.</summary>
    public static event Action? Changed;

    public static IReadOnlyList<DownloadEntry> Entries => entries;

    public static DownloadEntry? Find(string itemId) => entries.FirstOrDefault(e => e.ItemId == itemId);

    public static bool IsRunning(string itemId) => runningId == itemId;

    /// <summary>What the downloads take on the disk, finished or not.</summary>
    public static long UsedBytes => entries.Sum(e => e.State == DownloadState.Done ? e.TotalBytes : e.ReceivedBytes);

    public static string? FilePathOf(DownloadEntry e) => e.State == DownloadState.Done && e.FileName is { } name ? Path.Combine(VideoFolder(e), Path.GetFileName(name)) : null;

    public static string? PosterPathOf(DownloadEntry e) => e.HasPoster ? Path.Combine(Folder, e.ItemId + ".jpg") : null;

    /// <summary>Reads the list, drops what vanished from the disk, and restarts what was waiting or running when the app closed.</summary>
    public static void Initialize(bool resume = true)
    {
        entries = index.Load().Where(e => e.State != DownloadState.Done || IsAway(e) || (FilePathOf(e) is { } p && File.Exists(p))).Select(Fresh).ToList();
        if (resume) Pump();
    }

    static DownloadEntry Fresh(DownloadEntry e)
    {
        if (e.State == DownloadState.Done) return e;
        var part = Path.Combine(VideoFolder(e), e.ItemId + ".part");
        var saved = File.Exists(part) ? new FileInfo(part).Length : 0;
        // What was running when the app closed carries on; what the user paused stays paused.
        return e with { ReceivedBytes = saved, State = e.State == DownloadState.Paused ? DownloadState.Paused : DownloadState.Queued };
    }

    /// <summary>Adds a title to the queue. False when it was already there.</summary>
    public static async Task<bool> AddAsync(ItemDetail d)
    {
        // The id becomes a file name: only what Jellyfin really uses (letters, digits, dashes).
        if (Find(d.Id) is not null || d.MediaSourceId.Length == 0 || d.Id.Length == 0 || !d.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) return false;
        entries.Add(DownloadEntry.For(d) with { Folder = Preferences.DownloadFolder is { Length: > 0 } chosen ? chosen : null }); // before the poster is fetched: a second tap on the button must not add it twice
        Save();
        Changed?.Invoke();
        try
        {
            var poster = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(d.Id, ImageKind.Primary, 405), CancellationToken.None);
            if (poster is not null && Find(d.Id) is not null)
            {
                Directory.CreateDirectory(Folder);
                File.Copy(poster, Path.Combine(Folder, d.Id + ".jpg"), overwrite: true);
                Update(d.Id, e => e with { HasPoster = true });
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException) { /* no picture: the row shows its title */ }
        Pump();
        return true;
    }

    public static void Pause(string itemId)
    {
        if (Find(itemId) is not { State: not DownloadState.Done }) return;
        Update(itemId, e => e with { State = DownloadState.Paused });
        if (runningId == itemId) running?.Cancel();
        Save();
        Pump();
    }

    /// <summary>Puts a paused or interrupted download back in the queue.</summary>
    public static void Resume(string itemId)
    {
        Update(itemId, e => e.State is DownloadState.Paused or DownloadState.Failed ? e with { State = DownloadState.Queued } : e);
        Save();
        Pump();
    }

    /// <summary>Stops it if it is running and deletes the video, the half-saved bytes and the picture.</summary>
    public static void Remove(string itemId)
    {
        if (Find(itemId) is not { } entry) return;
        entries = entries.Where(e => e.ItemId != itemId).ToList();
        Save();
        if (runningId == itemId) { removeAfter = entry; running?.Cancel(); } // the file is still open: deleted once the download has let go
        else DeleteFiles(entry);
        Changed?.Invoke();
        Pump();
    }

    /// <summary>The player's arguments to watch a finished download. Null when the file is gone.</summary>
    public static PlayerArgs? PlayerArgsFor(DownloadEntry e)
    {
        if (FilePathOf(e) is not { } path || !File.Exists(path)) return null;
        var detail = e.ToDetail();
        return new PlayerArgs(detail, StreamQualities.Original, Preferences.AudioFor(detail), Preferences.SubtitleFor(detail), 0, path);
    }

    static void Update(string itemId, Func<DownloadEntry, DownloadEntry> change)
    {
        var i = entries.FindIndex(e => e.ItemId == itemId);
        if (i < 0) return;
        entries[i] = change(entries[i]);
        Changed?.Invoke();
    }

    static void Save()
    {
        try { index.Save(entries); }
        catch (IOException) { /* the files stay; the list is rebuilt from what Update knows until the next save */ }
    }

    static void DeleteFiles(DownloadEntry entry)
    {
        foreach (var folder in new[] { VideoFolder(entry), Folder }.Distinct())
        {
            try { foreach (var file in Directory.GetFiles(folder, entry.ItemId + ".*")) File.Delete(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* in use, or the disk is away: harmless */ }
        }
    }

    /// <summary>Starts the next waiting download when none is running.</summary>
    static void Pump()
    {
        if (runningId is not null || AppServices.Client.Session is null) return; // not signed in (offline launch): nothing can download
        if (entries.FirstOrDefault(e => e.State == DownloadState.Queued) is { } next) _ = RunAsync(next);
    }

    static async Task RunAsync(DownloadEntry entry)
    {
        var id = entry.ItemId;
        runningId = id;
        running = new CancellationTokenSource();
        Changed?.Invoke();
        var progress = new Progress<DownloadProgress>(p => Update(id, e => e.State == DownloadState.Queued ? e with { ReceivedBytes = p.Received, TotalBytes = p.Total } : e));
        try
        {
            var path = await AppServices.Client.DownloadOriginalAsync(id, entry.MediaSourceId, VideoFolder(entry), id, progress, running.Token);
            var size = new FileInfo(path).Length;
            Update(id, e => e with { State = DownloadState.Done, FileName = Path.GetFileName(path), ReceivedBytes = size, TotalBytes = size });
        }
        catch (OperationCanceledException) { /* Pause or Remove already set what the list says */ }
        catch (SessionExpiredException) { Update(id, e => e with { State = DownloadState.Failed }); Navigation.SessionExpired?.Invoke(); }
        catch (Exception e) when (e is ServerUnreachableException or HttpRequestException or IOException or UnauthorizedAccessException)
        {
            Update(id, x => x with { State = DownloadState.Failed });
        }
        finally
        {
            running?.Dispose();
            running = null;
            runningId = null;
            if (removeAfter?.ItemId == id) { removeAfter = null; DeleteFiles(entry); }
            else if (Find(id) is { State: not DownloadState.Done })
            {
                var part = Path.Combine(VideoFolder(entry), id + ".part");
                if (File.Exists(part)) Update(id, x => x with { ReceivedBytes = new FileInfo(part).Length });
            }
            Save();
            Pump();
        }
    }
}
