namespace AtheiyaPlayer.Core.Tests;

public class QualityTests
{
    const string Auth = """{"User":{"Id":"u1"},"AccessToken":"t1","ServerId":"s1"}""";

    static async Task<JellyfinClient> SignedIn()
    {
        var client = FakeServer.Client(new FakeServer().On("POST", "/Users/AuthenticateByName", Auth));
        await client.LoginAsync("willy", "pw", CancellationToken.None);
        return client;
    }

    [Fact]
    public async Task StreamUrl_original_is_the_direct_play_address()
    {
        var client = await SignedIn();

        var url = client.StreamUrl("i1", "m1", StreamQualities.Original, audioStreamIndex: 1, subtitleStreamIndex: 3).ToString();

        Assert.StartsWith("https://jf.test/Videos/i1/stream?", url);
        Assert.Contains("static=true", url);
        Assert.Contains("api_key=t1", url);
        Assert.DoesNotContain("master.m3u8", url);
        Assert.DoesNotContain("StartTimeTicks", url); // the player seeks itself in the original file
    }

    [Fact]
    public async Task StreamUrl_720p_is_an_hls_address_with_the_bitrate()
    {
        var client = await SignedIn();

        var url = client.StreamUrl("i1", "m1", StreamQualities.P720, null, null).ToString();

        Assert.StartsWith("https://jf.test/Videos/i1/master.m3u8?", url);
        Assert.Contains("MediaSourceId=m1", url);
        Assert.Contains("MaxStreamingBitrate=4000000", url);
        Assert.Contains("VideoCodec=h264", url);
        Assert.Contains("AudioCodec=aac", url);
        Assert.Contains("SegmentContainer=ts", url);
        // Willy's server refuses "api_key" on the HLS route (401) but accepts "ApiKey" (200); direct play takes "api_key".
        Assert.Contains("ApiKey=t1", url);
        Assert.DoesNotContain("api_key=", url);
    }

    [Fact]
    public async Task StreamUrl_carries_the_tracks_but_no_start_time_when_converting()
    {
        var client = await SignedIn();

        var url = client.StreamUrl("i1", "m1", StreamQualities.P480, 1, 3).ToString();

        // The real server answers 400 to any HLS segment of a stream that has a start time: the playlist covers the whole film.
        Assert.DoesNotContain("StartTimeTicks", url);
        Assert.Contains("AudioStreamIndex=1", url);
        Assert.Contains("SubtitleStreamIndex=3", url);
        Assert.Contains("SubtitleMethod=Encode", url);
        Assert.Contains("MaxStreamingBitrate=1500000", url);
    }

    [Fact]
    public async Task StreamUrl_without_subtitles_or_audio_choice_has_no_such_parameters()
    {
        var client = await SignedIn();

        var url = client.StreamUrl("i1", "m1", StreamQualities.P1080, null, null).ToString();

        Assert.DoesNotContain("SubtitleStreamIndex", url);
        Assert.DoesNotContain("SubtitleMethod", url);
        Assert.DoesNotContain("AudioStreamIndex", url);
        Assert.Contains("MaxStreamingBitrate=8000000", url);
    }

    [Fact]
    public void Auto_is_original_when_direct_playable_else_1080p()
    {
        Assert.Equal(StreamQualities.Original, StreamQualities.Auto(true));
        Assert.Equal(StreamQualities.P1080, StreamQualities.Auto(false));
    }

    [Fact]
    public void All_lists_original_then_decreasing_qualities()
    {
        Assert.Equal(["original", "1080", "720", "480"], StreamQualities.All.Select(q => q.Key));
        Assert.Null(StreamQualities.Original.MaxBitrate);
        Assert.True(StreamQualities.P1080.MaxBitrate > StreamQualities.P720.MaxBitrate);
        Assert.True(StreamQualities.P720.MaxBitrate > StreamQualities.P480.MaxBitrate);
    }
}
