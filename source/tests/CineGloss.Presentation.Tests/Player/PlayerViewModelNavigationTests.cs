using CineGloss.Core.Input;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerViewModelNavigationTests
{
    private static readonly Cue[] ThreeCues =
    [
        new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "A", null),
        new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "B", null),
        new(2, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(9), "C", null),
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

    private static async Task<(PlayerViewModel Vm, FakePlaybackEngine Engine)> CreateWithCuesAsync(bool withCues = true)
    {
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        var log = new RecordingLog();
        var source = new FakeSubtitleSource();
        if (withCues)
        {
            source.Tracks =
            [
                new("mkv:4", "en", "English", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
                new("mkv:5", "en", "Other", false, SubtitleFormat.Srt) { ContainerTrackNumber = 5, ExtractorVersion = "mkv-1" },
            ];
            source.Cues["mkv:4"] = ThreeCues;
            source.Cues["mkv:5"] = [ThreeCues[0]];
        }

        var session = new PlayerSession("m1", "Sample", new StubVideoSource(), null);
        var subs = new PlayerSubtitles(session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), timers, () => TimeSpan.Zero);
        var vm = new PlayerViewModel(session, engine, new ImmediateDispatcher(), timers, subtitles: subs);
        subs.Start();
        await WaitUntilAsync(() => subs.Status != SubtitleLoadStatus.Loading);
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60) });
        engine.Calls.Clear();
        return (vm, engine);
    }

    [Fact]
    public async Task Next_seeks_to_next_cue_start()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(3) });
        vm.Handle(new(InputAction.NextCue));
        Assert.Equal(("Seek", TimeSpan.FromSeconds(4.5)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task Previous_inside_cue_goes_to_previous()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(5) });
        vm.Handle(new(InputAction.PreviousCue));
        Assert.Equal(("Seek", TimeSpan.FromSeconds(2)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task Previous_in_gap_goes_to_last_cue()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(4.2) });
        vm.Handle(new(InputAction.PreviousCue));
        Assert.Equal(("Seek", TimeSpan.FromSeconds(2)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task Replay_seeks_current_cue_start()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(5.5) });
        vm.Handle(new(InputAction.ReplayCue));
        Assert.Equal(("Seek", TimeSpan.FromSeconds(4.5)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task No_target_does_nothing()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.Zero });
        vm.Handle(new(InputAction.PreviousCue));
        Assert.Empty(engine.Calls);
        Assert.Null(vm.Toast);
    }

    [Fact]
    public async Task No_cues_toasts_no_subtitles()
    {
        var (vm, engine) = await CreateWithCuesAsync(withCues: false);
        await using var _ = vm;
        vm.Handle(new(InputAction.NextCue));
        Assert.Empty(engine.Calls);
        Assert.Equal("没有可用的字幕", vm.Toast);
    }

    [Fact]
    public async Task Toggle_loop_sets_engine_loop_and_seeks()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(5) });

        vm.Handle(new(InputAction.ToggleCueLoop));
        Assert.Equal("单句循环：开", vm.Toast);
        Assert.Equal([
            (nameof(IPlaybackEngine.SetLoop), ((TimeSpan?)TimeSpan.FromSeconds(4.5), (TimeSpan?)TimeSpan.FromSeconds(6.5))),
            (nameof(IPlaybackEngine.Seek), (object)TimeSpan.FromSeconds(4.5))
        ], engine.Calls);

        engine.Calls.Clear();
        vm.Handle(new(InputAction.ToggleCueLoop));
        Assert.Equal("单句循环：关", vm.Toast);
        Assert.Equal((nameof(IPlaybackEngine.SetLoop), ((TimeSpan?)null, (TimeSpan?)null)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task Next_moves_loop_to_target()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(5) });
        vm.Handle(new(InputAction.ToggleCueLoop));
        engine.Calls.Clear();

        vm.Handle(new(InputAction.NextCue));
        Assert.Equal([
            (nameof(IPlaybackEngine.SetLoop), ((TimeSpan?)TimeSpan.FromSeconds(7), (TimeSpan?)TimeSpan.FromSeconds(9))),
            (nameof(IPlaybackEngine.Seek), (object)TimeSpan.FromSeconds(7))
        ], engine.Calls);
    }

    [Fact]
    public async Task Seeking_clears_cue_loop()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(5) });
        vm.Handle(new(InputAction.ToggleCueLoop));
        engine.Calls.Clear();

        vm.Handle(new(InputAction.SeekForward, 5));
        Assert.Equal("单句循环：关", vm.Toast);
        Assert.Equal([
            (nameof(IPlaybackEngine.SetLoop), ((TimeSpan?)null, (TimeSpan?)null)),
            (nameof(IPlaybackEngine.Seek), (object)TimeSpan.FromSeconds(10))
        ], engine.Calls);
    }

    [Fact]
    public async Task Changing_track_clears_loop()
    {
        var (vm, engine) = await CreateWithCuesAsync();
        await using var _ = vm;
        engine.Push(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Duration = TimeSpan.FromSeconds(60), Position = TimeSpan.FromSeconds(5) });
        vm.Handle(new(InputAction.ToggleCueLoop));
        engine.Calls.Clear();

        vm.SelectSubtitleTrack("mkv:5");
        Assert.Contains(engine.Calls, c => c.Method == nameof(IPlaybackEngine.SetLoop) && Equals(c.Value, ((TimeSpan?)null, (TimeSpan?)null)));
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
    [Fact]
    public async Task Toggle_controls_enters_menu_context()
    {
        var (vm, _) = await CreateWithCuesAsync();
        await using var lifetime = vm;
        vm.Handle(new(InputAction.ToggleControls));
        Assert.Equal(InputContext.PlayerMenu, vm.InputContext);
        Assert.True(vm.AreControlsVisible);
    }

    [Fact]
    public async Task Side_panel_toggle_moves_focus_area()
    {
        var (vm, _) = await CreateWithCuesAsync();
        await using var lifetime = vm;
        vm.Handle(new(InputAction.ToggleSidePanel));
        Assert.Equal(PlayerFocusArea.Panel, vm.Focus.Area);
        vm.Handle(new(InputAction.ToggleSidePanel));
        Assert.Equal(PlayerFocusArea.Video, vm.Focus.Area);
    }

    [Fact]
    public async Task Back_order_menu_controls_panel_exit()
    {
        var (vm, _) = await CreateWithCuesAsync();
        await using var lifetime = vm;
        vm.OpenSidePanel();
        vm.Handle(new(InputAction.ToggleControls));
        vm.SetMenuOpen(true);
        Assert.Equal(PlayerViewAction.CloseMenu, vm.Back(isFullScreen: false));
        vm.SetMenuOpen(false);
        Assert.Equal(PlayerViewAction.None, vm.Back(isFullScreen: false));
        Assert.Equal(PlayerFocusArea.Panel, vm.Focus.Area);
        Assert.Equal(PlayerViewAction.None, vm.Back(isFullScreen: false));
        Assert.False(vm.IsSidePanelOpen);
        Assert.Equal(PlayerViewAction.ExitPlayer, vm.Back(isFullScreen: false));
    }

    [Fact]
    public async Task Back_exits_full_screen_before_player()
    {
        var (vm, _) = await CreateWithCuesAsync();
        await using var lifetime = vm;
        vm.OpenSidePanel();

        Assert.Equal(PlayerViewAction.None, vm.Back(isFullScreen: true));
        Assert.False(vm.IsSidePanelOpen);
        Assert.Equal(PlayerViewAction.ExitFullScreen, vm.Handle(new(InputAction.Back), isFullScreen: true));
        Assert.Equal(PlayerViewAction.ExitPlayer, vm.Back(isFullScreen: false));
    }

    [Fact]
    public async Task Back_skips_full_screen_when_windowed()
    {
        var (vm, _) = await CreateWithCuesAsync();
        await using var lifetime = vm;
        Assert.Equal(PlayerViewAction.ExitPlayer, vm.Back(isFullScreen: false));
    }
}
