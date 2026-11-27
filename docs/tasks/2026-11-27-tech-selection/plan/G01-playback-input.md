# G01 播放与输入调研执行计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度，完成一步即勾选；每个任务做完只填写其“结果”行。用户显式启用 `pi-plan-execution` 后，主计划“执行授权”节的操作视为已授权，从 T01 连续做到 T04，不中途询问。

**目标：** 写出 T01～T04 四份调研结论文件：直通、字幕叠加、手柄、安卓路线。

**架构：** 只做调研，不写产品代码。已定 C# + WinUI 3 + libmpv v0.42.0；视频嵌入方式待实测（①render API + 自建交换链，XAML 可叠加，用旧渲染器 `vo_gpu`；②`wid` 嵌入，用 `gpu-next`，XAML 难以叠加）。依赖嵌入方式的结论分 ①、② 两种写。

**技术栈：** .NET 10、Windows App SDK 1.8、libmpv v0.42.0。

**规格：** `E:\watch\docs\requirements.md`（需求 ID 见各任务）；`E:\watch\docs\product-design\product-design-player.md`；主计划“规格依据”：`E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md` 的“## 规格依据”。

**计划形式：** 执行计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`

**计划组编号：** G01

**所含任务编号：** T01、T02、T03、T04

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G01-playback-input.md`

**创建时间：** 2026-11-27 12:50（UTC+8）

**计划状态：** 待审核

## 全局约束

