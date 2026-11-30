namespace CineGloss.Presentation.Player;

/// <summary>Top and bottom bands, in page coordinates, where moving the pointer brings hidden controls back.</summary>
public readonly record struct RevealBands(double HeaderBottom, double BottomTop);

/// <summary>Decides which pointer and gamepad cursor positions ask for the controls (UX-PLY-03).</summary>
public static class ControlsRevealBands
{
    /// <summary>Height of each band. Kept well below the low subtitles so reading them never reaches it.</summary>
    public const double EdgeHeight = 16;

    /// <summary>The bands along the top and bottom edges of the video area.</summary>
    public static RevealBands ForStage(double stageTop, double stageBottom) =>
        new(stageTop + EdgeHeight, stageBottom - EdgeHeight);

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
