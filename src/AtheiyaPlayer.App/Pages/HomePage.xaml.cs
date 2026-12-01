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
    bool heroShown, loading;
    DateTime lastLoad = DateTime.MinValue;

    public HomePage()
    {
        InitializeComponent();
        HeroKicker.Text = Fr.HomeTonight.ToUpperInvariant();
        HeroPlayLabel.Text = Fr.Play;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(HeroPlay, Fr.Play);
        ResumeTitle.Text = Fr.HomeResume;
        NextUpTitle.Text = Fr.HomeNextUp;
        RowScroll.PassWheelToPage(ResumeRepeater);
        RowScroll.PassWheelToPage(NextUpRepeater);
        RowScroll.EnableMouseDrag(ResumeScroll);
        RowScroll.EnableMouseDrag(NextUpScroll);
        RetryButton.Content = Fr.Retry;
        Loaded += (_, _) => { if (Navigation.Window is { } window) window.Activated += Window_Activated; };
        Unloaded += (_, _) =>
        {
            // Also runs when a sign-out replaces the whole shell: stop listening and stop loading for a page nobody sees.
            leaving.Cancel();
            if (Navigation.Window is { } window) window.Activated -= Window_Activated;
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await LoadAsync(soft: false);

    protected override void OnNavigatedFrom(NavigationEventArgs e) => leaving.Cancel();

    /// <summary>Coming back to the window after a while: bring in what was added meanwhile, without hiding the page.</summary>
    void Window_Activated(object sender, WindowActivatedEventArgs e)
    {
        FrameMeter.Note($"home window {e.WindowActivationState} age={(DateTime.UtcNow - lastLoad).TotalSeconds:F0}s");
        if (e.WindowActivationState == WindowActivationState.Deactivated || leaving.IsCancellationRequested || !IsLoaded) return;
        if (DateTime.UtcNow - lastLoad > TimeSpan.FromSeconds(60)) _ = LoadAsync(soft: true);
    }

    /// <summary>One load at a time. A soft load (refresh) keeps the page on screen and swaps the rows when they are ready.</summary>
    async Task LoadAsync(bool soft)
    {
        if (loading) return;
        loading = true;
        try { await LoadCoreAsync(soft); }
        finally { loading = false; lastLoad = DateTime.UtcNow; }
    }

    async Task LoadCoreAsync(bool soft)
    {
        // Over the error or empty screen there is no hero to keep: reload the whole page.
        if (soft && PageScroll.Visibility != Visibility.Visible) soft = false;
        if (!soft)
        {
            MessagePanel.Visibility = Visibility.Collapsed;
            PageScroll.Visibility = Visibility.Collapsed;
            Busy.Visibility = Visibility.Visible;
            LibraryRows.Children.Clear();
            heroShown = false;
        }

        IReadOnlyList<MediaItem> resume = [];
        if (!await Navigation.RunAsync(async () => resume = await AppServices.Client.GetResumeAsync(leaving.Token), text => { if (!soft) ShowMessage(text, retry: true); })) return;
        if (leaving.IsCancellationRequested) return;

        var resumeCards = resume.Select(i => new CardVm(i)).ToList();
        ResumeTitle.Visibility = ResumeScroll.Visibility = resumeCards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Motion.Stagger(ResumeRepeater);
        ResumeRepeater.ItemsSource = resumeCards;
        foreach (var c in resumeCards) _ = LoadImageAsync(c, ImageKind.Backdrop, 170);
        if (resume.Count > 0 && !soft) { ShowHero(resume[0]); Reveal(); }

        await LoadNextUpAsync(resume);

        // Then one row per library; the page is already usable while they arrive.
        Panel target = soft ? new StackPanel { Spacing = 14 } : LibraryRows;
        var rows = await LoadLibraryRowsAsync(target, soft);
        if (leaving.IsCancellationRequested) return;
        if (soft && rows > 0)
        {
            var fresh = target.Children.ToList();
            target.Children.Clear();
            LibraryRows.Children.Clear();
            foreach (var child in fresh) LibraryRows.Children.Add(child);
        }
        if (rows == 0 && resume.Count == 0 && !soft) ShowMessage(Fr.HomeEmpty, retry: false);
    }

    /// <summary>The "Prochains épisodes" row: hidden when nothing is in progress or the call fails (it is a bonus, never an error).</summary>
    async Task LoadNextUpAsync(IReadOnlyList<MediaItem> resume)
    {
        IReadOnlyList<MediaItem> next = [];
        await Navigation.RunAsync(async () => next = await AppServices.Client.GetNextUpEpisodesAsync(RowSize, leaving.Token), _ => { });
        if (leaving.IsCancellationRequested) return;
        var cards = next.Where(n => resume.All(r => r.Id != n.Id)).Select(i => new CardVm(i)).ToList(); // an episode already in "Reprendre" is not shown twice
        NextUpTitle.Visibility = NextUpScroll.Visibility = cards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Motion.Stagger(NextUpRepeater);
        NextUpRepeater.ItemsSource = cards;
        foreach (var c in cards) _ = LoadImageAsync(c, ImageKind.Backdrop, 170);
        if (cards.Count > 0) Reveal();
    }

    /// <returns>How many rows were added.</returns>
    async Task<int> LoadLibraryRowsAsync(Panel target, bool soft)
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
            AddRow(target, library, page.Items);
            added++;
            if (!heroShown && !soft) ShowHero(page.Items[0]); // nothing to resume: feature the newest title of the first library
            Reveal();
        }
        return added;
    }

    void AddRow(Panel target, Library library, IReadOnlyList<MediaItem> items)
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
            ItemTemplate = (DataTemplate)Resources["PosterCard"], ItemsSource = cards, Margin = new Thickness(8, 12, 0, 12),
            Layout = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 16 },
        };
        Motion.Stagger(repeater);
        var scroll = new ScrollViewer
        {
            Margin = new Thickness(-8, -12, 0, -12), // reaches out where the repeater leaves room for the zoom of a card
            Content = repeater, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        RowScroll.PassWheelToPage(repeater);
        RowScroll.EnableMouseDrag(scroll);
        target.Children.Add(title);
        target.Children.Add(scroll);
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

    async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync(soft: false);

    void Card_Click(object sender, RoutedEventArgs e)
    {
        if (RowScroll.JustDragged) return; // the row was just dragged: letting go over a card is not a click
        Navigation.OpenItem(((CardVm)((FrameworkElement)sender).Tag).Item);
    }

    void HeroPlay_Click(object sender, RoutedEventArgs e)
    {
        if (heroItem is not null) Navigation.OpenItem(heroItem);
    }
}
