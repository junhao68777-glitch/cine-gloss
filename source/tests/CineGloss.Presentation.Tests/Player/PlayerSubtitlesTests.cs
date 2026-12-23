using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerSubtitlesTests
{
    private static readonly Cue[] SampleCues =
    [
        new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Line one", null),
        new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "Line two", null),
        new(2, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(9), "Line three", null),
        new(3, TimeSpan.FromSeconds(9.5), TimeSpan.FromSeconds(11.5), "Line four", null),
    ];

    private static PlayerSession CreateSession() => new("m1", "Sample", new StubVideoSource(), null);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(10);
        }
        Assert.True(condition(), "Timed out waiting for condition.");
    }

    [Fact]
    public async Task Loads_in_background_and_becomes_ready()
    {
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("mkv:4", "eng", "Forced", true, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
                new("mkv:5", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 5, ExtractorVersion = "mkv-1" },
            ]
        };
        source.Cues["mkv:4"] = [SampleCues[0]];
        source.Cues["mkv:5"] = SampleCues;

        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Equal("mkv:5", subs.SelectedTrack!.Track.Id);
        Assert.Null(subs.LoadProgress);
    }

    [Fact]
    public async Task No_candidates_sets_status()
    {
        var source = new FakeSubtitleSource { Tracks = [new("mkv:1", "chi", null, false, SubtitleFormat.Srt)] };
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.NoCandidates);
        Assert.Null(subs.SelectedTrack);
    }

    [Fact]
    public async Task Load_failure_sets_failed_and_logs()
    {
        var source = new FakeSubtitleSource { ListError = new InvalidDataException("bad") };
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);
        Assert.Contains(log.Entries, e => e.Event == "subtitle.failed" && e.Fields == "track=all reason=InvalidDataException");
    }

    [Fact]
    public async Task Selects_engine_track_after_file_loaded()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }]
        };
        source.Cues["mkv:4"] = SampleCues;
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        var mpvTrack = new MediaTrack("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 };
        var state = PlaybackState.Initial with { IsLoaded = true, Tracks = [mpvTrack] };
        subs.OnPlaybackState(state);
        subs.OnPlaybackState(state);

        Assert.Single(engine.Calls, c => c.Method == nameof(IPlaybackEngine.SetEngineSubtitle) && Equals(c.Value, ((string?)"1", false)));
    }

    [Fact]
    public async Task Adds_external_files_once()
    {
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("file:clip.srt", "en", "clip.srt", false, SubtitleFormat.Srt)
                {
                    IsExternal = true, ExternalPath = @"E:\v\clip.srt", ExtractorVersion = "srt-1"
                }
            ]
        };
        source.Cues["file:clip.srt"] = SampleCues;
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true });
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true });

        Assert.Single(engine.Calls, c => c.Method == nameof(IPlaybackEngine.AddSubtitleFile) && Equals(c.Value, @"E:\v\clip.srt"));
    }

    [Fact]
    public async Task Shifts_cues_when_engine_offset_exceeds_threshold()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }]
        };
        source.Cues["mkv:4"] = SampleCues;
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        var mpvTrack = new MediaTrack("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 };
        var loaded = PlaybackState.Initial with { IsLoaded = true, Tracks = [mpvTrack], SelectedSubtitleTrackId = "1" };
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(2300), "Line one") });
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(4800), "Line two") });
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(7300), "Line three") });

        Assert.Equal(TimeSpan.FromMilliseconds(2300), subs.SelectedTrack!.Cues[0].Start);
        Assert.Contains(log.Entries, e => e.Event == "subtitle.aligned" && e.Fields == "offset_ms=300 applied=true");
    }

    [Fact]
    public async Task Small_offset_is_logged_not_applied()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }]
        };
        source.Cues["mkv:4"] = SampleCues;
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        var mpvTrack = new MediaTrack("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 };
        var loaded = PlaybackState.Initial with { IsLoaded = true, Tracks = [mpvTrack], SelectedSubtitleTrackId = "1" };
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(2020), "Line one") });
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(4520), "Line two") });
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(7020), "Line three") });

        Assert.Equal(TimeSpan.FromSeconds(2), subs.SelectedTrack!.Cues[0].Start);
        Assert.Contains(log.Entries, e => e.Event == "subtitle.aligned" && e.Fields == "offset_ms=20 applied=false");
    }

    [Fact]
    public async Task Ignores_engine_subtitle_of_other_track()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }]
        };
        source.Cues["mkv:4"] = SampleCues;
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        var mpvTrack = new MediaTrack("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 };
        var loaded = PlaybackState.Initial with { IsLoaded = true, Tracks = [mpvTrack], SelectedSubtitleTrackId = "99" };
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(2300), "Line one") });
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(4800), "Line two") });
        subs.OnPlaybackState(loaded with { EngineSubtitle = new EngineSubtitle(TimeSpan.FromMilliseconds(7300), "Line three") });

        Assert.Equal(TimeSpan.FromSeconds(2), subs.SelectedTrack!.Cues[0].Start);
        Assert.DoesNotContain(log.Entries, e => e.Event == "subtitle.aligned");
    }

    [Fact]
    public async Task Dispose_cancels_loading()
    {
        var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }],
            DelayRead = delay
        };
        var log = new RecordingLog();
        var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await source.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await subs.DisposeAsync();
        await WaitUntilAsync(() => source.ReadWasCanceled);
        Assert.Equal(SubtitleLoadStatus.Loading, subs.Status);
    }

    [Fact]
    public async Task Reports_progress()
    {
        var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }],
            DelayRead = delay
        };
        source.Cues["mkv:4"] = SampleCues;
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await source.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        source.LastProgress!.Report(0.42);
        Assert.Equal(0.42, subs.LoadProgress);

        delay.TrySetResult();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);
        Assert.Null(subs.LoadProgress);
    }

    [Fact]
    public async Task Retry_reloads_after_failure()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }],
            ListError = new IOException("drop")
        };
        source.Cues["mkv:4"] = SampleCues;
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);
        Assert.Equal(SubtitleFailureReason.Read, subs.FailureReason);

        source.ListError = null;
        Assert.True(subs.Retry());
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);
        Assert.Equal(SubtitleFailureReason.None, subs.FailureReason);
        Assert.False(subs.Retry());
    }

    [Fact]
    public async Task Invalid_content_is_not_a_read_failure()
    {
        var source = new FakeSubtitleSource { ListError = new InvalidDataException("corrupt") };
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);
        Assert.Equal(SubtitleFailureReason.Content, subs.FailureReason);
    }

    [Fact]
    public async Task Clock_stops_while_buffering()
    {
        var now = TimeSpan.Zero;
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), new FakeSubtitleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => now);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, IsBuffering = true, Position = TimeSpan.FromSeconds(5), Speed = 1 });
        now = TimeSpan.FromMilliseconds(800);
        Assert.Equal(TimeSpan.FromSeconds(5), subs.Position);
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
