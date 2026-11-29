[CmdletBinding()]
param(
    [string] $OutDir = "$PSScriptRoot/../source/CineGloss.App.Windows/Assets",
    [string] $PreviewDir
)

# Draws the CineGloss app icon (magnifier with a play button, on a dark tile) at every
# size Windows asks for, and writes AppIcon.ico plus AppIcon.png for the in-app title bar.
# Geometry is defined on a 64x64 grid; small sizes get thicker strokes so they stay legible.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$tile = [System.Drawing.ColorTranslator]::FromHtml('#111113')
$edge = [System.Drawing.ColorTranslator]::FromHtml('#3A3A42')
$accent = [System.Drawing.ColorTranslator]::FromHtml('#4C7DFF')
$white = [System.Drawing.Color]::White

function New-RoundedRect([single] $x, [single] $y, [single] $w, [single] $h, [single] $r) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function New-IconBitmap([int] $size) {
    $weight = if ($size -le 16) { 1.35 } elseif ($size -le 24) { 1.2 } elseif ($size -le 32) { 1.1 } else { 1.0 }
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        $g.ScaleTransform($size / 64.0, $size / 64.0)

        $bg = New-RoundedRect 0 0 64 64 14
        $g.FillPath([System.Drawing.SolidBrush]::new($tile), $bg)
        if ($size -ge 48) {
            $border = New-RoundedRect 0.75 0.75 62.5 62.5 13.25
            $g.DrawPath([System.Drawing.Pen]::new($edge, 1.5), $border)
        }

        $ring = [System.Drawing.Pen]::new($white, 5 * $weight)
        $g.DrawEllipse($ring, 14, 14, 28, 28)
        $handle = [System.Drawing.Pen]::new($white, 7 * $weight)
        $handle.StartCap = $handle.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($handle, 39, 39, 50, 50)

        $play = [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(24.5, 21.5),
            [System.Drawing.PointF]::new(34.5, 28),
            [System.Drawing.PointF]::new(24.5, 34.5))
        $g.FillPolygon([System.Drawing.SolidBrush]::new($accent), $play)
        $round = [System.Drawing.Pen]::new($accent, 2 * $weight)
        $round.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $g.DrawPolygon($round, $play)
    } finally {
        $g.Dispose()
    }
    $bmp
}

function Get-PngBytes([System.Drawing.Bitmap] $bmp) {
    $stream = [System.IO.MemoryStream]::new()
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $stream.ToArray()
}

# Classic DIB frame (BITMAPINFOHEADER + bottom-up BGRA + AND mask) for sizes below 256,
# which every icon consumer understands; 256 is stored as PNG.
function Get-DibBytes([System.Drawing.Bitmap] $bmp) {
    $size = $bmp.Width
    $stream = [System.IO.MemoryStream]::new()
    $w = [System.IO.BinaryWriter]::new($stream)
    $w.Write([int] 40); $w.Write([int] $size); $w.Write([int] ($size * 2))
    $w.Write([int16] 1); $w.Write([int16] 32); $w.Write([int] 0)
    $maskStride = [int] ([Math]::Ceiling($size / 32.0) * 4)
    $w.Write([int] ($size * $size * 4 + $maskStride * $size))
    $w.Write([int] 0); $w.Write([int] 0); $w.Write([int] 0); $w.Write([int] 0)
    for ($y = $size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $size; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $w.Write([byte] $c.B); $w.Write([byte] $c.G); $w.Write([byte] $c.R); $w.Write([byte] $c.A)
        }
    }
    $w.Write([byte[]]::new($maskStride * $size))
    $w.Flush()
    $stream.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
if ($PreviewDir) { New-Item -ItemType Directory -Force -Path $PreviewDir | Out-Null }

$frames = foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    try {
        if ($PreviewDir) { $bmp.Save((Join-Path $PreviewDir "AppIcon-$size.png"), [System.Drawing.Imaging.ImageFormat]::Png) }
        if ($size -eq 48) { [System.IO.File]::WriteAllBytes((Join-Path $OutDir 'AppIcon.png'), (Get-PngBytes $bmp)) }
        $bytes = [byte[]] $(if ($size -ge 256) { Get-PngBytes $bmp } else { Get-DibBytes $bmp })
        [pscustomobject]@{ Size = $size; Bytes = $bytes }
    } finally {
        $bmp.Dispose()
    }
}

$ico = [System.IO.MemoryStream]::new()
$w = [System.IO.BinaryWriter]::new($ico)
$w.Write([int16] 0); $w.Write([int16] 1); $w.Write([int16] $frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dim = if ($f.Size -ge 256) { 0 } else { $f.Size }
    $w.Write([byte] $dim); $w.Write([byte] $dim); $w.Write([byte] 0); $w.Write([byte] 0)
    $w.Write([int16] 1); $w.Write([int16] 32); $w.Write([int] $f.Bytes.Length); $w.Write([int] $offset)
    $offset += $f.Bytes.Length
}
foreach ($f in $frames) { $w.Write($f.Bytes) }
$w.Flush()
$icoPath = Join-Path $OutDir 'AppIcon.ico'
[System.IO.File]::WriteAllBytes($icoPath, $ico.ToArray())
Write-Output "AppIcon.ico ($($ico.Length) bytes, sizes $($sizes -join ', '))"
