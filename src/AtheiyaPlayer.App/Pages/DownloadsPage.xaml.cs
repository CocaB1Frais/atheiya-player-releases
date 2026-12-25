using System.Globalization;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.Theme;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>What is kept on this PC: progress while it downloads, then a tap plays it from the disk, with no connection needed.</summary>
public sealed partial class DownloadsPage : Page
{
    readonly Dictionary<string, Row> rows = [];

    public DownloadsPage()
    {
        InitializeComponent();
        TitleText.Text = Fr.NavDownloads;
        EmptyText.Text = Fr.DownloadsEmpty;
        EmptyHelp.Text = Fr.DownloadsEmptyHelp;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        DownloadManager.Changed += Refresh;
        Refresh();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => DownloadManager.Changed -= Refresh;

    /// <summary>The rows fill the page up to a comfortable reading width, left-aligned with the title.</summary>
    void Page_SizeChanged(object sender, SizeChangedEventArgs e) => List.Width = Math.Clamp(e.NewSize.Width - 112, 320, 980);

    /// <summary>Adds the rows of new downloads, lets the rows of deleted ones fade out, and updates the others in place (no rebuild: hover and animations stay).</summary>
    void Refresh()
    {
        var entries = DownloadManager.Entries;
        foreach (var gone in rows.Keys.Where(id => entries.All(e => e.ItemId != id)).ToList())
        {
            var row = rows[gone];
            rows.Remove(gone);
            Motion.Disappear(row.Root, () => List.Children.Remove(row.Root));
        }
        foreach (var entry in entries)
        {
            if (!rows.TryGetValue(entry.ItemId, out var row))
            {
                row = new Row(entry.ItemId);
                rows[entry.ItemId] = row;
                List.Children.Add(row.Root);
                Motion.Appear(row.Root);
            }
            row.Update(entry, DownloadManager.IsRunning(entry.ItemId));
        }
        EmptyPanel.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UsedText.Text = entries.Count == 0 ? "" : string.Format(Fr.DownloadsUsed, Size(DownloadManager.UsedBytes));
    }

    public static string Size(long bytes) =>
        bytes >= 1L << 30 ? (bytes / (double)(1L << 30)).ToString("0.0", CultureInfo.CurrentCulture) + " Go"
        : (bytes / (double)(1L << 20)).ToString("0", CultureInfo.CurrentCulture) + " Mo";

    /// <summary>One line of the list. Built once, then only its texts, bar and buttons change.</summary>
    sealed class Row
    {
        readonly string id;
        readonly Microsoft.UI.Xaml.Shapes.Rectangle placeholder = new();
        readonly Image poster = new() { Stretch = Stretch.UniformToFill };
        readonly TextBlock title = new() { FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Res<Brush>("TextPrimary") };
        readonly TextBlock subtitle = new() { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Res<Brush>("TextSecondary") };
        readonly TextBlock status = new() { FontSize = 13, Foreground = Res<Brush>("TextSecondary") };
        readonly ProgressBar bar = new() { Height = 4, CornerRadius = new CornerRadius(2), Minimum = 0, Maximum = 100, Foreground = Appearance.AccentBrush, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0x26, 255, 255, 255)) };
        readonly Button main, toggle, remove;
        readonly FontIcon toggleIcon = new() { FontSize = 16 };
        bool posterLoaded;

        public Border Root { get; }

        static T Res<T>(string key) where T : class => (T)Application.Current.Resources[key];

        public Row(string itemId)
        {
            id = itemId;
            var picture = new Grid { Width = 64, Height = 96, CornerRadius = new CornerRadius(10), Children = { placeholder, poster } };
            var texts = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { title, subtitle, status, bar } };
            bar.Margin = new Thickness(0, 4, 0, 0);
            var face = new Grid { ColumnSpacing = 16, Padding = new Thickness(12), CornerRadius = new CornerRadius(14) };
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            face.Children.Add(picture);
            Grid.SetColumn(texts, 1);
            face.Children.Add(texts);

