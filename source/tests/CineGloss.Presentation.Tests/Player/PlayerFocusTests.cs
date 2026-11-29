using CineGloss.Core.Input;
using CineGloss.Presentation.Player;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerFocusTests
{
    [Fact]
    public void Toggle_controls_from_video_enters_menu_and_back()
    {
        var focus = new PlayerFocus();
        focus.ToggleControls(panelOpen: false);
        Assert.Equal((PlayerFocusArea.Controls, InputContext.PlayerMenu), (focus.Area, focus.Context));
        focus.ToggleControls(panelOpen: false);
        Assert.Equal((PlayerFocusArea.Video, InputContext.PlayerWatch), (focus.Area, focus.Context));
    }

    [Fact]
    public void Leaving_controls_with_panel_open_returns_to_panel()
    {
        var focus = new PlayerFocus();
        focus.PanelOpened();
        focus.ToggleControls(panelOpen: true);
        Assert.True(focus.LeaveControls(panelOpen: true));
        Assert.Equal((PlayerFocusArea.Panel, InputContext.PlayerPanel), (focus.Area, focus.Context));
    }

    [Fact]
    public void Panel_open_and_close_move_area()
    {
        var focus = new PlayerFocus();
        focus.PanelOpened();
        Assert.Equal(PlayerFocusArea.Panel, focus.Area);
        focus.PanelClosed();
        Assert.Equal(PlayerFocusArea.Video, focus.Area);
    }

    [Fact]
    public void Closing_panel_while_in_controls_keeps_controls()
    {
        var focus = new PlayerFocus();
        focus.PanelOpened();
        focus.ToggleControls(panelOpen: true);
        focus.PanelClosed();
        Assert.Equal(PlayerFocusArea.Controls, focus.Area);
    }

    [Fact]
    public void Leave_controls_outside_controls_returns_false()
    {
        var focus = new PlayerFocus();
        Assert.False(focus.LeaveControls(panelOpen: false));
        Assert.Equal(PlayerFocusArea.Video, focus.Area);
    }
}
