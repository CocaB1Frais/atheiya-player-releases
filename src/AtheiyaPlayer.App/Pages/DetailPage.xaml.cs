using System.Globalization;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Controls;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace AtheiyaPlayer_App.Pages;

/// <summary>The full detail page of a film or episode. The navigation parameter is the item id.</summary>
public sealed partial class DetailPage : Page
{
    static readonly Brush Light = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 232, 234, 245));

    readonly CancellationTokenSource leaving = new();
    readonly WrapPanel metaPanel = new() { HorizontalSpacing = 12, VerticalSpacing = 8 };
    readonly WrapPanel tagPanel = new() { HorizontalSpacing = 8, VerticalSpacing = 8 };
    readonly TextBlock playLabel = new() { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    readonly Button playButton, restartButton, playedButton, favoriteButton, moreButton, downloadButton, watchlistButton;
    readonly Action refreshWatchlist;
    readonly FontIcon downloadIcon = new() { Glyph = "", FontSize = 18 };
    readonly ProgressRing downloadRing = new() { Width = 32, Height = 32, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Foreground = Appearance.AccentBrush };
    readonly ComboBox qualityBox = new() { MinWidth = 220, CornerRadius = new CornerRadius(14) };
    readonly ComboBox audioBox = new() { MinWidth = 220, CornerRadius = new CornerRadius(14) };
    readonly ComboBox subtitleBox = new() { MinWidth = 220, CornerRadius = new CornerRadius(14) };
    readonly StackPanel videoField, audioField, subtitleField;
    readonly TextBlock videoText = new() { VerticalAlignment = VerticalAlignment.Center };
    string itemId = "";
    ItemDetail? detail;
    bool isFavorite, isPlayed, glideAttached;

    public DetailPage()
    {
        InitializeComponent();
        RowScroll.PassWheelToPage(CastRepeater);
        RowScroll.PassWheelToPage(SimilarRepeater);
        RowScroll.EnableMouseDrag(CastScroll);
        RowScroll.EnableMouseDrag(SimilarScroll);
        SynopsisTitle.Text = Fr.Synopsis;
        InfosTitle.Text = Fr.InfosTitle;
        CastTitle.Text = Fr.CastTitle;
        SimilarTitle.Text = Fr.SimilarTitle;
        RetryButton.Content = Fr.Retry;
        AutomationProperties.SetName(BackButton, Fr.Back);

        playButton = new Button { Style = AppStyle("PillButton"), MinWidth = 170, Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new FontIcon { Glyph = "", FontSize = 16 }, playLabel } } };
        playButton.Click += (_, _) => PlayFrom(detail?.ResumePercent ?? 0);
        restartButton = Round("", Fr.Restart, (_, _) => PlayFrom(0));
        playedButton = Round("", Fr.MarkPlayed, Played_Click);
        favoriteButton = Round("", Fr.AddFavorite, Favorite_Click);
        (watchlistButton, refreshWatchlist) = WatchlistButton.Create(() => itemId);
        downloadButton = Round("", Fr.DownloadStart, Download_Click);
        downloadButton.Content = new Grid { Children = { downloadIcon, downloadRing } };
        moreButton = Round("", Fr.More, (_, _) => { });
        var open = new MenuFlyoutItem { Text = Fr.OpenInJellyfin };
        open.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri($"{AppServices.ServerUrl}/web/index.html#/details?id={Uri.EscapeDataString(itemId)}"));
        moreButton.Flyout = new MenuFlyout { Items = { open } };

        MetaHost.Content = metaPanel;
        ActionsHost.Content = Wrap(10, 10, playButton, restartButton, playedButton, favoriteButton, watchlistButton, downloadButton, moreButton);
        TagsHost.Content = tagPanel;
        videoField = Field(Fr.VideoField, new Border { Padding = new Thickness(14, 9, 14, 9), CornerRadius = new CornerRadius(14), MinWidth = 220, Background = Brush("FieldBrush"), Child = videoText });
        var qualityField = Field(Fr.Quality, qualityBox);
        audioField = Field(Fr.Audio, audioBox);
        subtitleField = Field(Fr.Subtitles, subtitleBox);
        SelectorsHost.Content = Wrap(14, 12, videoField, qualityField, audioField, subtitleField);

        foreach (var label in new[] { Fr.QualityAuto, StreamQualities.Original.Label, StreamQualities.P1080.Label, StreamQualities.P720.Label, StreamQualities.P480.Label })
            qualityBox.Items.Add(new ComboBoxItem { Content = label });
        qualityBox.SelectedIndex = StreamQualities.All.ToList().FindIndex(q => q.Key == Preferences.Quality) + 1; // 0 = automatic, else the quality set for every video
    }

    static Style AppStyle(string key) => (Style)Application.Current.Resources[key];

    static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Items that move to the next line when the page is narrow, so nothing is ever cut off.</summary>
    static WrapPanel Wrap(double columnGap, double rowGap, params UIElement[] items)
    {
        var panel = new WrapPanel { HorizontalSpacing = columnGap, VerticalSpacing = rowGap };
        foreach (var item in items) panel.Children.Add(item);
        return panel;
    }

    static StackPanel Field(string header, UIElement control) => new()
    {
        Spacing = 4,
        Children = { new TextBlock { Text = header, FontSize = 12, Foreground = Brush("TextSecondary") }, control },
    };

    static Button Round(string glyph, string name, RoutedEventHandler click)
    {
        var button = new Button
        {
            Style = AppStyle("GhostPillButton"), Width = 46, Height = 46, Padding = new Thickness(0), CornerRadius = new CornerRadius(23),
            Content = new FontIcon { Glyph = glyph, FontSize = 18 },
        };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += click;
        return button;
    }

    static Border Badge(string text, bool green = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (green) row.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 48, 209, 88)), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = text, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        return new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3, 10, 3), Background = Brush("FieldBrush"), BorderBrush = Brush("GlassBorder"), BorderThickness = new Thickness(1), Child = row };
    }

    static TextBlock Text(string text, Brush? brush = null) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = brush ?? Light };

    // ----- loading -----

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        itemId = (string)e.Parameter;
        DownloadManager.Changed += ShowDownload;
        await LoadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        DownloadManager.Changed -= ShowDownload;
    }

    async Task LoadAsync()
    {
        MessagePanel.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        ItemDetail? d = null;
        if (!await Navigation.RunAsync(async () => d = await AppServices.Client.GetDetailAsync(itemId, leaving.Token), ShowMessage)) return;
        if (d is null || leaving.IsCancellationRequested) return;
        detail = d;
        Render(d);
        Busy.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Visible;
        Motion.Cascade(PosterBox, TitleText, OriginalText, TaglineText, MetaHost, ActionsHost, SelectorsHost, SynopsisPanel, InfosPanel, CastSection);
        AttachGlide();
        _ = LoadPicturesAsync(d);
        _ = LoadSimilarAsync(d);
    }

    void ShowMessage(string text)
    {
        Busy.Visibility = Visibility.Collapsed;
        ContentScroll.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        MessagePanel.Visibility = Visibility.Visible;
    }

    void Render(ItemDetail d)
    {
        TitleText.Text = d.Name;
        Show(OriginalText, d.OriginalTitle is { Length: > 0 } o && o != d.Name ? o : null);
        Show(TaglineText, d.Tagline);

        // The line of facts: year, length, classification, ratings, end time, languages, play method, video.
        metaPanel.Children.Clear();
        if (d.Year is not null) metaPanel.Children.Add(Text(d.Year));
        if (d.RuntimeMinutes is { } min) metaPanel.Children.Add(Text(min >= 60 ? string.Format(Fr.RuntimeHoursMinutes, min / 60, min % 60) : string.Format(Fr.RuntimeMinutes, min)));
        if (d.OfficialRating is { Length: > 0 } rating)
            metaPanel.Children.Add(new Border { BorderBrush = Light, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Child = new TextBlock { Text = rating, FontSize = 12 } });
        if (d.CommunityRating is { } stars)
            metaPanel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { new FontIcon { Glyph = "", FontSize = 14, Foreground = Light }, Text(stars.ToString("0.0", CultureInfo.CurrentCulture)) } });
        if (d.CriticRating is { } critics) metaPanel.Children.Add(Text(string.Format(Fr.CriticsPercent, (int)critics)));
        if (d.RuntimeMinutes is { } total)
            metaPanel.Children.Add(Text(string.Format(Fr.EndsAt, DateTime.Now.AddMinutes(total * (1 - (d.ResumePercent ?? 0) / 100))), Brush("TextSecondary")));
        foreach (var language in d.Audio.Select(t => t.Language).Where(l => !string.IsNullOrEmpty(l)).Distinct()) metaPanel.Children.Add(Badge(language!));
        if (d.DirectPlayable) metaPanel.Children.Add(Badge(Fr.DirectPlay, green: true));
        if (d.Video is not null) metaPanel.Children.Add(Badge(d.Video));

        // Buttons.
        var playable = d.MediaSourceId.Length > 0; // not Direct Play: the server converts (Auto picks 1080p)
        playButton.IsEnabled = playable;
        playLabel.Text = d.ResumePercent > 1 ? Fr.Resume : Fr.Play;
        AutomationProperties.SetName(playButton, playLabel.Text);
        restartButton.Visibility = playable && d.ResumePercent > 1 ? Visibility.Visible : Visibility.Collapsed;
        SetPlayed(d.Played);
        SetFavorite(d.IsFavorite);
        ShowDownload();
        refreshWatchlist();
        Show(NoteText, playable ? null : Fr.NoPlayableFile);

        // Choices.
        videoText.Text = d.Video ?? "—";
        videoField.Visibility = d.Video is null ? Visibility.Collapsed : Visibility.Visible;
        qualityBox.IsEnabled = playable;
        FillTracks(audioBox, audioField, d.Audio, withNone: false, Preferences.AudioFor(d));
        FillTracks(subtitleBox, subtitleField, d.Subtitles, withNone: true, Preferences.SubtitleFor(d));

        // Synopsis, tags, facts.
        Show(OverviewText, d.Overview);
        tagPanel.Children.Clear();
        foreach (var tag in (d.Tags ?? []).Take(14)) tagPanel.Children.Add(new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), Background = Brush("FieldBrush"), BorderBrush = Brush("GlassBorder"), BorderThickness = new Thickness(1), Child = new TextBlock { Text = tag, FontSize = 12, Foreground = Brush("TextSecondary") } });
        InfoRows.Children.Clear();
        var people = d.People ?? [];
        AddInfo(Fr.Director, string.Join(", ", people.Where(p => p.Type == "Director").Select(p => p.Name)));
        AddInfo(Fr.Writer, string.Join(", ", people.Where(p => p.Type == "Writer").Select(p => p.Name)));
        AddInfo(Fr.StudiosLabel, string.Join(", ", d.Studios ?? []));
        AddInfo(Fr.GenreLabel, string.Join(", ", d.Genres ?? []));
        AddLinks(d.Links ?? []);
        InfosPanel.Visibility = InfoRows.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Cast: actors first, then the crew.
        var cast = people.OrderBy(p => p.Type == "Actor" ? 0 : 1).Take(30).Select(p => new PersonVm(p)).ToList();
        CastRepeater.ItemsSource = cast;
        CastSection.Visibility = cast.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var person in cast) _ = LoadPersonAsync(person);

        var placeholder = new CardVm(new MediaItem(d.Id, d.Name, d.Year, "", null)).Placeholder;
        BackdropPlaceholder.Fill = placeholder;
        PosterPlaceholder.Fill = placeholder;
    }

    static void Show(TextBlock block, string? text)
    {
        block.Text = text ?? "";
        block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    void AddInfo(string label, string value)
    {
        if (value.Length == 0) return;
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = label, Foreground = Brush("TextSecondary") });
        var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, Foreground = Light };
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        InfoRows.Children.Add(row);
    }

    void AddLinks(IReadOnlyList<ExternalLink> links)
    {
        // Only web addresses: the server's text must never launch another kind of link.
        var valid = links.Where(l => Uri.TryCreate(l.Url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)).ToList();
        if (valid.Count == 0) return;
        var buttons = valid.Select(l => (UIElement)new HyperlinkButton { Content = l.Name, NavigateUri = new Uri(l.Url), Padding = new Thickness(0) }).ToArray();
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = Fr.LinksLabel, Foreground = Brush("TextSecondary") });
        var flow = Wrap(14, 4, buttons);
        Grid.SetColumn(flow, 1);
        row.Children.Add(flow);
        InfoRows.Children.Add(row);
    }

    // The tag is the server's stream index (null = none), what the player and the converted stream need.
    static void FillTracks(ComboBox box, UIElement field, IReadOnlyList<Track> tracks, bool withNone, int? selected)
    {
        box.Items.Clear();
        if (withNone) box.Items.Add(new ComboBoxItem { Content = Fr.NoSubtitles, Tag = null });
        foreach (var t in tracks) box.Items.Add(new ComboBoxItem { Content = t.Label, Tag = t.Index });
        field.Visibility = tracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed; // nothing to choose: hide it
        // The track the language preference (or the server's default) picks; "Aucun" when it is null.
        var index = selected is { } i ? tracks.ToList().FindIndex(t => t.Index == i) : -1;
        box.SelectedIndex = index < 0 ? 0 : index + (withNone ? 1 : 0);
    }

    async Task LoadPicturesAsync(ItemDetail d)
    {
        var client = AppServices.Client;
        try
        {
            var backdrop = await AppServices.Images.GetPathAsync(client.ImageUrl(d.Id, ImageKind.Backdrop, 720) ?? client.ImageUrl(d.Id, ImageKind.Primary, 720), leaving.Token);
            if (backdrop is not null && !leaving.IsCancellationRequested) BackdropImage.Source = CardVm.Load(backdrop, 720);
            var poster = await AppServices.Images.GetPathAsync(client.ImageUrl(d.Id, ImageKind.Primary, 405), leaving.Token);
            if (poster is null || leaving.IsCancellationRequested) return;
            PosterImage.Source = CardVm.Load(poster, 405);
            await Appearance.TintAsync(poster, TintBack, PictureShade, TintFade, leaving.Token);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    async Task LoadPersonAsync(PersonVm person)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.PersonImageUrl(person.Person, 200), leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) person.Image = CardVm.Load(path, 200);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    async Task LoadSimilarAsync(ItemDetail d)
    {
        IReadOnlyList<MediaItem> similar = [];
        if (!await Navigation.RunAsync(async () => similar = await AppServices.Client.GetSimilarAsync(d.Id, leaving.Token), _ => { })) return;
        if (leaving.IsCancellationRequested || similar.Count == 0) return;
        var cards = similar.Select(i => new CardVm(i)).ToList();
        SimilarRepeater.ItemsSource = cards;
        SimilarSection.Visibility = Visibility.Visible;
        foreach (var card in cards) _ = LoadSimilarPictureAsync(card);
    }

    async Task LoadSimilarPictureAsync(CardVm card)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(card.Id, ImageKind.Primary, 300), leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) card.Image = CardVm.Load(path, 300);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    /// <summary>The blocks glide when the window is resized. Attached after the first layout: before it, the animation is lost.</summary>
    void AttachGlide()
    {
        if (glideAttached) return;
        void Attach(object? s, object e)
        {
            ContentScroll.LayoutUpdated -= Attach;
            glideAttached = true;
            foreach (var block in new UIElement[] { PosterBox, InfoPanel, SynopsisPanel, InfosPanel }) Animations.SmoothReflow(block);
        }
        ContentScroll.LayoutUpdated += Attach;
    }

    // ----- actions -----

    void PlayFrom(double percent)
    {
        if (detail is not { } d) return;
        var quality = qualityBox.SelectedIndex <= 0 ? StreamQualities.Auto(d.DirectPlayable) : StreamQualities.All[qualityBox.SelectedIndex - 1];
        Navigation.Open(typeof(PlayerPage), new PlayerArgs(d, quality, TagOf(audioBox), TagOf(subtitleBox), percent));
    }

    static int? TagOf(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag as int?;

    /// <summary>The download button: a plain arrow, a ring that fills while it downloads, a white check once the title is on the PC.</summary>
    void ShowDownload()
    {
        if (detail is not { } d) return;
        var entry = DownloadManager.Find(d.Id);
        var done = entry?.State == DownloadState.Done;
        if (done && downloadIcon.Glyph != "" && downloadRing.Visibility == Visibility.Visible) Motion.Pop(downloadButton); // it just finished while the page was open
        var active = entry is not null && !done;
        downloadButton.IsEnabled = entry is not null || d.MediaSourceId.Length > 0;
        downloadIcon.Glyph = done ? "" : "";
        downloadRing.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        downloadRing.IsIndeterminate = active && (entry!.TotalBytes == 0 || entry.State is DownloadState.Queued && !DownloadManager.IsRunning(d.Id));
        if (!downloadRing.IsIndeterminate) downloadRing.Value = entry?.Percent ?? 0;
        downloadButton.Background = done ? Appearance.AccentBrush : Brush("FieldBrush");
        downloadButton.Foreground = done ? Appearance.OnAccentBrush : Light;
        var name = done ? Fr.DownloadSeeDone : active ? Fr.DownloadInProgress : Fr.DownloadStart;
        AutomationProperties.SetName(downloadButton, name);
        ToolTipService.SetToolTip(downloadButton, name);
    }

    void Download_Click(object sender, RoutedEventArgs e)
    {
        if (detail is not { } d) return;
        if (DownloadManager.Find(d.Id) is not null) Navigation.OpenDownloads(); // already there: show where
        else _ = DownloadManager.AddAsync(d);
    }

    void SetPlayed(bool played)
    {
        isPlayed = played;
        playedButton.Background = played ? Appearance.AccentBrush : Brush("FieldBrush");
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
        SetFavorite(want); // at once; undone if the server refuses
        if (want) Motion.Pop(favoriteButton); // the heart swells when filled
        StatusText.Visibility = Visibility.Collapsed;
        if (!await Navigation.RunAsync(() => AppServices.Client.SetFavoriteAsync(itemId, want, leaving.Token), _ => { })) { SetFavorite(!want); Show(StatusText, Fr.ActionFailed); }
    }

    async void Played_Click(object sender, RoutedEventArgs e)
    {
        var want = !isPlayed;
        SetPlayed(want);
        if (want) Motion.Pop(playedButton);
        StatusText.Visibility = Visibility.Collapsed;
        if (!await Navigation.RunAsync(() => AppServices.Client.SetPlayedAsync(itemId, want, leaving.Token), _ => { })) { SetPlayed(!want); Show(StatusText, Fr.ActionFailed); }
    }

    void Similar_Click(object sender, RoutedEventArgs e)
    {
        if (RowScroll.JustDragged) return;
        Navigation.OpenItem(((CardVm)((FrameworkElement)sender).Tag).Item);
    }

    async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    void Back_Click(object sender, RoutedEventArgs e) => Navigation.Back();
}
