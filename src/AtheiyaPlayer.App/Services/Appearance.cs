using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics.Imaging;
using Windows.UI;

namespace AtheiyaPlayer_App.Services;

/// <param name="Top">The window's colour at the top left; <paramref name="Bottom"/> at the bottom right.</param>
/// <param name="Glass">The navigation bar, menus and messages that float over it.</param>
sealed record Look(string Key, string Name, Color Top, Color Bottom, Color Glass);

sealed record AccentChoice(string Key, string Name, Color Color);

/// <summary>
/// The look chosen on the settings page. The colours live in a few brushes shared by the whole app (Theme/Tokens.xaml): changing the
/// colour of those brushes repaints everything on screen at once, with nothing to reload.
/// </summary>
static class Appearance
{
    static Color Rgb(uint rgb, byte alpha = 255) => Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static readonly IReadOnlyList<Look> Themes =
    [
        new("midnight", Fr.ThemeMidnight, Rgb(0x0E1226), Rgb(0x07080F), Rgb(0x181C36)),
        new("black", Fr.ThemeBlack, Rgb(0x000000), Rgb(0x000000), Rgb(0x1A1A1E)),
        new("violet", Fr.ThemeViolet, Rgb(0x1F1038), Rgb(0x0B0616), Rgb(0x2C1A4A)),
        new("forest", Fr.ThemeForest, Rgb(0x0B231C), Rgb(0x050E0B), Rgb(0x14362B)),
        new("burgundy", Fr.ThemeBurgundy, Rgb(0x2B0F19), Rgb(0x10060A), Rgb(0x411A28)),
    ];

    // All light enough for the dark text that sits on them.
    public static readonly IReadOnlyList<AccentChoice> Accents =
    [
        new("white", Fr.AccentWhite, Rgb(0xFFFFFF)), new("blue", Fr.AccentBlue, Rgb(0x8AB8FF)), new("violet", Fr.AccentViolet, Rgb(0xBBA6FF)),
        new("pink", Fr.AccentPink, Rgb(0xFF9FC4)), new("orange", Fr.AccentOrange, Rgb(0xFFB56E)), new("green", Fr.AccentGreen, Rgb(0x86E0A8)),
    ];

    public static Look Theme => Themes.FirstOrDefault(t => t.Key == Preferences.Theme) ?? Themes[0];

    public static AccentChoice Accent => Accents.FirstOrDefault(a => a.Key == Preferences.Accent) ?? Accents[0];

    /// <summary>The colour pictures fade into: the middle of the window's gradient, near where they end.</summary>
    static Color Fade => Mix(Theme.Top, Theme.Bottom);

    static Color Mix(Color a, Color b) => Color.FromArgb(255, (byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2));

    static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    static T Shared<T>(string key) where T : Brush => (T)Application.Current.Resources[key];

    public static Brush AccentBrush => Shared<Brush>("AccentBrush");

    public static Brush OnAccentBrush => Shared<Brush>("OnAccentBrush");

    /// <summary>Paints the shared brushes with the chosen theme and accent.</summary>
    public static void Apply()
    {
        var theme = Theme;
        SetStops("MidnightBrush", theme.Top, theme.Bottom);
        SetStops("PictureFadeBrush", Color.FromArgb(0x40, 0, 0, 0), Fade);
        SetStops("HeroFadeBrush", WithAlpha(Fade, 0), Fade);
        SetStops("ScrimLeftBrush", theme.Bottom, WithAlpha(theme.Bottom, 0));
        SetStops("ScrimRightBrush", theme.Bottom, WithAlpha(theme.Bottom, 0));
        Shared<SolidColorBrush>("ScrimBrush").Color = theme.Bottom;
        Shared<SolidColorBrush>("GlassBrush").Color = WithAlpha(theme.Glass, 0xCC);
        Shared<SolidColorBrush>("GlassDenseBrush").Color = WithAlpha(theme.Glass, 0xF2);
        Shared<SolidColorBrush>("AccentBrush").Color = Accent.Color;
    }

    static void SetStops(string key, Color first, Color last)
    {
        var stops = Shared<LinearGradientBrush>(key).GradientStops;
        (stops[0].Color, stops[^1].Color) = (first, last);
    }

    // ----- posters -----

    /// <summary>The grid of posters at the chosen size; its cards scale to fill each row.</summary>
    public static void SizePosters(UniformGridLayout layout)
    {
        var width = Preferences.PosterSize switch { "small" => 132, "large" => 236, _ => 176 };
        (layout.MinItemWidth, layout.MinItemHeight) = (width, width * 1.75); // 176 x 308, the card as it is drawn
    }

    /// <summary>The height posters are fetched at: a large card needs a sharper picture.</summary>
    public static int PosterPixels => Preferences.PosterSize == "large" ? 480 : 330;

    // ----- the colour of a film -----

    /// <summary>
    /// Tints a title's page with the colour of its poster: <paramref name="back"/> fills the page, and <paramref name="tinted"/>
    /// takes the place of <paramref name="shade"/> over the wide picture, ending in the same colour so no line shows between them. Nothing happens for a grey poster.
    /// </summary>
    public static async Task TintAsync(string picture, Rectangle back, Rectangle shade, Rectangle tinted, CancellationToken ct)
    {
        if (!Preferences.FilmColor) return;
        double? hue;
        try { hue = PosterColor.Hue(await SmallPixelsAsync(picture)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { return; } // unreadable picture: the page keeps the theme
        if (hue is not { } h || ct.IsCancellationRequested) return;
        Color top = Hsl.ToColor(h, 0.5, 0.15), bottom = Hsl.ToColor(h, 0.45, 0.05);
        back.Fill = Vertical((top, 0), (top, 0.45), (bottom, 1));
        tinted.Fill = Vertical((Color.FromArgb(0x40, 0, 0, 0), 0), (top, 0.96));
        Motion.FadeIn(back);
        Motion.FadeIn(tinted);
        Motion.FadeTo(shade, 0);
    }

    static LinearGradientBrush Vertical(params (Color Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        foreach (var (color, offset) in stops) brush.GradientStops.Add(new GradientStop { Color = color, Offset = offset });
        return brush;
    }

    static async Task<byte[]> SmallPixelsAsync(string picture)
    {
        using var file = File.OpenRead(picture);
        using var stream = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            new BitmapTransform { ScaledWidth = 40, ScaledHeight = 60, InterpolationMode = BitmapInterpolationMode.Fant },
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return pixels.DetachPixelData();
    }
}
