# A2b 查词实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 在两台安卓设备上点字幕里的单词就能查释义：词典随安装包离线可用，横屏弹卡片、竖屏从底部升起，两句之间也能查；横屏有字幕列表面板；自动选对英语主音轨；ASS 原样模式再试一次并定下结论。

**架构：** 查词规则和卡片内容复用 Presentation 的 `PlayerLookup`、`LookupCardBuilder`，共享代码只补“词典稍后就绪”“当前参考句”和触摸用的最近单词判定。词典压缩后随包，`PackedLexiconInstaller`（Infrastructure）负责解压、校验和替换，`AndroidLexicon` 在后台启动它。单词的绘制、命中、卡片和面板都在 `App.Android/Player`，由 `PlayerActivity` 接线。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1（`E:\tools\cinegloss-android`）；`Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1；`Microsoft.Data.Sqlite`（已引用）。只有 T07 的试验通过时才新增依赖：`io.github.peerless2012:ass-media`、`ass-kt` 0.6.0-rc01（MIT），`Xamarin.AndroidX.Media3.Ui`、`Media3.Effect` 1.11.1，`Xamarin.Kotlin.StdLib` 2.4.0.1。

**规格：**

- [roadmap-android.md](../../../roadmap/roadmap-android.md) 第 1 节“A2 字幕与查词”的 A2b 表。
- [product-design-android-player.md](../../../product-design/product-design-android-player.md)：UX-AND-13、UX-AND-15～UX-AND-17、UX-AND-21、UX-AND-30～UX-AND-33、UX-AND-36、UX-AND-49；原型 [android.html](../../../product-design/prototypes/android.html) 的“播放”和“设置 → 查词”。
- [product-design-player.md](../../../product-design/product-design-player.md) UX-DIC-04～UX-DIC-07、UX-DIC-09；[product-design-settings.md](../../../product-design/product-design-settings.md) 的“查词”组。
- [requirements-android.md](../../../requirements/requirements-android.md) AND-02、AND-04、SUB-04；[requirements.md](../../../requirements/requirements.md) DIC-01～DIC-05、NFR-03。
- [architecture-android.md](../../../architecture/architecture-android.md) 第 4.3、7 节，[architecture-android-subtitles.md](../../../architecture/architecture-android-subtitles.md)，[architecture-lexicon.md](../../../architecture/architecture-lexicon.md)。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。推荐执行者推理强度 `high`。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a2b`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a2b/lookup`；基线：`a6060a1`

**合并方式：** 检查后合并。必查项：点词准确度和释义卡手感（T08 步骤 6 的第 1、2 项），不通过就要返工。合并方法：squash。

**本计划：** `E:\watch\docs\tasks\2026-12-23-a2b-lookup\plan\plan.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-23 22:20（UTC+08:00）

**计划状态：** 已完成（2026-12-24，`9be5393`）

## 开始前用户要做的事

