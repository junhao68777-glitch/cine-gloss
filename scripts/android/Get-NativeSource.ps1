# Downloads and verifies the source of the native libraries in the Android package,
# and writes the files of the source archive release next to it.
[CmdletBinding()]
param(
    [string] $OutDir = (Join-Path $PSScriptRoot '../../tmp/native-source'),
    # Fills in the size and hash of entries that have none yet.
    [switch] $Record,
    [string] $LockFile = (Join-Path $PSScriptRoot 'native-source.lock.json')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$utf8 = [Text.UTF8Encoding]::new($false)

try {
    $lockPath = (Resolve-Path -LiteralPath $LockFile).ProviderPath
    $lock = Get-Content -LiteralPath $lockPath -Raw -Encoding utf8 | ConvertFrom-Json
    if ($lock.schemaVersion -ne 1) { throw "Unsupported source lock schema: $($lock.schemaVersion)" }
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
    $out = (Resolve-Path -LiteralPath $OutDir).ProviderPath
    $lockModified = $false

    foreach ($component in $lock.components) {
        $target = Join-Path $out $component.file
        $unrecorded = $component.size -le 0 -or -not $component.sha256
        if ($unrecorded -and -not $Record) { throw "$($component.name): no size or hash recorded" }
        if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
            $part = "$target.part"
            Invoke-WebRequest -Uri $component.url -OutFile $part -MaximumRedirection 10 -UserAgent 'curl/8.0'
            $magic = [byte[]]::new(2)
            $stream = [IO.File]::OpenRead($part)
            try { $read = $stream.Read($magic, 0, 2) } finally { $stream.Dispose() }
            if ($read -lt 2 -or $magic[0] -ne 0x1f -or $magic[1] -ne 0x8b) {
                Remove-Item -LiteralPath $part -Force
                throw "$($component.name): the download is not a gzip archive"
            }
            Move-Item -LiteralPath $part -Destination $target -Force
        }
        $size = (Get-Item -LiteralPath $target).Length
        $hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($unrecorded) {
            $component.size = $size
            $component.sha256 = $hash
            $lockModified = $true
        } elseif ($size -ne $component.size -or $hash -ne $component.sha256) {
            throw "$($component.name): $target does not match the recorded size and hash"
        }
        Write-Output "$($component.name): ok ($size bytes)"
    }

    if ($lockModified) {
        [IO.File]::WriteAllText($lockPath, (($lock | ConvertTo-Json -Depth 10) -replace "`r`n", "`n") + "`n", $utf8)
        Write-Output 'lockfile: updated'
    }

    $readme = [Collections.Generic.List[string]]::new()
    $readme.Add(@'
# CineGloss 安卓版原生库的对应源码 / Corresponding Source for the Android native libraries

CineGloss 安卓安装包里的 `libffmpegJNI.so`（静态链接 FFmpeg）和 `libass.so` 的对应源码。FFmpeg 和 FriBidi 按 LGPL 2.1 或更高版本分发；可以用修改过的版本按下面的方法重新编译。

Source of `libffmpegJNI.so` (FFmpeg linked statically) and `libass.so` in the CineGloss Android package. FFmpeg and FriBidi are distributed under the LGPL 2.1 or later; modified versions can be rebuilt as follows.

## libffmpegJNI.so

在 Linux 上设置 `ANDROID_HOME`，运行 `build-media3-ffmpeg.sh <输出目录>`。脚本按提交号取 Media3 和 FFmpeg；要用修改过的源码，把脚本里的两次 checkout 换成本页的压缩包解压结果。生成的 AAR 放到仓库依赖目录的 `media3-ffmpeg/`，再构建应用。

## libass.so

1. 解压 `libass-android`，把 `libass-cmake` 解压到它的 `lib_ass/src/main/cpp/libass-cmake/`。
2. 把各组件解压到 `libass-cmake/src/` 下：`ass`、`expat`、`fontconfig`、`freetype`、`fribidi`、`harfbuzz`、`unibreak`。
3. 安装 `gperf gettext autopoint nasm libtool perl`，在 `src/unibreak`、`src/fribidi`、`src/fontconfig` 运行 `NOCONFIGURE=1 ./autogen.sh`，在 `src/ass` 运行 `./autogen.sh`，在 `src/expat/expat` 运行 `./buildconf.sh`。
4. 用 JDK 21 在 libass-android 根目录运行 `./gradlew :lib_ass:assembleRelease`。
'@)
    $readme.Add('')
    $readme.Add('| 组件 / Component | 提交 / Commit | 文件 / File | 许可证 / License |')
    $readme.Add('| --- | --- | --- | --- |')
    foreach ($component in $lock.components) {
        $readme.Add("| [$($component.name)]($($component.repo)) | ``$($component.ref)`` | ``$($component.file)`` | $($component.license) |")
    }
    [IO.File]::WriteAllText((Join-Path $out 'README.md'), (($readme -join "`n") -replace "`r`n", "`n") + "`n", $utf8)
    Copy-Item -LiteralPath $lockPath -Destination (Join-Path $out 'native-source.lock.json') -Force
    # A Windows checkout may have CRLF line endings, which bash cannot run.
    $script = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'build-media3-ffmpeg.sh') -Raw
    [IO.File]::WriteAllText((Join-Path $out 'build-media3-ffmpeg.sh'), ($script -replace "`r`n", "`n"), $utf8)

    $sums = Get-ChildItem -LiteralPath $out -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name |
        ForEach-Object { "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" }
    [IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'), ($sums -join "`n") + "`n", $utf8)
    Write-Output "source archive: $out ($(@(Get-ChildItem -LiteralPath $out -File).Count) files)"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
