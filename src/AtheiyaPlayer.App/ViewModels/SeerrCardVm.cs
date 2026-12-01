using System.ComponentModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>A film or series Seerr knows: poster, title, and one of "Disponible", "Demandé", ... or a "Demander" button.</summary>
public sealed class SeerrCardVm(SeerrItem item) : INotifyPropertyChanged
{
    ImageSource? image;
    SeerrAvailability availability = item.Availability;

    public event PropertyChangedEventHandler? PropertyChanged;

    public SeerrItem Item => item;
    public string Title => item.Title;
    public string Subtitle => string.Join(" · ", new[] { item.MediaType == "tv" ? Fr.KindSeries : Fr.KindMovie, item.Year }.Where(s => !string.IsNullOrEmpty(s)));
    public Brush Placeholder => Gradients.ForName(item.Title);
    public Visibility NoImageVisibility => image is null ? Visibility.Visible : Visibility.Collapsed;

    public SeerrAvailability Availability
    {
        get => availability;
        set
        {
            availability = value;
            foreach (var name in new[] { nameof(Availability), nameof(BadgeText), nameof(BadgeVisibility), nameof(ActionVisibility) })
                PropertyChanged?.Invoke(this, new(name));
        }
    }

    public string BadgeText => availability switch
    {
        SeerrAvailability.Available => Fr.ReqAvailable, SeerrAvailability.Pending => Fr.ReqPending,
        SeerrAvailability.Processing => Fr.ReqProcessing, SeerrAvailability.Partial => Fr.ReqPartial, _ => "",
    };

    public string ActionText => Fr.RequestAction;
    public Visibility BadgeVisibility => availability == SeerrAvailability.None ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ActionVisibility => availability == SeerrAvailability.None ? Visibility.Visible : Visibility.Collapsed;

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
}
