using System.Collections.ObjectModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.Theme;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>A library (or Favoris) as a grid of posters: filters, sort, A to Z index, loaded one page at a time. The parameter is a <see cref="Library"/>.</summary>
public sealed partial class LibraryPage : Page
{
    const int PageSize = 60;

    static readonly (string Label, string SortBy, bool Descending)[] Sorts =
    [
        (Fr.SortRecent, "DateCreated", true), (Fr.SortTitle, "SortName", false), (Fr.SortYear, "ProductionYear", true), (Fr.SortRating, "CommunityRating", true),
    ];

    CancellationTokenSource leaving = new();
    readonly ObservableCollection<CardVm> items = [];
    readonly HashSet<string> ids = [];
    readonly Dictionary<string, Button> letters = [];
    Library library = null!;
    bool isFavorites, isWatchlist, loading, onlyUnplayed, onlyFavorites;
    string? shownLibraryId;
    int total, generation, sort;
    string? genre, letter;

    public LibraryPage()
    {
        InitializeComponent();
        // Coming back from a film (the back button, the mouse's side button) finds the grid as it was: same sort, filters and scroll.
        NavigationCacheMode = NavigationCacheMode.Required;
        PosterGrid.ItemsSource = items;
        UnplayedButton.Content = Fr.FilterUnplayed;
        FavoritesButton.Content = Fr.FilterFavorites;
        RetryButton.Content = Fr.Retry;
        RandomLabel.Text = Fr.RandomTitle;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(RandomButton, Fr.RandomTitle);
        BuildAzIndex();
        BuildSortMenu();
        Highlight(GenreButton, false);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        var requested = (Library)e.Parameter;
        leaving = new CancellationTokenSource(); // the previous one was cancelled when the page was left
        Navigation.LibraryChanged += OnLibraryChanged;
        if (e.NavigationMode != NavigationMode.New && shownLibraryId == requested.Id && items.Count > 0)
        {
            foreach (var card in items.Where(c => c.Image is null)) _ = LoadPictureAsync(card); // pictures cancelled when it was left
            return;
        }
        library = requested;
        shownLibraryId = requested.Id;
        Appearance.SizePosters(PosterLayout); // here, not in the constructor: this page is kept, the size may have changed since
        // The kept page may come from another library: its filters do not follow (the sort does).
        (genre, letter, onlyUnplayed, onlyFavorites) = (null, null, false, false);
        foreach (var chip in new[] { GenreButton, UnplayedButton, FavoritesButton }) Highlight(chip, false);
        foreach (var (l, b) in letters) Highlight(b, l == "#");
        isFavorites = library.IsFavorites;
        isWatchlist = library.IsWatchlist;
        TitleText.Text = library.Name;
        GenreButton.Content = Fr.FilterGenre + " ▾";
        FavoritesButton.Visibility = isFavorites || isWatchlist ? Visibility.Collapsed : Visibility.Visible;
        var plain = isWatchlist ? Visibility.Collapsed : Visibility.Visible; // a hand-picked list has nothing to sort or filter
        GenreButton.Visibility = UnplayedButton.Visibility = SortButton.Visibility = RandomButton.Visibility = plain;
        AzIndex.Visibility = plain;
        if (!isWatchlist) _ = LoadGenresAsync();
        await ReloadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        Navigation.LibraryChanged -= OnLibraryChanged;
        Draw.Hide();
    }

    /// <summary>A favorite or a "À regarder" changed somewhere: those two lists follow it at once.</summary>
    void OnLibraryChanged() { if (isFavorites || isWatchlist) _ = ReloadAsync(); }

    /// <summary>Starts again from the first page (a filter, the sort or the letter changed).</summary>
    async Task ReloadAsync()
    {
        generation++;
        loading = false;
        items.Clear();
        ids.Clear();
        total = 0;
        MessagePanel.Visibility = Visibility.Collapsed;
        GridScroll.ChangeView(0, 0, null, true);
        await LoadMoreAsync();
    }

