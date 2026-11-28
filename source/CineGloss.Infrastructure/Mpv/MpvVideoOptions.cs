using System.Globalization;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public static class MpvVideoOptions
{
    public static KeyValuePair<string, string>[] ForDisplay(DisplayHdrState state) =>
    [
        new("target-trc", state.IsHdrEnabled ? "auto" : "bt.1886"),
        new("target-prim", state.IsHdrEnabled ? "auto" : "bt.709"),
        new("target-peak", FormatTargetPeak(state.TargetPeakNits))
    ];

    public static string FormatTargetPeak(double? nits)
    {
        if (nits is not double value || value <= 0 || !double.IsFinite(value))
            return "auto";

        // libmpv accepts "auto" or a whole number in the range 10–10000.
        var peak = Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 10, 10000);
        return ((int)peak).ToString(CultureInfo.InvariantCulture);
    }
}
