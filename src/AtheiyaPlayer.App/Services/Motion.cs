using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// The app's own movements, drawn with the compositor. Windows' ready-made transitions are switched off when the Windows setting
/// "Show animations" is off (it is, on Willy's PC), whatever the app's setting says; these are not. All of them follow the
/// "Animations" switch of the account menu.
/// </summary>
static class Motion
{
    static readonly Vector2 EaseStart = new(0.2f, 0.8f), EaseEnd = new(0.2f, 1f);

    /// <summary>A page arrives: it fades in and rises 14 px (0.3 s: a page is seen often).</summary>
    public static void PageEnter(UIElement page)
    {
        Appear(page);
        if (!Animations.Enabled) return;
        // It also grows from 0.97 to full size around its centre, so opening a film feels like stepping into it.
        var visual = ElementCompositionPreview.GetElementVisual(page);
        var compositor = visual.Compositor;
        visual.StartAnimation("CenterPoint", compositor.CreateExpressionAnimation("Vector3(this.Target.Size.X / 2, this.Target.Size.Y / 2, 0)"));
        var grow = compositor.CreateVector3KeyFrameAnimation();
        grow.InsertKeyFrame(0f, new Vector3(0.95f, 0.95f, 1f));
        grow.InsertKeyFrame(1f, Vector3.One, compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd));
        grow.Duration = TimeSpan.FromMilliseconds(450);
        visual.StartAnimation("Scale", grow);
    }

    /// <summary>
    /// The page being left swells to 1.04 and fades out (0.16 s) before <paramref name="next"/> navigates, so a click never cuts
    /// straight to the next screen. With animations off, <paramref name="next"/> runs at once.
    /// </summary>
    public static void PageExit(UIElement? page, Action next)
    {
        if (page is null || !Animations.Enabled) { next(); return; }
        var visual = ElementCompositionPreview.GetElementVisual(page);
        var compositor = visual.Compositor;
        visual.StartAnimation("CenterPoint", compositor.CreateExpressionAnimation("Vector3(this.Target.Size.X / 2, this.Target.Size.Y / 2, 0)"));
        var ease = compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd);
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f, ease);
        fade.Duration = TimeSpan.FromMilliseconds(200);
        var swell = compositor.CreateVector3KeyFrameAnimation();
        swell.InsertKeyFrame(1f, new Vector3(1.06f, 1.06f, 1f), ease);
        swell.Duration = TimeSpan.FromMilliseconds(200);
        visual.StartAnimation("Opacity", fade);
        visual.StartAnimation("Scale", swell);
        batch.End();
        var ran = false;
        void Go() { if (ran) return; ran = true; next(); }
        batch.Completed += (_, _) => Go();
        // A window that is minimised or hidden may never finish the animation: do not stay stuck on this page.
        var guard = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        guard.Interval = TimeSpan.FromMilliseconds(500);
        guard.IsRepeating = false;
        guard.Tick += (_, _) => Go();
        guard.Start();
    }

    /// <summary>An element that was just added fades in and rises 14 px.</summary>
    public static void Appear(UIElement page)
    {
        if (!Animations.Enabled) return;
        var visual = ElementCompositionPreview.GetElementVisual(page);
        var compositor = visual.Compositor;
        ElementCompositionPreview.SetIsTranslationEnabled(page, true);
        var ease = compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd);
        var duration = TimeSpan.FromMilliseconds(300);

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, ease);
        fade.Duration = duration;
        var rise = compositor.CreateVector3KeyFrameAnimation();
        rise.InsertKeyFrame(0f, new Vector3(0, 14, 0));
        rise.InsertKeyFrame(1f, Vector3.Zero, ease);
        rise.Duration = duration;

        visual.Opacity = 0f;
        visual.StartAnimation("Opacity", fade);
        visual.StartAnimation("Translation", rise);
    }

    /// <summary>
    /// A button's state flipped by a click (favorite, watched, downloaded) confirms it with a small pop: it swells to 1.25 and settles.
    /// Rare enough to be allowed some playfulness; 0.32 s.
    /// </summary>
    public static void Pop(UIElement element)
    {
        if (!Animations.Enabled || element is not FrameworkElement fe) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        visual.CenterPoint = new Vector3((float)fe.ActualWidth / 2, (float)fe.ActualHeight / 2, 0);
        var ease = compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd);
        var pop = compositor.CreateVector3KeyFrameAnimation();
        pop.InsertKeyFrame(0.35f, new Vector3(1.25f, 1.25f, 1f), ease);
        pop.InsertKeyFrame(1f, Vector3.One, ease);
        pop.Duration = TimeSpan.FromMilliseconds(320);
        visual.StartAnimation("Scale", pop);
    }

    /// <summary>
    /// Shows an element and fades it in from nothing. It must not have Opacity="0" in XAML: on an element drawn for the first time,
    /// XAML writes its own opacity over the animation and the element stays invisible. Collapsed is how it waits.
    /// </summary>
    public static void FadeIn(UIElement element, int milliseconds = 450)
    {
        element.Visibility = Visibility.Visible;
        if (!Animations.Enabled) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, visual.Compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd));
        fade.Duration = TimeSpan.FromMilliseconds(milliseconds);
        visual.StartAnimation("Opacity", fade);
    }

    /// <summary>A picture that stays on screen for a while drifts closer, slowly enough not to be noticed starting (12 s, 7 %).</summary>
    public static void Drift(FrameworkElement picture)
    {
        if (!Animations.Enabled) return;
        var visual = ElementCompositionPreview.GetElementVisual(picture);
        var compositor = visual.Compositor;
        visual.StartAnimation("CenterPoint", compositor.CreateExpressionAnimation("Vector3(this.Target.Size.X / 2, this.Target.Size.Y / 2, 0)"));
        var closer = compositor.CreateVector3KeyFrameAnimation();
        closer.InsertKeyFrame(0f, Vector3.One);
        closer.InsertKeyFrame(1f, new Vector3(1.07f, 1.07f, 1f), compositor.CreateCubicBezierEasingFunction(new Vector2(0.3f, 0.3f), new Vector2(0.4f, 1f)));
        closer.Duration = TimeSpan.FromSeconds(12);
        visual.StartAnimation("Scale", closer);
    }

    /// <summary>
    /// Uncovers an element from left to right in <paramref name="seconds"/>, at a steady pace: it shows time passing, so it runs even
    /// with the animations switched off. <see cref="Uncover"/> shows all of it.
    /// </summary>
    public static void Fill(FrameworkElement element, double seconds)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var clip = compositor.CreateInsetClip(0, 0, (float)element.ActualWidth, 0);
        visual.Clip = clip;
        var fill = compositor.CreateScalarKeyFrameAnimation();
        fill.InsertKeyFrame(1f, 0f, compositor.CreateLinearEasingFunction());
        fill.Duration = TimeSpan.FromSeconds(seconds);
        clip.StartAnimation("RightInset", fill);
    }

    public static void Uncover(UIElement element) => ElementCompositionPreview.GetElementVisual(element).Clip = null;

    /// <summary>Moves a layer's opacity to <paramref name="to"/> (0.2 s), or sets it at once when <paramref name="animate"/> is false or animations are off.</summary>
    public static void FadeTo(UIElement element, float to, bool animate = true)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        // Set at once: both the XAML value (what the element starts from when it enters the tree) and the layer's own.
        if (!animate || !Animations.Enabled) { visual.StopAnimation("Opacity"); element.Opacity = to; visual.Opacity = to; return; }
        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, to, visual.Compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd));
        fade.Duration = TimeSpan.FromMilliseconds(200);
        visual.StartAnimation("Opacity", fade);
    }

    /// <summary>
    /// The blocks of a page fade in and rise one after the other, 60 ms apart (0.35 s each), so a screen builds itself in reading order
    /// instead of appearing whole. Blocks that are collapsed are skipped.
    /// </summary>
    public static void Cascade(params UIElement[] blocks)
    {
        if (!Animations.Enabled) return;
        var step = 0;
        foreach (var block in blocks)
        {
            if (block.Visibility != Visibility.Visible) continue;
            var visual = ElementCompositionPreview.GetElementVisual(block);
            var compositor = visual.Compositor;
            ElementCompositionPreview.SetIsTranslationEnabled(block, true);
            var ease = compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd);
            var delay = TimeSpan.FromMilliseconds(60 * Math.Min(step++, 8));
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 0f);
            fade.InsertKeyFrame(1f, 1f, ease);
            fade.Duration = TimeSpan.FromMilliseconds(420);
            fade.DelayTime = delay;
            fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            var rise = compositor.CreateVector3KeyFrameAnimation();
            rise.InsertKeyFrame(0f, new Vector3(0, 24, 0));
            rise.InsertKeyFrame(1f, Vector3.Zero, ease);
            rise.Duration = TimeSpan.FromMilliseconds(420);
            rise.DelayTime = delay;
            rise.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            visual.StartAnimation("Opacity", fade);
            visual.StartAnimation("Translation", rise);
        }
    }

    /// <summary>An element about to be removed fades out and sinks a little (0.2 s); <paramref name="done"/> then removes it.</summary>
    public static void Disappear(UIElement element, Action done)
    {
        if (!Animations.Enabled) { done(); return; }
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var ease = compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd);
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f, ease);
        fade.Duration = TimeSpan.FromMilliseconds(200);
        var sink = compositor.CreateVector3KeyFrameAnimation();
        sink.InsertKeyFrame(1f, new Vector3(0, 8, 0), ease);
        sink.Duration = TimeSpan.FromMilliseconds(200);
        visual.StartAnimation("Opacity", fade);
        visual.StartAnimation("Translation", sink);
        batch.End();
        batch.Completed += (_, _) => done();
    }

    // ----- cards of a row arriving one after the other -----

    static readonly ConditionalWeakTable<ItemsRepeater, object> staggerStart = new();

    /// <summary>
    /// The cards of this repeater fade in and rise one after the other (0.07 s apart) while it is being filled. Call it right before
    /// setting ItemsSource; cards that appear later (scrolling a row sideways) do not animate.
    /// </summary>
    public static void Stagger(ItemsRepeater repeater)
    {
        staggerStart.Remove(repeater);
        staggerStart.Add(repeater, DateTime.UtcNow);
        repeater.ElementPrepared -= OnPrepared;
        repeater.ElementPrepared += OnPrepared;
    }

    static void OnPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (!Animations.Enabled || !staggerStart.TryGetValue(sender, out var started)) return;
        if (DateTime.UtcNow - (DateTime)started > TimeSpan.FromMilliseconds(900)) return;
        var element = args.Element;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var ease = compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd);
        var delay = TimeSpan.FromMilliseconds(70 * Math.Min(args.Index, 10));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, ease);
        fade.Duration = TimeSpan.FromMilliseconds(450);
        fade.DelayTime = delay;
        var rise = compositor.CreateVector3KeyFrameAnimation();
        rise.InsertKeyFrame(0f, new Vector3(0, 14, 0));
        rise.InsertKeyFrame(1f, Vector3.Zero, ease);
        rise.Duration = TimeSpan.FromMilliseconds(450);
        rise.DelayTime = delay;
        // Hidden until its turn comes (the delay would otherwise show the card at full opacity first).
        fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        rise.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;

        visual.StartAnimation("Opacity", fade);
        visual.StartAnimation("Translation", rise);
    }

    // ----- posters and cards: a little zoom under the pointer, pressed in on click -----

    static readonly ConditionalWeakTable<Button, object> scales = new();

    /// <summary>Listens under <paramref name="root"/> for the pointer on card buttons (the CardButton style) and zooms them.</summary>
    public static void InstallCardMotion(UIElement root)
    {
        root.AddHandler(UIElement.PointerEnteredEvent, new PointerEventHandler((s, e) => Update(e, pressed: false)), true);
        root.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler((s, e) => Update(e, pressed: false)), true);
        root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((s, e) => Update(e, pressed: true)), true);
        root.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((s, e) => Update(e, pressed: false)), true);
        root.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((s, e) => Update(e, pressed: false)), true);
        root.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((s, e) => Update(e, pressed: false)), true);
    }

    static Style[]? pillStyles;
    static Style? cardStyle;

    enum Kind { Card, Pill, Chip }

    /// <summary>
    /// The button under the pointer that moves: a card (zooms on hover, sinks on press), a white or ghost pill (grows a little on hover,
    /// sinks on press), or a chip / navigation tab (sinks on press only).
    /// </summary>
    static (Button Button, Kind Kind)? ButtonAbove(object source)
    {
        cardStyle ??= (Style)Application.Current.Resources["CardButton"];
        pillStyles ??= new[] { "PillButton", "GhostPillButton", "PlayerIconButton", "ChipButton", "NavItemButton" }.Select(k => (Style)Application.Current.Resources[k]).ToArray();
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not Button button) continue;
            if (ReferenceEquals(button.Style, cardStyle)) return (button, Kind.Card);
            var i = Array.FindIndex(pillStyles, style => ReferenceEquals(button.Style, style));
            if (i >= 0) return (button, i < 3 ? Kind.Pill : Kind.Chip);
        }
        return null;
    }

    static FrameworkElement? FirstGridBelow(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Grid { CornerRadius.TopLeft: > 0 } grid) return grid;
            if (FirstGridBelow(child) is { } deeper) return deeper;
        }
        return null;
    }

    static void Update(PointerRoutedEventArgs e, bool pressed)
    {
        if (!Animations.Enabled || ButtonAbove(e.OriginalSource) is not var (button, kind)) return;
        var wide = button.ActualWidth > 400; // a wide row (an episode, a download) barely moves: it only sinks a hair on press
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch && !pressed) return; // a finger has no hover: only the press shows
        var position = e.GetCurrentPoint(button).Position;
        var inside = position.X >= 0 && position.Y >= 0 && position.X <= button.ActualWidth && position.Y <= button.ActualHeight;
        var isCard = kind == Kind.Card && !wide;
        var target = pressed ? (wide ? 0.985f : kind == Kind.Card ? 0.97f : 0.95f)
            : !inside || wide ? 1f
            : kind == Kind.Card ? 1.07f
            : kind == Kind.Pill ? 1.06f : 1f;
        if (scales.TryGetValue(button, out var last) && (float)last == target) return;
        scales.Remove(button);
        scales.Add(button, target);

        // The card's picture (the Grid with the rounded corners) is what grows: zooming the whole button loses the rounded clip.
        var face = (isCard ? FirstGridBelow(button) : null) ?? button;
        var visual = ElementCompositionPreview.GetElementVisual(face);
        var compositor = visual.Compositor;
        visual.CenterPoint = new Vector3((float)face.ActualWidth / 2, (float)face.ActualHeight / 2, 0);
        var zoom = compositor.CreateVector3KeyFrameAnimation();
        zoom.InsertKeyFrame(1f, new Vector3(target, target, 1f), compositor.CreateCubicBezierEasingFunction(EaseStart, EaseEnd));
        zoom.Duration = TimeSpan.FromMilliseconds(pressed ? 90 : 240);
        visual.StartAnimation("Scale", zoom);
    }
}
