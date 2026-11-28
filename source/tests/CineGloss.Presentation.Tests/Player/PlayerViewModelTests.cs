using CineGloss.Core.Input;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerViewModelTests
{
    private readonly FakePlaybackEngine engine = new();
    private readonly ManualTimerFactory timers = new();
    private static readonly PlaybackState Loaded = PlaybackState.Initial with
    {
        IsLoaded = true, Duration = TimeSpan.FromSeconds(600), SelectedAudioTrackId = "1",
        Tracks = [new("1", MediaTrackKind.Video, null, null, "h264", null, null, true, false, false, true),
            new("1", MediaTrackKind.Audio, "5.1", "en", "ac3", null, 6, true, false, false, true),
            new("2", MediaTrackKind.Audio, "7.1", "en", "flac", null, 8, false, false, false, false)]
    };

    [Fact]
    public async Task Space_toggles_pause()
    {
        await using var vm = Create();
        vm.Handle(new(InputAction.TogglePlay));
        engine.Push(Loaded with { IsPaused = true });
        vm.Handle(new(InputAction.TogglePlay));
        Assert.Equal([("SetPaused", true), ("SetPaused", false)], engine.Calls);
    }

    [Theory]
    [InlineData(3, InputAction.SeekBack, 0)]
    [InlineData(598, InputAction.SeekForward, 600)]
    public async Task Seek_clamps_to_duration(int position, InputAction action, int expected)
    {
        await using var vm = Create();
        engine.Push(Loaded with { Position = TimeSpan.FromSeconds(position) });
        vm.Handle(new(action, 5));
        Assert.Equal(("Seek", TimeSpan.FromSeconds(expected)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task Volume_steps_clamp_and_show_toast()
    {
        await using var vm = Create();
        engine.Push(Loaded with { Volume = 98 });
        vm.Handle(new(InputAction.RaiseVolume, 5));
        Assert.Equal(("SetVolume", 100d), Assert.Single(engine.Calls));
        Assert.Equal("音量 100", vm.Toast);
        timers.Advance(TimeSpan.FromSeconds(2));
        Assert.Null(vm.Toast);
    }

    [Fact]
    public async Task Selecting_audio_track_shows_toast()
    {
        await using var vm = Create();
        vm.SelectAudioTrack("2");
        Assert.Equal(("SelectAudioTrack", "2"), Assert.Single(engine.Calls));
        Assert.Equal("音轨：7.1 · FLAC 7.1", vm.Toast);
    }

    [Fact]
    public async Task Passthrough_marks_only_the_selected_track()
    {
        await using var vm = Create();
        engine.Push(Loaded with { AudioOutput = new("ac3", "spdif-ac3", 2, "stereo") });
        Assert.Equal("直通：AC3", vm.AudioOutputText);
        Assert.EndsWith(" · 直通", vm.AudioTracks[0].Label);
        Assert.DoesNotContain("直通", vm.AudioTracks[1].Label);
        engine.Push(Loaded with { AudioOutput = new("ac3", "floatp", 6, "5.1") });
        Assert.Equal("PCM 5.1", vm.AudioOutputText);
        Assert.DoesNotContain("直通", vm.AudioTracks[0].Label);
    }

    [Fact]
    public async Task Setting_speed_shows_toast()
    {
        await using var vm = Create();
        vm.SetSpeed(1.25);
        Assert.Equal(("SetSpeed", 1.25d), Assert.Single(engine.Calls));
        Assert.Equal("倍速 1.25×", vm.Toast);
    }

    [Fact]
    public async Task Back_closes_menu_first_then_exits()
    {
        await using var vm = Create();
        vm.SetMenuOpen(true);
        Assert.Equal(PlayerViewAction.CloseMenu, vm.Back());
        vm.SetMenuOpen(false);
        Assert.Equal(PlayerViewAction.ExitPlayer, vm.Back());
    }

    [Fact]
    public async Task F_requests_full_screen_toggle()
    {
        await using var vm = Create();
        Assert.Equal(PlayerViewAction.ToggleFullScreen, vm.Handle(new(InputAction.ToggleFullScreen)));
    }

    [Fact]
    public async Task M_cycles_subtitle_mode()
    {
        var session = new PlayerSession("media", "sample", new TestSource(), null);
        var log = new RecordingLog();
        var subs = new PlayerSubtitles(session, new FakeSubtitleSource(), new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), timers, () => TimeSpan.Zero);
        engine.Push(Loaded);
        await using var vm = new PlayerViewModel(session, engine, new ImmediateDispatcher(), timers, subtitles: subs);

        vm.Handle(new(InputAction.CycleSubtitleMode));
        Assert.Equal("字幕：双语", vm.Toast);
    }

    [Theory]
    [InlineData(InputAction.NextCue)]
    [InlineData(InputAction.PreviousCue)]
    [InlineData(InputAction.ReplayCue)]
    [InlineData(InputAction.ShowLineTranslation)]
    [InlineData(InputAction.ToggleSidePanel)]
    public async Task Actions_of_later_milestones_do_nothing(InputAction action)
    {
        await using var vm = Create();
        Assert.Equal(PlayerViewAction.None, vm.Handle(new(action)));
        Assert.Empty(engine.Calls);
    }

    [Fact]
    public async Task State_updates_bindable_properties()
    {
        await using var vm = Create();
        engine.Push(Loaded with { Position = TimeSpan.FromSeconds(65), SelectedAudioTrackId = "2" });
        Assert.Equal("01:05", vm.PositionText);
        Assert.Equal("10:00", vm.DurationText);
        Assert.Collection(vm.AudioTracks,
            item => { Assert.Equal("1", item.Id); Assert.False(item.IsSelected); },
            item => { Assert.Equal("2", item.Id); Assert.True(item.IsSelected); });
    }

    [Fact]
    public async Task Controls_stay_visible_while_paused()
    {
        await using var vm = Create();
        engine.Push(Loaded with { IsPaused = true });
        timers.Advance(TimeSpan.FromSeconds(10));
        Assert.True(vm.AreControlsVisible);
    }

    private PlayerViewModel Create()
    {
        engine.Push(Loaded);
        return new(new PlayerSession("media", "sample", new TestSource(), null), engine, new ImmediateDispatcher(), timers);
    }

    private sealed class TestSource : IVideoSource
    {
        public string PlaybackUri => "sample.mkv";
        public VideoIdentity Identity => new(PlaybackUri, 1, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => ValueTask.FromResult<Stream>(Stream.Null);
    }
}
