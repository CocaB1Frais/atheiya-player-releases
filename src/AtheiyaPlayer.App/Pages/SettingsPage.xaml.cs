using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Controls;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Pages;

/// <summary>Everything the user can choose. Each change is kept and applied at once: there is no button to save.</summary>
public sealed partial class SettingsPage : Page
{
    const double NarrowBelow = 720; // under this width a control goes below its label instead of beside it

    static readonly (string Key, string Label)[] LanguageChoices = [("", Fr.LangAuto), ("fr", Fr.LangFrench), ("en", Fr.LangEnglish), ("ja", Fr.LangJapanese)];

    readonly List<(Grid Line, FrameworkElement Control)> lines = [];

    public SettingsPage()
    {
        InitializeComponent();
        TitleText.Text = Fr.Settings;

        Section(Fr.SettingsLook,
            Line(Fr.ThemeLabel, Fr.ThemeHelp, Swatches(Fr.ThemeLabel,
                Appearance.Themes.Select(t => (t.Key, t.Name, (Brush)new LinearGradientBrush
                {
                    StartPoint = new(0, 0), EndPoint = new(1, 1),
                    // Lighter than the theme itself: side by side, the real colours all look black.
                    GradientStops = { new GradientStop { Color = t.Glass, Offset = 0 }, new GradientStop { Color = t.Top, Offset = 1 } },
                })), Appearance.Theme.Key, key => { Preferences.Theme = key; Appearance.Apply(); })),
            Line(Fr.AccentLabel, Fr.AccentHelp, Swatches(Fr.AccentLabel,
                Appearance.Accents.Select(a => (a.Key, a.Name, (Brush)new SolidColorBrush(a.Color))), Appearance.Accent.Key,
                key => { Preferences.Accent = key; Appearance.Apply(); })),
            Line(Fr.PosterSizeLabel, Fr.PosterSizeHelp, Chips([("small", Fr.SizeSmall), ("medium", Fr.SizeMedium), ("large", Fr.SizeLarge)],
                Preferences.PosterSize, key => Preferences.PosterSize = key)),
            Line(Fr.FilmColorLabel, Fr.FilmColorHelp, Switch(Fr.FilmColorLabel, Preferences.FilmColor, on => Preferences.FilmColor = on)),
            Line(Fr.AnimationsLabel, Fr.AnimationsHelp, Switch(Fr.AnimationsLabel, Animations.Enabled, Animations.SetEnabled)));

        Section(Fr.SettingsPlayback,
            Line(Fr.Quality, Fr.QualityHelp, Chips([("", Fr.QualityAuto), .. StreamQualities.All.Select(q => (q.Key, q.Label))],
                Preferences.Quality, key => Preferences.Quality = key)),
            Line(Fr.AudioLanguageLabel, Fr.AudioLanguageHelp, Chips(LanguageChoices, Preferences.AudioLanguage, key => Preferences.AudioLanguage = key)),
            Line(Fr.SubtitleLanguageLabel, Fr.SubtitleLanguageHelp, Chips([LanguageChoices[0], (Languages.None, Fr.NoSubtitles), .. LanguageChoices[1..]],
                Preferences.SubtitleLanguage, key => Preferences.SubtitleLanguage = key)),
            Line(Fr.SubtitleStyleLabel, Fr.SubtitleStyleHelp, SubtitleStyle()),
            Line(Fr.SkipLabel, Fr.SkipHelp, Chips(new[] { 5, 10, 15, 30 }.Select(s => (s.ToString(), string.Format(Fr.SecondsShort, s))),
                Preferences.SkipSeconds.ToString(), key => Preferences.SkipSeconds = int.Parse(key))),
            Line(Fr.NextDelayLabel, Fr.NextDelayHelp, Chips([("0", Fr.NextDelayNever), .. new[] { 5, 10, 15, 30 }.Select(s => (s.ToString(), string.Format(Fr.SecondsShort, s)))],
                Preferences.NextDelay.ToString(), key => Preferences.NextDelay = int.Parse(key))),
            Line(Fr.FullscreenLabel, Fr.FullscreenHelp, Switch(Fr.FullscreenLabel, Preferences.StartFullscreen, on => Preferences.StartFullscreen = on)));

        Section(Fr.SettingsStart,
            Line(Fr.StartPageLabel, Fr.StartPageHelp, StartPageBox()),
            Line(Fr.DownloadFolderLabel, Fr.DownloadFolderHelp, DownloadFolderPicker()));

        Section(Fr.SettingsApp,
            Line(Fr.DesktopMenuLabel, Fr.DesktopMenuHelp, Switch(Fr.DesktopMenuLabel, DesktopMenu.Enabled, DesktopMenu.SetEnabled)));
        Sections.Children.Add(new TextBlock { Text = string.Format(Fr.VersionLabel, Updater.Version), FontSize = 13, Margin = new Thickness(4, 6, 0, 0), Foreground = Res<Brush>("TextSecondary") });
    }

