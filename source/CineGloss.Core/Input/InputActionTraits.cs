namespace CineGloss.Core.Input;

/// <summary>Which actions show their result on the player control bar and therefore summon it.</summary>
public static class InputActionTraits
{
    public static bool ShowsControls(InputAction action) => action switch
    {
        InputAction.TogglePlay or InputAction.RaiseVolume or InputAction.LowerVolume
            or InputAction.SeekBack or InputAction.SeekForward
            or InputAction.ToggleControls or InputAction.ToggleFullScreen => true,
        _ => false,
    };
}
