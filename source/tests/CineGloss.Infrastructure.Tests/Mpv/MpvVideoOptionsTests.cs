using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvVideoOptionsTests
{
    [Fact]
    public void Display_options_use_sdr_target_when_windows_hdr_is_off()
    {
        KeyValuePair<string, string>[] expected = [new("target-trc", "bt.1886"), new("target-prim", "bt.709"), new("target-peak", "auto")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(false, 445.760986328125)));
    }

    [Fact]
    public void Display_options_restore_hdr_defaults_with_rounded_peak()
    {
        KeyValuePair<string, string>[] expected = [new("target-trc", "auto"), new("target-prim", "auto"), new("target-peak", "446")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(true, 445.760986328125)));
        Assert.Equal("auto", MpvVideoOptions.ForDisplay(new DisplayHdrState(true, 0)).Single(o => o.Key == "target-peak").Value);
    }

    [Theory]
    [InlineData(5.0, "10")]
    [InlineData(20000.0, "10000")]
    [InlineData(double.NaN, "auto")]
    public void Target_peak_is_clamped_to_libmpv_range(double nits, string expected) =>
        Assert.Equal(expected, MpvVideoOptions.FormatTargetPeak(nits));
}