1. 保留 `E:\watch\tmp\worktrees\android-a1a`、`media-server`、`android-a0-probe`：测试服务器、样片和 ASS 参考图在里面。不要对它们运行 `git worktree remove`，`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接，这条命令会顺着链接删掉片源。
2. 两台设备用 USB 接到电脑，亮屏、解锁、插电。E 盘至少留 6 GB。
3. T08 步骤 6 在场约 10 分钟。K70 的锁屏密码和失效的服务器登录都由用户自己输入，执行者不接触密码。

## 规格依据

### A. 规划时核实的事实（2026-12-23）

**音轨**

- `DefaultAudioTrack.Choose` 按传入顺序取第一条英语音轨。安卓传入的是 Media3 的 `Tracks.Groups`，它按渲染器分组，不是文件顺序，所以《疯狂的麦克斯》选中了第 3 条英语 AC-3，而不是第 2 条英语 TrueHD 7.1（第 1 条是标了默认的俄语 AC-3）。
- Media3 1.11.1 的 `Format.Id`：MKV 是轨道编号（`"2"`），MP4 是 `tkhd` 编号，TS 是 `"节目号/轨道号"`（`"1/256"`），合并多个来源时前面加 `"序号:"`。HLS 等来源的编号可能不是数字。
- `Media3Tracks` 给出的 ID 是 `"组序号:轨序号"`，`SelectAudio` 按它反查，所以只能改列表顺序，不能改 ID。

**词典**

- `E:\watch\tmp\deps\dict\dict.db` 为 52,629,504 字节，`gzip -9` 后约 21.8 MB。`Build-Dict.ps1` 用输入文件的哈希判断能否复用，它自己也算输入：改动这个脚本、`Core/Lexicon/`、`CueText.cs` 或 `DictBuilder` 都会触发重新生成。
- `SqliteLexiconStore.TryOpen(path, log)` 打开、检查版本并预热 50 个词，失败返回 `null`。`StoreLexicon(store)` 实现 `ILexicon`。连接不能并发使用，打开完成后只在主线程用。
- 打包工具会特殊处理 `.gz` 资源，所以资源扩展名用 `.bin`。

**共享查词代码**（`source/CineGloss.Presentation/Player/Lookup/`）

- `PlayerLookup.OpenAt(WordRef(CueIndex, WordIndex))` 立即开卡；`Card.Span` 是命中的单词范围；`ForLine(line).Marks` 是每个单词的考试标记；`CloseCard()` 只在自己暂停过时恢复播放；换词时不恢复。`WordIndex` 只数 `TextSegmentKind.Word` 的片段。
- 单词分析按句子序号缓存，只在 `OnLinesChanged` 收到新的 `trackId` 时清空。
- `PlayerViewModel` 已接好：字幕变化时调用 `OnLinesChanged`、没有词典时提示一次、`Back(false)` 依次关闭卡片和面板、`IsSidePanelOpen`、`OpenSidePanel()`、`ToggleSidePanel()`。`PlayerSubtitles` 先更新 `CurrentListIndex`，再更新 `CurrentLines`。
- `WordHitAreas`（`source/CineGloss.Core/Input/`）是给鼠标用的，行尾只放宽 8，上下不放宽。

**安卓界面**

- 触摸由 `GestureLayer` 统一接收，字幕叠层在它下面。它在按下时忽略左右 20 dp、上下 48 dp 以内的触摸；手机横屏字幕离底边 22 dp，正好落在忽略区。
- `PausePolicy.Stop()` 会让引擎拒绝播放，直到 `RequestPlayback()`。
- K70 是 411 × 914 dp，平板 5 是 711 × 1138 dp（比原型的 800 × 1280 小）。平板横屏打开面板后，控制栏内宽约 670 dp：左组约 300、中组 156、右组约 100，放得下，但中组不能再居中。
- 图标 `ic_book`、`ic_list`、`ic_x` 已有。

**libass-android 0.6.0-rc01**（仍是最新版；读源码得到，未上机验证）

- 平板 9 张截图没有字幕，有两个可能原因：
  1. 引擎用 `setVideoSurface(Surface)`，Media3 会把画面尺寸报成 -1 × -1，`AssHandler.updateTrack` 在 OVERLAY 模式下拿它设排版尺寸。用 `setVideoSurfaceHolder` 时尺寸是真实的。
  2. `AssHandler.videoTime` 每变化 3 次才通知重画 1 次。暂停时跳转只变化一次，多半不重画；A0 正是暂停后跳转再截图。
- K70 的 SIGABRT：`JNIEnv.FindClass` 返回全局引用，桥接代码却用 `DeleteLocalRef` 释放它。
- 可以从 Java 直接组装：`new AssHandler(type, new AssHandlerConfig())`、`new AssSubtitleParserFactory(handler)`、`AssPlayerKt.withAssMkvSupport(extractors, parserFactory, handler)`、`AssPlayerKt.withAssSupport(renderers, handler)`、`AssPlayerKt.withAssSupport(subtitleView, handler)`、`handler.init(player)`、`handler.getVideoTimeCallback()`（参数是媒体位置，单位微秒）、`handler.release()`。
- 只处理 MKV 内封轨。两种方式都要先在播放器里选中 ASS 字幕轨。

**测试服务器和片源**

- 在 `E:\watch\tmp\worktrees\android-a1a` 目录下运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin`、`-Target Emby` 或 `-Target StopJellyfin`。两台轮流占用 `localhost:8096`；切到 Jellyfin 时会停掉 Emby。A2a 直接启动 `EmbyServer.exe` 没有成功，要用这个脚本。
- Jellyfin 电影库指向 `E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\`，已有 `Loopcue`、`Offsetcue`、`Offsetmp`、`Withindex`、`Extsub`、`Zhonly` 等样片和《疯狂的麦克斯》；剧集库和 Emby 的“A1 Shows”有《权力的游戏》S07E04。放进新文件后触发扫描：Jellyfin 停止时新建 `jellyfin-wizard\config\ScheduledTasks\7738148f-fcd0-7979-c7ce-b148e06b3aed.js`，内容 `[{"Type":"StartupTrigger"}]`，启动后日志出现“扫描媒体库 Completed”再删除它。
- 自检包已有启动参数 `cg_play`（按片名子串）、`cg_episode`、`cg_audio`、`cg_subcache=off`、`cg_player=nav`；日志标签 `CGSELFTEST`、`CGLOG`。

### B. 本计划的细化决定

- **音轨顺序**：音频轨按 `Format.Id` 末尾的数字排序；任何一条音频轨没有数字时，全部保持原顺序。自动选择和音轨菜单都用排好的顺序。用户手动选过的不受影响。
- **词典安装**：安装后的文件名带内容哈希前 8 位，例如 `dict-1a2b3c4d.db`；文件在且长度正确就算已安装，因为它只会由校验通过的临时文件改名得到。先删旧版本和残留的临时文件，再检查空间（需要解压后大小加 16 MB）。失败时本次不再重试，下次启动重来。
- **词典没就绪时点词**：正在解压时提示“词典正在准备”；空间不足时提示“存储空间不足，查词不可用”；其他失败提示“词典解压失败，查词不可用”。准备期间不主动弹提示。就绪后当前字幕立即出现下划线。
- **点词和手势**：单词在抬手时生效，条件是手指移动不超过 14 dp、按住不到长按时间；超过就按原来的手势处理，所以从单词上开始滑动、长按 2 倍速仍可用。命中单词时取消待定的单击，不等双击，也不唤出控制栏。落在上下 48 dp、左右 20 dp 忽略区里的单词也能点，但那里只认点词，不认其他手势。
- **横屏卡片位置**：卡片底边在整块字幕顶边上方 10 dp，不是单词上方，否则两行字幕会被盖住第一行。水平以单词为中心，离画面边缘至少 12 dp；最大高度到画面顶边下方 12 dp。平板竖屏同手机竖屏，用底部卡片。
- **竖屏卡片高度**：不超过屏幕的 56%，同时要给当前句留出完整位置，取较小的一个，最低 200 dp；内容在卡片里滚动。当前句会被挡住时，列表先把它滚到最上面；关闭后恢复到平时的位置。
- **卡片打开期间**：控制栏保持打开卡片时的样子，不自动隐藏。卡片外的触摸不传给手势和列表：抬手处是单词就换词，否则关闭。返回手势先关卡片，再关面板，最后退出播放页。
- **下划线画在哪里**：横屏字幕、竖屏画面字幕、竖屏列表的当前句。列表其他句和横屏面板不画，也不能点词。
- **面板**：打开时隐藏控制栏；播放页转到竖屏时关闭面板。手机上单击画面空白处关闭面板，不切换控制栏；平板上照常切换控制栏。面板滑入 200 ms，画面一次缩到位。原文 15、译文 14，不随字号设置变化。
- **控制栏放不下时**：中间一组不再强制居中，移到刚好不和左边重叠的位置。
- **ASS 原样模式**：先试 OpenGL，通过就采用，不再试 Canvas；不通过再试 Canvas。两种都不通过就还原全部试验代码。外挂 ASS 不提供原样模式。试验代码在得出结论前不提交。
- **自检参数**：`cg_dict=slow` 删除已安装的词典并放慢重装（约 10 秒）；`cg_player=lookup` 自动点词。两者只在 `CINEGLOSS_SELFTEST` 下编译。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`SelfTest/`、`Lexicon/` 开头的路径，以及 `AppServices.cs`、`MainApplication.cs`，不另注明时都在 `source/CineGloss.App.Android/` 下。
- 共享项目不引用安卓 API，Windows 的行为不变。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），原型与产品设计文档或本计划 B 节不同时以后两者为准。文案逐字照抄。
- 用到 Media3、AndroidX 或 libass-android 的接口时，先查官方文档或源码再写。ExoPlayer 只在主线程访问。
- 日志不写令牌、请求头、完整地址、服务器地址、设备序列号、IP、字幕内容和查过的单词。
- 测试范围照 `AGENTS.md`：命令、日志、截图或测量能判断的检查一律由执行者完成，不列给用户；用户只检查观感、手感、听感和执行者做不了的操作，合并成一次，不超过 10 分钟；已在原型里定稿的样式由执行者对照截图。
- 允许写入：执行目录内的 `source/`、`scripts/android/`、`.github/workflows/ci.yml`、`docs/`、`tmp/`，以及 T07 通过时的 `THIRD-PARTY-NOTICES.md`。仓库外：`E:\watch\tmp\deps\dict\android\`；`E:\watch\tmp\shared\ass-probe\`；`E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\Assprobe Sample (2026)\`；`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据；`E:\tools\cinegloss-android\temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的位置、交接约定里的同步和清理除外）；修改 `D:\迅雷云盘` 和 `D:\CineGloss-test` 里的任何文件；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；删除已有样片和文件夹链接；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android` 和 `./scripts/Build-Dict.ps1`（预期 `dict: cached`）。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个没有加载它的 PowerShell 进程里运行。
  - Windows 测试样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：`E:\watch\tmp\shared\ass-probe\`（ASS 样片和参考图，T07 建立）。测试服务器和样片留在 `android-a1a`、`media-server` 两个已锁定的目录，本计划不搬动。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`。
- 外部操作：见“执行授权”节；未列入的 push、合并、发布、部署等均未授权。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；上机检查集中在 T08，只有 T07 因为结论决定做法而提前上机。每项设备检查失败后修复并只重跑这一项。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、移入本计划文件、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；合并后删除本任务的执行目录；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布（只有 `v*` 标签触发）。
- 允许的操作：
  - 在全局约束列出的位置读写、复制和删除本计划产生的文件；从 `android-a0-probe` 只读复制 ASS 样片和参考图；NuGet、Maven 还原；`Get-Deps.ps1`、`Build-Dict.ps1`。
  - 修改 `source/CineGloss.App.Android/` 下完成对应任务所必需的接线；原清单外的改动补进对应任务的 Files，并在“结果”里用一句话说明原因。
  - 用 `t10-switch.ps1` 启动和停止测试服务器；按规格依据 A 触发 Jellyfin 扫描。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input tap`、`input swipe`、`input keyevent`（含 `KEYCODE_POWER`、`KEYCODE_WAKEUP`、`KEYCODE_HOME`）、`settings put system accelerometer_rotation` 和 `user_rotation`（测完恢复自动旋转）。只用来操作和测量本应用；锁屏密码由用户输入。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 手机横屏字幕落在底部 48 dp 手势忽略区 | 单词照常能点（AND-02） | T04 步骤 3；T08 步骤 3 的 `cg_player=lookup`，字幕离底部的距离为“标准”且控制栏隐藏 |
| 解压中途被结束、空间不足、数据损坏 | 下次启动能恢复；失败时只有查词不可用 | T02 `PackedLexiconInstallerTests`；T08 步骤 2 |
| 两句之间切换字幕轨，新轨里同序号的句子是另一句话 | 查到的是新轨的单词 | T03 `Reference_line_on_new_track_drops_cached_analysis` |
| 平板横屏打开面板后控制栏变窄 | 按钮不重叠 | T06 步骤 3；T08 步骤 4 的尺寸测量 |
| 暂停时跳句，libass 不重画 | 显示目标句的字幕，不留上一句 | T07 步骤 3、步骤 4 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Playback/MediaTrackOrder.cs` | 解析轨道编号，把音频轨排成文件顺序 | T01 |
| `source/CineGloss.Infrastructure/Lexicon/PackedLexiconInstaller.cs` | 解压、校验、替换词典 | T02 |
| `scripts/android/New-DictAsset.ps1` | 由 `dict.db` 生成随包的压缩文件和校验信息 | T02 |
| `Lexicon/AndroidLexicon.cs` | 后台安装并打开词典，报告状态 | T02 |
| `source/CineGloss.Core/Input/WordHitAreas.cs` | 增加触摸用的 `FindNearest` | T03 |
| `source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs` | 词典稍后就绪、当前参考句 | T03 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | 把参考句交给查词；词典提示 | T03 |
| `Ui/Controls/WordTextView.cs` | 可描边的字幕文字，画高亮和下划线，给出单词位置（由 `OutlinedTextView.cs` 改名扩展） | T04 |
| `Player/WordTapResolver.cs` | 从可见的字幕控件里找出点中的单词 | T04 |
| `Player/GestureLayer.cs`、`SubtitleOverlay.cs`、`SubtitleList.cs` | 点词优先于手势；字幕叠层和列表接入单词；`SubtitleList` 由 `PortraitSubtitleList` 改名 | T04、T06 |
| `Player/LookupCardView.cs`、`Player/LookupCardHost.cs` | 卡片内容；卡片位置、外部点击、下划关闭 | T05 |
| `Pages/Settings/LookupSettingsSection.cs` | 查词设置组 | T05 |
| `Player/SubtitlePanel.cs` | 横屏字幕面板 | T06 |
| `Playback/Ass/AssBridge.java`、`Playback/Ass/AssPlayback.cs` | libass 接入，只在 T07 通过时入库 | T07 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 音轨按文件顺序 | 无 | Core/Playback、`Media3Tracks.cs` |
| T02 | 词典随包和后台安装 | 无 | Infrastructure/Lexicon、`Lexicon/`、脚本、CI |
| T03 | 共享查词补充 | 无 | Core/Input、Presentation/Player |
| T04 | 单词绘制和点中 | T02、T03 | `Player/`、`Ui/Controls/`、`PlayerHost.cs` |
| T05 | 释义卡和查词设置 | T04 | `Player/`、`Pages/Settings/`、原型的截图参数 |
| T06 | 横屏字幕面板 | T05 | `Player/` |
| T07 | ASS 原样模式的结论 | T06 | `Playback/`、`TrackMenu.cs`、工程文件 |
| T08 | 集成检查、文档、PR | 全部 | 文档和修复 |

