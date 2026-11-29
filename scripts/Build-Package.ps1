[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Version,
    [string] $OutDir = "$PSScriptRoot/../tmp/package"
)

$ErrorActionPreference = 'Stop'

function Invoke-Checked([string] $Executable, [string[]] $Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable $($Arguments[0]) exited with code $LASTEXITCODE" }
}

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/..")
    $tmpDir = Join-Path $repo 'tmp'
    $OutDir = [IO.Path]::TrimEndingDirectorySeparator($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir))
    $depsDir = $env:CINEGLOSS_DEPS_DIR
    if ([string]::IsNullOrWhiteSpace($depsDir)) { $depsDir = Join-Path $tmpDir 'deps' }
    $depsDir = [IO.Path]::TrimEndingDirectorySeparator($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($depsDir))
    $pathComparison = [StringComparison]::OrdinalIgnoreCase
    if (-not $OutDir.StartsWith("$tmpDir\", $pathComparison) -or
        $depsDir.Equals($OutDir, $pathComparison) -or $depsDir.StartsWith("$OutDir\", $pathComparison)) {
        throw 'OutDir must be a subdirectory of the repository tmp directory and must not contain the dependency directory.'
    }
    for ($path = $OutDir; $path.Length -ge $tmpDir.Length; $path = Split-Path -Parent $path) {
        $item = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "OutDir cannot traverse a reparse point: $path"
        }
    }
    if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }

    $publish = Join-Path $OutDir 'publish'
    $releases = Join-Path $OutDir 'releases'
    Push-Location -LiteralPath $repo
    try {
        Invoke-Checked pwsh @('-NoProfile', '-File', "$PSScriptRoot/Get-Deps.ps1", '-Purpose', 'runtime', '-OutDir', $depsDir)
        Invoke-Checked pwsh @('-NoProfile', '-File', "$PSScriptRoot/Build-Dict.ps1", '-DepsDir', $depsDir)
        Invoke-Checked dotnet @('publish', 'source/CineGloss.App.Windows', '-c', 'Release', '-r', 'win-x64', '--self-contained', '-o', $publish,
            "-p:CINEGLOSS_DEPS_DIR=$depsDir", "-p:Version=$Version")
        foreach ($name in 'CineGloss.exe', 'libmpv-2.dll', 'dict.db', 'LICENSE', 'THIRD-PARTY-NOTICES.md') {
            if (-not (Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) { throw "Missing published file: $name" }
        }
        Invoke-Checked pwsh @('-NoProfile', '-File', "$PSScriptRoot/Copy-ReleaseLicenses.ps1", '-PublishDir', $publish, '-DepsDir', $depsDir)
        Invoke-Checked pwsh @('-NoProfile', '-File', "$PSScriptRoot/Test-ThirdPartyComponents.ps1", '-PublishDir', $publish)
        foreach ($forbidden in 'Microsoft.ML.OnnxRuntime.dll') {
            $found = Get-ChildItem -LiteralPath $publish -Filter $forbidden -File -ErrorAction SilentlyContinue
            if ($found) {
                throw "Unexpected component binary in publish directory: $($found.Name -join ', ')"
            }
        }
        $installerPublish = Join-Path $OutDir 'installer'
        Invoke-Checked dotnet @('publish', 'source/CineGloss.Installer', '-c', 'Release', '-r', 'win-x64', '--self-contained', '-o', $installerPublish,
            '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true',
            "-p:Version=$Version")
        $installerExe = Join-Path $installerPublish 'CineGloss.Installer.exe'
        if (-not (Test-Path -LiteralPath $installerExe -PathType Leaf)) { throw "Missing installer: $installerExe" }
        Invoke-Checked dotnet @('tool', 'restore')
        $packTemp = Join-Path $OutDir 'work'
        New-Item -ItemType Directory -Path $packTemp | Out-Null
        $previousTemp, $previousTmp = $env:TEMP, $env:TMP
        try {
            $env:TEMP = $env:TMP = $packTemp
            Invoke-Checked dotnet @('vpk', 'pack', '--packId', 'CineGloss.App', '--packTitle', 'CineGloss', '--packVersion', $Version,
                '--packDir', $publish, '--mainExe', 'CineGloss.exe', '--outputDir', $releases,
                '--icon', (Join-Path $repo 'source/CineGloss.App.Windows/Assets/AppIcon.ico'),
                '--runtime', 'win-x64', '--shortcuts', 'StartMenuRoot')
        } finally {
            $env:TEMP, $env:TMP = $previousTemp, $previousTmp
            Remove-Item -LiteralPath $packTemp -Recurse -Force
        }

        # Final Setup.exe = installer + Velopack setup + manifest + trailer ("CGSETUP1", int64 setup length, int64 manifest length).
        $setup = Join-Path $releases 'CineGloss.App-win-Setup.exe'
        $velopackSetup = Join-Path $OutDir 'velopack-setup.exe'
        Move-Item -LiteralPath $setup -Destination $velopackSetup
        $installedBytes = [long](Get-ChildItem -LiteralPath $publish -Recurse -File | Measure-Object -Property Length -Sum).Sum
        $manifest = [Text.Encoding]::UTF8.GetBytes(
            (ConvertTo-Json -Compress ([ordered]@{ schemaVersion = 1; version = $Version; installedBytes = $installedBytes })))
        $output = [IO.File]::Create($setup)
        try {
            foreach ($part in $installerExe, $velopackSetup) {
                $source = [IO.File]::OpenRead($part)
                try { $source.CopyTo($output) } finally { $source.Dispose() }
            }
            $output.Write($manifest, 0, $manifest.Length)
            $trailer = [byte[]]::new(24)
            [Text.Encoding]::ASCII.GetBytes('CGSETUP1').CopyTo($trailer, 0)
            [BitConverter]::GetBytes([long](Get-Item -LiteralPath $velopackSetup).Length).CopyTo($trailer, 8)
            [BitConverter]::GetBytes([long]$manifest.Length).CopyTo($trailer, 16)
            $output.Write($trailer, 0, $trailer.Length)
        } finally {
            $output.Dispose()
        }
        Get-ChildItem -LiteralPath $releases -File | ForEach-Object { Write-Output "$($_.Name) ($($_.Length) bytes)" }
    } finally {
        Pop-Location
    }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
exit 0
