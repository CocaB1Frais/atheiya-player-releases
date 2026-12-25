using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using LibVLCSharp.Platforms.Windows;
using LibVLCSharp.Shared;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using VirtualKey = Windows.System.VirtualKey;

namespace AtheiyaPlayer_App.Pages;

/// <summary>
/// The player (LibVLC, docs/spikes/player.md): the original file in Direct Play, or a stream the server converts when a lower quality
/// is chosen. Changing quality, or audio or subtitles while converting, restarts the stream at the same second.
/// The navigation parameter is a <see cref="PlayerArgs"/>.
/// </summary>
public sealed partial class PlayerPage : Page
{
    static bool vlcCoreReady;

    readonly CancellationTokenSource leaving = new();
    PlayerArgs args = null!;
    ItemDetail detail = null!;
    StreamQuality quality = StreamQualities.Original;
    int? audioIndex, subtitleIndex;
    VideoView? video;
    LibVLC? lib;
    MediaPlayer? player;
    Media? media;
    PlaybackReporter? reporter;
    DispatcherQueueTimer? tick, hideTimer, seekTimer, noticeTimer;
    DateTime startedAt, lastReport;
    long lastPositionMs, scrubTargetMs;
    long? pendingSeekMs;
    double? pendingPercent;
    bool playing, resumeApplied, tracksApplied, pictureShown, failed, updatingScrubber, userSwitch;
    (StreamQuality Quality, int? Audio, int? Subtitle, long PositionMs)? before; // what played until the user changed something

    bool Transcoding => quality.MaxBitrate is not null;

    // The converted stream is a playlist of the whole film (the server cuts the pieces when asked), so it seeks like a file.
    long RuntimeMs => detail.RuntimeTicks is { } t ? t / 10_000 : (detail.RuntimeMinutes ?? 0) * 60_000L;
    long PositionMs => Math.Max(player?.Time ?? 0, 0);
    long LengthMs => player?.Length > 0 ? player.Length : RuntimeMs;

    public PlayerPage()
    {
        InitializeComponent();
        FadeControls();
        AutomationProperties.SetName(BackButton, Fr.Back);
        var skip = Preferences.SkipSeconds;
        (SkipBackButton.Content, SkipForwardButton.Content) = ($"−{skip}", $"+{skip}");
        AutomationProperties.SetName(SkipBackButton, string.Format(Fr.SkipBack, skip));
        AutomationProperties.SetName(SkipForwardButton, string.Format(Fr.SkipForward, skip));
        VolumeSlider.Value = Preferences.Volume;
        NextPlayButton.Content = Fr.NextEpisodePlay;
        NextStopButton.Content = Fr.NextEpisodeStop;
        AutomationProperties.SetName(PlayPauseButton, Fr.PlayPause);
        AutomationProperties.SetName(FullscreenButton, Fr.Fullscreen);
        AutomationProperties.SetName(VolumeSlider, Fr.VolumeLabel);
        AutomationProperties.SetName(SettingsButton, Fr.SettingsLabel);
        AutomationProperties.SetName(Scrub, Fr.PlayPause);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        args = (PlayerArgs)e.Parameter;
        detail = args.Detail;
        (quality, audioIndex, subtitleIndex) = (args.Quality, args.AudioStreamIndex, args.SubtitleStreamIndex);
        TitleText.Text = detail.Name;
        UpdateBadge();
        BuildSettingsMenu();
        if (!vlcCoreReady) { Core.Initialize(); vlcCoreReady = true; } // not at startup: it costs launch time
        video = new VideoView();
        video.Initialized += OnVideoInitialized;
        Root.Children.Insert(0, video);
        if (Preferences.StartFullscreen) SetFullscreen(true);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        SetFullscreen(false);
        StopPlayer();
    }

    void Page_Loaded(object sender, RoutedEventArgs e) => Focus(FocusState.Programmatic);

