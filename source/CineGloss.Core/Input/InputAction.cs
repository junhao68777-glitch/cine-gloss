namespace CineGloss.Core.Input;

public enum InputAction
{
    Point, Confirm, Back, TogglePlay, ShowLineTranslation, CycleSubtitleMode, PreviousCue, NextCue,
    RaiseVolume, LowerVolume, SeekBack, SeekForward, ReplayCue, TemporarySpeedUp, PointFirstWord,
    ToggleControls, ToggleSidePanel, Navigate, ToggleFullScreen, OpenFile, ToggleCueLoop,
    SwitchSection, More, OpenSettings, Search
}

public enum InputDirection { None, Left, Right, Up, Down }

public enum InputPhase { Pressed, Released }

public readonly record struct InputCommand(
    InputAction Action,
    int Amount = 0,
    InputDirection Direction = InputDirection.None,
    InputPhase Phase = InputPhase.Pressed);
