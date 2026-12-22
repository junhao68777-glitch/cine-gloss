namespace CineGloss.Presentation.Library;

public static class ForegroundSyncPolicy
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    public static bool ShouldSync(DateTimeOffset? lastCompleted, DateTimeOffset now, bool isSyncing)
    {
        if (isSyncing)
            return false;
        if (lastCompleted is null)
            return true;
        return now - lastCompleted.Value > Interval;
    }
}
