using CineGloss.Infrastructure.Mpv;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Video;

internal sealed class SwapChainBinder
{
    private readonly SwapChainPanel panel;
    private readonly IMpvVideoOutput output;
    private readonly DispatcherQueue queue;
    private nint attached;
    private bool detached;

    public SwapChainBinder(SwapChainPanel panel, IMpvVideoOutput output, DispatcherQueue queue)
    {
        this.panel = panel;
        this.output = output;
        this.queue = queue;
        output.VideoReconfigured += OnVideoReconfigured;
        panel.SizeChanged += OnSizeChanged;
        panel.CompositionScaleChanged += OnCompositionScaleChanged;
    }

    private void OnVideoReconfigured(object? sender, EventArgs args) => queue.TryEnqueue(Attach);

    private void Attach()
    {
        if (detached)
            return;

        var pointer = (nint)output.GetSwapChainHandle();
        if (pointer == 0 || pointer == attached)
            return;

        NativeSwapChainPanel.SetSwapChain(panel, pointer);
        attached = pointer;
        ApplyScale(pointer);
    }

    internal static (int Width, int Height) PixelSize(SwapChainPanel panel) =>
        (Math.Max(1, (int)Math.Round(panel.ActualWidth * panel.CompositionScaleX)),
         Math.Max(1, (int)Math.Round(panel.ActualHeight * panel.CompositionScaleY)));

    private void OnSizeChanged(object sender, Microsoft.UI.Xaml.SizeChangedEventArgs args) => Resize();
    private void OnCompositionScaleChanged(SwapChainPanel sender, object args) => Resize();

    private void Resize()
    {
        if (detached)
            return;

        var (width, height) = PixelSize(panel);
        output.SetCompositionSize(width, height);
        var pointer = (nint)output.GetSwapChainHandle();
        if (pointer != 0)
            ApplyScale(pointer);
    }

    private void ApplyScale(nint pointer) =>
        NativeSwapChainPanel.SetInverseScale(pointer, panel.CompositionScaleX, panel.CompositionScaleY);

    public void Detach()
    {
        if (detached)
            return;
        detached = true;
        output.VideoReconfigured -= OnVideoReconfigured;
        panel.SizeChanged -= OnSizeChanged;
        panel.CompositionScaleChanged -= OnCompositionScaleChanged;
        if (attached != 0)
            NativeSwapChainPanel.SetSwapChain(panel, 0);
    }
}
