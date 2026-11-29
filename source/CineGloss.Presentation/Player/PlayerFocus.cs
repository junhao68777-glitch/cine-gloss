using CineGloss.Core.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Player;

public enum PlayerFocusArea { Video, Controls, Panel }

public sealed partial class PlayerFocus : ObservableObject
{
    [ObservableProperty] public partial PlayerFocusArea Area { get; private set; }

    public InputContext Context => Area switch
    {
        PlayerFocusArea.Controls => InputContext.PlayerMenu,
        PlayerFocusArea.Panel => InputContext.PlayerPanel,
        _ => InputContext.PlayerWatch
    };

    public void ToggleControls(bool panelOpen)
    {
        if (!LeaveControls(panelOpen))
            Area = PlayerFocusArea.Controls;
    }

    public bool LeaveControls(bool panelOpen)
    {
        if (Area != PlayerFocusArea.Controls)
            return false;
        Area = panelOpen ? PlayerFocusArea.Panel : PlayerFocusArea.Video;
        return true;
    }

    public void PanelOpened() => Area = PlayerFocusArea.Panel;

    public void PanelClosed()
    {
        if (Area == PlayerFocusArea.Panel)
            Area = PlayerFocusArea.Video;
    }
}
