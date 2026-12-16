# 架构：播放、字幕与输入

用途：播放内核嵌入、HDR、音频、字幕提取与显示、单词命中与查词卡片的技术方案；输入（键盘、手柄、虚拟光标）见 [architecture-input.md](architecture-input.md)，总览见 [architecture.md](architecture.md)，查词见 [architecture-lexicon.md](architecture-lexicon.md)，翻译见 [architecture-translation.md](architecture-translation.md)，媒体库见 [architecture-library.md](architecture-library.md)。
更新：2026-12-13，v1.20（3.3 加中文字幕轨与自动选轨。v1.19 第 5 节输入拆到 architecture-input.md；3.4 加换行合并、模糊遮挡、句子条，3.5 改为扩大的指向范围、字幕位置锁定和查词计时；v1.18 把第 6 节媒体库拆到 architecture-library.md）。

## 1. 视频输出（PLY-01、PLY-02、PLY-09）

已实现（M1、M2）。

### 1.1 嵌入方式

libmpv 用 gpu-next 渲染，但不创建窗口，而是用 composition 模式生成交换链，由应用放进播放页的 `SwapChainPanel`。字幕、查词卡、光标、控制栏、面板都是普通 XAML，叠在视频上面（T14 的 C7、C8）。

初始化选项（`mpv_initialize` 之前设置）：

| 选项 | 值 | 说明 |
| --- | --- | --- |
| `vo` / `gpu-api` / `gpu-context` | `gpu-next` / `d3d11` / `d3d11` | 杜比视界重塑只在 gpu-next 里有 |
| `d3d11-output-mode` | `composition` | 不建窗口 |
| `d3d11-composition-size` | 面板的物理像素尺寸 | 之后随面板尺寸更新 |
| `hwdec` | `auto-safe` | 本机实测走 D3D11VA |
| `target-colorspace-hint` | `yes` | 交换链按目标设置色彩空间 |
| `target-colorspace-hint-mode` | `target` | 明确按应用提供的目标显示属性设置交换链 |
| `target-trc`、`target-prim`、`target-peak` | 见 1.2 | 开播和运行中更新使用同一组目标值 |
| `sub-visibility`、`secondary-sub-visibility` | `no` | 学习模式下字幕由应用画，见 3.4 |
| `keep-open` | `yes` | 播完停在最后一帧，由应用处理“看完” |
| `input-default-bindings`、`input-vo-keyboard`、`osc` | `no` | 输入只由应用处理 |

**挂接流程**：收到第一个 `MPV_EVENT_VIDEO_RECONFIG` 后读 `display-swapchain`（int64 指针），通过 `ISwapChainPanelNative::SetSwapChain` 放进面板。之后再收到这个事件时，指针变了才重新挂接。

**尺寸与缩放**：面板 `SizeChanged` 或 `CompositionScaleChanged` 时：
- 用 `set d3d11-composition-size <宽>x<高>` 更新尺寸，单位是物理像素；
- 在交换链的 `IDXGISwapChain2` 上设置 `MatrixTransform` 为 `1/缩放比例`，抵消 XAML 的缩放。

命令行 `CineGloss.exe <视频路径>` 直接打开播放页。

### 1.2 HDR 与显示器亮度

composition 模式下 mpv 无法查询交换链的目标显示器信息；未知目标会被当作 HDR，因此 Windows HDR 关闭时，默认输出仍可能是 PQ。应用用 `target-colorspace-hint=yes` 和 `target-colorspace-hint-mode=target` 明确指定目标，再由 `MpvVideoOptions.ForDisplay` 统一提供开播及运行时目标：

1. 窗口中心所在的 DXGI 输出：读 `IDXGIOutput6` 的 `ColorSpace`；值为 `RGB_FULL_G2084_NONE_P2020` 时视为 HDR 开启，再读 `MaxLuminance`。
2. HDR 开启：`target-trc=auto`、`target-prim=auto`；有效 `MaxLuminance` 四舍五入为整数并限制在 libmpv 支持的 10～10000 尼特，写入 `target-peak`，否则为 `auto`。
3. HDR 关闭：`target-trc=bt.1886`、`target-prim=bt.709`、`target-peak=auto`，令 HDR 片源映射至 SDR。D3D11 实测 SDR 交换链为 `RGB_FULL_G22_NONE_P709`，视频目标读回 `gamma2.2`、BT.709、203 尼特（mpv 的 SDR 参考峰值）；用户确认按非 PQ 的 SDR/G22 输出验收。
4. 窗口移动或缩放后中心所在显示器变了（`AppWindow.Changed`）、`WM_DISPLAYCHANGE` 或显示器高级颜色信息变化时，重新读显示状态，并通过同一组选项更新正在播放的引擎。

