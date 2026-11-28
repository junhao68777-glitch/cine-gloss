namespace CineGloss.Infrastructure.Mpv;

/// <summary>
/// mpv's <c>sub-pos</c> for subtitles that mpv renders itself (original ASS style). libass moves bottom-aligned
/// lines without explicit positioning up by this percentage of the picture height; top or <c>\pos</c> lines stay put.
/// </summary>
public static class MpvSubtitlePosition
{
    public const double Default = 100;

    /// <summary>
    /// Position that lifts bottom lines by the part of an overlay docked at the view's bottom edge that covers the
    /// letterboxed picture. Sizes share one unit (for example DIPs); the video size only supplies the aspect ratio.
    /// </summary>
    public static double AboveOverlay(double viewWidth, double viewHeight, double overlayHeight, int videoWidth, int videoHeight)
    {
        if (overlayHeight <= 0 || viewWidth <= 0 || viewHeight <= 0 || videoWidth <= 0 || videoHeight <= 0)
            return Default;

        var shownHeight = videoHeight * Math.Min(viewWidth / videoWidth, viewHeight / videoHeight);
        var lift = overlayHeight - (viewHeight - shownHeight) / 2;
        return lift <= 0 ? Default : Math.Round(Math.Max(0, Default - lift / shownHeight * 100), 2);
    }
}
