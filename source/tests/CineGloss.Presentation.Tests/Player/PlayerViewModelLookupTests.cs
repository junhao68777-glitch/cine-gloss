using System.Collections.Concurrent;
using CineGloss.Core.Input;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;
using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerViewModelLookupTests
{
    private static readonly Cue[] TwoCues =
    [
        new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "She looked up the word", null),
        new(1, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(7), "The throne", null),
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

    private static async Task<(PlayerViewModel Vm, PlayerLookup Lookup, FakePlaybackEngine Engine, Action<TimeSpan> Advance)>
        CreateAsync(ILexicon? lexicon, bool autoPause = true, bool lexiconPending = false)
    {
        var elapsed = TimeSpan.Zero;
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        var settings = new MemorySettings();
        settings.Update(s => s with { Lookup = s.Lookup with { AutoPause = autoPause } });
        var log = new RecordingLog();
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("mkv:4", "en", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
                new("mkv:5", "en", "Alt", false, SubtitleFormat.Srt) { ContainerTrackNumber = 5, ExtractorVersion = "mkv-1" },
            ],
        };
        source.Cues["mkv:4"] = TwoCues;
        source.Cues["mkv:5"] = [TwoCues[0] with { Text = "The throne" }];
        var session = new PlayerSession("m1", "Sample", new StubVideoSource(), null);
        var subtitleDispatcher = new QueuedDispatcher();
        var subs = new PlayerSubtitles(session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, subtitleDispatcher, log, new MemorySubtitleChoices(), settings, timers, () => elapsed);
        var lookup = new PlayerLookup(lexicon, settings, engine, timers, lexiconPending: lexiconPending);
        var vm = new PlayerViewModel(session, engine, new ImmediateDispatcher(), timers, null, subs, lookup);
        subs.Start();
        await WaitUntilAsync(() =>
        {
            subtitleDispatcher.Drain();
            return subs.Status == SubtitleLoadStatus.Ready;
        });
        return (vm, lookup, engine, dt => { elapsed += dt; timers.Advance(dt); });
    }

    [Fact]
    public async Task Back_closes_card_first()
    {
        var (vm, lookup, engine, advance) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()));
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });

        vm.ToggleSidePanel();
        vm.SetMenuOpen(true);
        lookup.PointerAt(new WordRef(0, 1));
        advance(TimeSpan.FromMilliseconds(200));
        Assert.NotNull(lookup.Card);

        Assert.Equal(PlayerViewAction.None, vm.Back(isFullScreen: false));
        Assert.Null(lookup.Card);
        Assert.Equal(PlayerViewAction.CloseMenu, vm.Back(isFullScreen: false));
        vm.SetMenuOpen(false);
        Assert.Equal(PlayerViewAction.None, vm.Back(isFullScreen: false));
        Assert.False(vm.IsSidePanelOpen);
    }

    [Fact]
    public async Task Space_with_card_is_manual_toggle()
    {
        var (vm, lookup, engine, advance) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()));
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });

        lookup.PointerAt(new WordRef(0, 1));
        advance(TimeSpan.FromMilliseconds(200));
        Assert.True(lookup.IsPausedByLookup);

        vm.Handle(new InputCommand(InputAction.TogglePlay));
        Assert.False(lookup.IsPausedByLookup);
    }

    [Fact]
    public async Task Card_open_keeps_controls_visible()
    {
        var (vm, lookup, engine, advance) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()), autoPause: false);
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });

        lookup.PointerAt(new WordRef(0, 1));
        advance(TimeSpan.FromMilliseconds(200));
        Assert.NotNull(lookup.Card);

        advance(TimeSpan.FromSeconds(4));
        Assert.True(vm.AreControlsVisible);

        lookup.CloseCard();
        advance(TimeSpan.FromSeconds(3));
        Assert.False(vm.AreControlsVisible);
    }

    [Fact]
    public async Task Card_with_auto_pause_does_not_bring_back_hidden_controls()
    {
        var (vm, lookup, engine, advance) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()));
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        advance(TimeSpan.FromSeconds(3));
        Assert.False(vm.AreControlsVisible);

        lookup.PointerAt(new WordRef(0, 1));
        advance(TimeSpan.FromMilliseconds(100));
        Assert.NotNull(lookup.Card);
        Assert.True(lookup.IsPausedByLookup);
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        Assert.False(vm.AreControlsVisible);

        lookup.CloseCard();
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        Assert.False(vm.AreControlsVisible);
    }

    [Fact]
    public async Task Missing_dictionary_toast_once()
    {
        var (vm, _, engine, advance) = await CreateAsync(lexicon: null);
        await using var _ = vm;

        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        Assert.Equal("没有找到词典文件，查词不可用", vm.Toast);

        advance(TimeSpan.FromSeconds(2));
        Assert.Null(vm.Toast);

        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(5.5), Speed = 1 });
        Assert.Null(vm.Toast);
    }

    [Fact]
    public async Task Lines_change_reaches_lookup()
    {
        var (vm, lookup, engine, advance) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()));
        await using var _ = vm;

        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        lookup.PointerAt(new WordRef(0, 1));
        advance(TimeSpan.FromMilliseconds(200));
        Assert.NotNull(lookup.Card);

        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(5.5), Speed = 1 });
        Assert.Null(lookup.Card);
    }

    [Fact]
    public async Task Track_switch_discards_card_and_analysis_for_reused_cue_index()
    {
        var (vm, lookup, engine, advance) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()));
        await using var _ = vm;

        vm.SelectSubtitleTrack("mkv:4");
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        var word = new WordRef(0, 1);
        lookup.PointerAt(word);
        advance(TimeSpan.FromMilliseconds(200));
        Assert.NotNull(lookup.Card);

        vm.SelectSubtitleTrack("mkv:5");
        Assert.Null(lookup.Card);
        lookup.PointerAt(word);
        advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal("throne", lookup.Card?.Headword);
    }

    [Fact]
    public async Task Preparing_dictionary_shows_no_toast()
    {
        var (vm, lookup, engine, _) = await CreateAsync(lexicon: null, lexiconPending: true);
        await using var _ = vm;

        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1 });
        Assert.Equal(LexiconAvailability.Preparing, lookup.Availability);
        Assert.Null(vm.Toast);
    }

    [Fact]
    public async Task Reference_cue_reaches_lookup_only_when_enabled()
    {
        var (vm, lookup, engine, _) = await CreateAsync(new StoreLexicon(LexiconFixture.Create()));
        await using var _ = vm;

        // Between cue 0 (2-4s) and cue 1 (5-7s): CurrentLines is empty, reference cue is cue 0.
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(4.5), Speed = 1 });
        Assert.False(lookup.OpenAt(new WordRef(0, 1)));

        vm.LookupIncludesReferenceCue = true;
        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        Assert.Equal("look", lookup.Card?.Headword);
    }

    private sealed class QueuedDispatcher : IUiDispatcher
    {
        private readonly ConcurrentQueue<Action> pending = new();

        public void Post(Action action) => pending.Enqueue(action);

        public void Drain()
        {
            while (pending.TryDequeue(out var action))
                action();
        }
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