    void OnVideoInitialized(object? sender, InitializedEventArgs e)
    {
        try
        {
            if (args.LocalPath is null && AppServices.Client.Session is null) { Fail(); return; }
            lib = new LibVLC(enableDebugLogs: false, [.. e.SwapChainOptions, .. SubtitleOptions()]);
            player = new MediaPlayer(lib);
            video!.MediaPlayer = player;
            player.Playing += (_, _) => DispatcherQueue.TryEnqueue(() =>
            {
                playing = true;
                if (player is not null) player.Volume = (int)VolumeSlider.Value; // LibVLC only takes a volume once there is sound
                FrameMeter.Note($"player playing quality={quality.Key} after={(DateTime.Now - startedAt).TotalMilliseconds:F0}ms");
            });
            player.EncounteredError += (_, _) => DispatcherQueue.TryEnqueue(() =>
            {
                FrameMeter.Note($"player error quality={quality.Key} after={(DateTime.Now - startedAt).TotalMilliseconds:F0}ms");
                OnStreamFailed();
            });
            player.EndReached += (_, _) => DispatcherQueue.TryEnqueue(OnEndReached);

            pendingPercent = args.ResumePercent > 1 ? args.ResumePercent : null; // the length is only known once it plays
            StartMedia(0);

            tick = DispatcherQueue.CreateTimer();
            tick.Interval = TimeSpan.FromMilliseconds(500);
            tick.Tick += (_, _) => OnTick();
            tick.Start();
            hideTimer = DispatcherQueue.CreateTimer();
            hideTimer.Interval = TimeSpan.FromSeconds(3);
            hideTimer.Tick += (_, _) => { if (player?.IsPlaying == true) SetControls(false); };
            hideTimer.Start();
            seekTimer = DispatcherQueue.CreateTimer();
            seekTimer.Interval = TimeSpan.FromMilliseconds(300);
            seekTimer.IsRepeating = false;
            seekTimer.Tick += (_, _) => SeekTo(scrubTargetMs);
        }
        catch (Exception) { Fail(); }
    }

    /// <summary>(Re)starts playback with the current quality and tracks, at <paramref name="startMs"/> into the film.</summary>
    void StartMedia(long startMs)
    {
        if (reporter is not null && resumeApplied) _ = reporter.StopAsync(TimeSpan.FromMilliseconds(lastPositionMs).Ticks, CancellationToken.None);
        pendingSeekMs = startMs > 0 ? startMs : null;
        var previous = media;
        // A downloaded file plays from the disk and tells the server nothing (it may not even be reachable).
        media = args.LocalPath is { } local
            ? new Media(lib!, local, FromType.FromPath)
            : new Media(lib!, AppServices.Client.StreamUrl(detail.Id, detail.MediaSourceId, quality, audioIndex, subtitleIndex));
        reporter = args.LocalPath is null ? new PlaybackReporter(AppServices.Client, detail.Id, detail.MediaSourceId, Transcoding ? "Transcode" : "DirectPlay") : null;
        (playing, resumeApplied, tracksApplied, pictureShown) = (false, false, false, false);
        startedAt = lastReport = DateTime.Now;
        player!.Play(media);
        previous?.Dispose();
        UpdateBadge();
    }

    void UpdateBadge() => DirectPlayText.Text = args.LocalPath is not null ? Fr.PlayingOffline : Transcoding ? string.Format(Fr.Converting, quality.Label) : Fr.DirectPlay;

    /// <summary>
    /// The stream ended: leave only if the film really finished. LibVLC also reports the end of the stream we just replaced,
    /// so an end before any picture is ignored: the 10 s check in <see cref="OnTick"/> catches a stream that never shows.
    /// </summary>
    void OnEndReached()
    {
        FrameMeter.Note($"player end quality={quality.Key} picture={pictureShown} position={lastPositionMs}ms length={LengthMs}ms");
        if (failed || player is null || !pictureShown) return;
        if (LengthMs > 0 && lastPositionMs < LengthMs - 30_000) return;
        if (Preferences.AutoNext && args.LocalPath is null && detail is { IsEpisode: true, SeriesId: { } series }) _ = OfferNextAsync(series);
        else Navigation.Back();
    }

    // ----- the next episode -----

    ItemDetail? next;
    DispatcherQueueTimer? nextTimer;

    /// <summary>The episode is over: shows the one that follows with a countdown, or leaves the player after the last one.</summary>
    async Task OfferNextAsync(string series)
    {
        tick?.Stop(); // it would take the ended stream for one that never started
        var ok = await Navigation.RunAsync(async () =>
        {
            var following = await AppServices.Client.GetEpisodeAfterAsync(series, detail.Id, leaving.Token);
            next = following is null ? null : await AppServices.Client.GetDetailAsync(following.Id, leaving.Token);
        }, _ => { });
        if (leaving.IsCancellationRequested) return;
        if (!ok || next is not { MediaSourceId.Length: > 0 }) { Navigation.Back(); return; }

        NextTitleText.Text = next.SeasonNumber is { } s && next.EpisodeNumber is { } n ? $"S{s} · É{n} · {next.Name}" : next.Name;
        var left = 10;
        NextCountText.Text = string.Format(Fr.NextEpisodeIn, left);
        NextBox.Visibility = Visibility.Visible;
        Motion.Appear(NextBox);
        nextTimer = DispatcherQueue.CreateTimer();
        nextTimer.Interval = TimeSpan.FromSeconds(1);
        nextTimer.Tick += (_, _) =>
        {
            NextCountText.Text = string.Format(Fr.NextEpisodeIn, --left);
            if (left <= 0) PlayNext();
        };
        nextTimer.Start();
    }

