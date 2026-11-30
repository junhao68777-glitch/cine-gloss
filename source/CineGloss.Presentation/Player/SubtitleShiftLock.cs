namespace CineGloss.Presentation.Player;

/// <summary>
/// Decides whether subtitles sit raised above the control bar. While the pointer or the gamepad
/// cursor is inside the subtitle area, or a lookup card is open, the position stays put so the
/// words do not slide away from under the pointer; once all are released it follows the controls.
/// </summary>
public sealed class SubtitleShiftLock
{
    private bool controlsVisible;
    private bool pointerInside;
    private bool cursorInside;
    private bool cardOpen;

    public SubtitleShiftLock(bool controlsVisible)
    {
        this.controlsVisible = controlsVisible;
        Raised = controlsVisible;
    }

    public bool Raised { get; private set; }

    public event EventHandler? Changed;

    public void SetControlsVisible(bool value) { controlsVisible = value; Refresh(); }

    public void SetPointerInside(bool value) { pointerInside = value; Refresh(); }

    public void SetCursorInside(bool value) { cursorInside = value; Refresh(); }

    public void SetCardOpen(bool value) { cardOpen = value; Refresh(); }

    private void Refresh()
    {
        if (pointerInside || cursorInside || cardOpen || Raised == controlsVisible)
            return;
        Raised = controlsVisible;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
