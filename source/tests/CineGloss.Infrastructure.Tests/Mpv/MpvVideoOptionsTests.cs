using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvVideoOptionsTests
{
    [Fact]
    public void Monitor_keeps_the_colorspace_hint_and_sdr_target()
    {
        KeyValuePair<string, string>[] expected =
            [new("target-colorspace-hint", "yes"), new("target-trc", "bt.1886"), new("target-prim", "bt.709"), new("target-peak", "auto")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(false, 445.760986328125), DisplayKind.Monitor));
    }

    [Theory]
    [InlineData(DisplayKind.TvBt709, "bt.709")]
    [InlineData(DisplayKind.TvBt2020, "bt.2020")]
    public void Tv_turns_the_hint_off_and_outputs_bt1886(DisplayKind kind, string primaries)
    {
        KeyValuePair<string, string>[] expected =
            [new("target-colorspace-hint", "no"), new("target-trc", "bt.1886"), new("target-prim", primaries), new("target-peak", "auto")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(false, 0), kind));
    }

    [Theory]
    [InlineData(DisplayKind.Monitor)]
    [InlineData(DisplayKind.TvBt709)]
    [InlineData(DisplayKind.TvBt2020)]
    public void Windows_hdr_overrides_the_kind_with_rounded_peak(DisplayKind kind)
    {
        KeyValuePair<string, string>[] expected =
            [new("target-colorspace-hint", "yes"), new("target-trc", "auto"), new("target-prim", "auto"), new("target-peak", "446")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(true, 445.760986328125), kind));
        Assert.Equal("auto", MpvVideoOptions.ForDisplay(new DisplayHdrState(true, 0), kind).Single(o => o.Key == "target-peak").Value);
    }

    [Theory]
    [InlineData(5.0, "10")]
    [InlineData(20000.0, "10000")]
    [InlineData(double.NaN, "auto")]
    public void Target_peak_is_clamped_to_libmpv_range(double nits, string expected) =>
        Assert.Equal(expected, MpvVideoOptions.FormatTargetPeak(nits));
}
