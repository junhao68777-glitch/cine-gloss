using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerSubtitlesTrackChoiceTests
{
    private static IReadOnlyList<Cue> MakeCues(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new Cue(i, TimeSpan.FromSeconds(2 + i * 2.5), TimeSpan.FromSeconds(4 + i * 2.5), $"Line {i}", null))
            .ToArray();

    private static FakeSubtitleSource SampleSource()
    {
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("mkv:4", "en", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
                new("mkv:5", "en", "Styled", false, SubtitleFormat.Ass) { ContainerTrackNumber = 5, ExtractorVersion = "mkv-1" },
                new("mkv:6", "en", "Forced", true, SubtitleFormat.Srt) { ContainerTrackNumber = 6, ExtractorVersion = "mkv-1" },
                new("mkv:7", "en", "Zlib", false, SubtitleFormat.Srt) { ContainerTrackNumber = 7, ExtractorVersion = "mkv-1" },
            ]
        };
        source.Cues["mkv:4"] = MakeCues(20);
        source.Cues["mkv:5"] = MakeCues(20);
        source.Cues["mkv:6"] = MakeCues(3);
        source.Cues["mkv:7"] = MakeCues(20);
        return source;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(10);
        }
        Assert.True(condition());
    }

    private static PlayerSession CreateSession() => new("m1", "Sample", new StubVideoSource(), null);

    [Fact]
    public async Task Uses_scorer_when_no_saved_choice()
    {
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), SampleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Equal("mkv:5", subs.SelectedTrack!.Track.Id);
        Assert.Equal("mkv:5", subs.AutoTrackId);
    }

    [Fact]
    public async Task Uses_saved_choice_when_track_loaded()
    {
        var choices = new MemorySubtitleChoices();
        choices.Save(new SubtitleChoice("m1", "mkv:7", false));
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), SampleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, choices, new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Equal("mkv:7", subs.SelectedTrack!.Track.Id);
        Assert.Equal("mkv:5", subs.AutoTrackId);
    }

    [Fact]
    public async Task Falls_back_to_scorer_when_saved_track_missing()
    {
        var choices = new MemorySubtitleChoices();
        choices.Save(new SubtitleChoice("m1", "mkv:9", false));
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), SampleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, choices, new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Equal("mkv:5", subs.SelectedTrack!.Track.Id);
    }

    [Theory]
    [InlineData("chi")]
    [InlineData(null)]
    public async Task Fallback_never_picks_chinese_track(string? language)
    {
        var source = new FakeSubtitleSource { Tracks = [new("zh", language, null, false, SubtitleFormat.Srt)] };
        source.Cues["zh"] = MakeCues(20).Select(cue => cue with { Text = "灯塔" }).ToArray();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status != SubtitleLoadStatus.Loading);

        Assert.Null(subs.SelectedTrack);
        Assert.Equal(SubtitleLoadStatus.NoCandidates, subs.Status);
    }

    [Fact]
    public async Task Auto_choice_skips_unlabeled_chinese_srt()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("en", "eng", null, false, SubtitleFormat.Srt),
                new("file:a.zh.srt", null, "a.zh.srt", false, SubtitleFormat.Srt) { IsExternal = true }],
        };
        source.Cues["en"] = MakeCues(100);
        source.Cues["file:a.zh.srt"] = MakeCues(150).Select(cue => cue with { Text = "灯塔" }).ToArray();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Equal("en", subs.AutoTrackId);
    }

    [Fact]
    public async Task SelectTrack_switches_engine_saves_choice_and_returns_toast()
    {
        var choices = new MemorySubtitleChoices();
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), SampleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, choices, new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        MediaTrack[] mpvTracks =
        [
            new("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 },
            new("2", MediaTrackKind.Subtitle, "Styled", "en", "ass", null, null, false, false, false, false) { SourceId = 5 },
            new("3", MediaTrackKind.Subtitle, "Forced", "en", "subrip", null, null, false, true, false, false) { SourceId = 6 },
            new("4", MediaTrackKind.Subtitle, "Zlib", "en", "subrip", null, null, false, false, false, false) { SourceId = 7 },
        ];
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, Tracks = mpvTracks });

        var toast = subs.SelectTrack("mkv:7");
        Assert.Equal("字幕：Zlib", toast);
        Assert.Contains(engine.Calls, c => c.Method == nameof(IPlaybackEngine.SetEngineSubtitle) && Equals(c.Value, ((string?)"4", false)));
        Assert.Equal(new SubtitleChoice("m1", "mkv:7", false), choices.Find("m1"));
    }

    [Fact]
    public async Task SelectTrack_ignores_disabled_or_current()
    {
        var source = SampleSource();
        source.Tracks = [.. source.Tracks, new SubtitleTrack("mkv:8", "en", "PGS", false, SubtitleFormat.Graphic)];
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Null(subs.SelectTrack("mkv:5"));
        Assert.Null(subs.SelectTrack("mkv:8"));
        Assert.Empty(engine.Calls);
    }

    [Fact]
    public async Task Track_items_mark_auto_forced_and_counts()
    {
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), SampleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);

        Assert.Collection(subs.TrackItems,
            i => Assert.Equal(("mkv:4", "Full · SRT · 20 条", false, true, false), (i.Id, i.Label, i.IsSelected, i.IsEnabled, i.IsAss)),
            i => Assert.Equal(("mkv:5", "Styled · ASS · 20 条 · 自动选择", true, true, true), (i.Id, i.Label, i.IsSelected, i.IsEnabled, i.IsAss)),
            i => Assert.Equal(("mkv:6", "Forced · SRT · 强制 · 3 条", false, true, false), (i.Id, i.Label, i.IsSelected, i.IsEnabled, i.IsAss)),
            i => Assert.Equal(("mkv:7", "Zlib · SRT · 20 条", false, true, false), (i.Id, i.Label, i.IsSelected, i.IsEnabled, i.IsAss)));
    }

    [Fact]
    public async Task Track_items_show_translation_badges()
    {
        var source = SampleSource();
        source.Tracks = [source.Tracks[0], source.Tracks[1]];
        source.Cues["mkv:5"] = MakeCues(2);
        var log = new RecordingLog();
        var settings = new MemorySettings();
        var dispatcher = new ImmediateDispatcher();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        var store = new MemoryTranslationStore();
        var revision = store.CreateBuilding(SourceHash.Compute(source.Cues["mkv:4"]), "fp", "key", null, 20, DateTimeOffset.UnixEpoch, null);
        store.Promote(revision.Id);
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), log, () => 0.5);
        using var translations = new PlayerTranslations("m1", queue, dispatcher);
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), dispatcher, log, new MemorySubtitleChoices(), settings, new ManualTimerFactory(), () => TimeSpan.Zero, translations);
        subs.Start();
        await WaitUntilAsync(() => subs.TrackItems.Count == 2);

        Assert.Equal(("已翻译", TrackBadgeKind.Done), (subs.TrackItems[0].Badge, subs.TrackItems[0].BadgeKind));
        Assert.Null(subs.TrackItems[1].Badge);

        var track = subs.Result!.Loaded["mkv:5"];
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await WaitUntilAsync(() => subs.TrackItems[1].BadgeKind == TrackBadgeKind.Running);
        Assert.Equal("翻译中 0%", subs.TrackItems[1].Badge);
        Assert.Equal("已翻译", subs.TrackItems[0].Badge);
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
