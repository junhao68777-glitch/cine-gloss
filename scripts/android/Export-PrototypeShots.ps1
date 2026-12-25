<#
.SYNOPSIS
Exports reference screenshots of the Android prototype at device size (1 CSS px = 1 dp).

.DESCRIPTION
Opens docs/product-design/prototypes/android.html in headless Edge or Chrome with the
"#shot&..." hash, which hides the prototype toolbar and draws only the device screen.
Phone and tablet portrait sizes default to the prototype frames (400x888, 800x1280); pass the
devices' real dp sizes (wm size / density * 160) to match them. Landscape swaps width and height.
Output goes to tmp/ by default.

.EXAMPLE
pwsh scripts/android/Export-PrototypeShots.ps1
pwsh scripts/android/Export-PrototypeShots.ps1 -Phone 412x915 -Tablet 800x1280 -Font noto -OutDir tmp/android-ref-noto
#>
param(
    [ValidateSet('sys', 'noto')] [string] $Font = 'sys',
    [string] $OutDir = 'tmp/android-ref',
    [ValidatePattern('^\d+x\d+$')] [string] $Phone = '400x888',
    [ValidatePattern('^\d+x\d+$')] [string] $Tablet = '800x1280',
    [string[]] $Only
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$page = Join-Path $root 'docs/product-design/prototypes/android.html'
$browser = @(
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $browser) { throw 'Edge or Chrome not found.' }

$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
New-Item -ItemType Directory -Force $out | Out-Null
$profileDir = Join-Path $root 'tmp/android-ref-profile'

$pw, $ph = $Phone.Split('x') | ForEach-Object { [int]$_ }
$tw, $th = $Tablet.Split('x') | ForEach-Object { [int]$_ }
# name, hash state (without shot and font), width, height
$shots = @(
    @('phone-play', 'scene=play&dev=phone', $pw, $ph),
    @('phone-play-land', 'scene=play&dev=phone&land=true', $ph, $pw),
    @('phone-a2', 'scene=play&dev=phone&ai=false&tr=none&pct=0', $pw, $ph),
    @('phone-a2-land', 'scene=play&dev=phone&land=true&ai=false&tr=none&pct=0', $ph, $pw),
    @('phone-open', 'scene=play&dev=phone&ai=false&open=wait', $pw, $ph),
    @('phone-open-slow-land', 'scene=play&dev=phone&land=true&ai=false&open=slow', $ph, $pw),
    @('phone-sub-load', 'scene=play&dev=phone&ai=false&sub=load', $pw, $ph),
    @('phone-sub-load-land', 'scene=play&dev=phone&land=true&ai=false&sub=load', $ph, $pw),
    @('phone-sub-fail', 'scene=play&dev=phone&ai=false&sub=fail', $pw, $ph),
    @('phone-sub-fail-land', 'scene=play&dev=phone&land=true&ai=false&sub=fail', $ph, $pw),
    @('phone-sub-none', 'scene=play&dev=phone&ai=false&sub=none', $pw, $ph),
    @('phone-sub-zh', 'scene=play&dev=phone&ai=false&sub=zh', $pw, $ph),
    @('phone-track-menu', 'scene=play&dev=phone&ai=false&menu=track', $pw, $ph),
    @('phone-track-menu-land', 'scene=play&dev=phone&land=true&ai=false&sub=ass&menu=track', $ph, $pw),
    @('phone-track-menu-long-land', 'scene=play&dev=phone&land=true&ai=false&menu=track', $ph, $pw),
    @('phone-speed-menu', 'scene=play&dev=phone&ai=false&menu=speed', $pw, $ph),
    @('phone-panel-land', 'scene=play&dev=phone&land=true&ai=false&panel=list', $ph, $pw),
    @('phone-set-play', 'scene=set&dev=phone&sgroup=play', $pw, $ph),
    @('phone-set-sub', 'scene=set&dev=phone&sgroup=sub&ai=false', $pw, $ph),
    @('phone-set-sub-menu', 'scene=set&dev=phone&sgroup=sub&ai=false&opt=size', $pw, $ph),
    @('phone-set-dict', 'scene=set&dev=phone&sgroup=dict', $pw, $ph),
    @('phone-card', 'scene=play&dev=phone&ai=false&word=put', $pw, $ph),
    @('phone-card-land', 'scene=play&dev=phone&land=true&ai=false&word=put', $ph, $pw),
    @('tablet-a2', 'scene=play&dev=tablet&ai=false&tr=none&pct=0', $tw, $th),
    @('tablet-card', 'scene=play&dev=tablet&ai=false&word=put', $tw, $th),
    @('tablet-card-land', 'scene=play&dev=tablet&land=true&ai=false&word=put', $th, $tw),
    @('tablet-set-dict', 'scene=set&dev=tablet&sgroup=dict&land=true', $th, $tw),
    @('tablet-track-menu', 'scene=play&dev=tablet&ai=false&menu=track', $tw, $th),
    @('tablet-sub-fail', 'scene=play&dev=tablet&ai=false&sub=fail', $tw, $th),
    @('tablet-panel-land', 'scene=play&dev=tablet&land=true&ai=false&panel=list', $th, $tw),
    @('tablet-set-sub', 'scene=set&dev=tablet&sgroup=sub&ai=false&land=true', $th, $tw),
    @('phone-tr-none', 'scene=play&dev=phone&panel=tr&tr=none', $pw, $ph),
    @('phone-tr-ctx', 'scene=play&dev=phone&panel=tr&tr=ctx', $pw, $ph),
    @('phone-tr-run', 'scene=play&dev=phone&panel=tr&tr=run', $pw, $ph),
    @('phone-tr-queue', 'scene=play&dev=phone&panel=tr&tr=queue', $pw, $ph),
    @('phone-tr-net', 'scene=play&dev=phone&panel=tr&tr=net', $pw, $ph),
    @('phone-tr-wifi', 'scene=play&dev=phone&panel=tr&tr=wifi', $pw, $ph),
    @('phone-tr-stop', 'scene=play&dev=phone&panel=tr&tr=stop', $pw, $ph),
    @('phone-tr-fail', 'scene=play&dev=phone&panel=tr&tr=fail', $pw, $ph),
    @('phone-tr-cfg', 'scene=play&dev=phone&panel=tr&tr=cfg', $pw, $ph),
    @('phone-tr-done', 'scene=play&dev=phone&panel=tr&tr=done', $pw, $ph),
    @('phone-tr-old', 'scene=play&dev=phone&panel=tr&tr=old', $pw, $ph),
    @('phone-tr-nokey', 'scene=play&dev=phone&panel=tr&tr=nokey', $pw, $ph),
    @('phone-tr-batch', 'scene=play&dev=phone&panel=tr&tr=fail&psc=620', $pw, $ph),
    @('phone-tr-background', 'scene=play&dev=phone&panel=tr&tr=done&bg=true&psc=420', $pw, $ph),
    @('phone-tr-land', 'scene=play&dev=phone&land=true&panel=tr&tr=run', $ph, $pw),
    @('phone-tr-model', 'scene=play&dev=phone&panel=tr&tr=stop&psel=model&psc=260', $pw, $ph),
    @('phone-tr-more', 'scene=play&dev=phone&panel=tr&tr=done&psel=more', $pw, $ph),
    @('phone-tr-re', 'scene=play&dev=phone&panel=tr&tr=done&dlg=re', $pw, $ph),
    @('phone-tr-search', 'scene=play&dev=phone&panel=tr&tr=none&dlg=search', $pw, $ph),
    @('phone-lock-run', 'scene=play&dev=phone&tr=run&lock=true', $pw, $ph),
    @('phone-lock-net', 'scene=play&dev=phone&tr=net&lock=true', $pw, $ph),
    @('phone-lock-limit', 'scene=play&dev=phone&tr=limit&lock=true', $pw, $ph),
    @('phone-set-ai', 'scene=set&dev=phone&sgroup=ai', $pw, $ph),
    @('phone-set-ai-nokey', 'scene=set&dev=phone&sgroup=ai&key=no', $pw, $ph),
    @('phone-set-ai-key', 'scene=set&dev=phone&sgroup=ai&key=no&edit=key', $pw, $ph),
    @('phone-home-tasks', 'scene=home&dev=phone&tasks=true', $pw, $ph),
    @('tablet-tr-run', 'scene=play&dev=tablet&panel=tr&tr=run', $tw, $th),
    @('tablet-tr-land', 'scene=play&dev=tablet&land=true&panel=tr&tr=fail', $th, $tw),
    @('tablet-set-ai', 'scene=set&dev=tablet&sgroup=ai&land=true', $th, $tw),
    @('tablet-home-tasks', 'scene=home&dev=tablet&land=true&tasks=true&bt=net', $th, $tw),
    @('phone-home', 'scene=home&dev=phone', $pw, $ph),
    @('phone-home-load', 'scene=home&dev=phone&st=load', $pw, $ph),
    @('phone-home-offline', 'scene=home&dev=phone&st=off', $pw, $ph),
    @('phone-home-expired', 'scene=home&dev=phone&st=expired', $pw, $ph),
    @('phone-lib', 'scene=lib&dev=phone&kind=movie', $pw, $ph),
    @('phone-lib-error', 'scene=lib&dev=phone&st=err', $pw, $ph),
    @('phone-lib-empty', 'scene=lib&dev=phone&st=empty', $pw, $ph),
    @('phone-detail-tv', 'scene=detail&dev=phone&kind=tv', $pw, $ph),
    @('phone-detail-movie', 'scene=detail&dev=phone&kind=movie', $pw, $ph),
    @('phone-search', 'scene=search&dev=phone&q=lamp', $pw, $ph),
    @('phone-recent', 'scene=recent&dev=phone', $pw, $ph),
    @('phone-connect-1', 'scene=connect&dev=phone&step=1', $pw, $ph),
    @('phone-connect-2-error', 'scene=connect&dev=phone&step=2&cerr=true', $pw, $ph),
    @('phone-connect-3', 'scene=connect&dev=phone&step=3', $pw, $ph),
    @('phone-trace', 'scene=trace&dev=phone', $pw, $ph),
    @('phone-first', 'scene=first&dev=phone', $pw, $ph),
    @('phone-set', 'scene=set&dev=phone', $pw, $ph),
    @('phone-set-lib', 'scene=set&dev=phone&sgroup=lib', $pw, $ph),
    @('phone-set-about', 'scene=set&dev=phone&sgroup=about', $pw, $ph),
    @('phone-sub-none-file', 'scene=play&dev=phone&src=file&sub=none&tr=none', $pw, $ph),
    @('phone-sub-none-file-land', 'scene=play&dev=phone&land=true&src=file&sub=none&tr=none', $ph, $pw),
    @('phone-track-menu-file', 'scene=play&dev=phone&src=file&ext=true&tr=none&menu=track', $pw, $ph),
    @('phone-track-menu-file-land', 'scene=play&dev=phone&land=true&src=file&ext=true&tr=none&menu=track', $ph, $pw),
    @('phone-home-menu', 'scene=home&dev=phone&hmenu=true', $pw, $ph),
    @('phone-recent-repick', 'scene=recent&dev=phone&dlg=repick', $pw, $ph),
    @('phone-set-lib-remove', 'scene=set&dev=phone&sgroup=lib&dlg=rmdir', $pw, $ph),
    @('phone-set-tmdb-key', 'scene=set&dev=phone&sgroup=lib&tkey=no&edit=tmdb', $pw, $ph),
    @('phone-match', 'scene=detail&dev=phone&kind=movie&match=true', $pw, $ph),
    @('phone-match-nokey', 'scene=detail&dev=phone&kind=movie&match=true&mst=nokey', $pw, $ph),
    @('tablet-home-menu', 'scene=home&dev=tablet&land=true&hmenu=true', $th, $tw),
    @('tablet-match', 'scene=detail&dev=tablet&kind=movie&match=true', $tw, $th),
    @('tablet-recent-repick', 'scene=recent&dev=tablet&land=true&dlg=repick', $th, $tw),
    @('tablet-track-menu-file', 'scene=play&dev=tablet&src=file&ext=true&tr=none&menu=track', $tw, $th),
    @('tablet-play', 'scene=play&dev=tablet', $tw, $th),
    @('tablet-play-land', 'scene=play&dev=tablet&land=true', $th, $tw),
    @('tablet-home', 'scene=home&dev=tablet', $tw, $th),
    @('tablet-home-land', 'scene=home&dev=tablet&land=true', $th, $tw),
    @('tablet-lib', 'scene=lib&dev=tablet&kind=tv', $tw, $th),
    @('tablet-lib-land', 'scene=lib&dev=tablet&kind=tv&land=true', $th, $tw),
    @('tablet-detail-tv', 'scene=detail&dev=tablet&kind=tv', $tw, $th),
    @('tablet-detail-tv-land', 'scene=detail&dev=tablet&kind=tv&land=true', $th, $tw),
    @('tablet-connect-1', 'scene=connect&dev=tablet&step=1&land=true', $th, $tw),
    @('tablet-trace', 'scene=trace&dev=tablet', $tw, $th),
    @('tablet-trace-land', 'scene=trace&dev=tablet&land=true&ttab=raw', $th, $tw),
    @('tablet-set-lib', 'scene=set&dev=tablet&sgroup=lib&land=true', $th, $tw),
    @('phone-home-update', 'scene=home&dev=phone&up=new', $pw, $ph),
    @('phone-lib-update', 'scene=lib&dev=phone&kind=movie&up=new', $pw, $ph),
    @('phone-lib-expired', 'scene=lib&dev=phone&kind=movie&st=expired&up=new', $pw, $ph),
    @('phone-recent-update', 'scene=recent&dev=phone&up=new', $pw, $ph),
    @('phone-set-about-update', 'scene=set&dev=phone&sgroup=about&up=new', $pw, $ph),
    @('phone-set-about-checking', 'scene=set&dev=phone&sgroup=about&up=ing', $pw, $ph),
    @('phone-set-about-latest', 'scene=set&dev=phone&sgroup=about&up=latest', $pw, $ph),
    @('phone-set-about-failed', 'scene=set&dev=phone&sgroup=about&up=fail', $pw, $ph),
    @('tablet-home-update', 'scene=home&dev=tablet&up=new', $tw, $th),
    @('tablet-lib-update-land', 'scene=lib&dev=tablet&kind=tv&land=true&up=new', $th, $tw),
    @('tablet-recent-update', 'scene=recent&dev=tablet&up=new', $tw, $th),
    @('tablet-set-about-update', 'scene=set&dev=tablet&sgroup=about&land=true&up=new', $th, $tw),
    @('phone-home-scan', 'scene=home&dev=phone&scan=true', $pw, $ph),
    @('phone-search-empty', 'scene=search&dev=phone&q=zzz', $pw, $ph),
    @('phone-recent-clear', 'scene=recent&dev=phone&dlg=clear', $pw, $ph),
    @('phone-detail-movie-files', 'scene=detail&dev=phone&kind=movie&mf=true', $pw, $ph),
    @('phone-detail-movie-full', 'scene=detail&dev=phone&kind=movie', $pw, 1700),
    @('phone-detail-tv-full', 'scene=detail&dev=phone&kind=tv', $pw, 2200),
    @('phone-set-cache', 'scene=set&dev=phone&sgroup=cache', $pw, $ph),
    @('phone-set-cache-empty', 'scene=set&dev=phone&sgroup=cache&cst=empty', $pw, $ph),
    @('phone-set-cache-delete', 'scene=set&dev=phone&sgroup=cache&dlg=delcache&crow=3', $pw, $ph),
    @('phone-set-cache-delete-run', 'scene=set&dev=phone&sgroup=cache&dlg=delcache&crow=0', $pw, $ph),
    @('tablet-home-scan', 'scene=home&dev=tablet&land=true&scan=true', $th, $tw),
    @('tablet-search', 'scene=search&dev=tablet&q=lamp&land=true', $th, $tw),
    @('tablet-recent-clear', 'scene=recent&dev=tablet&dlg=clear', $tw, $th),
    @('tablet-detail-movie-files', 'scene=detail&dev=tablet&kind=movie&mf=true', $tw, 1700),
    @('tablet-set-cache', 'scene=set&dev=tablet&sgroup=cache&land=true', $th, $tw)
)
$url = [Uri]::new($page).AbsoluteUri
foreach ($s in $shots) {
    if ($Only -and $s[0] -notin $Only) { continue }
    $file = Join-Path $out "$($s[0]).png"
    $browserArgs = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
        "--user-data-dir=$profileDir", "--window-size=$($s[2]),$($s[3])",
        '--virtual-time-budget=5000', "--screenshot=$file", "$url#shot&font=$Font&vw=$($s[2])&vh=$($s[3])&$($s[1])")
    & $browser @browserArgs 2>$null | Out-Null
    if (-not (Test-Path $file)) { throw "Screenshot failed: $($s[0])" }
    Write-Output $file
}
