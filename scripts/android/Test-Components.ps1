# Checks that everything in the Android package is listed, noticed and licensed.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $AssetsFile,
    [Parameter(Mandatory)]
    [string] $Apk,
    [string] $ManifestPath = (Join-Path $PSScriptRoot 'third-party-components.json'),
    [string] $DotnetRoot = $env:DOTNET_ROOT
)

$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath("$PSScriptRoot/../..")

try {
    $manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding utf8 | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1) {
        throw "Unsupported component manifest schema: $($manifest.schemaVersion)"
    }
    $errors = [Collections.Generic.List[string]]::new()
    function Get-Entries([string] $Property) {
        foreach ($component in $manifest.components) {
            if ($component.PSObject.Properties[$Property]) { $component.$Property }
        }
    }
    function Test-Listed([string[]] $Values, [string[]] $Patterns, [string] $What) {
        foreach ($value in $Values) {
            if (-not ($Patterns | Where-Object { $value -like $_ })) { $errors.Add("Unlisted ${What}: $value") }
        }
        foreach ($pattern in $Patterns) {
            if (-not ($Values | Where-Object { $_ -like $pattern })) { $errors.Add("Listed $What matches nothing: $pattern") }
        }
    }

    # NuGet packages of the Android target.
    $assets = Get-Content -LiteralPath $AssetsFile -Raw -Encoding utf8 | ConvertFrom-Json
    $target = $assets.targets.PSObject.Properties |
        Where-Object { $_.Name -match '^net10\.0-android[\d.]*/android-arm64$' } | Select-Object -First 1
    if (-not $target) { throw "No android-arm64 target in $AssetsFile" }
    $packages = @($target.Value.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' } | ForEach-Object { ($_.Name -split '/')[0] })
    Test-Listed $packages @(Get-Entries 'packages') 'NuGet package'

    # Java libraries referenced by the project.
    [xml] $project = Get-Content -LiteralPath (Join-Path $repo 'source/CineGloss.App.Android/CineGloss.App.Android.csproj') -Raw -Encoding utf8
    $maven = @($project.SelectNodes('//AndroidMavenLibrary') | ForEach-Object { $_.Include })
    Test-Listed $maven @(Get-Entries 'maven') 'Maven library'
    $aars = @($project.SelectNodes('//AndroidLibrary') | ForEach-Object { ($_.Include -split '[\\/]')[-1] })
    Test-Listed $aars @(Get-Entries 'aars') 'Android library'

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Apk).ProviderPath)
    try {
        $entries = @($zip.Entries | ForEach-Object FullName)
    } finally {
        $zip.Dispose()
    }

    # Native libraries, except the ahead-of-time compiled managed assemblies.
    $libraries = @($entries | Where-Object { $_ -like 'lib/arm64-v8a/*.so' } | ForEach-Object { ($_ -split '/')[-1] } |
        Where-Object { $_ -notlike 'libaot-*' })
    Test-Listed $libraries @(Get-Entries 'libraries') 'native library'

    # Every component is named in the notices and its license texts are packaged.
    $notices = Get-Content -LiteralPath (Join-Path $repo 'licenses/android/NOTICES.txt') -Raw -Encoding utf8
    foreach ($component in $manifest.components) {
        if ($notices.IndexOf([string] $component.name, [StringComparison]::Ordinal) -lt 0 -and -not $component.PSObject.Properties['buildOnly']) {
            $errors.Add("Component missing from NOTICES.txt: $($component.name)")
        }
    }
    $index = @(Get-Content -LiteralPath (Join-Path $repo 'licenses/android/index.txt') -Encoding utf8 | Where-Object { $_ })
    foreach ($name in @(Get-Entries 'licenses') + 'NOTICES.txt' + 'index.txt' | Sort-Object -Unique) {
        if ($entries -cnotcontains "assets/licenses/$name") { $errors.Add("License file missing from the APK: $name") }
        if ($name -ne 'index.txt' -and $index -cnotcontains $name) { $errors.Add("License file missing from index.txt: $name") }
    }
    foreach ($name in $index) {
        if ($entries -cnotcontains "assets/licenses/$name") { $errors.Add("index.txt lists a file the APK does not have: $name") }
    }

    # The runtime notices kept in the repository are the ones of the SDK that builds the package.
    if ([string]::IsNullOrWhiteSpace($DotnetRoot)) {
        $DotnetRoot = Split-Path -Parent (Get-Command dotnet).Source
    }
    foreach ($pair in @(
            @('Microsoft.NETCore.App.Runtime.Mono.android-arm64', '10.0.*', 'dotnet-runtime-notices.txt'),
            @('Microsoft.Android.Runtime.Mono.36.android-arm64', '36.*', 'android-runtime-notices.txt'))) {
        $pack, $filter, $copy = $pair
        $latest = Get-ChildItem -LiteralPath (Join-Path $DotnetRoot "packs/$pack") -Directory -Filter $filter |
            Sort-Object { [version] $_.Name } | Select-Object -Last 1
        if (-not $latest) { $errors.Add("Runtime pack not found: $pack $filter"); continue }
        $expected = (Get-Content -LiteralPath (Join-Path $latest.FullName 'THIRD-PARTY-NOTICES.TXT') -Raw) -replace "`r", ''
        $actual = (Get-Content -LiteralPath (Join-Path $repo "licenses/android/$copy") -Raw) -replace "`r", ''
        if ($expected -cne $actual) { $errors.Add("licenses/android/$copy differs from $pack $($latest.Name)") }
    }

    if ($errors.Count -gt 0) {
        foreach ($message in $errors) { [Console]::Error.WriteLine($message) }
        exit 1
    }
    Write-Output "android components: ok ($($packages.Count) packages, $($libraries.Count) native libraries)"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
