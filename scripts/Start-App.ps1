[CmdletBinding()]
param(
    [string] $File,
    [string] $Library,
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Debug',
    [string] $Exe,
    [string] $UpdateSource,
    [switch] $MpvLog,
    [ValidateSet('warn', 'v', 'debug')] [string] $MpvLogLevel = 'warn'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $Exe) {
    $Exe = Join-Path $repo "source/CineGloss.App.Windows/bin/$Configuration/net10.0-windows10.0.19041.0/win-x64/CineGloss.exe"
}
if (-not (Test-Path -LiteralPath $Exe -PathType Leaf)) {
    Write-Error "CineGloss executable not found at $Exe" -ErrorAction Continue
    exit 1
}

$start = [System.Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $Exe).ProviderPath)
$start.UseShellExecute = $false
$start.WorkingDirectory = $repo
if (-not $env:CINEGLOSS_DATA_DIR) {
    $start.Environment['CINEGLOSS_DATA_DIR'] = Join-Path $repo 'tmp/appdata'
}
if ($MpvLog) {
    $start.Environment['CINEGLOSS_MPV_LOG'] = '1'
    $start.Environment['CINEGLOSS_MPV_LOG_LEVEL'] = $MpvLogLevel
}
if ($Library) {
    $start.Environment['CINEGLOSS_DEV_LIBRARY'] = $Library
}
if ($UpdateSource) {
    $start.Environment['CINEGLOSS_UPDATE_SOURCE'] = (Resolve-Path -LiteralPath $UpdateSource).ProviderPath
}
if ($File) {
    $start.ArgumentList.Add((Resolve-Path -LiteralPath $File).ProviderPath)
}

$process = [System.Diagnostics.Process]::Start($start)
try { $process.Id }
finally { $process.Dispose() }
