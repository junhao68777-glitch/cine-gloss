[CmdletBinding()]
param(
    [string] $OutDir = (Join-Path $PSScriptRoot '..\tmp\m7-libmpv\sources'),
    [string] $Dll,
    [switch] $Record,
    [string] $LockFile = (Join-Path $PSScriptRoot 'libmpv-source.lock.json')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

try {
    $lockPath = (Resolve-Path -LiteralPath $LockFile).ProviderPath
    $lock = Get-Content -LiteralPath $lockPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($lock.schemaVersion -ne 1) {
        throw "Unsupported libmpv source lock schema: $($lock.schemaVersion)"
    }

    if (-not [string]::IsNullOrWhiteSpace($Dll)) {
        $dllPath = (Resolve-Path -LiteralPath $Dll).ProviderPath
        $bytes = [System.IO.File]::ReadAllBytes($dllPath)
        $text = [System.Text.Encoding]::GetEncoding('iso-8859-1').GetString($bytes)
        $idx = $text.IndexOf('--prefix=/opt/ffbuild', [System.StringComparison]::Ordinal)
        if ($idx -lt 0) {
            throw "FFmpeg configure string not found in $dllPath"
        }
        $end = $text.IndexOf([char]0, $idx)
        if ($end -lt 0) {
            $end = $text.Length
        }
        $cfg = $text.Substring($idx, $end - $idx)

        $enabled = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        foreach ($tok in ($cfg -split '\s+')) {
            if ($tok -match '^--enable-(.+)$') {
                [void]$enabled.Add($Matches[1])
            } elseif ($tok -match '^--disable-(.+)$') {
                [void]$enabled.Remove($Matches[1])
            }
        }

        $ignored = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        foreach ($item in $lock.configureIgnore) {
            [void]$ignored.Add([string]$item)
        }

        $covered = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        foreach ($comp in $lock.components) {
            foreach ($flag in $comp.ffmpegFlags) {
                [void]$covered.Add([string]$flag)
            }
        }

        $missing = [System.Collections.Generic.List[string]]::new()
        foreach ($flag in ($enabled | Sort-Object)) {
            if (-not $ignored.Contains($flag) -and -not $covered.Contains($flag)) {
                $missing.Add($flag)
            }
        }

        if ($missing.Count -gt 0) {
            foreach ($m in $missing) {
                Write-Output "missing $m"
            }
            exit 1
        }
        Write-Output "coverage: ok ($($enabled.Count) enabled, $($ignored.Count) ignored, $($covered.Count) covered)"
    }

    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
    $outDirFull = (Resolve-Path -LiteralPath $OutDir).ProviderPath

    $lockModified = $false
    $maxSingleBytes = 2L * 1024L * 1024L * 1024L

    foreach ($comp in $lock.components) {
        $target = Join-Path $outDirFull $comp.file
        $part = "$target.part"
        $needsRecord = $Record -and (($comp.size -le 0) -or [string]::IsNullOrWhiteSpace([string]$comp.sha256))

        if (-not $needsRecord -and (Test-Path -LiteralPath $target -PathType Leaf)) {
            $existingSize = (Get-Item -LiteralPath $target).Length
            $existingHash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($existingSize -eq [long]$comp.size -and $existingHash -eq ([string]$comp.sha256).ToLowerInvariant()) {
                Write-Output "$($comp.name): skipped"
                continue
            }
        }

        if ($needsRecord -and (Test-Path -LiteralPath $target -PathType Leaf)) {
            $size = (Get-Item -LiteralPath $target).Length
            if ($size -gt $maxSingleBytes) {
                throw "$($comp.name): file exceeds 2 GiB ($size bytes)"
            }
            $hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
            $comp.size = [long]$size
            $comp.sha256 = $hash
            $lockModified = $true
            Write-Output "$($comp.name): recorded existing ($size bytes)"
            continue
        }

        if (Test-Path -LiteralPath $part -PathType Leaf) {
            Remove-Item -LiteralPath $part -Force
        }

        try {
            Invoke-WebRequest -Uri $comp.url -OutFile $part -MaximumRedirection 10 -UserAgent 'curl/8.0'
            $size = (Get-Item -LiteralPath $part).Length
            if ($size -le 0) {
                throw "$($comp.name): downloaded file is empty"
            }
            if ($size -gt $maxSingleBytes) {
                throw "$($comp.name): downloaded file exceeds 2 GiB ($size bytes)"
            }
            if ($comp.file.EndsWith('.tar.gz', [System.StringComparison]::OrdinalIgnoreCase)) {
                $magic = [byte[]]::new(2)
                $fs = [System.IO.File]::OpenRead($part)
                try { $read = $fs.Read($magic, 0, 2) } finally { $fs.Close() }
                if ($read -lt 2 -or $magic[0] -ne 0x1f -or $magic[1] -ne 0x8b) {
                    throw "$($comp.name): downloaded file is not a valid gzip archive (possibly HTML challenge)"
                }
            }
            $hash = (Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash.ToLowerInvariant()

            if ($needsRecord) {
                $comp.size = [long]$size
                $comp.sha256 = $hash
                $lockModified = $true
            } else {
                if ($size -ne [long]$comp.size) {
                    throw "$($comp.name): size mismatch (expected $($comp.size), got $size)"
                }
                if ($hash -ne ([string]$comp.sha256).ToLowerInvariant()) {
                    throw "$($comp.name): SHA-256 mismatch (expected $($comp.sha256), got $hash)"
                }
            }

            if (Test-Path -LiteralPath $target -PathType Leaf) {
                Remove-Item -LiteralPath $target -Force
            }
            Move-Item -LiteralPath $part -Destination $target
            Write-Output "$($comp.name): downloaded ($size bytes)"
        } finally {
            if (Test-Path -LiteralPath $part -PathType Leaf) {
                Remove-Item -LiteralPath $part -Force
            }
        }
    }

    if ($lockModified) {
        $json = $lock | ConvertTo-Json -Depth 10
        $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
        [System.IO.File]::WriteAllText($lockPath, ($json -replace "`r`n", "`n") + "`n", $utf8NoBom)
        Write-Output "lockfile: updated"
    }

    $readmeLines = [System.Collections.Generic.List[string]]::new()
    $readmeLines.Add('# libmpv v0.42.0 对应源码 / Corresponding Source for libmpv v0.42.0')
    $readmeLines.Add('')
    $readmeLines.Add("这些文件是 CineGloss 随包分发的 ``libmpv-2.dll``（mpv $($lock.libmpv.version) 官方 Windows x64 LGPL 构建，资产 ``$($lock.libmpv.asset)``，SHA-256 ``$($lock.libmpv.sha256)``）的对应源码。构建方法：在 ``$($lock.build.image)`` 容器里运行 mpv 仓库 ``$($lock.build.script)``。")
    $readmeLines.Add('')
    $readmeLines.Add("These archives are the corresponding source for the ``libmpv-2.dll`` bundled with CineGloss (official mpv $($lock.libmpv.version) Windows x64 LGPL build, asset ``$($lock.libmpv.asset)``, SHA-256 ``$($lock.libmpv.sha256)``). Build method: run ``$($lock.build.script)`` from the mpv repository inside the ``$($lock.build.image)`` container image.")
    $readmeLines.Add('')
    $readmeLines.Add('| 组件 / Component | 版本或提交 / Ref | 文件 / File | 许可证 / License | 依据 / Evidence |')
    $readmeLines.Add('| --- | --- | --- | --- | --- |')
    foreach ($comp in $lock.components) {
        $readmeLines.Add("| $($comp.name) | ``$($comp.ref)`` | ``$($comp.file)`` | $($comp.license) | $($comp.evidence) |")
    }
    $readmeLines.Add('')

    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    [System.IO.File]::WriteAllText((Join-Path $outDirFull 'README.md'), ($readmeLines -join "`n"), $utf8NoBom)
    Copy-Item -LiteralPath $lockPath -Destination (Join-Path $outDirFull 'libmpv-source.lock.json') -Force

    $allFiles = Get-ChildItem -LiteralPath $outDirFull -File
    $totalBytes = ($allFiles | Measure-Object -Property Length -Sum).Sum
    Write-Output "total: $($allFiles.Count) files, $totalBytes bytes"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
