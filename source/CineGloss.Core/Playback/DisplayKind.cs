using System.Globalization;

namespace CineGloss.Core.Playback;

/// <summary>
/// What the user says a screen is (PLY-12). PC monitors show gamma 2.2, so video is converted for them; TVs and
/// projectors expect BT.1886 and get it unchanged, in BT.709 or (when the device is locked to it) BT.2020 primaries.
/// </summary>
public enum DisplayKind { Monitor, TvBt709, TvBt2020 }

public enum DisplayConnection { Other, Internal, Hdmi, DisplayPort }

/// <param name="Id">EDID manufacturer and product code such as <c>HEC0089</c>; screens of the same model share it.</param>
public sealed record ConnectedDisplay(string Id, string Name, int Width, int Height, int RefreshHz,
    DisplayConnection Connection, bool IsHdrEnabled, bool HasAppWindow);

public interface IDisplayCatalog
{
    /// <summary>The screens that are connected and active now.</summary>
    IReadOnlyList<ConnectedDisplay> List();
}

public static class DisplayIds
{
    /// <summary>
    /// <c>HEC0089</c>-style id from the EDID vendor and product codes as Windows reports them: EDID stores the PnP
    /// vendor as three 5-bit letters big-endian, and the 16-bit value arrives byte-swapped.
    /// </summary>
    public static string FromEdid(ushort manufacturer, ushort product)
    {
        var value = (ushort)((manufacturer >> 8) | (manufacturer << 8));
        Span<char> vendor = [(char)('@' + ((value >> 10) & 31)), (char)('@' + ((value >> 5) & 31)), (char)('@' + (value & 31))];
        return string.Concat(vendor, product.ToString("X4", CultureInfo.InvariantCulture));
    }
}
