[CmdletBinding()]
param(
    [string] $OutDir = "$PSScriptRoot/../tmp/samples",
    [string] $DepsDir = $env:CINEGLOSS_DEPS_DIR,
    [ValidateSet('auto', 'deps', 'path')]
    [string] $ToolSource = 'auto'
)

$ErrorActionPreference = 'Stop'
$workDir = $null

function Find-Tool([string] $Name, [string] $Package) {
    if ($ToolSource -ne 'path') {
        $dependency = $lock.deps | Where-Object name -EQ $Package
        $exe = Join-Path $DepsDir $Package 'extracted' $dependency.bin "$Name.exe"
        if (Test-Path -LiteralPath $exe -PathType Leaf) { return (Get-Item -LiteralPath $exe).FullName }
    }
    if ($ToolSource -ne 'deps') {
        $command = Get-Command "$Name.exe" -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($command) { return $command.Source }
        if ($Package -eq 'mkvtoolnix') {
            $exe = Join-Path $env:ProgramFiles 'MKVToolNix' "$Name.exe"
            if (Test-Path -LiteralPath $exe -PathType Leaf) { return $exe }
        }
    }
    throw "$Name not found; run scripts/Get-Deps.ps1 -Purpose devtool or install with winget"
}

function Invoke-Tool([string] $Executable, [string[]] $Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable exited with code $LASTEXITCODE" }
}

function Invoke-Ffmpeg([string[]] $Arguments) {
    Invoke-Tool $ffmpeg (@('-y', '-v', 'error') + $Arguments)
}

function Format-SrtTime([timespan] $Time) { return $Time.ToString('hh\:mm\:ss\,fff') }
function Format-AssTime([timespan] $Time) { return $Time.ToString('h\:mm\:ss\.ff') }

function Add-SrtCue($Cues, [timespan] $Start, [timespan] $End, [string] $Text) {
    $Cues.Add("$($Cues.Count + 1)`n$(Format-SrtTime $Start) --> $(Format-SrtTime $End)`n$($Text.Replace('|', "`n"))`n")
}

function New-Tones([string] $Layout, [int[]] $Frequencies, [string[]] $Encoding, [string] $File) {
    $tones = ($Frequencies | ForEach-Object { "0.1*sin(2*PI*$_*t)" }) -join '|'
    Invoke-Ffmpeg (@('-f', 'lavfi', '-i', "aevalsrc=${tones}:c=${Layout}:s=48000:d=60") + $Encoding + $File)
}

function New-Mkv([string] $File, [bool] $WithCues) {
    $arguments = @('-o', $File)
    if (-not $WithCues) { $arguments += '--no-cues' }
    $arguments += @($video, '--language', '0:eng', '--track-name', '0:5.1', $a51,
        '--language', '0:eng', '--track-name', '0:7.1', $a71)
    foreach ($track in @(
        @{ Title = 'Full'; File = $full },
        @{ Title = 'Styled'; File = $styled },
        @{ Title = 'Forced'; File = $forced },
        @{ Title = 'Zlib'; File = $full }
    )) {
        $compression = if ($track.Title -eq 'Zlib') { 'zlib' } else { 'none' }
        $arguments += @('--language', '0:eng', '--track-name', "0:$($track.Title)", '--compression', "0:$compression")
        if ($track.Title -eq 'Forced') { $arguments += @('--forced-display-flag', '0:yes') }
        if ($WithCues) { $arguments += @('--cues', '0:all') }
        $arguments += $track.File
    }
    Invoke-Tool $mkvmerge $arguments | Out-Null
}

try {
    if ([string]::IsNullOrWhiteSpace($DepsDir)) { $DepsDir = "$PSScriptRoot/../tmp/deps" }
    $DepsDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DepsDir)
    $lock = Get-Content -LiteralPath "$PSScriptRoot/deps.lock.json" -Raw | ConvertFrom-Json
    $ffmpeg = Find-Tool ffmpeg ffmpeg
    $ffprobe = Find-Tool ffprobe ffmpeg
    $mkvmerge = Find-Tool mkvmerge mkvtoolnix
    $mkvinfo = Find-Tool mkvinfo mkvtoolnix
    $mkvextract = Find-Tool mkvextract mkvtoolnix
    Write-Output $ffmpeg, $ffprobe, $mkvmerge, $mkvinfo, $mkvextract
    Invoke-Tool $ffmpeg @('-version') | Select-Object -First 1
    Invoke-Tool $mkvmerge @('--version')

    $tmpDir = [IO.Path]::GetFullPath("$PSScriptRoot/../tmp")
    $OutDir = [IO.Path]::TrimEndingDirectorySeparator($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir))
    $pathComparison = [StringComparison]::OrdinalIgnoreCase
    if (-not $OutDir.StartsWith("$tmpDir\", $pathComparison) -or
        $DepsDir.Equals($OutDir, $pathComparison) -or $DepsDir.StartsWith("$OutDir\", $pathComparison)) {
        throw 'OutDir must be a subdirectory of the repository tmp directory and must not contain DepsDir.'
    }
    for ($path = $OutDir; $path.Length -ge $tmpDir.Length; $path = Split-Path -Parent $path) {
        $item = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "OutDir cannot traverse a reparse point: $path"
        }
    }
    $artifacts = @('sample.mkv', 'sample-nocues.mkv', 'sample.mp4', 'hdr10.mkv', 'tracks.json', 'expected', 'work',
        'external/clip.mp4', 'external/clip.srt', 'external/clip.ass')
    foreach ($relative in ($artifacts + 'external')) {
        $item = Get-Item -LiteralPath (Join-Path $OutDir $relative) -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Sample output cannot traverse a reparse point: $relative"
        }
    }
    foreach ($relative in $artifacts) {
        $path = Join-Path $OutDir $relative
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
    }
    $workDir = Join-Path $OutDir 'work'
    $external = Join-Path $OutDir 'external'
    $expectedDir = Join-Path $OutDir 'expected'
    New-Item -ItemType Directory -Path $workDir, $external, $expectedDir -Force | Out-Null

    $full = Join-Path $workDir 'full.srt'
    $forced = Join-Path $workDir 'forced.srt'
    $styled = Join-Path $workDir 'styled.ass'
    $fullCues = [Collections.Generic.List[string]]::new()
    $forcedCues = [Collections.Generic.List[string]]::new()
    $assHeader = @'
