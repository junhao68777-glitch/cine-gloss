namespace CineGloss.App.Windows.Input;

internal interface IGamepadSwitchTarget
{
    bool TrySwitch(int amount);
}
