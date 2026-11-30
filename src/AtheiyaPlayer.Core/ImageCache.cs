using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace AtheiyaPlayer.Core;

/// <summary>Disk cache for images. The Jellyfin image URL carries the image tag, so a changed image is a new URL and a new file.</summary>
public sealed class ImageCache(HttpClient http, string directory)
{
    readonly ConcurrentDictionary<string, Task<string?>> inFlight = new();

    /// <summary>Path of the cached file, downloading it first if needed. Null for a null URL or a failed download.</summary>
    public async Task<string?> GetPathAsync(Uri? url, CancellationToken ct)
    {
        if (url is null) return null;
        var path = Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url.ToString()))) + ".img");
        if (File.Exists(path)) return path;
        // One shared download per file; a caller that leaves does not cancel it for the others.
        var download = inFlight.GetOrAdd(path, _ => DownloadAsync(url, path));
        try { return await download.WaitAsync(ct); }
        finally { if (download.IsCompleted) inFlight.TryRemove(path, out _); }
    }

    async Task<string?> DownloadAsync(Uri url, string path)
    {
        try
        {
            using var res = await http.GetAsync(url);
            if (!res.IsSuccessStatusCode) return null;
            Directory.CreateDirectory(directory);
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(tmp, await res.Content.ReadAsByteArrayAsync());
            File.Move(tmp, path, true);
            return path;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException) { return null; }
    }
}
