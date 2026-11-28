[CmdletBinding()]
param(
    [string] $DepsDir = $env:CINEGLOSS_DEPS_DIR,
    [switch] $Force
)

$ErrorActionPreference = 'Stop'

function Get-InputsHash([string] $RepoRoot) {
    $files = [System.Collections.Generic.List[string]]::new()
    $files.Add('scripts/deps.lock.json')
    $files.Add('scripts/Build-Dict.ps1')
    $files.Add('source/CineGloss.Core/Subtitles/CueText.cs')

    $builderDir = Join-Path $RepoRoot 'source/CineGloss.DictBuilder'
    Get-ChildItem -LiteralPath $builderDir -Recurse -File | Where-Object {
        ($_.Extension -eq '.cs' -or $_.Extension -eq '.csproj') -and
        ($_.FullName -notmatch '[\\/](bin|obj)[\\/]')
    } | ForEach-Object {
        $rel = [IO.Path]::GetRelativePath($RepoRoot, $_.FullName).Replace('\', '/')
        $files.Add($rel)
    }

    $lexiconDir = Join-Path $RepoRoot 'source/CineGloss.Core/Lexicon'
    Get-ChildItem -LiteralPath $lexiconDir -Recurse -File -Filter '*.cs' | ForEach-Object {
        $rel = [IO.Path]::GetRelativePath($RepoRoot, $_.FullName).Replace('\', '/')
        $files.Add($rel)
    }

    $sorted = $files | Sort-Object -Unique
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        foreach ($rel in $sorted) {
            $header = [System.Text.Encoding]::UTF8.GetBytes("$rel`n")
            $sha.TransformBlock($header, 0, $header.Length, $null, 0) | Out-Null
            $bytes = [IO.File]::ReadAllBytes((Join-Path $RepoRoot $rel))
            $sha.TransformBlock($bytes, 0, $bytes.Length, $null, 0) | Out-Null
        }
        $sha.TransformFinalBlock([byte[]]::new(0), 0, 0) | Out-Null
        return [Convert]::ToHexString($sha.Hash).ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/..")
    if ([string]::IsNullOrWhiteSpace($DepsDir)) {
        $DepsDir = Join-Path $repo 'tmp/deps'
    }
    $DepsDir = [IO.Path]::GetFullPath($DepsDir)

    & pwsh -NoProfile -File "$PSScriptRoot/Get-Deps.ps1" -Purpose data -OutDir $DepsDir
    if ($LASTEXITCODE -ne 0) {
        throw "Get-Deps.ps1 failed with exit code $LASTEXITCODE"
    }

    $dictDir = Join-Path $DepsDir 'dict'
    New-Item -ItemType Directory -Path $dictDir -Force | Out-Null
    $dbPath = Join-Path $dictDir 'dict.db'
    $partPath = Join-Path $dictDir 'dict.db.part'
    $inputsPath = Join-Path $dictDir '.inputs'

    $hash = Get-InputsHash $repo
    if (-not $Force -and
        (Test-Path -LiteralPath $dbPath -PathType Leaf) -and
        (Test-Path -LiteralPath $inputsPath -PathType Leaf) -and
        ((Get-Content -LiteralPath $inputsPath -Raw).Trim() -eq $hash)) {
        Write-Output 'dict: cached'
    } else {
        if (Test-Path -LiteralPath $partPath -PathType Leaf) {
            Remove-Item -LiteralPath $partPath -Force
        }

        $ecdict = Join-Path $DepsDir 'ecdict/ecdict.csv'
        $britfone = Join-Path $DepsDir 'britfone/britfone.main.3.0.1.csv'
        $cmudict = Join-Path $DepsDir 'cmudict/cmudict.dict'

        Push-Location -LiteralPath $repo
        try {
            & dotnet run --project source/CineGloss.DictBuilder -c Release -- `
                --ecdict $ecdict `
                --britfone $britfone `
                --cmudict $cmudict `
                --out $partPath
            if ($LASTEXITCODE -ne 0) {
                throw "DictBuilder exited with code $LASTEXITCODE"
            }
            Move-Item -LiteralPath $partPath -Destination $dbPath -Force
            Set-Content -LiteralPath $inputsPath -Value $hash -NoNewline
        } catch {
            if (Test-Path -LiteralPath $partPath -PathType Leaf) {
                Remove-Item -LiteralPath $partPath -Force
            }
            throw
        } finally {
            Pop-Location
        }
    }

    $bytes = (Get-Item -LiteralPath $dbPath).Length
    Write-Output "dict.db bytes=$bytes"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
