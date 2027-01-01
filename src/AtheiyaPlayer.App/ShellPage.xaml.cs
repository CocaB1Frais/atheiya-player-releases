using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Controls;
using AtheiyaPlayer_App.Pages;
using AtheiyaPlayer_App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace AtheiyaPlayer_App;

/// <summary>The signed-in frame: pill navigation on top (Accueil, Bibliothèques, Demandes, Téléchargements), the current page below.</summary>
public sealed partial class ShellPage : Page
{
    enum Section { Home, Libraries, Favorites, Watchlist, Random, Downloads, Settings }

    readonly Dictionary<Section, Button> buttons = [];
    readonly Flyout librariesFlyout = new();

    public ShellPage() : this(false) { }

    /// <param name="offline">The server could not be reached: only the downloads are shown (nothing else works, and nothing may sign the user out).</param>
    public ShellPage(bool offline)
    {
        InitializeComponent();
        SignOutItem.Text = Fr.SignOut;
        SettingsItem.Text = Fr.Settings;
        DesktopMenu.Refresh();
        VersionItem.Text = string.Format(Fr.VersionLabel, Updater.Version);
        if (!offline) _ = RefreshUpdateAsync(); // at launch, silently
        else SearchButton.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(SearchButton, Fr.Search);
        AutomationProperties.SetName(AvatarButton, Fr.Account);
        Navigation.Content = ContentFrame;
        Navigation.ToastShower = ShowToast;
        // The mouse's side buttons go back and forward, like in a browser.
        AddHandler(UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(OnPointerPressed), true);
        Navigation.LibraryOpener = ShowLibrary;
        // The player is full screen: no navigation bar over the picture.
        ContentFrame.Navigated += (_, e) =>
        {
            NavBar.Visibility = e.SourcePageType == typeof(PlayerPage) ? Visibility.Collapsed : Visibility.Visible;
            if (e.SourcePageType != typeof(PlayerPage) && e.Content is UIElement page) Motion.PageEnter(page);
        };
        Motion.InstallCardMotion(ContentFrame);
        CardMenu.Install(ContentFrame);

        Button? libraries = null;
        if (!offline)
        {
            Add(Section.Home, Fr.NavHome, () => ShowPage(Section.Home, typeof(HomePage), Fr.NavHome));
            libraries = Add(Section.Libraries, Fr.NavLibraries + " ▾", null);
        }
        // Requests (Seerr) are left out of the bar: the server's Seerr is on Plex and cannot be linked to Jellyfin accounts. The page stays in the code.
        if (!offline)
        {
            Add(Section.Favorites, Fr.NavFavorites, () => ShowPage(Section.Favorites, typeof(LibraryPage), Navigation.FavoritesLibrary));
            Add(Section.Watchlist, Fr.NavWatchlist, () => ShowPage(Section.Watchlist, typeof(LibraryPage), Navigation.WatchlistLibrary));
            Add(Section.Random, Fr.NavRandom, () => ShowPage(Section.Random, typeof(DicePage), null));
        }
        Add(Section.Downloads, Fr.NavDownloads, () => ShowPage(Section.Downloads, typeof(DownloadsPage), null));
        DownloadManager.Initialize(resume: !offline); // offline, nothing is restarted: it would only fail
        Navigation.DownloadsOpener = () => ShowPage(Section.Downloads, typeof(DownloadsPage), null);
        if (offline) { ShowPage(Section.Downloads, typeof(DownloadsPage), null); return; }

        var panel = new LibrariesPanel();
        panel.Chosen += lib => { librariesFlyout.Hide(); Navigation.OpenLibrary(lib); };
        librariesFlyout.Content = panel;
        // A flyout sizes itself to its content, so without a width the tiles would stay on one row, clipped.
        librariesFlyout.Opening += (_, _) => panel.Width = Math.Clamp(ActualWidth - 96, 360, 900);
        librariesFlyout.Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom;
        librariesFlyout.FlyoutPresenterStyle = (Style)Application.Current.Resources["GlassFlyoutPresenter"];
        libraries!.Flyout = librariesFlyout;

        _ = OpenStartPageAsync();
    }

    /// <summary>The page chosen in the settings; home when its library is gone or the server does not answer.</summary>
    async Task OpenStartPageAsync()
    {
        switch (Preferences.StartPage)
        {
            case "favorites": ShowPage(Section.Favorites, typeof(LibraryPage), Navigation.FavoritesLibrary); return;
            case "watchlist": ShowPage(Section.Watchlist, typeof(LibraryPage), Navigation.WatchlistLibrary); return;
            case "random": ShowPage(Section.Random, typeof(DicePage), null); return;
            case { Length: > 0 } id:
                Library? library = null;
                await Navigation.RunAsync(async () => library = (await AppServices.GetLibrariesAsync(CancellationToken.None)).FirstOrDefault(l => l.Id == id), _ => { });
                if (ContentFrame.Content is not null) return; // the user already went somewhere
                if (library is null) break;
                ShowLibrary(library);
                return;
        }
        ShowPage(Section.Home, typeof(HomePage), Fr.NavHome);
    }

    // Each tab is three layers: a white pill and the dark label fade in when it is chosen while the light label fades out,
    // so choosing a tab melts from one to the next instead of switching.
    readonly Dictionary<Section, (Border Pill, TextBlock Light, TextBlock Dark)> tabLayers = [];
    bool tabsShown;

