# A4b 截帧和影视资料实施计划

> 面向未参与本次会话的实施者。写完计划不自动执行；用户要求“按计划执行”后，先读“执行授权”和“执行交接约定”，再从第一个任务连续做到最后一个。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。

**目标：** 安卓上本机视频有截帧海报和规格标签；填了 TMDB Key 后有海报、简介，能重新匹配，并和服务器上的同一部影片合并；同时补做 A4a 没在真机测完的项。

**架构：** 沿用共享的 `MediaProbeWorker` 和 `MetadataService`。前者加“打不开时不记录”和“暂停”，安卓用 Media3 的 `FrameExtractor`、`MetadataRetriever` 经一个 Java 桥接类实现 `IMediaProber`。播放页开关由 `PlayerHost` 通知，`ProbeSchedule` 据此暂停和继续。TMDB 只加安卓的接线和界面。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1；Media3 1.11.1；SQLite；xUnit。新增 `androidx.media3:media3-inspector` 和 `media3-inspector-frame` 1.11.1（Apache-2.0）。

**规格：**

- [A4 设计](../design.md) 第 4.9、4.10 节，第 7 节“截帧”“TMDB”两条。
- [architecture-android-local-files.md](../../../architecture/architecture-android-local-files.md) 第 7 节；[architecture-library.md](../../../architecture/architecture-library.md) 第 4、5 节。
- [product-design-android.md](../../../product-design/product-design-android.md) UX-AND-05、06、56、60 和设置表的“媒体库”行；[product-design-sources.md](../../../product-design/product-design-sources.md) UX-SRC-14～16。
- [requirements.md](../../../requirements/requirements.md) LIB-02、LIB-03；[requirements-android.md](../../../requirements/requirements-android.md) 的 LIB-02、LIB-03 行。
- [roadmap-android.md](../../../roadmap/roadmap-android.md) A4 一节的 `a4/frames`、`a4/tmdb`。
- 原型 [android.html](../../../product-design/prototypes/android.html)，用户已定稿。
- 试验数据：[experiments.md](../experiments.md) “截帧”一节。
- A4a 留下的项：[a4a-acceptance.md](../a4a-acceptance.md) 第 3 节。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a4b`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a4b/frames-tmdb`；基线：`01f7fda`

**合并方式：** 检查后合并。必查项：T05 步骤 8 第 1、2 项。合并方法：squash。

**本计划：** `E:\watch\docs\tasks\2026-12-24-a4-local-files\plan\a4b.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-24 23:55（UTC+08:00）

**计划状态：** 待用户必查项（代码与自动检查已完成，PR 保持草稿）

## 需要用户在场的一次

T05 步骤 8，约 10 分钟：在一台设备上输入自己的 TMDB Key，看资料和截帧的观感。那台设备要能访问 TMDB。另外，T05 步骤 3 开始前两台设备要连上电脑并解锁。

## 规格依据

### A. 规划时核实的事实（2026-12-24，以 `origin/main` 的 `01f7fda` 为准）

**截帧队列**（`Infrastructure/Library/MediaProbeWorker.cs`）

- 循环调用 `ListProbePending(version, 20)`，直到没有待处理项；每项处理完必定 `SaveProbe`，`ProbeAsync` 返回 `null` 或抛异常都记成失败。因此只要有一项“不记录”，循环就停不下来；这样的项超过 20 个时，后面的影片永远轮不到。
- `Trigger()` 直接在调用者的线程上跑到第一个 `await`，之后回到调用者的同步上下文。在安卓主线程触发会把数据库读写留在主线程。
- `ListProbePending` 只取本机的、没有缺失的视频：在文件夹里的，或有观看记录的。文件夹无法访问时 `is_missing` 仍是 0，会被取到。
- `MediaTechInfo.AudioCodec` 用 mpv 的编码名（`ac3`、`eac3`、`truehd`、`dts`、`aac`、`flac`、`opus`），`MediaTechText` 按它显示。Windows 从 10% 处截图，宽 640，JPEG 质量 85，每个阶段限时 30 秒。
- 作品没有海报时，海报墙、首页、详情页、最近观看都已经会用 `frame_file` 的截帧，页面不用改。`PageHost.OnLibraryChanged` 会刷新当前页。

**Media3 1.11.1**

- `MetadataRetriever` 不在 ExoPlayer 模块里，在 `androidx.media3:media3-inspector`；`FrameExtractor` 在 `androidx.media3:media3-inspector-frame`。两个模块只在 Google 的 Maven 仓库里，没有 NuGet 包；`AndroidMavenLibrary` 默认查 Maven Central，要写 `Repository="Google"`。
- 依赖：前者 exoplayer、annotation；后者 exoplayer、effect、annotation，运行时还要 `androidx.concurrent:concurrent-futures` 1.2.0。
- T02 的桥接类写法已用 `javac` 对着这两个模块和项目现用的 NuGet 包编译通过。没有在设备上运行 `MetadataRetriever`；`FrameExtractor` 在两台设备上试过，从没有 Looper 的普通线程调用正常，截一张 101–1042 ms。

**TMDB**

- `MetadataService`、`TmdbMetadataProvider`、`RematchViewModel` 都在共享项目，安卓没有接线。没有 Key 时 `EnqueuePending` 直接返回，不发请求。
- 搜不到结果记为 `unmatched`，以后不再自动重试；请求失败记为 `failed`，启动或保存 Key 时重试。
- `SaveMetadata` 会把 TMDB ID 相同的服务器作品并入本机作品；服务器同步时也会先找 TMDB ID 相同的本机作品。媒体 ID 不变。
- `EnqueuePending`、`RematchAsync` 没有切到后台线程，从界面调用时后续的数据库写入会回到界面线程。
- `RematchViewModel` 的结果缩略图是 `https://image.tmdb.org/t/p/w92/…` 网址；安卓的 `BitmapLoader` 只能读本机文件。
- `LibrarySettingsViewModel` 含 Key 的保存、清除和测试，但同时管 Windows 的文件夹；安卓用的是 `LocalFolderListViewModel`。
- `SocketsHttpHandler` 在安卓上不使用 Wi-Fi 里手动设置的代理，VPN 有效。现有的 AI 和服务器请求也是这样。

**界面**

