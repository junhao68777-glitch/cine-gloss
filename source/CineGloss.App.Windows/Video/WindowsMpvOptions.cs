using System.Globalization;

namespace CineGloss.App.Windows.Video;

internal static class WindowsMpvOptions
{
    public static KeyValuePair<string, string>[] Create(int widthPx, int heightPx, double? targetPeakNits) =>
    [
        new("vo", "gpu-next"), new("gpu-api", "d3d11"), new("gpu-context", "d3d11"),
        new("d3d11-output-mode", "composition"), new("d3d11-composition-size", FormattableString.Invariant($"{widthPx}x{heightPx}")),
        new("hwdec", "auto-safe"), new("target-colorspace-hint", "yes"),
        new("target-peak", targetPeakNits?.ToString(CultureInfo.InvariantCulture) ?? "auto"),
        new("sub-visibility", "no"), new("secondary-sub-visibility", "no"), new("keep-open", "yes"),
        new("input-default-bindings", "no"), new("input-vo-keyboard", "no"), new("osc", "no"),
        new("ao", "wasapi"), new("audio-device", "auto"), new("audio-spdif", ""),
        new("audio-exclusive", "no"), new("audio-channels", "auto-safe")
    ];
}
