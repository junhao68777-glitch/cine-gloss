[CmdletBinding()]
param(
    [string] $OutDir = "$PSScriptRoot/../docs/images"
)

# Draws the "how it works" diagram shown in README.md as two SVG files, one for GitHub's
# light theme and one for its dark theme. README picks between them with <picture>.
# Edit the layout or wording here and rerun; do not hand-edit the generated SVGs.

$ErrorActionPreference = 'Stop'

$palettes = @{
    light = @{
        panel = '#f6f8fa'; panelEdge = '#d1d9e0'
        tint = '#eef3ff'; tintEdge = '#c3d3ff'
        node = '#ffffff'; nodeEdge = '#d1d9e0'
        text = '#1f2328'; muted = '#59636e'
        arrow = '#818b98'; accent = '#4c7dff'
    }
    dark = @{
        panel = '#151b23'; panelEdge = '#3d444d'
        tint = '#111a33'; tintEdge = '#2b4590'
        node = '#0d1117'; nodeEdge = '#3d444d'
        text = '#f0f6fc'; muted = '#9198a1'
        arrow = '#6e7681'; accent = '#6b93ff'
    }
}

# Five node columns to the right of an 80px lane-label gutter.
$colW = 124
function ColX([int] $i) { 104 + 155 * $i }
function ColMid([int] $i) { (ColX $i) + $colW / 2 }

function Panel([int] $y, [int] $h, [string] $title, [string] $sub, [string] $fill, [string] $edge) {
    $mid = $y + $h / 2
    $out = "<rect x=`"12`" y=`"$y`" width=`"856`" height=`"$h`" rx=`"12`" fill=`"$fill`" stroke=`"$edge`"/>"
    $out += "<line x1=`"92`" y1=`"$($y + 14)`" x2=`"92`" y2=`"$($y + $h - 14)`" stroke=`"$edge`"/>"
    if ($sub) {
        $out += "<text x=`"52`" y=`"$($mid - 4)`" class=`"lane`">$title</text>"
        $out += "<text x=`"52`" y=`"$($mid + 15)`" class=`"lanesub`">$sub</text>"
    } else {
        $out += "<text x=`"52`" y=`"$($mid + 5)`" class=`"lane`">$title</text>"
    }
    $out
}

function Box([double] $x, [int] $y, [int] $w, [string] $title, [string] $sub, [switch] $Accent) {
    $edge = if ($Accent) { 'accent' } else { 'edge' }
    $mid = $x + $w / 2
    "<rect x=`"$x`" y=`"$y`" width=`"$w`" height=`"56`" rx=`"8`" class=`"box $edge`"/>" +
    "<text x=`"$mid`" y=`"$($y + 24)`" class=`"title`">$title</text>" +
    "<text x=`"$mid`" y=`"$($y + 42)`" class=`"sub`">$sub</text>"
}

function Arrow([string] $d, [switch] $Accent) {
    $cls = if ($Accent) { 'flow hot' } else { 'flow' }
    $marker = if ($Accent) { 'hot' } else { 'tip' }
    "<path d=`"$d`" class=`"$cls`" marker-end=`"url(#$marker)`"/>"
}

