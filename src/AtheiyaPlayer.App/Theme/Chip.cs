using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Theme;

static class Chip
{
    /// <summary>Shows a ChipButton (or nav-style button) as on (accent) or off (glass).</summary>
    public static void Highlight(Button button, bool on)
    {
        button.Background = on ? Services.Appearance.AccentBrush : new SolidColorBrush(Windows.UI.Color.FromArgb(0x14, 255, 255, 255));
        button.Foreground = on ? Services.Appearance.OnAccentBrush : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 208, 210, 230));
    }
}
