[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Setup,
    [Parameter(Mandatory)]
    [string] $InstallDir
)

$ErrorActionPreference = 'Stop'

$dataDir = Join-Path (Split-Path -Parent $InstallDir) 'appdata-installer-test'
try {
    $setupFull = (Resolve-Path -LiteralPath $Setup).ProviderPath
    if (Test-Path -LiteralPath $InstallDir) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
    }
    if (Test-Path -LiteralPath $dataDir) {
        Remove-Item -LiteralPath $dataDir -Recurse -Force
    }

    $installProc = Start-Process -FilePath $setupFull -ArgumentList '--silent', '--installto', $InstallDir -Wait -PassThru
    if ($installProc.ExitCode -ne 0) {
        throw "Setup exited with code $($installProc.ExitCode)"
    }

    $exe = Join-Path $InstallDir 'current/CineGloss.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
        throw "Installed executable not found: $exe"
    }

    $prevData = $env:CINEGLOSS_DATA_DIR
    try {
        $env:CINEGLOSS_DATA_DIR = $dataDir
        & pwsh -NoProfile -File "$PSScriptRoot/Test-AppStarts.ps1" -Exe $exe
        if ($LASTEXITCODE -ne 0) {
            throw "Test-AppStarts.ps1 failed with exit code $LASTEXITCODE"
        }
    } finally {
        $env:CINEGLOSS_DATA_DIR = $prevData
    }

    $updater = Join-Path $InstallDir 'Update.exe'
    if (-not (Test-Path -LiteralPath $updater -PathType Leaf)) {
        throw "Update.exe not found: $updater"
    }
    $uninstallProc = Start-Process -FilePath $updater -ArgumentList '--silent', 'uninstall' -Wait -PassThru
    if ($uninstallProc.ExitCode -ne 0) {
        throw "Uninstall exited with code $($uninstallProc.ExitCode)"
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while ((Test-Path -LiteralPath $InstallDir) -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 500
    }
    if (Test-Path -LiteralPath $InstallDir) {
        throw "InstallDir still exists after uninstall: $InstallDir"
    }

    Write-Output "installer check: ok"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
} finally {
    if (Test-Path -LiteralPath $dataDir) {
        Remove-Item -LiteralPath $dataDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit 0
