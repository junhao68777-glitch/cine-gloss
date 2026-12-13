[CmdletBinding()]
param(
    [string] $File,
    [string] $Library,
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Debug',
    [string] $Exe,
    [string] $UpdateSource,
    [switch] $MpvLog,
    # Background test input: the CineGloss.TestInput pipe (keys, pointer) and gamepad emulation, both usable without the foreground window.
    [switch] $TestInput,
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
if ($TestInput) {
    $start.Environment['CINEGLOSS_TEST_INPUT'] = '1'
    $start.Environment['CINEGLOSS_GAMEPAD_EMULATION'] = '1'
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
try {
    if ($TestInput) {
        # Keep the test window behind the user's windows; it never takes the foreground.
        $deadline = [DateTime]::UtcNow.AddSeconds(20)
        while ($process.MainWindowHandle -eq 0 -and -not $process.HasExited -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 200
            $process.Refresh()
        }
        if ($process.MainWindowHandle -ne 0) {
            & (Join-Path $PSScriptRoot 'Invoke-AppWindow.ps1') -Action SendToBack -ProcessId $process.Id
        }
    }
    $process.Id
}
finally { $process.Dispose() }
