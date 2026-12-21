param([string]$Root = $env:CINEGLOSS_ANDROID_TOOLCHAIN)

if ([string]::IsNullOrWhiteSpace($Root) -or -not (Test-Path -LiteralPath $Root -PathType Container)) {
    throw 'Set CINEGLOSS_ANDROID_TOOLCHAIN or pass -Root.'
}

$toolchainRoot = (Resolve-Path -LiteralPath $Root).ProviderPath
$signingDirectory = Join-Path $toolchainRoot 'signing'
$keyStorePath = Join-Path $signingDirectory 'cinegloss-release.p12'
$keyPassPath = Join-Path $signingDirectory 'keypass.txt'
$keyToolPath = Join-Path $toolchainRoot 'jdk\bin\keytool.exe'

if (Test-Path -LiteralPath $keyStorePath) {
    throw 'Release key already exists; never regenerate it.'
}
if (Test-Path -LiteralPath $keyPassPath) {
    throw 'Release key passphrase file already exists; refusing to overwrite it.'
}
if (-not (Test-Path -LiteralPath $keyToolPath -PathType Leaf)) {
    throw "keytool not found at '$keyToolPath'."
}

$credential = Read-Host 'Enter a release key passphrase (at least 12 characters)' -AsSecureString
$confirmation = Read-Host 'Confirm the release key passphrase' -AsSecureString
if ($credential.Length -lt 12) {
    throw 'Release key passphrase must contain at least 12 characters.'
}
if ($credential.Length -ne $confirmation.Length) {
    throw 'Passwords do not match.'
}

$passwordPointer = [IntPtr]::Zero
$confirmationPointer = [IntPtr]::Zero
try {
    $passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($credential)
    $confirmationPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirmation)
    $credentialText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer)
    $confirmationText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($confirmationPointer)
    if (-not [string]::Equals($credentialText, $confirmationText, [StringComparison]::Ordinal)) {
        throw 'Passwords do not match.'
    }

    New-Item -ItemType Directory -Force -Path $signingDirectory | Out-Null
    [IO.File]::WriteAllLines($keyPassPath, @($credentialText, $credentialText), [Text.UTF8Encoding]::new($false))
    & $keyToolPath -genkeypair -keystore $keyStorePath -storetype PKCS12 -alias cinegloss -keyalg RSA -keysize 4096 -validity 36500 -dname 'CN=CineGloss' "-storepass:file" $keyPassPath "-keypass:file" $keyPassPath
    if ($LASTEXITCODE -ne 0) {
        Remove-Item -LiteralPath $keyStorePath -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $keyPassPath -Force -ErrorAction SilentlyContinue
        throw "keytool failed with exit code $LASTEXITCODE."
    }
}
catch {
    if (-not (Test-Path -LiteralPath $keyStorePath)) {
        Remove-Item -LiteralPath $keyPassPath -Force -ErrorAction SilentlyContinue
    }
    throw
}
finally {
    if ($passwordPointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer)
    }
    if ($confirmationPointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($confirmationPointer)
    }
    $credentialText = $null
    $confirmationText = $null
}

Write-Output 'Release keystore created.'
Write-Output "[Convert]::ToBase64String([IO.File]::ReadAllBytes('$keyStorePath')) | gh secret set ANDROID_KEYSTORE_BASE64"
Write-Output "Get-Content -Encoding utf8 -TotalCount 1 '$keyPassPath' | gh secret set ANDROID_KEY_PASSWORD"
