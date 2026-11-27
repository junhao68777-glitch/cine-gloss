namespace CineGloss.Core.Abstractions;

public sealed record AppSettings
{
    public PlaybackSettings Playback { get; init; } = new();
}

public sealed record PlaybackSettings
{
    public int WatchedThresholdPercent { get; init; } = 3;
}
