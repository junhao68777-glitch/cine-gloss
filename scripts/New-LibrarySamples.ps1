[CmdletBinding()]
param(
    [string] $OutDir,
    [string] $DepsDir = $env:CINEGLOSS_DEPS_DIR
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $repo 'tmp/samples/library' }
$tmpDir = [IO.Path]::GetFullPath((Join-Path $repo 'tmp')) + [IO.Path]::DirectorySeparatorChar
$destination = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)).TrimEnd('\', '/')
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
$bin = [IO.Path]::Combine($DepsDir, 'ffmpeg', 'extracted', $layout.bin)
$ffmpeg = Join-Path $bin 'ffmpeg.exe'
if (-not (Test-Path -LiteralPath $ffmpeg -PathType Leaf)) {
    throw "$ffmpeg missing; run scripts/Get-Deps.ps1 -Purpose devtool."
}

if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force }
[void] [IO.Directory]::CreateDirectory($destination)

$dialogueLines = Get-Content (Join-Path $PSScriptRoot 'samples/dialogue.txt') | Select-Object -First 5
$srtPath = Join-Path $destination 'alpha.eng.srt'
$srtBuilder = [System.Text.StringBuilder]::new()
for ($i = 0; $i -lt $dialogueLines.Count; $i++) {
    $line = $dialogueLines[$i].TrimStart('!').Replace('|', "`r`n")
    $startSec = $i * 2 + 1
    $endSec = $startSec + 2
    [void]$srtBuilder.AppendLine(($i + 1).ToString())
    [void]$srtBuilder.AppendLine(('00:00:{0:D2},000 --> 00:00:{1:D2},000' -f $startSec, $endSec))
    [void]$srtBuilder.AppendLine($line)
    [void]$srtBuilder.AppendLine()
}
[IO.File]::WriteAllText($srtPath, $srtBuilder.ToString(), [Text.UTF8Encoding]::new($false))

$samples = @(
    @{ Rel = 'Movies/Alpha.Movie.2019.1080p.WEB-DL.x264-GRP.mkv'; Hue = 0; Sub = $true },
    @{ Rel = 'Movies/Beta.Film.2021.mp4'; Hue = 60; Sub = $false },
    @{ Rel = 'Movies/Gamma.mkv'; Hue = 120; Sub = $false },
    @{ Rel = 'Shows/Sample.Show/Season 1/Sample.Show.S01E01.mkv'; Hue = 180; Sub = $false },
    @{ Rel = 'Shows/Sample.Show/Season 1/Sample.Show.S01E02.mkv'; Hue = 240; Sub = $false },
    @{ Rel = 'Shows/Sample.Show/Season 2/Sample.Show.S02E01.mkv'; Hue = 300; Sub = $false }
)

foreach ($sample in $samples) {
    $outFile = Join-Path $destination $sample.Rel
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $outFile))
    $vf = "hue=h=$($sample.Hue)"
    if ($sample.Sub) {
        & $ffmpeg -y -v error `
            -f lavfi -i 'testsrc2=size=640x360:rate=24:duration=12' `
            -f lavfi -i 'sine=frequency=440:sample_rate=48000:duration=12' `
            -i $srtPath `
            -vf $vf -map 0:v:0 -map 1:a:0 -map 2:s:0 `
            -c:v libx264 -pix_fmt yuv420p -preset veryfast `
            -c:a aac -ac 2 -b:a 96k `
            -c:s srt -metadata:s:s:0 language=eng `
            $outFile
    } else {
        & $ffmpeg -y -v error `
            -f lavfi -i 'testsrc2=size=640x360:rate=24:duration=12' `
            -f lavfi -i 'sine=frequency=440:sample_rate=48000:duration=12' `
            -vf $vf -map 0:v:0 -map 1:a:0 `
            -c:v libx264 -pix_fmt yuv420p -preset veryfast `
            -c:a aac -ac 2 -b:a 96k `
            $outFile
    }
    if ($LASTEXITCODE -ne 0) { throw "Could not encode $($sample.Rel) ($LASTEXITCODE)." }
    Write-Output "Created $($sample.Rel)"
}

Remove-Item -LiteralPath $srtPath -Force
[IO.File]::WriteAllText((Join-Path $destination 'Movies/notes.txt'), "ignored sample note`r`n", [Text.UTF8Encoding]::new($false))
Write-Output "Library samples ready at $destination"
