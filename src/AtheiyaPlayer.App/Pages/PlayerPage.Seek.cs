using AtheiyaPlayer_App.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AtheiyaPlayer_App.Pages;

/// <summary>Moving in time: double-click on a side of the picture, and the preview above the time bar.</summary>
public sealed partial class PlayerPage
{
    const double PreviewWidth = 256;
    const double ThumbWidth = 18; // the slider's thumb: its centre never reaches the very ends of the bar

    readonly Dictionary<int, BitmapImage> previewSheets = [];
    DispatcherQueueTimer? hintTimer;

    // ----- double-click -----

    void Root_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (player is null || failed || NextBox.Visibility == Visibility.Visible || IsOnControl(e.OriginalSource)) return;
        var forward = e.GetPosition(Root).X > Root.ActualWidth / 2;
        SeekTo(PositionMs + (forward ? 1000 : -1000) * Preferences.SkipSeconds);
        SkipHintText.Text = $"{(forward ? "+" : "−")}{Preferences.SkipSeconds} s";
        SkipHint.HorizontalAlignment = forward ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Motion.FadeIn(SkipHint, 120);
        hintTimer?.Stop();
        hintTimer = DispatcherQueue.CreateTimer();
        hintTimer.Interval = TimeSpan.FromMilliseconds(600);
        hintTimer.IsRepeating = false;
        hintTimer.Tick += (_, _) => SkipHint.Visibility = Visibility.Collapsed;
        hintTimer.Start();
    }

    // ----- preview -----

    void PreparePreview()
    {
        // handledEventsToo: the slider keeps the pointer's moves to itself while it is dragged.
        Scrub.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, e) => ShowPreview(e.GetCurrentPoint(Scrub).Position.X)), true);
        Scrub.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler((_, _) => PreviewBox.Visibility = Visibility.Collapsed), true);
        Scrub.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => PreviewBox.Visibility = Visibility.Collapsed), true);
    }

    void ForgetPreviews()
    {
        previewSheets.Clear();
        PreviewImage.Source = null;
        PreviewBox.Visibility = Visibility.Collapsed;
    }

    /// <summary>Shows the moment under the pointer, <paramref name="x"/> pixels along the bar.</summary>
    void ShowPreview(double x)
    {
        if (LengthMs <= 0 || Scrub.ActualWidth <= ThumbWidth) return;
        var ms = (long)(Math.Clamp((x - ThumbWidth / 2) / (Scrub.ActualWidth - ThumbWidth), 0, 1) * LengthMs);
        PreviewTime.Text = Format(ms);
        var hasPicture = args.LocalPath is null && detail.Trickplay is not null;
        PreviewFrame.Visibility = hasPicture ? Visibility.Visible : Visibility.Collapsed;
        if (hasPicture) ShowPicture(ms);

        PreviewBox.Visibility = Visibility.Visible;
        PreviewBox.UpdateLayout();
        var bar = Scrub.TransformToVisual(Root).TransformPoint(new(0, 0));
        var left = Math.Clamp(bar.X + x - PreviewBox.ActualWidth / 2, 12, Math.Max(12, Root.ActualWidth - PreviewBox.ActualWidth - 12));
        PreviewBox.Margin = new Thickness(left, 0, 0, Root.ActualHeight - bar.Y + 6);
    }

    /// <summary>Slides the sheet of small pictures so that the right one is in the frame.</summary>
    void ShowPicture(long ms)
    {
        var t = detail.Trickplay!;
        var (sheet, column, row) = t.At(ms);
        var height = Math.Round(PreviewWidth * t.Height / t.Width);
        if (!previewSheets.TryGetValue(sheet, out var picture))
            previewSheets[sheet] = picture = new BitmapImage(AppServices.Client.TrickplayUrl(detail.Id, detail.MediaSourceId, t, sheet));
        if (PreviewImage.Source != picture) PreviewImage.Source = picture;
        (PreviewFrame.Width, PreviewFrame.Height) = (PreviewWidth, height);
        (PreviewImage.Width, PreviewImage.Height) = (PreviewWidth * t.Columns, height * t.Rows);
        Canvas.SetLeft(PreviewImage, -column * PreviewWidth);
        Canvas.SetTop(PreviewImage, -row * height);
    }
}
