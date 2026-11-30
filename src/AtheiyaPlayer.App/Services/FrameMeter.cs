using System.Diagnostics;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// Measures the interface frame rate, only when the environment variable ATHEIYA_PERF is 1 (design target: 60 fps while scrolling).
/// Writes one line per second to %LOCALAPPDATA%\AtheiyaPlayer\perf.log: frames per second, longest frame, memory.
/// </summary>
static class FrameMeter
{
    static readonly string path = Path.Combine(AppServices.DataDir, "perf.log");
    static readonly bool enabled = Environment.GetEnvironmentVariable("ATHEIYA_PERF") == "1";

    /// <summary>Adds a labelled line to the log (page loads, counts); does nothing unless ATHEIYA_PERF is 1.</summary>
    public static void Note(string text)
    {
        if (enabled) File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} note {text}\n");
    }

    public static void StartIfRequested()
    {
        if (!enabled) return;
        File.WriteAllText(path, "");
        var clock = Stopwatch.StartNew();
        double windowStart = 0, last = 0, worst = 0;
        var frames = 0;
        CompositionTarget.Rendering += (_, _) =>
        {
            var now = clock.Elapsed.TotalMilliseconds;
            worst = Math.Max(worst, now - last);
            last = now;
            frames++;
            if (now - windowStart < 1000) return;
            File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} fps={frames * 1000 / (now - windowStart):F0} worst_frame_ms={worst:F0} mem_mb={Process.GetCurrentProcess().WorkingSet64 / 1048576}\n");
            frames = 0;
            worst = 0;
            windowStart = now;
        };
    }
}