色调映射、色域映射等参数用 mpv 默认值，不开放给用户。

### 1.3 播放控制与状态

- `IPlaybackEngine` 的实现 `MpvPlaybackEngine` 放在 Infrastructure，用自写的 P/Invoke 绑定 libmpv 的 C API，不引入第三方封装；Windows 加载 `libmpv-2.dll`；安卓的播放内核见 [architecture-android.md](architecture-android.md) 第 4 节。composition 交换链的挂接、缩放和 DXGI 亮度读取在 App.Windows（1.1、1.2），通过设置属性和读取 `display-swapchain` 与引擎交互。
- 用 `mpv_observe_property` 订阅 `time-pos`、`duration`、`pause`、`track-list`、`speed`、`eof-reached`、`video-params`，通过事件线程推给界面线程。
- 切音轨、切字幕轨、调倍速都直接设置属性，不重新加载文件（PLY-05）。
- 上一句、下一句：用应用自己的条目时间轴找到目标条目，再 `seek <Start> absolute+exact`（PLY-06）。
- 单句重放与单句循环用 `ab-loop-a`、`ab-loop-b`（PLY-07）。

### 1.4 观看历史与断点续播（PLY-10、PLY-11）

- 播放中每 5 秒、暂停时、关闭播放页时，把位置写进 `watch_history`。
- 剩余时长不到总时长的设定比例时记为“看完”，下次从头播放；比例取设置“播到多少算看完”（最后 3% / 5% / 10%，默认 3%）。否则从记录的位置打开（`start=<秒>`）。
- 源文件不存在时不打开播放页，弹出“找不到源文件”，可以删除这条记录。

## 2. 音频与直通（PLY-03、PLY-04、PLY-08）

依据 T01 和 D08。

| 状态 | 设置 |
| --- | --- |
| 默认（直通关闭） | `ao=wasapi`、`audio-device=auto`（跟随系统）、`audio-spdif=`（空）、`audio-exclusive=no`、`audio-channels=auto-safe` |
| 直通开启 | `audio-device` 取设置页所选设备，`audio-spdif=ac3,eac3,dts,dts-hd,truehd`；`audio-exclusive` 仍为 `no`，WASAPI 遇到非 PCM 会自动走独占 |

- 设备与直通设置在下次打开视频时生效，应用无需重启。设备列表来自 `audio-device-list`，保存的设备已不存在时用 `auto`。
- 稳定后读 `audio-out-params` 和 `audio-codec-name`，在界面上显示实际输出（如“直通：TrueHD”或“PCM 7.1”）。
- 端点不支持直通时，libmpv 尝试回退 PCM。若 WASAPI 初始化失败后 3 秒内仍无输出且未开播，播放器关闭本次直通并从原起点重试一次。界面显示实际 PCM 输出。应用日志的 `spdif` 字段记录开播时的直通设置，`format` 记录实际输出格式。

## 3. 字幕

3.1～3.5 已实现。

### 3.1 条目模型

- `Cue.Index` 是该轨按“开始时间、原始顺序”稳定排序后的序号，从 0 开始，翻译、缓存、列表都用它。
- 时间区间为 `[Start, End)`，使用媒体时间轴。
- 条目文本保留原样（换行、样式标签），不 trim、不去重（T08 L01）。
- ASS 条目另存 `RawAss`（整行事件），原样模式和导出时用；`Text` 是去掉覆盖标签 `{\...}`、把 `\N` 换成换行后的文本。

### 3.2 提取

