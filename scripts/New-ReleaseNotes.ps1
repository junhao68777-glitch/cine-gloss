[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Tag,
    [Parameter(Mandatory)]
    [string] $ReleasesDir,
    [Parameter(Mandatory)]
    [string] $OutFile
)

$ErrorActionPreference = 'Stop'

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/..")
    $releasesFull = (Resolve-Path -LiteralPath $ReleasesDir).ProviderPath
    $files = Get-ChildItem -LiteralPath $releasesFull -File | Sort-Object Name

    $bodyPath = Join-Path $repo "docs/releases/$Tag.md"
    $body = if (Test-Path -LiteralPath $bodyPath -PathType Leaf) {
        # The doc header lines (purpose and date) are for maintainers, not the Release page.
        ((Get-Content -LiteralPath $bodyPath -Encoding UTF8 |
            Where-Object { $_ -notmatch '^(用途|更新)：' }) -join "`n" -replace "`n{3,}", "`n`n").Trim()
    } else {
        '测试版本，仅用于验证发布流程。'
    }

    $sumLines = [System.Collections.Generic.List[string]]::new()
    $tableLines = [System.Collections.Generic.List[string]]::new()
    foreach ($f in $files) {
        $hash = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $sumLines.Add("$hash  $($f.Name)")
        $tableLines.Add("| ``$($f.Name)`` | ``$hash`` |")
    }

    $sumsPath = Join-Path (Split-Path -Parent $releasesFull) 'SHA256SUMS.txt'
    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    [System.IO.File]::WriteAllText($sumsPath, ($sumLines -join "`n") + "`n", $utf8NoBom)

    $notes = @"
$body

## 下载

- ``CineGloss.App-win-Setup.exe``：安装版，可选择安装位置，程序和数据都放在所选文件夹里，能自动更新。
- ``CineGloss.App-win-Portable.zip``：便携版，解压即用，不自动更新。
- 其他文件（``.nupkg``、``releases.win.json`` 等）供自动更新使用，不需要手动下载。

安装包没有数字签名，Windows SmartScreen 可能提示“已保护你的电脑”，点“更多信息 → 仍要运行”。

## SHA-256

| 文件 | SHA-256 |
| --- | --- |
$($tableLines -join "`n")

## 第三方组件与源码

CineGloss 按 MIT 许可证开源。随包的 ``libmpv-2.dll``（mpv v0.42.0 官方 Windows x64 LGPL 构建）按 LGPLv3 分发，可替换为兼容的自建版本；对应源码见 [libmpv-v0.42.0-source](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/libmpv-v0.42.0-source)。全部第三方组件的许可见安装目录里的 ``THIRD-PARTY-NOTICES.md`` 和 ``licenses/``。
"@

    $outDir = Split-Path -Parent $OutFile
    if (-not [string]::IsNullOrWhiteSpace($outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    }
    [System.IO.File]::WriteAllText($OutFile, ($notes -replace "`r`n", "`n") + "`n", $utf8NoBom)
    Write-Output "release notes: $OutFile (SHA256SUMS: $sumsPath)"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
