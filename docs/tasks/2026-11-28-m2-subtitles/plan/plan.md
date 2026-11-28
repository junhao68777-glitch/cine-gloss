# M2 字幕实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从 T01 连续做到 T06，T07 等用户的真机检查结果。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 播放时能看英文字幕：打开视频就在后台读出 MKV、MP4 内嵌和外挂 SRT / ASS 的英文文字字幕并缓存；自动选出完整对白轨，可在“音轨和字幕”菜单里改选并按视频记住；应用自己排版字幕（学习模式），三种显示模式并记住选择，ASS 轨可切到 mpv 原样渲染；上一句、下一句、重播当前句、单句循环；右侧面板的字幕列表可点句跳转。设置页加“字幕”组（字号、离底部的距离）。

**架构：** Core.Subtitles 定义条目模型、`ISubtitleSource`、加载编排（`SubtitleLoader`：缓存命中判断、`source_hash`、对齐）、选轨评分、当前条目查找和逐句跳转规则，全部是纯逻辑。Infrastructure 自写 EBML 和 MP4 box 读取器、SRT / ASS 文本解析器，组合成 `LocalSubtitleSource`；SQLite 存提取缓存和每个视频的字幕选择；`MpvPlaybackEngine` 增加字幕轨选择、外挂文件加入、`sub-start` 观察和 AB 循环。Presentation 的 `PlayerSubtitles` 协调一次播放的字幕状态，`SubtitleLinePresenter` 决定每种显示模式下画什么；App.Windows 用 `SubtitleOverlay`（每个词一个 `Run`、合成层阴影）和 `SubtitleListPanel` 显示。

**技术栈：** .NET SDK 10.0.404；WinUI 3 `Microsoft.WindowsAppSDK` 1.8.260921001；libmpv v0.42.0；已有包 `Microsoft.Data.Sqlite` 10.0.15、`CommunityToolkit.Mvvm` 8.4.2、`Microsoft.Extensions.DependencyInjection` 10.0.15；测试 `xunit.v3` 4.0.3（Microsoft Testing Platform）。**M2 不新增 NuGet 包**：压缩用 BCL 的 `System.IO.Compression`，Windows-1252 解码用 BCL 的 `CodePagesEncodingProvider`。开发工具沿用 `tmp/deps/` 下的 ffmpeg 9.1、mkvtoolnix 103.0。

**规格：**