| 来源 | 实现 |
| --- | --- |
| MKV 内嵌（`S_TEXT/UTF8`、`S_TEXT/ASS`、`S_TEXT/SSA`） | 自写 EBML 读取器：先读 `SeekHead`、`Tracks` 和 `Cues`。`Cues` 里有目标轨的 `CueTrackPositions`（带 `CueRelativePosition`）时，直接定位到每条字幕所在的块读取，不扫描整个文件；没有时才顺序扫描 `Cluster`，只解析目标轨的 `SimpleBlock`/`BlockGroup`，其他块按长度跳过。两种路径的结果必须一致（用合成样片对比）；支持 zlib 和 header stripping 两种内容压缩；时间 = 簇时间 + 块相对时间，乘 `TimestampScale`；结束时间用 `BlockDuration`。 |
| MP4 内嵌（`tx3g` / mov_text） | 自写 box 读取器：读样本表（`stts`、`stsz`、`stco`/`co64`、`stsc`）直接定位样本，不扫描整个文件；样本文本是 2 字节长度加 UTF-8。 |
| 外挂 `.srt`、`.ass` | 与视频同目录、文件名等于视频文件名或以“视频文件名 + `.`”开头的字幕文件；自写 SRT、ASS 解析；编码按 BOM（UTF-8、UTF-16 LE/BE）优先，否则严格 UTF-8，失败回退 Windows-1252。 |
| 图形字幕（PGS 等） | V1 不支持，选轨时列出但标为“图形字幕，不能翻译”（SUB-05 以后由 OCR 来源接入）。 |

- 打开视频时就在后台开始提取选定的翻译轨，可取消，界面显示读取进度；这样点“开始翻译”时字幕通常已经就绪。结果按“媒体 ID + 轨道 ID + 提取器版本”存进 `subtitle_track_cache`，下次直接读。
- `source_hash` = SHA-256（条目数 + 每条的 `Text`，用 `\n` 连接，UTF-8），不含时间。它是翻译缓存身份的一部分。
- **时间对齐**：mpv 的 `time-pos` 已经减去了容器的起始时间。读取器同样减去文件的起始偏移（MKV 的首个簇时间或 MP4 编辑列表），保证两条时间轴一致。用 `sub-start` 抽查前几条，偏差超过 50 ms 时以 mpv 为准，整体平移。

不选 FFmpeg 命令行（T02 的推荐）的原因：LGPL 版 `ffmpeg.exe` 和 `ffprobe.exe` 合计会再增加上百 MB（libmpv 已占 126 MB）；SUB-01 只要求 mkv、mp4 和外挂 srt、ass，自写读取器足够。如果开发中发现读取器在真实样片上不可靠，再改为随包带 LGPL 版 FFmpeg 命令行，`ISubtitleSource` 接口不变。

### 3.3 自动选轨（SUB-08）

只在文字轨里选。语言为英语或未标注、且不像强制字幕的轨参与评分：
- 排除：`IsForced` 为真，或标题含 `forced`（不区分大小写）；
- 按条目数从多到少排，条目数相差不到 10% 时，优先标题含 `SDH` 或 `Full` 以外的普通轨；
- 条目数要等提取后才知道，先按标题和标志位初选，提取完成后再复核一次。

用户改选后记进 `media_subtitle_choice`，下次打开沿用。

- `SubtitleTrackScorer` 增加只显示轨：格式为文字且语言是中文，或语言未知而 `CueContentStats.LooksChinese` 为真。与现有可翻译轨互斥。选择时优先恢复已保存且可用的轨道，然后用现有 `Choose` 选可翻译轨，最后用 `ChooseDisplayOnly` 从有条目的只显示轨中排除 `LooksForced`，取条目最多的一条，同条目数时取靠前轨道。`AutoTrackId` 只记可翻译轨的自动结果。
- 两类轨都参与可用轨与读取失败判定。选中任意一条时状态为 `Ready`，无可用轨时沿用 `NoCandidates`、`Failed` 判定。无标题的中文语言轨标为“中文”。
- 选中只显示轨后，`PlayerSubtitles` 对 `PlayerTranslations.SetTrack` 和 `PlayerReference.SetSource` 的当前轨参数传空，查词也收空行。`EffectiveMode` 固定为 `Original`，保存的模式不变。该轨道仍可保存和恢复。

### 3.4 显示

