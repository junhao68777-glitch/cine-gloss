using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

internal sealed class MpvRemotePosition
{
    private static readonly TimeSpan EndTolerance = TimeSpan.FromSeconds(2);

    public bool IsSeeking { get; private set; }
    public bool HasRestarted { get; private set; }

    public void BeginSeek()
    {
        IsSeeking = true;
        HasRestarted = false;
    }

    public void PlaybackRestarted() => HasRestarted = true;

    public PlaybackState Update(PlaybackState state, TimeSpan position, TimeSpan? cacheEnd = null)
    {
        if (state.StreamFailed)
            return state;
        if (IsSeeking)
        {
            // A restart can occur without a decoded frame. Require data from the new cache range.
            if (!HasRestarted || cacheEnd is not { } end || end < position)
                return state;
            Reset();
        }
        return state with { Position = position };
    }

    public PlaybackState End(PlaybackState state, TimeSpan? cacheEnd)
    {
        if (!state.IsLoaded || state.StreamFailed || state.IsEnded)
            return state;

        // mpv may seek to the nominal duration to hold the last frame after a failed HTTP read.
        var receivedThrough = cacheEnd ?? (IsSeeking ? null : state.Position);
        if (receivedThrough is null || state.Duration - receivedThrough > EndTolerance)
            return state with { StreamFailed = true };

        Reset();
        return state with { IsEnded = true, Position = state.Duration - receivedThrough <= EndTolerance
            ? receivedThrough.Value : state.Position };
    }

    public void Reset()
    {
        IsSeeking = false;
        HasRestarted = false;
    }
}
