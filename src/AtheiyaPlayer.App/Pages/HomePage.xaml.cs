using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

public sealed partial class HomePage : Page
{
    readonly CancellationTokenSource leaving = new();
    string? heroId;

    public HomePage()
    {
        InitializeComponent();
        HeroKicker.Text = Fr.HomeTonight.ToUpperInvariant();
        HeroPlayLabel.Text = Fr.Play;
        ResumeTitle.Text = Fr.HomeResume;
        LatestTitle.Text = Fr.HomeLatest;
        RetryButton.Content = Fr.Retry;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await LoadAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => leaving.Cancel();

    async Task LoadAsync()
    {
        MessagePanel.Visibility = Visibility.Collapsed;
        PageScroll.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        var client = AppServices.Client;
        IReadOnlyList<MediaItem> resume = [], latest = [];
        var ok = await Navigation.RunAsync(async () =>
        {
            resume = await client.GetResumeAsync(leaving.Token);
            latest = await client.GetLatestAsync(leaving.Token);
        }, ShowMessage);
        if (!ok || leaving.IsCancellationRequested) return;
        Busy.Visibility = Visibility.Collapsed;
        if (resume.Count == 0 && latest.Count == 0) { ShowMessage(Fr.HomeEmpty, retry: false); return; }

        var resumeCards = resume.Select(i => new CardVm(i)).ToList();
        var latestCards = latest.Select(i => new CardVm(i)).ToList();
        ResumeTitle.Visibility = ResumeRepeater.Visibility = resumeCards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResumeRepeater.ItemsSource = resumeCards;
        LatestRepeater.ItemsSource = latestCards;
        ShowHero(latest.Count > 0 ? latest[0] : resume[0]);
        PageScroll.Visibility = Visibility.Visible;

        // Pictures come in the background, at the size they are shown.
        foreach (var c in resumeCards) _ = LoadImageAsync(c, c.Id, ImageKind.Backdrop, 170);
        foreach (var c in latestCards) _ = LoadImageAsync(c, c.Id, ImageKind.Primary, 264);
    }

    void ShowHero(MediaItem item)
    {
        heroId = item.Id;
        var card = new CardVm(item);
        HeroPlaceholder.Fill = card.Placeholder;
        HeroTitle.Text = item.Name;
        HeroMeta.Text = card.Subtitle;
        _ = LoadHeroAsync(card);
    }

    async Task LoadHeroAsync(CardVm card)
    {
        var url = AppServices.Client.ImageUrl(card.Id, ImageKind.Backdrop, 720) ?? AppServices.Client.ImageUrl(card.Id, ImageKind.Primary, 720);
        var path = await AppServices.Images.GetPathAsync(url, leaving.Token);
        if (path is not null && !leaving.IsCancellationRequested) HeroImage.Source = CardVm.Load(path, 720);
    }

    async Task LoadImageAsync(CardVm card, string id, ImageKind kind, int height)
    {
        var url = AppServices.Client.ImageUrl(id, kind, height) ?? AppServices.Client.ImageUrl(id, ImageKind.Primary, height);
        try
        {
            var path = await AppServices.Images.GetPathAsync(url, leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) card.Image = CardVm.Load(path, height);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    void ShowMessage(string text) => ShowMessage(text, retry: true);

    void ShowMessage(string text, bool retry)
    {
        Busy.Visibility = Visibility.Collapsed;
        PageScroll.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        RetryButton.Visibility = retry ? Visibility.Visible : Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    void Card_Click(object sender, RoutedEventArgs e) => Navigation.Open(typeof(DetailPage), ((FrameworkElement)sender).Tag);

    void HeroPlay_Click(object sender, RoutedEventArgs e)
    {
        if (heroId is not null) Navigation.Open(typeof(DetailPage), heroId);
    }
}
