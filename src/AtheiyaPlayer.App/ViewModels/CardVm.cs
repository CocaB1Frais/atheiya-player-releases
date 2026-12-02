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

    public MediaItem Item => item;
    public string Id => item.Id;
    public string Title => item.Name;
    public string Subtitle => item.ResumePercent is { } p
        ? $"{KindLabel(item.Kind)} · {string.Format(Fr.WatchedPercent, (int)p)}"
        : string.Join(" · ", new[] { KindLabel(item.Kind), item.Year }.Where(s => !string.IsNullOrEmpty(s)));
    public double Progress => item.ResumePercent ?? 0;
    public Visibility ProgressVisibility => item.ResumePercent is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility PlayedVisibility => item.Played ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FavoriteVisibility => item.IsFavorite ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The title changed on the server (a favorite, watched): the badges on the poster follow.</summary>
    public void Apply(MediaItem updated)
    {
        item = updated;
        PropertyChanged?.Invoke(this, new(nameof(PlayedVisibility)));
        PropertyChanged?.Invoke(this, new(nameof(FavoriteVisibility)));
    }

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

    public Brush Placeholder => Gradients.ForName(item.Name);

    public static string KindLabel(string kind) => kind switch
    {
        "Movie" => Fr.KindMovie, "Series" => Fr.KindSeries, "Episode" => Fr.KindEpisode, _ => kind,
    };

    /// <summary>A picture file in the cache, decoded at the size it is shown (not the full resolution).</summary>
    public static BitmapImage Load(string path, int decodeHeight) =>
        new() { DecodePixelHeight = decodeHeight, UriSource = new Uri(path) };
}