- `InputDialog` 已支持密码样式、说明文字和“清除”，AI 的 Key 就用它（`Pages/Settings/AiSettingsSection.cs`）。
- `ConnectServerPage` 有手机满页、平板 520 宽对话框的外框，由 `PageHost` 的 `connection` 字段和 `overlay` 层管理，`LayoutFor(bool tablet, int availableHeight)` 处理键盘避让。
- `TitleDetailViewModel` 已有 `RematchLabel`（“重新匹配”或“手动匹配资料”）、`UsesTmdb`、`ServerMetadataNote`。安卓“关于”还没有显示 `AboutViewModel.DataSourceText`。

**测试数据**

- 测试 Jellyfin（`t10-switch.ps1 -Target Jellyfin`）里有 TMDB ID 为 76341 的电影 `Mad Max Fury Road (2015).mkv` 和 ID 为 1399 的剧集 Game of Thrones。
- HDR10 样片：`E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\CineGloss Sample HDR10 (2026)\` 里的 mp4（3840×2160）。杜比视界 Profile 5：`D:\迅雷云盘\` 下的 S07E04，约 7.95 GB。

### B. 本计划的细化决定

**截帧**

- 位置取片长的 10%（同 Windows），跳到最近的关键帧；片长未知时取 0。高度最多 540，不放大；JPEG 质量 85；先写临时文件再改名。每个阶段限时 30 秒。
- 打不开指系统地址解析不到、打开描述符失败，或读取失败后再查文件已经不在。这时抛 `MediaUnavailableException`，不写数据库，本次运行里先跳过；授权状态变化或下次启动应用时再试。
- 能打开但读不出轨道，记失败；读出轨道但截不出图，保存技术信息，`FrameWritten = false`。两种都写探测版本，不再重试。
- 杜比视界看 `video/dolby-vision`；否则颜色传递 6 为 HDR10、7 为 HLG，其余 SDR。音频取第一条音轨。
- 播放页打开时取消正在处理的那一项，不等它结束就开始播放；它不记录，关闭播放页后重做。服务器影片播放时同样暂停。

**TMDB**

- Key 的保存、清除和测试从 `LibrarySettingsViewModel` 提到共用的 `TmdbSettingsViewModel`，前者转发，Windows 界面和测试不变。
- 测试结果：成功写“可用”（绿色），失败照共享服务的文字“Key 无效”“无法连接 TMDB”（警告色）。保存或清除 Key 后回到“用这个 Key 请求一次 TMDB，检查是否可用”。
- 重新匹配打开后自动按当前片名搜索一次，之后按键盘的搜索键再搜。缩略图只放内存，不落盘。
- 安卓的第三方许可登记随 A6 发布一起做（现有的安卓依赖都是这样），本计划只在架构文档写明许可证。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`Shell/`、`SelfTest/`、`LocalFiles/` 开头的路径，以及 `AppServices.cs`、`CineGloss.App.Android.csproj`，不另注明时都在 `source/CineGloss.App.Android/` 下。`Core/`、`Infrastructure/`、`Presentation/` 指 `source/CineGloss.Core/` 等项目，`tests/` 指 `source/tests/`。
- Windows 的界面和行为不变。`MpvMediaProber` 不改。不加数据库迁移。
- 共享项目不引用安卓或 Windows API。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。
- 不申请任何存储权限。文件读取、截帧、数据库写入都在后台线程；播放器只在主线程访问。
- 不用系统的 `MediaMetadataRetriever`：它把杜比视界 Profile 5 截成绿紫色。
- 日志不写固定地址、系统地址、视频名、文件夹名、搜索词、TMDB 的请求地址、Key、令牌、服务器地址、设备序列号，只写媒体 ID、数量、耗时和错误类型。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），与产品设计文档或 B 节不同时以后两者为准。文案逐字照抄。
- 用到 Media3 新模块、`AndroidMavenLibrary` 时，先查官方文档再写。
- 检查分工照 `AGENTS.md`：命令、日志、截图或测量能判断的由执行者完成；已在原型里定稿的样式由执行者对照截图。自动检查只用假服务和测试 Key；真实的 AI Key、TMDB Key 不读取、不输出、不代填。
- 允许写入：执行目录内的 `source/`、`scripts/android/`、`docs/`、`tmp/`。仓库外只有 `E:\watch\tmp\deps\`（依赖脚本的缓存）、`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据、`E:\tools\cinegloss-android\` 里的 NuGet、Maven 缓存和 `temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的位置、执行授权里的本地 `main` 对齐、交接约定里的同步和清理除外）；修改 `D:\迅雷云盘` 里的任何文件或把它们复制进项目；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。提交和 PR 不加 AI 署名。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`、`./scripts/Build-Dict.ps1`（预期 `dict: cached`）、`./scripts/android/New-DictAsset.ps1`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个没有加载它的 PowerShell 进程里运行。
  - Windows 样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`；安卓样片：`./scripts/android/New-A2Samples.ps1 -OutDir tmp/a4-samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：无新增。测试服务器留在已锁定的 `E:\watch\tmp\worktrees\android-a1a`；在那个目录运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin` 或 `-Target StopJellyfin`，占 `localhost:8096`。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接。
- 磁盘：E 盘规划时约剩 17 GB。开始构建前少于 8 GB 时，先删执行目录里可重新生成的构建产物，不删别处的文件。
- 构建命令（都要求 0 警告）：
  - 共享和 Windows：`dotnet build source/CineGloss.slnx -c Release`；按测试类运行 `dotnet test --project source/tests/<项目> -c Release --no-build --filter-class "*<类名>" "*<类名>"`。
  - 安卓：`dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a4b/official`；自检包加 `-p:CineGlossSelfTest=true` 并改为 `tmp/a4b/selftest`。两种包不能共用输出目录，否则启动时崩溃。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和本任务列出的测试类；整个测试项目、全量测试和上机检查集中在 T05，每项失败后修复并只重跑这一项。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 对齐本地 `main`：规划时本地 `main` 比 `origin/main` 多 3 个文档提交（`f4cf7c3`、`a3d0fee`、`67fae09`），内容已随 PR #91 压缩合并。建执行目录前 `git fetch`，确认 `git log origin/main..main` 只有这 3 个、原目录处在 `main` 且没有已跟踪文件的改动，再运行 `git branch backup/main-before-a4b main` 和 `git reset --keep origin/main`。有任何一条不符就不对齐，直接从 `origin/main` 建执行目录，并在交付时说明。未跟踪的本计划文件不受影响。备份分支留着，由用户决定何时删除。
- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、移入本计划文件、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布（只有 `v*` 标签触发）。
- 允许的操作：
  - 在全局约束列出的位置读写、删除本计划产生的文件；NuGet、Maven 还原（含 Google 的 Maven 仓库）；依赖和词典脚本；用 `t10-switch.ps1` 启停测试服务器；启停本计划的 `Slow-Chat.cs`（8099）和 `Fake-Tmdb.cs`（8098）。
  - 修改完成对应任务所必需的接线文件；原清单外的改动补进该任务的 Files，并在“结果”里用一句话说明原因。
  - 自检期间，应用在自己的加密存储里把用户的真实 AI Key、TMDB Key 暂存到另一个名字，结束时放回（`cg_ai`、`cg_tmdb` 的 `set` 和 `restore`）。自检结束时删除测试模型 `slow-chat` 生成的译文和请求记录，以及假 TMDB 写入的资料和海报；其他数据不动。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`am kill`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input tap`、`swipe`、`text`、`keyevent`、`cmd connectivity airplane-mode enable|disable`、`settings put system accelerometer_rotation` 和 `user_rotation`、`cmd statusbar expand-notifications|collapse`。测完恢复原来的旋转、网络和通知状态；锁屏密码由用户输入。
  - 在设备的 `/sdcard/Movies/CgA4b/`、`/sdcard/Download/CgA4b/` 和应用自己的 `/sdcard/Android/data/com.cinegloss.app/files/` 里新建、改名、移动、拉取、删除本计划的测试文件，包括从 `D:\迅雷云盘` 只读推送的 S07E04；测完删除。设备上的其他文件不动。A4a 留下的两个 `CgA4` 目录还在时一并删除，并在应用里移除对应的文件夹。
  - 在应用里添加、移除上面的测试文件夹，删除测试视频的观看记录，连接和断开测试 Jellyfin；用户自己的服务器、文件夹和记录不动。
  - 在 Windows 上用 `Start-App.ps1 -TestInput` 和 `Invoke-AppWindow.ps1 -ProcessId` 后台操作自己启动的应用，数据目录为执行目录的 `tmp/appdata`。启动前必须设 `$env:CINEGLOSS_CREDENTIAL_SCOPE='a4b-test'`，否则会覆盖用户真实的 Key。检查完在应用里清除测试 Key。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 等用户连接设备或解锁不算停下，先做不需要它的项。
- 其他失败：按“执行交接约定”的“失败处理”办，不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 打不开的文件多于 20 个 | 不记录、不空转，后面的影片照常处理 | T01 测试 `Unavailable_items_do_not_block_the_rest` |
| 截帧中途打开播放页，马上又关掉 | 那一项不记成失败，关闭后重做 | T01 测试 `Pausing_drops_the_running_item_and_resuming_finishes_it`；T05 步骤 4 |
| 杜比视界或 HDR10 截帧偏色、发灰 | 与播放画面一致 | T05 步骤 4 |
| 从界面保存 Key 后立刻处理几十部影片 | 界面不卡，写入都在后台 | T03 步骤 2；T05 步骤 5 |
| 重新匹配后进度或译文丢失 | 媒体 ID 不变，进度和译文都在 | 现有测试 `Rematch_keeps_media_ids_and_history`；T05 步骤 5 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `Infrastructure/Library/MediaProbeWorker.cs` | 队列的跳过、暂停、继续 | T01 |
| `Core/Library/ContainerTracks.cs` | 由容器里的轨道得出 `MediaTechInfo` | T01 |
| `Playback/Probe/ProbeBridge.java` | 调用 Media3 读轨道、截帧 | T02 |
| `Playback/Probe/Media3MediaProber.cs` | 安卓的 `IMediaProber` | T02 |
| `Playback/Probe/ProbeSchedule.cs` | 启动队列，按播放页和授权状态暂停、重试 | T02 |
| `Presentation/Settings/TmdbSettingsViewModel.cs` | Key 和测试连接 | T03 |
| `scripts/android/Fake-Tmdb.cs`、`SelfTest/TmdbSelfTest.cs` | 假 TMDB 服务和自检时的 Key 替换 | T03 |
| `Ui/Controls/OverlayPanel.cs` | 手机满页、平板对话框的共用外框 | T04 |
| `Pages/Detail/RematchPage.cs` | 重新匹配 | T04 |
| `Ui/Images/RemoteThumbnails.cs` | 只在内存里的网络缩略图 | T04 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 写入边界 |
| --- | --- | --- | --- |
| T01 | 截帧队列能跳过和暂停；轨道信息的换算 | 无 | Core、Infrastructure |
| T02 | 安卓截帧和规格标签 | T01 | `Playback/`、`Home/MainActivity.cs`、接线、自检 |
| T03 | 安卓的 TMDB 资料和 Key 设置 | 无 | Infrastructure、Presentation、`Pages/Settings/`、接线、自检、脚本 |
| T04 | 重新匹配 | T03 | `Ui/`、`Pages/Detail/`、`Pages/Connect/`、`Shell/PageHost.cs` |
| T05 | 集成检查与文档登记 | 全部 | 文档；检查中发现问题的源码 |

## T01：截帧队列和轨道信息换算

**目标与验收：** 队列遇到打不开的文件时不记录、不空转、不挡住后面的影片，并且能暂停和继续；Windows 的结果不变。

**依赖与已知事实：** 见规格依据 A“截帧队列”。

**阅读入口：** `MediaProbeWorker.cs`、`MediaProbeWorkerTests.cs`；`Core/Library/MediaProbe.cs`；`Infrastructure/Mpv/MpvMediaProber.cs` 的 `ParseTrackInfo`；`Presentation/Library/MediaTechText.cs`。

**Files：**

- Create：`Core/Library/ContainerTracks.cs`
- Modify：`Core/Library/MediaProbe.cs`、`Infrastructure/Library/MediaProbeWorker.cs`
- Test：`tests/CineGloss.Infrastructure.Tests/Library/MediaProbeWorkerTests.cs`、`tests/CineGloss.Core.Tests/Library/ContainerTracksTests.cs`

**Interfaces：**

- Consumes：不适用。
- Produces：

```csharp
/// <summary>The file cannot be opened now; the probe is not recorded and is tried again later.</summary>
public sealed class MediaUnavailableException : Exception;

