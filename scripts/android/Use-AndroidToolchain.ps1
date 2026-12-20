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
