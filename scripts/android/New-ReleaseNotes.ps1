# Writes the body of an Android release page.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Tag,
    [Parameter(Mandatory)]
    [string] $PackageDir,
    [Parameter(Mandatory)]
    [string] $OutFile
)

$ErrorActionPreference = 'Stop'

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/../..")
    $apks = @(Get-ChildItem -LiteralPath $PackageDir -File -Filter '*.apk' | Sort-Object Name)
    if ($apks.Count -eq 0) { throw "No APK in $PackageDir" }

    $bodyPath = Join-Path $repo "docs/releases/$Tag.md"
    $body = if (Test-Path -LiteralPath $bodyPath -PathType Leaf) {
        # The doc header lines (purpose and date) are for maintainers, not the Release page.
        ((Get-Content -LiteralPath $bodyPath -Encoding utf8 |
            Where-Object { $_ -notmatch '^(用途|更新)：' }) -join "`n" -replace "`n{3,}", "`n`n").Trim()
    } else {
        '测试版本，仅用于验证发布流程。'
    }

    $rows = foreach ($apk in $apks) {
        "| ``$($apk.Name)`` | ``$((Get-FileHash -LiteralPath $apk.FullName -Algorithm SHA256).Hash.ToLowerInvariant())`` |"
    }

    $notes = @"
$body

## 下载和安装

- 需要 Android 13 或更高版本、64 位 ARM 手机或平板。
- 用浏览器下载 APK 后点开安装；系统可能要求先允许浏览器安装应用。

## SHA-256

| 文件 | SHA-256 |
| --- | --- |
$($rows -join "`n")

## 第三方组件与源码

CineGloss 按 MIT 许可证开源。安装包里第三方组件的许可见应用内“设置 → 关于 → 开源许可”，清单见 [licenses/android/NOTICES.txt](https://github.com/junhao68777-glitch/cine-gloss/blob/$Tag/licenses/android/NOTICES.txt)。FFmpeg 和 ``libass.so`` 的对应源码见 [android-native-source-r1](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/android-native-source-r1)。
"@

    $outDir = Split-Path -Parent $OutFile
    if (-not [string]::IsNullOrWhiteSpace($outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    }
    $path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutFile)
    [IO.File]::WriteAllText($path, ($notes -replace "`r`n", "`n") + "`n", [Text.UTF8Encoding]::new($false))
    Write-Output "release notes: $path"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
