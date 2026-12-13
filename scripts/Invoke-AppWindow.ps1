[CmdletBinding()]
param(
    [Parameter(Mandatory)] [ValidateSet('Screenshot', 'Resize', 'SendToBack', 'Click', 'MoveCursor', 'Leave', 'Key', 'Type', 'State', 'CursorState')]
    [string] $Action,
    [string] $Out,
    [int] $Width,
    [int] $Height,
    [int] $X,
    [int] $Y,
    [string] $Keys,
    [string] $Text,
    # The app's process id, as printed by scripts/Start-App.ps1. Required when several CineGloss windows are open.
    [int] $ProcessId
)

# Drives a running CineGloss window in the background: nothing here moves the real mouse, sends real key
# presses, raises the window or takes the foreground, so the user can keep working while tests run.
# SendToBack puts the window behind all others (Start-App.ps1 -TestInput does this at launch).
# Screenshot captures the window itself (scripts/Capture-Window.cs). Click, MoveCursor, Leave, Key, Type and
# State go through the app's test input pipe, which needs the app started with scripts/Start-App.ps1 -TestInput.
# X and Y are pixels from the window's top-left corner, as in a screenshot.

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class AppWindowNative
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);

    private const uint NoSize = 0x0001, NoMove = 0x0002, NoZOrder = 0x0004, NoActivate = 0x0010;
    private static readonly IntPtr Bottom = new IntPtr(1);

    // Sets the visible window size in physical pixels without moving, raising or activating the window.
    public static void Resize(IntPtr window, int width, int height)
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Rect bounds;
        Marshal.ThrowExceptionForHR(DwmGetWindowAttribute(window, 9, out bounds, Marshal.SizeOf<Rect>()));
        Rect raw;
        if (!GetWindowRect(window, out raw)) throw new Win32Exception();
        int extraWidth = raw.Right - raw.Left - (bounds.Right - bounds.Left);
        int extraHeight = raw.Bottom - raw.Top - (bounds.Bottom - bounds.Top);
        if (!SetWindowPos(window, IntPtr.Zero, 0, 0, width + extraWidth, height + extraHeight, NoMove | NoZOrder | NoActivate))
            throw new Win32Exception();
    }

    // Puts the window behind all other windows without activating it; a minimized window is restored there first,
    // because a minimized window has no picture to capture.
    public static void SendToBack(IntPtr window)
    {
        if (IsIconic(window))
            ShowWindow(window, 4); // SW_SHOWNOACTIVATE
        if (!SetWindowPos(window, Bottom, 0, 0, 0, 0, NoSize | NoMove | NoActivate))
            throw new Win32Exception();
    }
}
'@

function Get-App {
    if ($ProcessId) { return Get-Process -Id $ProcessId }
    $apps = @(Get-Process -Name CineGloss -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0)
    if ($apps.Count -eq 0) { throw 'No visible CineGloss window.' }
    if ($apps.Count -gt 1) { throw "Several CineGloss windows are open (process ids $($apps.Id -join ', ')); pass -ProcessId (scripts/Start-App.ps1 prints it)." }
    $apps[0]
}

function Get-AppWindow {
    $window = (Get-App).MainWindowHandle
    if ($window -eq 0) { throw 'The CineGloss process has no visible window.' }
    $window
}

function Send-TestInput([string] $Line) {
    $pipeName = 'CineGloss.TestInput.{0}' -f (Get-App).Id
    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $pipeName, [IO.Pipes.PipeDirection]::InOut)
    try {
        try { $pipe.Connect(3000) }
        catch { throw "Test input pipe $pipeName not found. Start the app with scripts/Start-App.ps1 -TestInput (CINEGLOSS_TEST_INPUT=1)." }
        $utf8 = [Text.UTF8Encoding]::new($false)
        $writer = [IO.StreamWriter]::new($pipe, $utf8, 1024, $true)
        $writer.AutoFlush = $true
        $reader = [IO.StreamReader]::new($pipe, $utf8, $false, 1024, $true)
        $writer.WriteLine($Line)
        $reply = $reader.ReadLine()
        if ($null -eq $reply) { throw 'The app closed the test input pipe without replying.' }
        if ($reply.StartsWith('error')) { throw "Test input failed: $reply" }
        $reply
    }
    finally { $pipe.Dispose() }
}

switch ($Action) {
    'Screenshot' {
        $tmp = [IO.Path]::GetFullPath((Join-Path $repo 'tmp')) + [IO.Path]::DirectorySeparatorChar
        $dest = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
        if (-not $dest.StartsWith($tmp, [StringComparison]::OrdinalIgnoreCase)) { throw 'Screenshot must be under the repository tmp directory.' }
        $window = Get-AppWindow
        if ([AppWindowNative]::IsIconic($window)) {
            [AppWindowNative]::SendToBack($window)
            Start-Sleep -Milliseconds 500
        }
        $artifacts = Join-Path $repo 'tmp/tools/capture-window'
        $result = & dotnet run --file (Join-Path $PSScriptRoot 'Capture-Window.cs') --artifacts-path $artifacts -- $window.ToInt64() $dest
        if ($LASTEXITCODE -ne 0) { throw "Window capture failed (exit code $LASTEXITCODE): $result" }
        $result | Select-Object -Last 1
    }
    'Resize' {
        if ($Width -le 0 -or $Height -le 0) { throw 'Width and height must be positive.' }
        [AppWindowNative]::Resize((Get-AppWindow), $Width, $Height)
    }
    'SendToBack' { [AppWindowNative]::SendToBack((Get-AppWindow)) }
    'Click' { Send-TestInput ('click {0} {1}' -f $X, $Y) }
    'MoveCursor' { Send-TestInput ('move {0} {1}' -f $X, $Y) }
    'Leave' { Send-TestInput 'leave' }
    'Key' {
        if (-not $Keys) { throw 'Keys is required, for example Space, Escape, Left, Enter, Tab, F4, O or Ctrl+O.' }
        Send-TestInput "key $Keys"
    }
    'Type' { Send-TestInput "type $Text" }
    'State' { Send-TestInput 'state' }
    'CursorState' {
        # Reads whether the system pointer is showing; it only reads and moves nothing.
        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class SystemCursor
{
    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public int X, Y; }
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetCursorInfo(ref CursorInfo info);

    public static bool Showing()
    {
        var info = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
        if (!GetCursorInfo(ref info)) throw new Win32Exception();
        return (info.Flags & 1) != 0;
    }
}
'@
        'showing={0}' -f [SystemCursor]::Showing()
    }
}
