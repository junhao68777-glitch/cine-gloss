using CineGloss.Presentation.Player;

namespace CineGloss.Presentation.Tests.Player;

public sealed class SubtitleShiftLockTests
{
    [Fact]
    public void Follows_controls_when_unlocked()
    {
        var shiftLock = new SubtitleShiftLock(controlsVisible: false);
        Assert.False(shiftLock.Raised);
        shiftLock.SetControlsVisible(true);
        Assert.True(shiftLock.Raised);
        shiftLock.SetControlsVisible(false);
        Assert.False(shiftLock.Raised);
    }

    [Fact]
    public void Pointer_inside_freezes_position()
    {
        var shiftLock = new SubtitleShiftLock(controlsVisible: true);
        var changes = 0;
        shiftLock.Changed += (_, _) => changes++;
        shiftLock.SetPointerInside(true);
        shiftLock.SetControlsVisible(false);
        Assert.True(shiftLock.Raised);
        Assert.Equal(0, changes);

        shiftLock.SetPointerInside(false);
        Assert.False(shiftLock.Raised);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Card_open_freezes_lowered_position()
    {
        var shiftLock = new SubtitleShiftLock(controlsVisible: false);
        shiftLock.SetCardOpen(true);
        shiftLock.SetControlsVisible(true);
        Assert.False(shiftLock.Raised);
        shiftLock.SetCardOpen(false);
        Assert.True(shiftLock.Raised);
    }

    [Fact]
    public void Cursor_and_pointer_are_independent()
    {
        var shiftLock = new SubtitleShiftLock(controlsVisible: false);
        shiftLock.SetCursorInside(true);
        shiftLock.SetPointerInside(true);
        shiftLock.SetControlsVisible(true);
        shiftLock.SetPointerInside(false);
        Assert.False(shiftLock.Raised);
        shiftLock.SetCursorInside(false);
        Assert.True(shiftLock.Raised);
    }

    [Fact]
    public void Changed_fires_only_on_change()
    {
        var shiftLock = new SubtitleShiftLock(controlsVisible: false);
        var changes = 0;
        shiftLock.Changed += (_, _) => changes++;
        shiftLock.SetControlsVisible(false);
        shiftLock.SetPointerInside(true);
        shiftLock.SetPointerInside(false);
        Assert.Equal(0, changes);
        shiftLock.SetControlsVisible(true);
        shiftLock.SetControlsVisible(true);
        Assert.Equal(1, changes);
    }
}
