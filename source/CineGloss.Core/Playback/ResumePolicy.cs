namespace CineGloss.Core.Playback;

public static class ResumePolicy
{
    public static bool IsCompleted(TimeSpan position, TimeSpan? duration, int thresholdPercent) =>
        duration is { Ticks: > 0 } total && (decimal)(total.Ticks - Math.Max(0, position.Ticks)) * 100 < (decimal)total.Ticks * thresholdPercent;

    public static TimeSpan? GetStartPosition(WatchRecord? record) => record is { IsCompleted: false } ? record.Position : null;
}
