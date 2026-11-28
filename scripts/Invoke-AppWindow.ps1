[CmdletBinding()]
param(
    [Parameter(Mandatory)] [ValidateSet('Activate', 'Screenshot', 'Resize', 'Click', 'Key', 'Type', 'MoveCursor', 'CursorState')]
    [string] $Action,
    [string] $Out,
    [int] $Width,
    [int] $Height,
    [int] $X,
    [int] $Y,
    [string] $Keys,
    [string] $Text,
    [string] $ProcessName = 'CineGloss'
)

$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class AppWindowInput
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public InputData Data; }

    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);

    public static Rect Bounds(IntPtr window)
    {
        Marshal.ThrowExceptionForHR(DwmGetWindowAttribute(window, 9, out Rect bounds, Marshal.SizeOf<Rect>()));
        return bounds;
    }

    public static bool IsTopmost(IntPtr window) => (GetWindowLongPtr(window, -20).ToInt64() & 8) != 0;

    public static void SetTopmost(IntPtr window, bool topmost)
    {
        if (!SetWindowPos(window, new IntPtr(topmost ? -1 : -2), 0, 0, 0, 0, 0x0013))
            throw new Win32Exception();
        Marshal.ThrowExceptionForHR(DwmFlush());
    }

    public static void Activate(IntPtr window)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            bool wasTopmost = IsTopmost(window);
            try
            {
                SetTopmost(window, true);
                Rect bounds = Bounds(window);
                SetCursorPos(bounds.Left + 220, bounds.Top + 20);
                mouse_event(2, 0, 0, 0, UIntPtr.Zero);
                mouse_event(4, 0, 0, 0, UIntPtr.Zero);
                System.Threading.Thread.Sleep(150);
            }
            finally
            {
                if (!wasTopmost) SetTopmost(window, false);
            }
            if (GetForegroundWindow() == window) return;
            System.Threading.Thread.Sleep(200);
        }
        throw new InvalidOperationException("Failed to activate the requested app window after 3 attempts.");
    }

    public static void Resize(IntPtr window, int width, int height)
    {
        Rect bounds = Bounds(window);
        if (!GetWindowRect(window, out Rect raw)) throw new Win32Exception();
        int extraWidth = raw.Right - raw.Left - (bounds.Right - bounds.Left);
        int extraHeight = raw.Bottom - raw.Top - (bounds.Bottom - bounds.Top);
        if (!SetWindowPos(window, IntPtr.Zero, 0, 0, width + extraWidth, height + extraHeight, 0x0006))
            throw new Win32Exception();
    }

    public static void Point(IntPtr window, int x, int y, bool click)
    {
        Rect bounds = Bounds(window);
        if (x < 0 || y < 0 || x >= bounds.Right - bounds.Left || y >= bounds.Bottom - bounds.Top)
            throw new ArgumentOutOfRangeException("x", "The point is outside the visible window.");
        if (!SetCursorPos(bounds.Left + x, bounds.Top + y)) throw new Win32Exception();
        if (click)
        {
            RequireFocus(window);
            Submit(new Input { Data = new InputData { Mouse = new MouseInput { Flags = 2 } } },
                   new Input { Data = new InputData { Mouse = new MouseInput { Flags = 4 } } });
        }
    }

    public static bool CursorShowing()
    {
        var info = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
        if (!GetCursorInfo(ref info)) throw new Win32Exception();
        return (info.Flags & 1) != 0;
    }

    public static void Key(IntPtr window, ushort key, bool control)
    {
        RequireFocus(window);
        uint flags = key >= 0x25 && key <= 0x28 ? 1u : 0;
        if (control) Submit(Keyboard(0x11, 0, 0), Keyboard(key, 0, flags), Keyboard(key, 0, flags | 2), Keyboard(0x11, 0, 2));
        else Submit(Keyboard(key, 0, flags), Keyboard(key, 0, flags | 2));
    }

    public static void Type(IntPtr window, string text)
    {
        RequireFocus(window);
        foreach (char character in text) Submit(Keyboard(0, character, 4), Keyboard(0, character, 6));
    }

    private static void RequireFocus(IntPtr window)
    {
        if (GetForegroundWindow() != window) throw new InvalidOperationException("The requested app is not the foreground window.");
    }

    private static Input Keyboard(ushort key, ushort scan, uint flags) => new Input
    {
        Type = 1,
        Data = new InputData { Keyboard = new KeyboardInput { Key = key, Scan = scan, Flags = flags } }
    };

    private static void Submit(params Input[] inputs)
    {
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) != inputs.Length)
            throw new Win32Exception();
    }
}
'@

