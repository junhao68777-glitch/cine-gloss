using CineGloss.Core.Playback;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Tests.Fakes;
using Xunit;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerViewModelOverlayTests
{
    private static readonly PlaybackState Loaded = PlaybackState.Initial with
    {
        IsLoaded = true,
        Duration = TimeSpan.FromSeconds(600),
        IsPaused = false
    };

    [Fact]
    public async Task Resumes_only_if_it_paused()
    {
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        engine.Push(Loaded);
        await using var vm = new PlayerViewModel(
            new PlayerSession("m1", "Sample", new TestSource(), null),
            engine,
            new ImmediateDispatcher(),
            timers);

        Assert.True(vm.PauseForOverlay());
        Assert.Equal([("SetPaused", true)], engine.Calls);

        vm.ResumeAfterOverlay(true);
        Assert.Equal([("SetPaused", true), ("SetPaused", false)], engine.Calls);

        engine.Calls.Clear();
        engine.Push(Loaded with { IsPaused = true });

        Assert.False(vm.PauseForOverlay());
        Assert.Empty(engine.Calls);

        vm.ResumeAfterOverlay(false);
        Assert.Empty(engine.Calls);
    }

    private sealed class TestSource : IVideoSource
    {
        public string PlaybackUri => "sample.mkv";
        public VideoIdentity Identity => new(PlaybackUri, 1, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => ValueTask.FromResult<Stream>(Stream.Null);
    }
}
