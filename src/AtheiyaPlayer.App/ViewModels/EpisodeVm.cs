using System.ComponentModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>One line of the episode list. The thumbnail arrives later; until then a colour gradient stands in.</summary>
public sealed class EpisodeVm(Episode episode) : INotifyPropertyChanged
{
    ImageSource? image;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Episode Episode => episode;
    public string Title => episode.Number > 0 ? $"{episode.Number}. {episode.Name}" : episode.Name;
    public string Overview => episode.Overview ?? "";
    public string RuntimeText => episode.RuntimeMinutes is { } m ? string.Format(Fr.RuntimeMinutes, m) : "";
    public double Progress => episode.ResumePercent ?? 0;
    public Visibility ProgressVisibility => episode.ResumePercent is > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility PlayedVisibility => episode.Played ? Visibility.Visible : Visibility.Collapsed;
    public Brush Placeholder => Gradients.ForName(episode.Name);

    // The download button of the row: an arrow, turning arrows while it is in the queue or downloading, a check once it is on the PC.
    public string DownloadGlyph => Services.DownloadManager.Find(episode.Id) switch
    {
        null => "",
        { State: DownloadState.Done } => "",
        _ => "",
    };

    public string DownloadName => Services.DownloadManager.Find(episode.Id) switch
    {
        null => Fr.DownloadStart,
        { State: DownloadState.Done } => Fr.DownloadSeeDone,
        _ => Fr.DownloadInProgress,
    };

    public void RefreshDownload()
    {
        PropertyChanged?.Invoke(this, new(nameof(DownloadGlyph)));
        PropertyChanged?.Invoke(this, new(nameof(DownloadName)));
    }

    public ImageSource? Image
    {
        get => image;
        set
        {
            image = value;
            PropertyChanged?.Invoke(this, new(nameof(Image)));
        }
    }

    /// <summary>What <see cref="AtheiyaPlayer_App.Services.Navigation.OpenItem"/> needs to open the episode's page.</summary>
    public MediaItem Item => new(episode.Id, episode.Name, null, "Episode", episode.ResumePercent, episode.Played);
}
