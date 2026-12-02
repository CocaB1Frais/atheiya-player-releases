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
    enum Section { Home, Libraries, Favorites, Watchlist, Random, Downloads }

    readonly Dictionary<Section, Button> buttons = [];
    readonly Flyout librariesFlyout = new();

    public ShellPage() : this(false) { }

    /// <param name="offline">The server could not be reached: only the downloads are shown (nothing else works, and nothing may sign the user out).</param>
    public ShellPage(bool offline)
    {
        InitializeComponent();
        SignOutItem.Text = Fr.SignOut;
        AnimationsItem.Text = Fr.AnimationsLabel;
        AnimationsItem.IsChecked = Animations.Enabled;
        DesktopMenuItem.Text = Fr.DesktopMenuLabel;
        DesktopMenuItem.IsChecked = DesktopMenu.Enabled;
        DesktopMenu.Refresh();
        BuildLanguageMenu(AudioLanguageMenu, Fr.AudioLanguageLabel, withNone: false, () => Preferences.AudioLanguage, Preferences.SaveAudioLanguage);
        BuildLanguageMenu(SubtitleLanguageMenu, Fr.SubtitleLanguageLabel, withNone: true, () => Preferences.SubtitleLanguage, Preferences.SaveSubtitleLanguage);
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

        ShowPage(Section.Home, typeof(HomePage), Fr.NavHome);
    }

    // Each tab is three layers: a white pill and the dark label fade in when it is chosen while the light label fades out,
    // so choosing a tab melts from one to the next instead of switching.
    readonly Dictionary<Section, (Border Pill, TextBlock Light, TextBlock Dark)> tabLayers = [];
    bool tabsShown;

    Button Add(Section section, string label, Action? onClick)
    {
        var pill = new Border { CornerRadius = new CornerRadius(18), Background = new SolidColorBrush(Microsoft.UI.Colors.White), Opacity = 0 };
        var margin = new Thickness(16, 8, 16, 8);
        var light = new TextBlock { Text = label, Margin = margin, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 166, 168, 187)) };
        var dark = new TextBlock { Text = label, Margin = margin, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17)), Opacity = 0 };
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

    void Animations_Click(object sender, RoutedEventArgs e) => Animations.SetEnabled(AnimationsItem.IsChecked);

    bool installing;

    /// <summary>Shows "Mettre à jour vers x" in the account menu when a newer version is published; nothing otherwise.</summary>
    async Task RefreshUpdateAsync()
    {
        if (installing) return; // a download is running: its progress and result stay as they are
        var newer = await Updater.CheckAsync();
        UpdateItem.Visibility = newer is null ? Visibility.Collapsed : Visibility.Visible;
        UpdatePill.Visibility = newer is null ? Visibility.Collapsed : Visibility.Visible; // visible in the bar, not only in the account menu
        if (newer is not null) { UpdateItem.Text = string.Format(Fr.UpdateTo, newer); UpdatePillText.Text = string.Format(Fr.UpdateAvailable, newer); }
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
        var ok = await Updater.DownloadAsync(percent => DispatcherQueue.TryEnqueue(() => UpdateStatus.Text = string.Format(Fr.UpdateDownloading, percent)));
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

    /// <summary>A submenu of radio items: automatic, the languages, and for subtitles "Aucun". The choice is saved on click.</summary>
    static void BuildLanguageMenu(MenuFlyoutSubItem menu, string title, bool withNone, Func<string> current, Action<string> save)
    {
        menu.Text = title;
        var group = Guid.NewGuid().ToString("N");
        var choices = new List<(string Key, string Label)> { ("", Fr.LangAuto) };
        if (withNone) choices.Add((Languages.None, Fr.NoSubtitles));
        choices.AddRange([("fr", Fr.LangFrench), ("en", Fr.LangEnglish), ("ja", Fr.LangJapanese)]);
        foreach (var (key, label) in choices)
        {
            var item = new RadioMenuFlyoutItem { Text = label, GroupName = group, IsChecked = key == current() };
            item.Click += (_, _) => save(key);
            menu.Items.Add(item);
        }
    }

    void DesktopMenu_Click(object sender, RoutedEventArgs e) => DesktopMenu.SetEnabled(DesktopMenuItem.IsChecked);

    void SignOut_Click(object sender, RoutedEventArgs e) => Navigation.SignOutRequested?.Invoke();
}
