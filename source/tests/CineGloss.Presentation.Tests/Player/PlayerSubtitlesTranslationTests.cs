using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerSubtitlesTranslationTests
{
    private static readonly SubtitleTrack EngTrack =
        new("t1", "eng", "English", false, SubtitleFormat.Srt);

    private static readonly Cue[] SampleCues =
    [
        new(0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), "<i>Hello</i> world", null),
        new(1, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(6), "Second line", null)
    ];

    private static async Task<(PlayerSubtitles Subs, PlayerTranslations Translations, TranslationQueue Queue, FakeChatTransport Transport)> CreateAsync(
        SubtitleDisplayMode mode = SubtitleDisplayMode.Bilingual)
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Subtitle = s.Subtitle with { DisplayMode = mode } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var log = new RecordingLog();
        var queue = new TranslationQueue(
            transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), log, () => 0.5);

        var dispatcher = new ImmediateDispatcher();
        var translations = new PlayerTranslations("m1", queue, dispatcher);
        var reveal = new LineTranslationReveal(settings);
        var source = new FakeSubtitleSource { Tracks = [EngTrack] };
        source.Cues["t1"] = SampleCues;
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        var session = new PlayerSession("m1", "Sample", new TestSource(), null);
        var subs = new PlayerSubtitles(
            session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, dispatcher, log, new MemorySubtitleChoices(), settings, timers, () => TimeSpan.Zero,
            translations, reveal);

        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        subs.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PlayerSubtitles.Status) && subs.Status == SubtitleLoadStatus.Ready)
                loaded.TrySetResult();
        };
        subs.Start();
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, Position = TimeSpan.FromSeconds(2), IsPaused = true });
        return (subs, translations, queue, transport);
    }

    [Fact]
    public async Task Bilingual_line_has_translation_text_without_markup()
    {
        var (subs, translations, queue, transport) = await CreateAsync(SubtitleDisplayMode.Bilingual);
        await using var _s = subs;
        using var _t = translations;
        using var _q = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"<i>你好</i>","glosses":[]},{"id":1,"translation":"第二行","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        translations.Changed += (_, _) =>
        {
            if (translations.ResultFor(0) is not null)
                done.TrySetResult();
        };

        var track = subs.SelectedTrack!;
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var line = Assert.Single(subs.CurrentLines);
        Assert.Equal("你好", line.Translation);
        Assert.Null(line.StatusText);
    }

    [Fact]
    public async Task Translation_mode_falls_back_to_original_with_tag()
    {
        var (subs, translations, queue, _) = await CreateAsync(SubtitleDisplayMode.Translation);
        await using var _s = subs;
        using var _t = translations;
        using var _q = queue;

        var line = Assert.Single(subs.CurrentLines);
        Assert.True(line.ShowFallbackTag);
        Assert.NotNull(line.Words);
        Assert.Null(line.Translation);
    }

    [Fact]
    public async Task List_follows_mode()
    {
        var (subs, translations, queue, transport) = await CreateAsync(SubtitleDisplayMode.Original);
        await using var _s = subs;
        using var _t = translations;
        using var _q = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"<i>你好</i>","glosses":[]},{"id":1,"translation":"第二行","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        translations.Changed += (_, _) =>
        {
            if (translations.ResultFor(0) is not null)
                done.TrySetResult();
        };
        var track = subs.SelectedTrack!;
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.All(subs.ListItems, item =>
        {
            Assert.NotNull(item.Line.Words);
            Assert.Null(item.Line.Translation);
        });

        subs.SetMode(SubtitleDisplayMode.Bilingual);
        Assert.Equal("你好", subs.ListItems[0].Line.Translation);
        Assert.NotNull(subs.ListItems[0].Line.Words);

        subs.SetMode(SubtitleDisplayMode.Translation);
        Assert.Equal("你好", subs.ListItems[0].Line.Translation);
        Assert.Null(subs.ListItems[0].Line.Words);
    }

    [Fact]
    public async Task New_results_refresh_current_line_and_list()
    {
        var (subs, translations, queue, transport) = await CreateAsync(SubtitleDisplayMode.Bilingual);
        await using var _s = subs;
        using var _t = translations;
        using var _q = queue;

        Assert.Equal("未翻译", Assert.Single(subs.CurrentLines).StatusText);
        Assert.Equal("未翻译", subs.ListItems[0].Line.StatusText);

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"<i>你好世界</i>","glosses":[]},{"id":1,"translation":"第二行","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        translations.Changed += (_, _) =>
        {
            if (translations.ResultFor(0) is not null)
                done.TrySetResult();
        };
        var track = subs.SelectedTrack!;
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("你好世界", Assert.Single(subs.CurrentLines).Translation);
        Assert.Equal("你好世界", subs.ListItems[0].Line.Translation);
    }

    [Fact]
    public async Task Current_list_line_keeps_blurred_translation_between_cues()
    {
        var (subs, translations, queue, transport) = await CreateAsync(SubtitleDisplayMode.Original);
        await using var _s = subs;
        using var _t = translations;
        using var _q = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"<i>你好</i>","glosses":[]},{"id":1,"translation":"第二行","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        translations.Changed += (_, _) =>
        {
            if (translations.ResultFor(0) is not null)
                done.TrySetResult();
        };
        var track = subs.SelectedTrack!;
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Between cue 0 (1..3s) and cue 1 (4..6s), CurrentLines is empty while CurrentListLine keeps cue 0 blurred.
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, Position = TimeSpan.FromSeconds(3.5), Duration = TimeSpan.FromSeconds(20) });

        Assert.Empty(subs.CurrentLines);
        Assert.NotNull(subs.CurrentListLine);
        Assert.Equal(0, subs.CurrentListLine!.CueIndex);
        Assert.Equal("你好", subs.CurrentListLine.Translation);
        Assert.True(subs.CurrentListLine.TranslationBlurred);
    }

    [Fact]
    public async Task Toggling_a_cue_reveals_only_that_cue_until_it_ends()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with
        {
            Subtitle = s.Subtitle with
            {
                DisplayMode = SubtitleDisplayMode.Original,
                OriginalModeTranslation = OriginalModeTranslation.Blur
            }
        });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var log = new RecordingLog();
        var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), log, () => 0.5);
        var dispatcher = new ImmediateDispatcher();
        var translations = new PlayerTranslations("m1", queue, dispatcher);
        var reveal = new LineTranslationReveal(settings);
        var source = new FakeSubtitleSource { Tracks = [EngTrack] };
        source.Cues["t1"] = SampleCues;
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        var session = new PlayerSession("m1", "Sample", new TestSource(), null);
        var subs = new PlayerSubtitles(
            session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, dispatcher, log, new MemorySubtitleChoices(), settings, timers, () => TimeSpan.Zero,
            translations, reveal);
        var vm = new PlayerViewModel(session, engine, dispatcher, timers,
            new WatchProgressTracker("m1", new MemoryHistory(), settings, new FixedClock(), timers), subs);

        await using var _v = vm;
        using var _t = translations;
        using var _q = queue;

        subs.Start();
        for (var i = 0; i < 100 && subs.Status != SubtitleLoadStatus.Ready; i++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"<i>你好</i>","glosses":[]},{"id":1,"translation":"第二行","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        translations.Changed += (_, _) =>
        {
            if (translations.ResultFor(0) is not null)
                done.TrySetResult();
        };
        var track = subs.SelectedTrack!;
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, Position = TimeSpan.FromSeconds(2), Duration = TimeSpan.FromSeconds(20) });
        Assert.True(subs.CurrentListLine!.TranslationBlurred);

        vm.ToggleTranslation(0);
        Assert.False(subs.CurrentListLine!.TranslationBlurred);
        Assert.False(subs.CurrentLines[0].TranslationBlurred);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, Position = TimeSpan.FromSeconds(5), Duration = TimeSpan.FromSeconds(20) });
        Assert.Equal(1, subs.CurrentListLine!.CueIndex);
        Assert.True(subs.CurrentListLine.TranslationBlurred);
        Assert.True(subs.CurrentLines[0].TranslationBlurred);
    }

    [Fact]
    public async Task Toggling_current_list_cue_in_gap_stays_revealed_until_next_cue()
    {
        var (subs, translations, queue, transport) = await CreateAsync(SubtitleDisplayMode.Original);
        await using var _s = subs;
        using var _t = translations;
        using var _q = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"<i>你好</i>","glosses":[]},{"id":1,"translation":"第二行","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        translations.Changed += (_, _) =>
        {
            if (translations.ResultFor(0) is not null)
                done.TrySetResult();
        };
        var track = subs.SelectedTrack!;
        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Gap between cue 0 (1..3s) and cue 1 (4..6s) while playing.
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(3.2), Duration = TimeSpan.FromSeconds(20) });
        Assert.Empty(subs.CurrentLines);
        Assert.Equal(0, subs.CurrentListLine!.CueIndex);
        Assert.True(subs.CurrentListLine.TranslationBlurred);

        subs.ToggleTranslation(0);
        Assert.False(subs.CurrentListLine.TranslationBlurred);

        // Subsequent playback ticks inside the same gap must keep cue 0 revealed.
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(3.5), Duration = TimeSpan.FromSeconds(20) });
        Assert.False(subs.CurrentListLine.TranslationBlurred);

        // Advancing to the next cue resets reveal back to blurred.
        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(4.5), Duration = TimeSpan.FromSeconds(20) });
        Assert.Equal(1, subs.CurrentListLine.CueIndex);
        Assert.True(subs.CurrentListLine.TranslationBlurred);
    }

    private sealed class TestSource : IVideoSource
    {
        public string PlaybackUri => "sample.mkv";
        public VideoIdentity Identity => new(PlaybackUri, 1, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => ValueTask.FromResult<Stream>(Stream.Null);
    }
}