public sealed class MediaProbeWorker
{
    public void SetPaused(bool paused);   // true 取消正在处理的一项；false 继续
    public void RetryUnavailable();       // 清空本次运行里跳过的项并触发一轮
}

public enum ContainerTrackKind { Video, Audio, Text, Other }

public sealed record ContainerTrack(ContainerTrackKind Kind, string? MimeType, int? Width, int? Height,
    int? ColorTransfer, int? Channels, string? Language);

public static class ContainerTracks
{
    public static MediaTechInfo? ToTechInfo(IReadOnlyList<ContainerTrack> tracks, TimeSpan? duration); // 没有视频轨时为 null
}
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`2f08673`）。解决方案编译 0 警告；`ContainerTracksTests` 19 项、`MediaProbeWorkerTests` 7 项通过。

### 实施步骤

- [x] **步骤 1：队列的测试**。`FakeProber` 加“指定路径抛 `MediaUnavailableException`”和“等待放行”两种行为。
  - `Unavailable_items_do_not_block_the_rest`：25 个打不开的，加 1 个更早添加的正常文件。`WhenIdleAsync` 能结束；正常文件已记录；25 个仍在 `ListProbePending` 里，每个只试过一次。
  - `Unavailable_items_are_tried_again_after_retry`：`RetryUnavailable()` 后同一项再试一次，成功后被记录。
  - `Pausing_drops_the_running_item_and_resuming_finishes_it`：处理中 `SetPaused(true)`，该项收到取消且不记录；紧接着 `SetPaused(false)`（旧的一轮还没退出时也一样），最后被记录一次。
  - `Nothing_starts_while_paused`：暂停时 `LibraryChanges.Notify()` 和 `Trigger()` 都不调用 `ProbeAsync`。
- [x] **步骤 2：实现**。
  - 跳过的媒体 ID 只记在内存里。每次取 `BatchLimit + 跳过数` 条，去掉跳过的再处理；去掉后为空就算没有待处理项。
  - 每一轮用单独的取消标记，与 `lifetime` 关联。因暂停而取消的项不 `SaveProbe`、不加进跳过集合。
  - 循环改用 `Task.Run` 启动，不占用触发者的线程。日志保留现有格式，另加 `probe` 事件的 `paused`、`resumed` 和 `<媒体 ID> unavailable`。
- [x] **步骤 3：轨道换算**。规则见 B 节；音频类型按下表换算，表外的取 `/` 后面的部分并去掉 `x-`、`vnd.` 前缀。

  | MIME | 编码名 |
  | --- | --- |
  | `audio/ac3` | `ac3` |
  | `audio/eac3`、`audio/eac3-joc` | `eac3` |
  | `audio/true-hd` | `truehd` |
  | `audio/vnd.dts`、`audio/vnd.dts.hd` 及其带参数的写法 | `dts` |
  | `audio/mp4a-latm` | `aac` |
  | `audio/mpeg` | `mp3` |
  | `audio/raw` | `pcm` |

  关键断言：

```csharp
var tech = ContainerTracks.ToTechInfo([
    new(ContainerTrackKind.Video, "video/dolby-vision", 3840, 2160, 6, null, null),
    new(ContainerTrackKind.Audio, "audio/eac3-joc", null, null, null, 6, "zh"),
    new(ContainerTrackKind.Audio, "audio/true-hd", null, null, null, 8, "en"),
    new(ContainerTrackKind.Text, "application/x-media3-cues", null, null, null, null, "en")
], TimeSpan.FromMinutes(50));
Assert.Equal(new MediaTechInfo(3840, 2160, VideoDynamicRange.DolbyVision, "eac3", 6, 1, TimeSpan.FromMinutes(50)), tech);
```

  另测传递 6、7、3、空分别得到 HDR10、HLG、SDR、SDR，以及没有视频轨时为 `null`。英文字幕用 `SubtitleLanguage.IsEnglish` 判断。
- [x] **步骤 4：检查并提交**：解决方案编译 0 警告；`MediaProbeWorkerTests`、`ContainerTracksTests` 通过。

## T02：安卓截帧

**目标与验收：** 安卓上本机视频有截帧海报和规格标签；播放页打开时没有截帧任务在跑；无法访问的文件恢复后自动补上（LIB-02）。

**依赖与已知事实：** T01。`AssPlayback.cs` 有调用 Java 桥接类的现成写法：`JNIEnv.FindClass` 返回全局引用，不要释放。

**阅读入口：** `Playback/Ass/{AssBridge.java,AssPlayback.cs}`、`Playback/PlayerHost.cs`、`LocalFiles/{SafLocalFileAccess,LocalGrantStates}.cs`、`Home/MainActivity.cs`、`SelfTest/WatchHistorySeed.cs`、`AppServices.cs`。

**Files：**

- Create：`Playback/Probe/ProbeBridge.java`、`Playback/Probe/Media3MediaProber.cs`、`Playback/Probe/ProbeSchedule.cs`、`SelfTest/ProbeSelfTest.cs`
- Modify：`CineGloss.App.Android.csproj`、`Playback/PlayerHost.cs`、`Home/MainActivity.cs`、`AppServices.cs`

**Interfaces：**

- Consumes：T01 的全部接口；`SafLocalFileAccess.ResolveUri/OpenRead/Find`；`LocalGrantStates.Changed`。
- Produces：

```java
@UnstableApi
public final class ProbeBridge {
    public ProbeBridge(Context context, String uri);
    public String tracks(long timeoutMs) throws Exception;   // {"durationMs":…,"tracks":[{type,mime,width,height,transfer,channels,language}]}
    public long frame(long positionMs, int height, String jpegPath, long timeoutMs) throws Exception; // 返回实际时间点
    public void cancel();                                    // 任意线程可调用
}
```

```csharp
internal sealed class Media3MediaProber(Context context, SafLocalFileAccess files) : IMediaProber; // Version = 1
internal sealed class ProbeSchedule(MediaProbeWorker worker, PlayerHost player, LocalGrantStates grants)
{
    public void Start();   // 可重复调用
}
```

  `PlayerHost` 加 `bool IsOpen` 和 `event EventHandler? OpenChanged`。

**结果：** 完成（`0873520`）。引入 `media3-inspector` 与 `media3-inspector-frame` 1.11.1，显式补齐 `Xamarin.AndroidX.Concurrent.Futures` 1.3.0.4；安卓正式包和自检包均 0 警告。

### 实施步骤

