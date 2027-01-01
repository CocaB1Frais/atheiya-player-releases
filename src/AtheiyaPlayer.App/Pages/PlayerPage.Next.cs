using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace AtheiyaPlayer_App.Pages;

/// <summary>Going from one episode to another: the buttons of the bar, and the screen shown at the end of an episode.</summary>
public sealed partial class PlayerPage
{
    Episode? previousEpisode, nextEpisode;
    ItemDetail? offered; // the episode of the end screen
    DispatcherQueueTimer? nextTimer;
    bool stepping;

    /// <summary>An episode played from the server: it has neighbours to go to. A downloaded one plays alone.</summary>
    bool InSeries => args.LocalPath is null && detail is { IsEpisode: true, SeriesId: not null };

    void PrepareNextBox()
    {
        NextPlayLight.Text = NextPlayDark.Text = Fr.NextEpisodePlay;
        NextBackButton.Content = Fr.BackToSeries;
        AutomationProperties.SetName(NextPlayButton, Fr.NextEpisodePlay);
        foreach (var (button, name) in new[] { (PreviousButton, Fr.PreviousEpisode), (NextButton, Fr.NextEpisode) })
        {
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
        }
    }

    /// <summary>Finds the episodes around this one and shows their buttons; the one missing at an end of the series is greyed.</summary>
    async Task LoadNeighboursAsync()
    {
        (previousEpisode, nextEpisode) = (null, null);
        PreviousButton.IsEnabled = NextButton.IsEnabled = false;
        PreviousButton.Visibility = NextButton.Visibility = InSeries ? Visibility.Visible : Visibility.Collapsed;
        if (!InSeries) return;
        var of = detail;
        (Episode? Previous, Episode? Next) around = default;
        // No message on failure: the film plays on, only the two buttons stay grey.
        if (!await Navigation.RunAsync(async () => around = await AppServices.Client.GetNeighboursAsync(of.SeriesId!, of.Id, leaving.Token), _ => { })) return;
        if (of != detail) return; // another episode started meanwhile
        (previousEpisode, nextEpisode) = around;
        PreviousButton.IsEnabled = previousEpisode is not null;
        NextButton.IsEnabled = nextEpisode is not null;
        var next = nextEpisode;
        if (next is not null) ToolTipService.SetToolTip(NextButton, $"{Fr.NextEpisode} · {next.Name}");
    }

    async Task<ItemDetail?> PlayableAsync(Episode? episode)
    {
        if (episode is null) return null;
        ItemDetail? found = null;
        await Navigation.RunAsync(async () => found = await AppServices.Client.GetDetailAsync(episode.Id, leaving.Token), _ => { });
        return found is { MediaSourceId.Length: > 0 } ? found : null;
    }

    async void Previous_Click(object sender, RoutedEventArgs e) => await StepToAsync(previousEpisode);

    async void Next_Click(object sender, RoutedEventArgs e) => await StepToAsync(nextEpisode);

    async Task StepToAsync(Episode? episode)
    {
        if (stepping || episode is null) return;
        stepping = true;
        var found = await PlayableAsync(episode);
        stepping = false;
        if (leaving.IsCancellationRequested || NextBox.Visibility == Visibility.Visible) return; // left, or the episode ended meanwhile
        if (found is null) Notice(Fr.EpisodeUnavailable); else Play(found);
    }

    /// <summary>Plays another episode in this same player.</summary>
    void Play(ItemDetail episode)
    {
        nextTimer?.Stop();
        if (player is null) return;
        NextBox.Visibility = Visibility.Collapsed;
        if (quality == Preferences.QualityFor(detail)) quality = Preferences.QualityFor(episode); // a quality picked for this evening stays
        detail = episode;
        (audioIndex, subtitleIndex) = (Preferences.AudioFor(episode), Preferences.SubtitleFor(episode));
        (before, userSwitch) = (null, false);
        TitleText.Text = episode.Name;
        StartMedia(0); // also tells the server where the previous episode stopped, from lastPositionMs
        lastPositionMs = 0;
        pendingPercent = episode.ResumePercent is > 1 and var percent ? percent : null;
        ForgetPreviews();
        BuildSettingsMenu();
        tick?.Start();
        _ = LoadNeighboursAsync();
        Focus(FocusState.Programmatic);
    }

