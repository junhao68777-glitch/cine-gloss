using CineGloss.App.Windows.Input;
using CineGloss.Core.Input;

namespace CineGloss.App.Windows.Pages;

public sealed partial class PlayerPage : IGamepadHandler
{
    public void OnGamepad(GamepadEvent gamepadEvent)
    {
        if (viewModel is not { } vm)
            return;
        if (GamepadBindings.Resolve(InputContext.PlayerWatch, gamepadEvent) is not { } command)
            return;
        ApplyAction(vm.Handle(command));
    }

    public void OnGamepadFrame(double rightX, double rightY, TimeSpan elapsed)
    {
    }

    public void ReleaseGamepad() => viewModel?.ReleaseHeldInput();
}