- 需求：`E:\watch\docs\requirements.md` 的 SUB-01、SUB-03、SUB-04、SUB-08、SUB-09、PLY-06、PLY-07（本计划改写后的验收）、SUB-05（只做结构）、NFR-01、NFR-04。
- 界面：`E:\watch\docs\product-design\product-design-player.md` 第 1 节 UX-PLY-02～05、第 2 节 UX-SUB-01～05、第 3 节 UX-SUB-12、UX-SUB-13、6.3 键盘表；`E:\watch\docs\product-design\product-design.md` 第 4 节设置“字幕”组前两项、UX-SET-02；原型 `E:\watch\docs\product-design\prototypes\player.html`（字幕和列表的样式数值）。
- 技术方案：`E:\watch\docs\architecture\architecture-player.md` 第 3 节（3.1～3.4）、1.3；`E:\watch\docs\architecture\architecture.md` 2.1、2.2（Subtitles 接口）、4.1（`subtitle_track_cache`、`media_subtitle_choice`）、第 5 节日志规则、第 7 节测试策略。
- 任务与验收：`E:\watch\docs\roadmap.md` 第 2 节流程、第 3 节 M2 表（本计划改写后的 v1.4）。
- 会话中定稿的内容和规划时核实的事实：本计划“规格依据”节。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。任务之间有先后依赖（接口逐个任务累积，`PlayerPage` 和 `PlayerViewModel` 每个界面任务都要改），每个任务的 PR 合并后才开始下一个。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-28-m2-subtitles\plan\plan.md`

**创建时间：** 2026-11-28 14:46（UTC+08:00）

**计划状态：** 已完成（2026-11-28，最终 SHA b82409b）

“计划状态”只取三种值：`待执行`、`执行中`、`已完成（<本地日期>，最终 SHA <短 SHA>）`。它是判断计划是否仍在进行的唯一标记，执行开始和整体交付时各更新一次。

## 规格依据

### 会话中定下的决定（2026-11-28，用户选“按推荐来”）

1. **AB 循环做成单句循环**：R 键开关“循环当前句”，区间为该句 `[Start, End)`，用 mpv 的 `ab-loop-a`、`ab-loop-b`；不做自由设定 A、B 点。规划时已改写 PLY-07 验收和键盘表（见“规划时改动的文档”）。
2. **拆出 `m2/cue-navigation`**：上一句、下一句、重播、单句循环（PLY-06、PLY-07）从 `m2/subtitle-view` 拆出，M2 共 6 个代码任务。
3. **设置页“字幕”组放进 `m2/subtitle-view`**：原文字号、译文字号、离底部的距离。第三项“手动暂停时自动显示译文”属于 SUB-07，随单句译文所在的里程碑加。
4. **M2 还没有译文**：双语模式在原文下方显示灰字“未翻译”；只显示译文模式改为显示原文并加“未翻译，显示原文”标签。SUB-03 在 M2 验收“切换立即生效、记住上次选择”。
5. **一次读出所有候选轨**：自动选轨的复核要用条目数，所以英文和未标注语言的全部文字轨（含强制字幕）一次读出并缓存，不只读初选的那一条。
6. **需要用户眼睛的检查放在 M2 末尾一次做**（T07）：ASS 原样模式与参考播放器对比、真实 4K 片源上的字幕观感。T01～T06 的 PR 把这些项写成“未验证（T07 用户检查）”照常合并；不通过时另开修复任务。

### 规划时补定的细节（规格没写，按此执行）

| 项 | 决定 |
| --- | --- |
| 外挂字幕解析 | **不用 libse，自写 SRT、ASS 解析**（见“规划时核实的事实”中 libse 5.4.0 的传递依赖）。编码：有 BOM 按 BOM（UTF-8、UTF-16 LE/BE）；否则严格 UTF-8 解码成功即 UTF-8；否则 Windows-1252。只翻译英文字幕，不做 GBK 等中文编码探测。T02 改 architecture.md 技术栈表、第 8 节组件表和 `THIRD-PARTY-NOTICES.md`，删去 libse |
| 轨道 ID | `SubtitleTrack.Id`：MKV `mkv:<TrackNumber>`，MP4 `mp4:<track_ID>`，外挂 `file:<文件名>`（只含文件名，不含目录）。缓存和 `media_subtitle_choice` 都存这个 ID |
| 和 mpv 轨道对应 | 内嵌轨：mpv `track-list` 的 `src-id` 等于 MKV `TrackNumber` / MP4 `track_ID`；外挂轨：先 `sub-add <路径> auto` 加入，再按 `external-filename`（完整路径，不区分大小写）对应 |
| 语言 | MKV 没有 `Language` 元素时按 Matroska 默认值 `eng`；有 `LanguageBCP47` 时以它为准。“英语”= `en`、`eng` 或以 `en-` 开头（不区分大小写）；“未标注”= `null`、空串或 `und`。外挂文件从文件名里视频名之后、扩展名之前的点分段取：`en`/`eng`/`english` 为英语，`forced` 置强制，其余段忽略；没有语言段为未标注 |
| 外挂文件匹配 | 与视频同目录，扩展名 `.srt` 或 `.ass`（不区分大小写），文件名等于视频文件名（不含扩展名）或以“视频文件名 + `.`”开头；按文件名序数排序。标题取文件名 |
| 条目文本 | 所有读取器把 CRLF、CR 统一成 LF，其余原样保留（SRT 的 `<i>` 等标签留在 `Text`）。显示和对齐用 `CueText.ForDisplay`：去掉 `<…>` 标签和残留的 `{…}` 块，再去掉首尾空白 |
| ASS 的 `Text` 与 `RawAss` | `Text` = 去掉 `{…}` 覆盖块；`\N`、`\n` 换成换行；`\h` 换成空格；覆盖块里出现 `\p<非 0>` 后到 `\p0` 之前的绘图文字丢弃。`RawAss` = `Dialogue: <Layer>,<Start>,<End>,<Style>,<Name>,<MarginL>,<MarginR>,<MarginV>,<Effect>,<Text 原文>`，时间格式 `h:mm:ss.cc`（与 mkvextract 导出相同）。外挂 ASS 只取 `[Events]` 里的 `Dialogue:` 行，按该节 `Format:` 行的字段顺序取值；`Comment:` 行跳过 |
| MKV 结束时间 | 有 `BlockDuration` 用它；否则用轨道 `DefaultDuration`；都没有时用同轨下一条的开始时间，最后一条为开始后 5 秒 |
| MKV 不支持的情形 | 带 lacing 的字幕块、zlib 和 header stripping 以外的压缩、加密：该轨读取失败（原因码 `unsupported-lacing` / `unsupported-compression` / `encrypted`），其他轨照常 |
| MKV 读取路径 | 目标轨在 `Cues` 里的每个 `CueTrackPositions` 都带 `CueRelativePosition` 时走 Cues 路径；否则对所有这类轨一起顺序扫描一遍 `Cluster`。同一块被多个 CuePoint 指向时只读一次（按簇位置 + 相对位置去重） |
| MP4 时间 | 解码时间累加 `stts`，减去字幕轨编辑列表第一个非空编辑的 `media_time`，加上前面空编辑（`media_time = -1`）的时长（按 `mvhd` 时间刻度换算），再按 `mdhd` 时间刻度换成时间；结束 = 开始 + 样本时长。文本长度为 0 的样本是空档，跳过。有 `mvex`（分片 MP4）时该轨读取失败（`unsupported-fragmented`） |
| 提取器版本 | `mkv-1`、`mp4-1`、`srt-1`、`ass-1`，放在 `SubtitleTrack.ExtractorVersion`。缓存命中要求媒体 ID、轨道 ID、提取器版本、源文件大小、修改时间全部相同 |
| `source_hash` | SHA-256（UTF-8），输入为 `<条目数>` + `\n` + 各条 `Text` 用 `\n` 连接；输出小写十六进制 |
| 缓存条目格式 | GZip 压缩的 JSON 数组 `[{"s":<开始 ticks>,"e":<结束 ticks>,"t":"<Text>","a":"<RawAss 或省略>"}]`，顺序即 `Index` |
| 时间对齐 | mpv 选中翻译轨（`sub-visibility=no`）。每次 `sub-start` 变化时在事件线程上同时读 `sub-text`；与读取器条目按 `CueText.ForDisplay` 后把换行换成空格比较，开始时间相差 10 秒以内的同文条目里取最近的。收集到 3 条不同条目后取偏差中位数；绝对值 > 50 ms 时整体平移（以 mpv 为准），只做一次。外挂轨不做对齐 |
| 选轨评分 | 候选：非图形、英语或未标注、不像强制字幕（`IsForced` 或标题含 `forced`，不区分大小写）。条目数已知时只在读取成功且条数 > 0 的候选里选：与最大条数相差小于 10% 的候选中，标题不含整词 `SDH`、`Full`（不区分大小写）的优先，再按条数多，再按轨道顺序。条目数未知时：标题不含 `SDH`、`Full` 的优先，再按轨道顺序 |
| 字幕菜单 | “音轨”按钮改名“音轨和字幕”。菜单：实际输出（灰）→ 音轨 → 分隔线 → 灰字标题“英文字幕轨（用来翻译和查词）”→ 每条英文 / 未标注的文字轨一项（单选）→ 英文 / 未标注的图形轨（不可选）→ ASS 轨被选中时一项“原样显示 ASS 样式（不能查词）”（开关，T04）。读取中显示灰字“正在读取字幕… <n>%”；没有候选时灰字“没有英文文字字幕”。非英文轨不列出 |
| 字幕轨名 | `<标题；没有标题时“英语”/“未标注语言”/语言代码> · <SRT / ASS / SSA / MP4 文字 / 图形字幕，不能翻译>`，再按需追加 ` · 外挂`、` · 强制`、` · <n> 条`、` · 自动选择`（评分选出的那条）、` · 读取失败`。选中提示 `字幕：<标题部分>` |
| 显示模式 | 存 `settings.json` 的 `subtitle.displayMode`，全局记住。M 键循环 原文 → 双语 → 译文 → 原文；提示 `字幕：原文` / `字幕：双语` / `字幕：译文`。控制栏按钮内容为字幕图标（Segoe Fluent Icons `\uED1E`）加“原文 / 双语 / 译文”，点开菜单“只显示原文 / 双语 / 只显示译文” |
| 字幕样式数值 | 原文白色、半粗体、行高 1.35；字号 小 / 中 / 大 / 特大 = 26 / 30 / 36 / 42。译文 #FFE9A8、行高 1.4，字号 21 / 25 / 30 / 35；只显示译文时用原文字号。状态小字（“未翻译”）16、#B4B4BC、底 #8C000000、内边距 10,3、圆角 6。“未翻译，显示原文”标签 12、#F2B040、底 #99000000、内边距 6,1、圆角 4、左距 8。行间距 6；最大宽度为视频区宽度的 82%；居中。阴影：两层合成 `DropShadow`（模糊 4、偏移 0；模糊 6、偏移 y=2），黑色、不透明 |
| 字幕位置 | 底边距：控制栏显示时 120，淡出后 48；“较高”“更高”分别再加 48、96。位置变化用 200 ms 动画，与控制栏淡出同步；条目切换本身不加动画（UX-VIS-08） |
| 读取进度 | 读取中且没有条目时，字幕区显示状态小字“正在读取字幕… <n>%”；读取失败或没有候选时字幕区不显示任何内容 |
| ASS 原样模式 | 按视频存进 `media_subtitle_choice.use_original_ass_style`。开：隐藏字幕层，`sid=<该轨>`、`sub-visibility=yes`；关：`sub-visibility=no`。提示 `字幕：原样样式` / `字幕：学习模式`。原样模式下按 M 只提示“原样模式不能切换显示模式”，模式不变 |
| 逐句跳转 | 容差 10 ms。参照句 = 开始时间 ≤ 位置 + 10 ms 的最后一句。下一句 = 参照句的后一句（没有参照句时为第一句）；上一句 = 位置在参照句 `[Start, End)` 内时为参照句的前一句，在其后的空档里时为参照句本身；重播 = 参照句。目标不存在时不跳转、不提示。没有条目时按 A / D / S / R 提示“没有可用的字幕” |
| 单句循环 | R：未循环时对“重播”的那句设 `ab-loop-a/b` 并跳到开始，提示 `单句循环：开`；循环中再按 R 清除，提示 `单句循环：关`。循环中按上一句、下一句或在字幕列表点句：循环移到目标句。循环中用进度条或 ← / → 跳转、切换字幕轨：清除循环并提示 `单句循环：关` |
| 控制栏（M2） | 左：播放 / 暂停、上一句、下一句、音量、时间；右：显示模式、音轨和字幕、倍速、面板、全屏。翻译按钮和进度条着色到 M4。没有条目时上一句、下一句按钮不可用 |
| 右侧面板 | 宽 400，背景 #17171B，左边 1 px 线 #1FFFFFFF；打开时视频区缩到左边。标签页“字幕列表”“翻译过程”；“翻译过程”在 M2 只显示一行灰字“尚未接入翻译”。L 键和“面板”按钮开关；每次打开视频默认关闭。Esc 顺序：菜单 → 面板 → 退出播放页 |
| 字幕列表 | 每行左边开始时间（`TimeText.Format`，12、#7C7C86），右边按显示模式的文字（规则同字幕层，见 T04 `SubtitleLinePresenter`）。当前句 = 参照句，底色 #2E4C7DFF。当前句变化时滚到列表中部；鼠标停在列表上时暂停自动滚动，移出后恢复。点一行跳到该句开始时间 |
| 日志白名单（新增） | `subtitle.loaded ms= tracks= candidates= cached= read= failed= method=`（`method` 为 `cues`、`scan`、`mp4`、`file` 或 `none`）；`subtitle.failed track=<轨道在列表中的序号> reason=<原因码或异常类型名>`；`subtitle.aligned offset_ms= applied=`。不写路径、文件名、字幕文字 |

### 规划时核实的事实（2026-11-28）

- **真实片源**（路径只在 `E:\watch\CLAUDE.local.md`）：用临时脚本 `E:\watch\tmp\m2-plan\ebml_probe.py` 只读解析了 SeekHead、Tracks、Cues，耗时 0.21 s。
  - 29 条轨，27 条字幕轨都是 `S_TEXT/UTF8`；`TimestampScale` 1 000 000；首个簇时间 0；写入程序 mkvmerge v68.0.0。
  - 英文轨是 `TrackNumber` 3，没有 `Language` 元素（即 `eng`）、没有标题、没有默认标志；默认轨是简体中文（`TrackNumber` 4）。
  - `Cues` 约 287 KB，覆盖全部 27 条字幕轨，每个 `CueTrackPositions` 都有 `CueRelativePosition`；英文轨 415 个 CuePoint，简繁中文各 472。所以真实片源走 Cues 路径。
- **合成样片**（`tmp/samples/`，由 `scripts/New-TestSamples.ps1` 生成，CI 同样生成）：
  - `sample.mkv`：视频 1、音轨 2～3，字幕 `TrackNumber` 4 `Full`（SRT）、5 `Styled`（ASS）、6 `Forced`（SRT，`FlagForced`）、7 `Zlib`（SRT，zlib 压缩）；都没有 `Language` 元素（mkvmerge 对 `eng` 不写）；四条字幕轨都在 `Cues` 里，各 20 个 CuePoint。`sample-nocues.mkv` 相同但没有 `Cues`。
  - 台词来自 `scripts/samples/dialogue.txt` 的 20 行；第 i 条（从 0 起）开始于 2.0 + 2.5i 秒，长 2 秒；带 `!` 的 3 行进强制轨；`|` 是换行；ASS 第 4 条带 `{\i1}…{\i0}`。
  - `sample.mp4`：字幕 `mov_text`，`track_ID` 3，`mdhd` 时间刻度 1 000 000，编辑列表 `media_time` 0，语言 `eng`；`external/clip.mp4` 旁有 `clip.srt`、`clip.ass`。
- **libmpv 0.42 探测**（临时脚本 `E:\watch\tmp\m2-plan\mpv_probe.py`，`vo=null`、`ao=null`、`sub-visibility=no`）：
  - 字幕轨字段有 `id`、`src-id`、`ff-index`、`lang`（mpv 给出 `en`）、`title`、`codec`（`subrip`、`ass`、`mov_text`）、`default`、`forced`、`external`、`external-filename`。`sample.mkv` 的 `src-id` 为 4～7，与 `TrackNumber` 一致；`sample.mp4` 字幕 `src-id` 3。
  - mpv 打开时自动选中了强制轨（`sid=3`）。`sub-add <路径> auto` 返回 0，新轨 `external=true`、`external-filename` 为完整路径、`title` 为文件名、未选中。
  - `sub-visibility=no` 时设 `sid` 后，`sub-start`、`sub-end`、`sub-text` 照常可读：`sample.mkv` 在 2.5、10.333、30.0 秒处 `sub-start` 为 2.0、9.5、29.5，与样片设计一致；空档处 `sub-start` 取不到。`sample.mp4` 在 2.333 秒处 `sub-start` 2.0。ASS 轨的 `sub-text` 已去掉 `{\i1}`，`\N` 变成换行。
  - `ab-loop-a=2`、`ab-loop-b=4` 后播放 5.5 秒，`time-pos` 始终在 2.0～3.79 之间；设为 `no` 即清除；`ab-loop-count` 默认 `inf`。
- **libse 5.4.0**（下载到 `E:\watch\tmp\m2-plan\` 只读查看 nuspec）：本体 3.1 MB，依赖 `SkiaSharp` 3.119.4（带原生图形库）和 `UTF.Unknown` 2.8.0（许可证 MPL-1.1）。architecture 原先只记了 libse 本身的 MIT。只为解析 SRT、ASS 引入这两个依赖不划算，所以改为自写解析器（见上表）。
- **现有代码**：
  - `MpvPlaybackEngine` 固定 `sub-visibility=no`、`secondary-sub-visibility=no`；`Seek` 用 `absolute+exact`；属性观察表 `ObservedProperties` 按下标注册。
  - `MediaTrack` 是位置参数记录，已有测试按位置构造；新字段用 `init` 属性加，不改构造参数。`PlaybackState.AudioOutput` 已用同样做法。
  - `PlayerViewModel` 165 行、`PlayerPage.xaml.cs` 462 行；字幕层和列表做成独立 `UserControl`，字幕状态放进 `PlayerSubtitles`，不继续堆进这两个文件。
  - `JsonSettingsStore` 用 camelCase、无枚举转换器；`Normalize` 负责非法值回落。
  - `media_item` 在同一路径的大小或修改时间变化时保留媒体 ID（M1 决定），所以缓存行必须另存源文件大小和修改时间。
  - 迁移已有 `0001_media_item.sql`、`0002_watch_history.sql`。
  - CI（`.github/workflows/ci.yml`）在构建前下载 ffmpeg、mkvtoolnix 并运行 `New-TestSamples.ps1 -ToolSource deps`；`paths-ignore` 只对整个 PR 的改动生效，代码 PR 里后推的纯文档提交仍会触发 CI。
  - `scripts/Invoke-AppWindow.ps1` 要求应用在前台；后台进程启动的应用拿不到前台。M1 收尾时用置顶加真实鼠标点击标题栏解决（临时脚本 `E:\watch\tmp\focus-fix\repro2.ps1` 的 `Real` 类），T03 把它做成正式的 `-Action Activate`。
  - 启动应用、跑长命令时，子进程继承句柄会让命令行工具等不到结束；这类命令放后台运行，结束后按进程 ID 清理 CineGloss 进程。
  - `scripts/New-TestSamples.ps1` 现在一开始就删除整个 `tmp/samples/`；该目录下还有 `New-DecodeSamples.ps1` 生成的 `decode/`（6 个解码样片，均无字幕轨）和手动放进 `external/` 的两个 HDR 片段。T01 改脚本只删自己的产物，并在运行前备份这些文件。

### 规划时改动的文档（随 T01 提交）

- `docs/roadmap.md` 升到 v1.4：M2 表改写（`m2/mp4-external` 去掉 libse；`m2/subtitle-view` 去掉跳转类内容、加设置“字幕”组和字幕下移；新增 `m2/cue-navigation`）。
- `docs/requirements.md` 升到 v1.5：PLY-07 改为“单句重放、单句循环”。
- `docs/product-design/product-design-player.md` 升到 v1.2：6.3 键盘表加 R。
- `docs/status.md`：M2 进行中，“进行中任务”列出本任务目录。
- 本计划集文件夹。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文。
- 构建环境：每个 shell 先 `source tmp/m1-env.sh`（Git Bash）或设置同样的环境变量（NuGet 缓存、`TEMP` 在 E 盘，代理 `127.0.0.1:10808`）。解决方案路径是 `source/CineGloss.slnx`。
- 流程（roadmap 2.1）：
  - 每个任务一个分支 `m2/<名称>` 和一个 PR，分支从最新的 `main` 拉出；
  - 提交信息带类型前缀和任务编号（如 `feat: read Matroska subtitle tracks (T01)`），末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`。描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前先自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 合并条件：本任务验收满足，且 PR **最新提交**的检查全部结束并为 `pass`。等 CI 结束用所在环境的 PR 状态工具；没有这类工具时运行一次 `gh pr checks <号> --watch`。有 `pending` 时不合并。只改文档的 PR（T07）没有检查，`gh pr checks` 报告无检查时直接合并；
  - 合并用 `gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 仓库里不放密钥、个人数据、影视字幕原文（C-02）。真实片源路径只在 `CLAUDE.local.md`；需要它的测试和检查通过环境变量 `CINEGLOSS_REAL_MKV` 传入，路径和字幕文字不写进计划、验收、记录、日志、测试输出和 PR。
- **数据目录**：开发启动一律用 `scripts/Start-App.ps1`（未设置 `CINEGLOSS_DATA_DIR` 时用 `<仓库>\tmp\appdata\`）。需要从空库开始的检查把 `CINEGLOSS_DATA_DIR` 设为 `tmp/appdata-m2-<任务>` 这样的新目录，不删除 `tmp/appdata`（里面有 M1 检查留下的观看记录）。测试临时目录用 `TestPaths.NewTempDirectory()`，删除前 `SqliteConnection.ClearAllPools()`。
- **应用进程**：`Start-App.ps1` 和截图检查放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `Invoke-AppWindow.ps1 -Action Activate`（T03 起可用；T02 只看日志，不截图）。
- **日志白名单**：M1 已有的事件不变，M2 只新增“规划时补定的细节”表最后一行的三个事件。
- C# 代码：可空引用开启，警告视为错误；不写占位类型；接口只加本计划用到的成员。App.Windows 里引用 `Windows.*` 命名空间时用文件顶部 `using` 或 `global::Windows.`。
- 依赖方向（architecture 第 2 节，由 `ProjectDependencyTests` 检查）：Core 不加包；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；Infrastructure 不用 Windows 专用 API。字幕层、列表和合成层阴影在 App.Windows。
- 已有测试不删除、不放宽；改动接口时同步更新受影响的假对象（`FakePlaybackEngine` 等）。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/`、本计划集文件夹 `docs/tasks/2026-11-28-m2-subtitles/`、`docs/status.md`、`docs/roadmap.md`、`docs/requirements.md`（只限 PLY-07 和版本行）、`docs/product-design/product-design-player.md`（只限 6.3 键盘表和版本行）、`docs/architecture/architecture.md`、`docs/architecture/architecture-player.md`、`THIRD-PARTY-NOTICES.md`（只删 libse 一行）、`E:\watch\CLAUDE.local.md`（只改片源说明里的字幕轨数），以及 `E:\watch\tmp\` 下的临时目录。
- 禁止：读取或复制 `E:\电影翻译` 的 `private/`、`data/`；改 `.github/workflows/`；新增 NuGet 包；在 C 盘写测试或开发数据；复制真实片源或其字幕内容进项目。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条主流程；CI 跑全部测试。界面检查用 `scripts/Invoke-AppWindow.ps1` 截图并读图，判据写在各步骤里。需要用户眼睛的项记为“未验证（T07 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：每个任务推送 `m2/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支（roadmap 2.1 的固定流程）；在本机启动、关闭 CineGloss 开发构建；只读打开真实片源。M2 不安装软件、不下载新依赖、不推 tag、不改仓库设置或系统设置（HDR、显示缩放不动）。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围（例如发现必须新增 NuGet 包、必须改 CI、或要改用 FFmpeg 命令行提取字幕，后者是 roadmap 2.6 需要用户确认的操作）；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 真实大文件上 Cues 路径漏掉条目（CuePoint 没覆盖每个字幕块） | Cues 路径与顺序扫描结果完全一致；不一致时以顺序扫描为准并记进 record | T01 `RealSource_paths_agree`（显式测试，步骤 9） |
| 源文件替换后（同路径、大小或修改时间变了）仍读到旧缓存 | 缓存不命中，重新读取并覆盖 | T02 `SubtitleLoaderTests.Cache_misses_when_file_size_or_time_changed` |
| mpv 与读取器时间轴不一致（容器起始偏移、编辑列表） | 偏差 ≤ 50 ms；超过时整体平移到 mpv 时间轴 | T02 `SubtitleTimingTests`、`CueTimeAlignerTests` |
| 播放 4K 时后台提取占用界面线程或拖慢开播 | 提取在线程池上运行；`playback.started ms` 不比 M1 基线（约 0.4 s）明显变慢 | T02 步骤 10 日志对比 |
| 单句循环与普通跳转互相干扰（循环中拖进度条却被拉回） | 普通跳转清除循环；逐句跳转移动循环 | T05 `PlayerViewModelNavigationTests.Seeking_clears_cue_loop`、`Next_moves_loop_to_target` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Subtitles/Cue.cs` | `Cue`、`CueDraft`、`Cues.Build`（稳定排序并编号） | T01 |
| `source/CineGloss.Core/Subtitles/SubtitleTrack.cs` | `SubtitleFormat`、`SubtitleTrack` | T01 |
| `source/CineGloss.Core/Subtitles/ISubtitleSource.cs` | `ISubtitleSource`、`SubtitleReadResult`、`ISubtitleSourceFactory` | T01（工厂 T02） |
| `source/CineGloss.Core/Subtitles/AssText.cs` | ASS 覆盖块去除、`RawAss` 行格式、ASS 时间格式 | T01 |
| `source/CineGloss.Core/Subtitles/CueText.cs` | `ForDisplay`（T02）、`Segment` 与 `TextSegment`（T04） | T02、T04 |
| `source/CineGloss.Core/Subtitles/SubtitleLanguage.cs`、`SourceHash.cs`、`CueTimeAligner.cs`、`SubtitleLoader.cs` | 语言判断、`source_hash`、时间对齐、加载编排 | T02 |
| `source/CineGloss.Core/Subtitles/SubtitleTrackScorer.cs` | 自动选轨 | T03 |
| `source/CineGloss.Core/Subtitles/CueTimeline.cs` | 当前条目查找 | T04 |
| `source/CineGloss.Core/Subtitles/SubtitleDisplayMode.cs` | 三种显示模式枚举 | T04 |
| `source/CineGloss.Core/Subtitles/CueNavigation.cs` | 上一句、下一句、重播目标 | T05 |
| `source/CineGloss.Core/Abstractions/ISubtitleTrackCache.cs`、`ISubtitleChoiceRepository.cs` | 缓存与选择的仓储接口和记录 | T02、T03 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | 加 `SubtitleSettings` | T04 |
| `source/CineGloss.Core/Playback/IPlaybackEngine.cs`、`PlaybackState.cs`、`MediaTrack.cs` | 字幕轨选择、外挂文件、`EngineSubtitle`、`SourceId`、`ExternalFileName`（T02）；`SetLoop`（T05） | T02、T05 |
| `source/CineGloss.Core/Input/InputAction.cs`、`KeyChord.cs`、`KeyboardBindings.cs` | `ToggleCueLoop`、`InputKey.R` | T05 |
| `source/CineGloss.Infrastructure/Subtitles/Matroska/*.cs` | `EbmlReader`、`MatroskaIds`、`MatroskaSubtitleReader` | T01 |
| `source/CineGloss.Infrastructure/Subtitles/Text/SrtParser.cs`、`AssFileParser.cs` | SRT、ASS 文本解析 | T01 |
| `source/CineGloss.Infrastructure/Subtitles/Text/SubtitleFileDecoder.cs` | 外挂文件编码判断 | T02 |
| `source/CineGloss.Infrastructure/Subtitles/Mp4/Mp4SubtitleReader.cs` | MP4 tx3g 读取 | T02 |
| `source/CineGloss.Infrastructure/Subtitles/ExternalSubtitleFinder.cs`、`LocalSubtitleSource.cs`、`LocalSubtitleSourceFactory.cs` | 外挂文件查找；按扩展名选容器读取器并合并外挂轨 | T02 |
| `source/CineGloss.Infrastructure/Storage/SqliteSubtitleTrackCache.cs`、`Migrations/0003_subtitle_track_cache.sql` | 提取缓存 | T02 |
| `source/CineGloss.Infrastructure/Storage/SqliteSubtitleChoiceRepository.cs`、`Migrations/0004_media_subtitle_choice.sql` | 每个视频的字幕选择 | T03 |
| `source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | 枚举按字符串存取、字幕设置回落 | T04 |
| `source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs`、`MpvTrackListParser.cs` | `sid`、`sub-visibility`、`sub-add`、`sub-start` 观察、`src-id`、`external-filename`（T02）；`ab-loop`（T05） | T02、T05 |
| `source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs` | 一次播放的字幕协调：加载、选轨、mpv 同步、对齐（T02/T03），当前行与模式（T04），跳转与循环（T05），列表（T06） | T02～T06 |
| `source/CineGloss.Presentation/Player/Subtitles/EngineTrackMatcher.cs` | `SubtitleTrack` → mpv 轨道 ID | T02 |
| `source/CineGloss.Presentation/Player/Subtitles/SubtitleTrackItem.cs`、`Presentation/Text/SubtitleTrackLabel.cs` | 菜单项与轨道名 | T03 |
| `source/CineGloss.Presentation/Player/Subtitles/SubtitleLinePresenter.cs`、`SubtitleClock.cs` | 显示规则；位置插值 | T04 |
| `source/CineGloss.Presentation/Player/Subtitles/SubtitleListItem.cs` | 列表行 | T06 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs`、`PlayerViewAction.cs` | 把字幕相关输入转给 `PlayerSubtitles`；面板状态与返回顺序 | T02～T06 |
| `source/CineGloss.Presentation/Settings/SettingsViewModel.cs` | “字幕”组三项 | T04 |
| `source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml(.cs)`、`Controls/TextShadow.cs` | 学习模式字幕层、合成层阴影 | T04 |
| `source/CineGloss.App.Windows/Controls/SubtitleListPanel.xaml(.cs)` | 右侧面板 | T06 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)` | 接入字幕、菜单、按钮、面板 | T02～T06 |
| `source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)` | “字幕”组 | T04 |
| `source/CineGloss.App.Windows/AppServices.cs` | 注册缓存、选择仓储、字幕源工厂、加载器 | T02、T03 |
| `source/CineGloss.App.Windows/Input/VirtualKeyMap.cs` | R 键 | T05 |
| `scripts/New-TestSamples.ps1` | ASS 样片加定位和颜色行；用 mkvextract 导出期望结果到 `tmp/samples/expected/` | T01 |
| `scripts/Invoke-AppWindow.ps1` | 加 `-Action Activate` | T03 |
| `source/tests/CineGloss.Core.Tests/Subtitles/*.cs` | Core 字幕规则测试 | T01～T05 |
| `source/tests/CineGloss.Infrastructure.Tests/Subtitles/*.cs`、`Storage/*Subtitle*Tests.cs`、`Mpv/MpvPlaybackEngineTests.cs` | 读取器、解析器、缓存、选择、引擎字幕与循环 | T01～T05 |
| `source/tests/CineGloss.Presentation.Tests/**` | `PlayerSubtitles`、显示规则、跳转、面板、设置；假对象 | T02～T06 |
| `docs/tasks/2026-11-28-m2-subtitles/acceptance.md`、`record.md` | 验收结果；过程决定 | T01 建，各任务登记，T07 收尾 |
| `docs/architecture/architecture.md`、`architecture-player.md`、`THIRD-PARTY-NOTICES.md` | 接口、实现标注、组件清单同步 | T01～T06 按步骤 |

### 共享接口

以下名称和签名在各任务中保持一致。命名空间为 `CineGloss.<项目>.<文件夹>`。

**Core.Subtitles（T01）**

```csharp
public enum SubtitleFormat { Srt, Ass, Ssa, MovText, Graphic }
public sealed record Cue(int Index, TimeSpan Start, TimeSpan End, string Text, string? RawAss);
public readonly record struct CueDraft(TimeSpan Start, TimeSpan End, string Text, string? RawAss);
public static class Cues {
    // 按 Start 稳定排序（Start 相同保持输入顺序），Index 从 0 连续编号；End < Start 时把 End 设为 Start
    public static IReadOnlyList<Cue> Build(IEnumerable<CueDraft> drafts);
}
public sealed record SubtitleTrack(string Id, string? Language, string? Title, bool IsForced, SubtitleFormat Format) {
    public bool IsExternal { get; init; }
    public int? ContainerTrackNumber { get; init; }   // MKV TrackNumber / MP4 track_ID，对应 mpv src-id
    public string? ExternalPath { get; init; }        // 外挂文件完整路径
    public string ExtractorVersion { get; init; } = "";
}
public sealed record SubtitleReadResult(
    IReadOnlyDictionary<string, IReadOnlyList<Cue>> Cues,    // 键为轨道 ID
    IReadOnlyDictionary<string, string> Failures,            // 轨道 ID → 原因码
    string Method);                                          // cues / scan / mp4 / file
public interface ISubtitleSource {
    ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct);
    // 一次读出多条轨；progress 报 0～1
    ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct);
}
public static class AssText {
    public static string ToPlainText(string assText);
    public static string FormatTime(TimeSpan time);                    // h:mm:ss.cc，厘秒截断
    public static string FormatDialogue(string layer, TimeSpan start, TimeSpan end, string style, string name,
        string marginL, string marginR, string marginV, string effect, string text);
}
```

**Core.Subtitles、Core.Abstractions（T02）**

```csharp
public interface ISubtitleSourceFactory { ISubtitleSource Create(IVideoSource video); }
public static class SubtitleLanguage {
    public static bool IsEnglish(string? language);
    public static bool IsUnknown(string? language);
    public static bool IsEnglishOrUnknown(string? language);
}
public static class SourceHash { public static string Compute(IReadOnlyList<Cue> cues); }
public static class CueText { public static string ForDisplay(string text); }
public sealed class CueTimeAligner(IReadOnlyList<Cue> cues) {
    public static readonly TimeSpan Threshold;        // 50 ms
    public TimeSpan? Offset { get; }                  // 决定后为偏差（mpv − 读取器），之前为 null
    public bool Observe(TimeSpan engineStart, string engineText);   // 刚好在这次决定时返回 true
    public static IReadOnlyList<Cue> Shift(IReadOnlyList<Cue> cues, TimeSpan offset);
}
public sealed record LoadedSubtitleTrack(SubtitleTrack Track, IReadOnlyList<Cue> Cues, string SourceHash);
public sealed record SubtitleLoadResult(
    IReadOnlyList<SubtitleTrack> Tracks,                              // 全部轨道（含非英文、图形）
    IReadOnlyDictionary<string, LoadedSubtitleTrack> Loaded,          // 读取成功的候选轨
    IReadOnlyCollection<string> Failed);                              // 读取失败的候选轨 ID
public sealed class SubtitleLoader(ISubtitleTrackCache cache, IAppLog log) {
    public Task<SubtitleLoadResult> LoadAsync(string mediaId, VideoIdentity identity, ISubtitleSource source,
        IProgress<double>? progress, CancellationToken ct);
}
public sealed record CachedSubtitleTrack(string MediaId, string TrackId, string ExtractorVersion,
    long SourceSize, DateTimeOffset SourceLastWriteUtc, string SourceHash, IReadOnlyList<Cue> Cues);
public interface ISubtitleTrackCache {
    CachedSubtitleTrack? Find(string mediaId, string trackId);
    void Save(CachedSubtitleTrack track);                             // 同键覆盖
}
```

`SubtitleLoader` 的候选轨 = `Format != Graphic` 且 `SubtitleLanguage.IsEnglishOrUnknown(Language)` 的轨（含强制）。

**Core.Playback（T02、T05）**

```csharp
public sealed record MediaTrack(...) {               // 原位置参数不变
    public int? SourceId { get; init; }               // mpv src-id
    public string? ExternalFileName { get; init; }    // mpv external-filename
}
public sealed record EngineSubtitle(TimeSpan Start, string Text);
public sealed record PlaybackState(...) {
    public string? SelectedSubtitleTrackId { get; init; }   // mpv sid，no 时为 null
    public EngineSubtitle? EngineSubtitle { get; init; }    // sub-start 取不到或 sub-text 为空时为 null
}
public interface IPlaybackEngine {
    // 原有成员不变，新增：
    void SetEngineSubtitle(string? trackId, bool visible);  // sid=<id>|no；sub-visibility=yes|no
    void AddSubtitleFile(string path);                     // sub-add <path> auto
    void SetLoop(TimeSpan? start, TimeSpan? end);           // T05：ab-loop-a/b，null 写 no
}
```

**Core.Subtitles、Core.Abstractions（T03～T05）**

```csharp
public static class SubtitleTrackScorer {
    public static bool LooksForced(SubtitleTrack track);
    public static string? Choose(IReadOnlyList<SubtitleTrack> tracks, IReadOnlyDictionary<string, int>? cueCounts);
}
public sealed record SubtitleChoice(string MediaId, string TrackId, bool UseOriginalAssStyle);
public interface ISubtitleChoiceRepository { SubtitleChoice? Find(string mediaId); void Save(SubtitleChoice choice); }

public enum SubtitleDisplayMode { Original, Bilingual, Translation }          // T04
public enum TextSegmentKind { Word, Other, LineBreak }
public readonly record struct TextSegment(string Text, TextSegmentKind Kind);
// CueText 增加：
public static IReadOnlyList<TextSegment> Segment(string displayText);       // 词 = [A-Za-z0-9]+(?:['’][A-Za-z0-9]+)*
public sealed class CueTimeline(IReadOnlyList<Cue> cues) {                   // cues 已按 Start 排序
    public IReadOnlyList<Cue> Cues { get; }
    public IReadOnlyList<Cue> ActiveAt(TimeSpan position);                   // Start ≤ p < End，按 Start 升序
    public int? ReferenceIndex(TimeSpan position);                           // Start ≤ p + 10 ms 的最后一句
}
public static class CueNavigation {                                          // T05
    public static readonly TimeSpan Tolerance;                               // 10 ms
    public static Cue? Previous(CueTimeline timeline, TimeSpan position);
    public static Cue? Next(CueTimeline timeline, TimeSpan position);
    public static Cue? Replay(CueTimeline timeline, TimeSpan position);
}
public enum SubtitleTextSize { Small, Medium, Large, ExtraLarge }
public enum SubtitleBottomOffset { Standard, Higher, Highest }
public sealed record SubtitleSettings {
    public SubtitleDisplayMode DisplayMode { get; init; } = SubtitleDisplayMode.Original;
    public SubtitleTextSize OriginalSize { get; init; } = SubtitleTextSize.Medium;
    public SubtitleTextSize TranslationSize { get; init; } = SubtitleTextSize.Medium;
    public SubtitleBottomOffset BottomOffset { get; init; } = SubtitleBottomOffset.Standard;
}
// AppSettings 增加：public SubtitleSettings Subtitle { get; init; } = new();
```

**Infrastructure（T01、T02）**

```csharp
public enum MatroskaReadMode { Auto, CuesOnly, ScanOnly }
public sealed class MatroskaSubtitleReader {
    public const string ExtractorVersion = "mkv-1";
    public static MatroskaSubtitleReader Open(Stream stream);                // 读到第一个 Cluster 为止；非 Matroska 抛 InvalidDataException
    public IReadOnlyList<SubtitleTrack> Tracks { get; }                      // 只含字幕轨（TrackType 17）
    public SubtitleReadResult Read(IReadOnlyCollection<string> trackIds, MatroskaReadMode mode, IProgress<double>? progress, CancellationToken ct);
}
public static class SrtParser { public static IReadOnlyList<CueDraft> Parse(string text); }
public static class AssFileParser { public static IReadOnlyList<CueDraft> Parse(string text); }
public sealed class Mp4SubtitleReader {                                      // T02
    public const string ExtractorVersion = "mp4-1";
    public static Mp4SubtitleReader Open(Stream stream);
    public IReadOnlyList<SubtitleTrack> Tracks { get; }
    public SubtitleReadResult Read(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct);
}
public static class SubtitleFileDecoder { public static string Decode(byte[] bytes); }
public static class ExternalSubtitleFinder { public static IReadOnlyList<SubtitleTrack> Find(string videoPath); }
public sealed class LocalSubtitleSource(IVideoSource video) : ISubtitleSource;
public sealed class LocalSubtitleSourceFactory : ISubtitleSourceFactory;
public sealed class SqliteSubtitleTrackCache(SqliteDatabase database) : ISubtitleTrackCache;
public sealed class SqliteSubtitleChoiceRepository(SqliteDatabase database) : ISubtitleChoiceRepository;   // T03
```

**Presentation（T02～T06）**

```csharp
public static class EngineTrackMatcher { public static string? Find(SubtitleTrack track, IReadOnlyList<MediaTrack> engineTracks); }
public enum SubtitleLoadStatus { Loading, Ready, NoCandidates, Failed }
public sealed record SubtitleTrackItem(string Id, string Label, bool IsSelected, bool IsEnabled, bool IsAss);   // T03
public sealed record SubtitleLine(int CueIndex, IReadOnlyList<TextSegment>? Words, string? Translation,
    bool TranslationUsesOriginalSize, string? StatusText, bool ShowFallbackTag);                             // T04
public static class SubtitleLinePresenter {
    public static SubtitleLine Present(Cue cue, SubtitleDisplayMode mode, string? translation, bool isTranslating);
}
public sealed record SubtitleListItem(int CueIndex, string StartText, SubtitleLine Line);                    // T06
public sealed partial class PlayerSubtitles : ObservableObject, IAsyncDisposable { … }   // 成员按任务逐步加，见各任务 Interfaces
public enum PlayerViewAction { None, CloseMenu, ExitPlayer, ToggleFullScreen }           // 不变；面板在 ViewModel 内关闭
```

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 `m2/mkv-reader` | Core 条目模型与 `ISubtitleSource`；EBML 读取器、SRT / ASS 解析；样片期望导出；真实片源两种路径实测；本计划集和规划改动的文档入库；验收、记录文件 | M1 已完成 | Core.Subtitles、Infrastructure.Subtitles（Matroska、Text）、测试、`scripts/New-TestSamples.ps1`、规划改动的文档 |
| T02 `m2/mp4-external` | MP4 读取、外挂查找与解码、`LocalSubtitleSource`、缓存、`SubtitleLoader`、对齐、引擎字幕接口、`PlayerSubtitles` 后台加载 | T01 已合并 | Core.Subtitles/Abstractions/Playback、Infrastructure.Subtitles/Storage/Mpv、Presentation.Player、App.Windows 接线、architecture 与 NOTICES |
| T03 `m2/track-choice` | 选轨评分、字幕选择仓储、“音轨和字幕”菜单、`Invoke-AppWindow -Action Activate` | T02 已合并 | Core.Subtitles/Abstractions、Infrastructure.Storage、Presentation、App.Windows 播放页、`scripts/Invoke-AppWindow.ps1` |
| T04 `m2/subtitle-view` | 当前条目查找与插值、显示规则、字幕层、三种模式、字幕下移、设置“字幕”组、ASS 原样模式 | T03 已合并 | Core.Subtitles/Abstractions、Infrastructure.Storage（设置）、Presentation、App.Windows |
| T05 `m2/cue-navigation` | 上一句、下一句、重播、单句循环，按钮与 R 键 | T04 已合并 | Core.Subtitles/Input/Playback、Infrastructure.Mpv、Presentation、App.Windows |
| T06 `m2/subtitle-list` | 右侧面板与字幕列表、L 键、返回顺序 | T05 已合并 | Presentation、App.Windows |
| T07 `m2/acceptance` | 用户真机检查结果、M2 收尾文档 | T06 已合并、用户给出检查结果 | `acceptance.md`、`record.md`、`status.md`、本计划 |

## T01：Matroska 字幕读取器

**目标与验收：** Core 有条目模型和 `ISubtitleSource` 接口；Infrastructure 有自写 EBML 读取器 `MatroskaSubtitleReader`，支持 Cues 定位和顺序扫描两种路径、zlib 和 header stripping 压缩，以及 SRT、ASS 文本解析器（roadmap `m2/mkv-reader`，architecture-player 3.1、3.2）。验收：
- 合成样片四条字幕轨的条目和时间与 mkvextract 导出一致；
- `sample.mkv` 的 Cues 路径与 `sample-nocues.mkv` 的扫描路径结果一致；
- header stripping 用测试里构造的块覆盖；
- 在真实片源上两种路径结果一致，耗时记进 record。

本地和 CI 测试通过。

**依赖与已知事实：** “规格依据”里的合成样片结构和真实片源结构。mkvextract 在 `tmp/deps/mkvtoolnix/extracted/mkvtoolnix/`，`New-TestSamples.ps1` 的 `Find-Tool` 已能找到 mkvtoolnix 里的工具；mkvextract 的轨道 ID 从 0 起，`sample.mkv` 的 `TrackNumber` 4～7 对应 mkvextract 的 3～6。规划时改动的文档和本计划集尚未提交，随本任务提交。

**阅读入口：** architecture-player 3.1、3.2；architecture.md 2.2 的 Subtitles 片段；本计划“共享接口”Core.Subtitles（T01）和 Infrastructure 两段；Matroska 规范的元素 ID（`EBML` 0x1A45DFA3、`Segment` 0x18538067、`SeekHead` 0x114D9B74、`Seek` 0x4DBB、`SeekID` 0x53AB、`SeekPosition` 0x53AC、`Info` 0x1549A966、`TimestampScale` 0x2AD7B1、`Tracks` 0x1654AE6B、`TrackEntry` 0xAE、`TrackNumber` 0xD7、`TrackType` 0x83、`CodecID` 0x86、`CodecPrivate` 0x63A2、`Language` 0x22B59C、`LanguageBCP47` 0x22B59D、`Name` 0x536E、`FlagForced` 0x55AA、`DefaultDuration` 0x23E383、`ContentEncodings` 0x6D80、`ContentEncoding` 0x6240、`ContentEncodingScope` 0x5032、`ContentEncodingType` 0x5033、`ContentCompression` 0x5034、`ContentCompAlgo` 0x4254、`ContentCompSettings` 0x4255、`ContentEncryption` 0x5035、`Cues` 0x1C53BB6B、`CuePoint` 0xBB、`CueTime` 0xB3、`CueTrackPositions` 0xB7、`CueTrack` 0xF7、`CueClusterPosition` 0xF1、`CueRelativePosition` 0xF0、`Cluster` 0x1F43B675、`Timestamp` 0xE7、`SimpleBlock` 0xA3、`BlockGroup` 0xA0、`Block` 0xA1、`BlockDuration` 0x9B），本计划已列全，不需要另查。

**Files：**

- Create：
  - `source/CineGloss.Core/Subtitles/Cue.cs`、`SubtitleTrack.cs`、`ISubtitleSource.cs`（`ISubtitleSource`、`SubtitleReadResult`）、`AssText.cs`；
  - `source/CineGloss.Infrastructure/Subtitles/Matroska/EbmlReader.cs`（internal：64 KiB 缓冲、`Position`、`Seek`、`ReadId`、`ReadSize`（返回长度和“未知长度”标志）、`ReadUInt`、`ReadString`、`ReadBytes`、`Skip`）、`MatroskaIds.cs`（internal 常量）、`MatroskaSubtitleReader.cs`；
  - `source/CineGloss.Infrastructure/Subtitles/Text/SrtParser.cs`、`AssFileParser.cs`；
  - `source/tests/CineGloss.Core.Tests/Subtitles/CuesTests.cs`、`AssTextTests.cs`；
  - `source/tests/CineGloss.Infrastructure.Tests/Subtitles/SrtParserTests.cs`、`AssFileParserTests.cs`、`MatroskaSubtitleReaderTests.cs`、`EbmlTestWriter.cs`（测试用：写 EBML 元素、构造最小 Matroska 文件）、`RealSourceExtractionTests.cs`；
  - `docs/tasks/2026-11-28-m2-subtitles/acceptance.md`、`record.md`（开头两行用途和更新日期；acceptance 两张表“自动检查与开发者检查”“用户真机检查（T07）”，列同 M1 验收；record 先写“规划时的决定”一节，3～5 条，指向本计划“规格依据”）。
- Modify：
  - `scripts/New-TestSamples.ps1`：
    - ASS 第 8 条文本前加 `{\an8}`、第 12 条前加 `{\c&H00FFFF&}`（SRT 不变）；
    - 生成 `sample.mkv` 后用 mkvextract 导出 `tmp/samples/expected/sample-track4.srt`、`sample-track5.ass`、`sample-track6.srt`、`sample-track7.srt`，导出失败或文件缺失即报错；`Find-Tool mkvextract mkvtoolnix`；
    - 开头不再删除整个 `OutDir`，只删除本脚本自己的产物（`sample.mkv`、`sample-nocues.mkv`、`sample.mp4`、`tracks.json`、`expected/`、`work/`、`external/clip.mp4`、`external/clip.srt`、`external/clip.ass`）。原因：`OutDir` 下还有 `New-DecodeSamples.ps1` 生成的 `decode/` 和手动放进 `external/` 的两个 HDR 片段，整目录删除会把它们一起删掉；
  - `docs/architecture/architecture.md` 2.2 的 Subtitles 片段改成“共享接口”中的实际签名（`ReadCuesAsync` 一次读多轨、带进度、返回 `SubtitleReadResult`），版本行从 v1.6 升到 v1.7 并写明本次改动（之后各任务改 architecture.md 或 architecture-player.md 时，同样把版本号加 0.1 并写明改动）；
  - `docs/architecture/architecture-player.md` 第 3 节开头标注改为“3.1、3.2 的 MKV 部分已实现（M2）；3.2 其余部分、3.3、3.4 是目标规则，尚未实现；3.5 是目标规则，尚未实现（M3）”；
  - 规划时改动的 `docs/roadmap.md`、`docs/requirements.md`、`docs/product-design/product-design-player.md`、`docs/status.md`（已在工作区，随本任务提交）；
  - `E:\watch\CLAUDE.local.md`：片源说明“内封 28 条 SRT 字幕”改为 27 条（不入库）；
  - 本计划“计划状态”改为“执行中”。
- Test：`CuesTests`、`AssTextTests`、`SrtParserTests`、`AssFileParserTests`、`MatroskaSubtitleReaderTests`、`RealSourceExtractionTests`（显式）。
- 允许写入：上述文件。
- 禁止写入：App.Windows、Presentation、`MpvPlaybackEngine`。

**Interfaces：**

- Consumes：不适用。
- Produces：“共享接口”Core.Subtitles（T01）全部类型；`MatroskaSubtitleReader`、`MatroskaReadMode`、`SrtParser`、`AssFileParser`；`tmp/samples/expected/` 四个期望文件。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。CI 上 mkvextract 导出失败时读日志修脚本参数，不跳过导出。真实片源测试里两种路径不一致时：以扫描结果为准定位差异（第一处不同的条目序号和时间），修读取器后重跑；确实是文件本身的 Cues 没覆盖全部字幕块时，在 record 写明现象，T07 交用户决定是否把 `Auto` 改为总是扫描，T01 照常合并。

**结果：** 已完成（Core 45 项、Infrastructure 74 项及真实片源双路径实测通过：open 4 ms、cues 197 ms、scan 9286 ms、415 条一致）

### 实施步骤

- [x] **步骤 1：建分支，提交规划文档**

```bash
cd /e/watch && source tmp/m1-env.sh
git switch main && git pull --ff-only && git switch -c m2/mkv-reader
```

把“计划状态”改为“执行中”，建 `acceptance.md`、`record.md`，然后显式暂存 `docs/tasks/2026-11-28-m2-subtitles/`、`docs/roadmap.md`、`docs/requirements.md`、`docs/product-design/product-design-player.md`、`docs/status.md`，提交 `docs: plan M2 subtitles (T01)`。改 `CLAUDE.local.md` 的字幕轨数（不暂存）。

- [x] **步骤 2：写 Core 测试**

`CuesTests`：
- `Build_sorts_by_start_and_keeps_input_order_for_ties`：输入 (3 s,"c")、(1 s,"a1")、(1 s,"a2")，结果文本依次为 `a1`、`a2`、`c`，`Index` 为 0、1、2。
- `End_before_start_is_clamped`：(5 s, 4 s) → `End == Start == 5 s`。

`AssTextTests`：

```csharp
Assert.Equal("Hi\nthere you", AssText.ToPlainText(@"{\i1}Hi{\i0}\Nthere\hyou"));
Assert.Equal("Text", AssText.ToPlainText(@"{\p1}m 0 0 l 10 0{\p0}Text"));
Assert.Equal("a\nb", AssText.ToPlainText(@"a\nb"));
Assert.Equal("1:02:03.45", AssText.FormatTime(new TimeSpan(0, 1, 2, 3, 456)));
Assert.Equal("Dialogue: 0,0:00:02.00,0:00:04.00,Default,,0,0,0,,Hi, you",
    AssText.FormatDialogue("0", TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Default", "", "0", "0", "0", "", "Hi, you"));
```

- [x] **步骤 3：实现 `Cue.cs`、`SubtitleTrack.cs`、`ISubtitleSource.cs`、`AssText.cs`，运行 Core 测试**

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
```

预期：先因类型缺失编译失败；实现后全部通过。

- [x] **步骤 4：写并实现 SRT、ASS 解析器**

`SrtParser` 规则：
- 输入先去掉开头的 `\uFEFF`，统一换行为 LF；
- 按空行分块；块内找第一行匹配 `^(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})\s*-->\s*(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})`（行尾可有坐标等内容）的行；毫秒不足 3 位右补 0；
- 时间行之后到块尾的行用 `\n` 连接为 `Text`，`RawAss` 为 null；
- 没有时间行或文本为空的块跳过。

`AssFileParser` 规则：
- 只读 `[Events]` 节（节名不区分大小写）；
- 按该节的 `Format:` 行定位 `Layer`、`Start`、`End`、`Style`、`Name`、`MarginL`、`MarginR`、`MarginV`、`Effect`、`Text`，`Text` 取最后一个字段及其后全部内容（可含逗号）；缺 `Format:` 时用这 10 个字段的标准顺序；
- 只取 `Dialogue:` 行；时间 `h:mm:ss.cc`；
- `Text` = `AssText.ToPlainText(原文)`，`RawAss` = `AssText.FormatDialogue(…原文)`。

测试（`SrtParserTests`）：
- `Parses_index_times_and_multiline_text`：`"1\n00:00:02,000 --> 00:00:04,500\nCan you|\nbring it?\n\n"`（这里的 `|` 是字面字符）→ 一条，2 s～4.5 s，`Text == "Can you|\nbring it?"`；
- `Accepts_crlf_missing_index_and_dot_separator`：`"\r\n00:00:01.5 --> 00:00:02.25\r\nHi\r\n"` → 1.5 s～2.25 s，`Hi`；
- `Keeps_tags_in_text`：`<i>Hi</i>` 原样保留；
- `Skips_blocks_without_time_line`。

测试（`AssFileParserTests`）：
- `Uses_format_line_field_order`：`Format: Layer, Start, End, Style, Actor, MarginL, MarginR, MarginV, Effect, Text`，Name 列名为 `Actor` 时 `Name` 字段取空；
- `Skips_comments_and_other_sections`；
- `Text_field_keeps_commas`；
- `Builds_raw_dialogue_line`：`RawAss` 与输入的 `Dialogue:` 行逐字相同（输入用标准顺序、两位厘秒）。

`Name` 列：`Format:` 里叫 `Name` 或 `Actor` 都算 Name。实现后运行：

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
```

预期：新测试全部通过，已有测试不受影响。

- [x] **步骤 5：改样片脚本并重新生成样片**

先备份不是本脚本生成的文件，再运行：

```powershell
New-Item -ItemType Directory -Force tmp/samples-keep | Out-Null
Copy-Item -Recurse -Force tmp/samples/decode tmp/samples-keep/
Get-ChildItem tmp/samples/external -File | Where-Object Name -notlike 'clip.*' | Copy-Item -Destination tmp/samples-keep/
pwsh scripts/New-TestSamples.ps1
Get-ChildItem tmp/samples/expected, tmp/samples/decode, tmp/samples/external
```

预期：
- 脚本输出 `Generated and verified six samples`；
- `expected/` 下 4 个文件；`sample-track5.ass` 的 `[Events]` 有 20 行 `Dialogue:`，第 9、13 行分别含 `{\an8}`、`{\c&H00FFFF&}`；
- `decode/` 的 6 个文件和 `external/` 下两个 HDR 片段仍在。

若这些文件少了，从 `tmp/samples-keep/` 复制回原处，修脚本后重跑。核对无误后删除 `tmp/samples-keep/`。

- [x] **步骤 6：写 `EbmlTestWriter` 和 `MatroskaSubtitleReaderTests`**

`EbmlTestWriter`：写元素 ID、长度（8 字节 vint 或指定的“未知长度”）和数据；`BuildFile(…)` 生成 EBML 头 + `Segment`（含 `Info`、`Tracks`、可选的 `Cues`，`Cues` 放在 `Cluster` 之前，不写 `SeekHead`）+ 若干 `Cluster`。测试（全部用 `TestPaths.SamplesDir` 或内存流）：

| 测试 | 断言 |
| --- | --- |
| `Lists_subtitle_tracks` | `sample.mkv` 有 4 条字幕轨，ID 为 `mkv:4`～`mkv:7`，`Language` 都是 `eng`，标题 `Full`/`Styled`/`Forced`/`Zlib`，只有 `mkv:6` 的 `IsForced` 为真，格式 `Srt`/`Ass`/`Srt`/`Srt`，`ContainerTrackNumber` 4～7，`ExtractorVersion == "mkv-1"` |
| `Cues_path_matches_mkvextract_export`（Theory：4、5、6、7） | `Read([id], CuesOnly)` 的 `Method == "cues"`；条数、每条 `Start`、`End`、`Text` 与解析 `expected/sample-track<n>.*` 的结果相同；ASS 轨 `RawAss` 与期望文件的 `Dialogue:` 行逐字相同 |
| `Scan_path_matches_cues_path` | `sample-nocues.mkv` 的 `ScanOnly` 结果与 `sample.mkv` 的 `CuesOnly` 结果，四条轨逐条相同 |
| `Auto_uses_cues_when_indexed_and_scan_otherwise` | `sample.mkv` → `cues`；`sample-nocues.mkv` → `scan` |
| `Zlib_track_matches_plain_track` | `mkv:7` 与 `mkv:4` 逐条相同 |
| `Header_stripping_block_is_restored` | 构造：轨 1 `S_TEXT/UTF8`，`ContentCompAlgo` 3、`ContentCompSettings` 为 `Hel`；簇时间 1000，`BlockGroup` 相对时间 500、数据 `lo world`、`BlockDuration` 1500；`TimestampScale` 1 000 000。两种模式都得到一条 1.5 s～3.0 s、`Hello world` |
| `Block_without_duration_ends_at_next_cue` | 两个 `SimpleBlock`（0 s、4 s），无时长、无 `DefaultDuration` → 第一条结束于 4 s，第二条结束于 9 s |
| `Laced_block_fails_only_that_track` | 轨 1 正常，轨 2 的块 flags 含 lacing → `Failures["mkv:2"] == "unsupported-lacing"`，轨 1 照常读出 |
| `Unknown_size_cluster_is_scanned` | 簇写“未知长度”，`ScanOnly` 读出全部条目 |
| `Reports_progress_up_to_one` | 进度值单调不减，最后一次为 1 |
| `Cancellation_stops_read` | 已取消的 token → 抛 `OperationCanceledException` |
| `Rejects_non_matroska_stream` | 随机字节 → `InvalidDataException` |

- [x] **步骤 7：实现 `EbmlReader`、`MatroskaSubtitleReader`**

规格限定的行为（其余由实现者决定）：
- `Open`：读 EBML 头和 `Segment`；顺序读 `Segment` 的一级元素直到第一个 `Cluster`，记下 `SeekHead` 给出的 `Cues` 位置（`SeekPosition` 相对 `Segment` 数据起点）、`Info`、`Tracks`；在 `Cluster` 之前遇到 `Cues` 也记下。`Segment` 和 `Cluster` 允许未知长度，其他元素未知长度时抛 `InvalidDataException`。
- 轨道：`TrackType` 17；`CodecID` `S_TEXT/UTF8` → `Srt`、`S_TEXT/ASS` → `Ass`、`S_TEXT/SSA` → `Ssa`、`S_HDMV/PGS`、`S_VOBSUB`、`S_DVBSUB` → `Graphic`，其他字幕编码不列出。语言规则见“规格依据”。
- 内容编码：只处理 `ContentEncodingScope` 含帧（默认 1）的情形。`ContentEncodingType` 0 且算法 0 → zlib（`ZLibStream`）；算法 3 → 把 `ContentCompSettings` 前置到帧数据；其他算法 → `unsupported-compression`；`ContentEncodingType` 1 或有 `ContentEncryption` → `encrypted`。图形轨不读条目，请求读取时记 `Failures[id] = "graphic"`。
- 时间：块时间 = 簇 `Timestamp` + 块头里的有符号 16 位相对时间，乘 `TimestampScale` 纳秒，再减去首个簇的 `Timestamp`（同样换算）；结束时间规则见“规格依据”。
- 块数据：`S_TEXT/UTF8` 按 UTF-8 解码、换行统一为 LF 后作为 `Text`；`S_TEXT/ASS`、`S_TEXT/SSA` 按逗号切成 9 段（`ReadOrder`、`Layer`/`Marked`、`Style`、`Name`、`MarginL`、`MarginR`、`MarginV`、`Effect`、`Text`，最后一段保留逗号），`Text` = `AssText.ToPlainText`，`RawAss` = `AssText.FormatDialogue`。
- 路径：见“规格依据”中“MKV 读取路径”。Cues 路径：定位到 `Segment` 数据起点 + `CueClusterPosition`，读簇头和其 `Timestamp`，再到簇数据起点 + `CueRelativePosition` 读块。扫描路径：顺序读每个 `Cluster` 的子元素，只解析目标轨的 `SimpleBlock`、`BlockGroup`，其余按长度跳过。
- 进度：Cues 路径按“已读块数 / 总块数”，扫描路径按“当前位置 / 文件长度”；最后报 1。每读一个块检查一次取消。
- 结果经 `Cues.Build` 编号。`Method` 取实际使用的路径：所有请求轨都走 Cues 时为 `cues`，否则 `scan`。

- [x] **步骤 8：运行 Infrastructure 测试**

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
```

预期：全部通过，0 失败；`RealSourceExtractionTests` 是显式测试，此处不运行。

- [x] **步骤 9：在真实片源上实测两种路径**

`RealSourceExtractionTests.RealSource_paths_agree` 标 `[Fact(Explicit = true)]`：
- 从环境变量 `CINEGLOSS_REAL_MKV` 取路径，未设置时 `Assert.Skip`；
- 对所有 `Language` 为 `eng` 或 `und` 的文字轨，分别用 `CuesOnly` 和 `ScanOnly` 读取，各计时；
- 断言两种结果逐条相同；
- 把 `open_ms= cues_ms= scan_ms= tracks= cues= equal=` 一行写到 `tmp/m2-real/t01-extract.txt`，不写路径和字幕文字。

运行（路径从 `CLAUDE.local.md` 取，只在本机 shell 里设置）：

```powershell
$env:CINEGLOSS_REAL_MKV = '<CLAUDE.local.md 中片源目录>\<S05E09 文件名>'
source/tests/CineGloss.Infrastructure.Tests/bin/Debug/net10.0/CineGloss.Infrastructure.Tests.exe --explicit only --filter-class "*RealSourceExtractionTests"
Get-Content tmp/m2-real/t01-extract.txt
```

若 `--explicit`、`--filter-class` 不被接受，先运行同一 exe 的 `--help`，按 xunit v3 列出的显式测试和过滤选项改写后照跑。预期：1 项通过，`equal=True`，`tracks=1`、`cues=` 为英文轨条数。

- [x] **步骤 10：同步文档并登记**

改 architecture.md 2.2 片段和版本行、architecture-player 第 3 节标注（见 Files）。在 `acceptance.md` 登记：
- A01：Core、Infrastructure 字幕测试本地通过（写测试项数）；
- A02：真实片源两种路径一致及耗时。

在 `record.md` 写“真实片源提取实测”一节（两种路径耗时、条数、是否一致）。

- [x] **步骤 11：自审、开 PR、合并**

只对照本任务目标、验收和写入边界自审 `git diff main`；显式暂存本任务文件，提交 `feat: read Matroska subtitle tracks (T01)`；推送，`gh pr create --base main --head m2/mkv-reader --title "feat: read Matroska subtitle tracks (T01)" --body-file tmp/pr-body.md`；按“全局约束”的合并条件合并。合并后在 `acceptance.md` A01 补 CI 运行链接（随 T02 提交）。

- [x] **步骤 12：填写结果并继续 T02**

## T02：MP4、外挂字幕、缓存与后台加载

**目标与验收：** 打开视频即在后台读出所有候选字幕轨（roadmap `m2/mp4-external`，SUB-01）：
- MP4 tx3g 读取器；外挂 SRT / ASS 查找与解码；`LocalSubtitleSource` 合并内嵌和外挂轨；
- `subtitle_track_cache` 缓存与 `source_hash`；
- `SubtitleLoader` 判断缓存、读取、记日志；
- 引擎能选字幕轨、加入外挂文件、报告 `sub-start`；
- `PlayerSubtitles` 在播放页后台加载，并按 `sub-start` 核对时间。

验收：
- SUB-01：合成 MKV、MP4、外挂 SRT / ASS 的所有文字轨都能列出并读出；
- 读取器条目与 mpv `sub-start` 的偏差不超过 50 ms；
- 第二次打开命中缓存；
- 开播耗时不比 M1 基线明显变慢。

**依赖与已知事实：** T01 已合并。“规格依据”中 mpv 探测结果（`src-id`、`sub-add`、`sub-visibility=no` 时 `sub-start` 可读）和 MP4 样片结构。mpv 打开文件后会自动选中一条字幕（样片为强制轨），所以对齐只认 `sid` 等于翻译轨时的观察。`SqliteMigratorTests.Fresh_database_reaches_latest_version` 现断言版本 2，本任务改为 3 并断言新表存在。

**阅读入口：** architecture-player 3.2（MP4、外挂、后台提取、`source_hash`、时间对齐）；architecture.md 4.1、第 5 节；本计划“共享接口”T02 各段；`source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs`（`ObservedProperties`、`UpdateProperty`）；`source/CineGloss.Presentation/Player/PlayerViewModel.cs`（`ApplyState`、`DisposeAsync`）；`source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs`（`StartIfReady`、`CloseCoreAsync`）。

**Files：**

- Create：
  - Core：`Subtitles/SubtitleLanguage.cs`、`SourceHash.cs`、`CueText.cs`（`ForDisplay`）、`CueTimeAligner.cs`、`SubtitleLoader.cs`（含 `LoadedSubtitleTrack`、`SubtitleLoadResult`）、`Abstractions/ISubtitleTrackCache.cs`；`Subtitles/ISubtitleSource.cs` 加 `ISubtitleSourceFactory`；
  - Infrastructure：`Subtitles/Mp4/Mp4SubtitleReader.cs`、`Subtitles/Text/SubtitleFileDecoder.cs`、`Subtitles/ExternalSubtitleFinder.cs`、`Subtitles/LocalSubtitleSource.cs`、`Subtitles/LocalSubtitleSourceFactory.cs`、`Storage/SqliteSubtitleTrackCache.cs`、`Storage/Migrations/0003_subtitle_track_cache.sql`；
  - Presentation：`Player/Subtitles/PlayerSubtitles.cs`、`Player/Subtitles/EngineTrackMatcher.cs`；
  - 测试：Core `Subtitles/SubtitleLanguageTests.cs`、`SourceHashTests.cs`、`CueTextTests.cs`、`CueTimeAlignerTests.cs`、`SubtitleLoaderTests.cs`；Infrastructure `Subtitles/Mp4SubtitleReaderTests.cs`、`SubtitleFileDecoderTests.cs`、`ExternalSubtitleFinderTests.cs`、`LocalSubtitleSourceTests.cs`、`SubtitleTimingTests.cs`、`Storage/SqliteSubtitleTrackCacheTests.cs`；Presentation `Player/PlayerSubtitlesTests.cs`、`Player/EngineTrackMatcherTests.cs`、`Fakes/FakeSubtitleSource.cs`（可设定轨道、每轨条目、失败、延迟完成）、`Fakes/MemorySubtitleCache.cs`、`Fakes/RecordingLog.cs`。
- Modify：
  - Core `Playback/IPlaybackEngine.cs`（`SetEngineSubtitle`、`AddSubtitleFile`）、`PlaybackState.cs`（`EngineSubtitle`、`SelectedSubtitleTrackId`、记录 `EngineSubtitle`）、`MediaTrack.cs`（`SourceId`、`ExternalFileName`）；
  - Infrastructure `Mpv/MpvTrackListParser.cs`（读 `src-id`、`external-filename`）、`Mpv/MpvPlaybackEngine.cs`（观察 `sid`（String）、`sub-start`（Double）；`sub-start` 变化时在事件线程上读 `sub-text` 组成 `EngineSubtitle`；`SetEngineSubtitle` 设 `sid` 与 `sub-visibility`；`AddSubtitleFile` 执行 `sub-add <path> auto`）；
  - Presentation `Player/PlayerViewModel.cs`：构造函数加可选参数 `PlayerSubtitles? subtitles = null`，`ApplyState` 末尾转给 `subtitles.OnPlaybackState`，`DisposeAsync` 释放它；
  - App.Windows `AppServices.cs`（注册 `ISubtitleTrackCache` → `SqliteSubtitleTrackCache`、`ISubtitleSourceFactory` → `LocalSubtitleSourceFactory`、`SubtitleLoader`）、`Pages/PlayerPage.xaml.cs`（`StartIfReady` 里创建 `PlayerSubtitles` 交给 `PlayerViewModel`，`viewModel.OpenAsync` 之前调用 `Start()`）；
  - 测试：`Presentation.Tests/Fakes/FakePlaybackEngine.cs`（新方法记入 `Calls`）、`Infrastructure.Tests/Mpv/MpvTrackListParserTests.cs`、`Mpv/MpvPlaybackEngineTests.cs`、`Storage/SqliteMigratorTests.cs`（版本 3、表 `subtitle_track_cache`）；
  - 文档：architecture.md 技术栈表“字幕解析”行（改为自写 MKV、MP4 读取器和 SRT、ASS 解析）、2.2（`IPlaybackEngine` 新成员、删去“M2 加入”注释、`ISubtitleSourceFactory`）、4.1 开头标注加 `subtitle_track_cache` 已实现、第 8 节组件表删去 libse、版本行；architecture-player 3.2 外挂行改为自写 SRT、ASS 解析并写明编码规则（同“规格依据”），第 3 节标注改为“3.1、3.2 已实现；3.3、3.4 是目标规则，尚未实现；3.5 是目标规则，尚未实现（M3）”，版本行；`THIRD-PARTY-NOTICES.md` 删去 libse 行。
- 允许写入：上述文件；`acceptance.md`、`record.md`、本计划结果行。
- 禁止写入：字幕显示相关 XAML（T04）；`ISubtitleChoiceRepository`（T03）。

**Interfaces：**

- Consumes：T01 的 `Cue`、`CueDraft`、`Cues.Build`、`SubtitleTrack`、`ISubtitleSource`、`SubtitleReadResult`、`AssText`、`MatroskaSubtitleReader`、`SrtParser`、`AssFileParser`。
- Produces：“共享接口”T02 各段；`PlayerSubtitles` 的以下成员：

```csharp
public PlayerSubtitles(PlayerSession session, ISubtitleSource source, SubtitleLoader loader,
    IPlaybackEngine engine, IUiDispatcher dispatcher, IAppLog log);
public SubtitleLoadStatus Status { get; }            // 可观察；初始 Loading
public double? LoadProgress { get; }                 // 读取中 0～1，其余 null；按整数百分比变化才更新
public SubtitleLoadResult? Result { get; }
public LoadedSubtitleTrack? SelectedTrack { get; }   // 当前翻译轨；对齐平移后替换为平移后的条目
public void Start();                                 // 在线程池上加载；只生效一次
public void OnPlaybackState(PlaybackState state);    // 界面线程调用
public ValueTask DisposeAsync();                     // 取消加载，不再回写状态
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。`SubtitleTimingTests` 偏差超过 50 ms 时，先核对读取器是否减了起始偏移（MKV 首簇时间、MP4 编辑列表），不放宽 50 ms。应用里开播耗时明显变慢（比 M1 基线多 300 ms 以上）时，确认加载在 `Task.Run` 里且 `PlayerSubtitles` 不在界面线程做 I/O；仍变慢就把 `Start()` 改到 `PLAYBACK_RESTART` 之后调用，并在 record 写明。

**结果：** 已完成（Core 71、Infrastructure 88、Presentation 64 项测试通过；应用日志验证 MKV/nocues/MP4/外挂/缓存/对齐通过；S05E09 首次 82 ms、开播 391 ms，二次缓存命中 37 ms、开播 421 ms）

### 实施步骤

- [x] **步骤 1：建分支 `m2/mp4-external`，写 Core 测试**

| 测试 | 断言 |
| --- | --- |
| `SubtitleLanguageTests` | `IsEnglish("eng")`、`("en")`、`("EN-us")` 为真，`("chi")` 为假；`IsUnknown(null)`、`("")`、`("und")` 为真 |
| `SourceHashTests.Matches_known_vector` | 两条 `Hello`、`World` → `05cb9122dd5e99fedf05a44b1afb3acc68409c754dc42ba6db09117379a66e67`；空列表 → `9a271f2a916b0b6ee6cecb2426f0b3206ef074578be55d9bc94f6f3fe3ab86aa`（输入 `"0\n"`） |
| `SourceHashTests.Ignores_times` | 同文不同时间 → 同一哈希 |
| `CueTextTests.ForDisplay_strips_tags` | `"<i>Hi</i> <font color=\"red\">you</font>"` → `"Hi you"`；`"{\\an8}Top"` → `"Top"` |
| `CueTimeAlignerTests.Decides_after_three_distinct_cues` | 条目 2 s、4.5 s、7 s、9.5 s（文本各异）；观察 (2.2 s, 第一句)、(4.7 s, 第二句)、(7.2 s, 第三句) → 第三次返回真，`Offset == 200 ms` |
| `CueTimeAlignerTests.Same_cue_counts_once` | 同一句观察三次 → 不决定 |
| `CueTimeAlignerTests.Ignores_unmatched_or_far_text` | 文本不匹配或开始时间相差 > 10 s 的观察不计数 |
| `CueTimeAlignerTests.Shift_moves_start_and_end` | 平移 −300 ms 后各条 `Start`、`End` 都减 300 ms，`Index`、`Text` 不变 |

空列表哈希的输入是 `"0\n"` 加空的连接结果，即 `"0\n"`；实现按“`<条目数>` + `\n` + 连接”拼接即可得到这个值。

`SubtitleLoaderTests`（假 `ISubtitleSource`、`MemorySubtitleCache`、`RecordingLog`）：

| 测试 | 断言 |
| --- | --- |
| `Reads_only_english_and_unknown_text_tracks` | 轨道 eng SRT、chi SRT、und ASS、eng Graphic → 只请求 2 条 |
| `Uses_cache_when_version_size_and_time_match` | 缓存行与轨道版本、文件大小、修改时间（毫秒）都一致 → 不调用 `ReadCuesAsync` |
| `Cache_misses_when_file_size_or_time_changed` | 大小或修改时间不同 → 重新读取并覆盖缓存 |
| `Cache_misses_when_extractor_version_changed` | 版本不同 → 重新读取 |
| `Saves_read_tracks_with_source_hash` | 保存的 `SourceHash` 等于 `SourceHash.Compute` |
| `Failed_tracks_are_reported_and_not_cached` | 来源报失败的轨进 `Failed`，不写缓存，日志有 `subtitle.failed track=<序号> reason=<原因码>` |
| `Logs_summary_without_names` | 日志 `subtitle.loaded` 的字段匹配 `^ms=\d+ tracks=4 candidates=2 cached=0 read=2 failed=0 method=cues$` |
| `No_candidates_skips_reading` | 只有 chi 轨 → 不调用读取，`method=none` |

运行 Core 测试，确认因类型缺失失败。

- [x] **步骤 2：实现 Core 部分，运行 Core 测试通过**

`SubtitleLoader.LoadAsync` 的顺序：列轨 → 选候选 → 逐条查缓存 → 对未命中的候选一次调用 `ReadCuesAsync`（带 `progress`）→ 为读出的轨计算哈希并 `Save` → 写日志 → 返回。`ListTracksAsync`、`ReadCuesAsync` 抛出的异常（取消除外）原样向上抛，由调用方处理。

- [x] **步骤 3：写 Infrastructure 测试**

| 测试 | 断言 |
| --- | --- |
| `Mp4SubtitleReaderTests.Lists_mov_text_track` | `sample.mp4` 一条轨，ID `mp4:3`，`Language == "eng"`，格式 `MovText`，`ContainerTrackNumber == 3`，版本 `mp4-1` |
| `Mp4SubtitleReaderTests.Matches_source_srt` | 条目的开始、结束、文本与 `SrtParser.Parse(external/clip.srt)` 相同（clip.srt 与样片的 MP4 字幕同源）；`Method == "mp4"` |
| `Mp4SubtitleReaderTests.Video_without_subtitles_has_no_tracks` | `external/clip.mp4` → 0 条 |
| `SubtitleFileDecoderTests` | UTF-8 BOM、UTF-16 LE BOM、无 BOM UTF-8 都解出 `café`；字节 `63 61 66 E9` → `café`（Windows-1252） |
| `ExternalSubtitleFinderTests.Finds_files_starting_with_video_name` | 临时目录放 `ep.mkv`、`ep.srt`、`ep.en.forced.srt`、`ep.zh.ass`、`episode.srt`、`ep.txt` → 找到 `ep.en.forced.srt`、`ep.srt`、`ep.zh.ass` 三个（按文件名序数排序）；`ep.en.forced.srt` 语言 `en`、强制；`ep.srt` 语言 null；`ep.zh.ass` 语言 null；ID 为 `file:<文件名>`；`ExternalPath` 为完整路径 |
| `LocalSubtitleSourceTests.Combines_embedded_and_external_tracks` | 临时目录复制 `sample.mkv` 为 `v.mkv`，再放 `v.srt` → 5 条轨，先内嵌后外挂；读外挂轨 `Method == "file"` |
| `LocalSubtitleSourceTests.Reads_external_ass` | `external/clip.mp4` 旁的 `clip.ass` 读出 20 条，`RawAss` 非空 |
| `SqliteSubtitleTrackCacheTests.Round_trips_cues` | 保存再读取，条目、版本、大小、时间（毫秒）、哈希相同；同键再存覆盖 |
| `SqliteSubtitleTrackCacheTests.Deleting_media_item_cascades` | 删除 `media_item` 后缓存行消失 |
| `MpvTrackListParserTests` 增加 | `src-id`、`external-filename` 读进 `SourceId`、`ExternalFileName` |
| `MpvPlaybackEngineTests.Selects_subtitle_and_reports_engine_subtitle` | 打开 `sample.mkv`，`SetEngineSubtitle("1", false)`；暂停跳到 2.5 s 后 `SelectedSubtitleTrackId == "1"`，`EngineSubtitle.Start == 2 s`，`Text == "I'm heading down to the bike room."` |
| `MpvPlaybackEngineTests.Adds_external_subtitle_file` | 打开 `external/clip.mp4`，`AddSubtitleFile(<clip.srt 完整路径>)` → 轨道列表出现 `IsExternal`、`ExternalFileName` 为该路径的字幕轨 |
| `SubtitleTimingTests`（Theory：`sample.mkv` 轨 `mkv:4`、`mkv:5`；`sample.mp4` 轨 `mp4:3`） | 用 `LocalSubtitleSource` 读条目；引擎按 `src-id` 选中对应轨；暂停跳到第 0、5、19 条的 `Start + 0.3 s`；`EngineSubtitle.Start` 与该条 `Start` 相差 ≤ 50 ms |

- [x] **步骤 4：实现 Infrastructure 部分**

- `Mp4SubtitleReader`：读 `moov/trak`，`hdlr` 为 `sbtl` 或 `text` 且 `stsd` 第一项为 `tx3g` 的轨；语言取 `mdhd` 的打包 ISO-639-2；`stsz`、`stco`/`co64`、`stsc`、`stts` 定位样本；时间规则见“规格依据”；样本前 2 字节为大端长度，文本 UTF-8（以 `FE FF` 开头时为 UTF-16 BE），换行统一为 LF。
- `ExternalSubtitleFinder`、`SubtitleFileDecoder`：规则见“规格依据”。Windows-1252 用 `CodePagesEncodingProvider.Instance.GetEncoding(1252)`。
- `LocalSubtitleSource`：扩展名 `.mkv`、`.mka`、`.webm` 用 Matroska 读取器，`.mp4`、`.m4v`、`.mov` 用 MP4 读取器，其他扩展名没有内嵌轨；容器流用 `IVideoSource.OpenReadAsync`，读取同步进行（调用方已在线程池上）。外挂文件整体读入后解码、按扩展名用 `SrtParser` 或 `AssFileParser`、经 `Cues.Build` 编号，版本 `srt-1`、`ass-1`。一次请求同时含内嵌和外挂轨时，`Method` 取内嵌读取的值。
- `SqliteSubtitleTrackCache`：迁移脚本：

```sql
CREATE TABLE subtitle_track_cache (
  media_id TEXT NOT NULL REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  extractor_version TEXT NOT NULL,
  source_size INTEGER NOT NULL,
  source_last_write_utc INTEGER NOT NULL,
  source_hash TEXT NOT NULL,
  cue_count INTEGER NOT NULL,
  cues BLOB NOT NULL,
  PRIMARY KEY (media_id, track_id)
);
```

  `source_last_write_utc` 存 Unix 毫秒；`cues` 为“规格依据”中的 GZip JSON。
- `MpvPlaybackEngine`：见 Files。

运行：

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
```

预期：全部通过。

- [x] **步骤 5：写 Presentation 测试**

`EngineTrackMatcherTests`：内嵌轨按 `SourceId == ContainerTrackNumber` 且非外挂匹配；外挂轨按 `ExternalFileName` 与 `ExternalPath` 不区分大小写相等匹配；找不到返回 null。

`PlayerSubtitlesTests`（`FakeSubtitleSource`、`MemorySubtitleCache`、`RecordingLog`、`FakePlaybackEngine`、`ImmediateDispatcher`）：

| 测试 | 断言 |
| --- | --- |
| `Loads_in_background_and_becomes_ready` | `Start()` 后假来源完成 → `Status == Ready`，`SelectedTrack` 为第一条非强制的已读候选轨 |
| `No_candidates_sets_status` | 只有 chi 轨 → `NoCandidates`，`SelectedTrack` 为 null |
| `Load_failure_sets_failed_and_logs` | `ListTracksAsync` 抛 `InvalidDataException` → `Failed`；日志 `subtitle.failed track=all reason=InvalidDataException` |
| `Selects_engine_track_after_file_loaded` | 结果到达且推送 `IsLoaded` 状态（轨道含 `SourceId` 4 的 mpv 轨 `1`）后，引擎调用 `SetEngineSubtitle("1", false)` 一次 |
| `Adds_external_files_once` | 已读候选含外挂轨 → `IsLoaded` 后 `AddSubtitleFile` 对该路径只调用一次 |
| `Shifts_cues_when_engine_offset_exceeds_threshold` | 推送 `SelectedSubtitleTrackId == "1"` 且 `EngineSubtitle` 依次对应三条不同条目、各晚 300 ms → `SelectedTrack.Cues[0].Start` 晚 300 ms；日志 `subtitle.aligned offset_ms=300 applied=true` |
| `Small_offset_is_logged_not_applied` | 偏差 20 ms → 条目不变；日志 `applied=false` |
| `Ignores_engine_subtitle_of_other_track` | `SelectedSubtitleTrackId` 不是翻译轨时的观察不计数 |
| `Dispose_cancels_loading` | 加载未完成时释放 → 来源收到取消，之后不再改 `Status` |
| `Reports_progress` | 来源报 0.42 → `LoadProgress == 0.42`；完成后为 null |

- [x] **步骤 6：实现 `EngineTrackMatcher`、`PlayerSubtitles`，接入 `PlayerViewModel`，运行 Presentation 测试**

T02 的选轨规则（T03 替换）：第一条 `IsForced` 为假的已读候选；都为强制时取第一条已读候选。`PlayerSubtitles` 在结果和 `IsLoaded` 都到齐后执行一次外挂加入；每次状态的轨道列表变化时重试映射，直到对上；同一个 mpv 轨只请求一次 `SetEngineSubtitle`。外挂轨不建对齐器。

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
```

预期：新测试通过，已有 `PlayerViewModelTests` 不变且通过。

- [x] **步骤 7：接入 App.Windows**

`AppServices` 注册见 Files。`PlayerPage.StartIfReady`：用 `ISubtitleSourceFactory.Create(opening.Source)` 建来源，创建 `PlayerSubtitles`，传给 `PlayerViewModel`，在 `OpenAsync` 之前 `Start()`。`CloseCoreAsync` 由 `PlayerViewModel.DisposeAsync` 释放它。

- [x] **步骤 8：同步文档**

按 Files 改 architecture.md、architecture-player、`THIRD-PARTY-NOTICES.md`。用 `rg -n "libse" docs THIRD-PARTY-NOTICES.md source` 确认除 `docs/tasks/` 历史记录外没有残留。

- [x] **步骤 9：在应用里检查加载、缓存和对齐（只看日志）**

```powershell
$env:CINEGLOSS_DATA_DIR = "$PWD\tmp\appdata-m2-t02"   # 独立的新数据目录，不动 tmp/appdata 里已有的观看记录
Remove-Item -Recurse -Force $env:CINEGLOSS_DATA_DIR -ErrorAction SilentlyContinue
pwsh scripts/Start-App.ps1 -File tmp/samples/sample.mkv        # 后台运行，12 秒后结束进程
pwsh scripts/Start-App.ps1 -File tmp/samples/sample.mkv        # 第二次
pwsh scripts/Start-App.ps1 -File tmp/samples/sample-nocues.mkv
pwsh scripts/Start-App.ps1 -File tmp/samples/external/clip.mp4
Get-Content "$env:CINEGLOSS_DATA_DIR\Logs\*.log" | Select-String 'subtitle\.'
```

每次启动等 12 秒（样片第三句在 7 秒开始，对齐要看到三句），期间不操作，然后按进程 ID 结束。预期：
- 第一次 `subtitle.loaded … candidates=4 cached=0 read=4 failed=0 method=cues`；
- 第二次 `cached=4 read=0 method=none`；
- nocues `method=scan`（它的媒体 ID 不同，不命中缓存）；
- clip.mp4 `candidates=2 read=2 method=file`；
- MKV 两次都有 `subtitle.aligned offset_ms=<绝对值 ≤ 50> applied=false`；
- 日志里没有路径、文件名、字幕文字。

- [x] **步骤 10：真实片源上的加载与开播耗时**

用 `Start-App.ps1 -File <CLAUDE.local.md 中的 S05E09 路径>` 启动两次，每次 10 秒。预期：
- 第一次 `subtitle.loaded … candidates=1 read=1 method=cues`，第二次 `cached=1`；
- 两次 `playback.started ms=` 与 M1 记录的约 400 ms 相比不多出 300 ms 以上。

真实片源开头几分钟可能没有对白，10 秒内不一定出现 `subtitle.aligned`，这里不作判据。

把 `subtitle.loaded` 的 `ms` 和开播耗时写进 record“真实片源提取实测”一节。

- [x] **步骤 11：登记、自审、开 PR、合并**

登记 acceptance：
- A03：T02 新测试本地通过；
- A04：SUB-01 列出并读出合成样片全部文字轨（步骤 9 日志）；
- A05：`SubtitleTimingTests` ≤ 50 ms；
- A06：缓存命中与真实片源耗时。

提交 `feat: load subtitles in the background with cache and timing check (T02)`，PR 标题同提交信息，按合并条件合并。

- [x] **步骤 12：填写结果并继续 T03**

## T03：自动选轨与字幕轨菜单

**目标与验收：** 按 architecture-player 3.3 自动选出翻译轨（roadmap `m2/track-choice`，SUB-08）；“音轨和字幕”菜单列出英文字幕轨，标出自动选中的那条、强制字幕和条数，可改选；改选记进 `media_subtitle_choice`，下次打开沿用。验收：含强制字幕和完整字幕的样片自动选中完整字幕（`SubtitleTrackScorerTests` 加应用截图）；改选后重开仍是所选轨。另把窗口激活做成 `Invoke-AppWindow.ps1 -Action Activate`，供之后的截图检查使用。

**依赖与已知事实：** T02 已合并；`PlayerSubtitles` 当前用“第一条非强制已读候选”选轨。合成样片四条字幕轨条数都是 20（强制轨 3），按评分规则 `Full` 不算普通轨，所以 `sample.mkv` 自动选中 `Styled`（`mkv:5`）。`SqliteMigratorTests` 版本改为 4 并断言新表。

**阅读入口：** architecture-player 3.3；product-design-player UX-PLY-04；本计划“规格依据”中“选轨评分”“字幕菜单”“字幕轨名”三行；`PlayerPage.xaml.cs` 的 `OnFlyoutOpening`；`E:\watch\tmp\focus-fix\repro2.ps1` 的 `Real` 类（置顶与真实点击的做法）。

**Files：**

- Create：
  - Core `Subtitles/SubtitleTrackScorer.cs`、`Abstractions/ISubtitleChoiceRepository.cs`（含 `SubtitleChoice`）；
  - Infrastructure `Storage/SqliteSubtitleChoiceRepository.cs`、`Storage/Migrations/0004_media_subtitle_choice.sql`；
  - Presentation `Player/Subtitles/SubtitleTrackItem.cs`、`Text/SubtitleTrackLabel.cs`；
  - 测试：Core `Subtitles/SubtitleTrackScorerTests.cs`；Infrastructure `Storage/SqliteSubtitleChoiceRepositoryTests.cs`；Presentation `Text/SubtitleTrackLabelTests.cs`、`Player/PlayerSubtitlesTrackChoiceTests.cs`、`Fakes/MemorySubtitleChoices.cs`。
- Modify：
  - Presentation `Player/Subtitles/PlayerSubtitles.cs`（构造函数加 `ISubtitleChoiceRepository choices`；选轨改用保存的选择或评分；新增成员见 Interfaces）、`Player/PlayerViewModel.cs`（`Subtitles` 属性；`SelectSubtitleTrack(string id)` 调用并显示返回的提示）；
  - App.Windows `AppServices.cs`（注册 `ISubtitleChoiceRepository`）、`Pages/PlayerPage.xaml`（`AudioButton` 内容改“音轨和字幕”）、`Pages/PlayerPage.xaml.cs`（`OnFlyoutOpening` 里音轨之后加字幕部分；`UpdateView` 里按钮在有音轨或有字幕轨时可用）；
  - `scripts/Invoke-AppWindow.ps1`：`ValidateSet` 加 `Activate`；
  - 测试 `Storage/SqliteMigratorTests.cs`、`Player/PlayerSubtitlesTests.cs`（`Loads_in_background_and_becomes_ready` 的期望改为评分结果）；
  - 文档：architecture.md 4.1 标注加 `media_subtitle_choice` 已实现；architecture-player 第 3 节标注加 3.3 已实现。
- 允许写入：上述文件；`acceptance.md`、`record.md`、本计划结果行。
- 禁止写入：字幕层（T04）、`ab-loop`（T05）。

**Interfaces：**

- Consumes：T02 的 `PlayerSubtitles`、`SubtitleLoadResult`、`EngineTrackMatcher`、`SubtitleLanguage`。
- Produces：`SubtitleTrackScorer`、`SubtitleChoice`、`ISubtitleChoiceRepository`、`SqliteSubtitleChoiceRepository`、`SubtitleTrackItem`、`SubtitleTrackLabel.Format`；`PlayerSubtitles` 新成员：

```csharp
public string? AutoTrackId { get; }                          // 评分结果
public IReadOnlyList<SubtitleTrackItem> TrackItems { get; }  // 英文 / 未标注的轨，按轨道顺序；图形轨与失败轨 IsEnabled=false
public string? SelectTrack(string trackId);                  // 切换并保存，返回提示文字；不可选或已选中返回 null
public static class SubtitleTrackLabel {
    public static string Format(SubtitleTrack track, int? cueCount, bool isAuto, bool failed);
    public static string Name(SubtitleTrack track);           // 标题部分，用于提示
}
```

`SubtitleTrackItem.IsAss` 表示该轨格式为 `Ass` 或 `Ssa`（T04 据此决定是否显示原样开关）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。`Activate` 拿不到前台（`GetForegroundWindow` 不是应用窗口）时重试 3 次，仍失败就抛错；截图检查改为在用户可见时由执行者手动把窗口切到前台后再跑，并在结果行写明。

**结果：** 已完成（Core 79、Infrastructure 90、Presentation 71 项测试通过；步骤 6 截图在收尾时补测通过，另发现音轨选中圆点丢失，见 record）

### 实施步骤

- [x] **步骤 1：建分支 `m2/track-choice`，写评分和标签测试**

`SubtitleTrackScorerTests`（轨道均为 SRT，语言 `eng`，按列出顺序）：

| 测试 | 输入（标题：条数） | 期望 |
| --- | --- | --- |
| `Picks_full_dialogue_over_forced` | `English (Forced)`：30，`English`：900 | `English` |
| `Prefers_plain_track_within_ten_percent` | `English`：900，`English SDH`：950 | `English` |
| `Picks_larger_track_beyond_ten_percent` | `English`：400，`English SDH`：900 | `English SDH` |
| `Full_title_is_not_plain` | `Full`：20，`Styled`：20，`Forced`（`IsForced`）：3，`Zlib`：20 | `Styled` |
| `Excludes_forced_flag_graphic_and_other_languages` | `IsForced` 轨：900，图形轨，`chi` 轨：900，`English`：100 | `English` |
| `Unknown_counts_use_titles_then_order` | 条数为 null：`English SDH`、`English`、`Commentary` | `English` |
| `Ignores_tracks_without_cues_when_counts_known` | `English`：0，`Other`：50 | `Other` |
| `Returns_null_without_candidates` | 只有 `chi` 轨 | null |

`SubtitleTrackLabelTests`：

```csharp
Assert.Equal("Full · SRT · 20 条 · 自动选择", SubtitleTrackLabel.Format(full, 20, isAuto: true, failed: false));
Assert.Equal("英语 · SRT · 415 条", SubtitleTrackLabel.Format(untitledEnglish, 415, false, false));
Assert.Equal("ep.en.forced.srt · SRT · 外挂 · 强制 · 3 条", SubtitleTrackLabel.Format(externalForced, 3, false, false));
Assert.Equal("英语 · 图形字幕，不能翻译", SubtitleTrackLabel.Format(pgs, null, false, false));
Assert.Equal("Zlib · SRT · 读取失败", SubtitleTrackLabel.Format(zlib, null, false, true));
Assert.Equal("未标注语言 · ASS", SubtitleTrackLabel.Format(untitledUnknownAss, null, false, false));
```

运行 Core、Presentation 测试，确认因类型缺失失败。

- [x] **步骤 2：实现评分和标签，运行通过**

- [x] **步骤 3：字幕选择仓储**

迁移：

```sql
CREATE TABLE media_subtitle_choice (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  use_original_ass_style INTEGER NOT NULL DEFAULT 0
);
```

测试 `SqliteSubtitleChoiceRepositoryTests.Round_trips_and_overwrites`、`Deleting_media_item_cascades`；`SqliteMigratorTests` 版本 4、表 `media_subtitle_choice`。实现后运行 Infrastructure 测试通过。

- [x] **步骤 4：`PlayerSubtitles` 选轨与改选**

测试 `PlayerSubtitlesTrackChoiceTests`：

| 测试 | 断言 |
| --- | --- |
| `Uses_scorer_when_no_saved_choice` | 加载结果为 `Full`/`Styled`/`Forced`/`Zlib` 各 20、20、3、20 条 → `SelectedTrack.Track.Id == "mkv:5"`，`AutoTrackId == "mkv:5"` |
| `Uses_saved_choice_when_track_loaded` | 保存的选择为 `mkv:7` → 选中 `mkv:7`，`AutoTrackId` 仍为 `mkv:5` |
| `Falls_back_to_scorer_when_saved_track_missing` | 保存的 `mkv:9` 不存在 → `mkv:5` |
| `SelectTrack_switches_engine_saves_choice_and_returns_toast` | `SelectTrack("mkv:7")` → 返回 `字幕：Zlib`；`SetEngineSubtitle(<mkv:7 的 mpv ID>, false)`；保存 `SubtitleChoice(<媒体 ID>, "mkv:7", false)` |
| `SelectTrack_ignores_disabled_or_current` | 选图形轨、失败轨或当前轨 → null，不调用引擎 |
| `Track_items_mark_auto_forced_and_counts` | `TrackItems` 的标签依次为 `Full · SRT · 20 条`、`Styled · ASS · 20 条 · 自动选择`、`Forced · SRT · 强制 · 3 条`、`Zlib · SRT · 20 条`；只有 `mkv:5` 的 `IsSelected` 为真 |

实现后运行 Presentation 测试通过（含更新后的 `PlayerSubtitlesTests`）。

- [x] **步骤 5：菜单与 `Activate`**

`OnFlyoutOpening` 字幕部分按“规格依据”中“字幕菜单”一行：分隔线、灰字标题、单选项（`GroupName="Subtitle"`，点击调用 `vm.SelectSubtitleTrack`）、读取中或无候选时的灰字。

`Invoke-AppWindow.ps1 -Action Activate`：
1. 按现有方式找到 CineGloss 主窗口；
2. 置顶；
3. 用 `DwmGetWindowAttribute(…, 9, …)` 取窗口边界，在标题栏拖动区（左上角向右 220、向下 20 像素）做一次真实鼠标点击（`SetCursorPos` + `mouse_event` 按下、抬起）；
4. 取消置顶；
5. 确认 `GetForegroundWindow` 是该窗口，否则重试，最多 3 次。

- [x] **步骤 6：应用截图检查**

```powershell
$env:CINEGLOSS_DATA_DIR = "$PWD\tmp\appdata-m2-t03"   # 独立的新数据目录
Remove-Item -Recurse -Force $env:CINEGLOSS_DATA_DIR -ErrorAction SilentlyContinue
pwsh scripts/Start-App.ps1 -File tmp/samples/sample.mkv          # 后台
pwsh scripts/Invoke-AppWindow.ps1 -Action Activate
pwsh scripts/Invoke-AppWindow.ps1 -Action Key -Key Space         # 暂停，控制栏保持显示
pwsh scripts/Invoke-AppWindow.ps1 -Action Screenshot -Out tmp/screens/t03-bar.png
```

读图找到“音轨和字幕”按钮坐标，`-Action Click` 打开菜单后截图 `t03-menu.png`。判据：
- 字幕部分有灰字标题和 4 项，`Styled · ASS · 20 条 · 自动选择` 被选中，`Forced` 一项含“强制 · 3 条”；
- 点 `Zlib` 后截图出现提示“字幕：Zlib”。

关闭应用并重开同一文件，再开菜单截图：`Zlib` 被选中。

真实片源（`CLAUDE.local.md` 的 S05E09）：菜单字幕部分只有一项“英语 · SRT · <n> 条 · 自动选择”，且被选中。

- [x] **步骤 7：登记、自审、开 PR、合并**

登记 acceptance：
- A07：评分、标签、仓储、选轨测试通过；
- A08：SUB-08 截图检查。

提交 `feat: choose the translation subtitle track automatically (T03)`，PR 同名，按合并条件合并。

- [x] **步骤 8：填写结果并继续 T04**

## T04：学习模式字幕显示

**目标与验收：** 应用自己排版当前条目（roadmap `m2/subtitle-view`，SUB-03、SUB-04、UX-SUB-01～05，UX-PLY-03 字幕下移）。具体为：
- 在按开始时间排序的数组上二分查找当前条目，两次 `time-pos` 之间插值；
- 原文每个词一个 `Run`；
- 三种显示模式，全局记住；
- 控制栏淡出时字幕下移；
- 设置页“字幕”组（原文字号、译文字号、离底部的距离）；
- ASS 轨可切到 mpv 原样渲染，按视频记住。

验收：
- 显示规则和模式切换有 Presentation 测试；
- 截图上字幕位置、模式、字号、下移正确；
- ASS 原样模式截图上由 mpv 按样式渲染；与参考播放器的对比留到 T07（U01）。

**依赖与已知事实：** T03 已合并。M2 没有译文，`SubtitleLinePresenter` 的 `translation` 参数一律传 null、`isTranslating` 传 false；参数保留，M4 接入译文时不改规则。`ControlsAutoHide` 在暂停时不淡出。样式与位置数值见“规格依据”。

**阅读入口：** architecture-player 3.4；product-design-player UX-SUB-01～05、UX-PLY-02、UX-PLY-03；product-design.md 第 4 节“字幕”组、UX-SET-02、UX-VIS-08；原型 `player.html` 的 `.subs`、`.en`、`.zh`、`.zh.st`、`.fb`；本计划“规格依据”中“显示模式”“字幕样式数值”“字幕位置”“读取进度”“ASS 原样模式”各行；`PlayerPage.xaml.cs` 的 `UpdateVisibility`。

**Files：**

- Create：
  - Core `Subtitles/CueTimeline.cs`、`Subtitles/SubtitleDisplayMode.cs`；`Subtitles/CueText.cs` 加 `Segment`、`TextSegment`、`TextSegmentKind`；
  - Presentation `Player/Subtitles/SubtitleLinePresenter.cs`（含 `SubtitleLine`）、`Player/Subtitles/SubtitleClock.cs`；
  - App.Windows `Controls/SubtitleOverlay.xaml`、`Controls/SubtitleOverlay.xaml.cs`、`Controls/TextShadow.cs`；
  - 测试：Core `Subtitles/CueTimelineTests.cs`（`CueTextTests` 加 `Segment` 用例）；Presentation `Player/SubtitleLinePresenterTests.cs`、`Player/SubtitleClockTests.cs`、`Player/PlayerSubtitlesDisplayTests.cs`。
- Modify：
  - Core `Abstractions/AppSettings.cs`（`SubtitleSettings`、两个枚举、`AppSettings.Subtitle`）；
  - Infrastructure `Storage/JsonSettingsStore.cs`（选项加 `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)`；`Normalize` 把未定义的枚举值改回默认值、`Subtitle` 为 null 时补默认）；
  - Presentation `Player/Subtitles/PlayerSubtitles.cs`（构造函数加 `ISettingsStore settings, ITimerFactory timers, Func<TimeSpan> elapsed`；新增成员见 Interfaces）、`Player/PlayerViewModel.cs`（`CycleSubtitleMode` 交给 `PlayerSubtitles.CycleMode` 并显示提示；`SetSubtitleMode`、`ToggleOriginalAssStyle`）、`Settings/SettingsViewModel.cs`（三项设置，选项与“小 / 中 / 大 / 特大”“标准 / 较高 / 更高”文字）；
  - App.Windows `Pages/PlayerPage.xaml`（在双击网格之后、`Header` 之前放 `SubtitleOverlay`；右侧按钮组最前面加显示模式按钮和 `ModeMenu`）、`Pages/PlayerPage.xaml.cs`（把 `CurrentLines`、`StatusText`、样式、控制栏可见性交给字幕层；`AudioMenu` 在选中 ASS 轨时加 `ToggleMenuFlyoutItem`“原样显示 ASS 样式（不能查词）”；`Elapsed` 用 `Stopwatch`）、`Pages/SettingsPage.xaml(.cs)`（外层改为 `ScrollViewer`；左栏“播放”“字幕”两项，点击把对应组滚入视野；“字幕”组三个下拉框）；
  - 测试：Infrastructure `Storage/JsonSettingsStoreTests.cs`、Presentation `Settings/SettingsViewModelTests.cs`、`Player/PlayerViewModelTests.cs`（`M` 键）；
  - 文档：architecture-player 第 3 节标注加 3.4 已实现（字幕列表除外，T06）；architecture.md 第 4 节 `settings.json` 行不变（已写显示模式、字号）。
- 允许写入：上述文件；`acceptance.md`、`record.md`、本计划结果行。
- 禁止写入：逐句跳转和 `ab-loop`（T05）；右侧面板（T06）；查词命中表（M3）。

**Interfaces：**

- Consumes：T02、T03 的 `PlayerSubtitles`、`CueText.ForDisplay`、`SubtitleChoice`、`ISubtitleChoiceRepository`、`EngineTrackMatcher`。
- Produces：“共享接口”中 T04 的类型（`SubtitleDisplayMode`、`TextSegment`、`CueText.Segment`、`CueTimeline`、`SubtitleSettings` 与枚举、`SubtitleLine`、`SubtitleLinePresenter`）；以及：

```csharp
public sealed class SubtitleClock(Func<TimeSpan> elapsed) {
    public void Update(TimeSpan position, double speed, bool paused);   // 每次引擎状态到达时调用
    public TimeSpan Now { get; }   // 播放中 = 位置 + 距上次更新的时长 × 倍速，最多超出上次位置 1 秒；暂停时 = 位置
}
// PlayerSubtitles 新成员
public SubtitleDisplayMode Mode { get; }
public SubtitleSettings Style { get; }                      // 打开时从设置读入
public IReadOnlyList<SubtitleLine> CurrentLines { get; }    // 可观察；原样模式下为空；内容不变时不替换实例
public string? StatusText { get; }                          // “正在读取字幕… 42%”，其余 null
public bool IsOriginalAssStyle { get; }
public bool CanUseOriginalAssStyle { get; }                 // 选中轨为 Ass 或 Ssa
public CueTimeline? Timeline { get; }
public TimeSpan Position { get; }                           // SubtitleClock.Now
public string CycleMode();                                  // 返回提示文字
public string SetMode(SubtitleDisplayMode mode);
public string? ToggleOriginalAssStyle();                    // 不可用时返回 null
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。合成层阴影（`TextBlock.GetAlphaMask` + `DropShadow`）不显示或文字改变后阴影不更新时，改为在同一位置叠 8 个偏移 ±1.5 px 的黑色 `TextBlock` 作描边，在 record 写明；阴影是观感问题，不阻塞合并。

**结果：** 已完成（Core 84、Infrastructure 92、Presentation 93 项测试通过，5 秒实机冒烟零崩溃；步骤 6、7 截图在收尾时补测通过）

### 实施步骤

- [x] **步骤 1：建分支 `m2/subtitle-view`，写 Core 测试**

`CueTimelineTests`（条目 A 2～4 s、B 4.5～6.5 s、L 0～10 s 与 C 2～3 s 的重叠组另建一组）：
- `ActiveAt_is_start_inclusive_end_exclusive`：2 s → [A]；4 s → []；4.2 s → []；
- `ActiveAt_lists_overlaps_by_start`：重叠组 2.5 s → [L, C]；
- `ActiveAt_finds_long_cue_after_many_short_ones`：L 0～60 s 加 100 条 1 秒短句，在 55.5 s 处结果含 L；
- `ReferenceIndex_uses_ten_ms_tolerance`：1.995 s → A 的序号；1.9 s → null；5 s → B；7 s（空档）→ B。

`CueTextTests.Segment_splits_words_and_line_breaks`：`"Don't stop—now!\nOK"` → `Word "Don't"`、`Other " "`、`Word "stop"`、`Other "—"`、`Word "now"`、`Other "!"`、`LineBreak "\n"`、`Word "OK"`。

- [x] **步骤 2：实现 `CueTimeline`、`CueText.Segment`，运行 Core 测试通过**

`ActiveAt` 用二分查找找最后一个 `Start ≤ p` 的条目，借预先计算的“前缀最大 End”向前扫描到不可能再覆盖 p 为止。

- [x] **步骤 3：写 Presentation 测试**

`SubtitleLinePresenterTests`（条目文本 `"<i>Hi</i> there"`）：

| 模式 | 译文 / 翻译中 | 期望 |
| --- | --- | --- |
| Original | null / false | `Words` 为 `Hi`、` `、`there`；`Translation`、`StatusText` 为 null；`ShowFallbackTag` 为假 |
| Bilingual | null / false | `Words` 同上；`StatusText == "未翻译"` |
| Bilingual | null / true | `StatusText == "翻译中…"` |
| Bilingual | `你好` / false | `Translation == "你好"`，`TranslationUsesOriginalSize` 为假，`StatusText` 为 null |
| Translation | `你好` / false | `Words` 为 null，`Translation == "你好"`，`TranslationUsesOriginalSize` 为真 |
| Translation | null / false | `Words` 同上，`ShowFallbackTag` 为真，`StatusText` 为 null |

`SubtitleClockTests`：
- `Interpolates_while_playing`：`Update(10 s, 1, false)` 后经过 40 ms → 10.04 s；
- `Scales_with_speed`：倍速 1.5 → 10.06 s；
- `Holds_while_paused`；
- `Caps_at_one_second_past_last_update`：经过 3 秒 → 11 s；
- `New_update_resets_base`。

`PlayerSubtitlesDisplayTests`（手动定时器 `ManualTimerFactory`、可推进的 `elapsed`）：

| 测试 | 断言 |
| --- | --- |
| `Shows_active_cue_at_interpolated_position` | 条目 2～4 s、4.5～6.5 s；推送位置 4.4 s 播放中，推进 150 ms 并触发定时器 → `CurrentLines` 为第二条 |
| `Keeps_instance_when_lines_unchanged` | 同一条目内再次触发 → `CurrentLines` 引用不变 |
| `Cycle_mode_saves_setting_and_returns_toast` | 依次返回 `字幕：双语`、`字幕：译文`、`字幕：原文`；设置里 `DisplayMode` 随之改变 |
| `Mode_is_read_from_settings` | 设置为 Bilingual → `Mode == Bilingual`，当前行 `StatusText == "未翻译"` |
| `Status_text_while_loading` | 进度 0.42、无条目 → `StatusText == "正在读取字幕… 42%"`；加载完成后为 null |
| `Original_ass_style_hides_lines_and_shows_engine_subtitle` | 选中 ASS 轨后 `ToggleOriginalAssStyle()` → 返回 `字幕：原样样式`；`CurrentLines` 为空；引擎 `SetEngineSubtitle(<该轨 mpv ID>, true)`；保存 `UseOriginalAssStyle = true`；再切回 → `字幕：学习模式`，`SetEngineSubtitle(…, false)` |
| `Original_ass_style_is_restored_from_choice` | 保存的选择为该 ASS 轨且 `UseOriginalAssStyle` → 加载后即为原样模式 |
| `Cycle_mode_in_original_style_only_toasts` | 返回 `原样模式不能切换显示模式`，`Mode` 不变 |
| `Toggle_unavailable_for_srt` | SRT 轨 → 返回 null |
| `Selecting_another_track_leaves_original_style` | 原样模式下改选 SRT 轨 → `IsOriginalAssStyle` 为假，保存的 `UseOriginalAssStyle` 为假 |

`JsonSettingsStoreTests`：
- `Subtitle_settings_round_trip_as_strings`：保存后文件含 `"displayMode": "bilingual"`，重读相同；
- `Undefined_subtitle_enum_falls_back`：文件里 `"originalSize": 7` → `Medium`。

`SettingsViewModelTests.Subtitle_options_update_settings`：三项选项顺序和文字，改值写回设置。

`PlayerViewModelTests.M_cycles_subtitle_mode`：按 M 显示提示 `字幕：双语`。

- [x] **步骤 4：实现 Presentation 与设置，运行测试通过**

`PlayerSubtitles` 用一个 15 ms 重复定时器，在播放中且有条目时运行，每次触发按 `Position` 重算当前行；引擎状态到达时 `SubtitleClock.Update`，暂停或跳转后也立即重算一次。

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
```

预期：全部通过。

- [x] **步骤 5：实现字幕层与页面接入**

`SubtitleOverlay`：
- 根元素 `IsHitTestVisible="False"`、底部居中、带 `TranslateTransform`；
- 内部一个 `StackPanel`（`Spacing="6"`）；
- 每个 `SubtitleLine` 生成：原文 `TextBlock`（`Words` 逐段生成 `Run`，`LineBreak` 段生成 `LineBreak`；字体 `Segoe UI`、`SemiBold`、白色、`TextAlignment="Center"`、`TextWrapping="Wrap"`）、可选标签、译文 `TextBlock`（字体 `Microsoft YaHei UI`）、可选状态小字；
- 文字和标签的数值见“规格依据”。

`SetLines` 只在实例变化时重建。`SetStyle(SubtitleSettings)` 设字号和底边距。`SetControlsVisible(bool)` 用 200 ms `DoubleAnimation` 改 `TranslateTransform.Y`：控制栏显示时为 −72，隐藏时为 0。最大宽度在视频区 `SizeChanged` 时设为宽度的 82%。

`TextShadow.Attach(TextBlock text, FrameworkElement host)`：
1. 用 `ElementCompositionPreview.GetElementVisual(host).Compositor` 建 `ContainerVisual`，放两个 `SpriteVisual`；
2. 每个 sprite 的 `Shadow` 为 `DropShadow`（`Mask = text.GetAlphaMask()`，黑色，参数见“规格依据”）；
3. 用 `ElementCompositionPreview.SetElementChildVisual(host, container)` 挂上；
4. `host` 放在 `TextBlock` 下层、尺寸相同，在 `SizeChanged` 时更新 sprite 尺寸。

`PlayerPage`：
- 订阅 `PlayerSubtitles` 的属性变化，调用上述方法；
- `UpdateVisibility` 同时调 `SetControlsVisible`；
- 显示模式按钮内容随 `Mode` 改；
- `ModeMenu` 三项单选，点击调用 `vm.SetSubtitleMode`；
- `AudioMenu` 在 `CanUseOriginalAssStyle` 时于字幕项之后加开关项。

- [x] **步骤 6：应用截图检查（合成样片）**

用 `Start-App.ps1 -File tmp/samples/sample.mkv`（后台），`Activate`。

| 检查 | 操作 | 判据 |
| --- | --- | --- |
| 学习模式 | 启动约 2.7 秒时按 Space 暂停，截图 `t04-original.png` | 画面下方居中一行白字 `I'm heading down to the bike room.`，有黑色描边阴影，在控制栏上方 |
| 双语 | 按 M，截图 `t04-bilingual.png` | 顶部提示 `字幕：双语`；原文下方灰底小字 `未翻译`；模式按钮显示“双语” |
| 只显示译文 | 再按 M，截图 `t04-translation.png` | 原文右侧橙色小标签 `未翻译，显示原文` |
| 记住模式 | 再按 M 回到原文；关闭并重开，截图 | 模式按钮显示“原文” |
| 字幕下移 | 按 Space 继续播放，不动鼠标 4 秒后截图 `t04-hidden.png`，与控制栏显示时（移动鼠标后立即）的截图 `t04-shown.png` 比较 | 两图里字幕最下一行亮像素的纵坐标相差 60～84 px（72 px 加窗口缩放误差） |
| 字号与位置设置 | 设置页把原文字号改“特大”、离底部改“更高”，重开样片在同一条暂停截图 `t04-large.png` | 字高明显大于 `t04-original.png`（约 1.4 倍），字幕整体上移约 96 px；检查后恢复默认 |
| ASS 原样模式 | 菜单打开“原样显示 ASS 样式”，在 22.5 秒附近暂停截图 `t04-ass-top.png`，在 32.5 秒附近暂停截图 `t04-ass-yellow.png` | 提示 `字幕：原样样式`；应用字幕层不显示；前者文字在画面顶部，后者文字为黄色（mpv 渲染） |
| 原样模式按视频记住 | 关闭并重开，在 ASS 第 0 条暂停截图 | 仍为 mpv 渲染（应用字幕层不显示）；关掉开关后恢复应用排版 |

暂停时刻用 `→` 键（5 秒一跳）从 0 跳到目标附近；ASS 第 8 条在 22～24 秒、第 12 条在 32～34 秒。

- [x] **步骤 7：真实片源截图**

1. 打开 S05E09；
2. 读图找到进度条，在约 50% 处点击；
3. 每隔 1.5 秒截图，最多 10 张，直到出现字幕，留下一张 `t04-real.png`；
4. 判据：4K 画面上字幕清晰可读、居中、在控制栏上方，没有被裁切。

观感好坏留给 T07 U02。

- [x] **步骤 8：登记、自审、开 PR、合并**

登记 acceptance：
- A09：T04 测试通过；
- A10：SUB-03 截图检查（模式、记住、未翻译提示）；
- A11：字幕下移、字号设置截图；
- A12：SUB-04 原样模式截图，参考播放器对比为“未验证（T07 U01）”。

提交 `feat: render learning-mode subtitles with display modes (T04)`，PR 同名，按合并条件合并。

- [x] **步骤 9：填写结果并继续 T05**

## T05：逐句跳转与单句循环

**目标与验收：** 上一句、下一句、重播当前句、单句循环（roadmap `m2/cue-navigation`，PLY-06、PLY-07）。键盘 A / D / S / R，控制栏上一句、下一句按钮。验收：
- 跳转后播放位置等于目标条目的开始时间（引擎集成测试，误差 ≤ 1 ms）；
- 开启单句循环后，播放位置始终在该句开始和结束之间；
- 普通跳转清除循环；
- 逐句跳转移动循环。

**依赖与已知事实：** T04 已合并，`PlayerSubtitles.Timeline`、`Position` 可用。mpv `ab-loop` 行为见“规格依据”。已有 `InputAction.PreviousCue`、`NextCue`、`ReplayCue` 和 A / D / S 绑定，`PlayerViewModel.Handle` 还没处理它们。

**阅读入口：** 本计划“规格依据”中“逐句跳转”“单句循环”“控制栏（M2）”三行；architecture-player 1.3、5.1；`source/CineGloss.Core/Input/KeyboardBindings.cs`；`PlayerViewModel.Handle`、`SeekTo`。

**Files：**

- Create：Core `Subtitles/CueNavigation.cs`；测试 Core `Subtitles/CueNavigationTests.cs`、Infrastructure `Subtitles/CueJumpTests.cs`、Presentation `Player/PlayerViewModelNavigationTests.cs`。
- Modify：
  - Core `Input/InputAction.cs`（末尾加 `ToggleCueLoop`）、`Input/KeyChord.cs`（`InputKey` 末尾加 `R`）、`Input/KeyboardBindings.cs`（`R` → `ToggleCueLoop`）、`Playback/IPlaybackEngine.cs`（`SetLoop`）；
  - Infrastructure `Mpv/MpvPlaybackEngine.cs`（`SetLoop`：`ab-loop-a`、`ab-loop-b`，null 写 `no`）；
  - Presentation `Player/Subtitles/PlayerSubtitles.cs`（新增成员见 Interfaces；`SelectTrack` 成功时清除循环）、`Player/PlayerViewModel.cs`（`Handle` 处理四个动作；`SeekTo` 先清除循环并在清除时提示 `单句循环：关`；`HasCues` 供按钮可用性）；
  - App.Windows `Input/VirtualKeyMap.cs`（`VirtualKey.R`）、`Pages/PlayerPage.xaml`（播放按钮后加“上一句”“下一句”按钮）、`Pages/PlayerPage.xaml.cs`（按钮点击、可用性）；
  - 测试 `Core.Tests/Input/KeyboardBindingsTests.cs`（R）、`Presentation.Tests/Fakes/FakePlaybackEngine.cs`（`SetLoop`）、`Infrastructure.Tests/Mpv/MpvPlaybackEngineTests.cs`；
  - 文档：architecture-player 1.3 开头“留到 M2”一句改为已实现，`ab-loop` 一行改为“单句重放与单句循环……（PLY-07）”，5.1 动作列表加 `ToggleCueLoop`；architecture.md 2.2 `IPlaybackEngine` 加 `SetLoop`。
- 允许写入：上述文件；`acceptance.md`、`record.md`、本计划结果行。
- 禁止写入：右侧面板（T06）；手柄映射（M5）。

**Interfaces：**

- Consumes：T04 的 `CueTimeline`、`PlayerSubtitles.Timeline`、`Position`。
- Produces：`CueNavigation`、`InputAction.ToggleCueLoop`、`InputKey.R`、`IPlaybackEngine.SetLoop`；`PlayerSubtitles` 新成员：

```csharp
public bool IsLooping { get; }
public string? JumpPrevious();    // 返回提示文字（没有条目时“没有可用的字幕”），目标不存在时 null
public string? JumpNext();
public string? Replay();
public string? ToggleLoop();      // “单句循环：开” / “单句循环：关” / “没有可用的字幕”
public string? ClearLoop();       // 循环中返回“单句循环：关”，否则 null
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。`CueJumpTests` 位置误差超过 1 ms 时，确认跳转用的是 `absolute+exact` 且等到 `PLAYBACK_RESTART` 之后再读 `time-pos`，不放宽误差。

**结果：** 已完成（Core 92、Presentation 100、Infrastructure 94 项测试通过，含 ≤ 1 ms 跳转与 5 秒单句循环集成测试；步骤 6 截图在收尾时补测通过）

### 实施步骤

- [x] **步骤 1：建分支 `m2/cue-navigation`，写 Core 测试**

`CueNavigationTests`（条目 A 2～4 s、B 4.5～6.5 s、C 7～9 s）：

| 位置 | Previous | Next | Replay |
| --- | --- | --- | --- |
| 0 s | null | A | null |
| 1.995 s | null | B | A |
| 3 s（A 内） | null | B | A |
| 4.2 s（A 后空档） | A | B | A |
| 5 s（B 内） | A | C | B |
| 4.5 s（刚跳到 B） | A | C | B |
| 9.5 s（末尾之后） | C | null | C |

`KeyboardBindingsTests` 增加 `R` → `ToggleCueLoop`。

- [x] **步骤 2：实现 `CueNavigation` 和输入枚举，运行 Core 测试通过**

- [x] **步骤 3：引擎循环与跳转集成测试**

- `MpvPlaybackEngineTests.Loop_keeps_position_inside_range`：`sample.mkv` 暂停跳到 2 s，`SetLoop(2 s, 4 s)`，播放 5 秒，每 250 ms 取一次位置，全部在 [2.0, 4.1] 秒；`SetLoop(null, null)` 后 `ab-loop-a` 为 `no`。
- `CueJumpTests.Next_and_previous_land_on_cue_start`：用 `LocalSubtitleSource` 读 `mkv:4`；暂停在 0 s；`CueNavigation.Next` 三次、`Previous` 一次，每次 `Seek(target.Start)` 后等 `PLAYBACK_RESTART`；`Position` 与 `target.Start` 相差 ≤ 1 ms。

实现 `SetLoop` 后运行 Infrastructure 测试通过。

- [x] **步骤 4：写 `PlayerViewModelNavigationTests`**

| 测试 | 断言 |
| --- | --- |
| `Next_seeks_to_next_cue_start` | 位置 3 s，按 D → `Seek(4.5 s)` |
| `Previous_inside_cue_goes_to_previous` | 位置 5 s，按 A → `Seek(2 s)` |
| `Previous_in_gap_goes_to_last_cue` | 位置 4.2 s，按 A → `Seek(2 s)` |
| `Replay_seeks_current_cue_start` | 位置 5.5 s，按 S → `Seek(4.5 s)` |
| `No_target_does_nothing` | 位置 0 s 按 A → 不调用 `Seek`，无提示 |
| `No_cues_toasts_no_subtitles` | 无条目时按 D → 提示 `没有可用的字幕` |
| `Toggle_loop_sets_engine_loop_and_seeks` | 位置 5 s 按 R → `SetLoop(4.5 s, 6.5 s)`、`Seek(4.5 s)`、提示 `单句循环：开`；再按 R → `SetLoop(null, null)`、提示 `单句循环：关` |
| `Next_moves_loop_to_target` | 循环 B 时按 D → `SetLoop(7 s, 9 s)`、`Seek(7 s)` |
| `Seeking_clears_cue_loop` | 循环中按 → → `SetLoop(null, null)`、提示 `单句循环：关`，然后 `Seek(位置 + 5 s)` |
| `Changing_track_clears_loop` | 循环中 `SelectSubtitleTrack` 另一条 → `SetLoop(null, null)` |

- [x] **步骤 5：实现 Presentation 与页面，运行测试通过**

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
```

- [x] **步骤 6：应用截图检查**

打开 `sample.mkv`，`Activate`，立即按 Space 暂停（0 秒附近）。

| 操作 | 判据（时间标签） |
| --- | --- |
| 按 D | `00:02` |
| 再按 D | `00:04` |
| 按 A | `00:02` |
| 按 S | `00:02` |
| 按 R，再按 Space 播放，等 5 秒中每秒截图 | 提示 `单句循环：开`；时间标签只出现 `00:02`、`00:03` |
| 按 → | 提示 `单句循环：关`；时间标签前进到 `00:07` 以后 |
| 点控制栏“下一句”按钮 | 时间标签跳到下一句开始 |

再打开没有字幕的 `tmp/samples/decode/h264-1080p.mkv`：上一句、下一句按钮不可用，按 D 提示 `没有可用的字幕`。

- [x] **步骤 7：登记、自审、开 PR、合并**

登记 acceptance：
- A13：T05 测试通过（含 `CueJumpTests` ≤ 1 ms、循环范围）；
- A14：PLY-06、PLY-07 截图检查。

提交 `feat: add previous, next, replay and loop for subtitle lines (T05)`，PR 同名，按合并条件合并。

- [x] **步骤 8：填写结果并继续 T06**

## T06：右侧面板与字幕列表

**目标与验收：** 右侧面板（约 400 px，标签页“字幕列表”“翻译过程”）和字幕列表（roadmap `m2/subtitle-list`，SUB-09，UX-PLY-05、UX-SUB-12、UX-SUB-13）。验收：
- L 键和“面板”按钮开关面板，打开时视频区缩到左边；
- 当前句高亮并滚到中部；
- 点任意一句后，播放位置等于该句开始时间；
- 列表内容随显示模式变化；
- Esc 先关菜单、再关面板、再退出播放页。

**依赖与已知事实：** T05 已合并，`PlayerSubtitles` 有 `Timeline`、`Mode`、`IsLooping`。WinAppSDK 1.8 有 `SelectorBar`，用它做两个标签页。

**阅读入口：** product-design-player 第 3 节、UX-PLY-05、6.1 的 B 返回顺序；原型 `player.html` 的 `.panel`、`.it`、`.it.cur`；本计划“规格依据”中“右侧面板”“字幕列表”两行；`PlayerViewModel.Back`。

**Files：**

- Create：Presentation `Player/Subtitles/SubtitleListItem.cs`；App.Windows `Controls/SubtitleListPanel.xaml`、`Controls/SubtitleListPanel.xaml.cs`；测试 Presentation `Player/PlayerSubtitlesListTests.cs`、`Player/PlayerViewModelPanelTests.cs`。
- Modify：
  - Presentation `Player/Subtitles/PlayerSubtitles.cs`（新增成员见 Interfaces）、`Player/PlayerViewModel.cs`（`IsSidePanelOpen`，初始 false；`ToggleSidePanel` 动作；`Back()` 顺序为菜单 → 面板 → 退出，关面板时返回 `None`；`JumpToCue(int cueIndex)` 调用 `PlayerSubtitles.JumpTo` 并显示返回的提示）；
  - App.Windows `Pages/PlayerPage.xaml`：`PlayerRoot` 改为两列，现有内容放第 0 列，面板放第 1 列（关闭时 `Collapsed`）；全屏按钮前加“面板”按钮。`Pages/PlayerPage.xaml.cs`：面板开关、列表跳转、`L` 键；
  - 文档：architecture-player 第 3 节标注改为“3.1～3.4 已实现；3.5 是目标规则，尚未实现（M3）”。
- 允许写入：上述文件；`acceptance.md`、`record.md`、本计划结果行。
- 禁止写入：翻译过程页的真实内容（M4）；手柄焦点（M5）。

**Interfaces：**

- Consumes：T04、T05 的 `PlayerSubtitles`、`SubtitleLinePresenter`、`CueNavigation`。
- Produces：`SubtitleListItem`；`PlayerSubtitles` 新成员：

```csharp
public IReadOnlyList<SubtitleListItem> ListItems { get; }   // 选中轨或模式变化时重建；StartText 用 TimeText.Format
public int? CurrentListIndex { get; }                       // CueTimeline.ReferenceIndex(Position)，变化才通知
public string? JumpTo(int cueIndex);                        // 跳到该句开始；循环中把循环移过去；返回提示或 null
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。虚拟化列表上居中滚动不稳定（目标项未生成容器）时，先 `ScrollIntoView`，在下一次布局后再按容器位置 `ChangeView` 居中；仍不稳定就退回只用 `ScrollIntoView`（保证可见，不保证居中），在 record 写明。

**结果：** 已完成，`305cbbf`（Presentation 107 项测试通过，PR #21 CI 通过；步骤 4 截图首次失败（列表行为空白、无高亮），经 PR #22 修复后复测通过，见 record）

### 实施步骤

- [x] **步骤 1：建分支 `m2/subtitle-list`，写 Presentation 测试**

`PlayerSubtitlesListTests`：

| 测试 | 断言 |
| --- | --- |
| `List_items_follow_mode` | 原文模式行的 `StatusText` 为 null；双语为 `未翻译`；只显示译文模式 `ShowFallbackTag` 为真；`StartText` 为 `00:02` 等 |
| `List_rebuilds_on_track_change` | 改选另一条轨后 `ListItems` 条数随之变化 |
| `Current_list_index_tracks_reference_cue` | 位置 3 s → 0；4.2 s（空档）→ 0；5 s → 1；0 s → null |
| `JumpTo_seeks_cue_start` | `JumpTo(2)` → `Seek(7 s)` |
| `JumpTo_moves_loop` | 循环中 `JumpTo(2)` → `SetLoop(7 s, 9 s)` |

`PlayerViewModelPanelTests`：
- `Panel_starts_closed`；
- `L_toggles_panel`；
- `Back_closes_menu_then_panel_then_exits`：菜单开时返回 `CloseMenu`；关菜单后面板开时返回 `None` 且面板关闭；再按返回 `ExitPlayer`。

- [x] **步骤 2：实现 Presentation，运行 Presentation 测试通过**

- [x] **步骤 3：实现面板**

`SubtitleListPanel`：
- `SelectorBar` 两项“字幕列表”“翻译过程”；
- 列表为 `ListView`（`SelectionMode="None"`、`IsItemClickEnabled="True"`），行模板左侧开始时间，右侧原文 / 译文 / 状态小字，样式同“规格依据”；
- 当前行底色在 `CurrentListIndex` 变化时设到对应容器上，旧容器还原；
- 自动滚动按“规格依据”中“字幕列表”一行；
- 点击一行调用 `vm.JumpToCue(index)`；
- “翻译过程”页一行灰字“尚未接入翻译”。

- [x] **步骤 4：应用截图检查**

打开 `sample.mkv`，`Activate`，暂停在 0 秒附近。

| 操作 | 判据 |
| --- | --- |
| 按 L，截图 `t06-panel.png` | 右侧约 400 px 面板，视频区变窄、画面不变形；列表 20 行，左列 `00:02`、`00:04`… |
| 按 D 两次后截图 | 第 2 行（`00:04`）高亮 |
| 点第 10 行（`00:24`） | 时间标签 `00:24`，该行高亮 |
| 按 M 切到双语后截图 | 列表各行原文下方有灰字 `未翻译` |
| 按 Esc | 面板关闭，仍在播放页；再按 Esc 回到首页 |
| 切到“翻译过程”标签 | 显示“尚未接入翻译” |

真实片源：打开面板，列表行数等于英文轨条数，播放中当前行高亮并位于列表中部附近。

- [x] **步骤 5：登记、自审、开 PR、合并**

登记 acceptance：
- A15：T06 测试通过；
- A16：SUB-09 截图检查。

提交 `feat: add the subtitle list side panel (T06)`，PR 同名，按合并条件合并。

- [x] **步骤 6：填写结果，交用户做 T07 检查**

T06 的结果行随 T07 的 PR 提交。向用户给出 T07 检查清单后停下，等用户的检查结果。

## T07：用户真机检查与 M2 收尾

**目标与验收：** 用户完成需要眼睛判断的检查；验收表走完一遍；M2 记录写摘要；`status.md` 标 M2 完成；计划状态标已完成。只改文档，分支 `m2/acceptance`。

**依赖与已知事实：** T06 已合并，用户已给出 U01～U03 的结果。

**阅读入口：** `acceptance.md`、`record.md`；`docs/status.md`；roadmap 2.5。

**Files：**

- Modify：`docs/tasks/2026-11-28-m2-subtitles/acceptance.md`（U01～U03 结果；A 项补 CI 链接）、`record.md`（开头 3～5 行摘要）、`docs/status.md`（M2 完成、下一步编写 M3 计划；“进行中任务”改为“无。”；检查中发现的遗留问题写进“未完成”）、本计划（T06、T07 结果，“计划状态”改为已完成）。
- 允许写入：上述文件。
- 禁止写入：代码。检查不通过的项另开修复任务（`m2/fix-<名称>`），不在 T07 改代码。

**Interfaces：** 不适用。

**失败与回滚：** 只改文档。某项不通过时照实记“失败”，在 `status.md`“未完成”写一条，并向用户提出修复任务；M2 只有在失败项修复并复测通过后才标完成，否则 `status.md` 写“M2 进行中：等待 <修复任务>”。

**结果：** U01～U03 用户检查通过；U03 指出列表换句滑动生硬，经 `m2/fix-list-scroll`（PR #23）修复（A17）。ASS 原样模式字幕被进度条压住经 `m2/fix-ass-overlap`（PR #26）修复（A18）。T07 收尾为 `b82409b`（PR #24）。

### 实施步骤

- [x] **步骤 1：向用户给出检查清单**

| 编号 | 检查 | 怎么做 | 通过标准 |
| --- | --- | --- | --- |
| U01 | SUB-04：ASS 原样模式与参考播放器一致 | 用 CineGloss 打开 `tmp/samples/sample.mkv`，字幕选 `Styled`，打开“原样显示 ASS 样式”；在第 4 句（约 12 秒，斜体）、第 8 句（约 22 秒，顶部）、第 12 句（约 32 秒，黄色）暂停；用 PotPlayer 打开同一文件、同一字幕轨对比 | 位置、颜色、斜体与 PotPlayer 一致；关掉开关后恢复为应用排版的字幕 |
| U02 | 真实 4K 片源的学习模式字幕观感 | 打开真实片源，在亮场景和暗场景各看几句；设置里字号分别用“中”和“特大”、离底部用“标准”和“更高” | 文字在亮背景上也清楚（描边阴影有效）；不压住控制栏；控制栏淡出后字幕下移自然 |
| U03 | 真实片源上的逐句操作 | 在真实片源上用 A、D、S、R 和字幕列表点句 | 跳到的都是句子开头；单句循环只在当前句内重复；列表高亮跟随播放 |

- [x] **步骤 2：登记用户结果**

按用户的回答把 U01～U03 写成“通过 / 失败 / 未验证”，依据写用户原话要点和日期。

- [x] **步骤 3：收尾文档**

- `record.md` 开头写 3～5 行摘要：任务和 PR、真实片源提取耗时、偏差；
- `status.md` 按 Files 更新；
- 本计划 T06、T07 结果行；“计划状态”为 `已完成（<日期>，最终 SHA <T07 squash 提交>）`，计划状态这次更新在合并后单独提交一个文档 PR，或并进下一个任务的第一个 PR。

- [x] **步骤 4：开 PR、合并**

```bash
git switch main && git pull --ff-only && git switch -c m2/acceptance
```

显式暂存上述文档，提交 `docs: record M2 acceptance results (T07)`，开 PR；`gh pr checks` 报告无检查时直接合并。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T06 步骤 6；任务之间不询问是否继续，不在中途结束回复。T07 在用户给出检查结果后执行。
- 必须停下的情况：只限“执行授权”节列出的三类。停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；
  - T06 的结果和 T07 的收尾随 T07 的 PR 提交；
  - 不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场（`git status`、`git branch -a`、`gh pr list --state all`），已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。每个任务在自己的 `m2/*` 分支上提交，PR 合并后回到 `main`。
  - 只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 本计划集与规划时改动的 `docs/roadmap.md`、`docs/requirements.md`、`docs/product-design/product-design-player.md`、`docs/status.md` 尚未提交，随 T01 提交（T01 步骤 1）。
  - 未列入“执行授权”的 push、发布或部署不执行。
