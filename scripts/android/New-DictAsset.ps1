[CmdletBinding()]
param(
    [string] $DepsDir = $env:CINEGLOSS_DEPS_DIR
)

$ErrorActionPreference = 'Stop'

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/../..")
    if ([string]::IsNullOrWhiteSpace($DepsDir)) {
        $DepsDir = Join-Path $repo 'tmp/deps'
    }
    $DepsDir = [IO.Path]::GetFullPath($DepsDir)

    $source = Join-Path $DepsDir 'dict/dict.db'
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Dictionary not found at $source. Run scripts/Build-Dict.ps1 first."
    }

    $outDir = Join-Path $DepsDir 'dict/android'
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null

    $binPath = Join-Path $outDir 'dict.bin'
    $infoPath = Join-Path $outDir 'dict.info'

    $length = (Get-Item -LiteralPath $source).Length
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $stream = [IO.File]::OpenRead($source)
        try {
            $hash = [Convert]::ToHexString($sha.ComputeHash($stream)).ToLowerInvariant()
        } finally {
            $stream.Dispose()
        }
    } finally {
        $sha.Dispose()
    }
    $expectedInfo = "$length $hash"

    if ((Test-Path -LiteralPath $binPath -PathType Leaf) -and
        (Test-Path -LiteralPath $infoPath -PathType Leaf) -and
        ((Get-Content -LiteralPath $infoPath -Raw).Trim() -eq $expectedInfo)) {
        Write-Output 'dict-asset: cached'
        exit 0
    }

    $binPart = "$binPath.part"
    $infoPart = "$infoPath.part"
    try {
        $sourceStream = [IO.File]::OpenRead($source)
        try {
            $destStream = [IO.File]::Create($binPart)
            try {
                $gzip = [System.IO.Compression.GZipStream]::new($destStream, [System.IO.Compression.CompressionLevel]::SmallestSize, $true)
                try {
                    $sourceStream.CopyTo($gzip)
                } finally {
                    $gzip.Dispose()
                }
                $destStream.Flush($true)
            } finally {
                $destStream.Dispose()
            }
        } finally {
            $sourceStream.Dispose()
        }

        [IO.File]::WriteAllText($infoPart, $expectedInfo, [System.Text.UTF8Encoding]::new($false))
        Move-Item -LiteralPath $binPart -Destination $binPath -Force
        Move-Item -LiteralPath $infoPart -Destination $infoPath -Force
    } catch {
        if (Test-Path -LiteralPath $binPart -PathType Leaf) { Remove-Item -LiteralPath $binPart -Force }
        if (Test-Path -LiteralPath $infoPart -PathType Leaf) { Remove-Item -LiteralPath $infoPart -Force }
        throw
    }

    $compressedBytes = (Get-Item -LiteralPath $binPath).Length
    Write-Output "dict-asset: bytes=$compressedBytes raw=$length"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