## T01：音轨按文件顺序

**目标与验收：** 自动选音轨和音轨菜单都按文件里的顺序；《疯狂的麦克斯》自动选中英语 TrueHD 7.1（上机在 T08 验证）。

**依赖与已知事实：** 规格依据 A“音轨”。

**阅读入口：** `source/CineGloss.Core/Playback/DefaultAudioTrack.cs`、`MediaTrack.cs`（`SourceId`）；`Playback/Media3Tracks.cs` 的 `Read`、`SelectAudio`。

**Files：**

- Create：`source/CineGloss.Core/Playback/MediaTrackOrder.cs`
- Modify：`Playback/Media3Tracks.cs` 的 `Read`
- Test：`source/tests/CineGloss.Core.Tests/Playback/MediaTrackOrderTests.cs`
- 禁止写入：`DefaultAudioTrack` 的规则；Windows 引擎。

**Interfaces：**

- Produces：`static int? MediaTrackOrder.ParseSourceId(string? formatId)`；`static IReadOnlyList<MediaTrack> MediaTrackOrder.AudioInFileOrder(IReadOnlyList<MediaTrack> tracks)`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** `f6c1da5`。新增 `MediaTrackOrder`，`Media3Tracks.Read` 按音频轨 `Format.Id` 末尾数字稳定排序。`CineGloss.slnx` 构建 0 警告，`Core.Tests` 492/492 通过；安卓双构建 0 警告，正式包 `14868765` 字节。未上机验证《疯狂的麦克斯》（T08）。

### 实施步骤

- [x] **步骤 1：写测试**

```csharp
[Theory]
[InlineData("2", 2)]
[InlineData("1/256", 256)]
[InlineData("0:3", 3)]
[InlineData("audio:eng", null)]
[InlineData(null, null)]
public void Parses_trailing_number(string? id, int? expected) =>
    Assert.Equal(expected, MediaTrackOrder.ParseSourceId(id));

[Fact]
public void Main_track_comes_before_compatibility_track()
{
    // Media3 lists tracks by renderer: AC-3 (1, 3) first, TrueHD (2) last.
    var ordered = MediaTrackOrder.AudioInFileOrder([Audio("0:0", 1, "ru", isDefault: true), Audio("1:0", 3, "en"), Audio("2:0", 2, "en")]);
    Assert.Equal(["0:0", "2:0", "1:0"], ordered.Select(track => track.Id));
    Assert.Equal("2:0", DefaultAudioTrack.Choose(ordered));
}

[Fact]
public void Missing_number_keeps_original_order()
{
    var tracks = new[] { Audio("0:0", 3, "en"), Audio("1:0", null, "en"), Audio("2:0", 1, "en") };
    Assert.Equal(tracks, MediaTrackOrder.AudioInFileOrder(tracks));
}
```

`Audio(id, sourceId, language, isDefault = false)` 是测试里的构造方法。

- [x] **步骤 2：实现**：`ParseSourceId` 取最后一个 `:` 或 `/` 之后的部分，整段是十进制整数才返回。`AudioInFileOrder` 只在音频轨之间稳定排序，非音频轨留在原位置。`Media3Tracks.Read` 给音频轨填 `SourceId`，返回前调用 `AudioInFileOrder`；字幕轨先不填（T07 才需要）。
- [x] **步骤 3：检查并提交**：

```powershell
dotnet build source/CineGloss.slnx -c Release
dotnet test --project source/tests/CineGloss.Core.Tests -c Release --no-build
```

预期 0 警告、全部通过。安卓项目在加载了工具链的进程里构建：

```powershell
dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a2b-release/official
dotnet build source/CineGloss.App.Android -c Release -p:CineGlossSelfTest=true --artifacts-path tmp/a2b-release/selftest
```

预期两种构建都是 0 警告。下文“安卓两种构建”指这两条命令。把正式包的字节数写进本任务“结果”行，T02 用它比较增量。

## T02：词典随包和后台安装

**目标与验收：** 安装包带压缩词典，首次启动在后台解压校验；中途被结束、版本变化、空间不足、数据损坏都按规则处理；CI 能生成同样的安装包；安装包增加不超过 25 MB。

**依赖与已知事实：** 规格依据 A“词典”、B“词典安装”。

**阅读入口：** [architecture-android.md](../../../architecture/architecture-android.md) 第 7 节；`source/CineGloss.Infrastructure/Lexicon/SqliteLexiconStore.cs`；`source/CineGloss.App.Windows/AppServices.cs` 的 `LexiconHandle` 注册；`.github/workflows/ci.yml` 的 `build-test` 里词典的两段缓存。

**Files：**

- Create：`source/CineGloss.Infrastructure/Lexicon/PackedLexiconInstaller.cs`、`Lexicon/AndroidLexicon.cs`、`scripts/android/New-DictAsset.ps1`
- Modify：`CineGloss.App.Android.csproj`（资源和缺失检查）、`AppServices.cs`、`MainApplication.cs`、`.github/workflows/ci.yml` 的 `android` 任务；自检：`Home/MainActivity.cs`（`cg_dict`）
- Test：`source/tests/CineGloss.Infrastructure.Tests/Lexicon/PackedLexiconInstallerTests.cs`

**Interfaces：**

- Produces：

```csharp
public sealed record PackedLexiconInfo(long Bytes, string Sha256)
{
    public static PackedLexiconInfo Parse(string text);          // "52629504 <64 hex>"
    public string FileName { get; }                              // dict-<first 8 hex>.db
}
public enum PackedLexiconResult { AlreadyInstalled, Installed, NotEnoughSpace, Corrupt }
public static class PackedLexiconInstaller
{
    public static Task<PackedLexiconResult> InstallAsync(PackedLexiconInfo info, Func<Stream> openCompressed,
        string directory, Func<long> availableBytes, CancellationToken ct);
}

internal enum LexiconState { Preparing, Ready, Unavailable }
internal sealed class AndroidLexicon
{
    public LexiconState State { get; }
    public ILexicon? Lexicon { get; }
    public string? UnavailableText { get; }
    public event EventHandler? Changed;                          // main thread
    public void Start();
}
```

**失败与回滚：** 修复后重跑本任务检查。CI 上生成词典失败时，在 T08 开 PR 后修复。

