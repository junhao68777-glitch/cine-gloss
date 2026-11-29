[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Setup,
    [Parameter(Mandatory)]
    [string] $InstallDir
)

# Silent install -> app starts and uses <InstallDir>\data -> uninstall removes the folder and the uninstall entry.
$ErrorActionPreference = 'Stop'

$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CineGloss.App'
$work = Join-Path (Split-Path -Parent $InstallDir) 'installer-test-work'
try {
    if (Test-Path -LiteralPath $uninstallKey) {
        throw 'CineGloss is already installed for this user; uninstall it before running this check.'
    }
    $setupFull = (Resolve-Path -LiteralPath $Setup).ProviderPath
    foreach ($dir in $InstallDir, $work) {
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    }
    $legacy = Join-Path $work 'legacy'
    New-Item -ItemType Directory -Path $legacy -Force | Out-Null
    $log = Join-Path $work 'setup.log'

    $installProc = Start-Process -FilePath $setupFull -Wait -PassThru -ArgumentList @(
        '--silent', '--installto', "`"$InstallDir`"", '--keep-legacy-data', '--no-desktop-shortcut',
        '--legacy-data-dir', "`"$legacy`"", '--log', "`"$log`"")
    if ($installProc.ExitCode -ne 0) {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log | Write-Host }
        throw "Setup exited with code $($installProc.ExitCode)"
    }

    $exe = Join-Path $InstallDir 'current/CineGloss.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Installed executable not found: $exe" }
    if (-not (Test-Path -LiteralPath (Join-Path $InstallDir 'data') -PathType Container)) { throw 'Installer did not create the data folder' }

    $prevData = $env:CINEGLOSS_DATA_DIR
    try {
        $env:CINEGLOSS_DATA_DIR = $null
        & pwsh -NoProfile -File "$PSScriptRoot/Test-AppStarts.ps1" -Exe $exe
        if ($LASTEXITCODE -ne 0) { throw "Test-AppStarts.ps1 failed with exit code $LASTEXITCODE" }
    } finally {
        $env:CINEGLOSS_DATA_DIR = $prevData
    }
    if (-not (Test-Path -LiteralPath (Join-Path $InstallDir 'data/Data') -PathType Container)) {
        throw 'The app did not put its data under the install folder'
    }

    $updater = Join-Path $InstallDir 'Update.exe'
    if (-not (Test-Path -LiteralPath $updater -PathType Leaf)) { throw "Update.exe not found: $updater" }
    $uninstallProc = Start-Process -FilePath $updater -ArgumentList '--silent', 'uninstall' -Wait -PassThru
    if ($uninstallProc.ExitCode -ne 0) { throw "Uninstall exited with code $($uninstallProc.ExitCode)" }

    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while ((Test-Path -LiteralPath $InstallDir) -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 500
    }
    if (Test-Path -LiteralPath $InstallDir) { throw "InstallDir still exists after uninstall: $InstallDir" }
    if (Test-Path -LiteralPath $uninstallKey) { throw 'Uninstall entry still exists after uninstall' }

    Write-Output "installer check: ok"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
} finally {
    if (Test-Path -LiteralPath $work) {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit 0