- **学习模式**（默认，SUB-04）：mpv 不画字幕，由应用用 XAML 排版原文和译文（字体、颜色、字号按 UX-SUB-01）。
- **原样模式**（只对 ASS 轨开放）：设 `sid=<轨道>`、`sub-visibility=yes`，由 mpv 的 libass 渲染；应用不画原文，也不能查词。控制栏显示时按“控制栏盖住画面的高度 ÷ 画面高度”设 `sub-pos`（淡出后回到 100），让底部对齐的行让开进度条；libass 不移动顶部对齐或用 `\pos` 定位的行。
- **当前条目**：在按开始时间排序的数组上二分查找 `time-pos`；同时有多条重叠时按开始时间从上到下排列。位置更新来自 `time-pos` 属性变化，界面在两次更新之间按播放速度插值，保证换句时机误差不超过一帧。
- **译文来源**：译文和本句释义从当前视频的翻译结果读取，结果的选取规则见 [architecture-translation-cache.md](architecture-translation-cache.md) 第 2 节。
- **字幕列表**（SUB-09）：用虚拟化的 `ListView`，数据源就是条目数组。
- **换行合并**（UX-SUB-15）：Core 的 `CueText.JoinDisplayLines(string displayText) -> string` 在 `CueText.ForDisplay` 之后、分词之前处理：先去掉各行首尾空白和空行；以 `-` 开头的行开始一个新段，其他行并入上一段（第一行不以 `-` 开头时它自成第一段）。第一行以 `-` 开头且有两段以上时是多人对话，各段之间保留一个换行；否则全部合并成一段。段内的行合并时，前一行末字符或后一行首字符是 ASCII 字符就用一个空格连接，否则直接相连（中文）。`SubtitleLinePresenter` 对原文和译文都调用它。它只用于显示；`Cue.Text`、`source_hash`、翻译请求和导出不变。原文的 `TextBlock` 已是 `TextWrapping.Wrap`、最大宽度为视频宽的 82%，合并后自动折行。
- **模糊遮挡**（UX-SUB-16～UX-SUB-18）：设置 `SubtitleSettings.OriginalModeTranslation`（`OriginalModeTranslation.Blur` 默认 / `OnDemand`）。原文模式、该句已翻译且译文没有被揭开时，`SubtitleLinePresenter` 给出带 `TranslationBlurred = true` 的行。界面上译文 `TextBlock` 的 `Opacity` 为 0，在它下层用合成 `DropShadow`（`Mask = TextBlock.GetAlphaMask()`，颜色同译文 #FFE9A8，`BlurRadius` 12，不透明度 0.85，无偏移）画出模糊的字形，并隐藏这一行的黑色描边阴影（`TextShadow`，否则描边会透出字形）。不需要 Win2D 或自写特效。揭开时文字 `Opacity` 0→1、模糊层 0.85→0，描边恢复，150 ms 合成动画；“减少动画”时直接切换。揭开有两种来源：按键（`LineTranslationReveal`，规则同按需显示，保持到这一句结束）和指向（界面层：鼠标或虚拟光标在模糊行的范围加 8 px 内即揭开，离开 300 ms 后恢复，不改 `LineTranslationReveal`）。模糊行的范围由 `SubtitleOverlay` 与单词矩形一起算出，按字幕层坐标保存。
- **句子条**（UX-PLY-06、SUB-10）：Presentation 的 `CueStripWindow.Build(IReadOnlyList<Cue> cues, TimeSpan now, TimeSpan halfSpan) -> IReadOnlyList<CueStripSegment>` 用二分查找取出与 `[now − halfSpan, now + halfSpan)` 相交的条目，`CueStripSegment(int CueIndex, double Start, double End, bool IsCurrent)` 中 `Start`、`End` 是相对窗口的比例（0～1，裁到窗口内）；`halfSpan` 为 30 秒。界面 `CueStripView` 每帧（`CompositionTarget.Rendering`，只在可见时订阅）用 `PlayerSubtitles.Position` 重建，复用已有的矩形元素，不每帧新建；点击按命中的 `CueIndex` 调 `PlayerViewModel.JumpToCue`。设置 `SubtitleSettings.ShowCueStrip`（默认 `true`）和 `CueStripPlacement`（`WithControls` 默认 / `Always`）。原来按翻译批次着色的进度条底色（`PlayerPage.ProgressSegments`）删除；`PlayerTranslations.Segments` 仍供翻译过程页的进度条使用。翻译按钮加红点：`ControlDot.Failed`，在翻译停止或结束且有失败批次时取代 `Done`。

