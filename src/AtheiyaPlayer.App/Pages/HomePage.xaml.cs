using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

public sealed partial class HomePage : Page
{
    const int RowSize = 16;

    readonly CancellationTokenSource leaving = new();
    MediaItem? heroItem;
    bool heroShown;

    public HomePage()
    {
        InitializeComponent();
        HeroKicker.Text = Fr.HomeTonight.ToUpperInvariant();
        HeroPlayLabel.Text = Fr.Play;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(HeroPlay, Fr.Play);
        ResumeTitle.Text = Fr.HomeResume;
        RetryButton.Content = Fr.Retry;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await LoadAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => leaving.Cancel();

    async Task LoadAsync()
    {
        MessagePanel.Visibility = Visibility.Collapsed;
        PageScroll.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        LibraryRows.Children.Clear();
        heroShown = false;

        IReadOnlyList<MediaItem> resume = [];
        if (!await Navigation.RunAsync(async () => resume = await AppServices.Client.GetResumeAsync(leaving.Token), text => ShowMessage(text, retry: true))) return;
        if (leaving.IsCancellationRequested) return;

        var resumeCards = resume.Select(i => new CardVm(i)).ToList();
        ResumeTitle.Visibility = ResumeScroll.Visibility = resumeCards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResumeRepeater.ItemsSource = resumeCards;
        foreach (var c in resumeCards) _ = LoadImageAsync(c, ImageKind.Backdrop, 170);
        if (resume.Count > 0) { ShowHero(resume[0]); Reveal(); }

        // Then one row per library; the page is already usable while they arrive.
        var rows = await LoadLibraryRowsAsync();
        if (rows == 0 && resume.Count == 0 && !leaving.IsCancellationRequested) ShowMessage(Fr.HomeEmpty, retry: false);
    }

    /// <returns>How many rows were added.</returns>
    async Task<int> LoadLibraryRowsAsync()
    {
        IReadOnlyList<Library> libraries = [];
        if (!await Navigation.RunAsync(async () => libraries = await AppServices.GetLibrariesAsync(leaving.Token), _ => { })) return 0;
        var added = 0;
        foreach (var library in libraries)
        {
            if (leaving.IsCancellationRequested) return added;
            var query = new ItemQuery(ParentId: library.Id, SortBy: "DateCreated", Descending: true, Types: library.ItemTypes, Limit: RowSize);
            ItemPage? page = null;
            if (!await Navigation.RunAsync(async () => page = await AppServices.Client.GetItemsAsync(query, leaving.Token), _ => { })) continue;
            if (page is null || page.Items.Count == 0 || leaving.IsCancellationRequested) continue;
            AddRow(library, page.Items);
            added++;
            if (!heroShown) ShowHero(page.Items[0]); // nothing to resume: feature the newest title of the first library
            Reveal();
        }
        return added;
    }

    void AddRow(Library library, IReadOnlyList<MediaItem> items)
    {
        var cards = items.Select(i => new CardVm(i)).ToList();
        var title = new Grid { Margin = new Thickness(0, 10, 56, 0) };
        title.Children.Add(new TextBlock
        {
            Text = $"{Fr.HomeLatestIn} · {library.Name}", FontSize = 19, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextPrimary"],
        });
        var all = new HyperlinkButton { Content = Fr.SeeAll, HorizontalAlignment = HorizontalAlignment.Right, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextSecondary"] };
        all.Click += (_, _) => Navigation.OpenLibrary(library);
        title.Children.Add(all);
        var repeater = new ItemsRepeater
        {
            ItemTemplate = (DataTemplate)Resources["PosterCard"], ItemsSource = cards,
            Layout = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 16 },
        };
        var scroll = new ScrollViewer
        {
            Content = repeater, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        LibraryRows.Children.Add(title);
        LibraryRows.Children.Add(scroll);
        foreach (var c in cards) _ = LoadImageAsync(c, ImageKind.Primary, 264);
        FrameMeter.Note($"home row {library.Name} items={cards.Count}");
    }

    void Reveal()
    {
        Busy.Visibility = Visibility.Collapsed;
        PageScroll.Visibility = Visibility.Visible;
    }

    void ShowHero(MediaItem item)
    {
        heroShown = true;
        heroItem = item;
        var card = new CardVm(item);
        HeroPlaceholder.Fill = card.Placeholder;
        HeroTitle.Text = item.Name;
        HeroMeta.Text = card.Subtitle;
        _ = LoadHeroAsync(card);
    }

    async Task LoadHeroAsync(CardVm card)
    {
        var url = AppServices.Client.ImageUrl(card.Id, ImageKind.Backdrop, 720) ?? AppServices.Client.ImageUrl(card.Id, ImageKind.Primary, 720);
        try
        {
            var path = await AppServices.Images.GetPathAsync(url, leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) HeroImage.Source = CardVm.Load(path, 720);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    async Task LoadImageAsync(CardVm card, ImageKind kind, int height)
    {
        var url = AppServices.Client.ImageUrl(card.Id, kind, height) ?? AppServices.Client.ImageUrl(card.Id, ImageKind.Primary, height);
        try
        {
            var path = await AppServices.Images.GetPathAsync(url, leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) card.Image = CardVm.Load(path, height);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    void ShowMessage(string text, bool retry)
    {
        Busy.Visibility = Visibility.Collapsed;
        PageScroll.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        RetryButton.Visibility = retry ? Visibility.Visible : Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    void Card_Click(object sender, RoutedEventArgs e) => Navigation.OpenItem(((CardVm)((FrameworkElement)sender).Tag).Item);

    void HeroPlay_Click(object sender, RoutedEventArgs e)
    {
        if (heroItem is not null) Navigation.OpenItem(heroItem);
    }
}
