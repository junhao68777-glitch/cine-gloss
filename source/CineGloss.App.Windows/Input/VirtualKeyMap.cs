using CineGloss.Core.Input;
using Windows.System;

namespace CineGloss.App.Windows.Input;

internal static class VirtualKeyMap
{
    public static KeyChord? ToChord(VirtualKey key, bool control)
    {
        InputKey? input = key switch
        {
            VirtualKey.Space => InputKey.Space,
            VirtualKey.A => InputKey.A,
            VirtualKey.D => InputKey.D,
            VirtualKey.S => InputKey.S,
            VirtualKey.T => InputKey.T,
            VirtualKey.M => InputKey.M,
            VirtualKey.L => InputKey.L,
            VirtualKey.Left => InputKey.Left,
            VirtualKey.Right => InputKey.Right,
            VirtualKey.Up => InputKey.Up,
            VirtualKey.Down => InputKey.Down,
            VirtualKey.F => InputKey.F,
            VirtualKey.Escape => InputKey.Escape,
            VirtualKey.O => InputKey.O,
            VirtualKey.R => InputKey.R,
            _ => null
        };
        return input is { } value ? new KeyChord(value, control) : null;
    }
}