- [x] **步骤 1：引入模块**。csproj 加两条 `AndroidMavenLibrary`（`Version="1.11.1"`、`Repository="Google"`、`Bind="false"`）和 `AndroidJavaSource`。两种包都编译 0 警告。
- [x] **步骤 2：桥接类**。
  - `tracks`：`new MetadataRetriever.Builder(context, item).build()`，取 `retrieveTrackGroups()` 和 `retrieveDurationUs()`；每个轨道组取第一个 `Format`，类型用 `MimeTypes.getTrackType(format.sampleMimeType)`，颜色传递取 `format.colorInfo.colorTransfer`，没有的值为 -1。
  - `frame`：`new FrameExtractor.Builder(context, item).setSeekParameters(SeekParameters.CLOSEST_SYNC).setEffects(Presentation.createForHeight(height))`，不调用 `setExtractHdrFrames`，默认把 HDR 转成 SDR；取 `getFrame(positionMs)` 的 `bitmap` 存成 JPEG。
  - 等待结果时每 100 ms 查一次取消标记和时限；两个对象都用 try-with-resources，在创建它们的线程上关闭。
- [x] **步骤 3：`Media3MediaProber`**。在 `Task.Run` 里依次：解析系统地址并试开一次，失败抛 `MediaUnavailableException`；读轨道，用 `ContainerTracks` 换算；以“540 和片源高度中较小的一个”为高度截帧到临时文件，再移到 `frameFile`。规则见 B 节“截帧”。`ct` 取消时调用 `cancel()` 并抛 `OperationCanceledException`，临时文件一律删除。
- [x] **步骤 4：暂停和重试**。
  - `PlayerHost.BeginAsync` 一开始就置 `IsOpen = true`，在关闭上一个视频之前；`CloseAsync` 完成后和 `BeginAsync` 失败时置 `false`。连续切换视频时不会中途变 `false`。
  - `ProbeSchedule` 把 `OpenChanged` 接到 `SetPaused`，把 `LocalGrantStates.Changed` 接到 `RetryUnavailable`，然后 `worker.Start()`。
  - `MainActivity.OnStart` 在后台线程调用 `ProbeSchedule.Start()`。只从“打开方式”进入播放时不启动。
- [x] **步骤 5：自检参数**。`cg_probe` 只处理 `CgA4b` 文件夹里的视频：`reset` 清空探测结果并触发一轮；`export` 把截帧复制到应用的外部文件目录，文件名用媒体 ID；`resume` 把观看位置设成截帧的时间点（重新读一次，不存库），用来和播放画面对照。
- [x] **步骤 6：检查并提交**：解决方案和安卓两种包编译 0 警告。

## T03：TMDB 资料和 Key 设置

**目标与验收：** 设置 → 媒体库能填 Key、清除和测试；填了以后自动取资料并与服务器影片合并；不填时不发请求（LIB-02、UX-AND-56）。

**依赖与已知事实：** 见规格依据 A“TMDB”。

**阅读入口：** Windows 的 `AppServices.cs` 第 115～135 行；`Presentation/Settings/LibrarySettingsViewModel.cs`；`Pages/Settings/{MediaSettingsSection,AiSettingsSection,SettingsPage,AboutSection}.cs`；`Ui/Controls/InputDialog.cs`；`SelfTest/{TranslationSelfTest,SelfTestDiagnostics}.cs`；`scripts/android/Slow-Chat.cs`；原型 `phone-set-lib`、`phone-set-tmdb-key`、`tablet-set-lib`。

**Files：**

- Create：`Presentation/Settings/TmdbSettingsViewModel.cs`、`scripts/android/Fake-Tmdb.cs`、`SelfTest/TmdbSelfTest.cs`
- Modify：`Infrastructure/Library/MetadataService.cs`、`Infrastructure/Metadata/TmdbMetadataProvider.cs`、`Presentation/Settings/LibrarySettingsViewModel.cs`、两端 `AppServices.cs`、`Pages/Settings/{MediaSettingsSection,SettingsPage,AboutSection}.cs`、`Home/MainActivity.cs`、`SelfTest/SelfTestDiagnostics.cs`
- Test：`tests/CineGloss.Presentation.Tests/Settings/TmdbSettingsViewModelTests.cs`；现有的 `LibrarySettingsViewModelTests`、`MetadataServiceTests`，断言不改

**Interfaces：**

- Consumes：不适用。
- Produces：

```csharp
public enum TmdbTestState { Idle, Testing, Ready, Failed }

public sealed class TmdbSettingsViewModel(ISecretStore secrets, IMetadataService metadata) : ObservableObject
{
    public bool HasKey { get; }
    public string KeyStatusText { get; }
    public TmdbTestState TestState { get; }
    public string TestText { get; }
    public void SaveKey(string key);      // 去掉首尾空白；为空时不保存
    public void ClearKey();
    public Task TestAsync(CancellationToken ct = default);
}
```

  `TmdbMetadataProvider` 加 `public static HttpMessageHandler CreateHandler()`，内容为 Windows 现在的 `SocketsHttpHandler` 参数，两端共用。

**结果：** 完成（`d148f45`）。抽出 `TmdbSettingsViewModel` 并接线安卓 TMDB 与“影视资料”设置界面；解决方案、安卓正式包和自检包 0 警告，`TmdbSettingsViewModelTests`、`LibrarySettingsViewModelTests`（12 项）及 `MetadataServiceTests`（10 项）通过。

### 实施步骤

- [x] **步骤 1：`TmdbSettingsViewModel`**。`LibrarySettingsViewModel` 的 Key 成员改为转发给它，公开成员和通知不变。测试：
  - `Test_result_shows_ready_or_the_error`：“连接成功”变成 `Ready` 和“可用”；“Key 无效”“无法连接 TMDB”原样显示，状态 `Failed`。
  - `Changing_the_key_drops_the_test_result`：保存或清除后回到 `Idle`；测试还没返回时换了 Key，旧结果不显示。