    void NextPlay_Click(object sender, RoutedEventArgs e) => PlayNext();

    void PlayNext()
    {
        nextTimer?.Stop();
        if (next is not { } following || player is null) return;
        next = null;
        NextBox.Visibility = Visibility.Collapsed;
        if (quality == Preferences.QualityFor(detail)) quality = Preferences.QualityFor(following); // a quality picked for this evening stays
        detail = following;
        (audioIndex, subtitleIndex) = (Preferences.AudioFor(following), Preferences.SubtitleFor(following));
        (before, userSwitch) = (null, false);
        TitleText.Text = following.Name;
        StartMedia(0); // also tells the server where the previous episode stopped, from lastPositionMs
        lastPositionMs = 0;
        pendingPercent = following.ResumePercent is > 1 and var percent ? percent : null;
        BuildSettingsMenu();
        tick?.Start();
        Focus(FocusState.Programmatic);
    }

    /// <summary>The size and colour of the settings page, for subtitles LibVLC draws itself.</summary>
    static string[] SubtitleOptions()
    {
        var color = int.TryParse(Preferences.SubtitleColor, System.Globalization.NumberStyles.HexNumber, null, out var rgb) ? rgb & 0xFFFFFF : 0xFFFFFF;
        return [$"--sub-text-scale={Preferences.SubtitleScale}", $"--freetype-color={color}"];
    }

    void OnTick()
    {
        if (player is null || failed) return;
        var time = player.Time;
        if (time > 0 && !pictureShown)
        {
            pictureShown = true;
            userSwitch = false; // the stream the user asked for is playing: nothing to go back to
            before = null;
            FrameMeter.Note($"player first picture quality={quality.Key} after={(DateTime.Now - startedAt).TotalMilliseconds:F0}ms");
        }

        // Nothing on screen after 10 s (file missing, codec refused, stream refused): say so.
        if (time <= 0 && (DateTime.Now - startedAt).TotalSeconds > 10)
        {
            FrameMeter.Note($"player no picture quality={quality.Key} state={player.State} time={time} length={player.Length} url={System.Text.RegularExpressions.Regex.Replace(media?.Mrl ?? "", "ApiKey=[^&]+", "ApiKey=x")}");
            OnStreamFailed();
            return;
        }

        var position = PositionMs;
        var length = LengthMs;
        if (time > 0) lastPositionMs = position;

        if (playing && !resumeApplied && player.Length > 0)
        {
            resumeApplied = true;
            _ = reporter?.StartAsync(TimeSpan.FromMilliseconds(position).Ticks, leaving.Token);
            if (pendingSeekMs is { } ms) player.Time = ms;
            else if (pendingPercent is { } percent) player.Position = (float)(percent / 100);
            pendingSeekMs = null;
            pendingPercent = null;
        }
        if (playing && !tracksApplied && !Transcoding && player.AudioTrackCount > 0)
        {
            tracksApplied = true;
            ApplyAudio();
            ApplySubtitle();
        }

        updatingScrubber = true;
        Scrub.Value = length > 0 ? Math.Clamp(position * 1000.0 / length, 0, 1000) : 0;
        updatingScrubber = false;
        TimeText.Text = Format(position);
        RemainText.Text = "−" + Format(Math.Max(length - position, 0));
        PlayPauseIcon.Glyph = player.IsPlaying ? "" : "";

        if (resumeApplied && (DateTime.Now - lastReport).TotalSeconds >= 10) Report();
    }

    void Report()
    {
        lastReport = DateTime.Now;
        if (media?.Statistics is { } st) FrameMeter.Note($"video displayed={st.DisplayedPictures} lost={st.LostPictures} decoded={st.DecodedVideo}");
        if (player is not null) _ = reporter?.ProgressAsync(TimeSpan.FromMilliseconds(lastPositionMs).Ticks, !player.IsPlaying, leaving.Token);
    }

    // ----- audio and subtitles in the original file: LibVLC's tracks of the same rank as the server's -----

    void ApplyAudio()
    {
        var ids = player!.AudioTrackDescription.Where(t => t.Id >= 0).ToArray();
        var rank = detail.Audio.ToList().FindIndex(t => t.Index == audioIndex);
        if (rank >= 0 && rank < ids.Length) player.SetAudioTrack(ids[rank].Id);
    }

