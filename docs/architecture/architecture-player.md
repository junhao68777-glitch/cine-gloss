# 架构：播放、字幕、查词、输入与媒体库

用途：播放内核嵌入、HDR、音频、字幕提取与显示、查词与词典数据、输入、媒体库的技术方案；总览见 [architecture.md](architecture.md)，翻译见 [architecture-translation.md](architecture-translation.md)。
更新：2026-11-28，v1.14（3.4 原样模式随控制栏上移）。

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

- `IPlaybackEngine` 的实现 `MpvPlaybackEngine` 放在 Infrastructure，用自写的 P/Invoke 绑定 libmpv 的 C API，不引入第三方封装；按平台加载 `libmpv-2.dll`（以后安卓为 `libmpv.so`）。composition 交换链的挂接、缩放和 DXGI 亮度读取在 App.Windows（1.1、1.2），通过设置属性和读取 `display-swapchain` 与引擎交互。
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

3.1～3.4 已实现；3.5 是目标规则，尚未实现（M3）。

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

### 3.4 显示

- **学习模式**（默认，SUB-04）：mpv 不画字幕，由应用用 XAML 排版原文和译文（字体、颜色、字号按 UX-SUB-01）。
- **原样模式**（只对 ASS 轨开放）：设 `sid=<轨道>`、`sub-visibility=yes`，由 mpv 的 libass 渲染；应用不画原文，也不能查词。控制栏显示时按“控制栏盖住画面的高度 ÷ 画面高度”设 `sub-pos`（淡出后回到 100），让底部对齐的行让开进度条；libass 不移动顶部对齐或用 `\pos` 定位的行。
- **当前条目**：在按开始时间排序的数组上二分查找 `time-pos`；同时有多条重叠时按开始时间从上到下排列。位置更新来自 `time-pos` 属性变化，界面在两次更新之间按播放速度插值，保证换句时机误差不超过一帧。
- **译文来源**：译文和本句释义从当前视频的翻译结果读取，结果的选取规则见 [architecture-translation.md](architecture-translation.md) 第 5 节。
- **字幕列表**（SUB-09）：用虚拟化的 `ListView`，数据源就是条目数组。

### 3.5 单词边界与命中

- 原文的每个单词是 `TextBlock` 里一个独立的 `Run`。排版完成后（`LayoutUpdated`），用 `TextPointer.GetCharacterRect` 取每个单词首尾字符的矩形，合成单词矩形。坐标换算到播放页根元素，存成当前条目的命中表。
- 鼠标指向（UX-DIC-01）和手柄光标吸附（UX-DIC-02）都查这一张命中表。
- 考研、六级下划线（UX-DIC-06）不用文字装饰，而是在单词矩形下方的 `Canvas` 上画 3 px 的矩形，这样可以控制颜色和间距。

## 4. 查词

目标规则，尚未实现。

### 4.1 分词与词形还原（DIC-02）

- 分词：在 `Text` 上按“字母开头，可含内部的 `'` 或 `-`”切出单词；数字、标点不参与查词。
- 查词顺序：
  1. 原词（转小写）；
  2. 去掉所有格 `'s`；
  3. ECDICT `exchange` 字段反查得到的原形（`0:` 项）；
  4. 规则还原（`-ies→-y`、`-ied→-y`、`-ing`、`-ed`、`-es`、`-s`，结果必须是词典里存在的词）。
- 原词本身也是词典词条时（如 `better`），卡片显示原词，同时给出“→ 原形”提示（UX-DIC-04 ②）。

### 4.2 短语（DIC-04）

- `dict.db` 里有一张短语表：ECDICT 中含空格且有中文释义的条目，按第一个词的原形建索引。
- 匹配：对句子的原形序列，从每个位置起取最长的、能连续匹配的短语，最长 5 个词，只做连续匹配。
- 本句释义里模型给出的短语（[architecture-translation.md](architecture-translation.md) 第 3 节）优先于词典匹配。

### 4.3 基础词

基础词 = ECDICT 中带 `zk` 或 `gk` 标签的单词原形（约 3,725 个，D14），在 `dict.db` 里有单独的标志位。一个词还原后的原形是基础词，就不生成也不显示本句释义（TRN-17、UX-DIC-05）。

### 4.4 词典数据 `dict.db`

由 `CineGloss.DictBuilder` 在构建时生成，输入都固定版本并校验哈希（见 [architecture.md](architecture.md) 第 6 节）。

| 表 | 字段 |
| --- | --- |
| `word` | `word`（主键，`COLLATE NOCASE`）、`phonetic_uk`、`phonetic_us`、`translation`（只保留前 3 条“词性. 释义”）、`tags`（考研、六级等）、`is_basic`、`exchange` |
| `lemma` | 变形 → 原形，从 `exchange` 展开 |
| `phrase` | `phrase`、`first_lemma`、`translation` |

