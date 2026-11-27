namespace CineGloss.Core.Playback;

public sealed record DisplayHdrState(bool IsHdrEnabled, double MaxLuminanceNits)
{
    public double? TargetPeakNits => IsHdrEnabled && MaxLuminanceNits > 0 && double.IsFinite(MaxLuminanceNits)
        ? MaxLuminanceNits
        : null;
}