    void ApplySubtitle()
    {
        var ids = player!.SpuDescription.Where(t => t.Id >= 0).ToArray();
        var rank = detail.Subtitles.ToList().FindIndex(t => t.Index == subtitleIndex);
        if (rank >= 0 && rank < ids.Length) player.SetSpu(ids[rank].Id); else player.SetSpu(-1);
    }

    // ----- settings: quality, audio, subtitles -----

    void BuildSettingsMenu()
    {
        var menu = new MenuFlyout();
        var group = Guid.NewGuid().ToString("N");
        if (args.LocalPath is null) // the downloaded file is the original: there is nothing to convert
        {
            var qualityMenu = new MenuFlyoutSubItem { Text = Fr.Quality };
            foreach (var q in StreamQualities.All) qualityMenu.Items.Add(Radio(q.Label, group + "q", q == quality, () => Switch(q, audioIndex, subtitleIndex)));
            menu.Items.Add(qualityMenu);
        }
        if (detail.Audio.Count > 0)
        {
            var audioMenu = new MenuFlyoutSubItem { Text = Fr.Audio };
            foreach (var t in detail.Audio) audioMenu.Items.Add(Radio(t.Label, group + "a", t.Index == audioIndex, () => ChooseTrack(t.Index, subtitleIndex)));
            menu.Items.Add(audioMenu);
        }
        if (detail.Subtitles.Count > 0)
        {
            var subtitleMenu = new MenuFlyoutSubItem { Text = Fr.Subtitles };
            subtitleMenu.Items.Add(Radio(Fr.NoSubtitles, group + "s", subtitleIndex is null, () => ChooseTrack(audioIndex, null)));
            foreach (var t in detail.Subtitles) subtitleMenu.Items.Add(Radio(t.Label, group + "s", t.Index == subtitleIndex, () => ChooseTrack(audioIndex, t.Index)));
            menu.Items.Add(subtitleMenu);
        }
        SettingsButton.Flyout = menu;
    }

    static RadioMenuFlyoutItem Radio(string text, string group, bool on, Action click)
    {
        var item = new RadioMenuFlyoutItem { Text = text, GroupName = group, IsChecked = on };
        item.Click += (_, _) => click();
        return item;
    }

    /// <summary>The original file switches track in place; a converted stream is restarted because the server picks the tracks.</summary>
    void ChooseTrack(int? audio, int? subtitle)
    {
        if (audio == audioIndex && subtitle == subtitleIndex) return;
        if (Transcoding) { Switch(quality, audio, subtitle); return; }
        (audioIndex, subtitleIndex) = (audio, subtitle);
        if (player is not null) { ApplyAudio(); ApplySubtitle(); }
        BuildSettingsMenu();
    }

    /// <summary>Starts the stream again with other settings at the second we are at, remembering what to go back to.</summary>
    void Switch(StreamQuality newQuality, int? audio, int? subtitle)
    {
        if (player is null || (newQuality == quality && audio == audioIndex && subtitle == subtitleIndex)) return;
        var position = PositionMs;
        before = (quality, audioIndex, subtitleIndex, position);
        (quality, audioIndex, subtitleIndex) = (newQuality, audio, subtitle);
        userSwitch = true;
        StartMedia(position);
        BuildSettingsMenu();
    }

    /// <summary>
    /// The stream did not start. If the user had just asked for it: say so and go back to what was playing, at the same second.
    /// Otherwise (first start, or going back also failed): the "Lecture impossible" screen.
    /// </summary>
    void OnStreamFailed()
    {
        if (failed) return;
        if (userSwitch && before is { } was)
        {
            userSwitch = false;
            before = null;
            Notice(Fr.QualityChangeFailed);
            (quality, audioIndex, subtitleIndex) = (was.Quality, was.Audio, was.Subtitle);
            StartMedia(was.PositionMs);
            BuildSettingsMenu();
            return;
        }
        Fail();
    }

    void Notice(string text)
    {
        NoticeText.Text = text;
        NoticeBox.Visibility = Visibility.Visible;
        noticeTimer?.Stop();
        noticeTimer = DispatcherQueue.CreateTimer();
        noticeTimer.Interval = TimeSpan.FromSeconds(5);
        noticeTimer.IsRepeating = false;
        noticeTimer.Tick += (_, _) => NoticeBox.Visibility = Visibility.Collapsed;
        noticeTimer.Start();
    }

    // Review focus: a stream that will not start must not leave a frozen black player.
    void Fail()
    {
        if (failed) return;
        failed = true;
        StopPlayer();
        SetControls(true);
        ErrorText.Text = Fr.PlaybackFailed;
        ErrorText.Visibility = Visibility.Visible;
        _ = BackLaterAsync();
    }