**结果：** `8ff7618`。新增 `PackedLexiconInstaller`、`New-DictAsset.ps1`、`AndroidLexicon`（含 `cg_dict=slow` 自检），更新 csproj、DI、启动入口与 CI 缓存。`Infrastructure.Tests` 335 通过/0 失败（`PackedLexiconInstallerTests` 5/5），`New-DictAsset.ps1` 两次运行命中 `cached`；安卓双构建 0 警告，正式包 `35964966` 字节（较 T01 增 `21096201` 字节，`assets/dict/dict.bin` 原样存储）。未上机验证首次解压与慢速中断恢复（T08）。

### 实施步骤

- [x] **步骤 1：写测试**：数据用几 KB 的随机字节在测试里压缩，目录用临时目录。
  - `Installs_then_skips`：第一次 `Installed`，文件内容一致；第二次 `AlreadyInstalled`，且没有调用 `openCompressed`。
  - `Recovers_from_interrupted_install`：目录里先放半截的 `.part`，结果是 `Installed`，目录里只剩最终文件。
  - `New_content_replaces_old_file`：先放 `dict-00000000.db`，安装后它不存在。
  - `Corrupt_data_leaves_nothing`：`Sha256` 对不上时返回 `Corrupt`，目录为空；压缩流截断时同样如此。
  - `Not_enough_space_does_not_write`：可用空间比需要少 1 字节时返回 `NotEnoughSpace`，目录为空。
- [x] **步骤 2：实现安装器**：顺序为检查最终文件 → 删除其他 `dict-*.db` 和 `*.part` → 检查空间 → 边解压边算哈希写入 `.part` → 核对长度和 SHA-256 → 落盘（`Flush(true)`）→ 改名。写入中的 `IOException` 向外抛，由调用方当作失败；任何失败和取消都删除 `.part`。解压出的字节超过 `Bytes` 时立即按 `Corrupt` 处理。
- [x] **步骤 3：生成资源的脚本**：`New-DictAsset.ps1 [-DepsDir]` 读 `<DepsDir>/dict/dict.db`，用 `GZipStream` 的 `SmallestSize` 写到 `<DepsDir>/dict/android/dict.bin`，另写 `dict.info`（一行：长度、空格、小写 SHA-256）。`dict.info` 与当前 `dict.db` 一致且 `dict.bin` 存在时输出 `dict-asset: cached`。先写临时文件再改名。能在 Windows 和 Ubuntu 的 PowerShell 7 上运行。
- [x] **步骤 4：工程和 CI**：两个文件作为 `AndroidAsset`，放在 `Assets\dict\`；`.bin` 加进 `AndroidStoreUncompressedFileExtensions`；缺文件时仿照现有的 `CheckAndroidInterFont` 报错，提示先运行 `Build-Dict.ps1` 和 `New-DictAsset.ps1`。CI 的 `android` 任务在构建前加数据缓存（路径同 `build-test`，键前缀 `deps-data-android-`）、词典缓存（路径 `tmp/deps/dict`，键前缀 `dict-android-`，哈希输入在 `build-test` 的基础上加 `scripts/android/New-DictAsset.ps1`），再依次运行两个脚本。
- [x] **步骤 5：接入应用**：`AndroidLexicon` 注册为单例，`MainApplication.OnCreate` 建好服务后调用 `Start()`。它在后台线程安装到 `<数据目录>/Lexicon/`，用 `SqliteLexiconStore.TryOpen` 打开并预热，再回到主线程发布结果。可用空间用 `StatFs`。失败文案见 B“词典没就绪时点词”。写日志 `lexicon.install result= ms= bytes=`。
- [x] **步骤 6：自检参数**：`cg_dict=slow` 时关闭并删除已装的词典，重新安装，并放慢读取，使全程约 10 秒；开始时写日志 `lexicon.install started=slow`。
- [x] **步骤 7：检查并提交**：运行 `CineGloss.Infrastructure.Tests`（命令同 T01，换项目名）和安卓两种构建。比较正式包与 T01“结果”行里的大小，增加不超过 25 MB；用 `aapt2 dump` 或解压列表确认包内是 `assets/dict/dict.bin`，没有被改名或解压。

## T03：共享查词补充

**目标与验收：** 词典可以在打开影片之后才就绪；竖屏能查两句之间仍然高亮的那一句；触摸能取到同一行最近的单词。Windows 的行为和现有测试不变。

**依赖与已知事实：** 规格依据 A“共享查词代码”。

**阅读入口：** `PlayerLookup.cs`、`PlayerViewModel.cs` 的 `OnSubtitlesChanged`、`PlayerSubtitles.cs` 的 `RefreshCurrentLines` 和 `RebuildListItems`、`WordHitAreas.cs`；[architecture-android-subtitles.md](../../../architecture/architecture-android-subtitles.md) 的“句间点词”。

**Files：**

- Modify：`source/CineGloss.Core/Input/WordHitAreas.cs`、`source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs`、`source/CineGloss.Presentation/Player/PlayerViewModel.cs`
- Test：`WordHitAreasTests.cs`、`PlayerLookupTests.cs`、`PlayerViewModelLookupTests.cs`（均为已有文件）
- 禁止写入：Windows 宿主；`WordHitAreas.Build`、`Find` 的行为。

**Interfaces：**

- Produces：

```csharp
// WordHitAreas: same units as the boxes; tolerance applies to line ends and above/below the line.
public static int? FindNearest(double x, double y, IReadOnlyList<CursorBox> words, double tolerance);

public enum LexiconAvailability { Ready, Preparing, Missing }

// PlayerLookup: new optional last constructor parameter "bool lexiconPending = false".
public LexiconAvailability Availability { get; }
public string? UnavailableText { get; }
public void SetLexicon(ILexicon? value, string? unavailableText = null);
public void OnReferenceLineChanged(SubtitleLine? line, string? trackId = null);

// PlayerViewModel: false by default, so Windows is unchanged.
public bool LookupIncludesReferenceCue { get; set; }
```

**失败与回滚：** 修复后重跑本任务检查。

**结果：** `469138e`。新增 `WordHitAreas.FindNearest`、`PlayerLookup` 词典稍后就绪（`LexiconAvailability`/`SetLexicon`/`UnavailableText`）与参考句支持（`OnReferenceLineChanged`，换轨同时清两边旧句）、`PlayerViewModel.LookupIncludesReferenceCue`。`CineGloss.slnx` 构建 0 警告，`Core.Tests` 501/501、`Presentation.Tests` 521/521 全部通过。

### 实施步骤

- [x] **步骤 1：最近单词的测试和实现**：

```csharp
private static readonly CursorBox[] TwoLines = [new(0, 0, 40, 20), new(60, 0, 100, 20), new(0, 30, 50, 50)];

[Theory]
[InlineData(49, 10, 0)]     // gap split at its midpoint (50)
[InlineData(51, 10, 1)]
[InlineData(112, 10, 1)]    // 12 past the line end still hits
[InlineData(113, 10, null)]
[InlineData(20, -12, 0)]
[InlineData(20, -13, null)]
[InlineData(20, 24, 0)]     // between two lines: the nearer line wins
[InlineData(20, 27, 2)]
public void Touch_takes_nearest_word_on_nearest_line(double x, double y, int? expected) =>
    Assert.Equal(expected, WordHitAreas.FindNearest(x, y, TwoLines, 12));
