using CineGloss.Core.Input;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerViewModelPanelTests
{
    private static PlayerViewModel Create() =>
        new(new PlayerSession("m1", "Sample", new StubVideoSource(), null),
            new FakePlaybackEngine(), new ImmediateDispatcher(), new ManualTimerFactory());

    [Fact]
    public async Task Panel_starts_closed()
    {
        await using var vm = Create();
        Assert.False(vm.IsSidePanelOpen);
    }

    [Fact]
    public async Task L_toggles_panel()
    {
        await using var vm = Create();
        vm.Handle(new(InputAction.ToggleSidePanel));
        Assert.True(vm.IsSidePanelOpen);
        vm.Handle(new(InputAction.ToggleSidePanel));
        Assert.False(vm.IsSidePanelOpen);
    }

    [Fact]
    public async Task Back_closes_menu_then_panel_then_exits()
    {
        await using var vm = Create();
        vm.SetMenuOpen(true);
        vm.ToggleSidePanel();

        Assert.Equal(PlayerViewAction.CloseMenu, vm.Back(isFullScreen: false));
        Assert.True(vm.IsSidePanelOpen);

        vm.SetMenuOpen(false);
        Assert.Equal(PlayerViewAction.None, vm.Back(isFullScreen: false));
        Assert.False(vm.IsSidePanelOpen);

        Assert.Equal(PlayerViewAction.ExitPlayer, vm.Back(isFullScreen: false));
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
