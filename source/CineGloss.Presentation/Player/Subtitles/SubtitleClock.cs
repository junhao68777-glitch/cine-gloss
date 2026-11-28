namespace CineGloss.Presentation.Player.Subtitles;

public sealed class SubtitleClock(Func<TimeSpan> elapsed)
{
    private static readonly TimeSpan MaxExtrapolation = TimeSpan.FromSeconds(1);
    private TimeSpan basePosition;
    private TimeSpan baseElapsed;
    private double speed = 1;
    private bool paused = true;
    private bool hasBase;

    public void Update(TimeSpan position, double speed, bool paused)
    {
        basePosition = position;
        baseElapsed = elapsed();
        this.speed = speed;
        this.paused = paused;
        hasBase = true;
    }

    public TimeSpan Now
    {
        get
        {
            if (!hasBase || paused)
                return basePosition;
            var dt = elapsed() - baseElapsed;
            if (dt <= TimeSpan.Zero)
                return basePosition;
            var extraTicks = (long)(dt.Ticks * speed);
            if (extraTicks > MaxExtrapolation.Ticks)
                extraTicks = MaxExtrapolation.Ticks;
            return basePosition + TimeSpan.FromTicks(Math.Max(0, extraTicks));
        }
    }
}