```

  按 `Build` 同样的规则分行；先取上下距离最小且不超过 `tolerance` 的行，再在行内按间隙中点取单词，行首行尾外放宽 `tolerance`。空列表返回 `null`。

- [x] **步骤 2：参考句和稍后就绪的测试**：
  - `Reference_line_answers_between_cues`：`OnReferenceLineChanged(Line0)`、`OnLinesChanged([])` 后，`OpenAt(new WordRef(0, 1))` 为真；再来一次 `OnLinesChanged([])`，卡片还在；`OnReferenceLineChanged(Line1)` 后卡片关闭。
  - `Reference_line_change_keeps_card_of_visible_cue`：`CurrentLines` 仍有该句时，参考句先变，卡片不关。
  - `Reference_line_on_new_track_drops_cached_analysis`：同一个序号 0，先用 `trackId "a"` 的 `Line0` 查过，再传 `trackId "b"`、文字为 `"The throne"` 的句子，`OpenAt(new WordRef(0, 1))` 的 `Headword` 是 `throne`。
  - `Lexicon_arriving_later_enables_lookup`：`lexiconPending: true` 时 `Availability` 为 `Preparing`、`OpenAt` 返回假；`SetLexicon` 后触发 `MarksChanged`，`OpenAt` 返回真。
  - ViewModel：`Preparing_dictionary_shows_no_toast`；`Reference_cue_reaches_lookup_only_when_enabled`（打开开关后，两句之间能对上一句开卡；默认时不能）。
- [x] **步骤 3：实现**：
  - `PlayerLookup` 找句子统一走一个私有方法：先 `currentLines`，再参考句。判断卡片所属句子是否还在时同样如此。换轨的清理由 `OnLinesChanged` 和 `OnReferenceLineChanged` 共用。
  - `PlayerViewModel` 在 `CurrentListIndex`、`ListItems`、`IsOriginalAssStyle` 变化和开关改变时，把 `ListItems[CurrentListIndex].Line` 交给 `OnReferenceLineChanged`；开关关闭、只显示的中文轨、原样样式或没有当前句时传 `null`。
  - 词典提示只在 `Missing` 时出现，文案用 `UnavailableText`，为空时仍是“没有找到词典文件，查词不可用”。
- [x] **步骤 4：检查并提交**：构建 `CineGloss.slnx`，运行 `CineGloss.Core.Tests` 和 `CineGloss.Presentation.Tests`，全部通过。

## T04：单词绘制和点中

**目标与验收：** 横屏字幕、竖屏画面字幕和竖屏列表当前句的单词带考试下划线，点中后打开查词并高亮；手势、跳句和滚动照旧。卡片界面在 T05，本任务以高亮和暂停为准。

**依赖与已知事实：** T02 的 `AndroidLexicon`，T03 的接口；B“点词和手势”“下划线画在哪里”。

**阅读入口：** `Ui/Controls/OutlinedTextView.cs`、`Player/SubtitleOverlay.cs`、`Player/PortraitSubtitleList.cs`、`Player/GestureLayer.cs`、`Playback/PlayerHost.cs`；`source/CineGloss.Presentation/Player/Touch/PlayerGestureClassifier.cs`（长按时间和移动阈值取自它的选项）；原型 CSS 的 `.w`。

**Files：**

- Create：`Player/WordTapResolver.cs`
- Modify：`Ui/Controls/OutlinedTextView.cs`（`git mv` 为 `WordTextView.cs`，加 `bool Outlined`）、`Player/SubtitleOverlay.cs`、`Player/PortraitSubtitleList.cs`（`git mv` 为 `SubtitleList.cs`，类名 `SubtitleList`）、`Player/GestureLayer.cs`、`Player/PlayerActivity.cs`、`Playback/PlayerHost.cs`、`AppServices.cs`、`Ui/Theme/Palette.cs`、`SelfTest/PlayerScript.cs`
- 禁止写入：`PlayerGestureClassifier` 的规则；列表的跟随滚动规则。

**Interfaces：**

- Consumes：`WordHitAreas.FindNearest`、`PlayerLookup.OpenAt`、`Card`、`ForLine`、`MarksChanged`、`Availability`、`UnavailableText`、`SetLexicon`、`PlayerViewModel.LookupIncludesReferenceCue`。
- Produces：

```csharp
// WordTextView
public void SetLine(SubtitleLine line);                             // word ranges from line.Words
public void SetDecorations(IReadOnlyList<ExamMark>? marks, WordSpan? highlight);
public int? CueIndex { get; }
public IReadOnlyList<CursorBox> WordBoxesInWindow();                // px, in word order

// WordTapResolver
public WordRef? WordAt(float windowX, float windowY);               // tolerance 12 dp
public CursorBox? BoxOf(WordSpan span);                             // px, window coordinates

// PlayerActivity
internal bool OpenWord(WordRef word);
```

**失败与回滚：** 修复后重跑本任务检查。

**结果：** `f16d8b0`。接入 `AndroidLexicon`→`PlayerHost`/`PlayerLookup`，`WordTextView`（高亮底、考研/六级下划线、可选描边）、`WordTapResolver`、`GestureLayer` 点词优先（忽略区内仅认点词）、`SubtitleList` 当前句整行点词、`cg_player=lookup` 自检脚本。额外改动 `Ui/Theme/Dimens.cs` 新增 `DpF` 以支持 2.5 dp 线宽。安卓双构建 0 警告。未上机验证点词命中（T08）。

### 实施步骤

- [x] **步骤 1：接上查词**：`PlayerHost` 用 `AndroidLexicon` 构造 `PlayerLookup`（正在准备时 `lexiconPending: true`）并传给 `PlayerViewModel`；`AndroidLexicon.Changed` 时对当前影片调用 `SetLexicon`；关闭影片时退订。
- [x] **步骤 2：文字控件**：单词的字符范围按片段依次累加，和界面上拼出的整句一致；后面附加的“未翻译，显示原文”不属于任何单词。位置由 `Layout` 的行和字符位置算出，算上 `TranslationY`。绘制顺序：高亮底（白 24%，圆角 7，向外扩 4）→ 下划线（考研 `#FF9F43`、六级 `#4FB3FF`，粗 2.5，在基线下方 6）→ 原有的描边和文字；列表里不描边。单词跨行时每行各画一段。高亮取 `Card?.Span`，短语和连字符词整段高亮。
- [x] **步骤 3：点词**：`WordTapResolver` 汇总当前可见的 `WordTextView`。`GestureLayer` 按下时先查单词，再判断忽略区；忽略区里没点中单词时仍返回 `false`。抬手满足 B 节条件时先 `Cancel()` 分类器再开词。竖屏列表当前行整行接收触摸，命中单词就开词，`RecyclerView` 开始滚动时取消；其他行照旧跳句。`OpenWord` 在词典没就绪时给出 B 节的提示并算作已处理。
- [x] **步骤 4：刷新**：`Card`、`MarksChanged`、字幕和设置变化时更新高亮和下划线，不重建字幕控件。`LookupIncludesReferenceCue` 在竖屏为真，横屏为假。
- [x] **步骤 5：自检脚本**：`cg_player=lookup` 在字幕就绪后暂停，隐藏控制栏，从第一句开始取 20 个词典收录的单词，跨多句。水平位置在单词宽度的 10%、50%、90% 之间轮换，竖直取行中线，句子的第一行另外轮换到文字上方 10 dp。用 `DispatchTouchEvent` 发送按下和抬起，等卡片出现后核对 `Card.Span` 包含目标单词，再关闭。每次写日志 `lookup.tap index= hit=`，结束写 `lookup.taps hit= total=`。竖屏时前 10 个点列表当前句，后 10 个先跳到两句之间再点。
- [x] **步骤 6：检查并提交**：安卓两种构建都是 0 警告。

## T05：释义卡和查词设置

**目标与验收：** 卡片内容、位置、关闭和恢复播放符合 UX-AND-32、UX-AND-33、UX-AND-36 和 B 节；设置里有“查词”组，改动即时生效。

**依赖与已知事实：** T04 的 `OpenWord`、`BoxOf`；`LookupCard` 的字段见 `source/CineGloss.Presentation/Player/Lookup/LookupCard.cs`。

**阅读入口：** `source/CineGloss.App.Windows/Controls/LookupCardView.xaml` 和 `.xaml.cs`（内容顺序和标签文字）；UX-DIC-04、UX-DIC-05；原型的 `.wcard`、`cardHtml`、`drawOver`；`Player/TrackMenu.cs` 的底部样式；`Pages/Settings/SettingsPage.cs`、`SubtitleSettingsSection.cs`。

**Files：**

- Create：`Player/LookupCardView.cs`、`Player/LookupCardHost.cs`、`Pages/Settings/LookupSettingsSection.cs`
- Modify：`Player/PlayerActivity.cs`、`Player/SubtitleList.cs`（卡片打开时把当前句滚到顶部）、`Pages/Settings/SettingsPage.cs`、`Ui/Theme/Palette.cs`；`docs/product-design/prototypes/android.html` 和 `scripts/android/Export-PrototypeShots.ps1`（只加截图参数）

**Interfaces：**

