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
    enum Section { Home, Libraries, Requests, Downloads }

    readonly Dictionary<Section, Button> buttons = [];
    readonly Flyout librariesFlyout = new();

    public ShellPage()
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
        _ = RefreshUpdateAsync(); // at launch, silently
        AutomationProperties.SetName(SearchButton, Fr.Search);
        AutomationProperties.SetName(AvatarButton, Fr.Account);
        Navigation.Content = ContentFrame;
        Navigation.LibraryOpener = ShowLibrary;
        // The player is full screen: no navigation bar over the picture.
        ContentFrame.Navigated += (_, e) =>
        {
            NavBar.Visibility = e.SourcePageType == typeof(PlayerPage) ? Visibility.Collapsed : Visibility.Visible;
            if (e.SourcePageType != typeof(PlayerPage) && e.Content is UIElement page) Motion.PageEnter(page);
        };
        Motion.InstallCardMotion(ContentFrame);

        Add(Section.Home, Fr.NavHome, () => ShowPage(Section.Home, typeof(HomePage), Fr.NavHome));
        var libraries = Add(Section.Libraries, Fr.NavLibraries + " ▾", null);
        Add(Section.Requests, Fr.NavRequests, () => ShowPage(Section.Requests, typeof(ComingSoonPage), Fr.NavRequests));
        Add(Section.Downloads, Fr.NavDownloads, () => ShowPage(Section.Downloads, typeof(ComingSoonPage), Fr.NavDownloads));

        var panel = new LibrariesPanel();
        panel.Chosen += lib => { librariesFlyout.Hide(); Navigation.OpenLibrary(lib); };
        librariesFlyout.Content = panel;
        // A flyout sizes itself to its content, so without a width the tiles would stay on one row, clipped.
        librariesFlyout.Opening += (_, _) => panel.Width = Math.Clamp(ActualWidth - 96, 360, 900);
        librariesFlyout.Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom;
        librariesFlyout.FlyoutPresenterStyle = (Style)Application.Current.Resources["GlassFlyoutPresenter"];
        libraries.Flyout = librariesFlyout;

        ShowPage(Section.Home, typeof(HomePage), Fr.NavHome);
    }

    Button Add(Section section, string label, Action? onClick)
    {
        var button = new Button { Content = label, Style = (Style)Application.Current.Resources["NavItemButton"] };
        if (onClick is not null) button.Click += (_, _) => onClick();
        buttons[section] = button;
        NavItems.Children.Add(button);
        return button;
    }

    void Highlight(Section section)
    {
        foreach (var (s, button) in buttons)
        {
            var on = s == section;
            button.Background = new SolidColorBrush(on ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Transparent);
            button.Foreground = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 17, 17, 17) : Windows.UI.Color.FromArgb(255, 166, 168, 187));
        }
    }

    void ShowPage(Section section, Type page, object parameter)
    {
        Highlight(section);
        ContentFrame.BackStack.Clear();
        ContentFrame.Navigate(page, parameter, new SuppressNavigationTransitionInfo());
    }

    void ShowLibrary(Library library) => ShowPage(Section.Libraries, typeof(LibraryPage), library);

    void Search_Click(object sender, RoutedEventArgs e) => Navigation.OpenSearch();

    void Animations_Click(object sender, RoutedEventArgs e) => Animations.SetEnabled(AnimationsItem.IsChecked);

    bool installing;

    /// <summary>Shows "Mettre à jour vers x" in the account menu when a newer version is published; nothing otherwise.</summary>
    async Task RefreshUpdateAsync()
    {
        if (installing) return; // a download is running: its progress and result stay as they are
        var newer = await Updater.CheckAsync();
        UpdateItem.Visibility = newer is null ? Visibility.Collapsed : Visibility.Visible;
        if (newer is not null) UpdateItem.Text = string.Format(Fr.UpdateTo, newer);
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
