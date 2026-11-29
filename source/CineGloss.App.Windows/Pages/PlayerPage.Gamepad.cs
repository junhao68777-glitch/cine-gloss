using System.ComponentModel;
using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Player.Lookup;
using Windows.Foundation;
using CineGloss.App.Windows.Input;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows.Pages;

public sealed partial class PlayerPage : IGamepadHandler
{
    private GamepadCursor? gamepadCursor;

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
        if (e.PropertyName != nameof(PlayerFocus.Area) || viewModel is not { } vm)
            return;
        if (vm.Focus.Area != PlayerFocusArea.Video)
            gamepadCursor?.Hide();
        if (!HostWindow.Gamepad.LastInputWasGamepad)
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
        if (viewModel?.InputContext == InputContext.PlayerWatch)
            gamepadCursor?.Update(rightX, rightY, elapsed);
    }

    public void ReleaseGamepad()
    {
        viewModel?.ReleaseHeldInput();
        gamepadCursor?.Hide();
    }

    private GamepadCursor AttachGamepadCursor(PlayerLookup lookup, ISettingsStore settings)
    {
        var startedAt = Stopwatch.GetTimestamp();
        var cursor = new GamepadCursor(lookup, settings, () => Stopwatch.GetElapsedTime(startedAt));
        gamepadCursor = cursor;
        cursor.SetArea(VideoStage.ActualWidth, VideoStage.ActualHeight);
        cursor.Changed += OnGamepadCursorChanged;
        UpdateCursorTargets();
        return cursor;
    }

    private void DetachGamepadCursor()
    {
        if (gamepadCursor is { } cursor)
            cursor.Changed -= OnGamepadCursorChanged;
        gamepadCursor = null;
        CursorView.Update(null);
    }

    private void UpdateCursorTargets()
    {
        if (gamepadCursor is not { } cursor)
            return;

        var transform = SubtitlesView.WordRoot.TransformToVisual(VideoStage);
        CursorBox ToStage(Rect bounds)
        {
            var box = transform.TransformBounds(bounds);
            return new(box.Left, box.Top, box.Right, box.Bottom);
        }

        var targets = SubtitlesView.WordBoxes.Select(box => new CursorTarget(box.Word, ToStage(box.Bounds))).ToArray();
        var line = SubtitlesView.PrimaryOriginalBounds();
        cursor.SetTargets(targets, line is { } bounds ? ToStage(bounds) : null);
    }

    private void OnGamepadCursorChanged(object? sender, EventArgs e)
    {
        CursorView.Update(gamepadCursor);
        UpdateLookupHighlight();
    }

    private void UpdateLookupHighlight() => SubtitlesView.SetHighlight(displayedCard?.Span ??
        (gamepadCursor?.Snapped is { } word ? new WordSpan(word.CueIndex, word.WordIndex, word.WordIndex) : null));
}