    async Task BackLaterAsync()
    {
        try { await Task.Delay(2000, leaving.Token); }
        catch (OperationCanceledException) { return; }
        Navigation.Back();
    }

    void StopPlayer()
    {
        tick?.Stop();
        hideTimer?.Stop();
        seekTimer?.Stop();
        noticeTimer?.Stop();
        nextTimer?.Stop();
        if (player is not null) Preferences.Volume = (int)VolumeSlider.Value;
        if (resumeApplied && reporter is not null) _ = reporter.StopAsync(TimeSpan.FromMilliseconds(lastPositionMs).Ticks, CancellationToken.None);
        var (p, m, l) = (player, media, lib);
        player = null; media = null; lib = null; playing = false; resumeApplied = false;
        if (video is not null) video.MediaPlayer = null;
        // Stopping can block for a moment: keep it off the interface thread.
        Task.Run(() => { try { p?.Stop(); } catch (Exception) { } p?.Dispose(); m?.Dispose(); l?.Dispose(); });
    }

    // ----- controls -----

    /// <summary>The controls fade in and out (0.2 s) instead of snapping, whenever their Opacity is set.</summary>
    void FadeControls()
    {
        if (!Animations.Enabled) return;
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(Controls);
        var compositor = visual.Compositor;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.Target = "Opacity";
        fade.InsertExpressionKeyFrame(1f, "this.FinalValue", compositor.CreateCubicBezierEasingFunction(new System.Numerics.Vector2(0.2f, 0.8f), new System.Numerics.Vector2(0.2f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(200);
        var animations = compositor.CreateImplicitAnimationCollection();
        animations["Opacity"] = fade;
        visual.ImplicitAnimations = animations;
    }

    void SetControls(bool visible)
    {
        Controls.Opacity = visible ? 1 : 0;
        Controls.IsHitTestVisible = visible;
    }

    void Page_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        SetControls(true);
        hideTimer?.Stop();
        hideTimer?.Start();
    }

    void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Between two episodes the keys act on the countdown: there is nothing to pause or seek.
        if (NextBox.Visibility == Visibility.Visible)
        {
            if (e.Key == VirtualKey.Space) PlayNext();
            else if (e.Key == VirtualKey.Escape) Navigation.Back();
            else return;
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case VirtualKey.Space: PlayPause_Click(sender, e); break;
            case VirtualKey.Left: SkipBack_Click(sender, e); break;
            case VirtualKey.Right: SkipForward_Click(sender, e); break;
            case VirtualKey.F: SetFullscreen(!IsFullscreen); break;
            case VirtualKey.Escape: if (IsFullscreen) SetFullscreen(false); else Navigation.Back(); break;
            default: return;
        }
        e.Handled = true;
    }

    void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (player is null) return;
        if (player.IsPlaying) player.Pause(); else player.Play();
        SetControls(true);
        Report();
    }

    void SkipBack_Click(object sender, RoutedEventArgs e) => SeekTo(PositionMs - Preferences.SkipSeconds * 1000);

    void SkipForward_Click(object sender, RoutedEventArgs e) => SeekTo(PositionMs + Preferences.SkipSeconds * 1000);

    /// <summary>Moves to a second of the film. In a converted stream that means starting it again from there.</summary>
    void SeekTo(long ms)
    {
        if (player is null || LengthMs <= 0) return;
        ms = Math.Clamp(ms, 0, LengthMs);
        player.Time = ms;
        lastPositionMs = ms;
        Report();
    }

    void Scrub_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (updatingScrubber || player is null || LengthMs <= 0) return;
        scrubTargetMs = (long)(e.NewValue / 1000 * LengthMs);
        seekTimer?.Stop(); // wait for the drag to settle: a converted stream restarts at each seek
        seekTimer?.Start();
    }

    void Volume_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (player is not null) player.Volume = (int)e.NewValue;
    }

    bool IsFullscreen => Navigation.Window?.AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;

    void SetFullscreen(bool on)
    {
        if (Navigation.Window?.AppWindow is not { } w || IsFullscreen == on) return;
        w.SetPresenter(on ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Default);
    }

    void Fullscreen_Click(object sender, RoutedEventArgs e) => SetFullscreen(!IsFullscreen);

    void Back_Click(object sender, RoutedEventArgs e) => Navigation.Back();

    static string Format(long ms) => TimeSpan.FromMilliseconds(ms).ToString(ms >= 3_600_000 ? @"h\:mm\:ss" : @"m\:ss");
}
