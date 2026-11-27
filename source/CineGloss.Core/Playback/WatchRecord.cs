namespace CineGloss.Core.Playback;

public sealed record WatchRecord(string MediaId, DateTimeOffset LastWatchedUtc, TimeSpan Position, TimeSpan? Duration, bool IsCompleted);