    static T Res<T>(string key) where T : class => (T)Application.Current.Resources[key];

    // ----- layout -----

    void Section(string title, params UIElement[] content)
    {
        Sections.Children.Add(new TextBlock { Text = title, FontSize = 19, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(4, 14, 0, 0), Foreground = Res<Brush>("TextPrimary") });
        var stack = new StackPanel();
        foreach (var line in content)
        {
            if (stack.Children.Count > 0) stack.Children.Add(new Border { Height = 1, Background = Res<Brush>("GlassBorder"), Margin = new Thickness(22, 0, 22, 0) });
            stack.Children.Add(line);
        }
        Sections.Children.Add(new Border { CornerRadius = new CornerRadius(22), Background = Res<Brush>("FieldBrush"), BorderBrush = Res<Brush>("GlassBorder"), BorderThickness = new Thickness(1), Child = stack });
    }

    Grid Line(string label, string help, FrameworkElement control)
    {
        var line = new Grid { Padding = new Thickness(22, 16, 22, 16), ColumnSpacing = 28 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        line.Children.Add(new StackPanel
        {
            Spacing = 3, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = label, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Res<Brush>("TextPrimary") },
                new TextBlock { Text = help, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Res<Brush>("TextSecondary") },
            },
        });
        control.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(control);
        lines.Add((line, control));
        return line;
    }

    void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        Sections.Width = Math.Clamp(e.NewSize.Width - 112, 320, 980);
        var narrow = Sections.Width < NarrowBelow;
        foreach (var (line, control) in lines)
        {
            // A switch is small enough to stay beside its label.
            var below = narrow && control is not ToggleSwitch;
            line.RowSpacing = below ? 14 : 0;
            Grid.SetRow(control, below ? 1 : 0);
            Grid.SetColumn(control, below ? 0 : 1);
            Grid.SetColumnSpan(control, below ? 2 : 1);
            control.HorizontalAlignment = below ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            control.MaxWidth = below ? double.PositiveInfinity : 560;
        }
    }

    // ----- controls -----

    static ToggleSwitch Switch(string name, bool on, Action<bool> changed)
    {
        var toggle = new ToggleSwitch { IsOn = on, OnContent = null, OffContent = null, MinWidth = 0, Margin = new Thickness(0, 0, -12, 0) }; // the control keeps 12 px for a text it does not have
        AutomationProperties.SetName(toggle, name);
        toggle.Toggled += (_, _) => changed(toggle.IsOn);
        return toggle;
    }

    /// <summary>One choice among a few, as chips: the chosen one is lit.</summary>
    static WrapPanel Chips(IEnumerable<(string Key, string Label)> choices, string current, Action<string> changed)
    {
        var panel = new WrapPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        var chips = new Dictionary<string, Button>();
        foreach (var (key, label) in choices)
        {
            var chip = new Button { Content = label, Style = Res<Style>("ChipButton") };
            chip.Click += (_, _) => { changed(key); Light(key); };
            chips[key] = chip;
            panel.Children.Add(chip);
        }
        Light(current);
        return panel;

        void Light(string chosen) { foreach (var (key, chip) in chips) Theme.Chip.Highlight(chip, key == chosen); }
    }

    /// <summary>One colour among a few, as discs: the chosen one wears a white ring.</summary>
    static WrapPanel Swatches(string group, IEnumerable<(string Key, string Name, Brush Fill)> choices, string current, Action<string> changed)
    {
        var panel = new WrapPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        var rings = new Dictionary<string, Border>();
        foreach (var (key, name, fill) in choices)
        {
            var ring = new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(2), Padding = new Thickness(3),
                Child = new Border { CornerRadius = new CornerRadius(15), Background = fill, BorderBrush = Res<Brush>("GhostBorderBrush"), BorderThickness = new Thickness(1) },
            };
            var button = new Button { Style = Res<Style>("ChipButton"), Padding = new Thickness(0), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Content = ring };
            AutomationProperties.SetName(button, $"{group} : {name}");
            ToolTipService.SetToolTip(button, name);
            button.Click += (_, _) => { changed(key); Ring(key); };
            rings[key] = ring;
            panel.Children.Add(button);
        }
        Ring(current);
        return panel;

        void Ring(string chosen)
        {
            foreach (var (key, ring) in rings) ring.BorderBrush = new SolidColorBrush(key == chosen ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Transparent);
        }
    }

    /// <summary>Size and colour, with a sample line that shows both.</summary>
    static StackPanel SubtitleStyle()
    {
        var sample = new TextBlock { Text = Fr.SubtitleSample, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        void Show()
        {
            sample.FontSize = 16.0 * Preferences.SubtitleScale / 100;
            var rgb = Convert.ToUInt32(Preferences.SubtitleColor, 16);
            sample.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        }
        Show();
        return new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Chips([("75", Fr.SubtitleSmall), ("100", Fr.SubtitleNormal), ("140", Fr.SubtitleLarge), ("180", Fr.SubtitleHuge)], Preferences.SubtitleScale.ToString(),
                    key => { Preferences.SubtitleScale = int.Parse(key); Show(); }),
                Chips([("FFFFFF", Fr.AccentWhite), ("FFE04A", Fr.ColorYellow), ("6FE3FF", Fr.ColorCyan), ("86E0A8", Fr.AccentGreen)], Preferences.SubtitleColor,
                    key => { Preferences.SubtitleColor = key; Show(); }),
                new Border { Height = 64, CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(Microsoft.UI.Colors.Black), Child = sample },
            },
        };
    }

    static ComboBox StartPageBox()
    {
        var box = new ComboBox { MinWidth = 240, CornerRadius = new CornerRadius(14) };
        AutomationProperties.SetName(box, Fr.StartPageLabel);
        void Add(string key, string label)
        {
            var item = new ComboBoxItem { Content = label, Tag = key };
            box.Items.Add(item);
            if (key == Preferences.StartPage) box.SelectedItem = item;
        }
        Add("", Fr.NavHome);
        Add("favorites", Fr.NavFavorites);
        Add("watchlist", Fr.NavWatchlist);
        Add("random", Fr.StartRandom);
        box.SelectionChanged += (_, _) => { if (box.SelectedItem is ComboBoxItem { Tag: string key }) Preferences.StartPage = key; };
        _ = AddLibrariesAsync();
        return box;

        async Task AddLibrariesAsync()
        {
            var answered = await Navigation.RunAsync(async () =>
            {
                foreach (var library in await AppServices.GetLibrariesAsync(CancellationToken.None)) Add(library.Id, library.Name);
            }, _ => { /* no server: the four pages above stay available */ });
            // Not in the list although the server answered: the library is gone. Without an answer the choice must stay as it is.
            if (answered) box.SelectedItem ??= box.Items[0];
        }
    }

    static StackPanel DownloadFolderPicker()
    {
        var path = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Right, Foreground = Res<Brush>("TextPrimary") };
        var choose = new Button { Content = Fr.DownloadFolderChoose, Style = Res<Style>("ChipButton") };
        var reset = new Button { Content = Fr.DownloadFolderReset, Style = Res<Style>("ChipButton") };
        void Show()
        {
            var own = Preferences.DownloadFolder.Length == 0;
            path.Text = own ? Fr.DownloadFolderDefault : Preferences.DownloadFolder;
            ToolTipService.SetToolTip(path, own ? DownloadManager.Folder : Preferences.DownloadFolder);
            reset.Visibility = own ? Visibility.Collapsed : Visibility.Visible;
        }
        choose.Click += async (_, _) =>
        {
            if (Navigation.Window is not { } window) return;
            var picked = await new Microsoft.Windows.Storage.Pickers.FolderPicker(window.AppWindow.Id).PickSingleFolderAsync();
            if (picked is null) return; // cancelled
            if (!CanWrite(picked.Path)) { Navigation.Toast(Fr.DownloadFolderRefused); return; }
            Preferences.DownloadFolder = picked.Path;
            Show();
        };
        reset.Click += (_, _) => { Preferences.DownloadFolder = ""; Show(); };
        Show();
        return new StackPanel { Spacing = 10, Children = { path, new WrapPanel { HorizontalSpacing = 8, VerticalSpacing = 8, Children = { choose, reset } } } };
    }

    /// <summary>Tries for real: the rights shown by Windows do not tell about a read-only disk or a protected folder.</summary>
    static bool CanWrite(string folder)
    {
        try
        {
            using var _ = new FileStream(Path.Combine(folder, $".atheiya-{Guid.NewGuid():N}"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
