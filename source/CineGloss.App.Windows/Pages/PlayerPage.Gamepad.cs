using System.ComponentModel;
using CineGloss.App.Windows.Input;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows.Pages;

public sealed partial class PlayerPage : IGamepadHandler
{
    public void OnGamepad(GamepadEvent gamepadEvent)
    {
        if (viewModel is not { } vm || GamepadBindings.Resolve(vm.InputContext, gamepadEvent) is not { } command)
            return;

        vm.ReportActivity();
        if (command.Action == InputAction.Back)
        {
            if (!FocusDriver.ClosePopup(XamlRoot))
                ApplyAction(vm.Back());
            return;
        }

        var area = vm.Focus.Area;
        if (area != PlayerFocusArea.Video)
        {
            var scope = area == PlayerFocusArea.Controls ? (DependencyObject)Controls : SidePanel;
            void PlaceFocus() => ApplyGamepadFocus(area);
            switch (command.Action)
            {
                case InputAction.Navigate:
                    FocusDriver.Move(XamlRoot, command.Direction, scope, PlaceFocus);
                    return;
                case InputAction.Confirm:
                    if (!FocusDriver.EnsureFocusIn(XamlRoot, scope, PlaceFocus))
                        FocusDriver.Confirm(XamlRoot);
                    return;
                case InputAction.SwitchSection when area == PlayerFocusArea.Panel:
                    SidePanel.SwitchTab(command.Amount);
                    QueueGamepadFocus(vm, area);
                    return;
            }
        }

        ApplyAction(vm.Handle(command));
    }

    private void OnPlayerFocusChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PlayerFocus.Area) || viewModel is not { } vm || !HostWindow.Gamepad.LastInputWasGamepad)
            return;

        QueueGamepadFocus(vm, vm.Focus.Area);
    }

    private void QueueGamepadFocus(PlayerViewModel vm, PlayerFocusArea area)
    {
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (viewModel == vm && vm.Focus.Area == area && HostWindow.Gamepad.LastInputWasGamepad)
                ApplyGamepadFocus(area);
        });
    }

    private void ApplyGamepadFocus(PlayerFocusArea area)
    {
        switch (area)
        {
            case PlayerFocusArea.Controls: PlayButton.Focus(FocusState.Keyboard); break;
            case PlayerFocusArea.Panel: SidePanel.FocusCurrentTab(); break;
            case PlayerFocusArea.Video: PlayerRoot.Focus(FocusState.Programmatic); break;
        }
    }

    public void OnGamepadFrame(double rightX, double rightY, TimeSpan elapsed)
    {
    }

    public void ReleaseGamepad() => viewModel?.ReleaseHeldInput();
}