- 只保留 ECDICT 中有中文释义的条目，不带英文释义、柯林斯星级、牛津标记等用不到的字段。生成后在 CI 日志里打印文件大小。
- **音标**（T15、D05）：
  - 英音：先取 Britfone，没有就取 ECDICT `phonetic`，并用规则把旧式记号转成现代 IPA；
  - 美音：取 CMUdict，ARPAbet 按 T15 的映射表转成 IPA，按国内词典习惯记写（如 `/ˈwɔːtər/`）；查不到时先把英式拼写换成美式（`-our→-or`、`-ise→-ize` 等 13 条规则）再查；
  - 每种口音最多存 2 个读音，美音按与英音第一个读音的相似度排序。
- **查询性能**（NFR-03）：主键查找实测约 0.08 ms（T05）。启动时打开只读连接并预热，查词在界面线程同步完成。

## 5. 输入（INP 系列）

目标规则，尚未实现。

### 5.1 统一动作

输入由 `InputCommand` 携带动作及数值，页面按当前状态处理。跳转的数值为秒数，音量的数值为步长。`InputAction` 包含 `Point`、`Confirm`、`Back`、`TogglePlay`、`ShowLineTranslation`、`CycleSubtitleMode`、`PreviousCue`、`NextCue`、`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ReplayCue`、`TemporarySpeedUp`、`PointFirstWord`、`ToggleControls`、`ToggleSidePanel`、`Navigate`、`ToggleFullScreen`、`OpenFile`、`ToggleCueLoop`。默认映射按 [product-design-player.md](../product-design/product-design-player.md) 第 6 节。INP-05 的完整改绑放在以后的版本，V1 的映射表放在代码里，但已经按“设备按键 → 动作”的结构组织。

### 5.2 手柄

- 用 WGI `Gamepad`：只取第一个已连接的手柄；用 `GamepadAdded`、`GamepadRemoved` 维护。
- 只在应用窗口激活时读取。失焦、断开、关窗时释放持续动作（如 RT 临时 2 倍速）；恢复后以当前读数为基线，按住的键要先松开才会再次触发（T03）。
- 不启用 WinUI 的手柄转键盘路由（`GamepadKeyRouting`）。播放页和浏览页的焦点移动由应用的状态机控制。

### 5.3 虚拟光标（INP-03、UX-DIC-02）

- 径向死区 0.20，输出 `t = clamp((r − 0.20) / 0.80, 0, 1)`。每帧位移 = 方向 × t^1.7 × 用户速度 × Δt；Δt 用单调时钟，最大取 50 ms。
- 光标坐标用 XAML 逻辑像素。离单词矩形不到 28 px 时吸附；离开超过 36 px 才解除吸附，防止来回跳。
- 3 秒没有移动就隐藏；换句或字幕隐藏时清除吸附。
- 光标是播放页最上层的 XAML 元素，和字幕在同一个坐标系里，不需要换算。

## 6. 媒体库（LIB 系列）

目标规则，尚未实现。

### 6.1 扫描

- 首次添加文件夹时，后台递归枚举 `.mkv`、`.mp4`，跳过重解析点，按“路径、大小、修改时间”建索引。
- 每次启动重新枚举，只处理新增和变化的文件。目录不可访问（如离线移动硬盘）时保留旧索引，不标记删除。
- 运行时用 `FileSystemWatcher` 加速；事件去抖 2 秒，缓冲溢出时对该根目录重扫。
- 扫描不阻塞界面。

### 6.2 识别（LIB-01、LIB-05）

`FileNameIdentifier` 的规则（T06、D17）：
1. 文件名里的显式季集：先匹配 `S(\d{1,2})E(\d{1,3})`，再匹配 `(\d{1,2})x(\d{2,3})`，两侧必须是边界；标记前的文字作剧名。
2. 季目录 `Season 1` / `Season 01` 只能补季号，集号仍要来自文件名；季号冲突时不合并，等用户手选。
3. 没有季集标记时按电影处理：识别末尾的年份 `(19|20)\d{2}`，去掉 `1080p`、`2160p`、`WEB-DL`、`BluRay`、`x264`、`x265` 等已知标签，点号、下划线换成空格。片名全是数字时保留原样。
4. 识别失败的文件仍可浏览和播放，用文件名作片名。

`series_key`：有 TMDB ID 时用 `tmdb:tv:<id>` 或 `tmdb:movie:<id>`，否则用规范化后的剧名（小写、去标点），加年份（如有）。翻译的剧集背景和对照表按它共用（TRN-18）。

### 6.3 资料与图片（LIB-02、LIB-03）

- TMDB：只用用户填的 Read Access Token；请求带 `language=zh-CN`；后台队列最多 4 个并发，同一剧名或季的请求合并；遇 429 按 `Retry-After` 等待，最多重试 3 次。
- 海报缓存到 `Cache\posters\`。没有 Key 或没有结果时，用本地截帧当海报。
- 截帧：另开一个不显示画面的 libmpv 实例，设 `vo=image`、`ao=null`、`start=10%`、`frames=1`，输出 JPEG 到 `Cache\frames\`，任务串行执行。
- 手动改选 TMDB 条目只改 `media_item` 的资料绑定，媒体 ID 不变，观看历史和翻译缓存不受影响（LIB-03）。
- “关于”页注明 TMDB 数据来源。
