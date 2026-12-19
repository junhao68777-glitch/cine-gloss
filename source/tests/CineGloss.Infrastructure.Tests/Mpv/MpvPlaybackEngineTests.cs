using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Playback;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvPlaybackEngineTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Open_reports_duration_and_tracks()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        var state = await engine.WaitForAsync(
            s => s.IsLoaded && s.Duration.HasValue && s.Tracks.Count > 0 && s.Video is not null, Timeout);
        var duration = Assert.IsType<TimeSpan>(state.Duration);
        Assert.InRange(duration.TotalSeconds, 59.9, 60.1);
        Assert.Collection(state.Tracks.Where(t => t.Kind == MediaTrackKind.Audio),
            track => Assert.Equal(("1", 6, "ac3", "5.1"), (track.Id, track.ChannelCount, track.Codec, track.Title)),
            track => Assert.Equal(("2", 8, "flac", "7.1"), (track.Id, track.ChannelCount, track.Codec, track.Title)));
        Assert.Equal(4, state.Tracks.Count(t => t.Kind == MediaTrackKind.Subtitle));
        Assert.Single(state.Tracks, t => t.Kind == MediaTrackKind.Video);
        var video = Assert.IsType<VideoParams>(state.Video);
        Assert.Equal((640, 360), (video.Width, video.Height));
    }

    [Fact]
    public async Task Target_peak_accepts_fractional_display_luminance()
    {
        await using var engine = NewEngine();

        engine.ApplyDisplay(new DisplayHdrState(true, 445.760986328125), DisplayKind.Monitor);
        Assert.Equal("446", engine.GetPropertyString("target-peak"));

        engine.ApplyDisplay(new DisplayHdrState(false, 445.760986328125), DisplayKind.Monitor);
        Assert.Equal("auto", engine.GetPropertyString("target-peak"));
    }

    [Fact]
    public async Task Display_hdr_state_updates_target_properties_at_runtime()
    {
        await using var engine = NewEngine();

        engine.ApplyDisplay(new DisplayHdrState(false, 445.760986328125), DisplayKind.Monitor);
        Assert.Equal(("bt.1886", "bt.709", "auto"), ReadTargetOptions(engine));

        engine.ApplyDisplay(new DisplayHdrState(true, 445.760986328125), DisplayKind.Monitor);
        Assert.Equal(("auto", "auto", "446"), ReadTargetOptions(engine));
    }

    [Fact]
    public async Task Display_kind_switches_the_colorspace_hint_at_runtime()
    {
        await using var engine = NewEngine();

        engine.ApplyDisplay(new DisplayHdrState(false, 0), DisplayKind.TvBt2020);
        Assert.Equal("no", engine.GetPropertyString("target-colorspace-hint"));
        Assert.Equal(("bt.1886", "bt.2020", "auto"), ReadTargetOptions(engine));

        engine.ApplyDisplay(new DisplayHdrState(false, 0), DisplayKind.Monitor);
        Assert.Equal("yes", engine.GetPropertyString("target-colorspace-hint"));
        Assert.Equal(("bt.1886", "bt.709", "auto"), ReadTargetOptions(engine));
    }

    [Fact]
    public async Task Initial_display_options_are_accepted()
    {
        await using var engine = new MpvPlaybackEngine(
        [
            new("vo", "null"), new("ao", "null"), new("hwdec", "no"), new("target-colorspace-hint-mode", "target"),
            .. MpvVideoOptions.ForDisplay(new DisplayHdrState(false, 0), DisplayKind.TvBt709)
        ]);

        Assert.Equal(("bt.1886", "bt.709", "auto"), ReadTargetOptions(engine));
        Assert.Equal("target", engine.GetPropertyString("target-colorspace-hint-mode"));
        Assert.Equal("no", engine.GetPropertyString("target-colorspace-hint"));
    }

    [Fact]
    public async Task Audio_output_is_reported()
    {
        await using var engine = new MpvPlaybackEngine([new("vo", "null"), new("ao", "null"), new("audio-channels", "5.1")]);
        await OpenSampleAsync(engine, "sample.mkv");
        var state = await engine.WaitForAsync(s => s.AudioOutput is { CodecName: not null }, Timeout);
        Assert.Equal(("ac3", 6), (state.AudioOutput!.CodecName, state.AudioOutput.ChannelCount));
    }

    [Fact]
    public async Task Open_mp4_reports_tracks()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mp4");
        var state = await engine.WaitForAsync(s => s.IsLoaded && s.Tracks.Count > 0, Timeout);
        Assert.Equal("aac", Assert.Single(state.Tracks, t => t.Kind == MediaTrackKind.Audio).Codec);
        Assert.Equal("mov_text", Assert.Single(state.Tracks, t => t.Kind == MediaTrackKind.Subtitle).Codec);
        Assert.Single(state.Tracks, t => t.Kind == MediaTrackKind.Video);
    }

    [Fact]
    public async Task Open_with_start_position_starts_there()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv", TimeSpan.FromSeconds(20));
        var state = await engine.WaitForAsync(s => s.HasStarted && s.Position > TimeSpan.Zero, Timeout);
        Assert.InRange(state.Position.TotalSeconds, 19.5, 21.0);
    }

    [Fact]
    public async Task Seek_while_paused_lands_exactly()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        await PauseAndSeekAsync(engine);
    }

    [Fact]
    public async Task Selecting_audio_track_keeps_position()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        await PauseAndSeekAsync(engine);
        engine.SelectAudioTrack("2");
        var state = await engine.WaitForAsync(s => s.SelectedAudioTrackId == "2", OneSecond);
        Assert.InRange(state.Position.TotalSeconds, 29.95, 30.05);
    }

    [Fact]
    public async Task Speed_and_volume_apply_within_one_second()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        engine.SetSpeed(1.5);
        engine.SetVolume(50);
        await engine.WaitForAsync(s => s.Speed == 1.5 && s.Volume == 50, OneSecond);
    }

    [Fact]
    public async Task Playback_stops_at_end_with_keep_open()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        await engine.WaitForAsync(s => s.HasStarted, Timeout);
        engine.Seek(TimeSpan.FromSeconds(59.5));
        var state = await engine.WaitForAsync(s => s.IsEnded, TimeSpan.FromSeconds(5));
        Assert.True(state.Position.TotalSeconds >= 59.0, $"Final position: {state.Position}");
    }

    [Fact]
    public async Task Opening_missing_file_throws()
    {
        await using var engine = NewEngine();
        await AssertMissingFileAsync(engine);
    }

    [Fact]
    public async Task Dispose_completes_within_five_seconds()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        await engine.WaitForAsync(s => s.HasStarted, Timeout);
        await engine.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestToken);
    }

    [Fact]
    public async Task New_subscriber_receives_current_state()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        var first = new TaskCompletionSource<PlaybackState>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = engine.State.Subscribe(new EngineTestExtensions.PlaybackObserver(s => first.TrySetResult(s)));
        Assert.True((await first.Task.WaitAsync(Timeout, TestToken)).IsLoaded);
    }

    [Fact]
    public async Task Log_callback_receives_messages_when_requested()
    {
        var firstLog = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var engine = NewEngine((_, message) => firstLog.TrySetResult(message));
        await AssertMissingFileAsync(engine);
        Assert.NotEmpty(await firstLog.Task.WaitAsync(Timeout, TestToken));
    }

    [Fact]
    public async Task Selects_subtitle_and_reports_engine_subtitle()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        await engine.WaitForAsync(s => s.HasStarted, Timeout);
        engine.SetPaused(true);
        await engine.WaitForAsync(s => s.IsPaused, Timeout);

        engine.SetEngineSubtitle("1", visible: false);
        await engine.WaitForAsync(s => s.SelectedSubtitleTrackId == "1", Timeout);
        engine.Seek(TimeSpan.FromSeconds(2.5));
        var state = await engine.WaitForAsync(
            s => s.SelectedSubtitleTrackId == "1"
                && Math.Abs(s.Position.TotalSeconds - 2.5) <= 0.1
                && s.EngineSubtitle is { Start: var start }
                && Math.Abs(start.TotalSeconds - 2.0) <= 0.1, Timeout);

        Assert.Equal("1", state.SelectedSubtitleTrackId);
        Assert.Equal(TimeSpan.FromSeconds(2), state.EngineSubtitle!.Start);
        Assert.Equal("I'm heading down to the bike room.", state.EngineSubtitle.Text);
    }

    [Fact]
    public async Task Adds_external_subtitle_file()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, Path.Combine("external", "clip.mp4"));
        await engine.WaitForAsync(s => s.IsLoaded, Timeout);

        var srtPath = Path.GetFullPath(Path.Combine(TestPaths.SamplesDir, "external", "clip.srt"));
        engine.AddSubtitleFile(srtPath);
        var state = await engine.WaitForAsync(
            s => s.Tracks.Any(t => t.Kind == MediaTrackKind.Subtitle && t.IsExternal &&
                string.Equals(t.ExternalFileName, srtPath, StringComparison.OrdinalIgnoreCase)), Timeout);

        Assert.Contains(state.Tracks, t => t.Kind == MediaTrackKind.Subtitle && t.IsExternal &&
            string.Equals(t.ExternalFileName, srtPath, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Loop_keeps_position_inside_range()
    {
        await using var engine = NewEngine();
        await OpenSampleAsync(engine, "sample.mkv");
        await engine.WaitForAsync(s => s.HasStarted, Timeout);
        engine.SetPaused(true);
        await engine.WaitForAsync(s => s.IsPaused, Timeout);

        engine.Seek(TimeSpan.FromSeconds(2));
        await engine.WaitForAsync(s => Math.Abs(s.Position.TotalSeconds - 2.0) <= 0.05, Timeout);

        engine.SetLoop(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4));
        engine.SetPaused(false);
        await engine.WaitForAsync(s => !s.IsPaused, Timeout);

        var latest = TimeSpan.FromSeconds(2);
        using var sub = engine.State.Subscribe(new EngineTestExtensions.PlaybackObserver(s => latest = s.Position));
        for (var i = 0; i < 20; i++)
        {
            await Task.Delay(250, TestToken);
            Assert.InRange(latest.TotalSeconds, 1.95, 4.15);
        }

        engine.SetLoop(null, null);
        Assert.Equal("no", engine.GetPropertyString("ab-loop-a"));
    }

    private static MpvPlaybackEngine NewEngine(Action<string, string>? log = null) =>
        new([new("vo", "null"), new("ao", "null"), new("hwdec", "no")], log);

    private static (string?, string?, string?) ReadTargetOptions(MpvPlaybackEngine engine) =>
        (engine.GetPropertyString("target-trc"), engine.GetPropertyString("target-prim"), engine.GetPropertyString("target-peak"));

    private static async Task OpenSampleAsync(IPlaybackEngine engine, string name, TimeSpan? startAt = null)
    {
        var path = Path.Combine(TestPaths.SamplesDir, name);
        var source = new LocalFileVideoSourceFactory().TryCreate(path);
        Assert.True(source is not null, $"Missing test sample {path}. Run scripts/New-TestSamples.ps1.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        deadline.CancelAfter(Timeout);
        await engine.OpenAsync(source, startAt, deadline.Token);
    }

    private static async Task PauseAndSeekAsync(IPlaybackEngine engine)
    {
        await engine.WaitForAsync(s => s.HasStarted, Timeout);
        engine.SetPaused(true);
        await engine.WaitForAsync(s => s.IsPaused, Timeout);
        engine.Seek(TimeSpan.FromSeconds(30));
        await engine.WaitForAsync(s => s.IsPaused && Math.Abs(s.Position.TotalSeconds - 30) <= 0.05, Timeout);
    }

    private static async Task AssertMissingFileAsync(IPlaybackEngine engine)
    {
        var directory = TestPaths.NewTempDirectory();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        deadline.CancelAfter(Timeout);
        try
        {
            var source = new MissingSource(Path.Combine(directory, "missing.mkv"));
            var error = await Assert.ThrowsAsync<PlaybackOpenException>(() => engine.OpenAsync(source, null, deadline.Token).AsTask());
            Assert.NotEmpty(error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed record MissingSource(string PlaybackUri) : IVideoSource
    {
        public VideoIdentity Identity => new(PlaybackUri, 0, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new FileNotFoundException();
    }
}
