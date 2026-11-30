using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>The navigation parameter is the item id.</summary>
public sealed partial class DetailPage : Page
{
    readonly CancellationTokenSource leaving = new();
    string itemId = "";
    ItemDetail? detail;

    public DetailPage()
    {
        InitializeComponent();
        DirectBadgeText.Text = Fr.DirectPlay;
        DownloadButton.Content = Fr.Download;
        MyListButton.Content = Fr.MyList;
        AudioBox.Header = Fr.Audio;
        SubtitleBox.Header = Fr.Subtitles;
        QualityLabel.Text = Fr.Quality;
        QualityValue.Text = Fr.QualityOriginal;
        RetryButton.Content = Fr.Retry;
        AutomationProperties.SetName(BackButton, Fr.Back);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        itemId = (string)e.Parameter;
        await LoadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => leaving.Cancel();

    async Task LoadAsync()
    {
        MessagePanel.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        ItemDetail? d = null;
        var ok = await Navigation.RunAsync(async () => d = await AppServices.Client.GetDetailAsync(itemId, leaving.Token), ShowMessage);
        if (!ok || d is null || leaving.IsCancellationRequested) return;
        detail = d;
        Render(d);
        Busy.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Visible;
        _ = LoadPicturesAsync(d);
    }

    void Render(ItemDetail d)
    {
        TitleText.Text = d.Name;
        MetaText.Text = string.Join(" · ", new[] { d.Year, Runtime(d.RuntimeMinutes) }.Where(s => !string.IsNullOrEmpty(s)));
        DirectBadge.Visibility = d.DirectPlayable ? Visibility.Visible : Visibility.Collapsed;
        VideoBadge.Visibility = d.Video is null ? Visibility.Collapsed : Visibility.Visible;
        VideoBadgeText.Text = d.Video ?? "";
        OverviewText.Text = d.Overview ?? "";

        var playable = d.DirectPlayable && d.MediaSourceId.Length > 0;
        PlayButton.IsEnabled = playable;
        PlayLabel.Text = d.ResumePercent > 1 ? Fr.Resume : Fr.Play;
        NoteText.Text = Fr.NoPlayableFile;
        NoteText.Visibility = playable ? Visibility.Collapsed : Visibility.Visible;

        Fill(AudioBox, d.Audio, withNone: false);
        Fill(SubtitleBox, d.Subtitles, withNone: true);

        var placeholder = new CardVm(new MediaItem(d.Id, d.Name, d.Year, "", null)).Placeholder;
        BackdropPlaceholder.Fill = placeholder;
        PosterPlaceholder.Fill = placeholder;
    }

    // ComboBoxItem (Content = label, Tag = position in the list) rather than a bound class: no reflection needed.
    // The player maps the position to LibVLC's track of the same rank.
    static void Fill(ComboBox box, IReadOnlyList<Track> tracks, bool withNone)
    {
        box.Items.Clear();
        if (withNone) box.Items.Add(new ComboBoxItem { Content = Fr.NoSubtitles, Tag = null });
        for (var i = 0; i < tracks.Count; i++) box.Items.Add(new ComboBoxItem { Content = tracks[i].Label, Tag = i });
        box.Visibility = tracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed; // nothing to choose: hide it
        var def = tracks.ToList().FindIndex(t => t.IsDefault);
        if (def < 0 && !withNone && tracks.Count > 0) def = 0;
        box.SelectedIndex = def < 0 ? 0 : def + (withNone ? 1 : 0);
    }

    static string? Runtime(int? minutes) => minutes switch
    {
        null => null,
        >= 60 => string.Format(Fr.RuntimeHoursMinutes, minutes / 60, minutes % 60),
        _ => string.Format(Fr.RuntimeMinutes, minutes),
    };

    async Task LoadPicturesAsync(ItemDetail d)
    {
        var client = AppServices.Client;
        try
        {
            var backdrop = await AppServices.Images.GetPathAsync(client.ImageUrl(d.Id, ImageKind.Backdrop, 720) ?? client.ImageUrl(d.Id, ImageKind.Primary, 720), leaving.Token);
            if (backdrop is not null && !leaving.IsCancellationRequested) BackdropImage.Source = CardVm.Load(backdrop, 720);
            var poster = await AppServices.Images.GetPathAsync(client.ImageUrl(d.Id, ImageKind.Primary, 345), leaving.Token);
            if (poster is not null && !leaving.IsCancellationRequested) PosterImage.Source = CardVm.Load(poster, 345);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    void ShowMessage(string text)
    {
        Busy.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        MessagePanel.Visibility = Visibility.Visible;
    }

    static int? SelectedIndex(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag as int?;

    void Play_Click(object sender, RoutedEventArgs e)
    {
        if (detail is not { } d) return;
        Navigation.Open(typeof(PlayerPage), new PlayerArgs(d.Id, d.Name, d.MediaSourceId, SelectedIndex(AudioBox), SelectedIndex(SubtitleBox), d.ResumePercent ?? 0));
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    void Back_Click(object sender, RoutedEventArgs e) => Navigation.Back();
}