    async Task LoadMoreAsync()
    {
        if (loading || (items.Count > 0 && items.Count >= total)) return;
        loading = true;
        var mine = generation;
        Busy.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (isWatchlist) { await LoadWatchlistAsync(); return; }
        var query = new ItemQuery(
            ParentId: isFavorites ? null : library.Id, SortBy: Sorts[sort].SortBy, Descending: Sorts[sort].Descending,
            OnlyUnplayed: onlyUnplayed, OnlyFavorites: isFavorites || onlyFavorites, Genre: genre, NameStartsWith: letter,
            Types: library.ItemTypes, StartIndex: items.Count, Limit: PageSize);
        ItemPage? page = null;
        var ok = await Navigation.RunAsync(async () => page = await AppServices.Client.GetItemsAsync(query, leaving.Token), text => ShowMessage(text, retry: true));
        if (mine != generation) return; // a newer query replaced this one
        loading = false;
        Busy.Visibility = Visibility.Collapsed;
        if (!ok || page is null || leaving.IsCancellationRequested) return;

        total = page.Items.Count == 0 ? items.Count : page.Total; // an empty page ends the list even if the total says more
        if (items.Count == 0) Motion.Stagger(PosterGrid); // the first posters arrive one after the other
        foreach (var item in page.Items)
        {
            if (!ids.Add(item.Id)) continue; // never show a title twice
            var card = new CardVm(item);
            items.Add(card);
            _ = LoadPictureAsync(card);
        }
        CountText.Text = total == 1 ? Fr.TitleCountOne : string.Format(Fr.TitleCountMany, total);
        if (items.Count == 0) ShowMessage(isFavorites ? Fr.FavoritesEmpty + " " + Fr.FavoritesEmptyHelp : Fr.NoTitles, retry: false);
        FrameMeter.Note($"library {library.Name} items={items.Count} unique={ids.Count} total={total}");
    }

    /// <summary>"À regarder": the whole list at once, in the order it was made (newest first); titles removed from the server are skipped.</summary>
    async Task LoadWatchlistAsync()
    {
        var mine = generation;
        var wanted = AppServices.Watchlist.Ids.ToList();
        loading = false;
        if (wanted.Count == 0) { Busy.Visibility = Visibility.Collapsed; CountText.Text = ""; ShowMessage(Fr.WatchlistEmpty + " " + Fr.WatchlistEmptyHelp, retry: false); return; }
        Busy.Visibility = Visibility.Visible;
        ItemPage? page = null;
        var ok = await Navigation.RunAsync(async () => page = await AppServices.Client.GetItemsAsync(new ItemQuery(Ids: wanted, Limit: wanted.Count), leaving.Token), text => ShowMessage(text, retry: true));
        if (mine != generation) return;
        Busy.Visibility = Visibility.Collapsed;
        if (!ok || page is null || leaving.IsCancellationRequested) return;
        total = page.Items.Count;
        Motion.Stagger(PosterGrid);
        foreach (var item in page.Items.OrderBy(i => wanted.IndexOf(i.Id)))
        {
            if (!ids.Add(item.Id)) continue;
            var card = new CardVm(item);
            items.Add(card);
            _ = LoadPictureAsync(card);
        }
        CountText.Text = total == 1 ? Fr.TitleCountOne : string.Format(Fr.TitleCountMany, total);
        if (items.Count == 0) ShowMessage(Fr.WatchlistEmpty, retry: false);
    }

