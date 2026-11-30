using CineGloss.Presentation.Player;

namespace CineGloss.Presentation.Tests.Player;

public sealed class ControlsRevealBandsTests
{
    // A 1000 px tall video area; low subtitles end at 936 and their area at 960.
    private static readonly RevealBands Bands = ControlsRevealBands.ForStage(0, 1000);

    [Fact]
    public void Bands_are_16px_along_the_edges()
    {
        Assert.Equal(new RevealBands(16, 984), Bands);
        Assert.Equal(new RevealBands(116, 484), ControlsRevealBands.ForStage(100, 500));
    }

    [Theory]
    [InlineData(40)]
    [InlineData(500)]
    [InlineData(970)]
    public void Moving_in_the_middle_keeps_hidden_controls_hidden(double y) =>
        Assert.False(ControlsRevealBands.PointerMoveReveals(controlsVisible: false, inSubtitles: false, y, Bands));

    [Theory]
    [InlineData(10)]
    [InlineData(990)]
    public void Moving_in_a_band_brings_hidden_controls_back(double y) =>
        Assert.True(ControlsRevealBands.PointerMoveReveals(controlsVisible: false, inSubtitles: false, y, Bands));

    [Fact]
    public void Moving_anywhere_outside_subtitles_keeps_visible_controls()
    {
        Assert.True(ControlsRevealBands.PointerMoveReveals(controlsVisible: true, inSubtitles: false, 500, Bands));
        Assert.False(ControlsRevealBands.PointerMoveReveals(controlsVisible: true, inSubtitles: true, 500, Bands));
        Assert.False(ControlsRevealBands.PointerMoveReveals(controlsVisible: false, inSubtitles: true, 990, Bands));
    }

    [Fact]
    public void Cursor_beside_low_subtitles_is_not_over_hidden_controls()
    {
        Assert.False(ControlsRevealBands.CursorOverControls(controlsVisible: false, inSubtitles: false, inControlsRect: true, 970, Bands));
        Assert.True(ControlsRevealBands.CursorOverControls(controlsVisible: false, inSubtitles: false, inControlsRect: true, 990, Bands));
    }

    [Fact]
    public void Cursor_uses_the_bar_while_controls_are_visible()
    {
        Assert.True(ControlsRevealBands.CursorOverControls(controlsVisible: true, inSubtitles: false, inControlsRect: true, 900, Bands));
        Assert.False(ControlsRevealBands.CursorOverControls(controlsVisible: true, inSubtitles: false, inControlsRect: false, 500, Bands));
        Assert.False(ControlsRevealBands.CursorOverControls(controlsVisible: true, inSubtitles: true, inControlsRect: true, 900, Bands));
    }
}
