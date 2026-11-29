using CineGloss.Core.Input;

namespace CineGloss.App.Windows.Input;

internal interface IGamepadHandler
{
    void OnGamepad(GamepadEvent gamepadEvent);
    void OnGamepadFrame(double rightX, double rightY, TimeSpan elapsed);
    void ReleaseGamepad();
}
