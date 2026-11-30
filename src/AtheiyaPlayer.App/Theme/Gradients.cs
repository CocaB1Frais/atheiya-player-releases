using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Theme;

static class Gradients
{
    /// <summary>A dark colour gradient whose hue comes from the name: the same name always gets the same colours.</summary>
    public static Brush ForName(string name)
    {
        var hue = Math.Abs(name.Aggregate(17, (h, c) => h * 31 + c)) % 360;
        return new LinearGradientBrush
        {
            StartPoint = new(0.2, 0), EndPoint = new(0.8, 1),
            GradientStops =
            {
                new GradientStop { Color = Hsl.ToColor(hue, .65, .40), Offset = 0 },
                new GradientStop { Color = Hsl.ToColor((hue + 40) % 360, .60, .16), Offset = 1 },
            },
        };
    }
}
