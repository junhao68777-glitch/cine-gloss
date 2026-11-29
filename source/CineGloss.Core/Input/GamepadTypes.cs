namespace CineGloss.Core.Input;

[Flags]
public enum GamepadButtons : uint
{
    None = 0,
    Menu = 1,
    View = 2,
    A = 4,
    B = 8,
    X = 16,
    Y = 32,
    DPadUp = 64,
    DPadDown = 128,
    DPadLeft = 256,
    DPadRight = 512,
    LeftShoulder = 1024,
    RightShoulder = 2048,
    LeftThumbstick = 4096,
    RightThumbstick = 8192
}

public readonly record struct GamepadReading(
    GamepadButtons Buttons,
    double LeftX,
    double LeftY,
    double RightX,
    double RightY,
    double LeftTrigger,
    double RightTrigger);

public enum GamepadControl
{
    A, B, X, Y, DPadUp, DPadDown, DPadLeft, DPadRight, LeftShoulder, RightShoulder, LeftTrigger, RightTrigger,
    LeftThumb, RightThumb, Menu, View, LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight
}

public enum GamepadEdge { Pressed, Repeated, Released }

public readonly record struct GamepadEvent(GamepadControl Control, GamepadEdge Edge);

public enum InputContext { PlayerWatch, PlayerMenu, PlayerPanel, Browse }
