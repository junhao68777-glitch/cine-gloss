using CineGloss.Core.Input;

namespace CineGloss.Core.Tests.Input;

public sealed class KeyboardBindingsTests
{
    [Theory]
    [InlineData(InputKey.Space, false, InputAction.TogglePlay, 0)]
    [InlineData(InputKey.A, false, InputAction.PreviousCue, 0)]
    [InlineData(InputKey.D, false, InputAction.NextCue, 0)]
    [InlineData(InputKey.S, false, InputAction.ReplayCue, 0)]
    [InlineData(InputKey.R, false, InputAction.ToggleCueLoop, 0)]
    [InlineData(InputKey.T, false, InputAction.ShowLineTranslation, 0)]
    [InlineData(InputKey.M, false, InputAction.CycleSubtitleMode, 0)]
    [InlineData(InputKey.L, false, InputAction.ToggleSidePanel, 0)]
    [InlineData(InputKey.Left, false, InputAction.SeekBack, 5)]
    [InlineData(InputKey.Right, false, InputAction.SeekForward, 5)]
    [InlineData(InputKey.Up, false, InputAction.RaiseVolume, 5)]
    [InlineData(InputKey.Down, false, InputAction.LowerVolume, 5)]
    [InlineData(InputKey.F, false, InputAction.ToggleFullScreen, 0)]
    [InlineData(InputKey.Escape, false, InputAction.Back, 0)]
    [InlineData(InputKey.O, true, InputAction.OpenFile, 0)]
    public void Default_bindings_follow_keyboard_table(InputKey key, bool ctrl, InputAction action, int amount) =>
        Assert.Equal(new InputCommand(action, amount), KeyboardBindings.Default[new KeyChord(key, ctrl)]);

    [Fact]
    public void Bare_O_is_not_bound() => Assert.False(KeyboardBindings.Default.ContainsKey(new KeyChord(InputKey.O)));

    [Fact]
    public void Ctrl_F_maps_to_search() =>
        Assert.Equal(new InputCommand(InputAction.Search), KeyboardBindings.Default[new KeyChord(InputKey.F, true)]);
}
