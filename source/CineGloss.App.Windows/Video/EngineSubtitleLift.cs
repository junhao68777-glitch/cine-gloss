using System.Globalization;
using CineGloss.Infrastructure.Mpv;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows.Video;

/// <summary>
/// Keeps subtitles that mpv renders itself (original ASS style) above the control bar while it is shown,
/// mirroring how the app's own subtitle overlay moves up.
/// </summary>
internal sealed class EngineSubtitleLift
{
    private readonly FrameworkElement view;
    private readonly FrameworkElement controls;
    private readonly IMpvVideoOutput output;
    private readonly DispatcherQueue queue;
    private bool controlsVisible;
    private double applied = MpvSubtitlePosition.Default;
    private bool detached;

    public EngineSubtitleLift(FrameworkElement view, FrameworkElement controls, IMpvVideoOutput output,
        DispatcherQueue queue, bool controlsVisible)
    {
        this.view = view;
        this.controls = controls;
        this.output = output;
        this.queue = queue;
        this.controlsVisible = controlsVisible;
        output.VideoReconfigured += OnVideoReconfigured;
        view.SizeChanged += OnSizeChanged;
        controls.SizeChanged += OnSizeChanged;
    }

    public void SetControlsVisible(bool visible)
    {
        controlsVisible = visible;
        Update();
    }

    public void Detach()
    {
        detached = true;
        output.VideoReconfigured -= OnVideoReconfigured;
        view.SizeChanged -= OnSizeChanged;
        controls.SizeChanged -= OnSizeChanged;
    }

    private void OnVideoReconfigured(object? sender, EventArgs args) => queue.TryEnqueue(Update);
    private void OnSizeChanged(object sender, SizeChangedEventArgs args) => Update();

    private void Update()
    {
        if (detached)
            return;
        try
        {
            var subPos = controlsVisible
                ? MpvSubtitlePosition.AboveOverlay(view.ActualWidth, view.ActualHeight, controls.ActualHeight,
                    ReadInt("video-params/dw"), ReadInt("video-params/dh"))
                : MpvSubtitlePosition.Default;
            if (subPos == applied)
                return;
            output.SetSubtitlePosition(subPos);
            applied = subPos;
        }
        catch (Exception error) when (error is ObjectDisposedException or InvalidOperationException or MpvException)
        {
            // The engine is closing; the next engine starts at the default position.
        }
    }

    private int ReadInt(string name) =>
        int.TryParse(output.GetPropertyString(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
}
