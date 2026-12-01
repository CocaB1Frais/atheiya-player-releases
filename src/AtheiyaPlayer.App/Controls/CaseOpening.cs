using System.Numerics;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.Theme;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace AtheiyaPlayer_App.Controls;

/// <summary>
/// The random draw as a case opening: a strip of posters rushes past a marker, slows down over seven seconds and stops on the title the
/// server drew. The winner is chosen first (the pool's first title) and the strip is built around it, so the animation only reveals it.
/// </summary>
public sealed class CaseOpening : UserControl
{
    const double CardW = 160, CardH = 240, Gap = 14, Step = CardW + Gap;
    const int Count = 52, WinnerIndex = 42;
    static readonly TimeSpan SpinTime = TimeSpan.FromMilliseconds(7000);

    /// <summary>The user chose to open the title that came out.</summary>
    public event Action<MediaItem>? Opened;

    /// <summary>The user asked for another draw.</summary>
    public event Action? Reroll;

    readonly Grid root = new() { Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x08, 0x0A, 0x14)), IsTabStop = true }; // opaque: the grid behind must not show through the dimmed cards
    readonly Grid viewport = new() { Height = CardH + 56, CornerRadius = new CornerRadius(20), HorizontalAlignment = HorizontalAlignment.Center, Opacity = 0 };
    readonly StackPanel strip = new() { Orientation = Orientation.Horizontal, Spacing = Gap, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    readonly ProgressRing ring = new() { Width = 44, Height = 44, IsActive = true, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock headline = new() { FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Res<Brush>("TextPrimary") };
    readonly TextBlock winnerTitle = new() { FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.Bold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Foreground = Res<Brush>("TextPrimary") };
    readonly TextBlock winnerMeta = new() { FontSize = 15, TextAlignment = TextAlignment.Center, Foreground = Res<Brush>("TextSecondary") };
    readonly StackPanel result = new() { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 900, Visibility = Visibility.Collapsed };
    readonly List<Grid> cards = [];
    CancellationTokenSource? cts;
    MediaItem? winner;
    int generation;

    static T Res<T>(string key) where T : class => (T)Application.Current.Resources[key];

    public CaseOpening()
    {
        headline.Text = Fr.RandomTitle;
        var open = new Button { Content = Fr.CaseOpen, Style = Res<Style>("PillButton"), MinWidth = 170, HorizontalAlignment = HorizontalAlignment.Center };
        open.Click += (_, _) => { if (winner is { } w) { Hide(); Opened?.Invoke(w); } };
        var again = new Button { Content = Fr.CaseAgain, Style = Res<Style>("GhostPillButton"), MinWidth = 170, HorizontalAlignment = HorizontalAlignment.Center };
        again.Click += (_, _) => { Hide(); Reroll?.Invoke(); };
        result.Children.Add(winnerTitle);
        result.Children.Add(winnerMeta);
        result.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0), Children = { open, again } });

        var close = new Button { Style = Res<Style>("GhostPillButton"), Width = 44, Height = 44, Padding = new Thickness(0), CornerRadius = new CornerRadius(22), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 20, 28, 0), Content = new FontIcon { Glyph = "", FontSize = 16 } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(close, Fr.CaseClose);
        close.Click += (_, _) => Hide();

        // The strip slides inside a clipped window with a marker over its middle and soft edges.
        var clipHost = new Grid { Children = { strip } };
        viewport.Children.Add(clipHost);
        viewport.Children.Add(Edge(left: true));
        viewport.Children.Add(Edge(left: false));
        // The marker is a tick at each end of the window, not a line across the poster that would hide the winner.
        viewport.Children.Add(new Border { Width = 3, Height = 22, Background = new SolidColorBrush(Microsoft.UI.Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(2), IsHitTestVisible = false });
        viewport.Children.Add(new Border { Width = 3, Height = 22, Background = new SolidColorBrush(Microsoft.UI.Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(2), IsHitTestVisible = false });
        viewport.Children.Add(new TextBlock { Text = "▼", FontSize = 20, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, 0, 0), IsHitTestVisible = false });
        viewport.Children.Add(new TextBlock { Text = "▲", FontSize = 20, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -4), IsHitTestVisible = false });
        viewport.SizeChanged += (_, e) => clipHost.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };

        root.Children.Add(new StackPanel
        {
            Spacing = 30, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(48, 0, 48, 40),
            Children = { headline, new Grid { Children = { viewport, ring } }, result },
        });
        root.Children.Add(close);
        root.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) { Hide(); e.Handled = true; } };
        Content = root;
        Visibility = Visibility.Collapsed;
    }

    static Rectangle Edge(bool left) => new()
    {
        Width = 200, HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right, IsHitTestVisible = false,
        Fill = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(left ? 0 : 1, 0), EndPoint = new Windows.Foundation.Point(left ? 1 : 0, 0),
            GradientStops = { new GradientStop { Color = Color.FromArgb(0xFF, 0x08, 0x0A, 0x14), Offset = 0 }, new GradientStop { Color = Color.FromArgb(0, 0x08, 0x0A, 0x14), Offset = 1 } },
        },
    };

    public void Hide()
    {
        generation++;
        cts?.Cancel();
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Shows the draw. <paramref name="pool"/>'s first title is the winner; the others fill the strip.</summary>
    public async Task ShowAsync(IReadOnlyList<MediaItem> pool)
    {
        if (pool.Count == 0) return;
        var mine = ++generation;
        cts?.Cancel();
        cts = new CancellationTokenSource();
        var token = cts.Token;
        winner = pool[0];
        Visibility = Visibility.Visible;
        result.Visibility = Visibility.Collapsed;
        viewport.Opacity = 0;
        ring.Visibility = Visibility.Visible;
        Motion.Appear(root);
        root.Focus(FocusState.Programmatic);

        var loads = BuildStrip(pool, token);
        // Posters first (a strip of grey cards would give the draw away), but never wait long.
        try { await Task.WhenAny(Task.WhenAll(loads), Task.Delay(2500, token)); }
        catch (OperationCanceledException) { return; }
        if (mine != generation) return;

        ring.Visibility = Visibility.Collapsed;
        viewport.Width = Math.Clamp(ActualWidth - 96, 480, 1500);
        viewport.UpdateLayout();
        viewport.Opacity = 1;
        await SpinAsync(mine, token);
    }

    List<Task> BuildStrip(IReadOnlyList<MediaItem> pool, CancellationToken token)
    {
        var rng = Random.Shared;
        var others = pool.Count > 1 ? pool.Skip(1).ToList() : [pool[0]];
        var items = new List<MediaItem>(Count);
        for (var i = 0; i < Count; i++)
        {
            if (i == WinnerIndex) { items.Add(pool[0]); continue; }
            MediaItem pick;
            do pick = others[rng.Next(others.Count)];
            while (others.Count > 1 && i > 0 && items[i - 1].Id == pick.Id); // never the same poster twice in a row
            items.Add(pick);
        }

        strip.Children.Clear();
        cards.Clear();
        var imagesById = new Dictionary<string, (MediaItem Item, List<(Image Image, TextBlock Title)> Targets)>();
        foreach (var item in items)
        {
            var image = new Image { Stretch = Stretch.UniformToFill };
            var title = new TextBlock { Text = item.Name, Margin = new Thickness(12), TextWrapping = TextWrapping.Wrap, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) };
            var card = new Grid
            {
                Width = CardW, Height = CardH, CornerRadius = new CornerRadius(14),
                Children = { new Rectangle { Fill = Gradients.ForName(item.Name) }, title, image },
            };
            cards.Add(card);
            strip.Children.Add(card);
            if (!imagesById.TryGetValue(item.Id, out var entry)) imagesById[item.Id] = entry = (item, []);
            entry.Targets.Add((image, title));
        }
        return imagesById.Values.Select(e => LoadAsync(e.Item, e.Targets, token)).ToList();
    }

    static async Task LoadAsync(MediaItem item, List<(Image Image, TextBlock Title)> targets, CancellationToken token)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(item.Id, ImageKind.Primary, 300), token);
            if (path is null || token.IsCancellationRequested) return;
            var source = CardVm.Load(path, 300);
            foreach (var (image, title) in targets)
            {
                image.Source = source;
                title.Visibility = Visibility.Collapsed; // the poster has its own title; the text would show through a dimmed card
            }
        }
        catch (Exception e) when (e is OperationCanceledException or HttpRequestException) { /* the card keeps its colour and title */ }
    }

    async Task SpinAsync(int mine, CancellationToken token)
    {
        var width = viewport.ActualWidth;
        var from = (float)(width / 2 - (2 * Step + CardW / 2));
        // Lands somewhere on the winner's card, not always dead centre, like the real thing.
        var to = (float)(width / 2 - (WinnerIndex * Step + CardW / 2 + (Random.Shared.NextDouble() - 0.5) * CardW * 0.7));

        var visual = ElementCompositionPreview.GetElementVisual(strip);
        ElementCompositionPreview.SetIsTranslationEnabled(strip, true);
        visual.Properties.InsertVector3("Translation", new Vector3(from, 0, 0));
        if (Animations.Enabled)
        {
            var compositor = visual.Compositor;
            var slide = compositor.CreateVector3KeyFrameAnimation();
            // Fast at first, then a long, gentle slowdown: the last card crawls to its stop.
            slide.InsertKeyFrame(1f, new Vector3(to, 0, 0), compositor.CreateCubicBezierEasingFunction(new Vector2(0.08f, 0.5f), new Vector2(0.02f, 1f)));
            slide.Duration = SpinTime;
            visual.StartAnimation("Translation", slide);
            try { await Task.Delay(SpinTime + TimeSpan.FromMilliseconds(150), token); }
            catch (OperationCanceledException) { return; }
        }
        else visual.Properties.InsertVector3("Translation", new Vector3(to, 0, 0));
        if (mine != generation || winner is not { } w) return;
        Reveal(w);
    }

    /// <summary>The winner's card swells and gets a white frame, the others dim, and the title with its two buttons rises under it.</summary>
    void Reveal(MediaItem w)
    {
        for (var i = 0; i < cards.Count; i++)
        {
            if (i != WinnerIndex) Motion.FadeTo(cards[i], 0.3f);
        }
        var card = cards[WinnerIndex];
        var visual = ElementCompositionPreview.GetElementVisual(card);
        visual.CenterPoint = new Vector3((float)CardW / 2, (float)CardH / 2, 0);
        var swell = visual.Compositor.CreateVector3KeyFrameAnimation();
        swell.InsertKeyFrame(1f, new Vector3(1.12f, 1.12f, 1f), visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.8f), new Vector2(0.2f, 1f)));
        swell.Duration = TimeSpan.FromMilliseconds(Animations.Enabled ? 450 : 1);
        visual.StartAnimation("Scale", swell);
        card.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.White);
        card.BorderThickness = new Thickness(3);

        winnerTitle.Text = w.Name;
        winnerMeta.Text = string.Join(" · ", new[] { w.Kind == "Series" ? Fr.KindSeries : Fr.KindMovie, w.Year }.Where(s => !string.IsNullOrEmpty(s)));
        result.Visibility = Visibility.Visible;
        Motion.Appear(result);
    }
}