- Consumes：`WordTapResolver.WordAt`、`BoxOf`；`PlayerLookup.Card`、`CloseCard`、`NotifyManualPlayToggle`；`PlayerViewModel.Back`。
- Produces：`LookupCardHost`（覆盖 `root` 的透明层）：`Show(LookupCard card, bool landscape)`、`Hide()`、`bool IsOpen`。T06 依赖它盖在面板之上。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** `ff4a4d7`。新增 `LookupCardView`（UX-DIC-04 顺序）、`LookupCardHost`（横屏锚字幕顶边上方 10 dp、竖屏底部 sheet + 拖至 1/4 或快划关闭 + 外部点击换词/关）、`LookupSettingsSection`（查词组 3 开关）；`android.html` 支持 `#shot&word=` 并导出 6 张参考图。额外改动 `Ui/Theme/Palette.cs` 补卡片色值。安卓双构建 0 警告。未上机验证观感与手感（T08）。

### 实施步骤

- [x] **步骤 1：参考图**：原型加一个只在 `shot` 模式生效的参数 `word=<单词>`，绘制后对当前句里的该词调用 `lookup`。脚本加 `phone-card`、`phone-card-land`、`tablet-card`、`tablet-card-land`、`tablet-set-dict`，并把 `phone-set-dict` 保留。只导出这几张，确认图里有卡片。
- [x] **步骤 2：卡片内容**：按 UX-DIC-04 的顺序：单词和音标、词形还原提示、标签、短语框、本句框、最多 3 条释义、单词本身的释义、说明文字。A3 之前本句框固定是灰底的“翻译这一句后生成”（由 `LookupCardBuilder` 给出，界面不另写判断）。尺寸和颜色取原型 `.wcard`、`.tag`、`.ctx`。
- [x] **步骤 3：卡片位置**：横屏宽 340，圆角 18，内边距 14/16；竖屏占满宽度，上圆角 22，背景 `#1A1A20`，顶部有 36 × 4 的把手。位置和高度按 B 节两条规则；换词时原地更新内容和位置，不重放动画。竖屏内容滚到顶后向下拖过卡片高度的四分之一，或快速下划时关闭，否则弹回。
- [x] **步骤 4：打开期间的行为**：按 B“卡片打开期间”。`hideTimer` 在打开时停、关闭后重新计时。`ApplyOrientation` 开头关闭卡片。`OnStop` 调用 `NotifyManualPlayToggle()`，保留卡片；回来后关闭它不会播放，用户点播放键照常经 `PausePolicy.RequestPlayback()` 播放。返回回调的顺序：弹出菜单 → `model.Back(false)` → 只有返回 `ExitPlayer` 才 `CloseAsync()`。
- [x] **步骤 5：耗时日志**：从抬手的 `MotionEvent.EventTime` 到卡片首次绘制，写日志 `lookup.open ms=`，不写单词。
- [x] **步骤 6：设置**：在“字幕”之后加“查词”，图标 `ic_book`，说明“考研和六级标记、自动暂停”。三个开关依次为“标出考研词汇（橙色下划线）”“标出六级词汇（蓝色下划线）”“查词时自动暂停”，读写 `Settings.Lookup` 的 `MarkKaoyan`、`MarkCet6`、`AutoPause`。
- [x] **步骤 7：检查并提交**：安卓两种构建都是 0 警告。

## T06：横屏字幕面板

**目标与验收：** 控制栏右侧有字幕列表按钮；面板打开时画面缩到左边、播放不中断，控制栏放得下；关闭方式符合 UX-AND-17 和 B 节。

**依赖与已知事实：** T04 的 `SubtitleList`，T05 的返回顺序；规格依据 A 的控制栏宽度。

**阅读入口：** UX-AND-13、UX-AND-17、UX-AND-30；原型的 `.panel.side`、`drawOver` 的列表部分和参考图 `phone-panel-land`、`tablet-panel-land`；`Player/LandscapeControls.cs`、`Player/SubtitleStatusView.cs`。

**Files：**

- Create：`Player/SubtitlePanel.cs`
- Modify：`Player/SubtitleList.cs`（加面板样式）、`Player/LandscapeControls.cs`、`Player/PlayerActivity.cs`

**Interfaces：**

- Consumes：`PlayerViewModel.IsSidePanelOpen`、`ToggleSidePanel()`、`Back(false)`。
- Produces：`LandscapeControls.SetPanelOpen(bool open, bool tablet)`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** `35a8c2d`。新增 `SubtitlePanel`（手机 342/平板 380 dp、固定 15/14、无词标记/点词、滑入 200 ms）、`ControlBarRow`（左中右防重叠布局）、`LandscapeControls.SetPanelOpen` 和画面让位接线。安卓双构建 0 警告。未上机验证面板开合与尺寸测量（T08）。

### 实施步骤

- [x] **步骤 1：面板**：离右、上、下边各 10，宽手机 342、平板 380，圆角 20，背景 `Palette.PanelBackground` 加细边框。标题栏是“字幕”（17，粗体）和关闭按钮，A3 之前没有标签页。内容是面板样式的 `SubtitleList`：固定 15/14，当前句只有淡强调色底、不能点词，点其他句跳转，跟随滚动和“回到当前句”同竖屏列表。没有字幕、读取中和失败时显示 `SubtitleStatusView(pill: false)`。
- [x] **步骤 2：画面让位**：面板打开时给 `content` 加右内边距，手机 360、平板 400；字幕、控制栏和手势区随画面一起变窄。不重新打开媒体，不重建 `SurfaceView`。
- [x] **步骤 3：控制栏**：右侧加字幕列表按钮（`ic_list`，无障碍名称“字幕列表”），面板打开时为选中状态。手机打开面板后隐藏显示模式和列表按钮；平板都保留。中间一组默认居中，会和左组重叠时右移到间隔 6 dp。
- [x] **步骤 4：打开和关闭**：照 B“面板”。监听 `IsSidePanelOpen`，所有入口都走 ViewModel。打开中的影片（`opening`）按钮不可用。
- [x] **步骤 5：检查并提交**：安卓两种构建都是 0 警告。

## T07：ASS 原样模式的结论

**目标与验收：** 用样片在两台设备上判定 libass-android 能不能用。通过则菜单出现“ASS 字幕样式”并记住选择（SUB-04）；不通过则代码完全还原。两种结论都算本任务完成，只试这一次。

**依赖与已知事实：** 规格依据 A“libass-android”；B“ASS 原样模式”。

**阅读入口：** A0 的桥接 `E:\watch\tmp\worktrees\android-a0-probe\source\CineGloss.App.Android.Spike\Players\AssBridge.java` 和同目录工程文件的 `SpikeAss` 部分（只读参考）；`PlayerSubtitles.ToggleOriginalAssStyle`、`SyncEngine`、`EngineTrackMatcher`；UX-AND-49。

**Files：**

