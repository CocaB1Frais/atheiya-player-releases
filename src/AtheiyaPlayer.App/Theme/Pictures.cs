using AtheiyaPlayer_App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtheiyaPlayer_App.Theme;

/// <summary>
/// <c>theme:Pictures.FadeIn="True"</c> on an Image: the picture melts in over its placeholder once it is decoded. Pictures arrive after
/// the page, so without it they pop in one by one and hide the page's own arrival.
/// </summary>
public static class Pictures
{
    public static readonly DependencyProperty FadeInProperty =
        DependencyProperty.RegisterAttached("FadeIn", typeof(bool), typeof(Pictures), new PropertyMetadata(false, OnChanged));

    public static bool GetFadeIn(Image image) => (bool)image.GetValue(FadeInProperty);

    public static void SetFadeIn(Image image, bool value) => image.SetValue(FadeInProperty, value);

    static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Image image) return;
        image.ImageOpened -= OnOpened;
        if ((bool)e.NewValue) image.ImageOpened += OnOpened;
    }

    static void OnOpened(object sender, RoutedEventArgs e) => Motion.FadeIn((Image)sender);
}
