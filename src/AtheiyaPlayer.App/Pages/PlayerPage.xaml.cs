using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using LibVLCSharp.Platforms.Windows;
using LibVLCSharp.Shared;
using LibVLCSharp.Shared.Structures;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Dispatching;
using VirtualKey = Windows.System.VirtualKey;

namespace AtheiyaPlayer_App.Pages;

/// <summary>Direct Play with LibVLC (docs/spikes/player.md). The navigation parameter is a <see cref="PlayerArgs"/>.</summary>
public sealed partial class PlayerPage : Page
{
    static bool vlcCoreReady;

    readonly CancellationTokenSource leaving = new();
    PlayerArgs args = null!;
    VideoView? video;
    LibVLC? lib;
    MediaPlayer? player;
    Media? media;
    PlaybackReporter? reporter;
    DispatcherQueueTimer? tick, hideTimer;
    DateTime startedAt, lastReport;
    long lastTimeMs;
    bool playing, resumeApplied, tracksApplied, failed, updatingScrubber;

    bool Transcoding => args.Quality.MaxBitrate is not null;

    public PlayerPage()
    {
        InitializeComponent();
        DirectPlayText.Text = Fr.DirectPlay;
        AutomationProperties.SetName(BackButton, Fr.Back);
        AutomationProperties.SetName(SkipBackButton, Fr.SkipBack);
        AutomationProperties.SetName(SkipForwardButton, Fr.SkipForward);
        AutomationProperties.SetName(PlayPauseButton, Fr.PlayPause);
        AutomationProperties.SetName(FullscreenButton, Fr.Fullscreen);
        AutomationProperties.SetName(VolumeSlider, Fr.VolumeLabel);
        AutomationProperties.SetName(SubtitleButton, Fr.Subtitles);
        AutomationProperties.SetName(AudioButton, Fr.Audio);
        AutomationProperties.SetName(Scrub, Fr.PlayPause);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        args = (PlayerArgs)e.Parameter;
        TitleText.Text = args.Detail.Name;
        if (!vlcCoreReady) { Core.Initialize(); vlcCoreReady = true; } // not at startup: it costs launch time
        video = new VideoView();
        video.Initialized += OnVideoInitialized;
        Root.Children.Insert(0, video);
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
            if (AppServices.Client.Session is null) { Fail(); return; }
            lib = new LibVLC(enableDebugLogs: false, e.SwapChainOptions);
            player = new MediaPlayer(lib);
            video!.MediaPlayer = player;
            player.Playing += (_, _) => DispatcherQueue.TryEnqueue(() => playing = true);
            player.EncounteredError += (_, _) => DispatcherQueue.TryEnqueue(Fail);
            player.EndReached += (_, _) => DispatcherQueue.TryEnqueue(() => Navigation.Back());

            var d = args.Detail;
            // A converted stream starts at the resume point on the server; the original file is seeked by the player once it plays.
            var startTicks = (long)(args.ResumePercent / 100 * (d.RuntimeMinutes ?? 0) * 600_000_000L);
            media = new Media(lib, AppServices.Client.StreamUrl(d.Id, d.MediaSourceId, args.Quality, args.AudioStreamIndex, args.SubtitleStreamIndex, Transcoding ? startTicks : 0));
            reporter = new PlaybackReporter(AppServices.Client, d.Id, d.MediaSourceId, Transcoding ? "Transcode" : "DirectPlay");
            startedAt = lastReport = DateTime.Now;
            player.Play(media);

            tick = DispatcherQueue.CreateTimer();
            tick.Interval = TimeSpan.FromMilliseconds(500);
            tick.Tick += (_, _) => OnTick();
            tick.Start();
            hideTimer = DispatcherQueue.CreateTimer();
            hideTimer.Interval = TimeSpan.FromSeconds(3);
            hideTimer.Tick += (_, _) => { if (player?.IsPlaying == true) SetControls(false); };
            hideTimer.Start();
        }
        catch (Exception) { Fail(); }
    }

    void OnTick()
    {
        if (player is null || failed) return;
        var length = player.Length;
        var time = player.Time;
        lastTimeMs = Math.Max(time, 0);

        // Nothing on screen after 10 s (file missing, codec refused, stuck connection): say so and go back.
        if (time <= 0 && (DateTime.Now - startedAt).TotalSeconds > 10) { Fail(); return; }

        if (playing && !resumeApplied && length > 0)
        {
            resumeApplied = true;
            _ = reporter!.StartAsync(TimeSpan.FromMilliseconds(Math.Max(time, 0)).Ticks, leaving.Token);
            if (args.ResumePercent > 1 && !Transcoding) player.Position = (float)(args.ResumePercent / 100);
        }
        if (playing && !tracksApplied && !Transcoding && player.AudioTrackCount > 0) ApplyTracks();

        updatingScrubber = true;
        Scrub.Value = length > 0 ? time * 1000.0 / length : 0;
        updatingScrubber = false;
        TimeText.Text = Format(time);
        RemainText.Text = "−" + Format(Math.Max(length - time, 0));
        PlayPauseIcon.Glyph = player.IsPlaying ? "" : "";

        if (resumeApplied && (DateTime.Now - lastReport).TotalSeconds >= 10) Report();
    }

    void Report()
    {
        lastReport = DateTime.Now;
        if (player is not null) _ = reporter?.ProgressAsync(TimeSpan.FromMilliseconds(lastTimeMs).Ticks, !player.IsPlaying, leaving.Token);
    }

    void ApplyTracks()
    {
        tracksApplied = true;
        var audio = player!.AudioTrackDescription.Where(t => t.Id >= 0).ToArray();
        var subs = player.SpuDescription.Where(t => t.Id >= 0).ToArray();
        // The detail page's positions map to LibVLC's tracks of the same rank (assumes the same order).
        var audioRank = args.Detail.Audio.ToList().FindIndex(t => t.Index == args.AudioStreamIndex);
        var subtitleRank = args.Detail.Subtitles.ToList().FindIndex(t => t.Index == args.SubtitleStreamIndex);
        if (audioRank >= 0 && audioRank < audio.Length) player.SetAudioTrack(audio[audioRank].Id);
        if (subtitleRank >= 0 && subtitleRank < subs.Length) player.SetSpu(subs[subtitleRank].Id); else player.SetSpu(-1);
        AudioButton.Flyout = TrackMenu(audio, player.AudioTrack, id => player.SetAudioTrack(id), withNone: false);
        SubtitleButton.Flyout = TrackMenu(subs, player.Spu, id => player.SetSpu(id), withNone: true);
    }

    static MenuFlyout TrackMenu(TrackDescription[] tracks, int current, Action<int> choose, bool withNone)
    {
        var menu = new MenuFlyout();
        var group = Guid.NewGuid().ToString("N");
        void Add(string label, int id)
        {
            var item = new RadioMenuFlyoutItem { Text = label, GroupName = group, IsChecked = id == current };
            item.Click += (_, _) => choose(id);
            menu.Items.Add(item);
        }
        if (withNone) Add(Fr.NoSubtitles, -1);
        foreach (var t in tracks) Add(t.Name, t.Id);
        return menu;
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
        if (playing && reporter is not null) _ = reporter.StopAsync(TimeSpan.FromMilliseconds(lastTimeMs).Ticks, CancellationToken.None);
        var (p, m, l) = (player, media, lib);
        player = null; media = null; lib = null; playing = false;
        if (video is not null) video.MediaPlayer = null;
        // Stopping can block for a moment: keep it off the interface thread.
        Task.Run(() => { try { p?.Stop(); } catch (Exception) { } p?.Dispose(); m?.Dispose(); l?.Dispose(); });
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
        switch (e.Key)
        {
            case VirtualKey.Space: PlayPause_Click(sender, e); break;
            case VirtualKey.Left: Skip(-10); break;
            case VirtualKey.Right: Skip(10); break;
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

    void SkipBack_Click(object sender, RoutedEventArgs e) => Skip(-10);

    void SkipForward_Click(object sender, RoutedEventArgs e) => Skip(10);

    void Skip(int seconds)
    {
        if (player is null || player.Length <= 0) return;
        player.Time = Math.Clamp(player.Time + seconds * 1000L, 0, player.Length);
        Report();
    }

    void Scrub_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (updatingScrubber || player is null || player.Length <= 0) return;
        player.Position = (float)(e.NewValue / 1000);
        Report();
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
