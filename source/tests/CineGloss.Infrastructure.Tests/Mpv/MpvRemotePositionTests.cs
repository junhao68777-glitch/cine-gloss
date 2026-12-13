using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvRemotePositionTests
{
    private static readonly PlaybackState Playing = PlaybackState.Initial with
    {
        IsLoaded = true,
        HasStarted = true,
        Position = TimeSpan.FromSeconds(499.04),
        Duration = TimeSpan.FromSeconds(3128.96),
    };

    [Fact]
    public void Failed_seek_preserves_position_through_restart_pause_and_eof()
    {
        var position = new MpvRemotePosition();
        position.BeginSeek();
        var state = position.Update(Playing, TimeSpan.FromSeconds(2356.86));
        position.PlaybackRestarted();
        position.PlaybackRestarted();
        state = position.Update(state, Playing.Duration!.Value);
        Assert.Equal(Playing.Position, state.Position);

        state = position.End(state with { IsPaused = true }, cacheEnd: null);

        Assert.Equal(Playing.Position, state.Position);
        Assert.True(state.StreamFailed);
        Assert.False(state.IsEnded);
    }

    [Fact]
    public void Restarted_seek_accepts_position_with_cached_data()
    {
        var position = new MpvRemotePosition();
        var target = TimeSpan.FromSeconds(2356.86);
        position.BeginSeek();
        position.PlaybackRestarted();

        var state = position.Update(Playing, target, target + TimeSpan.FromSeconds(1));

        Assert.Equal(target, state.Position);
        Assert.False(position.IsSeeking);
    }

    [Fact]
    public void End_requires_data_near_the_duration()
    {
        var position = new MpvRemotePosition();

        var interrupted = position.End(Playing, Playing.Position);
        var complete = position.End(Playing, Playing.Duration);

        Assert.True(interrupted.StreamFailed);
        Assert.False(interrupted.IsEnded);
        Assert.False(complete.StreamFailed);
        Assert.True(complete.IsEnded);
    }
}