- Create：`Playback/Ass/AssBridge.java`、`Playback/Ass/AssPlayback.cs`（只在通过时入库）
- Modify（只在通过时入库）：`Playback/Media3PlaybackEngine.cs`、`Playback/Media3Tracks.cs`、`Player/VideoSurfaceLayout.cs`、`Player/TrackMenu.cs`、`CineGloss.App.Android.csproj`、`source/Directory.Packages.props`、`THIRD-PARTY-NOTICES.md`、`SelfTest/PlayerScript.cs`
- 仓库外：`E:\watch\tmp\shared\ass-probe\`、`a1-movies\Assprobe Sample (2026)\`

**Interfaces：**

- Consumes：`PlayerSubtitles.IsOriginalAssStyle`、`CanUseOriginalAssStyle`；`IPlaybackEngine.SetEngineSubtitle(string? trackId, bool visible)`。
- Produces（通过时）：`AssBridge.create(ExoPlayer.Builder, Context, AssRenderType, SubtitleView, DataSource.Factory, RenderersFactory)` 返回持有播放器和 `AssHandler` 的 `AssBridge`，另有 `player()`、`redraw(long positionUs)`、`release()`。

**失败与回滚：** 按步骤 5 的判定表。还原时只处理本任务改过的文件：已跟踪的用 `git restore` 逐个指定路径，新建的逐个删除；再跑一次安卓两种构建。

**结果：** `3e5ae6a`。**结论：OpenGL 模式两台设备全部通过**（未再试 Canvas）。新增 `AssBridge.java`、`AssPlayback.cs`，改用 `SetVideoSurfaceHolder`、暂停跳句重画 3 次、`TrackMenu` 内封 ASS 样式分段按钮；登记 `THIRD-PARTY-NOTICES.md`。9 个时间点中心误差 X≤0.31%、Y≤1.46%（Georgia 0.04%/0.07%），淡入淡出 35.25s(`167.3`) vs 37.5s(`319.3`)；切换/横竖切/重进各 5 次无崩溃；S07E04 1 分钟 `dropped=0 rebuffers=0`、首帧 592 ms（平板）/718 ms（K70）；安卓双构建 0 警告，正式包 `38554119` 字节（较 T02 增 `2589153` 字节 ≤5 MB）。偏差：因 .NET Android CPM 验证 bug，`CineGloss.App.Android.csproj` 关闭了 CPM 并显式指定包版本；样片未嵌入字体 `Arial` 回退字形空格偏窄（内封 Georgia 正常）；S07E04 为 DV（平板 `dataspace=UNKNOWN (0)`、K70 `0x10ca0000`），HDR10 PQ 待 T08 核对或记未变。

### 实施步骤

- [x] **步骤 1：样片**：从 `E:\watch\tmp\worktrees\android-a0-probe\tmp\a0-media\` 复制 `ass-probe.ass`、`ass-probe.mkv` 和 9 张 `ass-reference-*.png` 到共用目录。用 `mkvmerge` 把字幕轨语言标成英语（保留字体附件），输出为 `Assprobe Sample (2026).mkv`，放进电影库并触发扫描。样片每 5 秒一句，依次是：默认、置顶、固定位置、黄色、斜体、旋转 15°、Georgia、淡入淡出。
- [x] **步骤 2：桥接**：按规格依据 A 列出的调用在 Java 里组装，保留引擎现有的 `LoadControl`、认证头和 FFmpeg 音频渲染器。C# 用构建生成的绑定调用；绑定不可用而改用 `JNIEnv` 时，不释放 `FindClass` 的结果，构造出的对象按局部引用转移。`SubtitleView` 由引擎持有，播放页把它放在画面上方、和视频同样大小，页面销毁时取下。
- [x] **步骤 3：引擎**：画面改用 `SetVideoSurfaceHolder`，保留“销毁回调返回前已放开画面”的规则。字幕轨也填 `SourceId`。`SetEngineSubtitle` 显示时启用并选中该轨，隐藏时停用字幕类型。暂停时跳转、切换原样、画面尺寸变化后调用 `redraw`。
- [x] **步骤 4：上机判定**：自检参数 `cg_ass=gl` 或 `canvas` 选择方式，字幕就绪后切到原样。两台设备横屏各做：
  1. 从 2.0 秒播放到 2.5 秒暂停截图；其余 8 个位置（7.5、12.5、17.5、22.5、27.5、32.5、35.25、37.5 秒）在暂停状态下直接跳转，等 1 秒截图。和参考图左右拼接对照。
  2. 位置：字幕外框中心与参考图相差不超过画面高度的 3%。样式：黄色、斜体、旋转、衬线字体都看得出；35.25 秒比 37.5 秒明显更透明。
  3. 原样和学习来回切 5 次、横竖切换 5 次、退出重进 5 次，没有崩溃，没有残留字幕。
  4. 播放 S07E04 1 分钟：`dropped=0`，视频层仍是 PQ，首帧时间不比改动前慢 1 秒以上。
- [x] **步骤 5：按表处理**：每种方式最多 3 轮“修改、构建、上机”。

  | 结果 | 处理 |
  | --- | --- |
  | OpenGL 两台都通过 | 采用 OpenGL，不再试 Canvas，做步骤 6 |
  | OpenGL 有一台不通过，Canvas 两台都通过 | 采用 Canvas，做步骤 6 |
  | 两种都不通过，或依赖装不上、桥接编译不过 | 还原，不提交代码，记下每种方式在哪一项失败，跳过步骤 6 |

- [x] **步骤 6（仅通过时）：正式接入**：选中内封 ASS 轨时，字幕菜单最下面加“ASS 字幕样式”和分段按钮“学习 / 原样”，调用 `ToggleOriginalAssStyle`，选择由现有的 `SubtitleChoice` 保存。去掉选择方式的自检参数。`THIRD-PARTY-NOTICES.md` 登记 libass-android 和它带的原生库（libass、FreeType、FriBidi、HarfBuzz、Fontconfig 等，以 AAR 实际内容和上游构建脚本为准）；其中有不允许随包分发的许可证时按不通过处理。安装包增加不超过 5 MB。
- [x] **步骤 7：检查并提交**：安卓两种构建都是 0 警告。不通过时只提交计划里的“结果”。

## T08：集成检查与文档登记

**目标与验收：** 全部任务的改动在最新 `main` 之上作为一个整体通过检查，文档与实现一致，PR 可合并。

**Files：**

- Create：`docs/tasks/2026-12-23-a2b-lookup/acceptance.md`、`ui-parity.md`
- Modify：步骤 7 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时，按规格依据 A 换用脚本再试一次；仍不行，相关项记为未验证并继续。

**结果：** 已完成，`92971f3`；用户试用后的调整 `ef673f1`。全量构建 0 警告、1471 通过/0 失败；词典解压/重启/中断恢复、横屏/竖屏查词（`lookup.open ms` 0～18 ms）、面板 5 次开关、`Offsetmp`、《疯狂的麦克斯》TrueHD 7.1 2 分钟与 Emby S07E04 均通过；`acceptance.md`、`ui-parity.md` 与规格/架构/状态文档已更新。用户必查项已通过；未验证：步骤 6 的合并后检查（第 3、4 项）及部分人工 `input` 细节，详见 `acceptance.md`。

### 实施步骤

- [x] **步骤 1：变基和全量检查**：`git fetch` 后变基到 `origin/main`，冲突按并行现场预案处理。`dotnet build source/CineGloss.slnx -c Release`、`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种构建 0 警告。两台设备装自检包，启动 Jellyfin，`adb reverse tcp:8096 tcp:8096`。
- [x] **步骤 2：词典**（两台）：
  - 断网首次启动：先 `adb reverse --remove tcp:8096`，让应用连不上服务器，再启动。日志 `lexicon.install result=installed`，记录 `ms`；重启后为 `already_installed`。解压期间首页能正常操作。完成后恢复 `adb reverse`。
  - `cg_dict=slow` 启动，看到 `started=slow` 后 3 秒内 `am force-stop`；正常启动后重新安装成功，能查词。
  - `cg_dict=slow` 期间打开影片点单词，提示“词典正在准备”；装好后不退出播放页就能查。
- [x] **步骤 3：查词**（两台，横屏和竖屏各一轮，影片用 S07E04）：
  - `cg_player=lookup`：`lookup.taps hit=20 total=20`。横屏时控制栏隐藏、字幕离底部的距离为“标准”。
  - `lookup.open ms` 全部不超过 100（NFR-03）。
  - 截图核对：横屏两行字幕时卡片不盖住任何一行；竖屏卡片打开时当前句完整可见（AND-02）；考研和六级下划线颜色正确。
  - 用 `input` 操作：播放中点单词会暂停，点卡片外继续播放；换点另一个单词直接换卡、不恢复播放；从单词上开始横滑仍能调进度；双击中间仍是播放/暂停；竖屏列表点其他句跳转、滚动不误触查词。
  - 播放中点词后按桌面键再回来：卡片还在，关闭后不播放（`playback.pause reason=background` 之后没有恢复）；再点播放键能播放。
  - 三个查词设置各切一次，回到播放页生效，重启后保留；测完恢复默认。
  - 卡片打开时切换横竖屏，卡片关闭；返回手势依次关闭卡片、面板、播放页。
- [x] **步骤 4：面板**（两台）：
  - 播放中开关 5 次：没有新的 `playback.open`，`dropped` 和 `rebuffers` 不增加，画面在左侧且比例正确。
  - 用 `uiautomator dump` 量控制栏，各按钮的范围互不重叠，都在控制栏内。
  - 面板打开时点画面上的单词能查词，卡片不超出画面区域；点其他句跳转；手机点画面空白处关闭面板，平板点空白处切换控制栏。
