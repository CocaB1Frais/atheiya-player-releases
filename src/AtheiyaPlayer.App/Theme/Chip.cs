using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Theme;

static class Chip
{
    /// <summary>Shows a ChipButton (or nav-style button) as on (white) or off (glass).</summary>
    public static void Highlight(Button button, bool on)
    {
        button.Background = new SolidColorBrush(on ? Microsoft.UI.Colors.White : Windows.UI.Color.FromArgb(0x14, 255, 255, 255));
        button.Foreground = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 17, 17, 17) : Windows.UI.Color.FromArgb(255, 208, 210, 230));
    }
}
