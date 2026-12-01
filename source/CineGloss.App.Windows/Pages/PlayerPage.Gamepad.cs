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
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace CineGloss.App.Windows.Pages;

public sealed partial class PlayerPage : IGamepadHandler
{
    private GamepadCursor? gamepadCursor;

    public void OnGamepad(GamepadEvent gamepadEvent)
    {
        if (TraceOverlay.IsOpen)
        {
            if (GamepadBindings.Resolve(InputContext.PlayerPanel, gamepadEvent) is not { } overlayCmd)
                return;
            switch (overlayCmd.Action)
            {
                case InputAction.Back:
                    TraceOverlay.Close();
                    break;
                case InputAction.Navigate:
                    FocusDriver.Move(XamlRoot, overlayCmd.Direction, TraceOverlay.FocusScope, () => TraceOverlay.FocusInitial());
                    break;
                case InputAction.Confirm:
                    if (!FocusDriver.EnsureFocusIn(XamlRoot, TraceOverlay.FocusScope, () => TraceOverlay.FocusInitial()))
                        FocusDriver.Confirm(XamlRoot);
                    break;
            }
            return;
        }

        if (viewModel is not { } vm || GamepadBindings.Resolve(vm.InputContext, gamepadEvent) is not { } command)
            return;

        if (command.Action == InputAction.PointFirstWord && gamepadCursor is { IsVisible: true } cursor)
        {
            ClickAtCursor(vm, cursor);
            return;
        }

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

    private void ClickAtCursor(PlayerViewModel vm, GamepadCursor cursor)
    {
        var position = VideoStage.TransformToVisual(null).TransformPoint(new Point(cursor.X, cursor.Y));
        var hit = openFlyout is null
            ? VisualTreeHelper.FindElementsInHostCoordinates(position, VideoStage).FirstOrDefault()
            : VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Reverse()
                .Where(popup => popup != CursorPopup && popup.IsHitTestVisible && popup.Child is not null)
                .SelectMany(popup => VisualTreeHelper.FindElementsInHostCoordinates(position, popup.Child))
                .FirstOrDefault();

        vm.ReportActivity();
        cursor.KeepVisible();
        if (hit is null && openFlyout is not null)
        {
            openFlyout.Hide();
            return;
        }

        for (DependencyObject? element = hit; element is not null && element != VideoStage; element = VisualTreeHelper.GetParent(element))
        {
            switch (element)
            {
                case Button { IsEnabled: true, Flyout: { } flyout } button:
                    flyout.ShowAt(button);
                    return;
                case ButtonBase or MenuFlyoutItemBase when element is FrameworkElement target:
                    FocusDriver.Activate(target);
                    return;
                case Slider { IsEnabled: true } slider:
                    ClickSlider(vm, slider, position);
                    return;
            }
        }
    }

    private void ClickSlider(PlayerViewModel vm, Slider slider, Point position)
    {
        var point = slider.TransformToVisual(null).Inverse.TransformPoint(position);
        var vertical = slider.Orientation == Orientation.Vertical;
        var length = vertical ? slider.ActualHeight : slider.ActualWidth;
        if (length <= 0)
            return;

        var fraction = vertical ? 1 - point.Y / length : point.X / length;
        slider.Value = slider.Minimum + Math.Clamp(fraction, 0, 1) * (slider.Maximum - slider.Minimum);
        if (slider == Progress)
            vm.SeekTo(TimeSpan.FromSeconds(slider.Value));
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
        UpdateCursorView();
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

        var targets = SubtitlesView.HitAreas.Select(area => new CursorTarget(area.Word, ToStage(area.Area))).ToArray();
        var line = SubtitlesView.PrimaryOriginalBounds();
        cursor.SetTargets(targets, line is { } bounds ? ToStage(bounds) : null);
    }

    private void OnGamepadCursorChanged(object? sender, EventArgs e)
    {
        Point? cursorInRoot = gamepadCursor is { IsVisible: true } cursor
            ? VideoStage.TransformToVisual(PlayerRoot).TransformPoint(new Point(cursor.X, cursor.Y))
            : null;
        shiftLock.SetCursorInside(cursorInRoot is { } point && InSubtitleArea(point));
        if (gamepadCursor?.IsVisible == true || !pointerInRoot)
            UpdateTranslationPointing(cursorInRoot);
        UpdateCursorView();
        UpdateGamepadControlsHover();
        UpdateLookupHighlight();
    }

    private void OnControlsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        SubtitlesView.ControlsReserve = Controls.ActualHeight;
        UpdateGamepadControlsHover();
    }

    private void UpdateGamepadControlsHover()
    {
        if (viewModel is not { } vm)
            return;

        var overControls = false;
        if (gamepadCursor is { IsVisible: true } cursor && Controls.ActualWidth > 0 && Controls.ActualHeight > 0)
        {
            var inControls = VideoStage.TransformToVisual(Controls).TransformPoint(new Point(cursor.X, cursor.Y));
            var inRoot = VideoStage.TransformToVisual(PlayerRoot).TransformPoint(new Point(cursor.X, cursor.Y));
            // The low subtitles overlap the faded bar, so while it is hidden only the bottom edge band counts.
            overControls = ControlsRevealBands.CursorOverControls(controlsVisible, InSubtitleArea(inRoot),
                new Rect(0, 0, Controls.ActualWidth, Controls.ActualHeight).Contains(inControls), inRoot.Y, CurrentRevealBands());
        }

        vm.SetGamepadCursorOverControls(overControls);
    }

    private void OnPlayerFlyoutOpened(object? sender, object args) => UpdateCursorView();

    private void UpdateCursorView()
    {
        var inPopup = openFlyout?.IsOpen == true && gamepadCursor?.IsVisible == true;
        if (inPopup)
        {
            PopupCursorLayer.Width = VideoStage.ActualWidth;
            PopupCursorLayer.Height = VideoStage.ActualHeight;
        }
        CursorView.Update(inPopup ? null : gamepadCursor);
        PopupCursorView.Update(inPopup ? gamepadCursor : null);
        CursorPopup.IsOpen = inPopup;
    }

    private void UpdateLookupHighlight()
    {
        if (displayedCard is not null)
        {
            SubtitlesView.SetHighlight(displayedCard.Span, strong: true);
            return;
        }
        var pointed = gamepadCursor is { IsVisible: true } cursor
            ? cursor.PointedWord is { } word ? new WordSpan(word.CueIndex, word.WordIndex, word.WordIndex) : null
            : viewModel?.Lookup?.HoveredSpan;
        SubtitlesView.SetHighlight(pointed, strong: false);
    }
}