function Label([double] $x, [double] $y, [string] $text, [string] $anchor = 'start') {
    "<text x=`"$x`" y=`"$y`" class=`"note`" text-anchor=`"$anchor`">$text</text>"
}

function New-Diagram([hashtable] $c) {
    $rowY = 134
    $body = @(
        # Lane 1: playback.
        Panel 12 84 '播放' '' $c.panel $c.panelEdge
        Box (ColX 0) 26 $colW '本地视频' 'MKV · MP4'
        Box (ColX 1) 26 $colW '原画质播放' 'libmpv · gpu-next'
        Arrow "M$((ColX 0) + $colW) 54H$((ColX 1) - 3)"
        Label (ColX 2) 59 '不转码，4K / HDR 片源原画质播放'

        # Lane 2: translation, once per video.
        Panel 120 128 '翻译' '每个视频一次' $c.tint $c.tintEdge
        Box (ColX 0) $rowY $colW '英文字幕轨' '内封或外挂'
        Box (ColX 1) $rowY $colW '分批' '每批带前后文'
        Box (ColX 2) $rowY $colW '你的 AI 接口' '默认 DeepSeek'
        Box (ColX 3) $rowY $colW '逐条校验' '每条单独核对'
        Box (ColX 4) $rowY $colW '本地译文缓存' '存在本机，可导出' -Accent
        foreach ($i in 0..3) { Arrow "M$((ColX $i) + $colW) 162H$((ColX ($i + 1)) - 3)" }
        Arrow "M$(ColMid 3) 190V214H$(ColMid 2)V193" -Accent
        "<text x=`"$(((ColMid 2) + (ColMid 3)) / 2)`" y=`"233`" class=`"note hottext`" text-anchor=`"middle`">不合格的几条重发</text>"
        Arrow "M$(ColMid 0) 82V131"
        Label ((ColMid 0) + 8) 112 '提取字幕'

        # Lane 3: watching, any time.
        Panel 272 168 '观看' '按需查看' $c.panel $c.panelEdge
        "<rect x=`"$(ColX 0)`" y=`"288`" width=`"744`" height=`"52`" rx=`"8`" class=`"box accent`"/>"
        "<text x=`"476`" y=`"310`" class=`"title`">学习模式字幕</text>"
        "<text x=`"476`" y=`"328`" class=`"sub`">英文为主，卡住时再显示这一句的中文</text>"
        Arrow "M$(ColMid 0) 190V285"
        Label ((ColMid 0) + 8) 264 '英文原文'
        Arrow "M$(ColMid 4) 190V285" -Accent
        "<text x=`"$((ColMid 4) - 8)`" y=`"264`" class=`"note hottext`" text-anchor=`"end`">中文译文</text>"
        Box (ColX 0) 370 $colW '离线词典' 'dict.db'
        Arrow "M$(ColMid 0) 340V367"
        Label ((ColMid 0) + 8) 359 '指向单词'
        Label ((ColX 1) - 15) 403 '释义、音标、考研 / 六级标记，全部在本机查询，不联网'
    ) -join "`n  "

    @"
<svg xmlns="http://www.w3.org/2000/svg" width="880" height="452" viewBox="0 0 880 452" role="img" aria-label="CineGloss 工作原理：本地视频原画质播放；英文字幕分批发给你的 AI 接口翻译，逐条校验后缓存在本机；观看时学习模式字幕以英文为主、按需显示中文，指向单词时查离线词典。">
  <style>
    text { font-family: "Segoe UI", "Microsoft YaHei", "PingFang SC", "Hiragino Sans GB", "Noto Sans CJK SC", sans-serif; }
    .lane { font-size: 15px; font-weight: 600; fill: $($c.text); text-anchor: middle; }
    .lanesub { font-size: 11px; fill: $($c.muted); text-anchor: middle; }
    .box { fill: $($c.node); stroke-width: 1; }
    .edge { stroke: $($c.nodeEdge); }
    .accent { stroke: $($c.accent); stroke-width: 1.5; }
    .title { font-size: 14px; font-weight: 600; fill: $($c.text); text-anchor: middle; }
    .sub { font-size: 12px; fill: $($c.muted); text-anchor: middle; }
    .note { font-size: 12px; fill: $($c.muted); }
    .hottext { fill: $($c.accent); }
    .flow { fill: none; stroke: $($c.arrow); stroke-width: 1.5; }
    .hot { stroke: $($c.accent); }
  </style>
  <defs>
    <marker id="tip" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M0 0L10 5L0 10z" fill="$($c.arrow)"/></marker>
    <marker id="hot" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M0 0L10 5L0 10z" fill="$($c.accent)"/></marker>
  </defs>
  $body
</svg>
"@
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$utf8 = [System.Text.UTF8Encoding]::new($false)
foreach ($theme in 'light', 'dark') {
    $path = Join-Path $OutDir "how-it-works-$theme.svg"
    [System.IO.File]::WriteAllText($path, (New-Diagram $palettes[$theme]) + "`n", $utf8)
    Write-Host "wrote $path"
}
