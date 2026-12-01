[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $PublishDir,
    [Parameter(Mandatory)]
    [string] $DepsDir
)

$ErrorActionPreference = 'Stop'

function Copy-RequiredFile([string] $Source, [string] $Destination) {
    if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
        throw "Required license file not found: $Source"
    }
    $destDir = Split-Path -Parent $Destination
    if (-not [string]::IsNullOrWhiteSpace($destDir)) {
        New-Item -ItemType Directory -Path $destDir -Force | Out-Null
    }
    Copy-Item -LiteralPath $Source -Destination $Destination -Force
}

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/..")
    $publishFull = (Resolve-Path -LiteralPath $PublishDir).ProviderPath
    $depsFull = (Resolve-Path -LiteralPath $DepsDir).ProviderPath
    $licensesOut = Join-Path $publishFull 'licenses'
    if (Test-Path -LiteralPath $licensesOut) {
        Remove-Item -LiteralPath $licensesOut -Recurse -Force
    }
    New-Item -ItemType Directory -Path $licensesOut -Force | Out-Null

    # 1. Static full-text licenses from repo licenses/
    $repoLicenses = Join-Path $repo 'licenses'
    foreach ($name in 'LGPL-3.0.txt', 'GPL-3.0.txt', 'Apache-2.0.txt') {
        Copy-RequiredFile (Join-Path $repoLicenses $name) (Join-Path $licensesOut $name)
    }

    # 2. Read CineGloss.deps.json and locate NuGet global-packages
    $depsJsonPath = Join-Path $publishFull 'CineGloss.deps.json'
    if (-not (Test-Path -LiteralPath $depsJsonPath -PathType Leaf)) {
        throw "Missing deps.json: $depsJsonPath"
    }
    $depsJson = Get-Content -LiteralPath $depsJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json

    $localsOutput = & dotnet nuget locals global-packages --list
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet nuget locals failed with exit code $LASTEXITCODE"
    }
    $nugetRoot = $null
    foreach ($line in $localsOutput) {
        if ($line -match 'global-packages:\s*(.+)$') {
            $nugetRoot = $Matches[1].Trim()
            break
        }
    }
    if ([string]::IsNullOrWhiteSpace($nugetRoot) -or -not (Test-Path -LiteralPath $nugetRoot -PathType Container)) {
        throw "NuGet global-packages directory not found: $nugetRoot"
    }

    $libraries = $depsJson.libraries.PSObject.Properties
    $wasdkPackages = @()
    $webview2Ver = $null
    $dotnetRuntimeVer = $null

    foreach ($prop in $libraries) {
        $libName = $prop.Name
        $libType = $prop.Value.type
        $slash = $libName.IndexOf('/')
        if ($slash -lt 0) { continue }
        $pkgId = $libName.Substring(0, $slash)
        $pkgVer = $libName.Substring($slash + 1)

        if ($libType -eq 'package') {
            if ($pkgId -like 'Microsoft.WindowsAppSDK*') {
                $wasdkPackages += [pscustomobject]@{ Id = $pkgId; Version = $pkgVer }
            }
            if ($pkgId -eq 'Microsoft.Web.WebView2') {
                $webview2Ver = $pkgVer
            }
        } elseif ($libType -eq 'runtimepack' -and $pkgId -eq 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64') {
            $dotnetRuntimeVer = $pkgVer
        }
    }

    # 3. Windows App SDK license(s)
    $wasdkRuntime = $wasdkPackages | Where-Object { $_.Id -eq 'Microsoft.WindowsAppSDK.Runtime' } | Select-Object -First 1
    if (-not $wasdkRuntime) {
        $wasdkRuntime = $wasdkPackages | Where-Object { $_.Id -eq 'Microsoft.WindowsAppSDK.WinUI' } | Select-Object -First 1
    }
    if (-not $wasdkRuntime) {
        $wasdkRuntime = $wasdkPackages | Select-Object -First 1
    }
    if (-not $wasdkRuntime) {
        throw 'No Microsoft.WindowsAppSDK* package found in CineGloss.deps.json'
    }
    $baseWasdkLicense = Join-Path $nugetRoot "$($wasdkRuntime.Id.ToLowerInvariant())/$($wasdkRuntime.Version)/license.txt"
    $destWasdkLicense = Join-Path $licensesOut 'WindowsAppSDK-LICENSE.txt'
    Copy-RequiredFile $baseWasdkLicense $destWasdkLicense
    $baseWasdkHash = (Get-FileHash -LiteralPath $destWasdkLicense -Algorithm SHA256).Hash

    foreach ($pkg in $wasdkPackages) {
        if ($pkg.Id -eq $wasdkRuntime.Id) { continue }
        $candidate = Join-Path $nugetRoot "$($pkg.Id.ToLowerInvariant())/$($pkg.Version)/license.txt"
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            $hash = (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash
            if ($hash -ne $baseWasdkHash) {
                Copy-RequiredFile $candidate (Join-Path $licensesOut "$($pkg.Id)-LICENSE.txt")
            }
        }
    }

    # 4. WebView2 license
    if ([string]::IsNullOrWhiteSpace($webview2Ver)) {
        throw 'Microsoft.Web.WebView2 package not found in CineGloss.deps.json'
    }
    $webview2Lic = Join-Path $nugetRoot "microsoft.web.webview2/$webview2Ver/LICENSE.txt"
    Copy-RequiredFile $webview2Lic (Join-Path $licensesOut 'WebView2-LICENSE.txt')

    # 5. .NET runtime third-party notices
    if ([string]::IsNullOrWhiteSpace($dotnetRuntimeVer)) {
        throw 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64 not found in CineGloss.deps.json'
    }
    $dotnetLic = Join-Path $nugetRoot "microsoft.netcore.app.runtime.win-x64/$dotnetRuntimeVer/THIRD-PARTY-NOTICES.TXT"
    Copy-RequiredFile $dotnetLic (Join-Path $licensesOut 'dotnet-THIRD-PARTY-NOTICES.txt')

    # 6. libmpv original license
    $libmpvLic = Join-Path $depsFull 'libmpv/extracted/LICENSE.LGPL'
    Copy-RequiredFile $libmpvLic (Join-Path $licensesOut 'libmpv/LICENSE.LGPL')

    # 7. Bundled fonts (SIL OFL 1.1; each file carries its own copyright line)
    Copy-RequiredFile (Join-Path $depsFull 'inter/extracted/LICENSE.txt') (Join-Path $licensesOut 'fonts/Inter-OFL.txt')
    Copy-RequiredFile (Join-Path $depsFull 'noto-sans-sc-license/OFL.txt') (Join-Path $licensesOut 'fonts/NotoSansSC-OFL.txt')

    Write-Output "licenses: assembled in $licensesOut"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
