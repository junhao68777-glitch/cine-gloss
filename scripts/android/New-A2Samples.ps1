[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $OutDir,
    [string] $DepsDir = $env:CINEGLOSS_DEPS_DIR
)

$ErrorActionPreference = 'Stop'
$tmp = [IO.Path]::GetFullPath('E:\watch\tmp') + [IO.Path]::DirectorySeparatorChar
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir).TrimEnd('\', '/')
if (-not $destination.StartsWith($tmp, [StringComparison]::OrdinalIgnoreCase)) {
    throw "OutDir must be a subdirectory of $tmp."
}
if (-not $DepsDir) { $DepsDir = Join-Path $tmp 'deps' }
$lock = Get-Content -Raw (Join-Path $PSScriptRoot '../deps.lock.json') | ConvertFrom-Json

function Find-Tool([string] $Name, [string] $Package) {
    $dependency = $lock.deps | Where-Object name -EQ $Package
    $exe = [IO.Path]::Combine($DepsDir, $Package, 'extracted', $dependency.bin, "$Name.exe")
    if (Test-Path -LiteralPath $exe -PathType Leaf) { return (Get-Item -LiteralPath $exe).FullName }
    throw "Missing $exe; run scripts/Get-Deps.ps1 -Purpose devtool."
}

$ffmpeg = Find-Tool 'ffmpeg' 'ffmpeg'
$ffprobe = Find-Tool 'ffprobe' 'ffmpeg'
$mkvmerge = Find-Tool 'mkvmerge' 'mkvtoolnix'

function Invoke-Tool([string] $Executable, [string[]] $Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable exited with code $LASTEXITCODE." }
}

function Format-SrtTime([double] $Seconds) {
    $ts = [TimeSpan]::FromSeconds($Seconds)
    return $ts.ToString('hh\:mm\:ss\,fff')
}

function Get-SamplePath([string] $Title, [string] $Extension) {
    $directory = Join-Path $destination $Title
    $path = Join-Path $directory "$Title.$Extension"
    for ($entry = $path; $entry.StartsWith($tmp, [StringComparison]::OrdinalIgnoreCase); $entry = Split-Path -Parent $entry) {
        if ((Test-Path -LiteralPath $entry) -and ((Get-Item -LiteralPath $entry -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Sample path must not traverse a reparse point: $entry"
        }
    }
    [void] [IO.Directory]::CreateDirectory($directory)
    return $path
}

function Write-Utf8([string] $Path, [string] $Text) {
    [IO.File]::WriteAllText($Path, $Text, [Text.UTF8Encoding]::new($false))
}

$work = Join-Path $tmp ("a2-samples-" + [Guid]::NewGuid().ToString('N'))
[void] [IO.Directory]::CreateDirectory($work)

try {
    # --- Build Loopcue SRT/Forced/Zh ---
    $enLines = [System.Text.StringBuilder]::new()
    $zhLines = [System.Text.StringBuilder]::new()
    $idx = 1
    for ($i = 0; $i -lt 40; $i++) {
        $s = $i * 3.0
        $e = ($i + 1) * 3.0
        [void]$enLines.AppendLine("$idx")
        [void]$enLines.AppendLine("$(Format-SrtTime $s) --> $(Format-SrtTime $e)")
        [void]$enLines.AppendLine("Loop cue number $idx back to back.")
        [void]$enLines.AppendLine()
        [void]$zhLines.AppendLine("$idx")
        [void]$zhLines.AppendLine("$(Format-SrtTime $s) --> $(Format-SrtTime $e)")
        [void]$zhLines.AppendLine("第 $idx 句测试字幕。")
        [void]$zhLines.AppendLine()
        $idx++
    }
    for ($j = 0; $j -lt 15; $j++) {
        $s = 120.0 + $j * 4.0
        $e = if ($j -eq 14) { 180.0 } else { $s + 3.0 }
        [void]$enLines.AppendLine("$idx")
        [void]$enLines.AppendLine("$(Format-SrtTime $s) --> $(Format-SrtTime $e)")
        [void]$enLines.AppendLine("Spaced cue number $idx with a gap.")
        [void]$enLines.AppendLine()
        [void]$zhLines.AppendLine("$idx")
        [void]$zhLines.AppendLine("$(Format-SrtTime $s) --> $(Format-SrtTime $e)")
        [void]$zhLines.AppendLine("间隔第 $idx 句测试字幕。")
        [void]$zhLines.AppendLine()
        $idx++
    }
    $loopEnSrt = Join-Path $work 'loop-en.srt'
    $loopZhSrt = Join-Path $work 'loop-zh.srt'
    $loopForcedSrt = Join-Path $work 'loop-forced.srt'
    Write-Utf8 $loopEnSrt $enLines.ToString()
    Write-Utf8 $loopZhSrt $zhLines.ToString()
    Write-Utf8 $loopForcedSrt @"
1
00:00:05,000 --> 00:00:08,000
FORCED SIGN ONE

2
00:01:05,000 --> 00:01:08,000
FORCED SIGN TWO
"@

    # --- Loopcue Sample (2026).mkv ---
    $loopPath = Get-SamplePath 'Loopcue Sample (2026)' 'mkv'
    $loopRaw = Join-Path $work 'loop-raw.mkv'
    $loopStage = Join-Path (Split-Path -Parent $loopPath) "$([IO.Path]::GetRandomFileName()).mkv"
    $freqExpr = '220+110*mod(floor(t/3)\,6)'
    Invoke-Tool $ffmpeg @(
        '-nostdin', '-y', '-v', 'error',
        '-f', 'lavfi', '-i', 'testsrc2=size=1920x1080:rate=24:duration=180',
        '-f', 'lavfi', '-i', "aevalsrc=0.1*sin(2*PI*($freqExpr)*t):s=48000:d=180:c=stereo",
        '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-preset', 'ultrafast', '-g', '24', '-keyint_min', '24', '-sc_threshold', '0',
        '-c:a', 'aac', '-b:a', '128k',
        '-t', '180', $loopRaw
    )
    Invoke-Tool $mkvmerge @(
        '-o', $loopStage,
        '--language', '0:eng', '--language', '1:eng', $loopRaw,
        '--language', '0:eng', '--track-name', '0:English', '--default-track-flag', '0:yes', $loopEnSrt,
        '--language', '0:eng', '--track-name', '0:Forced', '--forced-display-flag', '0:yes', '--default-track-flag', '0:no', $loopForcedSrt,
        '--language', '0:zho', '--track-name', '0:简体中文', '--default-track-flag', '0:no', $loopZhSrt
    )
    [IO.File]::Move($loopStage, $loopPath, $true)
    Write-Output "Loopcue ready: $loopPath"

    # --- Offsetcue Sample (2026).mkv ---
    $offsetPath = Get-SamplePath 'Offsetcue Sample (2026)' 'mkv'
    $offsetStage = Join-Path (Split-Path -Parent $offsetPath) "$([IO.Path]::GetRandomFileName()).mkv"
    Invoke-Tool $ffmpeg @(
        '-nostdin', '-y', '-v', 'error',
        '-i', $loopPath,
        '-map', '0', '-c', 'copy',
        '-output_ts_offset', '12',
        $offsetStage
    )
    $probeOffset = (& $ffprobe -v error -show_entries 'format=start_time' -of default=noprint_wrappers=1:nokey=1 $offsetStage).Trim()
    [IO.File]::Move($offsetStage, $offsetPath, $true)
    Write-Output "Offsetcue ready (start_time=$probeOffset): $offsetPath"

    # --- Offsetmp Sample (2026).mp4 ---
    $offsetMpPath = Get-SamplePath 'Offsetmp Sample (2026)' 'mp4'
    $offsetMpStage = Join-Path (Split-Path -Parent $offsetMpPath) "$([IO.Path]::GetRandomFileName()).mp4"
    Invoke-Tool $ffmpeg @(
        '-nostdin', '-y', '-v', 'error',
        '-i', $loopRaw, '-i', $loopEnSrt,
        '-map', '0:v', '-map', '0:a', '-map', '1:s',
        '-c:v', 'copy', '-c:a', 'copy', '-c:s', 'mov_text',
        '-metadata:s:s:0', 'language=eng',
        '-output_ts_offset', '12',
        $offsetMpStage
    )
    $probeMp = (& $ffprobe -v error -show_entries 'format=start_time' -of default=noprint_wrappers=1:nokey=1 $offsetMpStage).Trim()
    [IO.File]::Move($offsetMpStage, $offsetMpPath, $true)
    Write-Output "Offsetmp ready (start_time=$probeMp): $offsetMpPath"

    # --- Noindex & Withindex (1080p H.264 25 Mbps, 10 min, 200 cues) ---
    $longSrt = [System.Text.StringBuilder]::new()
    for ($k = 0; $k -lt 200; $k++) {
        $n = $k + 1
        $s = $k * 3.0
        $e = $s + 2.5
        [void]$longSrt.AppendLine("$n")
        [void]$longSrt.AppendLine("$(Format-SrtTime $s) --> $(Format-SrtTime $e)")
        [void]$longSrt.AppendLine("Index test sentence number $n for streaming speed.")
        [void]$longSrt.AppendLine()
    }
    $longSrtPath = Join-Path $work 'long-en.srt'
    Write-Utf8 $longSrtPath $longSrt.ToString()
    $longRaw = Join-Path $work 'long-raw.mkv'
    Invoke-Tool $ffmpeg @(
        '-nostdin', '-y', '-v', 'error',
        '-f', 'lavfi', '-i', 'testsrc2=size=1920x1080:rate=24:duration=600',
        '-f', 'lavfi', '-i', 'aevalsrc=0.06*sin(2*PI*330*t):s=48000:d=600:c=stereo',
        '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-preset', 'ultrafast',
        '-b:v', '25M', '-minrate', '25M', '-maxrate', '25M', '-bufsize', '50M',
        '-x264-params', 'nal-hrd=cbr:force-cfr=1',
        '-g', '48', '-keyint_min', '48', '-sc_threshold', '0',
        '-c:a', 'aac', '-b:a', '128k',
        '-t', '600', $longRaw
    )
    $noIdxPath = Get-SamplePath 'Noindex Sample (2026)' 'mkv'
    $noIdxStage = Join-Path (Split-Path -Parent $noIdxPath) "$([IO.Path]::GetRandomFileName()).mkv"
    Invoke-Tool $mkvmerge @(
        '-o', $noIdxStage, '--no-cues',
        '--language', '0:eng', '--language', '1:eng', $longRaw,
        '--language', '0:eng', '--track-name', '0:English', $longSrtPath
    )
    [IO.File]::Move($noIdxStage, $noIdxPath, $true)
    Write-Output "Noindex ready: $noIdxPath"

    $withIdxPath = Get-SamplePath 'Withindex Sample (2026)' 'mkv'
    $withIdxStage = Join-Path (Split-Path -Parent $withIdxPath) "$([IO.Path]::GetRandomFileName()).mkv"
    Invoke-Tool $mkvmerge @(
        '-o', $withIdxStage,
        '--language', '0:eng', '--language', '1:eng', $longRaw,
        '--language', '0:eng', '--track-name', '0:English', $longSrtPath
    )
    [IO.File]::Move($withIdxStage, $withIdxPath, $true)
    Write-Output "Withindex ready: $withIdxPath"

    # --- Zhonly Sample (2026).mkv ---
    $shortRaw = Join-Path $work 'short-raw.mkv'
    Invoke-Tool $ffmpeg @(
        '-nostdin', '-y', '-v', 'error',
        '-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=24:duration=60',
        '-f', 'lavfi', '-i', 'aevalsrc=0.06*sin(2*PI*440*t):s=48000:d=60:c=stereo',
        '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-preset', 'ultrafast',
        '-c:a', 'aac', '-b:a', '96k', '-t', '60', $shortRaw
    )
    $zhOnlySrt = Join-Path $work 'zhonly.srt'
    $zhOnlyText = [System.Text.StringBuilder]::new()
    for ($m = 0; $m -lt 15; $m++) {
        $n = $m + 1
        [void]$zhOnlyText.AppendLine("$n")
        [void]$zhOnlyText.AppendLine("$(Format-SrtTime ($m * 4.0)) --> $(Format-SrtTime ($m * 4.0 + 3.0))")
        [void]$zhOnlyText.AppendLine("只有中文轨测试句 $n。")
        [void]$zhOnlyText.AppendLine()
    }
    Write-Utf8 $zhOnlySrt $zhOnlyText.ToString()
    $zhOnlyPath = Get-SamplePath 'Zhonly Sample (2026)' 'mkv'
    $zhOnlyStage = Join-Path (Split-Path -Parent $zhOnlyPath) "$([IO.Path]::GetRandomFileName()).mkv"
    Invoke-Tool $mkvmerge @(
        '-o', $zhOnlyStage, $shortRaw,
        '--language', '0:zho', '--track-name', '0:简体中文', $zhOnlySrt
    )
    [IO.File]::Move($zhOnlyStage, $zhOnlyPath, $true)
    Write-Output "Zhonly ready: $zhOnlyPath"

    # --- Extsub Sample (2026).mkv + .en.ass ---
    $extPath = Get-SamplePath 'Extsub Sample (2026)' 'mkv'
    $extAssPath = Join-Path (Split-Path -Parent $extPath) 'Extsub Sample (2026).en.ass'
    $extStage = Join-Path (Split-Path -Parent $extPath) "$([IO.Path]::GetRandomFileName()).mkv"
    Invoke-Tool $mkvmerge @('-o', $extStage, $shortRaw)
    [IO.File]::Move($extStage, $extPath, $true)
    Write-Utf8 $extAssPath @"
[Script Info]
Title: Extsub Sample
ScriptType: v4.00+
PlayResX: 1280
PlayResY: 720

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Default,Arial,40,&H00FFFFFF,&H000000FF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,0,2,20,20,20,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
Dialogue: 0,0:00:01.00,0:00:05.00,Default,,0,0,0,,{\i1}External ASS{\i0} subtitle line one.
Dialogue: 0,0:00:06.00,0:00:10.00,Default,,0,0,0,,{\c&H00FFFF&}Styled color tags{\c} must be stripped.
Dialogue: 0,0:00:11.00,0:00:15.00,Default,,0,0,0,,{\pos(640,100)}Third external ASS cue.
Dialogue: 0,0:00:16.00,0:00:20.00,Default,,0,0,0,,Fourth external ASS cue.
"@
    Write-Output "Extsub ready: $extPath + $extAssPath"
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
