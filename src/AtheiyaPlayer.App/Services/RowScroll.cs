using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// A row of cards scrolls sideways, but a mouse wheel turned over it must still scroll the page up and down. A ScrollViewer that can only
/// scroll horizontally turns the wheel into a sideways scroll and eats it, which blocks scrolling the page whenever the pointer is on a row.
/// Shift + wheel, a sideways wheel and dragging still move the row.
/// </summary>
static class RowScroll
{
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
}
