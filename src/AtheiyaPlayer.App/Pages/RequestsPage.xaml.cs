using System.Collections.ObjectModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>
/// Asking for films and series that are not on the server yet (Seerr, through the Jellyfin Enhanced plugin). Trending titles when nothing is
/// typed, search results otherwise. When the plugin's Seerr link is off, the page says so instead of staying empty.
/// </summary>
public sealed partial class RequestsPage : Page
{
    const string PosterBase = "https://image.tmdb.org/t/p/w342";

    readonly CancellationTokenSource leaving = new();
    readonly ObservableCollection<SeerrCardVm> cards = [];
    readonly DispatcherQueueTimer debounce;
    DispatcherQueueTimer? noticeTimer;
    bool usable;
    int generation;

    public RequestsPage()
    {
        InitializeComponent();
        Grid.ItemsSource = cards;
        TitleText.Text = Fr.NavRequests;
        SearchBox.PlaceholderText = Fr.RequestsPlaceholder;
        RetryButton.Content = Fr.Retry;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(SearchBox, Fr.RequestsPlaceholder);
        Motion.Stagger(Grid);
        debounce = DispatcherQueue.CreateTimer();
        debounce.Interval = TimeSpan.FromMilliseconds(350);
        debounce.IsRepeating = false;
        debounce.Tick += async (_, _) => await LoadAsync();
    }

    void Page_Loaded(object sender, RoutedEventArgs e) => SearchBox.Focus(FocusState.Programmatic);

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await StartAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        debounce.Stop();
        noticeTimer?.Stop();
    }

    /// <summary>Checks that Seerr can be used, then shows the trending titles.</summary>
    async Task StartAsync()
    {
        MessagePanel.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        SeerrStatus? status = null;
        var ok = await Navigation.RunAsync(async () => status = await AppServices.Client.GetSeerrStatusAsync(leaving.Token), text => ShowMessage(text, null, retry: true));
        if (!ok || leaving.IsCancellationRequested) return;
        usable = status!.Usable;
        if (!usable) { ShowMessage(Fr.SeerrOff, Fr.SeerrOffHelp, retry: true); return; }
        await LoadAsync();
    }

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!usable) return;
        debounce.Stop(); // one request once the typing pauses
        debounce.Start();
    }

    async Task LoadAsync()
    {
        var mine = ++generation;
        var term = SearchBox.Text.Trim();
        SectionText.Text = term.Length == 0 ? Fr.RequestsTrending : "";
        MessagePanel.Visibility = Visibility.Collapsed;
        Busy.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        IReadOnlyList<SeerrItem> items = [];
        var ok = await Navigation.RunAsync(async () => items = term.Length == 0
            ? await AppServices.Client.GetSeerrTrendingAsync(leaving.Token)
            : await AppServices.Client.SearchSeerrAsync(term, leaving.Token), text => ShowMessage(text, null, retry: true));
        if (mine != generation) return; // the text changed meanwhile
        Busy.Visibility = Visibility.Collapsed;
        if (!ok || leaving.IsCancellationRequested) return;

        cards.Clear();
        GridScroll.ChangeView(0, 0, null, true);
        Motion.Stagger(Grid);
        foreach (var item in items)
        {
            var card = new SeerrCardVm(item);
            cards.Add(card);
            _ = LoadPosterAsync(card);
        }
        if (cards.Count == 0) ShowMessage(Fr.NoResults, null, retry: false);
    }

    async Task LoadPosterAsync(SeerrCardVm card)
    {
        if (card.Item.PosterPath is not { } path) return;
        try
        {
            var file = await AppServices.Images.GetPathAsync(new Uri(PosterBase + path), leaving.Token);
            if (file is not null && !leaving.IsCancellationRequested) card.Image = CardVm.Load(file, 330);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    async void Card_Click(object sender, RoutedEventArgs e)
    {
        var card = (SeerrCardVm)((FrameworkElement)sender).Tag;
        if (card.Availability != SeerrAvailability.None) { Notice(card.BadgeText + " : " + card.Title); return; }
        SeerrRequestResult result = SeerrRequestResult.Refused;
        var ok = await Navigation.RunAsync(async () => result = await AppServices.Client.RequestSeerrAsync(card.Item.MediaType, card.Item.TmdbId, leaving.Token), Notice);
        if (!ok || leaving.IsCancellationRequested) return;
        switch (result)
        {
            case SeerrRequestResult.Requested: card.Availability = SeerrAvailability.Pending; Notice(string.Format(Fr.RequestSent, card.Title)); break;
            case SeerrRequestResult.AlreadyRequested: card.Availability = SeerrAvailability.Pending; Notice(Fr.RequestAlready); break;
            default: Notice(Fr.RequestRefused); break;
        }
    }

    void Notice(string text)
    {
        NoticeText.Text = text;
        NoticeBox.Visibility = Visibility.Visible;
        noticeTimer?.Stop();
        noticeTimer = DispatcherQueue.CreateTimer();
        noticeTimer.Interval = TimeSpan.FromSeconds(4);
        noticeTimer.IsRepeating = false;
        noticeTimer.Tick += (_, _) => NoticeBox.Visibility = Visibility.Collapsed;
        noticeTimer.Start();
    }

    void ShowMessage(string text, string? help, bool retry)
    {
        Busy.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        HelpText.Text = help ?? "";
        HelpText.Visibility = help is null ? Visibility.Collapsed : Visibility.Visible;
        RetryButton.Visibility = retry ? Visibility.Visible : Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await StartAsync();
}
