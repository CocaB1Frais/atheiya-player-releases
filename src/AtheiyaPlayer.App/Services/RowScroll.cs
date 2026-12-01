using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// How a horizontal row of cards is scrolled:
///  - the mouse wheel over it still scrolls the page up and down (a ScrollViewer that only scrolls sideways turns the wheel into a
///    sideways scroll and eats it, which blocks scrolling the page whenever the pointer is on a row);
///  - Shift + wheel and a sideways wheel move the row;
///  - holding the left mouse button and dragging moves the row 1:1 under the pointer, and letting go throws it with the speed it had
///    (touch already pans natively, so only the mouse is handled here).
/// </summary>
static class RowScroll
{
    // ----- wheel -----

    /// <param name="rowContent">The content of the row's horizontal ScrollViewer (the ItemsRepeater or panel inside it).</param>
    public static void PassWheelToPage(FrameworkElement rowContent) => rowContent.PointerWheelChanged += OnWheel;

    static void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var properties = e.GetCurrentPoint(element).Properties;
        if (properties.IsHorizontalMouseWheel || e.KeyModifiers.HasFlag(VirtualKeyModifiers.Shift)) return; // deliberate sideways scrolling
        if (PageScrollViewerAbove(element) is not { } page) return;
        e.Handled = true; // the row's own ScrollViewer never sees it
        page.ChangeView(null, Math.Clamp(page.VerticalOffset - properties.MouseWheelDelta, 0, page.ScrollableHeight), null, disableAnimation: false);
    }

    /// <summary>The second ScrollViewer going up from the row: the first is the row's own.</summary>
    static ScrollViewer? PageScrollViewerAbove(DependencyObject start)
    {
        var skippedOwn = false;
        for (var node = VisualTreeHelper.GetParent(start); node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not ScrollViewer viewer) continue;
            if (!skippedOwn) { skippedOwn = true; continue; }
            return viewer;
        }
        return null;
    }

    // ----- dragging with the mouse -----

    static readonly Stopwatch sinceDrag = Stopwatch.StartNew();
    static long dragEndedAt = -10_000;
    static bool anyDragging; // still true while the release reaches the card: the card's Click is raised before the row sees the release

    /// <summary>
    /// True for a moment after a row was dragged. Letting go of the mouse over a card would otherwise open it: the card's click handler
    /// checks this and ignores that click.
    /// </summary>
    public static bool JustDragged => anyDragging || sinceDrag.ElapsedMilliseconds - dragEndedAt < 300;

    /// <summary>Lets the left mouse button drag this row sideways, with a throw on release and a rubber band at the ends.</summary>
    public static void EnableMouseDrag(ScrollViewer row) => new MouseDrag(row);

    sealed class MouseDrag
    {
        const double StartDistance = 6;        // px before a press becomes a drag: a click on a card stays a click
        const double RubberBand = 0.35;        // how much of the pointer's overshoot past an end shows
        const double ThrowDecayMs = 325;       // time constant of the slowdown after release
        const double StopSpeed = 15;           // px/s below which the throw ends

        readonly ScrollViewer row;
        readonly List<(long Ms, double X)> samples = [];
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool pressed, dragging, throwing;
        double startX, startOffset, speed;
        long lastFrame;

        public MouseDrag(ScrollViewer row)
        {
            this.row = row;
            // handledEventsToo: a card's Button handles its own press, but the drag has to see it.
            row.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPressed), true);
            row.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnMoved), true);
            row.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
            row.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnReleased), true);
            row.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnReleased), true);
        }

        void OnPressed(object sender, PointerRoutedEventArgs e)
        {
            if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse || !e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
            StopThrow(); // a press catches a row that is still gliding
            pressed = true;
            startX = e.GetCurrentPoint(row).Position.X;
            startOffset = row.HorizontalOffset;
            samples.Clear();
            samples.Add((clock.ElapsedMilliseconds, startX));
        }

        void OnMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!pressed) return;
            var x = e.GetCurrentPoint(row).Position.X;
            if (!dragging)
            {
                if (Math.Abs(x - startX) < StartDistance) return;
                dragging = true;
                anyDragging = true;
                row.CapturePointer(e.Pointer); // takes the press from the card's button: no click when the hand lets go
            }
            samples.Add((clock.ElapsedMilliseconds, x));
            if (samples.Count > 12) samples.RemoveAt(0);

            // 1:1 while the button is down: no easing, no spring. Past an end only a fraction of the overshoot shows.
            var wanted = startOffset - (x - startX);
            var inside = Math.Clamp(wanted, 0, row.ScrollableWidth);
            row.ChangeView(inside, null, null, disableAnimation: true);
            SetOverscroll(-(wanted - inside) * RubberBand);
            e.Handled = true;
        }

        void OnReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!pressed) return;
            pressed = false;
            if (!dragging) return;
            dragging = false;
            anyDragging = false;
            dragEndedAt = sinceDrag.ElapsedMilliseconds;
            row.ReleasePointerCaptures();

            // Speed of the last 100 ms, in the row's own direction (the content moves opposite to the hand).
            var now = clock.ElapsedMilliseconds;
            var recent = samples.Where(s => now - s.Ms <= 100).ToList();
            speed = recent.Count >= 2 && recent[^1].Ms > recent[0].Ms ? -(recent[^1].X - recent[0].X) / (recent[^1].Ms - recent[0].Ms) * 1000 : 0;
            ReleaseOverscroll();
            if (Math.Abs(speed) > 100 && Animations.Enabled) StartThrow();
        }

        // ----- the throw: the row keeps its speed and slows down smoothly -----

        void StartThrow()
        {
            throwing = true;
            lastFrame = clock.ElapsedMilliseconds;
            CompositionTarget.Rendering += OnFrame;
        }

        void StopThrow()
        {
            if (!throwing) return;
            throwing = false;
            CompositionTarget.Rendering -= OnFrame;
        }

        void OnFrame(object? sender, object e)
        {
            var now = clock.ElapsedMilliseconds;
            var dt = Math.Min(now - lastFrame, 50) / 1000.0; // a long frame must not fling the row
            lastFrame = now;
            var offset = row.HorizontalOffset + speed * dt;
            var clamped = Math.Clamp(offset, 0, row.ScrollableWidth);
            row.ChangeView(clamped, null, null, disableAnimation: true);
            speed *= Math.Exp(-dt * 1000 / ThrowDecayMs);
            if (clamped != offset || Math.Abs(speed) < StopSpeed) StopThrow(); // reached an end, or slow enough to stop
        }

        // ----- rubber band: the content is shifted a little past an end, then eased back -----

        void SetOverscroll(double x)
        {
            if (row.Content is not UIElement content) return;
            ElementCompositionPreview.SetIsTranslationEnabled(content, true);
            ElementCompositionPreview.GetElementVisual(content).Properties.InsertVector3("Translation", new Vector3((float)x, 0, 0));
        }

        void ReleaseOverscroll()
        {
            if (row.Content is not UIElement content) return;
            var visual = ElementCompositionPreview.GetElementVisual(content);
            ElementCompositionPreview.SetIsTranslationEnabled(content, true);
            var compositor = visual.Compositor;
            var back = compositor.CreateVector3KeyFrameAnimation();
            back.InsertKeyFrame(1f, Vector3.Zero, compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.8f), new Vector2(0.2f, 1f)));
            back.Duration = TimeSpan.FromMilliseconds(Animations.Enabled ? 300 : 1);
            visual.StartAnimation("Translation", back);
        }
    }
}
