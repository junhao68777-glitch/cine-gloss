using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvSubtitlePositionTests
{
    [Theory]
    // Controls hidden: mpv default position.
    [InlineData(1600, 900, 0, 1920, 1080, 100)]
    // 16:9 video fills the view, so the whole 100-unit bar overlaps the picture.
    [InlineData(1600, 900, 100, 1920, 1080, 88.89)]
    // 2:1 video leaves 50-unit bars; only the other 50 units overlap 800 units of picture.
    [InlineData(1600, 900, 100, 3840, 1920, 93.75)]
    // 2.4:1 video: the bottom bar is taller than the controls, nothing to move.
    [InlineData(1600, 900, 100, 2400, 1000, 100)]
    // Unknown video size: leave the default.
    [InlineData(1600, 900, 100, 0, 0, 100)]
    public void Bottom_lines_clear_the_overlay(double viewWidth, double viewHeight, double overlayHeight,
        int videoWidth, int videoHeight, double expected) =>
        Assert.Equal(expected, MpvSubtitlePosition.AboveOverlay(viewWidth, viewHeight, overlayHeight, videoWidth, videoHeight));
}