    // ----- the end of an episode -----

    /// <summary>Shows the episode that follows, and starts it after the delay of the settings; leaves the player after the last one.</summary>
    async Task OfferNextAsync()
    {
        tick?.Stop(); // it would take the ended stream for one that never started
        if (nextEpisode is null) await LoadNeighboursAsync(); // the last one, or the first call failed: ask again
        offered = await PlayableAsync(nextEpisode);
        if (leaving.IsCancellationRequested) return;
        if (offered is not { } next) { Navigation.Back(); return; }

        NextKicker.Text = string.Join(" · ", new[]
        {
            Fr.NextEpisode, next.SeasonNumber is { } s && next.EpisodeNumber is { } n ? $"S{s} É{n}" : null,
            next.RuntimeMinutes is { } m ? string.Format(Fr.RuntimeMinutes, m) : null,
        }.Where(t => t is not null));
        NextTitleText.Text = next.Name;
        NextOverview.Text = next.Overview ?? "";
        NextOverview.Visibility = string.IsNullOrEmpty(next.Overview) ? Visibility.Collapsed : Visibility.Visible;
        NextImage.Source = null;
        _ = LoadNextPictureAsync(next);
        NextBox.Visibility = Visibility.Visible;
        Motion.Appear(NextBox);
        NextBox.UpdateLayout(); // the button's width is what its countdown uncovers
        StartCountdown(Preferences.NextDelay);
        Focus(FocusState.Programmatic);
    }

    async Task LoadNextPictureAsync(ItemDetail next)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(next.Id, ImageKind.Primary, 1080), leaving.Token);
            if (path is null || leaving.IsCancellationRequested || offered != next) return;
            NextImage.Source = CardVm.Load(path, 1080);
            Motion.Drift(NextImage);
        }
        catch (OperationCanceledException) { /* left the player */ }
    }

    /// <summary>With 0 seconds nothing starts by itself: the screen waits for a click.</summary>
    void StartCountdown(int seconds)
    {
        nextTimer?.Stop();
        nextTimer = null;
        NextHint.Text = seconds > 0 ? string.Format(Fr.NextEpisodeIn, seconds) : "";
        Motion.Uncover(NextFill);
        if (seconds <= 0) return;
        Motion.Fill(NextFill, seconds);
        var left = seconds;
        nextTimer = DispatcherQueue.CreateTimer();
        nextTimer.Interval = TimeSpan.FromSeconds(1);
        nextTimer.Tick += (_, _) =>
        {
            if (--left <= 0) PlayOffered();
            else NextHint.Text = string.Format(Fr.NextEpisodeIn, left);
        };
        nextTimer.Start();
    }

    bool Counting => nextTimer?.IsRunning == true;

    void StopCountdown()
    {
        if (!Counting) return;
        nextTimer!.Stop();
        Motion.Uncover(NextFill);
        NextHint.Text = Fr.NextEpisodeStopped;
    }

    void PlayOffered() { if (offered is { } next) Play(next); }

    void NextPlay_Click(object sender, RoutedEventArgs e) => PlayOffered();

    void NextBack_Click(object sender, RoutedEventArgs e) => LeaveForSeries();

    void LeaveForSeries() { if (detail.SeriesId is { } id) Navigation.LeavePlayerFor(typeof(SeriesPage), id); else Navigation.Back(); }

    void NextBox_Tapped(object sender, TappedRoutedEventArgs e) { if (!IsOnControl(e.OriginalSource)) StopCountdown(); }

    /// <summary>Space plays; Escape first stops the countdown, then leaves. True when the key did something.</summary>
    bool NextBoxKey(VirtualKey key)
    {
        switch (key)
        {
            case VirtualKey.Space: PlayOffered(); return true;
            case VirtualKey.Escape: if (Counting) StopCountdown(); else LeaveForSeries(); return true;
            default: return false;
        }
    }

    /// <summary>Whether the pointer was on a button or a slider, which have their own use of a click.</summary>
    static bool IsOnControl(object source)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase or Slider) return true;
        return false;
    }
}