[Script Info]
ScriptType: v4.00+
PlayResX: 640
PlayResY: 360

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Default,Arial,24,&H00FFFFFF,&H000000FF,&H00000000,&H64000000,0,0,0,0,100,100,0,0,1,2,0,2,20,20,20,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
'@
    $lines = @(Get-Content -LiteralPath "$PSScriptRoot/samples/dialogue.txt" -Encoding utf8 |
        Where-Object { $_.Trim() -and -not $_.StartsWith('#') })
    $assCues = for ($i = 0; $i -lt $lines.Count; $i++) {
        $start = [timespan]::FromSeconds(2.0 + 2.5 * $i)
        $end = $start.Add([timespan]::FromSeconds(2))
        $text = $lines[$i]
        if ($text.StartsWith('!')) {
            $text = $text.Substring(1)
            Add-SrtCue $forcedCues $start $end $text
        }
        Add-SrtCue $fullCues $start $end $text
        $text = $text.Replace('|', '\N')
        if ($i -eq 4) { $text = "{\i1}$text{\i0}" }
        if ($i -eq 8) { $text = "{\an8}$text" }
        if ($i -eq 12) { $text = "{\c&H00FFFF&}$text" }
        "Dialogue: 0,$(Format-AssTime $start),$(Format-AssTime $end),Default,,0,0,0,,$text"
    }
    Set-Content -LiteralPath $full -Value $fullCues -Encoding utf8
    Set-Content -LiteralPath $forced -Value $forcedCues -Encoding utf8
    Set-Content -LiteralPath $styled -Value (@($assHeader) + $assCues) -Encoding utf8

    $video = Join-Path $workDir 'video.mp4'
    $a51 = Join-Path $workDir 'a51.ac3'
    $a71 = Join-Path $workDir 'a71.flac'
    $stereo = Join-Path $workDir 'stereo.m4a'
    Invoke-Ffmpeg @('-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-t', '60', '-c:v', 'libx264',
        '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-an', $video)
    New-Tones '5.1' @(110, 220, 330, 440, 550, 660) @('-c:a', 'ac3', '-b:a', '384k') $a51
    New-Tones '7.1' @(110, 220, 330, 440, 550, 660, 770, 880) @('-c:a', 'flac') $a71
    New-Tones 'stereo' @(110, 220) @('-c:a', 'aac', '-b:a', '128k') $stereo

    $sampleMkv = Join-Path $OutDir 'sample.mkv'
    $noCuesMkv = Join-Path $OutDir 'sample-nocues.mkv'
    New-Mkv $sampleMkv $true
    $exports = 4..7 | ForEach-Object {
        $extension = if ($_ -eq 5) { 'ass' } else { 'srt' }
        Join-Path $expectedDir "sample-track$_.$extension"
    }
    $extractArgs = for ($i = 0; $i -lt $exports.Count; $i++) { "$($i + 3):$($exports[$i])" }
    Invoke-Tool $mkvextract (@($sampleMkv, 'tracks') + $extractArgs) | Out-Null
    foreach ($file in $exports) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "mkvextract did not create $file" }
    }
    New-Mkv $noCuesMkv $false
    $mp4AudioVideo = @('-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-c:a', 'copy', '-metadata:s:a:0', 'language=eng')
    Invoke-Ffmpeg (@('-i', $video, '-i', $stereo, '-i', $full) + $mp4AudioVideo +
        @('-map', '2:s', '-c:s', 'mov_text', '-metadata:s:s:0', 'language=eng', (Join-Path $OutDir 'sample.mp4')))
    Invoke-Ffmpeg (@('-i', $video, '-i', $stereo) + $mp4AudioVideo + (Join-Path $external 'clip.mp4'))
    Copy-Item -LiteralPath $full -Destination (Join-Path $external 'clip.srt')
    Copy-Item -LiteralPath $styled -Destination (Join-Path $external 'clip.ass')

    $hdr10Args = @('-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24:duration=4', '-i', $full,
        '-map', '0:v:0', '-map', '1:s:0',
        '-c:v', 'libx265', '-pix_fmt', 'yuv420p10le', '-preset', 'ultrafast',
        '-color_primaries', 'bt2020', '-color_trc', 'smpte2084', '-colorspace', 'bt2020nc',
        '-x265-params', 'hdr10=1:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc:master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,1):max-cll=1000,400',
        '-c:s', 'srt', '-metadata:s:s:0', 'language=eng', (Join-Path $OutDir 'hdr10.mkv'))
    Invoke-Ffmpeg $hdr10Args

    $expected = Get-Content -LiteralPath "$PSScriptRoot/samples/expected-tracks.json" -Raw | ConvertFrom-Json -AsHashtable
    $actual = foreach ($sample in $expected) {
        $probe = Invoke-Tool $ffprobe @('-v', 'error', '-show_entries',
            'stream=codec_type,codec_name,channels:stream_tags=language,title:stream_disposition=forced',
            '-of', 'json', (Join-Path $OutDir $sample.file)) | ConvertFrom-Json
        $streams = foreach ($stream in $probe.streams) {
            $entry = [ordered]@{ type = $stream.codec_type; codec = $stream.codec_name }
            if ($stream.codec_type -eq 'audio') { $entry.channels = $stream.channels }
            if ($stream.codec_type -in 'audio', 'subtitle') {
                $entry.language = $stream.tags.language
                $entry.title = $stream.tags.title
            }
            if ($stream.codec_type -eq 'subtitle') { $entry.forced = [bool] $stream.disposition.forced }
            $entry
        }
        [ordered]@{ file = $sample.file; streams = @($streams) }
    }
    ConvertTo-Json -InputObject $actual -Depth 6 | Set-Content -LiteralPath (Join-Path $OutDir 'tracks.json') -Encoding utf8
    $expectedJson = ConvertTo-Json -InputObject $expected -Depth 6 -Compress
    $actualJson = ConvertTo-Json -InputObject $actual -Depth 6 -Compress
    if ($expectedJson -cne $actualJson) { throw "Unexpected tracks.`nExpected: $expectedJson`nActual: $actualJson" }

    $info = @(Invoke-Tool $mkvinfo @('--ui-language', 'en', '--continue', $sampleMkv))
    $noCuesInfo = Invoke-Tool $mkvinfo @('--ui-language', 'en', '--continue', $noCuesMkv)
    $compressionEntries = @(for ($i = 0; $i -lt $info.Count; $i++) {
        if ($info[$i] -match '^\| {4}\+ Content compression\s*$') { $i }
    })
    if ($compressionEntries.Count -ne 1) { throw 'sample.mkv must have exactly one content compression entry.' }
    # Matroska defaults ContentCompAlgo to 0 (zlib). mkvmerge omits that default.
    $compressionChild = $info[$compressionEntries[0] + 1]
    if ($compressionChild -match '^\| {5}\+' -and $compressionChild -notmatch '\b(zlib|algorithm: 0)\b') {
        throw "sample.mkv has an unexpected compression algorithm: $compressionChild"
    }
    if (-not ($info -match '\+ Cues\b')) { throw 'sample.mkv is missing Cues.' }
    if ($noCuesInfo -match '\+ Cues\b') { throw 'sample-nocues.mkv unexpectedly contains Cues.' }

    Write-Output "Generated and verified six samples in $OutDir"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
} finally {
    if ($workDir -and (Test-Path -LiteralPath $workDir)) { Remove-Item -LiteralPath $workDir -Recurse -Force }
}
exit 0
