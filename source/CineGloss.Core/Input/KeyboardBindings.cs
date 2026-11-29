using System.Collections.Frozen;

namespace CineGloss.Core.Input;

public static class KeyboardBindings
{
    public static IReadOnlyDictionary<KeyChord, InputCommand> Default { get; } = new Dictionary<KeyChord, InputCommand>
    {
        [new(InputKey.Space)] = new(InputAction.TogglePlay),
        [new(InputKey.A)] = new(InputAction.PreviousCue),
        [new(InputKey.D)] = new(InputAction.NextCue),
        [new(InputKey.S)] = new(InputAction.ReplayCue),
        [new(InputKey.R)] = new(InputAction.ToggleCueLoop),
        [new(InputKey.T)] = new(InputAction.ShowLineTranslation),
        [new(InputKey.M)] = new(InputAction.CycleSubtitleMode),
        [new(InputKey.L)] = new(InputAction.ToggleSidePanel),
        [new(InputKey.Left)] = new(InputAction.SeekBack, 5),
        [new(InputKey.Right)] = new(InputAction.SeekForward, 5),
        [new(InputKey.Up)] = new(InputAction.RaiseVolume, 5),
        [new(InputKey.Down)] = new(InputAction.LowerVolume, 5),
        [new(InputKey.F)] = new(InputAction.ToggleFullScreen),
        [new(InputKey.Escape)] = new(InputAction.Back),
        [new(InputKey.O, true)] = new(InputAction.OpenFile),
        [new(InputKey.F, true)] = new(InputAction.Search),
    }.ToFrozenDictionary();
}
