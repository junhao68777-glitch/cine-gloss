[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $PublishDir,
    [string] $ManifestPath = (Join-Path $PSScriptRoot 'third-party-components.json')
)

$ErrorActionPreference = 'Stop'

try {
    $repo = [IO.Path]::GetFullPath("$PSScriptRoot/..")
    $publishFull = (Resolve-Path -LiteralPath $PublishDir).ProviderPath
    $manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1) {
        throw "Unsupported component manifest schema: $($manifest.schemaVersion)"
    }

    $depsJsonPath = Join-Path $publishFull 'CineGloss.deps.json'
    if (-not (Test-Path -LiteralPath $depsJsonPath -PathType Leaf)) {
        throw "Missing deps.json: $depsJsonPath"
    }
    $depsJson = Get-Content -LiteralPath $depsJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json

    $noticesPath = Join-Path $repo 'THIRD-PARTY-NOTICES.md'
    $noticesText = Get-Content -LiteralPath $noticesPath -Raw -Encoding UTF8
    $depsLock = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'deps.lock.json') -Raw -Encoding UTF8 | ConvertFrom-Json

    $errors = [System.Collections.Generic.List[string]]::new()

    # Collect package IDs from CineGloss.deps.json
    $packages = [System.Collections.Generic.List[string]]::new()
    foreach ($prop in $depsJson.libraries.PSObject.Properties) {
        if ($prop.Value.type -ne 'package') { continue }
        $slash = $prop.Name.IndexOf('/')
        $pkgId = if ($slash -ge 0) { $prop.Name.Substring(0, $slash) } else { $prop.Name }
        $packages.Add($pkgId)
    }

    # 1. Check every NuGet component pattern matches at least one package, and every package is covered
    $allPatterns = [System.Collections.Generic.List[string]]::new()
    foreach ($comp in $manifest.components) {
        if ($comp.kind -eq 'nuget') {
            foreach ($pat in $comp.packages) {
                $allPatterns.Add([string]$pat)
                $matched = $packages | Where-Object { $_ -like $pat }
                if (-not $matched) {
                    $errors.Add("Manifest NuGet component '$($comp.name)' pattern '$pat' matched no package in CineGloss.deps.json")
                }
            }
        }
    }

    foreach ($pkg in $packages) {
        $covered = $false
        foreach ($pat in $allPatterns) {
            if ($pkg -like $pat) { $covered = $true; break }
        }
        if (-not $covered) {
            $errors.Add("Uncovered NuGet package in CineGloss.deps.json: $pkg")
        }
    }

    # 2. Check every component name appears in THIRD-PARTY-NOTICES.md
    $componentNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($comp in $manifest.components) {
        [void]$componentNames.Add([string]$comp.name)
        if ($noticesText.IndexOf([string]$comp.name, [System.StringComparison]::Ordinal) -lt 0) {
            $errors.Add("Component '$($comp.name)' is missing from THIRD-PARTY-NOTICES.md")
        }
    }

    # 3. Check section 3 table rows in THIRD-PARTY-NOTICES.md correspond to manifest component names
    $lines = $noticesText -split "`r?`n"
    $inSection3 = $false
    foreach ($line in $lines) {
        if ($line -match '^## 3\.') { $inSection3 = $true; continue }
        if ($inSection3 -and $line -match '^## ') { break }
        if ($inSection3 -and $line -match '^\|\s*([^|]+?)\s*\|') {
            $cell = $Matches[1].Trim()
            if ($cell -eq '组件' -or $cell -match '^-+$') { continue }
            if (-not $componentNames.Contains($cell)) {
                $errors.Add("Section 3 row '$cell' in THIRD-PARTY-NOTICES.md is not in third-party-components.json")
            }
        }
    }

    # 4. Check deps-lock versions appear in THIRD-PARTY-NOTICES.md
    foreach ($comp in $manifest.components) {
        if ($comp.kind -eq 'deps-lock') {
            $dep = $depsLock.deps | Where-Object { $_.name -eq $comp.lock } | Select-Object -First 1
            if (-not $dep) {
                $errors.Add("deps.lock.json entry not found for component '$($comp.name)' (lock=$($comp.lock))")
                continue
            }
            $ver = [string]$dep.version
            $at = $ver.IndexOf('@')
            if ($at -ge 0) { $ver = $ver.Substring(0, $at) }
            if ($noticesText.IndexOf($ver, [System.StringComparison]::Ordinal) -lt 0) {
                $errors.Add("deps.lock.json version '$ver' for '$($comp.name)' is missing from THIRD-PARTY-NOTICES.md")
            }
        }
    }

    # 5. Check all listed license files exist in PublishDir
    foreach ($comp in $manifest.components) {
        if ($comp.PSObject.Properties['licenses'] -and $comp.licenses) {
            foreach ($rel in $comp.licenses) {
                $full = Join-Path $publishFull ([string]$rel)
                if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
                    $errors.Add("Missing license file for '$($comp.name)': $rel")
                }
            }
        }
    }

    if ($errors.Count -gt 0) {
        foreach ($e in $errors) {
            [Console]::Error.WriteLine($e)
        }
        exit 1
    }

    Write-Output "third-party-components: ok ($($packages.Count) packages, $($manifest.components.Count) components)"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
