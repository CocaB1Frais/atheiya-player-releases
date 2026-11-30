using System.ComponentModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>One poster or card. The picture arrives later; until then (or without one) a colour gradient and the title stand in.</summary>
public sealed class CardVm(MediaItem item) : INotifyPropertyChanged
{
    ImageSource? image;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id => item.Id;
    public string Title => item.Name;
    public string Subtitle => item.ResumePercent is { } p
        ? $"{KindLabel(item.Kind)} · {string.Format(Fr.WatchedPercent, (int)p)}"
        : string.Join(" · ", new[] { KindLabel(item.Kind), item.Year }.Where(s => !string.IsNullOrEmpty(s)));
    public double Progress => item.ResumePercent ?? 0;
    public Visibility ProgressVisibility => item.ResumePercent is null ? Visibility.Collapsed : Visibility.Visible;

    public ImageSource? Image
    {
        get => image;
        set
        {
            image = value;
            PropertyChanged?.Invoke(this, new(nameof(Image)));
            PropertyChanged?.Invoke(this, new(nameof(NoImageVisibility)));
        }
    }

    public Visibility NoImageVisibility => image is null ? Visibility.Visible : Visibility.Collapsed;

    public Brush Placeholder
    {
        get
        {
            var hue = Math.Abs(item.Name.Aggregate(17, (h, c) => h * 31 + c)) % 360;
            return new LinearGradientBrush
            {
                StartPoint = new(0.2, 0), EndPoint = new(0.8, 1),
                GradientStops =
                {
                    new GradientStop { Color = Hsl.ToColor(hue, .65, .40), Offset = 0 },
                    new GradientStop { Color = Hsl.ToColor((hue + 40) % 360, .60, .16), Offset = 1 },
                },
            };
        }
    }

    public static string KindLabel(string kind) => kind switch
    {
        "Movie" => Fr.KindMovie, "Series" => Fr.KindSeries, "Episode" => Fr.KindEpisode, _ => kind,
    };

    /// <summary>A picture file in the cache, decoded at the size it is shown (not the full resolution).</summary>
    public static BitmapImage Load(string path, int decodeHeight) =>
        new() { DecodePixelHeight = decodeHeight, UriSource = new Uri(path) };
}
