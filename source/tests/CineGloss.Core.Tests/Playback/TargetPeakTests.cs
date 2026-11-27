using CineGloss.Core.Playback;
using Xunit;

namespace CineGloss.Core.Tests.Playback;

public sealed class TargetPeakTests
{
    [Fact]
    public void TargetPeak_is_max_luminance_when_hdr_on() =>
        Assert.Equal(1015.0, new DisplayHdrState(true, 1015.0).TargetPeakNits);

    [Theory]
    [InlineData(false, 1015.0)]
    [InlineData(true, 0.0)]
    public void TargetPeak_is_auto_when_hdr_off_or_unknown_luminance(bool hdr, double nits) =>
        Assert.Null(new DisplayHdrState(hdr, nits).TargetPeakNits);
}
