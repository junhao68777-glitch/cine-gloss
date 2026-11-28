using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerSubtitlesDisplayTests
{
    private static readonly Cue[] TwoCues =
    [
        new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "First", null),
        new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "Second", null),
    ];

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(10);
        }
        Assert.True(condition());
    }

    private static (PlayerSubtitles Subs, FakePlaybackEngine Engine, MemorySettings Settings, MemorySubtitleChoices Choices, ManualTimerFactory Timers, Action<TimeSpan> AdvanceClock)
        Create(FakeSubtitleSource source, MemorySettings? settings = null, MemorySubtitleChoices? choices = null)
    {
        var elapsed = TimeSpan.Zero;
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        var timers = new ManualTimerFactory();
        settings ??= new MemorySettings();
        choices ??= new MemorySubtitleChoices();
        var session = new PlayerSession("m1", "Sample", new StubVideoSource(), null);
        var subs = new PlayerSubtitles(session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, choices, settings, timers, () => elapsed);
        return (subs, engine, settings, choices, timers, dt => { elapsed += dt; timers.Advance(dt); });
    }

    private static FakeSubtitleSource AssAndSrtSource()
    {
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("mkv:4", "en", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
                new("mkv:5", "en", "Styled", false, SubtitleFormat.Ass) { ContainerTrackNumber = 5, ExtractorVersion = "mkv-1" },
            ]
        };
        source.Cues["mkv:4"] = TwoCues;
        source.Cues["mkv:5"] = TwoCues;
        return source;
    }

    [Fact]
    public async Task Shows_active_cue_at_interpolated_position()
    {
        var (subs, _, _, _, _, advance) = Create(AssAndSrtSource());
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(4.4), Speed = 1 });
        Assert.Empty(subs.CurrentLines);

        advance(TimeSpan.FromMilliseconds(150));
        var line = Assert.Single(subs.CurrentLines);
        Assert.Equal(1, line.CueIndex);
    }

    [Fact]
    public async Task Keeps_instance_when_lines_unchanged()
    {
        var (subs, _, _, _, _, advance) = Create(AssAndSrtSource());
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.1), Speed = 1 });
        var first = subs.CurrentLines;
        advance(TimeSpan.FromMilliseconds(50));
        Assert.Same(first, subs.CurrentLines);
    }

    [Fact]
    public async Task Cycle_mode_saves_setting_and_returns_toast()
    {
        var (subs, _, settings, _, _, _) = Create(AssAndSrtSource());
        await using var _ = subs;
        Assert.Equal("字幕：双语", subs.CycleMode());
        Assert.Equal(SubtitleDisplayMode.Bilingual, settings.Current.Subtitle.DisplayMode);
        Assert.Equal("字幕：译文", subs.CycleMode());
        Assert.Equal(SubtitleDisplayMode.Translation, settings.Current.Subtitle.DisplayMode);
        Assert.Equal("字幕：原文", subs.CycleMode());
        Assert.Equal(SubtitleDisplayMode.Original, settings.Current.Subtitle.DisplayMode);
    }

    [Fact]
    public async Task Mode_is_read_from_settings()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Subtitle = s.Subtitle with { DisplayMode = SubtitleDisplayMode.Bilingual } });
        var (subs, _, _, _, _, _) = Create(AssAndSrtSource(), settings);
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(2.5) });
        Assert.Equal(SubtitleDisplayMode.Bilingual, subs.Mode);
        Assert.Equal("未翻译", Assert.Single(subs.CurrentLines).StatusText);
    }

    [Fact]
    public async Task Status_text_while_loading()
    {
        var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = AssAndSrtSource();
        source.DelayRead = delay;
        var (subs, _, _, _, _, _) = Create(source);
        await using var _ = subs;

        subs.Start();
        await source.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        source.LastProgress!.Report(0.42);
        Assert.Equal("正在读取字幕… 42%", subs.StatusText);

        delay.TrySetResult();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);
        Assert.Null(subs.StatusText);
    }

    [Fact]
    public async Task Original_ass_style_hides_lines_and_shows_engine_subtitle()
    {
        var (subs, engine, _, choices, _, _) = Create(AssAndSrtSource());
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        MediaTrack[] mpvTracks =
        [
            new("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 },
            new("2", MediaTrackKind.Subtitle, "Styled", "en", "ass", null, null, false, false, false, false) { SourceId = 5 },
        ];
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(2.5), Tracks = mpvTracks });
        Assert.Single(subs.CurrentLines);

        Assert.Equal("字幕：原样样式", subs.ToggleOriginalAssStyle());
        Assert.Empty(subs.CurrentLines);
        Assert.Contains(engine.Calls, c => c.Method == nameof(IPlaybackEngine.SetEngineSubtitle) && Equals(c.Value, ((string?)"2", true)));
        Assert.True(choices.Find("m1")!.UseOriginalAssStyle);

        Assert.Equal("字幕：学习模式", subs.ToggleOriginalAssStyle());
        Assert.Single(subs.CurrentLines);
        Assert.Contains(engine.Calls, c => c.Method == nameof(IPlaybackEngine.SetEngineSubtitle) && Equals(c.Value, ((string?)"2", false)));
    }

    [Fact]
    public async Task Original_ass_style_is_restored_from_choice()
    {
        var choices = new MemorySubtitleChoices();
        choices.Save(new SubtitleChoice("m1", "mkv:5", true));
        var (subs, _, _, _, _, _) = Create(AssAndSrtSource(), choices: choices);
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.True(subs.IsOriginalAssStyle);
    }

    [Fact]
    public async Task Cycle_mode_in_original_style_only_toasts()
    {
        var (subs, _, _, _, _, _) = Create(AssAndSrtSource());
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        subs.ToggleOriginalAssStyle();
        Assert.Equal("原样模式不能切换显示模式", subs.CycleMode());
        Assert.Equal(SubtitleDisplayMode.Original, subs.Mode);
    }

    [Fact]
    public async Task Toggle_unavailable_for_srt()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "en", "English", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }]
        };
        source.Cues["mkv:4"] = TwoCues;
        var (subs, _, _, _, _, _) = Create(source);
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.False(subs.CanUseOriginalAssStyle);
        Assert.Null(subs.ToggleOriginalAssStyle());
    }

    [Fact]
    public async Task Selecting_another_track_leaves_original_style()
    {
        var (subs, _, _, choices, _, _) = Create(AssAndSrtSource());
        await using var _ = subs;
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        subs.ToggleOriginalAssStyle();
        Assert.True(subs.IsOriginalAssStyle);

        subs.SelectTrack("mkv:4");
        Assert.False(subs.IsOriginalAssStyle);
        Assert.False(choices.Find("m1")!.UseOriginalAssStyle);
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
