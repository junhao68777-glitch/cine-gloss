# Run before publishing an Android release.
# The Windows updater only reads the first 10 releases, so the Latest Windows release has to be
# among the first 9 now to stay visible after one more release is added.
[CmdletBinding()]
param(
    # A releases list as returned by the GitHub API; read from GitHub when omitted.
    [string] $ReleasesJson,
    [string] $Repository = 'junhao68777-glitch/cine-gloss'
)

$ErrorActionPreference = 'Stop'
$windowsTag = '^v\d+\.\d+\.\d+$'
# gh writes UTF-8; a Windows console would otherwise decode the release bodies with the ANSI code page.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

try {
    if ($ReleasesJson) {
        $releases = @(Get-Content -LiteralPath $ReleasesJson -Raw -Encoding utf8 | ConvertFrom-Json)
        # A file has no separate "latest" endpoint: take the newest published Windows release in it.
        $latest = $releases | Where-Object { $_.tag_name -cmatch $windowsTag -and -not $_.draft -and -not $_.prerelease } |
            Select-Object -First 1 -ExpandProperty tag_name
    } else {
        $json = gh api "repos/$Repository/releases?per_page=9"
        if ($LASTEXITCODE -ne 0) { throw 'Cannot list the releases.' }
        $releases = @($json | ConvertFrom-Json)
        $latest = gh api "repos/$Repository/releases/latest" --jq .tag_name
        if ($LASTEXITCODE -ne 0) { throw 'Cannot read the latest release.' }
    }
    if ($latest -cnotmatch $windowsTag) { throw "Latest is not a Windows release: '$latest'" }
    $window = @($releases | Select-Object -First 9 | ForEach-Object tag_name)
    $position = [Array]::IndexOf($window, $latest)
    if ($position -lt 0) {
        throw "Publishing would push $latest out of the first 10 releases, so installed Windows apps could no longer update."
    }
    Write-Output "release window: ok ($latest is number $($position + 1))"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

exit 0
