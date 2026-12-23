namespace CineGloss.Presentation.Player.Touch;

public sealed record PlayerGestureOptions(double WidthDp, double HeightDp)
{
    public double DirectionLockDp { get; init; } = 14;
    public double EdgeXDp { get; init; } = 20;
    public double EdgeYDp { get; init; } = 48;
    public double DoubleTapSlopDp { get; init; } = 32;
    public long DoubleTapMs { get; init; } = 300;
    public long HoldMs { get; init; } = 500;
    public TimeSpan SeekPerWidth { get; init; } = TimeSpan.FromSeconds(90);
}

public enum PlayerGestureKind
{
    SingleTap, DoubleTapLeft, DoubleTapCenter, DoubleTapRight,
    SeekDrag, BrightnessDrag, VolumeDrag, HoldStart, HoldEnd
}

public sealed record PlayerGesture(PlayerGestureKind Kind, bool IsFinal)
{
    public TimeSpan SeekOffset { get; init; }
    public double LevelDelta { get; init; }
}
