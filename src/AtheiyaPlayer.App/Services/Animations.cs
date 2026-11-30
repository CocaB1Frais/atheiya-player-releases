using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace AtheiyaPlayer_App.Services;

static class Animations
{
    // The app's own switch (account menu), on by default. It does not follow Windows' "Show animations": on Willy's PC that
    // Windows setting is off, and he asked for smooth movement. A file next to the other data remembers "off".
    static readonly string offFlag = Path.Combine(AppServices.DataDir, "animations-off");

    public static bool Enabled { get; private set; } = !File.Exists(offFlag);

    public static void SetEnabled(bool on)
    {
        Enabled = on;
        if (on) File.Delete(offFlag); else File.WriteAllText(offFlag, "");
    }

    /// <summary>
    /// Makes an element glide (450 ms, gentle start and end) to its new position when the layout moves it, for example when the
    /// window is resized, instead of jumping. Call it once the element is loaded: before that its visual is replaced and the glide
    /// is lost. Does nothing when animations are switched off.
    /// </summary>
    public static void SmoothReflow(UIElement element)
    {
        if (!Enabled) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var glide = compositor.CreateVector3KeyFrameAnimation();
        glide.Target = "Offset";
        glide.Duration = TimeSpan.FromMilliseconds(450);
        glide.InsertExpressionKeyFrame(1f, "this.FinalValue", compositor.CreateCubicBezierEasingFunction(new(0.4f, 0f), new(0.2f, 1f)));
        var animations = compositor.CreateImplicitAnimationCollection();
        animations["Offset"] = glide;
        visual.ImplicitAnimations = animations;
    }

    /// <summary>Removes the glide, so a recycled element is not seen flying from its old place to its new one.</summary>
    public static void StopSmoothReflow(UIElement element) =>
        ElementCompositionPreview.GetElementVisual(element).ImplicitAnimations = null;
}
