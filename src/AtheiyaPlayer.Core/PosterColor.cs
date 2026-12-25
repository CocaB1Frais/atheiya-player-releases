namespace AtheiyaPlayer.Core;

/// <summary>Finds the colour a poster is remembered by, to tint the page of its film.</summary>
public static class PosterColor
{
    const int Bins = 24;

    /// <summary>
    /// The hue (0 to 360) most of the vivid pixels share, or null when the picture is nearly grey. Greys, near-blacks and near-whites
    /// do not vote: they fill most posters without being their colour.
    /// </summary>
    /// <param name="bgra">Pixels as blue, green, red, alpha bytes (what Windows' decoder gives).</param>
    public static double? Hue(ReadOnlySpan<byte> bgra)
    {
        Span<double> weight = stackalloc double[Bins], sum = stackalloc double[Bins];
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            double b = bgra[i] / 255.0, g = bgra[i + 1] / 255.0, r = bgra[i + 2] / 255.0;
            var max = Math.Max(r, Math.Max(g, b));
            var delta = max - Math.Min(r, Math.Min(g, b));
            var saturation = max == 0 ? 0 : delta / max;
            if (max < 0.2 || saturation < 0.25) continue;
            var hue = 60 * (max == r ? (g - b) / delta : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4);
            if (hue < 0) hue += 360;
            var bin = (int)(hue / 360 * Bins) % Bins;
            var vote = saturation * max;
            weight[bin] += vote;
            sum[bin] += hue * vote;
        }
        var best = 0;
        for (var i = 1; i < Bins; i++) if (weight[i] > weight[best]) best = i;
        return weight[best] <= bgra.Length / 4 * 0.02 ? null : sum[best] / weight[best];
    }
}
