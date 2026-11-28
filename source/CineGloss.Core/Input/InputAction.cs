namespace CineGloss.Core.Input;

public enum InputAction
{
    Point, Confirm, Back, TogglePlay, ShowLineTranslation, CycleSubtitleMode, PreviousCue, NextCue,
    RaiseVolume, LowerVolume, SeekBack, SeekForward, ReplayCue, TemporarySpeedUp, PointFirstWord,
    ToggleControls, ToggleSidePanel, Navigate, ToggleFullScreen, OpenFile, ToggleCueLoop
}

public readonly record struct InputCommand(InputAction Action, int Amount = 0);
