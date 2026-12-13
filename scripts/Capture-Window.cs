#:property TargetFramework=net10.0-windows10.0.22621.0
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

// 用 Windows.Graphics.Capture 截取一个窗口的画面：窗口被遮住、不在前台也能截到，
// 不置顶、不抢焦点、不画鼠标指针；SwapChainPanel 里 libmpv 画的视频也在画面里。
// 由 scripts/Invoke-AppWindow.ps1 -Action Screenshot 调用。
// 用法：dotnet run scripts/Capture-Window.cs -- <窗口句柄（十进制）> <输出 PNG 路径>
// 输出一行：width=… height=… mean=… stddev=…（灰度均值和标准差，每 4 个像素取一个）。

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT;

if (args.Length != 2 || !long.TryParse(args[0], out var handle))
{
    Console.Error.WriteLine("usage: Capture-Window.cs <hwnd> <out.png>");
    return 2;
}
var output = Path.GetFullPath(args[1]);

var item = Interop.CreateItemForWindow(new IntPtr(handle));
using var device = Interop.CreateDevice();
using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
using var session = pool.CreateCaptureSession(item);
session.IsCursorCaptureEnabled = false;
try
{
    session.IsBorderRequired = false;
}
catch (Exception)
{
    // Windows 10 always draws the yellow capture border; the picture is still usable.
}

var arrived = new TaskCompletionSource<Direct3D11CaptureFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
pool.FrameArrived += (sender, _) =>
{
    var next = sender.TryGetNextFrame();
    if (next is not null && !arrived.TrySetResult(next))
        next.Dispose();
};
session.StartCapture();
using var frame = await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));

using var captured = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Premultiplied);
var width = Math.Min(captured.PixelWidth, frame.ContentSize.Width);
var height = Math.Min(captured.PixelHeight, frame.ContentSize.Height);
var stride = captured.PixelWidth * 4;
var pixels = new byte[stride * captured.PixelHeight];
captured.CopyToBuffer(pixels.AsBuffer());

// The pool texture keeps the size the window had when capture began; keep only the content and make it opaque.
var cropped = new byte[width * height * 4];
for (var y = 0; y < height; y++)
    System.Buffer.BlockCopy(pixels, y * stride, cropped, y * width * 4, width * 4);
for (var i = 3; i < cropped.Length; i += 4)
    cropped[i] = 255;

Directory.CreateDirectory(Path.GetDirectoryName(output)!);
using (var memory = new InMemoryRandomAccessStream())
{
    var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, memory);
    encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)width, (uint)height, 96, 96, cropped);
    await encoder.FlushAsync();
    memory.Seek(0);
    await using var file = File.Create(output);
    await memory.AsStreamForRead().CopyToAsync(file);
}

double sum = 0, squares = 0;
long count = 0;
for (var y = 0; y < height; y += 4)
{
    for (var x = 0; x < width; x += 4)
    {
        var i = (y * width + x) * 4;
        var gray = 0.114 * cropped[i] + 0.587 * cropped[i + 1] + 0.299 * cropped[i + 2];
        sum += gray;
        squares += gray * gray;
        count++;
    }
}
var mean = sum / count;
var stddev = Math.Sqrt(Math.Max(0, squares / count - mean * mean));
Console.WriteLine(FormattableString.Invariant($"width={width} height={height} mean={mean:F2} stddev={stddev:F2}"));
return 0;

static class Interop
{
    private static readonly Guid GraphicsCaptureItemId = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid DxgiDeviceId = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");

    public static GraphicsCaptureItem CreateItemForWindow(IntPtr window)
    {
        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        var id = GraphicsCaptureItemId;
        var pointer = interop.CreateForWindow(window, ref id);
        try
        {
            return GraphicsCaptureItem.FromAbi(pointer);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    public static IDirect3DDevice CreateDevice()
    {
        const int HardwareDriver = 1;
        const uint BgraSupport = 0x20;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, HardwareDriver, IntPtr.Zero, BgraSupport,
            IntPtr.Zero, 0, 7, out var d3dDevice, out _, out var context));
        try
        {
            var id = DxgiDeviceId;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3dDevice, in id, out var dxgiDevice));
            try
            {
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out var inspectable));
                try
                {
                    return MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
                }
                finally
                {
                    Marshal.Release(inspectable);
                }
            }
            finally
            {
                Marshal.Release(dxgiDevice);
            }
        }
        finally
        {
            Marshal.Release(context);
            Marshal.Release(d3dDevice);
        }
    }

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags,
        IntPtr featureLevels, uint featureLevelCount, uint sdkVersion, out IntPtr device, out int featureLevel, out IntPtr context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow([In] IntPtr window, [In] ref Guid iid);
        IntPtr CreateForMonitor([In] IntPtr monitor, [In] ref Guid iid);
    }
}
