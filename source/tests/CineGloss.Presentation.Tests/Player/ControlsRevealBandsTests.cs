using CineGloss.Presentation.Player;

namespace CineGloss.Presentation.Tests.Player;

public sealed class ControlsRevealBandsTests
{
    // A 1000 px tall page: header ends at 88, the bar starts at 880, low subtitles end at 960.
    private static readonly RevealBands Bands = new(88, ControlsRevealBands.BottomBandTop(880, 960));

    [Fact]
    public void Bottom_band_starts_below_low_subtitles()
    {
        Assert.Equal(960, ControlsRevealBands.BottomBandTop(880, 960));
        Assert.Equal(880, ControlsRevealBands.BottomBandTop(880, 700));
        Assert.Equal(880, ControlsRevealBands.BottomBandTop(880, null));
    }

    [Theory]
    [InlineData(500)]
    [InlineData(900)]
    public void Moving_in_the_middle_keeps_hidden_controls_hidden(double y) =>
        Assert.False(ControlsRevealBands.PointerMoveReveals(controlsVisible: false, inSubtitles: false, y, Bands));

    [Theory]
    [InlineData(40)]
    [InlineData(980)]
    public void Moving_in_a_band_brings_hidden_controls_back(double y) =>
        Assert.True(ControlsRevealBands.PointerMoveReveals(controlsVisible: false, inSubtitles: false, y, Bands));

    [Fact]
    public void Moving_anywhere_outside_subtitles_keeps_visible_controls()
    {
        Assert.True(ControlsRevealBands.PointerMoveReveals(controlsVisible: true, inSubtitles: false, 500, Bands));
        Assert.False(ControlsRevealBands.PointerMoveReveals(controlsVisible: true, inSubtitles: true, 500, Bands));
        Assert.False(ControlsRevealBands.PointerMoveReveals(controlsVisible: false, inSubtitles: true, 980, Bands));
    }

    [Fact]
    public void Cursor_beside_low_subtitles_is_not_over_hidden_controls()
    {
        Assert.False(ControlsRevealBands.CursorOverControls(controlsVisible: false, inSubtitles: false, inControlsRect: true, 920, Bands));
        Assert.True(ControlsRevealBands.CursorOverControls(controlsVisible: false, inSubtitles: false, inControlsRect: true, 970, Bands));
    }

    [Fact]
    public void Cursor_uses_the_bar_while_controls_are_visible()
    {
        Assert.True(ControlsRevealBands.CursorOverControls(controlsVisible: true, inSubtitles: false, inControlsRect: true, 900, Bands));
        Assert.False(ControlsRevealBands.CursorOverControls(controlsVisible: true, inSubtitles: false, inControlsRect: false, 500, Bands));
        Assert.False(ControlsRevealBands.CursorOverControls(controlsVisible: true, inSubtitles: true, inControlsRect: true, 900, Bands));
    }
}
