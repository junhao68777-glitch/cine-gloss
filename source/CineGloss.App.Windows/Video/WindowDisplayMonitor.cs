using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CineGloss.Core.Playback;
using Microsoft.Graphics.Display;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.Graphics.Gdi;

namespace CineGloss.App.Windows.Video;

/// <summary>The screen the window is on (<see cref="ConnectedDisplay.Id"/>, null when unknown) and its Windows HDR state.</summary>
internal sealed record WindowDisplay(string? Id, DisplayHdrState Hdr);

/// <summary>Tracks the screen under the window's center and reports when it, or its HDR state, changes.</summary>
internal sealed class WindowDisplayMonitor : IDisposable
{
    private static readonly DisplayHdrState Sdr = new(false, 0);
    private readonly AppWindow window;
    private readonly DispatcherQueue queue;
    private readonly HWND hwnd;
    private readonly DisplayInformation display;
    private GCHandle self;
    private HMONITOR monitor;
    private bool disposed;

    public unsafe WindowDisplayMonitor(Window window)
    {
        this.window = window.AppWindow;
        queue = window.DispatcherQueue;
        hwnd = new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window));
        monitor = LocateMonitor();
        Current = Read(monitor);
        display = DisplayInformation.CreateForWindowId(this.window.Id);
        self = GCHandle.Alloc(this);
        if (!PInvoke.SetWindowSubclass(hwnd, &WindowProc, 1, (nuint)GCHandle.ToIntPtr(self)))
        {
            self.Free();
            display.Dispose();
            throw new InvalidOperationException("Could not register display change notifications.");
        }
        display.AdvancedColorInfoChanged += OnAdvancedColorInfoChanged;
        this.window.Changed += OnWindowChanged;
    }

    public WindowDisplay Current { get; private set; }
    public event Action<WindowDisplay>? Changed;

    private HMONITOR LocateMonitor()
    {
        var position = window.Position;
        var size = window.Size;
        return PInvoke.MonitorFromPoint(new Point(position.X + size.Width / 2, position.Y + size.Height / 2),
            MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
    }

    private void OnWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPositionChange || args.DidSizeChange)
            Refresh(onlyIfMonitorChanged: true);
    }

    private void OnAdvancedColorInfoChanged(DisplayInformation sender, object args) => QueueRefresh();
    private void QueueRefresh() => queue.TryEnqueue(() => Refresh(onlyIfMonitorChanged: false));

    private void Refresh(bool onlyIfMonitorChanged)
    {
        if (disposed)
            return;
        var nextMonitor = LocateMonitor();
        if (onlyIfMonitorChanged && nextMonitor == monitor)
            return;
        monitor = nextMonitor;
        var state = Read(monitor);
        if (state == Current)
            return;
        Current = state;
        Changed?.Invoke(state);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WindowProc(HWND hWnd, uint message, WPARAM wParam, LPARAM lParam, nuint id, nuint data)
    {
        if (message == PInvoke.WM_DISPLAYCHANGE && GCHandle.FromIntPtr((nint)data).Target is WindowDisplayMonitor monitor)
            monitor.QueueRefresh();
        return PInvoke.DefSubclassProc(hWnd, message, wParam, lParam);
    }

    private static WindowDisplay Read(HMONITOR monitor) => new(WindowsDisplayCatalog.Find(monitor)?.Id, ReadHdr(monitor));

    private static unsafe DisplayHdrState ReadHdr(HMONITOR monitor)
    {
        var factoryId = typeof(IDXGIFactory1).GUID;
        IDXGIFactory1* factory;
        if (PInvoke.CreateDXGIFactory1(&factoryId, (void**)&factory).Failed)
            return Sdr;

        try
        {
            IDXGIAdapter1* adapter;
            for (uint index = 0; factory->EnumAdapters1(index, &adapter).Succeeded; index++)
            {
                try
                {
                    if (ReadAdapter(adapter, monitor) is { } state)
                        return state;
                }
                finally { Marshal.Release((nint)adapter); }
            }
            return Sdr;
        }
        finally { Marshal.Release((nint)factory); }
    }

    private static unsafe DisplayHdrState? ReadAdapter(IDXGIAdapter1* adapter, HMONITOR monitor)
    {
        IDXGIOutput* output;
        for (uint index = 0; adapter->EnumOutputs(index, &output).Succeeded; index++)
        {
            try
            {
                var desc = output->GetDesc();
                if (desc.Monitor != monitor)
                    continue;
                var outputId = typeof(IDXGIOutput6).GUID;
                if (Marshal.QueryInterface((nint)output, in outputId, out var native) < 0)
                    return Sdr;
                try
                {
                    var desc1 = ((IDXGIOutput6*)native)->GetDesc1();
                    return new DisplayHdrState(desc1.ColorSpace == DXGI_COLOR_SPACE_TYPE.DXGI_COLOR_SPACE_RGB_FULL_G2084_NONE_P2020,
                        desc1.MaxLuminance);
                }
                finally { Marshal.Release(native); }
            }
            catch (COMException)
            {
                // The output can disappear while Windows is changing the display configuration.
            }
            finally { Marshal.Release((nint)output); }
        }
        return null;
    }

    public unsafe void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        window.Changed -= OnWindowChanged;
        display.AdvancedColorInfoChanged -= OnAdvancedColorInfoChanged;
        PInvoke.RemoveWindowSubclass(hwnd, &WindowProc, 1);
        self.Free();
        display.Dispose();
    }
}
