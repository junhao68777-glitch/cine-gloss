namespace CineGloss.Infrastructure.Mpv;

public interface IMpvVideoOutput
{
    event EventHandler? VideoReconfigured;
    long GetSwapChainHandle();
    void SetCompositionSize(int width, int height);
    void SetTargetPeak(double? nits);
    string? GetPropertyString(string name);
}
