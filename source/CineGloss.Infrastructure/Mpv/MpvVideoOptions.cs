using System.Globalization;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public static class MpvVideoOptions
{
    /// <summary>
    /// The output target for the screen the window is on (PLY-02, PLY-12). With the colorspace hint on, an SDR D3D11
    /// swapchain is tagged G22 and mpv converts BT.1886 video to gamma 2.2 for PC monitors; TVs and projectors already
    /// display BT.1886, so for them the hint is off and the video goes out unchanged. Windows HDR overrides the kind.
    /// </summary>
    public static KeyValuePair<string, string>[] ForDisplay(DisplayHdrState state, DisplayKind kind)
    {
        var hdr = state.IsHdrEnabled;
        var tv = !hdr && kind is DisplayKind.TvBt709 or DisplayKind.TvBt2020;
        return
        [
            new("target-colorspace-hint", tv ? "no" : "yes"),
            new("target-trc", hdr ? "auto" : "bt.1886"),
            new("target-prim", hdr ? "auto" : tv && kind == DisplayKind.TvBt2020 ? "bt.2020" : "bt.709"),
            new("target-peak", FormatTargetPeak(state.TargetPeakNits))
        ];
    }

    public static string FormatTargetPeak(double? nits)
    {
        if (nits is not double value || value <= 0 || !double.IsFinite(value))
            return "auto";

        // libmpv accepts "auto" or a whole number in the range 10–10000.
        var peak = Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 10, 10000);
        return ((int)peak).ToString(CultureInfo.InvariantCulture);
    }
}
