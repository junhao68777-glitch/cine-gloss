# Builds the Android package and checks its identity, signature and components.
# The APK only reaches the output directory after every check has passed.
[CmdletBinding(DefaultParameterSetName = 'Build')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Build')]
    [string] $Version,
    [Parameter(Mandatory, ParameterSetName = 'Build')]
    [string] $OutDir,
    [Parameter(ParameterSetName = 'Build')]
    [switch] $AllowDebugKey,
    [Parameter(Mandatory, ParameterSetName = 'Verify')]
    [string] $VerifyOnly
)

$ErrorActionPreference = 'Stop'
# SHA-256 of the release signing certificate; public, and the same for every release.
$releaseCertificate = 'd4b6ad51426cebb3b1377fd795230e812771d88ca195c298b725dc3c300e1b56'
$repo = [IO.Path]::GetFullPath("$PSScriptRoot/../..")
$project = Join-Path $repo 'source/CineGloss.App.Android/CineGloss.App.Android.csproj'
$work = Join-Path $repo 'tmp/android-package'

function Invoke-Tool([string] $Command, [string[]] $Arguments) {
    $output = & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        $output | ForEach-Object { [Console]::Error.WriteLine($_) }
        throw "$(Split-Path -Leaf $Command) failed with exit code $LASTEXITCODE"
    }
    $output
}

try {
    $androidSdk = $env:AndroidSdkDirectory ? $env:AndroidSdkDirectory : $env:ANDROID_HOME
    $javaSdk = @($env:JavaSdkDirectory, $env:JAVA_HOME_21_X64, $env:JAVA_HOME) | Where-Object { $_ } | Select-Object -First 1
    if (-not $androidSdk -or -not $javaSdk) { throw 'Set AndroidSdkDirectory (or ANDROID_HOME) and JavaSdkDirectory (or JAVA_HOME).' }
    $env:JAVA_HOME = $javaSdk
    $properties = @("-p:AndroidSdkDirectory=$androidSdk", "-p:JavaSdkDirectory=$javaSdk")

    if ($PSCmdlet.ParameterSetName -eq 'Build') {
        $out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
        if (Test-Path -LiteralPath $out) {
            Get-ChildItem -LiteralPath $out -File | Where-Object { $_.Name -like 'CineGloss-android-*.apk' -or $_.Name -eq 'SHA256SUMS.txt' } |
                Remove-Item -Force
        }
        $hasKey = $env:CINEGLOSS_ANDROID_KEYSTORE -and $env:CINEGLOSS_ANDROID_KEYPASS_FILE -and
            (Test-Path -LiteralPath $env:CINEGLOSS_ANDROID_KEYSTORE) -and (Test-Path -LiteralPath $env:CINEGLOSS_ANDROID_KEYPASS_FILE)
        if (-not $hasKey -and -not $AllowDebugKey) {
            throw 'The release signing key is missing: set CINEGLOSS_ANDROID_KEYSTORE and CINEGLOSS_ANDROID_KEYPASS_FILE.'
        }
        if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
        Invoke-Tool dotnet (@('build', $project, '-c', 'Release', '--artifacts-path', $work, "-p:Version=$Version", '--nologo') + $properties) | Out-Host
        $apks = @(Get-ChildItem -Path (Join-Path $work 'bin') -Recurse -Filter '*-Signed.apk')
        if ($apks.Count -ne 1) { throw "Expected one signed APK under $work, found $($apks.Count)" }
        $apk = $apks[0].FullName
    } else {
        $apk = (Resolve-Path -LiteralPath $VerifyOnly).ProviderPath
    }

    $buildTools = Get-ChildItem -LiteralPath (Join-Path $androidSdk 'build-tools') -Directory |
        Sort-Object { [version] ($_.Name -replace '-.*$', '') } | Select-Object -Last 1
    if (-not $buildTools) { throw "No build-tools under $androidSdk" }
    $aapt2 = Join-Path $buildTools.FullName ($IsWindows ? 'aapt2.exe' : 'aapt2')
    $apksigner = Join-Path $buildTools.FullName ($IsWindows ? 'apksigner.bat' : 'apksigner')

    $badging = (Invoke-Tool $aapt2 @('dump', 'badging', $apk)) -join "`n"
    if ($badging -notmatch "package: name='([^']+)' versionCode='(\d+)' versionName='([^']+)'") { throw 'Cannot read the package identity.' }
    $name, $code, $versionName = $Matches[1], $Matches[2], $Matches[3]
    if ($name -cne 'com.cinegloss.app') { throw "Unexpected package name: $name" }
    if ($PSCmdlet.ParameterSetName -eq 'Build' -and $versionName -cne $Version) { throw "Unexpected versionName: $versionName, expected $Version" }
    $expectedCode = (Invoke-Tool dotnet (@('msbuild', $project, '-getProperty:ApplicationVersion', "-p:Version=$versionName") + $properties)) -join ''
    if ($code -ne $expectedCode.Trim()) { throw "Unexpected versionCode: $code, expected $expectedCode for $versionName" }
    if ($badging -notmatch "(?m)^native-code: 'arm64-v8a'\s*$") { throw 'The package must contain arm64-v8a only.' }

    $certificates = (Invoke-Tool $apksigner @('verify', '--print-certs', $apk)) -join "`n"
    $digests = @([regex]::Matches($certificates, 'certificate SHA-256 digest: ([0-9a-f]{64})') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
    if ($digests.Count -ne 1) { throw "Expected one signing certificate, found $($digests.Count)" }
    if ($digests[0] -cne $releaseCertificate -and -not $AllowDebugKey) {
        throw "The package is not signed with the release key: certificate SHA-256 $($digests[0]) does not match $releaseCertificate."
    }

    $assets = Join-Path $work 'obj/CineGloss.App.Android/project.assets.json'
    if (-not (Test-Path -LiteralPath $assets)) {
        Invoke-Tool dotnet (@('restore', $project, '--artifacts-path', $work) + $properties) | Out-Host
    }
    & (Join-Path $PSScriptRoot 'Test-Components.ps1') -AssetsFile $assets -Apk $apk
    if ($LASTEXITCODE -ne 0) { throw 'Component check failed.' }

    $size = (Get-Item -LiteralPath $apk).Length
    if ($PSCmdlet.ParameterSetName -eq 'Build') {
        New-Item -ItemType Directory -Path $out -Force | Out-Null
        $file = "CineGloss-android-$Version.apk"
        Copy-Item -LiteralPath $apk -Destination (Join-Path $out $file)
        $hash = (Get-FileHash -LiteralPath (Join-Path $out $file) -Algorithm SHA256).Hash.ToLowerInvariant()
        [IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'), "$hash  $file`n", [Text.UTF8Encoding]::new($false))
        Write-Output "package: $file versionCode=$code size=$size bytes sha256=$hash"
    } else {
        Write-Output "verified: versionName=$versionName versionCode=$code size=$size bytes"
    }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
