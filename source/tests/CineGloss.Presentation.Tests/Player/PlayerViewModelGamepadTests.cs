using System.Collections.Concurrent;
using CineGloss.Core.Input;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;
using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerViewModelGamepadTests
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

    private static async Task<(PlayerViewModel Vm, FakePlaybackEngine Engine, Action<TimeSpan> Advance)> CreateAsync()
    {
        var elapsed = TimeSpan.Zero;
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        var settings = new MemorySettings();
        var log = new RecordingLog();
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("mkv:4", "en", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
            ],
        };
        source.Cues["mkv:4"] = TwoCues;
        var session = new PlayerSession("m1", "Sample", new StubVideoSource(), null);
        var subtitleDispatcher = new QueuedDispatcher();
        var reveal = new LineTranslationReveal(settings);
        var subs = new PlayerSubtitles(session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, subtitleDispatcher, log, new MemorySubtitleChoices(), settings, timers, () => elapsed, reveal: reveal);
        var vm = new PlayerViewModel(session, engine, new ImmediateDispatcher(), timers, null, subs, lookup: null);
        subs.Start();
        await WaitUntilAsync(() =>
        {
            subtitleDispatcher.Drain();
            return subs.Status == SubtitleLoadStatus.Ready;
        });
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 1.25 });
        return (vm, engine, dt => { elapsed += dt; timers.Advance(dt); });
    }

    [Fact]
    public async Task Temporary_speed_up_sets_2x_and_restores()
    {
        var (vm, engine, advance) = await CreateAsync();
        await using var _ = vm;

        vm.Handle(new InputCommand(InputAction.TemporarySpeedUp));
        Assert.Equal(("SetSpeed", (object?)2.0), engine.Calls[^1]);
        Assert.Equal(PlayerViewModel.TemporarySpeedToast, vm.Toast);

        advance(TimeSpan.FromSeconds(3));
        Assert.Equal(PlayerViewModel.TemporarySpeedToast, vm.Toast);

        vm.Handle(new InputCommand(InputAction.TemporarySpeedUp, Phase: InputPhase.Released));
        Assert.Equal(("SetSpeed", (object?)1.25), engine.Calls[^1]);
        Assert.Null(vm.Toast);
    }

    [Fact]
    public async Task Second_press_while_held_keeps_original_speed()
    {
        var (vm, engine, _) = await CreateAsync();
        await using var _ = vm;

        vm.Handle(new InputCommand(InputAction.TemporarySpeedUp));
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = false, Position = TimeSpan.FromSeconds(2.5), Speed = 2.0 });
        vm.Handle(new InputCommand(InputAction.TemporarySpeedUp));
        vm.Handle(new InputCommand(InputAction.TemporarySpeedUp, Phase: InputPhase.Released));

        Assert.Equal(("SetSpeed", (object?)1.25), engine.Calls[^1]);
    }

    [Fact]
    public async Task Release_held_input_restores_speed()
    {
        var (vm, engine, _) = await CreateAsync();
        await using var _ = vm;

        vm.ReleaseHeldInput();
        Assert.DoesNotContain(engine.Calls, c => c.Method == "SetSpeed");

        vm.Handle(new InputCommand(InputAction.TemporarySpeedUp));
        vm.ReleaseHeldInput();
        Assert.Equal(("SetSpeed", (object?)1.25), engine.Calls[^1]);
        Assert.Null(vm.Toast);
    }

    [Fact]
    public async Task Released_phase_of_other_actions_is_ignored()
    {
        var (vm, engine, _) = await CreateAsync();
        await using var _ = vm;

        vm.Handle(new InputCommand(InputAction.TogglePlay, Phase: InputPhase.Released));
        Assert.DoesNotContain(engine.Calls, c => c.Method == "SetPaused");
    }

    [Fact]
    public async Task Confirm_in_watch_acts_as_line_translation()
    {
        var (vm, _, _) = await CreateAsync();
        await using var _ = vm;

        vm.SetSubtitleMode(SubtitleDisplayMode.Bilingual);
        vm.Handle(new InputCommand(InputAction.Confirm));
        Assert.Equal(LineTranslationReveal.AlreadyShowingHint, vm.Toast);
    }

    [Fact]
    public async Task Line_translation_does_not_show_controls()
    {
        var (vm, _, advance) = await CreateAsync();
        await using var _ = vm;

        advance(TimeSpan.FromSeconds(3));
        Assert.False(vm.AreControlsVisible);

        vm.Handle(new InputCommand(InputAction.ShowLineTranslation));
        Assert.False(vm.AreControlsVisible);
        vm.Handle(new InputCommand(InputAction.TogglePlay));
        Assert.False(vm.AreControlsVisible);
        vm.Handle(new InputCommand(InputAction.NextCue));
        Assert.False(vm.AreControlsVisible);
        vm.Handle(new InputCommand(InputAction.CycleSubtitleMode));
        Assert.False(vm.AreControlsVisible);
    }

    [Fact]
    public async Task Seek_shows_controls()
    {
        var (vm, _, advance) = await CreateAsync();
        await using var _ = vm;

        advance(TimeSpan.FromSeconds(3));
        Assert.False(vm.AreControlsVisible);

        vm.Handle(new InputCommand(InputAction.SeekForward, 10));
        Assert.True(vm.AreControlsVisible);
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