- [x] **步骤 5：A2a 留下的检查和回归**：
  - 《疯狂的麦克斯》：不带 `cg_audio` 打开，自动选中 TrueHD 7.1，菜单顺序为俄语、TrueHD、AC-3；播放 2 分钟 `rebuffers=0 underruns=0`。`underruns` 不为 0 时记录数值并写进“未完成”，不改选轨规则。
  - `Offsetmp`：第一句在开头出现；用 `cg_player=nav`，每次 `position_ms` 与 `target_ms` 相差 0～300 ms；在第 5 句暂停截图，字幕与该句文字一致。对不上时写进“未完成”，不在本计划修。
  - Emby（只用 K70）：切到 Emby，S07E04 能读出字幕并点词，完成后切回 Jellyfin。
  - 平板锁屏：没有密码时用 `KEYCODE_POWER` 锁屏再点亮，卡片还在，关闭后不播放。有密码时并入步骤 6 由用户解锁。
  - 回归：S07E04 播放 1 分钟，横竖切换 5 次不重新打开，`cg_player=nav` 的误差和 A2a 相当。
  - 截图和 `tmp/android-ref/` 的参考图左右拼图，逐项填 `ui-parity.md`：横屏卡片、竖屏卡片、面板、面板打开时的控制栏、查词设置组，通过 T07 时还有菜单里的“ASS 字幕样式”。写“一致”“已改并复核”或“不适用（原因）”；尺寸允许差 1.5 dp，每项最多改两轮。
- [x] **步骤 6：用户检查**（用户在场，约 10 分钟）：两台装正式包。提前告诉用户大约时间；用户不在时先做步骤 7、8，PR 保持草稿。结果写进 `acceptance.md`：
  1. **合并前必查**：K70 播放 S07E04，用手指横屏、竖屏各点 20 个单词，每种至少 19 个一次点中（AND-02）。
  2. **合并前必查**：卡片的打开、换词、点空白关闭、竖屏向下划走顺手，卡片内容看得清。
  3. 合并后检查：K70 打开卡片后锁屏，自己输入密码解锁，卡片还在，关闭后不播放。
  4. 合并后检查：《疯狂的麦克斯》自动选中的英语音轨对白清楚、音画同步；打开面板时画面缩放自然。
- [x] **步骤 7：文档登记**（各文档更新日期行，相对链接都能打开，非计划文档不超过 20 KB）：
  - `acceptance.md`：各项结论、数字、未验证项和共用目录的位置。
  - [product-design-android-player.md](../../../product-design/product-design-android-player.md)：第 1 节的实现说明和第 3 节开头的“尚未实现”只留 A3 的部分（UX-AND-34、UX-AND-35）；UX-AND-33 按 B 节补上横屏以整块字幕为准、竖屏给当前句留位置；UX-AND-13 补上中间一组放不下时右移。
  - [product-design-android.md](../../../product-design/product-design-android.md) 第 3 节：“查词”组已实现。
  - [architecture-android.md](../../../architecture/architecture-android.md) 第 4.3 节音轨顺序、第 7 节词典安装；第 10 节删去 ASS 一行。[architecture-android-subtitles.md](../../../architecture/architecture-android-subtitles.md)：点词、句间点词去掉“待接入”，补命中规则和手势忽略区；ASS 一条改成 T07 的结论。
  - T07 不通过时：[requirements-android.md](../../../requirements/requirements-android.md) 的 SUB-04 改为首发不做原样模式，UX-AND-49 删去“ASS 字幕样式”一行的描述。通过时删去 UX-AND-49 对应的条件说明。
  - [architecture-testing.md](../../../architecture/architecture-testing.md)：App.Android 一行补上自动点词。
  - [status.md](../../../status.md)：PR #87 已合并；A2a 留下的未验证项按步骤 5、6 的结果删改；A2b 完成情况和验收链接；用户还没做的“合并后检查”写进“未完成”；下一步是 A3。A2a 任务目录里的文件不改。
- [x] **步骤 8：交付**：停止 Jellyfin；设备上保留正式包，恢复自动旋转，`adb reverse` 恢复为 `tcp:8096 tcp:8096`。勾选本步，把“计划状态”改为已完成并提交，推送分支，开草稿 PR；描述写做了什么、对应的需求编号、实际验证了什么、哪些未验证，不署名 AI。
- **步骤 9：合并与清理**（不设复选框：它发生在最后一次提交之后，是否完成以 PR 状态为准）：步骤 6 的两个必查项通过后，按“执行交接约定”的“合并”和“合并后清理”处理，然后把结果和还没做的“合并后检查”一起告诉用户。用户暂时没检查时，保留执行目录和构建产物，供返工使用。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行（成果、验证、未验证／偏差，不超过三行）；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（执行目录、设备上装的包、哪台服务器在运行、`adb reverse` 指向哪里），已完成的跳过，从第一个未勾选步骤继续；步骤都已勾选而 PR 还没合并时，从“合并”继续。原项目根下找不到本计划时，到 `git worktree list` 里 `a2b/lookup` 的执行目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在独立执行目录的一个任务分支上实施，原目录不切换分支、不暂存、不提交。每完成一个任务提交一次；全部完成后开一个 PR，合并一次。
  - 同步本地 `main`：开始执行时和合并后各做一次。`git fetch` 后，原目录处在 `main` 就运行 `git merge --ff-only origin/main`；处在其他分支或命令被拒绝时跳过并说明，不 stash、不强制。
  - 清理旧目录：`git fetch` 后，在没有加载安卓工具链的 PowerShell 里运行下面的命令，把输出的“清理”和“保留”两部分告诉用户，然后继续。被保留的不手动补删。脚本或 PowerShell 7 不可用、脚本报错时跳过清理，说明原因后继续，不改用 `git worktree remove`。

    ```powershell
    pwsh -NoProfile -File C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1 -Repo E:\watch -Base main -Within E:\watch\tmp\worktrees -Apply
    ```

  - 开始执行：从 `origin/main` 在执行目录建 worktree 和分支 `a2b/lookup`，把实际基线短 SHA 填进文件头；按全局约束准备不入库输入。本计划文件已入库时 worktree 里自带；未入库时复制到执行目录的同一相对路径，再删除原目录的这一份。之后只更新执行目录里的计划。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于 `a2b/lookup`、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 未入库的本计划文件随第一个任务一起提交。公共文件（`docs/status.md`、规格文档的更新日期行）只在 T08 变基之后改一次。
  - 提交信息用英文，带类型前缀并写明任务编号，例如 `feat(android): order audio tracks by file position (A2b T01)`；不加 `Co-Authored-By` 或 “Generated with” 之类的行。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次，使执行目录不留本计划的未提交改动。
  - 未列入执行授权的 push、合并、发布或部署不执行。已推送后再次变基时，只对本任务分支用 `git push --force-with-lease`。
  - 合并：等用户明确说必查项通过，再把草稿转为正式后进行；不通过就在同一分支返工、重跑受影响的检查并更新 PR。
    - 条件，须全部满足：全部任务和集成检查完成，没有影响验收的未验证项；PR 最新提交的 CI 检查全部结束并通过；PR 没有冲突。
    - 等 CI：用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`。查不到任何检查时等检查出现；本计划改了代码，CI 不会跳过。
    - 命令：`gh pr merge <号> --squash --match-head-commit <已通过检查的完整 SHA>`。不加 `--admin`，不加 `--delete-branch`，本地分支由清理脚本删除。
    - CI 失败：由本计划的改动引起时，修复、推送后重新等待；与本计划无关，或修复两次仍不通过时，不合并。
    - 不满足条件或合并被拒绝：保留 PR 和执行目录，说明原因后结束。
  - 合并后清理：确认 PR 已是合并状态后，`git fetch`，再运行上面的清理命令并加 `-Only E:\watch\tmp\worktrees\android-a2b`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。`android-a1a` 和 `media-server` 保持锁定，留给 A3。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `a2b/lookup-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T08 开头变基一次；交付时 PR 显示冲突就再变基一次，重跑步骤 1 的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
  | 8096 端口被不是自己启动的进程占用 | 不结束那个进程；先做不需要服务器的步骤，轮到服务器检查时仍被占用，按第 3 类停下 |
  | 设备没连上，或设备上的登录失效 | 先做不需要设备的步骤；再请用户连接设备或在设备上重新登录 |
  | S07E04 或《疯狂的麦克斯》不在了 | S07E04 用 `Withindex Sample` 代替；《疯狂的麦克斯》的检查记为未验证 |
