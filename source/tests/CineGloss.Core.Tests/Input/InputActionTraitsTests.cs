using CineGloss.Core.Input;

namespace CineGloss.Core.Tests.Input;

public sealed class InputActionTraitsTests
{
    [Theory]
    [InlineData(InputAction.RaiseVolume)]
    [InlineData(InputAction.LowerVolume)]
    [InlineData(InputAction.SeekBack)]
    [InlineData(InputAction.SeekForward)]
    [InlineData(InputAction.ToggleControls)]
    [InlineData(InputAction.ToggleFullScreen)]
    public void Shows_controls(InputAction action) => Assert.True(InputActionTraits.ShowsControls(action));

    [Theory]
    [InlineData(InputAction.TogglePlay)]
    [InlineData(InputAction.Confirm)]
    [InlineData(InputAction.ShowLineTranslation)]
    [InlineData(InputAction.CycleSubtitleMode)]
    [InlineData(InputAction.PreviousCue)]
    [InlineData(InputAction.NextCue)]
    [InlineData(InputAction.ReplayCue)]
    [InlineData(InputAction.ToggleCueLoop)]
    [InlineData(InputAction.TemporarySpeedUp)]
    [InlineData(InputAction.PointFirstWord)]
    [InlineData(InputAction.Back)]
    [InlineData(InputAction.ToggleSidePanel)]
    public void Hides_controls(InputAction action) => Assert.False(InputActionTraits.ShowsControls(action));
}
