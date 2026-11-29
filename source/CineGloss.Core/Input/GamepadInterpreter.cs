namespace CineGloss.Core.Input;

public sealed class GamepadInterpreter
{
    public const double TriggerPress = 0.5;
    public const double TriggerRelease = 0.3;
    public const double StickPress = 0.5;
    public const double StickRelease = 0.3;
    public static readonly TimeSpan RepeatDelay = TimeSpan.FromMilliseconds(400);
    public static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(100);

    private const int ControlCount = 20;
    private static readonly (GamepadButtons Button, GamepadControl Control)[] ButtonMap =
    [
        (GamepadButtons.A, GamepadControl.A),
        (GamepadButtons.B, GamepadControl.B),
        (GamepadButtons.X, GamepadControl.X),
        (GamepadButtons.Y, GamepadControl.Y),
        (GamepadButtons.DPadUp, GamepadControl.DPadUp),
        (GamepadButtons.DPadDown, GamepadControl.DPadDown),
        (GamepadButtons.DPadLeft, GamepadControl.DPadLeft),
        (GamepadButtons.DPadRight, GamepadControl.DPadRight),
        (GamepadButtons.LeftShoulder, GamepadControl.LeftShoulder),
        (GamepadButtons.RightShoulder, GamepadControl.RightShoulder),
        (GamepadButtons.LeftThumbstick, GamepadControl.LeftThumb),
        (GamepadButtons.RightThumbstick, GamepadControl.RightThumb),
        (GamepadButtons.Menu, GamepadControl.Menu),
        (GamepadButtons.View, GamepadControl.View),
    ];

    private readonly bool[] active = new bool[ControlCount];
    private readonly bool[] suppressed = new bool[ControlCount];
    private readonly TimeSpan[] nextRepeat = new TimeSpan[ControlCount];
    private bool needsBaseline;

    public IReadOnlyList<GamepadEvent> Update(GamepadReading reading, TimeSpan now)
    {
        Span<bool> next = stackalloc bool[ControlCount];
        next.Clear();

        foreach (var (button, control) in ButtonMap)
            next[(int)control] = (reading.Buttons & button) != 0;

        next[(int)GamepadControl.LeftTrigger] = IsTriggerDown(GamepadControl.LeftTrigger, reading.LeftTrigger);
        next[(int)GamepadControl.RightTrigger] = IsTriggerDown(GamepadControl.RightTrigger, reading.RightTrigger);

        if (ResolveLeftStick(reading.LeftX, reading.LeftY) is { } stickControl)
            next[(int)stickControl] = true;

        if (needsBaseline)
        {
            needsBaseline = false;
            for (var i = 0; i < ControlCount; i++)
            {
                suppressed[i] = next[i];
                active[i] = false;
            }
            return [];
        }

        for (var i = 0; i < ControlCount; i++)
        {
            if (suppressed[i] && !next[i])
                suppressed[i] = false;
        }

        List<GamepadEvent>? events = null;

        for (var i = 0; i < ControlCount; i++)
        {
            if (active[i] && !next[i])
            {
                active[i] = false;
                (events ??= []).Add(new((GamepadControl)i, GamepadEdge.Released));
            }
        }

        for (var i = 0; i < ControlCount; i++)
        {
            if (!active[i] && !suppressed[i] && next[i])
            {
                active[i] = true;
                nextRepeat[i] = now + RepeatDelay;
                (events ??= []).Add(new((GamepadControl)i, GamepadEdge.Pressed));
            }
        }

        var repeated = false;
        for (var i = 0; i < ControlCount; i++)
        {
            var control = (GamepadControl)i;
            if (!IsRepeatable(control) || !active[i] || now < nextRepeat[i])
                continue;

            nextRepeat[i] = now + RepeatInterval;
            if (repeated)
                continue;

            (events ??= []).Add(new(control, GamepadEdge.Repeated));
            repeated = true;
        }

        return events ?? (IReadOnlyList<GamepadEvent>)[];
    }

    public void Reset()
    {
        Array.Clear(active);
        Array.Clear(suppressed);
        needsBaseline = true;
    }

    private bool IsTriggerDown(GamepadControl control, double value)
    {
        var idx = (int)control;
        var held = active[idx] || suppressed[idx];
        return held ? value >= TriggerRelease : value >= TriggerPress;
    }

    private GamepadControl? ResolveLeftStick(double x, double y)
    {
        var magnitude = double.Hypot(x, y);
        if (magnitude >= StickPress)
        {
            if (Math.Abs(x) >= Math.Abs(y))
                return x >= 0 ? GamepadControl.LeftStickRight : GamepadControl.LeftStickLeft;
            return y >= 0 ? GamepadControl.LeftStickUp : GamepadControl.LeftStickDown;
        }

        if (magnitude >= StickRelease)
        {
            for (var i = (int)GamepadControl.LeftStickUp; i <= (int)GamepadControl.LeftStickRight; i++)
            {
                if (active[i] || suppressed[i])
                    return (GamepadControl)i;
            }
        }

        return null;
    }

    private static bool IsRepeatable(GamepadControl control) => control is
        GamepadControl.DPadUp or GamepadControl.DPadDown or GamepadControl.DPadLeft or GamepadControl.DPadRight or
        GamepadControl.LeftStickUp or GamepadControl.LeftStickDown or GamepadControl.LeftStickLeft or GamepadControl.LeftStickRight;
}
