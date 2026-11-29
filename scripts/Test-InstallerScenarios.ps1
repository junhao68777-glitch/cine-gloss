[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Setup,
    [string] $WorkDir = "$PSScriptRoot/../tmp/installer-scenarios"
)

# Local end-to-end checks of the installer's silent mode. Uses only folders under WorkDir and a fake legacy data folder;
# never touches %LOCALAPPDATA%\CineGloss. Every install is uninstalled before the script ends.
$ErrorActionPreference = 'Stop'

$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CineGloss.App'

function Invoke-Setup([string[]] $Arguments) {
    $quoted = $Arguments | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }
    (Start-Process -FilePath $script:setupFull -ArgumentList $quoted -Wait -PassThru).ExitCode
}

function Assert-True([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw "FAILED: $Message" }
    Write-Output "ok: $Message"
}

function Uninstall-At([string] $Root) {
    $updater = Join-Path $Root 'Update.exe'
    if (Test-Path -LiteralPath $updater) {
        Start-Process -FilePath $updater -ArgumentList '--silent', 'uninstall' -Wait | Out-Null
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        while ((Test-Path -LiteralPath (Join-Path $Root 'Update.exe')) -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 500
        }
    }
}

$roots = [Collections.Generic.List[string]]::new()
$log = $null
try {
    if (Test-Path -LiteralPath $uninstallKey) { throw 'CineGloss is already installed for this user; uninstall it first.' }
    $script:setupFull = (Resolve-Path -LiteralPath $Setup).ProviderPath
    $WorkDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($WorkDir)
    if (Test-Path -LiteralPath $WorkDir) { Remove-Item -LiteralPath $WorkDir -Recurse -Force }
    New-Item -ItemType Directory -Path $WorkDir | Out-Null
    $emptyLegacy = Join-Path $WorkDir 'no-legacy'
    New-Item -ItemType Directory -Path $emptyLegacy | Out-Null
    $log = Join-Path $WorkDir 'setup.log'

    # 1. A non-empty folder gets \CineGloss appended; uninstall leaves the other files alone.
    $hostDir = Join-Path $WorkDir 'host'
    New-Item -ItemType Directory -Path $hostDir | Out-Null
    Set-Content -LiteralPath (Join-Path $hostDir 'keep.txt') -Value 'keep'
    $appended = Join-Path $hostDir 'CineGloss'
    $roots.Add($appended)
    $code = Invoke-Setup @('--silent', '--installto', $hostDir, '--no-desktop-shortcut', '--legacy-data-dir', $emptyLegacy, '--log', $log)
    Assert-True ($code -eq 0) "install into non-empty folder exits 0 (got $code)"
    Assert-True (Test-Path -LiteralPath (Join-Path $appended 'current/CineGloss.exe')) 'app installed under host\CineGloss'
    Uninstall-At $appended
    Assert-True (-not (Test-Path -LiteralPath $appended)) 'uninstall removed host\CineGloss'
    Assert-True (Test-Path -LiteralPath (Join-Path $hostDir 'keep.txt')) 'uninstall kept host\keep.txt'
    Assert-True (-not (Test-Path -LiteralPath $uninstallKey)) 'uninstall removed the registry entry'

    # 2. Legacy data is moved into <root>\data.
    $legacy = Join-Path $WorkDir 'legacy'
    New-Item -ItemType Directory -Path (Join-Path $legacy 'Data') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $legacy 'Data/marker.txt') -Value 'legacy'
    $root = Join-Path $WorkDir 'app'
    $roots.Add($root)
    $code = Invoke-Setup @('--silent', '--installto', $root, '--no-desktop-shortcut', '--legacy-data-dir', $legacy, '--log', $log)
    Assert-True ($code -eq 0) "install with legacy data exits 0 (got $code)"
    Assert-True ((Get-Content -LiteralPath (Join-Path $root 'data/Data/marker.txt')) -eq 'legacy') 'legacy data moved to <root>\data'
    Assert-True (-not (Test-Path -LiteralPath $legacy)) 'legacy folder removed after move'

    # 3. Reinstall keeps data; a different location is refused while installed.
    Set-Content -LiteralPath (Join-Path $root 'data/reinstall.txt') -Value 'still here'
    $code = Invoke-Setup @('--silent', '--no-desktop-shortcut', '--legacy-data-dir', $emptyLegacy, '--log', $log)
    Assert-True ($code -eq 0) "reinstall exits 0 (got $code)"
    Assert-True ((Get-Content -LiteralPath (Join-Path $root 'data/reinstall.txt')) -eq 'still here') 'reinstall kept data'
    Assert-True ((Get-Content -LiteralPath (Join-Path $root 'data/Data/marker.txt')) -eq 'legacy') 'reinstall kept moved data'
    $code = Invoke-Setup @('--silent', '--installto', (Join-Path $WorkDir 'other'), '--legacy-data-dir', $emptyLegacy, '--log', $log)
    Assert-True ($code -eq 1) "install to another folder while installed exits 1 (got $code)"
    Assert-True (@(Get-ChildItem -LiteralPath $WorkDir -Directory | Where-Object Name -like 'app.*').Count -eq 0) 'no stash or setup folders left behind'

    # 4. The installed app uses <root>\data.
    $prevData = $env:CINEGLOSS_DATA_DIR
    try {
        $env:CINEGLOSS_DATA_DIR = $null
        & pwsh -NoProfile -File "$PSScriptRoot/Test-AppStarts.ps1" -Exe (Join-Path $root 'current/CineGloss.exe')
        Assert-True ($LASTEXITCODE -eq 0) 'installed app starts'
    } finally {
        $env:CINEGLOSS_DATA_DIR = $prevData
    }
    Assert-True (Test-Path -LiteralPath (Join-Path $root 'data/Logs')) 'app wrote its logs under <root>\data'

    # 5. Uninstall deletes program and data.
    Uninstall-At $root
    Assert-True (-not (Test-Path -LiteralPath $root)) 'uninstall removed program and data'
    Write-Output 'installer scenarios: ok'
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    if ($log -and (Test-Path -LiteralPath $log)) { Get-Content -LiteralPath $log -Tail 30 | ForEach-Object { [Console]::Error.WriteLine($_) } }
    exit 1
} finally {
    foreach ($r in $roots) { Uninstall-At $r }
}
exit 0
