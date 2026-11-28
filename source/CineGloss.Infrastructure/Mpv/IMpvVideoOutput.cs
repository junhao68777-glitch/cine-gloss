using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public interface IMpvVideoOutput
{
    event EventHandler? VideoReconfigured;
    long GetSwapChainHandle();
    void SetCompositionSize(int width, int height);
    void ApplyDisplayHdr(DisplayHdrState state);
    string? GetPropertyString(string name);
}