- 公共约束：遵守主计划的“## 全局约束”和“## 执行授权”。要点如下：
  - 中文写作，每份文件不超过 20480 字节；关键事实附出处，推理标“（推断）”；只给推荐，不替用户决定。
  - 不调用需要 Key 的接口；不运行、不修改 `E:\watch\tmp\spike-player\`。
  - 规格文件按原项目绝对路径读取。
- 结论文件格式和统一检查命令：见主计划“### 共享接口”。必须依次包含这些标题：`# T0x …`、`用途：`、`更新：`、`## 结论`、`## 选项与取舍`、`## 需求对照`、`## 许可证与条款`、`## 待用户决定`、`## 未核实`、`## 来源`。
- 本组允许写入：`docs/tasks/2026-11-27-tech-selection/research/T01-passthrough.md`、`T02-subtitle-overlay.md`、`T03-gamepad-input.md`、`T04-android-path.md`（同一目录）；`E:\watch\tmp\research\G01\`；本文件的复选框、“结果”行和“计划状态”。
- 首选资料：mpv 手册 https://mpv.io/manual/master/ 、mpv 源码与发布页 https://github.com/mpv-player/mpv （以 tag `v0.42.0` 为准）、Microsoft Learn。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 直通与下混结论 | 无 | `research/T01-passthrough.md` |
| T02 | 字幕读取、渲染与查词叠加结论 | 无 | `research/T02-subtitle-overlay.md` |
| T03 | 手柄接口与输入抽象结论 | 无 | `research/T03-gamepad-input.md` |
| T04 | 安卓扩展路线结论 | 无 | `research/T04-android-path.md` |

## T01：多声道直通与下混

**目标与验收：** 给出 Windows 下 libmpv 实现 PLY-03、PLY-04、PLY-08 的推荐配置，以及运行中切换直通的方法。文件通过统一检查，`links` ≥ 5。

**依赖与已知事实：** 用户没有功放，因此本任务只做文档和源码调研；PLY-03 在结论里记为“需功放实测”。

**阅读入口：** `E:\watch\docs\requirements.md` 的 PLY-03、PLY-04、PLY-08；mpv 手册的 `--audio-spdif`、`--ao=wasapi`、`--audio-exclusive`、`--audio-channels` 条目；mpv 源码 `audio/out/ao_wasapi*.c`、`audio/filter/af_spdif` 或 `ad_spdif.c`。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T01-passthrough.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G01\`
- 禁止写入：见本文件“全局约束”

**Interfaces：** 不适用。

**失败与回滚：** 只写本地文档；检查不通过就修改文件后重跑检查。

**结果：** 成果 SHA `92df6ff`。
**验证：** PowerShell 7 统一检查通过，`size=12077 missing=[] links=48 secret=False`（要求 ≥ 5）。日志 `E:\watch\tmp\research\G01\T01-check.log`。
**未验证／偏差：** 无功放，未实测五种直通格式及对象音频。仍需验证运行时切换、7.1 耳机下混和官方 Windows 二进制的具体 TrueHD 修补状态。

- [x] **步骤 1：读需求条目**，记下 5 种格式：AC3、E-AC3（含全景声）、DTS、DTS-HD MA（含 DTS:X）、TrueHD（含全景声）。
- [x] **步骤 2：逐题调研并记下出处**
  - Q1：每种格式对应的 `audio-spdif` 取值，以及是否必须开 `audio-exclusive=yes`（尤其 TrueHD 和 DTS-HD MA）。
  - Q2：全景声和 DTS:X 是否随 TrueHD、E-AC3、DTS-HD 码流原样直通，需不需要额外设置。
  - Q3：运行中改 `audio-spdif` 是否立即生效（PLY-08 要求不重启软件），是否需要 `ao-reload` 之类的命令，切换时会不会丢进度。
  - Q4：关闭直通或没有外接设备时的下混设置（如 `audio-channels`），7.1 用耳机播放是否会出错（PLY-04）。
  - Q5：v0.42.0 及近期版本中直通的已知问题，例如 TrueHD 卡顿、Plex 魔改版补丁是否已并入上游。
  - Q6：以后拿到功放时的实测步骤，以及每种格式的样片要求。
- [x] **步骤 3：按共享接口格式写 `T01-passthrough.md`**。“结论”给出推荐配置（选项名=值）和运行中切换的做法；“需求对照”覆盖 PLY-03、PLY-04、PLY-08；Q6 写进“未核实”。
- [x] **步骤 4：运行统一检查命令**（`$f` 设为本文件路径），判据：`size` < 20480，`missing=[]`，`links` ≥ 5，`secret=False`。
- [x] **步骤 5：勾选步骤，继续 T02。** 并行执行时不单独提交。

## T02：字幕读取、渲染与查词叠加

**目标与验收：** 推荐以下几件事的做法：怎样拿到整条字幕轨（预翻译和字幕列表都需要），怎样显示原文和译文、并能按单词命中，ASS 样式（SUB-04）怎样取舍，OCR 以后从哪里接入（SUB-05）。嵌入方式 ①、② 分别给出方案。文件通过统一检查，`links` ≥ 6。

**依赖与已知事实：** 查词要求鼠标或手柄光标指到单词就能命中（DIC-01、INP-03），100ms 内出结果（NFR-03）。
- 方式①下，XAML 可以直接叠在视频上；
- 方式②下，XAML 叠加困难。Plex HTPC 的做法是把界面截成图片，交给 mpv 的 overlay 去画。

**阅读入口：** `E:\watch\docs\requirements.md` 的 SUB-01～SUB-09、DIC-01、DIC-04、TRN-04、NFR-03；`E:\watch\docs\product-design\product-design-player.md` 中关于字幕显示、单句译文、查词卡片和字幕列表的小节（按标题查找）；mpv 手册的 `sub-text`、`sub-start`、`sub-end`、`secondary-sid`、`sub-visibility`、`track-list`、`overlay-add`、`osd-overlay` 条目。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T02-subtitle-overlay.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G01\`

**Interfaces：** 不适用。

**失败与回滚：** 同 T01。

**结果：** 成果 SHA `92df6ff`。
**验证：** PowerShell 7 统一检查通过，`size=19554 missing=[] links=69 secret=False`（要求 ≥ 6）。日志 `E:\watch\tmp\research\G01\T02-check.log`。
**未验证／偏差：** 未检查官方 DLL 的实际 PE 导出表，未实测整轨提取、轨道匹配、字幕与查词叠加、HDR 合成或 100ms 延迟。

- [x] **步骤 1：读阅读入口中的需求和设计小节。**
- [x] **步骤 2：逐题调研**
  - Q1：怎样一次取出 mkv/mp4 内嵌的整条文字字幕轨（SRT、ASS、mov_text）。比较以下做法：随包附带 ffmpeg 命令行、FFmpeg.AutoGen 之类的 .NET 绑定、纯 C# 的 Matroska 解析库。每种写清许可证、体积和速度。注意：libmpv-2.dll 静态链接了 FFmpeg，但没有导出 FFmpeg 的接口（推断，需核实）。
  - Q2：C# 解析 SRT、ASS 的库，并写出许可证（例如 SubtitlesParser、libse/Subtitle Edit 等，自行核实）。
  - Q3：我们自己用 XAML 画字幕时，WinUI 3 怎样做到按单词命中。比较以下做法：`TextBlock` 配 `TextPointer.GetCharacterRect`，每个单词一个元素，或 `RichTextBlock`。写清各自的命中精度和性能。
  - Q4：ASS 样式怎么处理（SUB-04 是“应当”）。比较：交给 mpv/libass 渲染（单词无法命中）、自己映射一部分样式（位置、颜色、字号）、按字幕轨类型切换。给出推荐。
  - Q5：方式②（`wid`）下字幕和查词卡片的可行做法，例如 mpv overlay 位图、透明的置顶子窗口，并写出代价。
  - Q6：字幕来源接口怎样设计，才能让 OCR 和语音识别以后只新增一种来源（SUB-05、SUB-06）。给出接口草案：类型名、方法签名、返回的条目结构 `Cue(Id, Start, End, Text)`。
  - Q7：HDR 模式下，XAML 叠加的白字亮度跟随 Windows 的“SDR 内容亮度”设置，这一点对字幕可读性有什么影响。
- [x] **步骤 3：按共享接口格式写 `T02-subtitle-overlay.md`**。Q6 的接口草案写进“结论”；“需求对照”覆盖 SUB-01～SUB-09、DIC-01、NFR-03。
- [x] **步骤 4：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 6，`secret=False`。
- [x] **步骤 5：勾选步骤，继续 T03。**

## T03：手柄接口与输入抽象

**目标与验收：** 推荐 WinUI 3 非打包应用读取 Xbox 协议手柄的接口，以及“指向、确认”这类统一操作的抽象（NFR-01）。文件通过统一检查，`links` ≥ 4。

**依赖与已知事实：** 试验程序同时读取了 `Windows.Gaming.Input.Gamepad` 和 XInput（`xinput1_4.dll`），实测结果由主对话补充，本任务不依赖它。按键表见 `E:\watch\docs\product-design\product-design-player.md` 第 6 节。

**阅读入口：** `E:\watch\docs\requirements.md` 的 INP-01～INP-05、NFR-01；上述按键表。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T03-gamepad-input.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G01\`

**Interfaces：** 不适用。

**失败与回滚：** 同 T01。

**结果：** 成果 SHA `e962b93`，已补齐正文可点击出处及本机规格路径。
**验证：** PowerShell 7 统一检查通过，`size=14015 missing=[] links=18 secret=False`（要求 ≥ 4）。日志 `E:\watch\tmp\research\G01\T03-check-r1.log`。
**未验证／偏差：** 未实测非打包 WinUI 3 的前后台、热插拔、按键路由、`wid` 焦点或手柄兼容性。设备读数与默认光标参数待调。

- [x] **步骤 1：读需求和按键表。**
- [x] **步骤 2：逐题调研**
  - Q1：Windows.Gaming.Input、XInput、SDL3（C# 绑定）三种接口，在 WinUI 3 非打包应用里分别有什么限制：窗口没有焦点时能否读取、热插拔、扳机和摇杆精度、非 Xbox 手柄兼容性。
  - Q2：窗口获得焦点时，WinUI 3 会不会把手柄按键自动转成 XAML 焦点导航（例如 `XYFocusKeyboardNavigation`、手柄 A 键触发按钮）。这会不会和我们自己的按键映射冲突，怎样关闭。
  - Q3：虚拟光标的实现要点：摇杆死区、加速曲线、光标靠近单词时吸附（产品设计已定）、速度可调（INP-03）。
  - Q4：输入抽象草案：动作枚举（如 `Point`、`Confirm`、`Back`、`TogglePlay`、`ShowLineTranslation`），键盘、鼠标、手柄怎样映射到这些动作，手柄映射怎样做成可自定义（INP-05）。
- [x] **步骤 3：按共享接口格式写 `T03-gamepad-input.md`**。“需求对照”覆盖 INP-01～INP-05、NFR-01。
- [x] **步骤 4：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 4，`secret=False`。
- [x] **步骤 5：勾选步骤，继续 T04。**

## T04：安卓扩展路线

**目标与验收：** 评估以后做安卓平板和手机时，怎样复用 .NET 核心库、用什么播放内核和界面框架，以及现在的结构要预留什么。文件通过统一检查，`links` ≥ 4。

**依赖与已知事实：** 安卓是后续版本（requirements 第 3 节），V1 只预留结构（NFR-01、NFR-07）。

**阅读入口：** `E:\watch\docs\requirements.md` 第 3 节、NFR-01、NFR-07、S3。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T04-android-path.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G01\`

**Interfaces：** 不适用。

**失败与回滚：** 同 T01。

**结果：** 成果 SHA `e962b93`，已补齐正文可点击出处。
**验证：** PowerShell 7 统一检查通过，`size=18531 missing=[] links=38 secret=False`（要求 ≥ 4）。日志 `E:\watch\tmp\research\G01\T04-check-r1.log`。
**未验证／偏差：** 未做 Android 构建或真机试验。社区 `.so` 的具体版本与条款、Surface 生命周期、HDR、ASS、触点和远程来源待验证。

- [x] **步骤 1：读阅读入口。**
- [x] **步骤 2：逐题调研**
  - Q1：libmpv 在安卓上的现成构建与绑定（例如 mpv-android 项目），以及 .NET for Android 调用 libmpv 的可行性和已有先例。
  - Q2：安卓界面的候选：.NET for Android 原生视图、.NET MAUI、Avalonia。写清各自叠加视频、HDR 和触屏的能力。
  - Q3：为了以后复用，现在的核心库要满足哪些约束：目标框架（如 `net10.0`，不依赖 Windows）、不引用 WinUI、平台相关能力（密钥存储、文件访问、手柄）都通过接口注入。
- [x] **步骤 3：按共享接口格式写 `T04-android-path.md`**。
- [x] **步骤 4：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 4，`secret=False`。
- [x] **步骤 5：勾选步骤。整组完成后，按主计划“### 并行执行”的约定一次提交 4 份文件（只显式暂存这 4 个路径），再把短 SHA 和验证结论写进 T01～T04 的“结果”行，送审。**