- [x] **步骤 2：后台处理**。`EnqueuePending` 对每部作品用 `Task.Run` 启动处理，`RematchAsync` 的取资料和写库也放进 `Task.Run`；计数、去重和并发上限 4 不变。
- [x] **步骤 3：安卓接线**。注册 `IMetadataProvider`、`MetadataService`、`IMetadataService`、`TmdbSettingsViewModel`（每次新建）。`MetadataService.Start()` 与 `ProbeSchedule.Start()` 在同一处后台调用。
- [x] **步骤 4：设置界面**。照原型在“用移动数据播放服务器影片”下面加小节“影视资料”，两行加一行小字，文案逐字照原型。Key 用 `InputDialog` 的密码样式，说明文字用原型里的申请方法。没有 Key 或正在测试时“测试”不可点。清除后提示“已清除”，保存后提示“已保存”。“关于”加一行 `AboutViewModel.DataSourceText`。
- [x] **步骤 5：假 TMDB 和自检参数**。
  - `Fake-Tmdb.cs` 仿照 `Slow-Chat.cs`，默认 8098，提供 `authentication`、`search/movie`、`search/tv`、`movie/{id}`、`tv/{id}`、`tv/{id}/season/{n}` 和图片。只认识这几个词，按“包含、不分大小写”匹配：“Mad Max Fury Road”返回 76341 和 990000001 两个结果，“Game of Thrones”“权力的游戏”返回 1399，“Loopcue”返回 990000002，“zzz”返回空结果。返回的片名都包含对应的词，这样重新匹配时用新片名自动搜索也能找到。**其他词一律返回 503**，这样用户自己的影片记为失败，以后会用真实 Key 重试；返回空结果会让它们永久记为“未匹配”。简介都以 `[selftest]` 开头，不返回演员。日志写每次请求的类别和时间。
  - 自检包里用一层 `DelegatingHandler`：保存的 Key 是测试 Key 时，把 TMDB 的两个域名改到 `http://127.0.0.1:8098`；正式包没有这段代码。
  - `cg_tmdb=set`：先备份真实 Key 并核对，再写测试 Key 并调用 `KeyChanged()`，做法同 `cg_ai=set`；日志写 `key_backup=0|1`。
  - `cg_tmdb=restore`：放回真实 Key 或删除测试 Key；把简介以 `[selftest]` 开头的本机作品恢复成没有资料的 `pending`，删除它们的集名和已下载的海报；日志写 `key_restored=0|1` 和处理的作品数。
  - `cg_check=privacy` 的搜索内容加上 TMDB Key。
- [x] **步骤 6：检查并提交**：解决方案和安卓两种包编译 0 警告；`TmdbSettingsViewModelTests`、`LibrarySettingsViewModelTests`、`MetadataServiceTests` 通过。

## T04：重新匹配

**目标与验收：** 详情页能搜索并改用另一份资料，进度和译文不变（LIB-03、UX-AND-60）。

**依赖与已知事实：** T03。`RematchViewModel` 已有全部状态文字，不改它的行为。

**阅读入口：** `Presentation/Library/RematchViewModel.cs`、Windows 的 `Controls/RematchDialog.xaml.cs`（搜索取消和选中的流程）；`Pages/Connect/ConnectServerPage.cs`、`Shell/PageHost.cs`、`Pages/Detail/TitleDetailPage.cs`；原型 `phone-match`、`phone-match-nokey`、`tablet-match`、`phone-detail-movie`。

**Files：**

- Create：`Ui/Controls/OverlayPanel.cs`、`Ui/Images/RemoteThumbnails.cs`、`Pages/Detail/RematchPage.cs`
- Modify：`Pages/Connect/ConnectServerPage.cs`、`Shell/PageHost.cs`、`Pages/Detail/TitleDetailPage.cs`、`AppServices.cs`

**Interfaces：**

- Consumes：T03 的接线和 `TmdbMetadataProvider.CreateHandler()`。
- Produces：

```csharp
internal interface IOverlayPage { void LayoutFor(bool tablet, int availableHeight); void Back(); void Close(); }
```

  `ConnectServerPage` 和 `RematchPage` 都实现它；`PageHost` 用一个 `IOverlayPage?` 字段代替 `connection`。

**结果：** 完成（`527f637`）。抽出 `OverlayPanel` 与 `IOverlayPage`，新增 `RemoteThumbnails` 与 `RematchPage` 并接入详情页；解决方案、安卓正式包和自检包 0 警告，`RematchViewModelTests` 5 项通过。

### 实施步骤

- [x] **步骤 1：共用外框**。把 `ConnectServerPage` 的标题栏、滚动区、手机满页和平板 520 宽对话框、键盘避让提取成 `OverlayPanel`，尺寸不变；`PageHost` 的返回键、切换页面时关闭、键盘调整都改走 `IOverlayPage`。
- [x] **步骤 2：`RematchPage`**。
  - 输入框预填当前片名，提示文字“输入片名搜索 TMDB”，键盘动作键为搜索；打开后自动搜一次，再次搜索时取消上一次。
  - 结果行：缩略图 46×69、圆角 8，片名，“年份 · 电影或电视剧”。没有缩略图或取不到时留占位底色。
  - 状态文字用 `StatusText`；没有 Key 时下面加按钮“去设置”，点了关闭并打开设置 → 媒体库。选中失败时保留结果，状态文字写在列表上面。
  - 点一行后整个列表不可点，成功就关闭、刷新详情页并提示“已更新资料”。关闭页面时取消搜索和缩略图；已经开始的更新照常完成。
- [x] **步骤 3：缩略图**。`RemoteThumbnails` 用 `TmdbMetadataProvider.CreateHandler()` 取图，后台解码，最多 4 个同时请求，单张超过 1 MB 丢弃；请求不带 Key，不写日志。
- [x] **步骤 4：详情页**。`ServerMetadataNote` 为空时，在翻译状态按钮后面加次要按钮，文字用 `RematchLabel`。`UsesTmdb` 且 `ServerMetadataNote` 为空时，页面最下面加小字“片名、简介、演员和图片来自 TMDB（本产品使用 TMDB API，但未获 TMDB 认可或认证）”。
- [x] **步骤 5：检查并提交**：解决方案和安卓两种包编译 0 警告；`RematchViewModelTests` 通过。

## T05：集成检查与文档登记

**目标与验收：** 全部任务的改动在最新 `main` 之上通过设计第 7 节的“截帧”“TMDB”检查，A4a 留下的真机项有结论，文档与实现一致，用户必查项通过后合并。

**Files：**

- Create：`docs/tasks/2026-12-24-a4-local-files/a4b-acceptance.md`、`a4b-ui-parity.md`
- Modify：步骤 9 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时重试一次，仍不行就把相关项记为未验证并继续。A4a 留下的项发现问题时：小问题直接修，需要改设计的记为建议，不阻塞本计划。中途结束时也要做完步骤 7 的恢复。

