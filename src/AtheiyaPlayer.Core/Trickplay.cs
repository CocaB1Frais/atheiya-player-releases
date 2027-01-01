namespace AtheiyaPlayer.Core;

/// <summary>
/// The small pictures shown while pointing at the time bar. The server keeps one picture every <paramref name="IntervalMs"/>, laid out
/// in sheets of <paramref name="Columns"/> by <paramref name="Rows"/>.
/// </summary>
/// <param name="Width">Pixels of one picture, like <paramref name="Height"/>.</param>
/// <param name="Count">Pictures in all, over every sheet.</param>
public sealed record Trickplay(int Width, int Height, int Columns, int Rows, int Count, int IntervalMs)
{
    /// <summary>The picture for a moment of the film: which sheet, and its column and row on it.</summary>
    public (int Sheet, int Column, int Row) At(long ms)
    {
        var index = (int)Math.Clamp(ms / IntervalMs, 0, Count - 1);
        var onSheet = index % (Columns * Rows);
        return (index / (Columns * Rows), onSheet % Columns, onSheet / Columns);
    }
}