    Button Add(Section section, string label, Action? onClick)
    {
        var pill = new Border { CornerRadius = new CornerRadius(18), Background = Appearance.AccentBrush, Opacity = 0 };
        var margin = new Thickness(16, 8, 16, 8);
        var light = new TextBlock { Text = label, Margin = margin, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 166, 168, 187)) };
        var dark = new TextBlock { Text = label, Margin = margin, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = Appearance.OnAccentBrush, Opacity = 0 };
        var button = new Button { Style = (Style)Application.Current.Resources["NavItemButton"], Padding = new Thickness(0), Content = new Grid { Children = { pill, light, dark } } };
        AutomationProperties.SetName(button, label.TrimEnd(' ', '▾'));
        tabLayers[section] = (pill, light, dark);
        if (onClick is not null) button.Click += (_, _) => onClick();
        buttons[section] = button;
        NavItems.Children.Add(button);
        return button;
    }

    void Highlight(Section section)
    {
        foreach (var (s, layers) in tabLayers)
        {
            var on = s == section;
            Motion.FadeTo(layers.Pill, on ? 1 : 0, tabsShown);
            Motion.FadeTo(layers.Dark, on ? 1 : 0, tabsShown);
            Motion.FadeTo(layers.Light, on ? 0 : 1, tabsShown);
        }
        tabsShown = true;
    }

    void ShowPage(Section section, Type page, object? parameter)
    {
        Highlight(section);
        ContentFrame.BackStack.Clear();
        ContentFrame.Navigate(page, parameter, new SuppressNavigationTransitionInfo());
    }

    void ShowLibrary(Library library) => ShowPage(Section.Libraries, typeof(LibraryPage), library);

    void Search_Click(object sender, RoutedEventArgs e) => Navigation.OpenSearch();

    void OnPointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        if (props.IsXButton1Pressed) { Navigation.Back(); e.Handled = true; }
        else if (props.IsXButton2Pressed) { Navigation.Forward(); e.Handled = true; }
    }

    Microsoft.UI.Dispatching.DispatcherQueueTimer? toastTimer;

    /// <summary>A short message at the bottom of the window (a favorite added, a download started); it fades away by itself.</summary>
    void ShowToast(string text)
    {
        ToastText.Text = text;
        ToastBox.Visibility = Visibility.Visible;
        Motion.Appear(ToastBox);
        toastTimer?.Stop();
        toastTimer = DispatcherQueue.CreateTimer();
        toastTimer.Interval = TimeSpan.FromMilliseconds(2400);
        toastTimer.IsRepeating = false;
        toastTimer.Tick += (_, _) => Motion.Disappear(ToastBox, () => ToastBox.Visibility = Visibility.Collapsed);
        toastTimer.Start();
    }

    void Settings_Click(object sender, RoutedEventArgs e) => ShowPage(Section.Settings, typeof(SettingsPage), null); // no tab of its own: none is lit

    bool installing;

    /// <summary>
    /// Looks for a newer version and downloads it in silence. Once it is here the bar offers to restart on it, for those who do not want
    /// to wait until they close the app. When it could not be downloaded (or the connection is paid by the megabyte), the button does it on request.
    /// </summary>
    async Task RefreshUpdateAsync()
    {
        if (installing) return; // a download is running: its progress and result stay as they are
        var newer = await Updater.CheckAsync();
        if (newer is not null && !Updater.Ready && !Updater.OnMeteredNetwork && !installing)
        {
            installing = true;
            await Updater.DownloadAsync(_ => { });
            installing = false;
        }
        UpdateItem.Visibility = newer is null ? Visibility.Collapsed : Visibility.Visible;
        UpdatePill.Visibility = newer is null ? Visibility.Collapsed : Visibility.Visible; // visible in the bar, not only in the account menu
        if (newer is null) return;
        UpdateItem.Text = string.Format(Updater.Ready ? Fr.UpdateRestart : Fr.UpdateTo, newer);
        UpdatePillText.Text = string.Format(Updater.Ready ? Fr.UpdateRestart : Fr.UpdateAvailable, newer);
    }

    void AccountMenu_Opening(object? sender, object e) => _ = RefreshUpdateAsync();

    /// <summary>
    /// Downloads the update with its progress next to the account button (the menu closes on click), then restarts into it once the
    /// player is closed, so a film is never cut. On failure the message stays in the same place.
    /// </summary>
    async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (installing) return;
        installing = true;
        UpdateItem.Visibility = Visibility.Collapsed;
        UpdatePill.Visibility = Visibility.Collapsed;
        UpdateStatus.Visibility = Visibility.Visible;
        UpdateStatus.Text = string.Format(Fr.UpdateDownloading, 0);
        var ok = Updater.Ready || await Updater.DownloadAsync(percent => DispatcherQueue.TryEnqueue(() => UpdateStatus.Text = string.Format(Fr.UpdateDownloading, percent)));
        if (!ok)
        {
            UpdateStatus.Text = Fr.UpdateFailed;
            installing = false;
            return;
        }
        UpdateStatus.Text = Fr.UpdateReady;
        while (ContentFrame.SourcePageType == typeof(PlayerPage)) await Task.Delay(1000);
        Updater.ApplyAndRestart(); // the app closes here
    }

    void SignOut_Click(object sender, RoutedEventArgs e) => Navigation.SignOutRequested?.Invoke();
}
