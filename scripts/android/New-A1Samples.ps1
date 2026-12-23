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
$layout = $lock.deps | Where-Object name -eq 'ffmpeg'
$bin = Join-Path $DepsDir 'ffmpeg' 'extracted' $layout.bin
$ffmpeg = Join-Path $bin 'ffmpeg.exe'
$ffprobe = Join-Path $bin 'ffprobe.exe'
foreach ($tool in $ffmpeg, $ffprobe) {
    if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) { throw "Missing $tool." }
}

function Get-SamplePath([string] $Name, [string] $Extension) {
    $title = "CineGloss Sample $Name (2026)"
    $directory = Join-Path $destination $title
    $path = Join-Path $directory "$title.$Extension"
    for ($entry = $path; $entry.StartsWith($tmp, [StringComparison]::OrdinalIgnoreCase); $entry = Split-Path -Parent $entry) {
        if ((Test-Path -LiteralPath $entry) -and ((Get-Item -LiteralPath $entry -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Sample path must not traverse a reparse point: $entry"
        }
    }
    [void] [IO.Directory]::CreateDirectory($directory)
    return $path
}

function New-Sample($Sample) {
    $path = Get-SamplePath $Sample.Name $Sample.Extension
    $staging = Join-Path (Split-Path -Parent $path) "$([IO.Path]::GetRandomFileName()).$($Sample.Extension)"
    try {
        $video = "testsrc2=size=$($Sample.Width)x$($Sample.Height):rate=24:duration=60"
        $expression = if ($Sample.Channels -eq 2) { '0.08*sin(2*PI*440*t)|0.08*sin(2*PI*660*t)' }
            else { '0.08*sin(2*PI*330*t)|0.08*sin(2*PI*440*t)|0.08*sin(2*PI*550*t)|0.08*sin(2*PI*80*t)|0.08*sin(2*PI*660*t)|0.08*sin(2*PI*770*t)' }
        $channels = if ($Sample.Channels -eq 2) { 'stereo' } else { '5.1' }
        $audio = 'aevalsrc={0}:s=48000:d=60:c={1}' -f $expression, $channels
        $inputArgs = @('-f', 'lavfi', '-i', $video, '-f', 'lavfi', '-i', $audio)
        $trackArgs = @('-map', '0:v', '-map', '1:a', '-metadata:s:a:0', 'language=eng', '-disposition:a:0', 'default')
        if ($Sample.Name -eq 'Dub') {
            $inputArgs += @('-f', 'lavfi', '-i', $audio.Replace('330*t', '220*t'))
            $trackArgs = @('-map', '0:v', '-map', '1:a', '-map', '2:a',
                '-metadata:s:a:0', 'language=rus', '-metadata:s:a:0', 'title=Dub', '-disposition:a:0', 'default',
                '-metadata:s:a:1', 'language=eng', '-metadata:s:a:1', 'title=Original', '-disposition:a:1', '0')
        }

        $videoArgs = $Sample.VideoArgs
        $audioArgs = $Sample.AudioArgs
        & $ffmpeg -nostdin -v error @inputArgs @trackArgs @videoArgs @audioArgs -t 60 $staging
        if ($LASTEXITCODE -ne 0) { throw "Could not encode $($Sample.Name) ($LASTEXITCODE)." }

        $info = & $ffprobe -v error -show_entries 'format=duration:stream=codec_type,codec_name,width,height,channels,color_transfer:stream_tags=language,title:stream_disposition=default' -of json $staging
        if ($LASTEXITCODE -ne 0) { throw "Could not inspect $($Sample.Name) ($LASTEXITCODE)." }
        $probe = $info | ConvertFrom-Json
        $picture = $probe.streams | Where-Object codec_type -eq video
        $tracks = @($probe.streams | Where-Object codec_type -eq audio)
        $expectedTracks = if ($Sample.Name -eq 'Dub') { 2 } else { 1 }
        if ($picture.width -ne $Sample.Width -or $picture.height -ne $Sample.Height -or
            [double]$probe.format.duration -lt 59.9 -or ($Sample.Name -eq 'HDR10' -and $picture.color_transfer -ne 'smpte2084') -or
            $tracks.Count -ne $expectedTracks -or
            @($tracks | Where-Object { $_.channels -ne $Sample.Channels -or $_.codec_name -ne $Sample.AudioCodec }).Count -ne 0) {
            throw "Unexpected media metadata for $($Sample.Name)."
        }
        if ($Sample.Name -eq 'Dub' -and ($tracks[0].tags.language -ne 'rus' -or $tracks[0].tags.title -ne 'Dub' -or
                $tracks[0].disposition.default -ne 1 -or $tracks[1].tags.language -ne 'eng' -or
                $tracks[1].tags.title -ne 'Original' -or $tracks[1].disposition.default -ne 0)) {
            throw 'Unexpected audio selection metadata for Dub.'
        }

        [IO.File]::Move($staging, $path, $true)
        "$($Sample.Name) $($picture.codec_name) $($picture.width)x$($picture.height) $($tracks[0].codec_name) $($tracks[0].channels)ch"
    }
    finally {
        if (Test-Path -LiteralPath $staging -PathType Leaf) { Remove-Item -LiteralPath $staging }
    }
}

$h264 = @('-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-preset', 'ultrafast')
$hdr = @('-c:v', 'libx265', '-pix_fmt', 'yuv420p10le', '-preset', 'ultrafast', '-tag:v', 'hvc1',
    '-color_primaries', 'bt2020', '-color_trc', 'smpte2084', '-colorspace', 'bt2020nc',
    '-x265-params', 'log-level=error:hdr10=1:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc:master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,1):max-cll=1000,400')
$samples = @(
    @{ Name = 'EAC3'; Width = 1920; Height = 1080; Channels = 6; VideoArgs = $h264; AudioArgs = @('-c:a', 'eac3'); AudioCodec = 'eac3'; Extension = 'mkv' },
    @{ Name = 'DTS'; Width = 1920; Height = 1080; Channels = 6; VideoArgs = $h264; AudioArgs = @('-c:a', 'dca', '-strict', '-2'); AudioCodec = 'dts'; Extension = 'mkv' },
    @{ Name = 'TrueHD'; Width = 1920; Height = 1080; Channels = 6; VideoArgs = $h264; AudioArgs = @('-c:a', 'truehd', '-strict', '-2'); AudioCodec = 'truehd'; Extension = 'mkv' },
    @{ Name = 'Dub'; Width = 1920; Height = 1080; Channels = 6; VideoArgs = $h264; AudioArgs = @('-c:a', 'ac3'); AudioCodec = 'ac3'; Extension = 'mkv' },
    @{ Name = 'Scope'; Width = 1920; Height = 804; Channels = 2; VideoArgs = $h264; AudioArgs = @('-c:a', 'aac'); AudioCodec = 'aac'; Extension = 'mkv' },
    @{ Name = 'Academy'; Width = 1440; Height = 1080; Channels = 2; VideoArgs = $h264; AudioArgs = @('-c:a', 'aac'); AudioCodec = 'aac'; Extension = 'mkv' },
    @{ Name = 'HDR10'; Width = 3840; Height = 2160; Channels = 2; VideoArgs = $hdr; AudioArgs = @('-c:a', 'aac'); AudioCodec = 'aac'; Extension = 'mp4' }
)
foreach ($sample in $samples) { New-Sample $sample }

$dtsPath = Get-SamplePath 'DTSHDMA' 'm2ts'
$dtsDigest = '3d99cebd66a37f7a6acac088cfd7624e'
if (-not (Test-Path -LiteralPath $dtsPath -PathType Leaf) -or (Get-FileHash -LiteralPath $dtsPath -Algorithm MD5).Hash -ne $dtsDigest) {
    $staging = Join-Path (Split-Path -Parent $dtsPath) ([IO.Path]::GetRandomFileName())
    try {
        Invoke-WebRequest 'https://samples.ffmpeg.org/A-codecs/DTS/bond_sample_dtshdma.m2ts' -OutFile $staging -TimeoutSec 90
        if ((Get-Item -LiteralPath $staging).Length -ne 10485760 -or (Get-FileHash -LiteralPath $staging -Algorithm MD5).Hash -ne $dtsDigest) {
            throw 'DTS-HD MA sample length or MD5 mismatch.'
        }
        [IO.File]::Move($staging, $dtsPath, $true)
    }
    finally {
        if (Test-Path -LiteralPath $staging -PathType Leaf) { Remove-Item -LiteralPath $staging }
    }
}
'DTSHDMA sample MD5 matched.'
