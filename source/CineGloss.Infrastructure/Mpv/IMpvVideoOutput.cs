using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public interface IMpvVideoOutput
{
    event EventHandler? VideoReconfigured;
    long GetSwapChainHandle();
    void SetCompositionSize(int width, int height);
    /// <summary>Applies <see cref="MpvVideoOptions.ForDisplay"/> to the running engine.</summary>
    void ApplyDisplay(DisplayHdrState state, DisplayKind kind);
    /// <summary>Sets mpv's <c>sub-pos</c>; see <see cref="MpvSubtitlePosition"/>.</summary>
    void SetSubtitlePosition(double subPos);
    string? GetPropertyString(string name);
}
