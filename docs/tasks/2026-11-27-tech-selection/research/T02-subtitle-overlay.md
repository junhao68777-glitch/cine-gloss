# T02 字幕读取、渲染与查词叠加调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

1. 两条嵌入路径共用字幕时间轴。推荐用 `ffprobe` 枚举内嵌文字轨，用 `ffmpeg` 一次提取所选整轨，用 `libse` 解析 SRT/ASS 与外挂文件。ASS 保留原始样式数据和纯文本两份表示。mpv 的 `track-list` 用于对应播放轨，`sub-text`、`sub-start`、`sub-end` 只用于核对当前字幕。依据见 [ffprobe 手册](https://ffmpeg.org/ffprobe.html)、[ffmpeg 手册](https://ffmpeg.org/ffmpeg.html)、[libse](https://www.nuget.org/packages/libse/5.4.0)、[mpv v0.42.0 属性](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)。
2. ① render API：推荐 SDR XAML 层画双语、卡片、光标与列表。原文用 `TextBlock` 排版并缓存词的边界，鼠标和手柄共用边界。普通文字轨默认走这一模式。ASS 可单独切到 mpv 原样渲染。依据见 [WinUI TextBlock](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.textblock?view=windows-app-sdk-1.8)、[mpv 字幕选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。
3. ② `wid`：推荐同一时间轴和命中模型，屏内字幕、卡片和手柄光标按需渲染成局部 BGRA 位图，通过 `overlay-add` 交给 mpv。坐标与实际排版由应用维护。列表优先放在视频 HWND 旁的 XAML 区域（推断）。ASS 原样模式仍可交给 mpv。依据见 [mpv `wid`](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)、[mpv overlay 命令](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)。
4. 推荐以下来源接口供评审。文字文件和容器适配器可在开始播放前枚举完整快照，后续 OCR/语音识别可异步提交条目。预翻译在快照完成后按批次读取稳定时间轴，播放、列表与查词可以消费已经产生的条目（推断）。

```csharp
public sealed record Cue(string Id, TimeSpan Start, TimeSpan End, string Text);
public sealed record SubtitleTrack(string Id, string? Language, bool IsForced);

public interface ISubtitleSource
{
    ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken cancellationToken);
    IAsyncEnumerable<Cue> ReadCuesAsync(string trackId, CancellationToken cancellationToken);
}
```

`Cue.Id` 在同一来源、轨及版本内稳定，回看不产生新 ID。`Start`、`End` 使用媒体时间轴，区间为 `[Start, End)`。每轨可以存在重叠条目，按时间和事件顺序稳定排序。ASS 原始头、样式、绘图事件和原始定位字段由原始轨及可选的样式侧表保存，按 `Cue.Id` 关联。未来 OCR 适配器输入 PGS 图形事件或带时间戳的视频帧，ASR 适配器输入带时间戳的音频，均输出文字 `Cue`。逐段输出时，列表和翻译沿用同一条目模型，完整预翻译仍需有限且已结束的快照（推断）。

## 选项与取舍

### 整轨提取与解析

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| 独立 FFmpeg CLI（推荐） | `ffprobe` 给出流索引、编解码器和语言等元数据。`-map 0:<index> -c:s copy` 可复制 SRT 或 ASS 到匹配的输出容器，`mov_text` 可转 SRT。无需视频解码。 | 需随包带 `ffmpeg.exe` 和 `ffprobe.exe`、异步管道/取消和临时输出管理。逐轨扫描有 I/O 成本。Gyan 9.1 essentials 7z 全包 36,671,021 字节，含 `ffplay`，可作现成包体积量级参照。候选精简双程序的实际体积未测。 | 同时覆盖 MKV、MP4、SRT、ASS、`mov_text`。可评估轻量 LGPL 构建。见 [ffmpeg 的映射与 streamcopy](https://ffmpeg.org/ffmpeg.html)、[Gyan 9.1 资产](https://github.com/GyanD/codexffmpeg/releases/tag/9.1)、[FFmpeg 许可](https://ffmpeg.org/legal.html)。 |
| FFmpeg.AutoGen 与独立原生库 | 8.1.0 绑定包约 0.63 MB，MIT。可在同一进程复用解复用/解码，一次扫描选定流，并直接取得时间戳和文本包。省去进程启动和临时文件（推断）。 | 需匹配 FFmpeg ABI 和 CPU 架构，原生文件仍占包体积。Gyan 9.1 全量共享构建 7z 为 62,725,208 字节，只说明现成包量级，绑定 8.1 须配 8.1 的原生库。需自行处理原生生命周期、错误、时间基及字幕编码，扫描的 I/O 仍存在（推断）。 | 可为更深集成或多轨单扫保留备选。见 [绑定 README](https://github.com/Ruslan-B/FFmpeg.AutoGen)、[8.1.0 包](https://www.nuget.org/packages/FFmpeg.AutoGen/8.1.0)、[全量共享包](https://github.com/GyanD/codexffmpeg/releases/tag/9.1)。 |
| 纯 C# Matroska 路线 | `StefH/Matroska` 0.0.12 本体包约 0.11 MB，MIT，可作为 EBML 读取基础，部署体积最低的候选（推断）。 | 示例主要是结构反序列化与 Opus 提取。字幕支持要处理轨、时间戳、BlockDuration、ASS `CodecPrivate` 等，还需另实现 MP4/`mov_text`。一次性物化整个容器可能增加内存和扫描时间（推断）。 | 单独使用覆盖不了 SUB-01。可比较 `libse` 自带 MKV/MP4 读取能力，实测覆盖及时间精度后再考虑省掉原生工具。见 [StefH/Matroska](https://github.com/StefH/Matroska)、[Matroska 字幕表述](https://www.matroska.org/technical/subtitles.html)、[libse 支持范围](https://github.com/SubtitleEdit/subtitleedit/tree/main/src/libse)。 |

官方 v0.42.0 MinGW libmpv 构建脚本把 FFmpeg 配成 `--enable-static --disable-shared --disable-{doc,programs}` 并在构建 mpv 时使用 `--prefer-static`。Meson 对 libmpv 设隐藏符号可见性，公开头用 `MPV_EXPORT` 导出 mpv API。据此确认官方构建设计是将 FFmpeg 链入 DLL，FFmpeg C API 无公开 ABI 保证（推断）。尚未检查发布二进制的实际 PE 导出表。不能把 mpv 的 DLL 当作绑定库所需的 `avformat`/`avcodec` 共享库。见 [官方构建脚本](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh)、[Meson](https://github.com/mpv-player/mpv/blob/v0.42.0/meson.build)、[客户端头](https://github.com/mpv-player/mpv/blob/v0.42.0/include/mpv/client.h)。

- 用 `ffprobe -v error -select_streams s -show_streams -of json <video>` 作为提取端轨表。只列文字编码，优先英语且非 forced 的整轨，标题和条目覆盖用于辅助判定标签缺失或错误的样片，允许改选。用户选定后用 `-map 0:<ffprobe index>`，别把 mpv `sid` 当成 FFmpeg 流索引。mpv `ff-index` 在内置 MKV demuxer 下通常匹配，手册明确不保证。可靠的回退是将已提取的 ASS 以 `sub-add` 加载并用其 `sid` 渲染，仍需验证原容器附带字体与渲染效果（推断）。见 [ffprobe 轨信息](https://ffmpeg.org/ffprobe.html)、[mpv 轨属性和 `sub-add`](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)。
- ASS 优先 streamcopy 到 `.ass`，SRT copy 到 `.srt`，`mov_text` 解码后编码 SubRip。核对相对视频起始时间、非零时间基、ASS 重叠事件、`mov_text` 样式损失。轨提取走后台且可取消，缓存键包含文件、轨和提取版本。选轨后用 Cue 时间索引驱动原文、译文与列表，切换只改展示状态。单句译文绑当前 `Cue.Id` 与只原文模式，播放跨句/跳转换句即清除。整轨预翻译、批次上下文与失败后拆分均沿用 Cue ID（推断）。见 [ffmpeg 时间戳与编解码](https://ffmpeg.org/ffmpeg.html)。
- 解析优先评估 `libse` 5.4.0（MIT，NuGet 本体 2,487,892 字节，含 SRT/ASS）。原版 `AlexPoint/SubtitlesParser` 是 MIT，可作轻量 SRT 候选。续作 `SubtitlesParserV2` 明列 SRT/ASS 支持，当前版本 LGPL-3.0。选择前用样片核对换行、转义、ASS 注释/绘图过滤和重复时间戳，原始 ASS 不依赖解析库往返重写。依据见 [libse 5.4.0](https://www.nuget.org/packages/libse/5.4.0)、[原版](https://github.com/AlexPoint/SubtitlesParser)、[V2 条款](https://github.com/kitsumed/SubtitlesParserV2#licenses--acknowledgements)。

### 字幕合成、命中与 ASS

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| ① `TextBlock` + `TextPointer`（推荐起点） | 同一段文字统一排版，保持换行、字形连写，元素少。由 `ContentStart`、`GetPositionAtOffset`、`GetCharacterRect` 在布局完成后还原词的可视范围。 | API 给字符边界位置，需校对内联元素/Unicode 偏移，跨行时按行分矩形，合字、双向文本与末尾标点须验准确度。字幕或宽度/DPI 改变时重建词边界，命中时只查缓存（推断）。 | DIC-01/NFR-03 的优先路径。见 [字符矩形](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.documents.textpointer.getcharacterrect?view=windows-app-sdk-1.8)、[位置偏移](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.documents.textpointer.getpositionatoffset?view=windows-app-sdk-1.8)。 |
| ① 每词一个元素 | 原生元素有直接的布局盒和指针事件，附加高亮、下划线方便。 | 词间空格、换行、断词和连写常需自己处理。词多时增加 XAML 对象、布局与 UI 线程开销（推断）。 | 可做首轮对照，避免把右侧整轨列表也拆成逐词元素。见 [WinUI 文本控件说明](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/text-block)。 |
| ① `RichTextBlock` + `Run` | 多段与内联样式灵活，可辅助映射 ASS 样式。 | `Run` 不提供独立的布局盒，精确的可见词几何仍需 TextPointer 或底层排版。布局成本预计高于短句 `TextBlock`（推断）。 | 样式收益大时再采用，不作为命中优化。见 [RichTextBlock](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.richtextblock?view=windows-app-sdk-1.8)、[Run](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.documents.run?view=windows-app-sdk-1.8)。 |
| ② `overlay-add`，应用负责排版与输入 | 可在 mpv 视频输出上画带透明度的字幕/卡片/光标。可用 DirectWrite 同一份布局画字并以 `HitTestPoint` 或 `HitTestTextRange` 取几何。 | 位图为预乘 BGRA。更新有复制/上传成本，用局部小图、复用缓存、只在画面元素确实变化时提交，避开整窗高频截图。像素坐标要经 OSD、DPI、视频矩形及黑边换算。mpv overlay 不接管 XAML 控件命中与无障碍。 | 推荐先连通小区域。`&address` 模式需正确管理固定内存、stride 与命令完成时机。见 [mpv overlay](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)、[DirectWrite 范围命中](https://learn.microsoft.com/en-us/windows/win32/api/dwrite/nf-dwrite-idwritetextlayout-hittesttextrange)、[点命中](https://learn.microsoft.com/en-us/windows/win32/api/dwrite/nf-dwrite-idwritetextlayout-hittestpoint)。 |
| ② `osd-overlay` / `secondary-sid` | `osd-overlay` 可提交 ASS 文本、位置和简单矢量背景。生成外部译文轨后用 `secondary-sid` 可快速验证同屏。 | OSD 的可选边界是整体范围，缺词级几何。`secondary-sid` 默认位于顶部，且对格式和副轨有独立规则。持续翻译、单句译文与贴词卡片仍由应用控制。 | 适合作轻量显示与排错。见 [mpv 命令和副轨选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)、[选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。 |
| ② 透明窗口盖在视频 HWND 上 | 兄弟子窗口或随主窗口移动的透明 owned popup 可保留 XAML 界面（推断）。 | 需验证层叠顺序、边缘裁剪、键鼠穿透、焦点、遮挡、全屏、混合 DPI 和 HDR。顶层透明覆盖可能影响合成路径（推断）。 | 位图方案达不到交互或无障碍要求时，再评估此路线。见 [Win32 窗口层级与 layered window](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)。 |

- ASS 推荐按轨型切换。普通轨和 ASS 学习模式统一由应用排版，初期仅映射稳定的对齐/位置、字色、字号等属性，保留原始信息以便回退。复杂定位、动画、卡拉 OK、矢量绘图和字体依赖无法承诺复刻。在 ASS 原样模式让 mpv/libass 显示内嵌原轨或外挂原文件（保留字体附件并避免应用样式覆盖），译文独立叠加，原样字形无应用可用的单词命中几何。要查词时回学习模式或在字幕列表上交互。自动选模式前由用户决定默认优先项（推断）。依据见 [libass](https://github.com/libass/libass)、[Matroska 字幕](https://www.matroska.org/technical/subtitles.html)、[mpv 字幕样式选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。
- 学习模式设置 mpv `sub-visibility=no`，保留选轨，避免原文重复。两个输入适配器都查应用给原文字段算出的同一批词矩形。预先分词、词形归一化和多词短语索引，本地词典查询完成后更新卡片。NFR-03 从有效命中（鼠标停留门槛满足或手柄按 A）计到结果上屏，并另外记录总交互延迟（推断）。依据见 [mpv 字幕可见性选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)、[DirectWrite 命中](https://learn.microsoft.com/en-us/windows/win32/api/dwrite/nf-dwrite-idwritetextlayout-hittestpoint)。
- HDR 下，①如果 HDR 视频交换链和 SDR XAML 在不同表面由 Windows 合成，白色字幕跟随系统的 SDR 参考白亮度滑块。低设置遇到明亮背景时对比会下降，高设置在暗场会显得刺眼（推断）。建议保留黑描边、阴影或半透明底，按屏幕和多个 SDR 白级验证。②若位图由 mpv 合进 HDR 视频表面，其亮度随 mpv 的渲染映射与 overlay 格式/色彩参数，Windows 不会把这部分当成独立 SDR 表面补偿。需在 `gpu-next` 路径实测。依据见 [Windows Advanced Color 的 SDR 参考白](https://learn.microsoft.com/en-us/windows/win32/direct3darticles/high-dynamic-range)、[mpv `overlay-add` 色彩参数](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)。

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| SUB-01 | 部分 | CLI 可枚举与提取 MKV/MP4，SRT/ASS 外挂可直接解析。映射与样片待验。见 [ffprobe](https://ffmpeg.org/ffprobe.html)、[libse](https://www.nuget.org/packages/libse/5.4.0)。 |
| SUB-02、SUB-03 | 部分 | 双路叠加方案与同一 Cue 时间轴支持即时展示切换、默认只原文及记忆模式。遮挡、未译回退和 HDR 待验（推断）。 |
| SUB-04 | 部分 | 原样模式可用 mpv/libass，学习模式只映射一部分，尚未和参考渲染对照。见 [mpv 选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。 |
| SUB-05、SUB-06 | 部分 | 已给同一来源接口草案。V1 文字轨和后续 OCR/ASR 可共用 Cue 下游。 |
| SUB-07 | 部分 | 当前 Cue ID 管临时展示，换句清除，未译/翻译中状态走同一时间轴。 |
| SUB-08 | 部分 | 从轨的语言、forced 标记和候选轨覆盖率做选择，支持手动覆盖。见 [mpv 轨信息](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)。 |
| SUB-09、TRN-04 | 部分 | 全轨索引支撑高亮、自动滚动、按起点跳转，以及按稳定 ID 带上下文分批、拆批与归并。 |
| DIC-01、DIC-04、INP-03 | 部分 | 原文词范围映射到本地词条或覆盖词的短语，鼠标与手柄共用命中。复杂 ASS 的原样渲染词命中未覆盖。 |
| NFR-03 | 部分 | 已给缓存和端到端计时方法，100ms 未测。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| FFmpeg CLI / 共享库 | 默认 LGPL-2.1-or-later，具体构建随开关和依赖变化。Gyan 现成包的条款按所选资产核对。 | 选锁定构建并履行其许可证义务。精简构建和最终包由 T12 复核。 | [FFmpeg 许可](https://ffmpeg.org/legal.html)、[Gyan 构建](https://github.com/GyanD/codexffmpeg) |
| FFmpeg.AutoGen 8.1.0 | MIT。原生库另适用具体构建许可。 | 保留声明，可随包分发绑定。 | [上游](https://github.com/Ruslan-B/FFmpeg.AutoGen)、[NuGet](https://www.nuget.org/packages/FFmpeg.AutoGen/8.1.0) |
| StefH/Matroska、libse 5.4.0、原版 SubtitlesParser | MIT。 | 保留许可证及版权声明，可分发。 | [Matroska LICENSE](https://github.com/StefH/Matroska/blob/main/LICENSE)、[libse License](https://github.com/SubtitleEdit/subtitleedit/tree/main/src/libse#license)、[原版 LICENSE](https://github.com/AlexPoint/SubtitlesParser) |
| SubtitlesParserV2 | LGPL-3.0。 | 审核与整包条款兼容后才采用。 | [V2 许可](https://github.com/kitsumed/SubtitlesParserV2#licenses--acknowledgements) |
| libass、WinUI/DirectWrite | libass ISC。WinUI 跟随 Windows App SDK，DirectWrite 是系统 API。 | libass 按依赖及其声明分发。系统 API 由 Windows 提供。 | [libass COPYING](https://github.com/libass/libass/blob/master/COPYING)、[Windows App SDK LICENSE](https://github.com/microsoft/WindowsAppSDK/blob/main/LICENSE) |

## 待用户决定

1. ASS 默认优先完整样式或随时查词。推荐保留两种模式，普通轨默认学习模式，并明确标记 ASS 原样模式的查词限制。
2. 确定嵌入方式后选叠加实现。若选②，建议用局部位图验证交互与 HDR，再考虑透明窗口。是否接受这一实现的无障碍与控件代价取决于原型表现。

## 未核实

- 本轮只做静态调研。FFmpeg 两种集成、纯 C# 与 `libse` 容器读取都没有提取计时。后续用相同本地 MKV/MP4 测首条、整轨耗时、分发增量、峰值内存，覆盖 FFmpeg/应用流索引错配、时间轴起点、外挂和 forced 误标。官方 DLL 的导出表可用 `dumpbin /exports` 或 `llvm-readobj --coff-exports` 对所选资产核验。
- 两条嵌入路径的 HDR、DPI、输入坐标、卡片和字幕刷新未运行。后续用同片同帧比对，覆盖窗口大小变化、全屏和高亮 HDR 画面。用 SRT 短长句、ASS 重叠/样式与带字体样片核对边界，并分别计布局时间、停留门槛、命中到上屏时间。

## 来源

- [mpv v0.42.0 选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)、[命令/属性](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)、[Windows 构建](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh)（访问 2026-11-27）。
- [FFmpeg 文档](https://ffmpeg.org/ffmpeg.html)、[ffprobe](https://ffmpeg.org/ffprobe.html)、[Windows 发布资产](https://github.com/GyanD/codexffmpeg/releases/tag/9.1)、[Matroska 字幕结构](https://www.matroska.org/technical/subtitles.html)、[libse 5.4.0](https://www.nuget.org/packages/libse/5.4.0)（访问 2026-11-27）。
- [WinUI 文本控件](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/text-block)、[DirectWrite 命中](https://learn.microsoft.com/en-us/windows/win32/api/dwrite/nf-dwrite-idwritetextlayout-hittestpoint)、[Windows Advanced Color](https://learn.microsoft.com/en-us/windows/win32/direct3darticles/high-dynamic-range)（访问 2026-11-27）。
