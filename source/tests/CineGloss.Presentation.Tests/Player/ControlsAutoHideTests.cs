using CineGloss.Presentation.Player;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class ControlsAutoHideTests
{
    private readonly ManualTimerFactory timers = new();

    [Fact]
    public void Starts_visible()
    {
        using var controls = new ControlsAutoHide(timers);
        Assert.True(controls.IsVisible);
    }

    [Fact]
    public void Hides_after_three_seconds_without_activity()
    {
        using var controls = new ControlsAutoHide(timers);
        var changes = 0;
        controls.Changed += (_, _) => changes++;
        Advance(2.9);
        Assert.True(controls.IsVisible);
        Advance(0.1);
        Assert.False(controls.IsVisible);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Activity_restarts_the_countdown()
    {
        using var controls = new ControlsAutoHide(timers);
        Advance(2);
        controls.ReportActivity();
        Advance(2);
        Assert.True(controls.IsVisible);
        Advance(1);
        Assert.False(controls.IsVisible);
    }

    [Fact]
    public void Activity_while_hidden_shows_again()
    {
        using var controls = new ControlsAutoHide(timers);
        Advance(3);
        controls.ReportActivity();
        Assert.True(controls.IsVisible);
    }

    [Theory]
    [InlineData("paused")]
    [InlineData("menu")]
    [InlineData("pointer")]
    [InlineData("card")]
    public void Inhibitors_keep_controls_visible_then_restart_the_countdown(string inhibitor)
    {
        using var controls = new ControlsAutoHide(timers);
        Action<bool> change = inhibitor switch
        {
            "paused" => controls.SetPaused,
            "menu" => controls.SetMenuOpen,
            "card" => controls.SetCardOpen,
            _ => controls.SetPointerOverControls,
        };
        change(true);
        Advance(10);
        Assert.True(controls.IsVisible);
        change(false);
        Advance(3);
        Assert.False(controls.IsVisible);
    }

    [Fact]
    public void Pausing_while_hidden_shows_controls()
    {
        using var controls = new ControlsAutoHide(timers);
        Advance(3);
        controls.SetPaused(true);
        Assert.True(controls.IsVisible);
    }

    [Fact]
    public void Card_opening_while_hidden_keeps_controls_hidden()
    {
        using var controls = new ControlsAutoHide(timers);
        Advance(3);
        controls.SetCardOpen(true);
        Assert.False(controls.IsVisible);
        controls.SetCardOpen(false);
        Assert.False(controls.IsVisible);
    }

    [Fact]
    public void Lookup_pause_while_hidden_keeps_controls_hidden()
    {
        using var controls = new ControlsAutoHide(timers);
        Advance(3);
        controls.SetPaused(true, reveal: false);
        Assert.False(controls.IsVisible);
        controls.SetPaused(false);
        Assert.False(controls.IsVisible);
    }

    [Fact]
    public void Controls_focused_keeps_controls_visible()
    {
        using var controls = new ControlsAutoHide(timers);
        controls.SetControlsFocused(true);
        Advance(5);
        Assert.True(controls.IsVisible);
        controls.SetControlsFocused(false);
        Advance(3);
        Assert.False(controls.IsVisible);
    }

    [Fact]
    public void Gamepad_cursor_reveals_hidden_controls_and_restarts_countdown_on_exit()
    {
        using var controls = new ControlsAutoHide(timers);
        Advance(3);
        Assert.False(controls.IsVisible);

        controls.SetGamepadCursorOverControls(true);
        Assert.True(controls.IsVisible);
        Advance(4);
        Assert.True(controls.IsVisible);

        controls.SetGamepadCursorOverControls(false);
        Advance(2.9);
        Assert.True(controls.IsVisible);
        Advance(0.1);
        Assert.False(controls.IsVisible);
    }

    [Fact]
    public void Mouse_and_gamepad_hover_hold_controls_independently()
    {
        using var controls = new ControlsAutoHide(timers);
        controls.SetGamepadCursorOverControls(true);
        controls.SetPointerOverControls(true);
        controls.SetGamepadCursorOverControls(false);
        Advance(4);
        Assert.True(controls.IsVisible);
        controls.SetPointerOverControls(false);
        Advance(3);
        Assert.False(controls.IsVisible);
    }

    private void Advance(double seconds) => timers.Advance(TimeSpan.FromSeconds(seconds));
}
