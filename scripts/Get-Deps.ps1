[CmdletBinding()]
param(
    [string[]] $Name,
    [ValidateSet('runtime', 'data', 'devtool', 'android')]
    [string[]] $Purpose,
    [string] $LockFile = "$PSScriptRoot/deps.lock.json",
    [string] $OutDir = $env:CINEGLOSS_DEPS_DIR
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

try {
    if ([string]::IsNullOrWhiteSpace($OutDir)) {
        $OutDir = "$PSScriptRoot/../tmp/deps"
    }

    $lock = Get-Content -LiteralPath $LockFile -Raw | ConvertFrom-Json
    if ($lock.schemaVersion -ne 1) {
        throw "Unsupported dependency lock schema: $($lock.schemaVersion)"
    }

    foreach ($requested in $Name) {
        if ($requested -notin $lock.deps.name) {
            throw "Unknown dependency: $requested"
        }
    }

    foreach ($dep in $lock.deps) {
        if (($Name -and $dep.name -notin $Name) -or ($Purpose -and $dep.purpose -notin $Purpose)) {
            continue
        }

        $directory = Join-Path $OutDir $dep.name
        $url = [uri]$dep.url
        $target = Join-Path $directory $url.Segments[-1]
        $part = "$target.part"
        New-Item -ItemType Directory -Path $directory -Force | Out-Null

        if ((Test-Path -LiteralPath $target -PathType Leaf) -and
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $dep.sha256) {
            Write-Output "$($dep.name): cached"
        } else {
            if (Test-Path -LiteralPath $target -PathType Leaf) {
                Remove-Item -LiteralPath $target -Force
            }

            try {
                Invoke-WebRequest -Uri $url -OutFile $part
                $size = (Get-Item -LiteralPath $part).Length
                if ($size -ne $dep.size) {
                    throw "Size mismatch for $($dep.name): expected $($dep.size), got $size"
                }
                $hash = (Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash
                if ($hash -ne $dep.sha256) {
                    throw "SHA-256 mismatch for $($dep.name): expected $($dep.sha256), got $hash"
                }
                Move-Item -LiteralPath $part -Destination $target
            } finally {
                if (Test-Path -LiteralPath $part -PathType Leaf) {
                    Remove-Item -LiteralPath $part -Force
                }
            }
            Write-Output "$($dep.name): downloaded"
        }

        if ($dep.archive -eq 'zip') {
            $extracted = Join-Path $directory 'extracted'
            $stamp = Join-Path $extracted '.sha256'
            if ((Test-Path -LiteralPath $stamp -PathType Leaf) -and
                (Get-Content -LiteralPath $stamp -Raw).Trim() -eq $dep.sha256) {
                continue
            }

            if (Test-Path -LiteralPath $extracted) {
                Remove-Item -LiteralPath $extracted -Recurse -Force
            }
            Expand-Archive -LiteralPath $target -DestinationPath $extracted
            Set-Content -LiteralPath $stamp -Value $dep.sha256
        }
    }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