    async Task LoadPictureAsync(CardVm card)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(card.Id, ImageKind.Primary, Appearance.PosterPixels), leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) card.Image = CardVm.Load(path, Appearance.PosterPixels);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    void ShowMessage(string text, bool retry)
    {
        Busy.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        RetryButton.Visibility = retry ? Visibility.Visible : Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
    }

    void PosterGrid_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (args.Index >= items.Count - 12) _ = LoadMoreAsync(); // near the end: bring the next page
        // After the first layout, so a new poster appears in place instead of gliding in from the corner.
        // The glide is attached once the poster is really in the tree: earlier, the visual is replaced and the glide is lost.
        // That also means a new poster appears in place instead of gliding in from the corner.
        var element = (FrameworkElement)args.Element;
        if (element.IsLoaded) { Animations.SmoothReflow(element); return; }
        void Attach(object s, RoutedEventArgs e)
        {
            element.Loaded -= Attach;
            Animations.SmoothReflow(element);
        }
        element.Loaded += Attach;
    }

    void PosterGrid_ElementClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args) => Animations.StopSmoothReflow(args.Element);

    // ----- filters, sort, A to Z -----

    static void Highlight(Button button, bool on) => Chip.Highlight(button, on);

    async Task LoadGenresAsync()
    {
        IReadOnlyList<string> genres = [];
        if (!await Navigation.RunAsync(async () => genres = await AppServices.Client.GetGenresAsync(isFavorites ? null : library.Id, leaving.Token), _ => { })) return;
        var menu = new MenuFlyout();
        var group = Guid.NewGuid().ToString("N");
        void Add(string label, string? value)
        {
            var item = new RadioMenuFlyoutItem { Text = label, GroupName = group, IsChecked = value == genre };
            item.Click += async (_, _) =>
            {
                genre = value;
                GenreButton.Content = (value ?? Fr.FilterGenre) + " ▾";
                Highlight(GenreButton, value is not null);
                await ReloadAsync();
            };
            menu.Items.Add(item);
        }
        Add(Fr.AllGenres, null);
        foreach (var g in genres) Add(g, g);
        GenreButton.Flyout = menu;
    }

    void BuildSortMenu()
    {
        var menu = new MenuFlyout();
        var group = Guid.NewGuid().ToString("N");
        for (var i = 0; i < Sorts.Length; i++)
        {
            var index = i;
            var item = new RadioMenuFlyoutItem { Text = Sorts[i].Label, GroupName = group, IsChecked = i == sort };
            item.Click += async (_, _) =>
            {
                sort = index;
                SortButton.Content = string.Format(Fr.SortBy, Sorts[sort].Label) + " ▾";
                await ReloadAsync();
            };
            menu.Items.Add(item);
        }
        SortButton.Flyout = menu;
        SortButton.Content = string.Format(Fr.SortBy, Sorts[sort].Label) + " ▾";
    }

    void BuildAzIndex()
    {
        foreach (var label in new[] { "#" }.Concat("ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => c.ToString())))
        {
            var button = new Button
            {
                Content = label, Style = (Style)Application.Current.Resources["NavItemButton"], Padding = new Thickness(6, 1, 6, 1),
                FontSize = 11, MinWidth = 24, MinHeight = 0,
            };
            button.Click += async (_, _) =>
            {
                letter = label == "#" ? null : label; // "#" shows everything again
                foreach (var (l, b) in letters) Highlight(b, l == (letter ?? "#"));
                await ReloadAsync();
            };
            letters[label] = button;
            AzIndex.Children.Add(button);
        }
        foreach (var (l, b) in letters) Highlight(b, l == "#");
    }

    async void Unplayed_Click(object sender, RoutedEventArgs e)
    {
        onlyUnplayed = !onlyUnplayed;
        Highlight(UnplayedButton, onlyUnplayed);
        await ReloadAsync();
    }

    async void Favorites_Click(object sender, RoutedEventArgs e)
    {
        onlyFavorites = !onlyFavorites;
        Highlight(FavoritesButton, onlyFavorites);
        await ReloadAsync();
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    /// <summary>
    /// Draws a title at random in this library as a case opening: a strip of posters slows down and stops on it, then "Ouvrir" or
    /// "Relancer". "Non vus" and "Favoris" narrow the draw like they narrow the grid.
    /// </summary>
    async void Random_Click(object sender, RoutedEventArgs e) => await DrawAsync();

    bool drawWired;

    async Task DrawAsync()
    {
        if (!drawWired)
        {
            drawWired = true;
            Draw.Opened += Navigation.OpenItem;
            Draw.Reroll += async () => await DrawAsync();
        }
        RandomButton.IsEnabled = false;
        IReadOnlyList<MediaItem> pool = [];
        var ok = await Navigation.RunAsync(async () => pool = await AppServices.Client.GetRandomPoolAsync(library, onlyUnplayed, onlyFavorites, 40, leaving.Token), text => ShowMessage(text, retry: false));
        RandomButton.IsEnabled = true;
        if (!ok || leaving.IsCancellationRequested) return;
        if (pool.Count == 0) ShowMessage(Fr.NoTitles, retry: false);
        else await Draw.ShowAsync(pool);
    }
    void Card_Click(object sender, RoutedEventArgs e) => Navigation.OpenItem(((CardVm)((FrameworkElement)sender).Tag).Item);
}