### 3.5 单词边界与命中

- 原文的每个单词是 `TextBlock` 里一个独立的 `Run`，按它在这一句里是第几个单词编号（与 [architecture-lexicon.md](architecture-lexicon.md) 第 2 节的单词序号相同）。排版完成后（`LayoutUpdated`），用 `TextPointer.GetCharacterRect` 取每个单词首尾的位置，合成单词矩形，存成当前各行的命中表。
- 矩形按字幕层根元素自己的坐标保存。控制栏显示时字幕层整体位移，这种位移不触发 `LayoutUpdated`，所以查询时再把指针位置换算到字幕层坐标；位移动画结束后，即使鼠标没动也重新判断指着哪个词。
- **指向范围**（UX-DIC-01）：Core 的 `WordHitAreas.Build(IReadOnlyList<CursorBox> words) -> IReadOnlyList<CursorBox>` 把单词矩形扩成指向范围：`Top` 相差不到 2 px 的词算同一视觉行；同一行相邻两词各向对方延伸到空隙的中点，行首词向左、行尾词向右多延伸 8 px；上下取这一行所有词矩形的最小 `Top` 和最大 `Bottom`。`WordHitAreas.Find(double x, double y, IReadOnlyList<CursorBox> areas) -> int?` 返回包含该点的范围序号（边界含在内，没有时为 `null`）。鼠标（`SubtitleOverlay.HitTest`）和虚拟光标（[architecture-input.md](architecture-input.md) 第 4 节）都查它，不再按距离找最近的词。高亮和卡片位置仍按原来的单词矩形。
- **字幕区域与位置锁定**（UX-DIC-09）：字幕区域 = `LinesHost` 在字幕层坐标里的范围四周各扩 24 px，由 `SubtitleOverlay.InteractionBounds` 给出。Presentation 的 `SubtitleShiftLock` 管理字幕是否上移：`SetControlsVisible(bool)`、`SetPointerInside(bool)`、`SetCursorInside(bool)`、`SetCardOpen(bool)`，只读属性 `bool Raised`，变化时发 `Changed`。任一锁定条件为真时 `Raised` 保持不变；全部解除后 `Raised` 跟随控制栏是否可见。卡片打开（包括查词自动暂停）只让已显示的控制栏不淡出，不会唤出已淡出的控制栏（`ControlsAutoHide.SetCardOpen`，以及 `SetPaused(value, reveal: false)`，由 `PlayerLookup.IsPausedByLookup` 判断），否则低位的字幕会被控制栏盖住。`PlayerPage` 用 `Raised` 调 `SubtitleOverlay.SetControlsVisible` 和 ASS 原样模式的 `EngineSubtitleLift`。
- **查词计时**（UX-DIC-01、UX-DIC-03）：`PlayerLookup` 的打开延迟从 200 ms 改为 100 ms，并且只在没有卡片打开时使用；卡片已打开时指向另一个词立即换卡（等同 `OpenAt`）；关闭延迟 250 ms 不变。鼠标指着的单元（`PlayerLookup.HoveredSpan`，`WordSpan?`）在开卡之前就高亮。卡片视图先以 `Opacity` 0 显示、测量并定位，定位完成后 100 ms 淡入到 1；换词时直接更新位置和内容，不再淡入。
- 查词高亮和考研、六级下划线（UX-DIC-06）都画在字幕层里文字下层的 `Canvas` 上，跟着字幕一起移动。下划线不用文字装饰，而是 3 px 的矩形，这样可以控制颜色和间距。高亮为白色圆角矩形：比单词左右各宽 5 px、上下与单词矩形相同，圆角 7 px，指着时不透明度 0.18、卡片打开时 0.24，出现时 100 ms 淡入；原来的 50% 蓝色矩形删除。

## 4. 查词

分词、词形还原、短语、基础词与考试词、词典数据 `dict.db` 的规则见 [architecture-lexicon.md](architecture-lexicon.md)。
