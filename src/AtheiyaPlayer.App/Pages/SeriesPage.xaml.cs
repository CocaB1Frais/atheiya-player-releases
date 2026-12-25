using System.Globalization;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Controls;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.Theme;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>A series: header, seasons as chips, the episodes of the chosen season. The navigation parameter is the series id.</summary>
public sealed partial class SeriesPage : Page
{
    static readonly Brush Light = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 232, 234, 245));

    readonly CancellationTokenSource leaving = new();
    readonly WrapPanel metaPanel = new() { HorizontalSpacing = 12, VerticalSpacing = 8 };
    readonly WrapPanel seasonPanel = new() { HorizontalSpacing = 8, VerticalSpacing = 8 };
    readonly TextBlock playLabel = new() { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    readonly Button playButton, playedButton, favoriteButton, watchlistButton;
    readonly Action refreshWatchlist;
    readonly Dictionary<int, Button> seasonButtons = [];
    string seriesId = "";
    Episode? playTarget;
    int selectionToken;
    bool isFavorite, isPlayed;

    public SeriesPage()
    {
        InitializeComponent();
        RetryButton.Content = Fr.Retry;
        NoEpisodesText.Text = Fr.NoEpisodes;
        AutomationProperties.SetName(BackButton, Fr.Back);
        playButton = new Button
        {
            Style = (Style)Application.Current.Resources["PillButton"], MinWidth = 190, Visibility = Visibility.Collapsed,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new FontIcon { Glyph = "", FontSize = 16 }, playLabel } },
        };
        playButton.Click += async (_, _) => { if (playTarget is { } target) await PlayAsync(target); };
        playedButton = Round("", Fr.MarkPlayed, Played_Click);
        favoriteButton = Round("", Fr.AddFavorite, Favorite_Click);
        MetaHost.Content = metaPanel;
        var actions = new WrapPanel { HorizontalSpacing = 10, VerticalSpacing = 10 };
        actions.Children.Add(playButton);
        actions.Children.Add(playedButton);
        actions.Children.Add(favoriteButton);
        (watchlistButton, refreshWatchlist) = Controls.WatchlistButton.Create(() => seriesId);
        actions.Children.Add(watchlistButton);
        ActionsHost.Content = actions;
        SeasonsHost.Content = seasonPanel;
    }

    static Button Round(string glyph, string name, RoutedEventHandler click)
    {
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["GhostPillButton"], Width = 46, Height = 46, Padding = new Thickness(0),
            CornerRadius = new CornerRadius(23), Content = new FontIcon { Glyph = glyph, FontSize = 18 },
        };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += click;
        return button;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        seriesId = (string)e.Parameter;
        DownloadManager.Changed += RefreshDownloads;
        await LoadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        DownloadManager.Changed -= RefreshDownloads;
    }

    List<EpisodeVm> episodeRows = [];

    void RefreshDownloads() { foreach (var row in episodeRows) row.RefreshDownload(); }

    /// <summary>Queues the episode (its tracks are read first, so it can be played later with no server), or shows where it is.</summary>
    async void EpisodeDownload_Click(object sender, RoutedEventArgs e)
    {
        var episode = ((EpisodeVm)((FrameworkElement)sender).Tag).Episode;
        if (DownloadManager.Find(episode.Id) is not null) { Navigation.OpenDownloads(); return; }
        StatusText.Visibility = Visibility.Collapsed;
        ItemDetail? detail = null;
        if (!await Navigation.RunAsync(async () => detail = await AppServices.Client.GetDetailAsync(episode.Id, leaving.Token), text => Show(StatusText, text)) || detail is null) return;
        if (detail.MediaSourceId.Length == 0) { Show(StatusText, Fr.DownloadNoFile); return; }
        await DownloadManager.AddAsync(detail);
    }

    async Task LoadAsync()
    {
        MessagePanel.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        var client = AppServices.Client;
        ItemDetail? series = null;
        IReadOnlyList<Season> seasons = [];
        Episode? next = null;
        var ok = await Navigation.RunAsync(async () =>
        {
            var detail = client.GetDetailAsync(seriesId, leaving.Token);
            var seasonList = client.GetSeasonsAsync(seriesId, leaving.Token);
            var nextUp = client.GetNextUpAsync(seriesId, leaving.Token);
            await Task.WhenAll(detail, seasonList, nextUp);
            (series, seasons, next) = (detail.Result, seasonList.Result, nextUp.Result);
        }, ShowMessage);
        if (!ok || series is null || leaving.IsCancellationRequested) return;

        Render(series, seasons, next);
        Busy.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Visible;
        _ = LoadBackdropAsync(series);

        // Open on the season being watched; otherwise the first real season (not the specials).
        var start = seasons.FirstOrDefault(s => next is not null && s.Number == next.Season) ?? seasons.FirstOrDefault(s => s.Number > 0) ?? seasons.FirstOrDefault();
        if (start is null) { ShowEpisodes([]); return; }
        await SelectSeasonAsync(start);
    }

    void Render(ItemDetail series, IReadOnlyList<Season> seasons, Episode? next)
    {
        TitleText.Text = series.Name;
        metaPanel.Children.Clear();
        if (series.Year is not null) metaPanel.Children.Add(Text(series.Year));
        var count = seasons.Count(s => s.Number > 0);
        if (count > 0) metaPanel.Children.Add(Text(count == 1 ? Fr.SeasonCountOne : string.Format(Fr.SeasonCountMany, count)));
        if (series.CommunityRating is { } stars)
            metaPanel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { new FontIcon { Glyph = "", FontSize = 14, Foreground = Light }, Text(stars.ToString("0.0", CultureInfo.CurrentCulture)) } });
        if (series.OfficialRating is { Length: > 0 } rating)
            metaPanel.Children.Add(new Border { BorderBrush = Light, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Child = new TextBlock { Text = rating, FontSize = 12 } });
        foreach (var genre in (series.Genres ?? []).Take(4)) metaPanel.Children.Add(Text(genre, (Brush)Application.Current.Resources["TextSecondary"]));

        OverviewText.Text = series.Overview ?? "";
        OverviewText.Visibility = string.IsNullOrEmpty(series.Overview) ? Visibility.Collapsed : Visibility.Visible;
        SetPlayed(series.Played);
        SetFavorite(series.IsFavorite);
        refreshWatchlist();
        SetPlayTarget(next);

        seasonPanel.Children.Clear();
        seasonButtons.Clear();
        foreach (var season in seasons)
        {
            var chip = new Button { Style = (Style)Application.Current.Resources["ChipButton"], Content = season.Name, Padding = new Thickness(18, 8, 18, 8) };
            chip.Click += async (_, _) => await SelectSeasonAsync(season);
            seasonButtons[season.Number] = chip;
            seasonPanel.Children.Add(chip);
            Chip.Highlight(chip, false);
        }
        BackdropPlaceholder.Fill = new CardVm(new MediaItem(series.Id, series.Name, null, "Series", null)).Placeholder;
    }

    static TextBlock Text(string text, Brush? brush = null) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = brush ?? Light };

    void SetPlayTarget(Episode? episode)
    {
        playTarget = episode;
        playButton.Visibility = episode is null ? Visibility.Collapsed : Visibility.Visible;
        if (episode is null) return;
        playLabel.Text = string.Format(episode.ResumePercent > 1 ? Fr.ResumeEpisode : Fr.PlayEpisode, episode.Season, episode.Number);
        AutomationProperties.SetName(playButton, playLabel.Text);
    }

    async Task SelectSeasonAsync(Season season)
    {
        var mine = ++selectionToken; // a quicker click on another season replaces this one
        foreach (var (number, chip) in seasonButtons) Chip.Highlight(chip, number == season.Number);
        EpisodesBusy.IsActive = true;
        EpisodesBusy.Visibility = Visibility.Visible;
        NoEpisodesText.Visibility = Visibility.Collapsed;
        IReadOnlyList<Episode> episodes = [];
        var ok = await Navigation.RunAsync(async () => episodes = await AppServices.Client.GetEpisodesAsync(seriesId, season.Id, leaving.Token), text => Show(StatusText, text));
        if (mine != selectionToken || leaving.IsCancellationRequested) return;
        EpisodesBusy.IsActive = false;
        EpisodesBusy.Visibility = Visibility.Collapsed;
        if (!ok) return;
        ShowEpisodes(episodes);
        // Never started: "Lecture" starts the first episode of the first real season.
        if (playTarget is null && episodes.Count > 0 && season.Number > 0 && !seasonButtons.Keys.Any(n => n > 0 && n < season.Number)) SetPlayTarget(episodes[0]);
    }

    void ShowEpisodes(IReadOnlyList<Episode> episodes)
    {
        var rows = episodes.Select(e => new EpisodeVm(e)).ToList();
        episodeRows = rows;
        Motion.Stagger(EpisodesRepeater);
        EpisodesRepeater.ItemsSource = rows;
        NoEpisodesText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var row in rows) _ = LoadThumbnailAsync(row);
        FrameMeter.Note($"series {TitleText.Text} seasons={seasonButtons.Count} episodes={rows.Count}");
    }

    async Task LoadThumbnailAsync(EpisodeVm row)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(row.Episode.Id, ImageKind.Primary, 160), leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) row.Image = CardVm.Load(path, 160);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    async Task LoadBackdropAsync(ItemDetail series)
    {
        var client = AppServices.Client;
        try
        {
            var path = await AppServices.Images.GetPathAsync(client.ImageUrl(series.Id, ImageKind.Backdrop, 720) ?? client.ImageUrl(series.Id, ImageKind.Primary, 720), leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) BackdropImage.Source = CardVm.Load(path, 720);
            var poster = await AppServices.Images.GetPathAsync(client.ImageUrl(series.Id, ImageKind.Primary, 405), leaving.Token);
            if (poster is not null) await Appearance.TintAsync(poster, TintBack, PictureShade, TintFade, leaving.Token);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    /// <summary>Starts an episode straight away with its default tracks, at its resume point.</summary>
    async Task PlayAsync(Episode episode)
    {
        StatusText.Visibility = Visibility.Collapsed;
        ItemDetail? detail = null;
        if (!await Navigation.RunAsync(async () => detail = await AppServices.Client.GetDetailAsync(episode.Id, leaving.Token), text => Show(StatusText, text)) || detail is null) return;
        if (detail.MediaSourceId.Length == 0) { Show(StatusText, Fr.NoPlayableFile); return; }
        Navigation.Open(typeof(PlayerPage), new PlayerArgs(detail, Preferences.QualityFor(detail), Preferences.AudioFor(detail), Preferences.SubtitleFor(detail), episode.ResumePercent ?? 0));
    }

    static void Show(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = Visibility.Visible;
    }

    void SetPlayed(bool played)
    {
        isPlayed = played;
        playedButton.Background = played ? Appearance.AccentBrush : (Brush)Application.Current.Resources["FieldBrush"];
        playedButton.Foreground = played ? Appearance.OnAccentBrush : Light;
        var name = played ? Fr.MarkUnplayed : Fr.MarkPlayed;
        AutomationProperties.SetName(playedButton, name);
        ToolTipService.SetToolTip(playedButton, name);
    }

    void SetFavorite(bool favorite)
    {
        isFavorite = favorite;
        ((FontIcon)favoriteButton.Content).Glyph = favorite ? "" : "";
        favoriteButton.Foreground = favorite ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 107, 138)) : Light;
        var name = favorite ? Fr.RemoveFavorite : Fr.AddFavorite;
        AutomationProperties.SetName(favoriteButton, name);
        ToolTipService.SetToolTip(favoriteButton, name);
    }

    async void Favorite_Click(object sender, RoutedEventArgs e)
    {
        var want = !isFavorite;
        SetFavorite(want);
        if (want) Motion.Pop(favoriteButton);
        StatusText.Visibility = Visibility.Collapsed;
        if (!await Navigation.RunAsync(() => AppServices.Client.SetFavoriteAsync(seriesId, want, leaving.Token), _ => { })) { SetFavorite(!want); Show(StatusText, Fr.ActionFailed); }
    }

    async void Played_Click(object sender, RoutedEventArgs e)
    {
        var want = !isPlayed;
        SetPlayed(want);
        if (want) Motion.Pop(playedButton);
        StatusText.Visibility = Visibility.Collapsed;
        if (!await Navigation.RunAsync(() => AppServices.Client.SetPlayedAsync(seriesId, want, leaving.Token), _ => { })) { SetPlayed(!want); Show(StatusText, Fr.ActionFailed); }
    }

    void Episode_Click(object sender, RoutedEventArgs e) => Navigation.OpenItem(((EpisodeVm)((FrameworkElement)sender).Tag).Item);

    void ShowMessage(string text)
    {
        Busy.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        MessagePanel.Visibility = Visibility.Visible;
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    void Back_Click(object sender, RoutedEventArgs e) => Navigation.Back();
}
