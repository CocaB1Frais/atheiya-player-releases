using AtheiyaPlayer_App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Controls;

/// <summary>
/// The "À regarder" button of a film or series page: a ghost pill with a plus, turning white with a check once the title is in the list.
/// The page calls <c>Refresh</c> when the title is known.
/// </summary>
static class WatchlistButton
{
    public static (Button Button, Action Refresh) Create(Func<string> itemId)
    {
        var icon = new FontIcon { FontSize = 16 };
        var label = new TextBlock { FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["GhostPillButton"], Height = 46, Padding = new Thickness(18, 0, 22, 0), CornerRadius = new CornerRadius(23),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { icon, label } },
        };

        void Refresh()
        {
            var on = AppServices.Watchlist.Contains(itemId());
            icon.Glyph = on ? "\uE73E" : "\uE710";
            label.Text = on ? Fr.WatchlistIn : Fr.WatchlistButton;
            button.Background = on ? new SolidColorBrush(Microsoft.UI.Colors.White) : (Brush)Application.Current.Resources["FieldBrush"];
            button.Foreground = on ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17)) : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 232, 234, 245));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label.Text);
        }

        button.Click += (_, _) =>
        {
            var on = AppServices.Watchlist.Toggle(itemId());
            Refresh();
            if (on) Motion.Pop(button);
            Navigation.Toast(on ? Fr.ToastWatchlistOn : Fr.ToastWatchlistOff);
            Navigation.NotifyLibraryChanged();
        };
        Refresh();
        return (button, Refresh);
    }
}
