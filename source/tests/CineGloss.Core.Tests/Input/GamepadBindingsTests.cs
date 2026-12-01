using CineGloss.Core.Input;

namespace CineGloss.Core.Tests.Input;

public sealed class GamepadBindingsTests
{
    [Theory]
    [InlineData(GamepadControl.A, InputAction.Confirm, 0)]
    [InlineData(GamepadControl.B, InputAction.Back, 0)]
    [InlineData(GamepadControl.X, InputAction.TogglePlay, 0)]
    [InlineData(GamepadControl.Y, InputAction.CycleSubtitleMode, 0)]
    [InlineData(GamepadControl.DPadLeft, InputAction.SeekBack, 10)]
    [InlineData(GamepadControl.DPadRight, InputAction.SeekForward, 10)]
    [InlineData(GamepadControl.DPadUp, InputAction.RaiseVolume, 5)]
    [InlineData(GamepadControl.DPadDown, InputAction.LowerVolume, 5)]
    [InlineData(GamepadControl.LeftShoulder, InputAction.PreviousCue, 0)]
    [InlineData(GamepadControl.RightShoulder, InputAction.NextCue, 0)]
    [InlineData(GamepadControl.LeftTrigger, InputAction.ReplayCue, 0)]
    [InlineData(GamepadControl.RightTrigger, InputAction.TemporarySpeedUp, 0)]
    [InlineData(GamepadControl.RightThumb, InputAction.PointFirstWord, 0)]
    [InlineData(GamepadControl.Menu, InputAction.ToggleControls, 0)]
    [InlineData(GamepadControl.View, InputAction.ToggleSidePanel, 0)]
    public void Watch_table(GamepadControl control, InputAction action, int amount) =>
        Assert.Equal(new InputCommand(action, amount), GamepadBindings.Resolve(InputContext.PlayerWatch, new(control, GamepadEdge.Pressed)));

    [Fact]
    public void Rt_is_hold_and_emits_release_phase()
    {
        Assert.Equal(
            new InputCommand(InputAction.TemporarySpeedUp, Phase: InputPhase.Released),
            GamepadBindings.Resolve(InputContext.PlayerWatch, new(GamepadControl.RightTrigger, GamepadEdge.Released)));
        Assert.Null(GamepadBindings.Resolve(InputContext.PlayerWatch, new(GamepadControl.A, GamepadEdge.Released)));
    }

    [Fact]
    public void Volume_repeats_but_seek_and_cue_jump_do_not()
    {
        Assert.Equal(
            new InputCommand(InputAction.RaiseVolume, 5),
            GamepadBindings.Resolve(InputContext.PlayerWatch, new(GamepadControl.DPadUp, GamepadEdge.Repeated)));
        Assert.Null(GamepadBindings.Resolve(InputContext.PlayerWatch, new(GamepadControl.DPadLeft, GamepadEdge.Repeated)));
        Assert.Null(GamepadBindings.Resolve(InputContext.PlayerWatch, new(GamepadControl.LeftShoulder, GamepadEdge.Repeated)));
    }

    [Fact]
    public void Menu_and_panel_directions_navigate()
    {
        Assert.Equal(
            new InputCommand(InputAction.Navigate, Direction: InputDirection.Left),
            GamepadBindings.Resolve(InputContext.PlayerMenu, new(GamepadControl.DPadLeft, GamepadEdge.Pressed)));
        Assert.Equal(
            new InputCommand(InputAction.Navigate, Direction: InputDirection.Up),
            GamepadBindings.Resolve(InputContext.PlayerPanel, new(GamepadControl.LeftStickUp, GamepadEdge.Repeated)));
    }

    [Fact]
    public void Panel_and_browse_shoulders_switch_sections()
    {
        Assert.Equal(new InputCommand(InputAction.SwitchSection, -1), GamepadBindings.Resolve(InputContext.PlayerPanel, new(GamepadControl.LeftShoulder, GamepadEdge.Pressed)));
        Assert.Equal(new InputCommand(InputAction.SwitchSection, 1), GamepadBindings.Resolve(InputContext.PlayerPanel, new(GamepadControl.RightShoulder, GamepadEdge.Pressed)));
        Assert.Equal(new InputCommand(InputAction.SwitchSection, -1), GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.LeftShoulder, GamepadEdge.Pressed)));
        Assert.Equal(new InputCommand(InputAction.SwitchSection, 1), GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.RightShoulder, GamepadEdge.Pressed)));
    }

    [Fact]
    public void Browse_table()
    {
        Assert.Equal(new InputCommand(InputAction.OpenSettings), GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.Menu, GamepadEdge.Pressed)));
        Assert.Equal(new InputCommand(InputAction.More), GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.X, GamepadEdge.Pressed)));
        Assert.Equal(new InputCommand(InputAction.Search), GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.Y, GamepadEdge.Pressed)));
        Assert.Null(GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.View, GamepadEdge.Pressed)));
        Assert.Null(GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.RightTrigger, GamepadEdge.Pressed)));
    }

    [Fact]
    public void Shared_player_keys_match_watch()
    {
        GamepadControl[] shared = [GamepadControl.X, GamepadControl.Y, GamepadControl.LeftTrigger, GamepadControl.RightTrigger, GamepadControl.View];
        foreach (var control in shared)
        {
            var expected = GamepadBindings.Resolve(InputContext.PlayerWatch, new(control, GamepadEdge.Pressed));
            Assert.Equal(expected, GamepadBindings.Resolve(InputContext.PlayerMenu, new(control, GamepadEdge.Pressed)));
            Assert.Equal(expected, GamepadBindings.Resolve(InputContext.PlayerPanel, new(control, GamepadEdge.Pressed)));
        }
        Assert.Equal(
            new InputCommand(InputAction.PreviousCue),
            GamepadBindings.Resolve(InputContext.PlayerMenu, new(GamepadControl.LeftShoulder, GamepadEdge.Pressed)));
        Assert.Equal(
            new InputCommand(InputAction.NextCue),
            GamepadBindings.Resolve(InputContext.PlayerMenu, new(GamepadControl.RightShoulder, GamepadEdge.Pressed)));
    }

    [Fact]
    public void Left_stick_and_left_thumb_unbound_in_watch()
    {
        GamepadControl[] unbound = [GamepadControl.LeftStickUp, GamepadControl.LeftStickDown, GamepadControl.LeftStickLeft, GamepadControl.LeftStickRight, GamepadControl.LeftThumb];
        foreach (var control in unbound)
            Assert.Null(GamepadBindings.Resolve(InputContext.PlayerWatch, new(control, GamepadEdge.Pressed)));
    }

    [Fact]
    public void Browse_Y_maps_to_search() =>
        Assert.Equal(new InputCommand(InputAction.Search), GamepadBindings.Resolve(InputContext.Browse, new(GamepadControl.Y, GamepadEdge.Pressed)));
}