            main = new Button { Style = Res<Style>("CardButton"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = face };
            main.Click += (_, _) => Open();
            toggle = Round(toggleIcon, (_, _) => Toggle());
            remove = Round(new FontIcon { Glyph = "", FontSize = 16 }, (_, _) => DownloadManager.Remove(id));
            AutomationProperties.SetName(remove, Fr.DownloadRemove);
            ToolTipService.SetToolTip(remove, Fr.DownloadRemove);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Children = { toggle, remove } };
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(main);
            Grid.SetColumn(actions, 1);
            line.Children.Add(actions);
            Root = new Border { CornerRadius = new CornerRadius(18), Background = Res<Brush>("FieldBrush"), BorderBrush = Res<Brush>("GlassBorder"), BorderThickness = new Thickness(1), Child = line };
        }

        static Button Round(FontIcon icon, RoutedEventHandler click)
        {
            var button = new Button { Style = Res<Style>("GhostPillButton"), Width = 44, Height = 44, Padding = new Thickness(0), CornerRadius = new CornerRadius(22), Content = icon };
            button.Click += click;
            return button;
        }

        void Toggle()
        {
            if (DownloadManager.Find(id) is not { } e) return;
            if (e.State is DownloadState.Paused or DownloadState.Failed) DownloadManager.Resume(id); else DownloadManager.Pause(id);
        }

        void Open()
        {
            if (DownloadManager.Find(id) is not { } e) return;
            if (e.State is DownloadState.Paused or DownloadState.Failed) { DownloadManager.Resume(id); return; }
            if (e.State != DownloadState.Done) return;
            if (DownloadManager.PlayerArgsFor(e) is { } args) Navigation.Open(typeof(PlayerPage), args);
            else if (DownloadManager.IsAway(e)) Navigation.Toast(Fr.DownloadDiskAway);
            else DownloadManager.Remove(id); // the file was deleted from the disk: the row has nothing left to play
        }

        public void Update(DownloadEntry e, bool running)
        {
            title.Text = e.Title;
            subtitle.Text = e.Subtitle ?? "";
            subtitle.Visibility = string.IsNullOrEmpty(e.Subtitle) ? Visibility.Collapsed : Visibility.Visible;
            placeholder.Fill = Gradients.ForName(e.Title);
            if (!posterLoaded && DownloadManager.PosterPathOf(e) is { } path && File.Exists(path))
            {
                posterLoaded = true;
                poster.Source = CardVm.Load(path, 192);
            }

            var percent = ((int)e.Percent).ToString(CultureInfo.CurrentCulture);
            status.Text = e.State switch
            {
                DownloadState.Done => string.Format(Fr.DownloadDone, Size(e.TotalBytes)),
                DownloadState.Paused => string.Format(Fr.DownloadPaused, percent),
                DownloadState.Failed => string.Format(Fr.DownloadFailed, percent),
                _ when running && e.TotalBytes > 0 => string.Format(Fr.DownloadActive, percent, Size(e.ReceivedBytes), Size(e.TotalBytes)),
                _ => Fr.DownloadQueued,
            };
            bar.Visibility = e.State == DownloadState.Done ? Visibility.Collapsed : Visibility.Visible;
            bar.IsIndeterminate = e.State == DownloadState.Queued && running && e.TotalBytes == 0;
            if (!bar.IsIndeterminate) bar.Value = e.Percent;
            bar.Opacity = e.State is DownloadState.Paused or DownloadState.Failed ? 0.45 : 1;

            var resumable = e.State is DownloadState.Paused or DownloadState.Failed;
            toggle.Visibility = e.State == DownloadState.Done ? Visibility.Collapsed : Visibility.Visible;
            toggleIcon.Glyph = resumable ? "" : "";
            var name = resumable ? Fr.DownloadResume : Fr.DownloadPause;
            AutomationProperties.SetName(toggle, name);
            ToolTipService.SetToolTip(toggle, name);
            AutomationProperties.SetName(main, $"{e.Title}. {status.Text}");
        }
    }
}
