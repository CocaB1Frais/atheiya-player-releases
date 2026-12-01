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

    /// <summary>The button under the pointer that moves: a card (zooms on hover, sinks on press) or a pill/chip/icon button (sinks on press).</summary>
    static (Button Button, bool IsCard)? ButtonAbove(object source)
    {
        cardStyle ??= (Style)Application.Current.Resources["CardButton"];
        pillStyles ??= new[] { "PillButton", "GhostPillButton", "ChipButton", "NavItemButton" }.Select(k => (Style)Application.Current.Resources[k]).ToArray();
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not Button button) continue;
            if (ReferenceEquals(button.Style, cardStyle)) return (button, true);
            if (pillStyles.Any(style => ReferenceEquals(button.Style, style))) return (button, false);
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
        if (!Animations.Enabled || ButtonAbove(e.OriginalSource) is not var (button, isCard)) return;
        if (button.ActualWidth > 400) return; // a wide row (an episode) does not move
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch && !pressed) return; // a finger has no hover: only the press shows
        var position = e.GetCurrentPoint(button).Position;
        var inside = position.X >= 0 && position.Y >= 0 && position.X <= button.ActualWidth && position.Y <= button.ActualHeight;
        var target = pressed ? (isCard ? 0.97f : 0.95f) : inside && isCard ? 1.05f : 1f; // pills and chips only sink on press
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
        zoom.Duration = TimeSpan.FromMilliseconds(pressed ? 90 : 200);
        visual.StartAnimation("Scale", zoom);
    }
}