**结果：** 代码、自动测试、安卓主要实机检查与文档已完成；等待用户完成步骤 8 必查项后合并。详见 [a4b-acceptance.md](../a4b-acceptance.md) 与 [a4b-ui-parity.md](../a4b-ui-parity.md)。

### 实施步骤

- [x] **步骤 1：变基和全量检查**。`git fetch` 后变基到 `origin/main`。解决方案编译 0 警告，`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种包 0 警告。
- [x] **步骤 2：Windows**（含 A4a 没做的界面检查）。用隔离的凭据范围和数据目录添加 `tmp/samples`：
  - 截帧和规格标签都出现，HDR10 样片的标签正确；播放、跳转、内封和外挂字幕、查词、翻译（假 AI）各走一遍；重新翻译停下后按钮是“继续重新翻译”，点了能继续。
  - 设置 → 媒体库的 TMDB 小节：没有 Key 时写“未配置”；填一个无效值再清除，状态跟着变。
- [x] **步骤 3：准备设备**（两台）。记下旋转、网络和通知状态，确认剩余空间。装自检包，`cg_ai=set`；设备上有真实 Key 时日志必须是 `key_backup=1`，否则停止这台的相关检查并修复。`cg_tmdb` 先不设。推送到 `/sdcard/Movies/CgA4b/`：`tmp/a4-samples` 的样片、HDR10 样片、用 ffmpeg 生成的一个 10 秒 HLG 样片、S07E04（先看剩余空间，装不下就只推到装得下的那台并写明）、改名为 `Mad Max Fury Road (2015).mkv` 的 Loopcue 样片，再加 30 个改名的短样片。`/sdcard/Download/CgA4b/` 放单独打开用的样片和字幕。
- [x] **步骤 4：截帧**（两台）。
  - 没有 Key 时添加文件夹：海报用截帧，规格标签正确（S07E04 为“4K”“杜比视界”和音轨，HDR10 样片为“HDR10”），logcat 里没有 `tmdb` 事件。记录每个文件的耗时。
  - 颜色：`cg_probe=export` 拉出截帧，`cg_probe=resume` 后播放并暂停，截图对照。SDR、HDR10、杜比视界各一个：同一场景，红绿蓝各通道的平均值相差不超过 10（0–255），看不出发灰或偏色。HLG 只记录结果，不作为通过条件。
  - 暂停：`cg_probe=reset` 后立刻打开一个视频播 30 秒，日志在 `paused` 和 `resumed` 之间没有新的 `probe` 结果，也没有失败记录；关闭后剩下的全部补完。服务器影片同样测一次。
  - 恢复：`cg_local=release` 后强制结束（现有匹配规则已包含 `CgA4b`，授权要到进程结束才真正失效），带 `cg_probe=reset` 重开应用，日志是 `unavailable`，每个文件最多一次，之后不再重复；重新选择文件夹后自动补上截帧。
- [x] **步骤 5：TMDB**（两台）。连接测试 Jellyfin。应用里若有别的服务器也含 TMDB ID 76341 或 1399，这台跳过合并的自动检查，留给步骤 8。启动 `Fake-Tmdb.cs`，`adb reverse` 8098。
  - 先把 Mad Max 样片看到一半，记下进度，并用假 AI 翻完它。
  - `cg_tmdb=set` 后自动处理完：Mad Max 只剩一份，详情页有“本地”和 Jellyfin 两张来源卡片，两边都能播放；S07E04 与 Jellyfin 的剧集合并。处理期间滑动海报墙，`dumpsys gfxinfo` 的冻结帧（超过 700 ms）为 0。
  - 重新匹配：改成另一个结果，提示“已更新资料”，片名和海报变化；进度、译文和已看状态不变；再改回来。搜 `zzz` 显示“没有找到结果”，停掉假服务后显示“无法连接 TMDB”，删除测试 Key 后显示“还没有配置 TMDB Key”，“去设置”能打开媒体库设置。
  - 只在服务器上的影片没有重新匹配按钮，有说明文字。
  - 测试连接：成功为绿色“可用”；停掉假服务时为“无法连接 TMDB”。
- [x] **步骤 6：A4a 留下的项、界面对照和隐私**。
  - “打开方式”（两台）：系统文件管理器各点开一个 mkv 和 mp4，播放超过 1 分钟并跳转，返回后回到文件管理器；正在播放时打开另一个，前一个的进度已保存。强制结束后从最近观看点开，出现重新选择的对话框；选别的文件提示“选的不是同一个文件”，选对后从原位置继续。
  - 字幕：同名不同内容的 srt 再添加一次，显示新内容；空 srt 提示“这个字幕文件读不出来”；选图片和 avi 提示“只支持 mkv 和 mp4 文件”。
  - 文件夹：先单独打开、看到一半，再添加所在文件夹，只有一份且进度还在；新增文件后用下拉、重开、`cg_local=age` 三种方式各看到一次，平板再实际等 10 分钟以上一次；改名后重新选择、移除再添加，记录都恢复；添加子文件夹时提示已在媒体库里；连着 Jellyfin 时共用一个同步标记。
  - NFR-02：S07E04 从点播放到首帧，每台 5 次，都不超过 2 秒；队列里有待处理的截帧时再测 2 次，同样不超过 2 秒。
  - 界面对照：`phone-set-lib`、`tablet-set-lib` 的“影视资料”、`phone-set-tmdb-key`、`phone-match`、`phone-match-nokey`、`tablet-match`、`phone-detail-movie` 的按钮行，以及 A4a 缺的 `phone-sub-none-file-land`、`phone-track-menu-file-land`、`tablet-track-menu-file`、`phone-recent-repick`、`tablet-recent-repick`；再截连接服务器的第 1 步，对照 `phone-connect-1`。填 `a4b-ui-parity.md`，尺寸允许差 1.5 dp，每项最多改两轮。
  - `cg_check=privacy`：两台都是 0；`dumpsys package com.cinegloss.app` 里没有存储和媒体读取权限。
- [x] **步骤 7：恢复设备**。`cg_tmdb=restore`、`cg_ai=restore`，备份过真实 Key 的必须是 `key_restored=1`；恢复旋转、网络和通知状态；停止两个假服务。两台装正式包。为步骤 8 保留 `CgA4b` 里的 Mad Max、S07E04、HDR10 样片和 Jellyfin。
- [ ] **步骤 8：用户检查**（用户在场，约 10 分钟）。结果写进 `a4b-acceptance.md`：
  1. **合并前必查**：在一台能访问 TMDB 的设备上，设置 → 媒体库填自己的 Key，点“测试”显示“可用”；媒体库出现海报和简介，Mad Max 与服务器上的合并成一份；对自己的一部影片用一次“重新匹配”。
  2. **合并前必查**：看几张截帧海报（HDR10、杜比视界和自己的影片），颜色和清晰度可以接受。
  3. 合并后检查：平时用几天，看有没有认错的影片、扫描漏掉或重复的影片。

  检查后停止 Jellyfin，断开测试服务器，移除测试文件夹，删除测试记录、两个 `CgA4b` 目录和应用外部文件目录里导出的截帧。
- [x] **步骤 9：文档登记**（更新日期行，相对链接能打开，非计划文档不超过 20 KB，超过时按主题拆分）：
  - `a4b-acceptance.md`：各项结论、数字和未验证项；A4a 留下的项逐条写结论。存储卡和 U 盘仍没有设备，记为未验证。`a4a-acceptance.md` 不改。
  - `architecture-android-local-files.md` 第 7 节：去掉“目标规则”标注，写入 B 节的决定、两个模块和许可证。
  - `architecture-library.md` 第 4 节：打不开时不记录、暂停、安卓的实现入口。`architecture-testing.md`：`cg_probe`、`cg_tmdb` 和 `Fake-Tmdb.cs`。
  - `product-design-android.md`：“尚未实现”的清单去掉 TMDB 设置和重新匹配。UX-AND-60 补“打开后自动搜索一次”，设置表补测试结果的文字。
  - `status.md`：A4 完成情况和验收链接；“进行中任务”去掉已有结论的 A4a 未验证项；没做的“合并后检查”写进“未完成”；安卓下一步为 A5。
- [x] **步骤 10：交付**。勾选本步，把“计划状态”改为已完成并提交，推送分支，开草稿 PR；描述写做了什么、对应的需求编号、实际验证了什么、哪些未验证。用户还没检查时先做步骤 9、10，PR 保持草稿。
- **步骤 11：合并与清理**（不设复选框，是否完成以 PR 状态为准）：必查项通过后，按“执行交接约定”的“合并”和“合并后清理”处理，再把结果和没做的“合并后检查”告诉用户。等待期间保留执行目录和构建产物供返工。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：由本计划的改动引起、且没有影响原有系统和数据的，在授权范围内修复重试，最多 2 次；仍失败，或已影响原有系统和数据的，按任务“失败与回滚”只回滚受影响的部分。与本次操作无关的变化不触发回滚。在失败任务的“结果”行如实登记，不依赖它的任务继续做，不顺手扩大修改。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态，确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续；步骤都已勾选而 PR 还没合并时，从“合并”继续。原项目根下找不到本计划时，到 `git worktree list` 里本任务分支的执行目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在独立执行目录的一个任务分支上实施，原目录不切换分支、不暂存、不提交。默认每完成一个任务提交一次；全部任务和集成检查完成后再开一个 PR，按“合并方式”合并一次，不按任务分别开 PR、等 CI。非 Git 项目在原项目根实施，忽略本条中的 git 操作。
  - 同步本地默认分支（有远程时）：开始执行时和合并后各做一次。`git fetch` 后，原目录处在默认分支就运行 `git merge --ff-only origin/main`；处在其他分支或命令被拒绝时跳过并说明，不 stash、不强制。
  - 清理旧目录：`git fetch`（有远程时）后，在原项目根运行 `pwsh -NoProfile -File C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1 -Repo E:\watch -Base main -Within E:\watch\tmp\worktrees -Apply`，把输出的“清理”和“保留”两部分告诉用户，然后继续。被保留的不手动补删。脚本或 PowerShell 7 不可用、脚本报错时跳过清理，说明原因后继续，不改用 `git worktree remove`。
  - 开始执行：从 `origin/main`（没有远程时用本地默认分支）在文件头的执行目录建 worktree 和任务分支，把实际基线短 SHA 填进文件头；按全局约束准备不入库输入。本计划文件已入库时 worktree 里自带；未入库时复制到执行目录的同一相对路径，再删除原目录的这一份。之后只更新执行目录里的计划。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于任务分支、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 未入库的本计划文件随第一个任务一起提交。多条任务线都会改的公共文件（状态文档、变更日志、版本号、文档的更新日期行、索引或进行中列表）只在最后一个任务变基之后改一次，中间任务只改本任务负责的内容。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次，使执行目录不留本计划的未提交改动。
  - 未列入执行授权的 push、合并、发布或部署不执行。已推送后再次变基时，若执行授权含 push，只对本任务分支用 `git push --force-with-lease`。
  - 合并：“自动合并”在开 PR 后直接进行；“检查后合并”等用户明确说必查项通过，再把草稿转为正式后进行，不通过就在同一分支返工、重跑受影响的检查并更新 PR；“用户合并”跳过本条。
    - 条件，须全部满足：全部任务和集成检查完成，没有影响验收的未验证项；PR 最新提交的 CI 检查全部结束并通过；PR 没有冲突。
    - 等 CI：用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`。查不到任何检查时，先核对 CI 配置：本次改动确实会被跳过，或项目没有 CI，才视为满足；否则等检查出现。
    - 命令：`gh pr merge <号> --squash --match-head-commit <已通过检查的完整 SHA>`，项目规定了其他合并方法时替换 `--squash`。不加 `--admin` 绕过保护规则；不加 `--delete-branch`，本地分支由清理脚本删除。
    - CI 失败：由本计划的改动引起时，修复、推送后重新等待；与本计划无关，或修复两次仍不通过时，不合并。
    - 不满足条件或合并被拒绝：保留 PR 和执行目录，说明原因后结束。
  - 合并后清理：确认 PR 已是合并状态（“用户合并”则等用户说已合并）后，`git fetch`，再在原项目根运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a4b`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。执行目录里有后续任务还要用的数据时，先移到共用数据目录；暂时移不走就运行 `git worktree lock --reason "<用途>" E:\watch\tmp\worktrees\android-a4b`，并告诉用户。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，除“同步本地默认分支”外不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在最后一个任务开头变基一次；交付时 PR 显示冲突就再变基一次，重跑集成检查的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
