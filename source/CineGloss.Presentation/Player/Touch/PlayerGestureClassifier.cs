namespace CineGloss.Presentation.Player.Touch;

public sealed class PlayerGestureClassifier(PlayerGestureOptions options)
{
    private readonly record struct Touch(double X, double Y, long Time);
    private Touch? contact;
    private Touch? pendingTap;
    private bool mayDoubleTap;
    private PlayerGestureKind? drag;
    private bool holding;
    private double width = options.WidthDp;
    private double height = options.HeightDp;

    public IReadOnlyList<PlayerGesture> Down(double x, double y, long timeMs)
    {
        var gestures = Tick(timeMs);
        if (width <= 0 || height <= 0 || x < options.EdgeXDp || x > width - options.EdgeXDp ||
            y < options.EdgeYDp || y > height - options.EdgeYDp)
            return gestures;

        contact = new(x, y, timeMs);
        mayDoubleTap = pendingTap is { } first &&
            DistanceSquared(x - first.X, y - first.Y) <= options.DoubleTapSlopDp * options.DoubleTapSlopDp;
        return gestures;
    }

    public IReadOnlyList<PlayerGesture> Move(double x, double y, long timeMs)
    {
        if (contact is not { } start || holding)
            return Tick(timeMs);

        ClassifyDrag(x, y, start);
        var gestures = Tick(timeMs);
        return drag is { } kind ? [.. gestures, Drag(kind, x, y, start, false)] : gestures;
    }

    public IReadOnlyList<PlayerGesture> Up(double x, double y, long timeMs)
    {
        if (contact is not { } start)
            return Tick(timeMs);

        if (!holding)
            ClassifyDrag(x, y, start);
        var gestures = Tick(timeMs);
        IReadOnlyList<PlayerGesture> result = gestures;
        if (holding)
            result = [.. gestures, new(PlayerGestureKind.HoldEnd, true)];
        else if (drag is { } kind)
            result = [.. gestures, Drag(kind, x, y, start, true)];
        else if (mayDoubleTap && pendingTap is { } first &&
            DistanceSquared(x - first.X, y - first.Y) <= options.DoubleTapSlopDp * options.DoubleTapSlopDp)
        {
            pendingTap = null;
            var doubleTap = x < width * 0.2 ? PlayerGestureKind.DoubleTapLeft
                : x <= width * 0.8 ? PlayerGestureKind.DoubleTapCenter : PlayerGestureKind.DoubleTapRight;
            result = [.. gestures, new(doubleTap, true)];
        }
        else
        {
            if (pendingTap.HasValue)
                result = [.. gestures, new(PlayerGestureKind.SingleTap, true)];
            pendingTap = new(x, y, timeMs);
        }

        ResetContact();
        return result;
    }

    public IReadOnlyList<PlayerGesture> Cancel()
    {
        var wasHolding = holding;
        ResetContact();
        pendingTap = null;
        return wasHolding ? [new(PlayerGestureKind.HoldEnd, true)] : [];
    }

    public IReadOnlyList<PlayerGesture> Tick(long timeMs)
    {
        var startHold = contact is { } start && drag is null && !holding && timeMs - start.Time >= options.HoldMs;
        if (startHold)
        {
            holding = true;
            mayDoubleTap = false;
        }
        var singleTap = !mayDoubleTap && pendingTap is { } tap && timeMs - tap.Time > options.DoubleTapMs;
        if (singleTap)
            pendingTap = null;
        if (singleTap && startHold)
            return [new(PlayerGestureKind.SingleTap, true), new(PlayerGestureKind.HoldStart, false)];
        if (singleTap)
            return [new(PlayerGestureKind.SingleTap, true)];
        return startHold ? [new(PlayerGestureKind.HoldStart, false)] : [];
    }

    public void Resize(double widthDp, double heightDp)
    {
        width = widthDp;
        height = heightDp;
    }

    private void ClassifyDrag(double x, double y, Touch start)
    {
        var dx = x - start.X;
        var dy = y - start.Y;
        if (drag is not null || DistanceSquared(dx, dy) < options.DirectionLockDp * options.DirectionLockDp)
            return;
        mayDoubleTap = false;
        drag = Math.Abs(dx) >= Math.Abs(dy) ? PlayerGestureKind.SeekDrag
            : start.X < width / 2 ? PlayerGestureKind.BrightnessDrag : PlayerGestureKind.VolumeDrag;
    }

    private PlayerGesture Drag(PlayerGestureKind kind, double x, double y, Touch start, bool isFinal) =>
        kind == PlayerGestureKind.SeekDrag
            ? new(kind, isFinal) { SeekOffset = width > 0 ? options.SeekPerWidth * ((x - start.X) / width) : TimeSpan.Zero }
            : new(kind, isFinal) { LevelDelta = height > 0 ? Math.Clamp((start.Y - y) / height, -1, 1) : 0 };

    private static double DistanceSquared(double dx, double dy) => dx * dx + dy * dy;

    private void ResetContact()
    {
        contact = null;
        mayDoubleTap = false;
        drag = null;
        holding = false;
    }
}