[void] [AppWindowInput]::SetProcessDpiAwarenessContext([IntPtr]::new(-4))
$process = Get-Process -Name $ProcessName | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
if (-not $process) { throw "No visible window for $ProcessName" }
$window = $process.MainWindowHandle
[void] [AppWindowInput]::SetForegroundWindow($window)

switch ($Action) {
    'Activate' { [AppWindowInput]::Activate($window) }
    'Screenshot' {
        $repo = Split-Path -Parent $PSScriptRoot
        $tmp = [IO.Path]::GetFullPath((Join-Path $repo 'tmp')) + [IO.Path]::DirectorySeparatorChar
        $dest = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
        if (-not $dest.StartsWith($tmp, [StringComparison]::OrdinalIgnoreCase)) { throw 'Screenshot must be under the repository tmp directory.' }
        $bounds = [AppWindowInput]::Bounds($window)
        $w = $bounds.Right - $bounds.Left
        $h = $bounds.Bottom - $bounds.Top
        [void] [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        Add-Type -AssemblyName System.Drawing
        $bitmap = [Drawing.Bitmap]::new($w, $h, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            $wasTopmost = [AppWindowInput]::IsTopmost($window)
            try {
                [AppWindowInput]::SetTopmost($window, $true)
                $graphics.CopyFromScreen($bounds.Left, $bounds.Top, 0, 0, $bitmap.Size)
            } finally {
                $graphics.Dispose()
                if (-not $wasTopmost) { [AppWindowInput]::SetTopmost($window, $false) }
            }
            $bitmap.Save($dest, [Drawing.Imaging.ImageFormat]::Png)
            $pixels = $bitmap.LockBits([Drawing.Rectangle]::new(0, 0, $w, $h), [Drawing.Imaging.ImageLockMode]::ReadOnly, $bitmap.PixelFormat)
            try {
                $row = [byte[]]::new($w * 4)
                $sum = 0.0
                $squares = 0.0
                for ($y0 = 0; $y0 -lt $h; $y0 += 4) {
                    [Runtime.InteropServices.Marshal]::Copy([IntPtr]::Add($pixels.Scan0, $y0 * $pixels.Stride), $row, 0, $row.Length)
                    for ($x0 = 0; $x0 -lt $w; $x0 += 4) {
                        $i = $x0 * 4
                        $gray = 0.114 * $row[$i] + 0.587 * $row[$i + 1] + 0.299 * $row[$i + 2]
                        $sum += $gray
                        $squares += $gray * $gray
                    }
                }
                $count = [Math]::Ceiling($w / 4.0) * [Math]::Ceiling($h / 4.0)
                $mean = $sum / $count
                $stddev = [Math]::Sqrt([Math]::Max(0, $squares / $count - $mean * $mean))
                'width={0} height={1} mean={2:F2} stddev={3:F2}' -f $w, $h, $mean, $stddev
            } finally { $bitmap.UnlockBits($pixels) }
        } finally { $bitmap.Dispose() }
    }
    'Resize' {
        if ($Width -le 0 -or $Height -le 0) { throw 'Width and height must be positive.' }
        [AppWindowInput]::Resize($window, $Width, $Height)
    }
    'Click' { [AppWindowInput]::Point($window, $X, $Y, $true) }
    'MoveCursor' { [AppWindowInput]::Point($window, $X, $Y, $false) }
    'CursorState' { 'showing={0}' -f [AppWindowInput]::CursorShowing() }
    'Type' { [AppWindowInput]::Type($window, $Text) }
    'Key' {
        $control = $Keys.StartsWith('Ctrl+', [StringComparison]::OrdinalIgnoreCase)
        $key = if ($control) { $Keys.Substring(5) } else { $Keys }
        $codes = @{ Escape = 0x1B; Space = 0x20; Left = 0x25; Up = 0x26; Right = 0x27; Down = 0x28; Enter = 0x0D; Tab = 0x09; F4 = 0x73 }
        if ($codes.ContainsKey($key)) { $code = $codes[$key] }
        elseif ($key -match '^[A-Za-z0-9]$') { $code = [int] [char] $key.ToUpperInvariant() }
        else { throw "Unsupported key: $key" }
        [AppWindowInput]::Key($window, $code, $control)
    }
}
