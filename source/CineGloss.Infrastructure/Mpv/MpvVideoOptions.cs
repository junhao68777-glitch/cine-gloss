using System.Globalization;

namespace CineGloss.Infrastructure.Mpv;

public static class MpvVideoOptions
{
    public static string FormatTargetPeak(double? nits)
    {
        if (nits is not double value || value <= 0 || !double.IsFinite(value))
            return "auto";

        // libmpv accepts "auto" or a whole number in the range 10–10000.
        var peak = Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 10, 10000);
        return ((int)peak).ToString(CultureInfo.InvariantCulture);
    }
}
