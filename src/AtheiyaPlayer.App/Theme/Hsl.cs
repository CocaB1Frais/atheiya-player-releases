namespace AtheiyaPlayer_App.Theme;

static class Hsl
{
    /// <param name="h">Hue in degrees, <paramref name="s"/> and <paramref name="l"/> from 0 to 1.</param>
    public static Windows.UI.Color ToColor(double h, double s, double l)
    {
        double k(double n) => (n + h / 30) % 12;
        var a = s * Math.Min(l, 1 - l);
        double f(double n) => l - a * Math.Max(-1, Math.Min(Math.Min(k(n) - 3, 9 - k(n)), 1));
        return Microsoft.UI.ColorHelper.FromArgb(255, (byte)(f(0) * 255), (byte)(f(8) * 255), (byte)(f(4) * 255));
    }
}
