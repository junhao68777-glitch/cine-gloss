param([string]$Root = $env:CINEGLOSS_ANDROID_TOOLCHAIN)

if ([string]::IsNullOrWhiteSpace($Root) -or -not (Test-Path -LiteralPath $Root -PathType Container)) {
    throw 'Set CINEGLOSS_ANDROID_TOOLCHAIN or pass -Root.'
}

$toolchainRoot = (Resolve-Path -LiteralPath $Root).ProviderPath
$env:DOTNET_ROOT = Join-Path $toolchainRoot 'dotnet'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_HOME = Join-Path $toolchainRoot 'cli-home'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:AndroidSdkDirectory = Join-Path $toolchainRoot 'android-sdk'
$env:JavaSdkDirectory = Join-Path $toolchainRoot 'jdk'
$env:PATH = @($env:DOTNET_ROOT, (Join-Path $env:AndroidSdkDirectory 'platform-tools'), $env:PATH) -join [IO.Path]::PathSeparator
$env:NUGET_PACKAGES = Join-Path $toolchainRoot 'nuget'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $toolchainRoot 'nuget-http-cache'
$env:ANDROID_USER_HOME = Join-Path $toolchainRoot 'android-user'
$env:AppSettingsDirectory = $env:ANDROID_USER_HOME
$env:TEMP = Join-Path $toolchainRoot 'temp'
$env:TMP = $env:TEMP
$env:NUGET_SCRATCH = Join-Path $env:TEMP 'nuget'
New-Item -ItemType Directory -Force -Path $env:TEMP, $env:ANDROID_USER_HOME | Out-Null

$signing = Join-Path $toolchainRoot 'signing'
$keyStore = Join-Path $signing 'cinegloss-release.p12'
$keyPassFile = Join-Path $signing 'keypass.txt'
if ((Test-Path -LiteralPath $keyStore -PathType Leaf) -and (Test-Path -LiteralPath $keyPassFile -PathType Leaf)) {
    $env:CINEGLOSS_ANDROID_KEYSTORE = $keyStore
    $env:CINEGLOSS_ANDROID_KEYPASS_FILE = $keyPassFile
}
else {
    $env:CINEGLOSS_ANDROID_KEYSTORE = $null
    $env:CINEGLOSS_ANDROID_KEYPASS_FILE = $null
    Write-Output 'Android release key not found; builds use the debug key.'
}
