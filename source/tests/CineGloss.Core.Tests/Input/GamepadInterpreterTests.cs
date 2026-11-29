using CineGloss.Core.Input;

namespace CineGloss.Core.Tests.Input;

public sealed class GamepadInterpreterTests
{
    private static GamepadReading R(GamepadButtons b = GamepadButtons.None, double lx = 0, double ly = 0, double lt = 0, double rt = 0) =>
        new(b, lx, ly, 0, 0, lt, rt);

    private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

    [Fact]
    public void Button_press_and_release_emit_edges()
    {
        var g = new GamepadInterpreter();
        Assert.Equal([new GamepadEvent(GamepadControl.A, GamepadEdge.Pressed)], g.Update(R(GamepadButtons.A), Ms(0)));
        Assert.Empty(g.Update(R(GamepadButtons.A), Ms(16)));
        Assert.Equal([new GamepadEvent(GamepadControl.A, GamepadEdge.Released)], g.Update(R(), Ms(32)));
    }

    [Fact]
    public void Trigger_uses_enter_and_exit_thresholds()
    {
        var g = new GamepadInterpreter();
        Assert.Empty(g.Update(R(rt: 0.49), Ms(0)));
        Assert.Equal(GamepadEdge.Pressed, g.Update(R(rt: 0.5), Ms(16)).Single().Edge);
        Assert.Empty(g.Update(R(rt: 0.35), Ms(32)));
        Assert.Equal(new GamepadEvent(GamepadControl.RightTrigger, GamepadEdge.Released), g.Update(R(rt: 0.29), Ms(48)).Single());
    }

    [Fact]
    public void Left_stick_maps_dominant_axis_with_hysteresis()
    {
        var g = new GamepadInterpreter();
        Assert.Equal(new GamepadEvent(GamepadControl.LeftStickRight, GamepadEdge.Pressed), g.Update(R(lx: 0.6, ly: 0.2), Ms(0)).Single());
        Assert.Empty(g.Update(R(lx: 0.35), Ms(16)));
        Assert.Equal(GamepadEdge.Released, g.Update(R(lx: 0.2), Ms(32)).Single().Edge);
        Assert.Equal(new GamepadEvent(GamepadControl.LeftStickUp, GamepadEdge.Pressed), g.Update(R(lx: 0.2, ly: 0.7), Ms(48)).Single());
    }

    [Fact]
    public void Left_stick_direction_change_releases_old_first()
    {
        var g = new GamepadInterpreter();
        g.Update(R(lx: 0.8), Ms(0));
        Assert.Equal(
            [new GamepadEvent(GamepadControl.LeftStickRight, GamepadEdge.Released), new GamepadEvent(GamepadControl.LeftStickDown, GamepadEdge.Pressed)],
            g.Update(R(lx: 0.1, ly: -0.8), Ms(16)));
    }

    [Fact]
    public void Dpad_repeats_after_400ms_then_every_100ms()
    {
        var g = new GamepadInterpreter();
        g.Update(R(GamepadButtons.DPadUp), Ms(0));
        Assert.Empty(g.Update(R(GamepadButtons.DPadUp), Ms(399)));
        Assert.Equal(GamepadEdge.Repeated, g.Update(R(GamepadButtons.DPadUp), Ms(400)).Single().Edge);
        Assert.Empty(g.Update(R(GamepadButtons.DPadUp), Ms(450)));
        Assert.Equal(GamepadEdge.Repeated, g.Update(R(GamepadButtons.DPadUp), Ms(500)).Single().Edge);
        Assert.Single(g.Update(R(GamepadButtons.DPadUp), Ms(900)));
    }

    [Fact]
    public void Simultaneously_due_controls_emit_only_the_first_repeat()
    {
        var g = new GamepadInterpreter();
        var reading = R(GamepadButtons.DPadUp, lx: 0.8);
        g.Update(reading, Ms(0));

        Assert.Equal(new GamepadEvent(GamepadControl.DPadUp, GamepadEdge.Repeated), Assert.Single(g.Update(reading, Ms(400))));
        Assert.Empty(g.Update(reading, Ms(416)));
    }

    [Fact]
    public void Face_buttons_and_triggers_do_not_repeat()
    {
        var g = new GamepadInterpreter();
        var initial = g.Update(R(GamepadButtons.A, rt: 0.8), Ms(0));
        Assert.Equal(
            [new GamepadEvent(GamepadControl.A, GamepadEdge.Pressed), new GamepadEvent(GamepadControl.RightTrigger, GamepadEdge.Pressed)],
            initial);
        Assert.Empty(g.Update(R(GamepadButtons.A, rt: 0.8), Ms(500)));
        Assert.Empty(g.Update(R(GamepadButtons.A, rt: 0.8), Ms(1000)));
        Assert.Empty(g.Update(R(GamepadButtons.A, rt: 0.8), Ms(2000)));
    }

    [Fact]
    public void Reset_suppresses_held_controls_until_released()
    {
        var g = new GamepadInterpreter();
        g.Update(R(GamepadButtons.A), Ms(0));
        g.Reset();
        Assert.Empty(g.Update(R(GamepadButtons.A), Ms(16)));
        Assert.Empty(g.Update(R(), Ms(32)));
        Assert.Equal(GamepadEdge.Pressed, g.Update(R(GamepadButtons.A), Ms(48)).Single().Edge);
    }

    [Fact]
    public void Releases_come_before_presses()
    {
        var g = new GamepadInterpreter();
        g.Update(R(GamepadButtons.A), Ms(0));
        Assert.Equal(
            [new GamepadEvent(GamepadControl.A, GamepadEdge.Released), new GamepadEvent(GamepadControl.B, GamepadEdge.Pressed)],
            g.Update(R(GamepadButtons.B), Ms(16)));
    }
}
