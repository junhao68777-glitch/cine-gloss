namespace CineGloss.Presentation.Player;

/// <summary>Top and bottom bands, in page coordinates, where moving the pointer brings hidden controls back.</summary>
public readonly record struct RevealBands(double HeaderBottom, double BottomTop);

/// <summary>Decides which pointer and gamepad cursor positions ask for the controls (UX-PLY-03).</summary>
public static class ControlsRevealBands
{
    /// <summary>
    /// The bottom band starts at the lower of the controls' top edge and the subtitle area's bottom edge,
    /// so low subtitles lying over the hidden controls stay outside it.
    /// </summary>
    public static double BottomBandTop(double controlsTop, double? subtitlesBottom) =>
        subtitlesBottom is { } bottom ? Math.Max(controlsTop, bottom) : controlsTop;

    /// <summary>Whether a pointer move (not a click) counts as activity.</summary>
    public static bool PointerMoveReveals(bool controlsVisible, bool inSubtitles, double y, RevealBands bands)
    {
        if (inSubtitles)
            return false;
        return controlsVisible || y <= bands.HeaderBottom || y >= bands.BottomTop;
    }

    /// <summary>Whether the gamepad cursor counts as resting on the controls.</summary>
    public static bool CursorOverControls(bool controlsVisible, bool inSubtitles, bool inControlsRect, double y, RevealBands bands)
    {
        if (inSubtitles)
            return false;
        return controlsVisible ? inControlsRect : y >= bands.BottomTop;
    }
}
