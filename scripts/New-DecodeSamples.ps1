[CmdletBinding()]
param(
    [string] $OutDir = "$PSScriptRoot/../tmp/samples/decode",
    [string] $DepsDir = $env:CINEGLOSS_DEPS_DIR
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$tmpDir = [IO.Path]::GetFullPath((Join-Path $repo 'tmp')) + [IO.Path]::DirectorySeparatorChar
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir).TrimEnd('\', '/')
if (-not $destination.StartsWith($tmpDir, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'OutDir must be a subdirectory of the repository tmp directory.'
}
for ($path = $destination; $path.StartsWith($tmpDir, [StringComparison]::OrdinalIgnoreCase) -or ($path + '\') -eq $tmpDir; $path = Split-Path -Parent $path) {
    if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "OutDir must not traverse a reparse point: $path"
    }
}

if (-not $DepsDir) { $DepsDir = Join-Path $tmpDir 'deps' }
$lock = Get-Content -Raw (Join-Path $PSScriptRoot 'deps.lock.json') | ConvertFrom-Json
$layout = $lock.deps | Where-Object name -eq 'ffmpeg'
$bin = Join-Path $DepsDir 'ffmpeg' 'extracted' $layout.bin
$ffmpeg = Join-Path $bin 'ffmpeg.exe'
$ffprobe = Join-Path $bin 'ffprobe.exe'
foreach ($tool in @($ffmpeg, $ffprobe)) {
    if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) { throw "$tool missing; run scripts/Get-Deps.ps1 -Purpose devtool." }
}

if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force }
[void] [IO.Directory]::CreateDirectory($destination)

$h264 = @('-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-preset', 'veryfast')
$hevc = @('-c:v', 'libx265', '-pix_fmt', 'yuv420p10le', '-preset', 'ultrafast')
$hdr10 = $hevc + @('-color_primaries', 'bt2020', '-color_trc', 'smpte2084', '-colorspace', 'bt2020nc',
    '-x265-params', 'hdr10=1:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc:master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,1):max-cll=1000,400')
$av1 = @('-c:v', 'libaom-av1', '-cpu-used', '8', '-row-mt', '1', '-b:v')
$samples = @(
    @{ Name = 'h264-1080p'; Codec = 'h264'; Width = 1920; Height = 1080; Duration = 10; Args = $h264 },
    @{ Name = 'h264-2160p'; Codec = 'h264'; Width = 3840; Height = 2160; Duration = 10; Args = $h264 },
    @{ Name = 'hevc-1080p'; Codec = 'hevc'; Width = 1920; Height = 1080; Duration = 10; Args = $hevc },
    @{ Name = 'hevc-2160p-hdr10'; Codec = 'hevc'; Width = 3840; Height = 2160; Duration = 10; Args = $hdr10; Hdr = $true },
    @{ Name = 'av1-1080p'; Codec = 'av1'; Width = 1920; Height = 1080; Duration = 5; Args = $av1 + @('2M') },
    @{ Name = 'av1-2160p'; Codec = 'av1'; Width = 3840; Height = 2160; Duration = 3; Args = $av1 + @('6M') }
)

foreach ($sample in $samples) {
    $file = Join-Path $destination "$($sample.Name).mkv"
    $source = "testsrc2=size=$($sample.Width)x$($sample.Height):rate=24:duration=$($sample.Duration)"
    $encoding = $sample.Args
    & $ffmpeg -y -v error -f lavfi -i $source -an @encoding $file
    if ($LASTEXITCODE -ne 0) { throw "Could not encode $($sample.Name) ($LASTEXITCODE)." }
    $result = & $ffprobe -v error -select_streams v:0 -show_entries stream=codec_name,width,height,color_transfer -of json $file
    if ($LASTEXITCODE -ne 0) { throw "Could not inspect $($sample.Name) ($LASTEXITCODE)." }
    $stream = ($result | ConvertFrom-Json).streams[0]
    if ($stream.codec_name -ne $sample.Codec -or $stream.width -ne $sample.Width -or $stream.height -ne $sample.Height -or
        ($sample.Hdr -and $stream.color_transfer -ne 'smpte2084')) { throw "Unexpected video metadata in $($sample.Name)." }
    Write-Output "$($sample.Name): $($stream.codec_name) $($stream.width)x$($stream.height) $($stream.color_transfer)"
}
