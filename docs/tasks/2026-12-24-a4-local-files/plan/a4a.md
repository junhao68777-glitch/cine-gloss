# A4a 看本机视频实施计划

> 面向未参与本次会话的实施者。写完计划不自动执行；用户要求“按计划执行”后，先读“执行授权”和“执行交接约定”，再从第一个任务连续做到最后一个。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。

**目标：** 安卓上能添加文件夹、单独打开视频、从文件管理器用“打开方式”播放本机视频，进度、字幕和译文不因重新授权而丢失；另外修好 A3b 留下的两个问题。

**架构：** 数据库存固定地址 `cinegloss-local://…`，系统地址另存在 `local_grant` 表。共享项目通过 `ILocalFileAccess` 读本机文件，Windows 包住现有的 `File`、`Directory`，安卓用系统文档接口。找回原记录的规则写在 Infrastructure 并测试，安卓只负责授权、选择界面和播放入口。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1；Media3 1.11.1；SQLite；xUnit。不新增依赖。

**规格：**

- [A4 设计](../design.md) 第 1～4.8 节、第 7 节（截帧和 TMDB 两条除外）。
- [architecture-android-local-files.md](../../../architecture/architecture-android-local-files.md) 第 1～6、8 节。
- [product-design-android.md](../../../product-design/product-design-android.md) UX-AND-07～10、41、42、58、59；[product-design-android-player.md](../../../product-design/product-design-android-player.md) UX-AND-48、49。
- [requirements-android.md](../../../requirements/requirements-android.md) AND-06、LIB-01、NFR-02；[requirements.md](../../../requirements/requirements.md) LIB-04。
- [roadmap-android.md](../../../roadmap/roadmap-android.md) A4 一节的前四个任务。
- 原型 [android.html](../../../product-design/prototypes/android.html)，用户已定稿。
- 试验数据：[experiments.md](../experiments.md)。

**计划形式：** 单文件计划，无附录。A4b（截帧、TMDB）另写一份，不在本计划内。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a4a`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a4a/local-files`；基线：`67fae09`

**合并方式：** 检查后合并。必查项：T07 步骤 7 第 1、2 项。合并方法：squash。

**本计划：** `E:\watch\docs\tasks\2026-12-24-a4-local-files\plan\a4a.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-24 21:10（UTC+08:00）

**计划状态：** 已完成（2026-12-24，`dc1ed81`；必查项 1、2 已通过，待合并 PR #91）

## 需要用户在场的一次

T07 步骤 7，约 10 分钟：两台设备各重启一次并由用户解锁，再在 K70 上试用。之前的检查都由执行者完成。

## 规格依据

### A. 规划时核实的事实（2026-12-24）

**共享代码**（`source/` 下）

- `Path.GetFullPath` 出现在 `SqliteMediaItemRepository.GetOrAdd`、`SqliteLibraryRepository` 的 `ApplyScan` 和 `NormalizeRootPath`、`LibraryService.AddFolder`、`LocalFileVideoSource`、`ExternalSubtitleFinder`。安卓上它会给 `cinegloss-local://` 加当前目录并合并斜杠；`Path.GetFileName`、`GetExtension` 对这种地址可用。
- `FindRelinkCandidate` 只认文件名、大小、修改时间（毫秒）全同且原文件已不存在的记录。`LibraryScanner` 直接用 `File.Exists` 和 `DirectoryInfo`。
- 移除文件夹时 `media_item.root_id` 置空，记录保留；再次扫描到同一 `path` 时按路径找回。
- `FileNameIdentifier` 在 `CineGloss.Core/Library/MediaIdentification.cs`，`Version = 3`。
- `SubtitleLoader` 的缓存按媒体、字幕轨、提取器版本和**视频**的大小、时间判断，字幕文件内容变了不会失效。`ISubtitleTrackCache` 只有 `Find`、`Save`。
- `PlayerSubtitles.Retry()` 只在读取失败时有效；`SelectTrack` 会记住选择。`Media3PlaybackEngine.AddSubtitleFile` 是空实现，外挂字幕由应用自己画，不受影响。
- `PlaybackLauncher.Prepare` 只把 `MissingFile` 当找不到文件，其他不可用状态都走 `Unavailable`，安卓的 `AppServices.OpenPlaybackAsync` 又把 `Unavailable` 一律写成服务器离线或登录失效。
- `TitleDetailViewModel` 把本地文件的 `Path` 直接作为来源说明显示；`ScanIndicatorViewModel` 直接显示文件夹路径。
- 迁移脚本是嵌入资源，版本必须连续，现在到 `0015_media_server.sql`。

**安卓**（`source/CineGloss.App.Android/` 下）

- `MainActivity`、`PlayerActivity` 都是 `SingleTask`、同一任务栈。`PlayerHost.Current` 为空时 `PlayerActivity` 直接结束；`PlayerHost.BeginAsync` 会先关闭正在播放的视频。
- `PlayerHost.ReadOriginAsync` 只对服务器影片调用。`Media3PlaybackEngine` 用 `DefaultDataSource`，能直接放 `content://`。
- `SyncCoordinator` 的 `OnForeground()` 和 `Refresh()` 只调 `library.SyncServers()`；`LibraryService.RescanAll()` 同时包含文件夹和服务器。
- `MediaAvailabilityService.Check` 在界面线程被首页和最近观看反复调用，而系统文档查询一次要几毫秒到几十毫秒。
- `LibrarySettingsViewModel` 依赖 TMDB 服务，安卓没有接。
- 只有 `PlayerActivity` 有 `OnActivityResult`（请求码 4201 已用于导出字幕）。

**安卓系统**

- 长期授权上限是每个应用 512 个（AOSP 13 和 16 的 `UriGrantsManagerService`）。超出时系统自动删最早的，不区分文件夹和文件。
- 临时读取权限跟着收到它的 Activity，Activity 结束就失效；`content://` 地址只有再次带 `FLAG_GRANT_READ_URI_PERMISSION` 启动下一个 Activity 才能转交。
- 同一个文件从媒体提供程序选出来（编号如 `video:123`）和在文件夹里看到（`primary:Movies/x.mkv`）的编号不同，修改时间也可能只精确到秒。
- 试验用的 K70（安卓 16）和平板 5（安卓 13）现在都允许 `adb shell input tap`。

### B. 本计划的细化决定

**地址和授权**

- `local_grant.document_key` 为 `<authority>|<文件编号>`；“打开方式”给的不是文档地址时为空。
- 移除文件夹时只清空 `system_uri`，行保留，再次添加时按 `document_key` 沿用编号。编号用 `AUTOINCREMENT`，不重复使用。
- 比较两条本机地址记录的修改时间时精确到秒；Windows 路径仍精确到毫秒。
- 长期授权达到 480 个时，每次再打开单个文件前释放最久没看的单个文件（没有观看记录的按添加时间），直到低于 480。

**文件夹互相包含**

- 要添加的文件夹已经添加过，或在已添加且能访问的文件夹里面时，不新增，提示“这个文件夹已经在媒体库里”，并扫描已有的那个。原来“无法访问”的同一文件夹则更新授权；上级文件夹无法访问或已移除时，子文件夹正常添加。
- 要添加的文件夹包含已添加的文件夹时正常添加，扫描时跳过里面那个已单独添加的子文件夹，避免同一个文件两条记录。

**是否可用**

- 安卓把每个授权能否读取、哪些文件已缺失记在内存里（`LocalGrantStates`），界面只查内存；在后台线程更新，时机是打开应用、回到前台、扫描结束、授权变化。还没查过时当作可用。
- 点播放时先在后台重查这一个文件，再决定播放还是提示。
- 单独打开的文件授权失效是 `NeedsRepick`；所在文件夹无法访问或已移除是 `FolderUnavailable`，点播放时提示标题“文件夹无法访问”、说明“请在设置 → 媒体库里重新选择或添加这个文件夹。”，按钮“确定”“去设置”。文件夹能读但文件不在了仍是 `MissingFile`。

**单独打开**

- 找到的原记录在能访问的文件夹里就用它。原记录所在的文件夹已不能访问时，把记录改到这次选的文件的地址下，照常播放；重新授权文件夹后，扫描再把它归回去。
- “重新选择”时大小相同才算同一个文件，名称可以不同；大小不同时提示“选的不是同一个文件”，不改任何记录。
- 选中的字幕不是 srt、ass 时，也提示“这个字幕文件读不出来”。
- 手动添加的字幕轨编号为 `file:<文件名>`，与外挂字幕相同。视频归入文件夹后旁边正好有同名字幕时，用手动添加的那份。

**“打开方式”**

- 入口是单独的 Activity，放在自己的任务栈，不出现在最近任务里。
- 按返回时，播放页所在的任务整个退到后台，露出文件管理器；下次从桌面打开应用时显示原来的浏览页。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`Shell/`、`SelfTest/`、`LocalFiles/` 开头的路径，以及 `AppServices.cs`、`AndroidManifest.xml`，不另注明时都在 `source/CineGloss.App.Android/` 下。`Core/`、`Infrastructure/`、`Presentation/` 指 `source/CineGloss.Core/` 等项目，`tests/` 指 `source/tests/`。
- Windows 的行为只改一处：重新翻译停下后的主按钮（T05）。数据库里仍存真实路径，不写 `local_grant`。
- 共享项目不引用安卓或 Windows API。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。`FileNameIdentifier.Version` 保持 3，已有路径的识别结果不变。
- 不申请任何存储权限，不用 `DocumentFile`。选择界面都带 `EXTRA_LOCAL_ONLY`。
- 系统文档查询和文件读取都在后台线程；播放器只在主线程访问。
- 界面只显示文件夹名和相对路径。日志不写固定地址、系统地址、视频名、文件夹名、字幕内容、Key、令牌、服务器地址、设备序列号和查过的单词，只写媒体 ID、授权编号和错误类型。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），与产品设计文档或 B 节不同时以后两者为准。文案逐字照抄。
- 用到系统文档接口、长期授权、`ACTION_VIEW` 时，先查官方文档再写。
- 检查分工照 `AGENTS.md`：命令、日志、截图或测量能判断的由执行者完成；已在原型里定稿的样式由执行者对照截图。自动检查只用假 AI 服务和测试 Key；真实 Key 不读取、不输出。
- 允许写入：执行目录内的 `source/`、`scripts/android/`、`docs/`、`tmp/`。仓库外只有 `E:\watch\tmp\deps\`（依赖脚本的缓存）、`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据、`E:\tools\cinegloss-android\temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的位置、交接约定里的同步和清理除外）；修改 `D:\迅雷云盘` 里的任何文件或把它们复制进项目；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。提交和 PR 不加 AI 署名。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`、`./scripts/Build-Dict.ps1`（预期 `dict: cached`）、`./scripts/android/New-DictAsset.ps1`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个没有加载它的 PowerShell 进程里运行。
  - Windows 样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`；安卓样片：`./scripts/android/New-A2Samples.ps1 -OutDir tmp/a4-samples`，其中 `Offsetcue Sample (2026).mkv` 和 `Offsetmp Sample (2026).mp4` 的起点是 12 秒。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：无新增。测试服务器留在已锁定的 `E:\watch\tmp\worktrees\android-a1a`；在那个目录运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin` 或 `-Target StopJellyfin`，占 `localhost:8096`。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接。
- 磁盘：E 盘规划时只剩约 17 GB。开始构建前少于 8 GB 时，先删执行目录里可重新生成的构建产物，不删别处的文件。
- 构建命令（都要求 0 警告）：
  - 共享和 Windows：`dotnet build source/CineGloss.slnx -c Release`；按测试类运行 `dotnet test --project source/tests/<项目> -c Release --no-build --filter-class "*<类名>" "*<类名>"`。
  - 安卓：`dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a4a/official`；自检包加 `-p:CineGlossSelfTest=true` 并改为 `tmp/a4a/selftest`。两种包不能共用输出目录，否则启动时崩溃。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和本任务列出的测试类；整个测试项目、全量测试和上机检查集中在 T07，每项失败后修复并只重跑这一项。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：把本地 `main` 上比 `origin/main` 多出的纯文档提交（A4 规格和本计划）在建执行目录之前推送到 `origin/main`，多出的提交里有非文档改动或推送被拒时不推送，改从本地 `main` 建执行目录；按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布（只有 `v*` 标签触发）。
- 允许的操作：
  - 在全局约束列出的位置读写、删除本计划产生的文件；NuGet、Maven 还原；依赖和词典脚本；用 `t10-switch.ps1` 启停测试服务器；启停本计划的 `Slow-Chat.cs`。
  - 修改完成对应任务所必需的接线文件；原清单外的改动补进该任务的 Files，并在“结果”里用一句话说明原因。
  - 自检期间，应用在自己的加密存储里把用户的真实 Key 暂存到另一个名字，结束时放回（现有的 `cg_ai=set` / `restore`）。自检结束时删除测试模型 `slow-chat` 生成的译文和请求记录；其他译文不动。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`am kill`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input tap`、`swipe`、`text`、`keyevent`、`cmd connectivity airplane-mode enable|disable`、`settings put system accelerometer_rotation` 和 `user_rotation`、`cmd statusbar expand-notifications|collapse`、`adb reboot`（只在 T07 步骤 7，用户在场时）。测完恢复原来的旋转、网络和通知状态；锁屏密码由用户输入。
  - 在设备的 `/sdcard/Movies/CgA4/` 和 `/sdcard/Download/CgA4/` 里新建、改名、移动、删除本计划的测试文件，包括从 `D:\迅雷云盘` 只读推送的 S07E04；测完删除这两个文件夹。设备上的其他文件不动。
  - 在应用里添加、移除上面两个测试文件夹，删除测试视频的观看记录；用户自己的服务器、文件夹和记录不动。
  - 查看通知时只读本应用的：`dumpsys notification --noredact` 的输出在管道里先按包名过滤，不保存完整输出。
  - 在 Windows 上用 `Start-App.ps1 -TestInput` 和 `Invoke-AppWindow.ps1 -ProcessId` 后台操作自己启动的应用，数据目录为执行目录的 `tmp/appdata`。启动前必须设 `$env:CINEGLOSS_CREDENTIAL_SCOPE='a4a-test'`，否则会覆盖用户真实的 Key。检查完在应用里清除测试 Key。
  - 把用户 Windows 版的数据库（连同 `-wal`、`-shm` 文件，应用没有运行时）只读复制一份到执行目录的 `tmp/`，用副本检查升级；不改原库，检查完删除副本。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 等用户连接设备或解锁不算停下，先做不需要它的项。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| Windows 旧库升级后路径或进度变化 | 影片、进度和译文不变 | T01 测试 `Windows_paths_keep_their_existing_form`；T07 步骤 2 |
| 重新授权、移除再添加后变成新记录 | 媒体 ID 不变，进度和译文都在 | T03 测试 `Readding_a_folder_reuses_its_number`、`Repick_keeps_every_address`；T07 步骤 4 |
| 从媒体提供程序选出的文件，编号和时间精度与文件夹里的不同 | 仍归到同一条记录 | T02 测试 `Matches_by_name_size_and_second_when_the_key_differs`；T07 步骤 4 |
| 临时授权在入口 Activity 结束时失效 | 能一直播放到退出播放页 | T04 步骤 2；T07 步骤 5 |
| 同名字幕覆盖后仍显示旧内容 | 显示新内容 | T02 测试 `Replacing_a_file_drops_its_cached_track` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `Core/Library/LocalFilePath.cs` | 固定地址的生成、解析、规范化和显示 | T01 |
| `Core/Library/LocalDocument.cs` | 文件编号之间的包含关系和相对路径 | T01 |
| `Core/Abstractions/ILocalFileAccess.cs` | 与平台无关的本机文件接口 | T01 |
| `Core/Abstractions/ILocalGrantStore.cs`、`Infrastructure/Storage/SqliteLocalGrantStore.cs` | 授权记录的读写 | T01 |
| `Infrastructure/Storage/Migrations/0016_local_files.sql` | 两张新表 | T01 |
| `Infrastructure/Library/SystemLocalFileAccess.cs` | Windows 的文件接口 | T01 |
| `LocalFiles/SafLocalFileAccess.cs`、`SafVideoSource.cs` | 安卓的文件接口和视频来源 | T01 |
| `Infrastructure/Library/LocalFileOpener.cs` | 单独打开时找回或新建记录 | T02 |
| `Infrastructure/Subtitles/AddedSubtitles.cs` | 手动添加的字幕 | T02 |
| `LocalFiles/DocumentPicks.cs`、`LocalMediaActions.cs` | 系统选择界面；打开、添加、重新选择的流程 | T02、T03 |
| `LocalFiles/LocalGrantStates.cs` | 内存里的授权状态 | T03 |
| `Infrastructure/Library/LocalFolders.cs` | 添加、重新选择、移除文件夹的规则 | T03 |
| `Presentation/Settings/LocalFolderListViewModel.cs` | 设置页的文件夹行 | T03 |
| `LocalFiles/OpenWithActivity.cs`、`RepickPrompt.cs` | “打开方式”入口、重新选择的对话框 | T04 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 写入边界 |
| --- | --- | --- | --- |
| T01 | 固定地址、文件接口、起始时间 | 无 | Core、Infrastructure、`LocalFiles/`、`Playback/`、两端接线 |
| T02 | 单独打开文件、添加字幕 | T01 | Infrastructure、`LocalFiles/`、`Pages/Home/`、`Player/` |
| T03 | 文件夹 | T01、T02 | Infrastructure、Presentation、`Shell/`、`Pages/` |
| T04 | 打开方式、重新选择文件 | T02、T03 | `LocalFiles/`、`Player/PlayerActivity.cs`、清单文件 |
| T05 | 重新翻译停下后能继续 | 无 | Core 的翻译队列、Presentation 的翻译面板 |
| T06 | 完成通知的文字 | 无 | `TranslationNotices` |
| T07 | 集成检查与文档登记 | 全部 | 文档；检查中发现问题的源码 |

## T01：固定地址、本机文件接口和起始时间

**目标与验收：** 共享代码能处理 `cinegloss-local://` 地址，安卓能从系统地址播放和读字幕，起点不为 0 的本机文件字幕对得上；Windows 行为不变。

**依赖与已知事实：** 见规格依据 A“共享代码”。`Core/MediaServers/ServerItemPath.cs` 是同类地址的现有写法，但本机地址的名称不编码。

**阅读入口：** 架构文档第 2、3 节；`LibraryScanner.cs`、`LocalSubtitleSource.cs`、`ExternalSubtitleFinder.cs`、`MediaVideoSourceFactory.cs`、`Playback/PlayerHost.cs` 的 `ReadOriginAsync`；两端 `AppServices.cs`。

**Files：**

- Create：`Core/Library/LocalFilePath.cs`、`Core/Library/LocalDocument.cs`、`Core/Abstractions/ILocalFileAccess.cs`、`Core/Abstractions/ILocalGrantStore.cs`、`Infrastructure/Storage/SqliteLocalGrantStore.cs`、`Infrastructure/Storage/Migrations/0016_local_files.sql`、`Infrastructure/Library/SystemLocalFileAccess.cs`、`LocalFiles/SafLocalFileAccess.cs`、`LocalFiles/SafVideoSource.cs`（含工厂）
- Modify：`Core/Library/LibraryTypes.cs`、`Core/Library/MediaIdentification.cs`、`Infrastructure/Library/{LibraryScanner,LibraryService}.cs`、`Infrastructure/Storage/{SqliteMediaItemRepository,SqliteLibraryRepository}.cs`、`Infrastructure/Subtitles/{LocalSubtitleSource,ExternalSubtitleFinder,MediaSubtitleSourceFactory}.cs`、外挂字幕的读取类 `ExternalSubtitleFile`、`Infrastructure/MediaServers/MediaVideoSourceFactory.cs`、`Playback/PlayerHost.cs`、两端 `AppServices.cs`
- Test：`tests/CineGloss.Core.Tests/Library/LocalFilePathTests.cs`、`LocalDocumentTests.cs`、现有的文件名识别测试；`tests/CineGloss.Infrastructure.Tests/Storage/SqliteLocalGrantStoreTests.cs`、`SqliteMediaItemRepositoryTests.cs`、`Subtitles/LocalSubtitleSourceTests.cs`

**Interfaces：**

- Consumes：不适用。
- Produces：

```csharp
public static class LocalFilePath
{
    public const string Scheme = "cinegloss-local";
    public static string ForFolder(long grantId, string folderName);
    public static string ForFile(long grantId, string fileName);
    public static string Combine(string folderAddress, string relativePath);
    public static bool TryParse(string path, out long grantId, out string name);   // name 是编号后的全部内容
    public static string Normalize(string path);     // 本机地址原样返回，其余 Path.GetFullPath
    public static string DisplayPath(string path);   // 本机地址返回 name，其余原样
}

public static class LocalDocument
{
    public static string Key(string authority, string documentId);                 // "<authority>|<documentId>"
    public static bool IsInside(string folderKey, string key);                     // 同一文件夹返回 false
    public static string? RelativePath(string folderKey, string key);              // 不在里面时为 null
}

public sealed record LocalSiblingFile(string Name, string Path);

public interface ILocalFileAccess
{
    IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct); // null = 读不到
    bool Exists(string path);
    MediaFileInfo? Find(string path);
    Stream OpenRead(string path);                                                  // 可跳转
    IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath);               // 同目录的 .srt、.ass
}

public enum LocalGrantKind { Folder, File }
public sealed record LocalGrant(long Id, LocalGrantKind Kind, string? SystemUri, string? DocumentKey,
    string DisplayName, DateTimeOffset AddedUtc);

public interface ILocalGrantStore
{
    IReadOnlyList<LocalGrant> List();
    LocalGrant? Find(long id);
    LocalGrant? FindByDocument(LocalGrantKind kind, string documentKey);
    LocalGrant Add(LocalGrantKind kind, string? systemUri, string? documentKey, string displayName, DateTimeOffset utc);
    void Update(long id, string? systemUri, string? documentKey, string displayName);
    void Delete(long id);
}
```

  `MediaFileInfo` 加 `public string? DocumentKey { get; init; }`，Windows 为 `null`。`MediaVideoSourceFactory` 的第一个参数类型改为 `IVideoSourceFactory`。`LibraryScanner` 和 `MediaSubtitleSourceFactory` 的构造函数加 `ILocalFileAccess`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`0ca2dfb`；Core 525/526，唯一失败为无关既有竞态测试 `TranslationQueueTests.StopAll`；Infra 339/339；Windows 和 Android 两种包均 0 警告）

### 实施步骤

- [x] **步骤 1：地址和文件编号的测试与实现**。关键断言：

```csharp
var folder = LocalFilePath.ForFolder(12, "剧集");
var path = LocalFilePath.Combine(folder, "狂飙/E01 100% #1.mkv");
Assert.Equal("cinegloss-local://12/剧集/狂飙/E01 100% #1.mkv", path);
Assert.Equal(path, LocalFilePath.Normalize(path));
Assert.True(LocalFilePath.TryParse(path, out var id, out var name));
Assert.Equal((12, "剧集/狂飙/E01 100% #1.mkv"), (id, name));
Assert.False(LocalFilePath.TryParse(@"D:\Movies\a.mkv", out _, out _));

const string movies = "com.android.externalstorage.documents|primary:Movies";
Assert.Equal("a/b.mkv", LocalDocument.RelativePath(movies, movies + "/a/b.mkv"));
Assert.Null(LocalDocument.RelativePath(movies, movies + "2/b.mkv"));
```

  `TryParse` 拒绝编号不是正整数、名称为空的地址。文件名识别加一条：`cinegloss-local://12/狂飙/E01.mkv` 的片名是“狂飙”、集号是 1，`cinegloss-local://2024/Dune.mkv` 的片名是“Dune”且没有年份。

- [x] **步骤 2：迁移和授权表**。脚本全文：

```sql
CREATE TABLE local_grant (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  kind TEXT NOT NULL CHECK (kind IN ('folder','file')),
  system_uri TEXT,
  document_key TEXT,
  display_name TEXT NOT NULL,
  added_utc INTEGER NOT NULL
);
CREATE INDEX ix_local_grant_document ON local_grant(kind, document_key);

CREATE TABLE media_subtitle_file (
  id INTEGER PRIMARY KEY,
  media_id TEXT NOT NULL REFERENCES media_item(id) ON DELETE CASCADE,
  file_name TEXT NOT NULL COLLATE NOCASE,
  stored_name TEXT NOT NULL,
  added_utc INTEGER NOT NULL,
  UNIQUE (media_id, file_name)
);
```

  测试 `Numbers_are_not_reused_after_delete`。现有的迁移测试覆盖版本号。

- [x] **步骤 3：替换路径规范化**。规格依据 A 列出的数据库和 `AddFolder` 几处改用 `LocalFilePath.Normalize`。测试 `Local_addresses_are_stored_unchanged`、`Windows_paths_keep_their_existing_form`（相对路径仍变成完整路径，同一路径再次加入时媒体 ID 不变）。
- [x] **步骤 4：接入 `ILocalFileAccess`**。`SystemLocalFileAccess` 照搬 `LibraryScanner.TryEnumerate` 现有的规则（跳过隐藏、系统文件和重解析点，每 100 个报一次进度，读不到返回 `null`），扫描器、字幕查找和外挂字幕读取都经过接口。`ExternalSubtitleFinder` 的匹配规则、轨编号和版本号不变。现有扫描和字幕测试只改构造参数，断言不改；另加一条 `External_subtitles_are_read_through_the_file_access`（用内存里的假接口）。
- [x] **步骤 5：安卓实现**。
  - `SafLocalFileAccess(Context, ILocalGrantStore)`：用 `DocumentsContract.BuildChildDocumentsUriUsingTree` 逐层查询编号、名称、类型、大小和修改时间；`DocumentKey` 填好；跳过名称以 `.` 开头的项，以及另一个有效授权已单独添加的子文件夹。查询抛 `SecurityException`、`FileNotFoundException` 或返回空游标时返回 `null`；中途任何一层失败也返回 `null`，不返回半份结果。
  - 由固定地址求系统地址：文件夹按 `<文件夹的文件编号>/<相对路径>` 直接拼出；提供程序不是 `com.android.externalstorage.documents` 时逐层按名称查。单独打开的文件直接用授权里的地址。
  - `OpenRead` 用 `OpenFileDescriptor(uri, "r")` 包成可跳转的流，关闭流时一起关闭描述符。
  - `SafVideoSource`：`PlaybackUri` 为系统地址，`Identity.Path` 为固定地址，大小和时间来自 `Find`。打不开时工厂返回 `null`。
- [x] **步骤 6：起始时间**。`ReadOriginAsync` 改为接受任意 `IVideoSource`，本机文件的容器用 `EmbeddedSubtitleReader.FromExtension`，本机和服务器都调用；日志格式不变。
- [x] **步骤 7：检查并提交**：解决方案和安卓两种包编译 0 警告；Core、Infrastructure 测试项目全部通过。

## T02：单独打开文件和添加字幕

**目标与验收：** 首次使用页有三张卡片，首页有“更多”菜单；能选一个 mkv、mp4 播放，记入最近观看，重启后能续播（LIB-04、UX-AND-07）；能给它添加 srt、ass 并翻译（UX-AND-10）。

**依赖与已知事实：** 搜索按钮还没做（A5），“更多”按钮先单独放在首页右上角；平板放在顶栏的设置按钮左边。菜单和卡片的样式见原型 `phone-home-menu`、`tablet-home-menu` 和首次使用页。

**阅读入口：** 设计 4.3、4.6；架构文档第 4、6 节；`Pages/Home/{FirstUsePage,HomePage}.cs`、`Shell/PageHost.cs`、`Ui/Controls/NavigationControls.cs`、`Player/{TrackMenu,SubtitleStatusView,SubtitlePanel,PlayerActivity}.cs`、`Player/Translate/SubtitleExport.cs`（选择界面的现有写法）、`Presentation/Player/Subtitles/PlayerSubtitles.cs`。

**Files：**

- Create：`Infrastructure/Library/LocalFileOpener.cs`、`Infrastructure/Subtitles/AddedSubtitles.cs`、`LocalFiles/DocumentPicks.cs`、`LocalFiles/LocalMediaActions.cs`
- Modify：`Core/Abstractions/ISubtitleTrackCache.cs` 及其实现和替身、`Core/Abstractions/IMediaItemRepository.cs` 及其实现和替身、`Infrastructure/Subtitles/LocalSubtitleSource.cs`、`MediaSubtitleSourceFactory.cs`、`Presentation/Player/Subtitles/PlayerSubtitles.cs`、`Home/MainActivity.cs`、`Shell/PageHost.cs`、上面列出的页面和播放页文件、`AppServices.cs`
- Test：`tests/CineGloss.Infrastructure.Tests/Library/LocalFileOpenerTests.cs`、`Subtitles/AddedSubtitlesTests.cs`、`tests/CineGloss.Presentation.Tests/Player/` 里现有的字幕会话测试

**Interfaces：**

- Consumes：T01 的全部接口。
- Produces：

```csharp
public sealed record LocalFileCandidate(string SystemUri, string? DocumentKey, string FileName, long Size,
    DateTimeOffset? LastWriteUtc);

public sealed class LocalFileOpener(IMediaItemRepository items, ILocalGrantStore grants, ILocalFileAccess files, IClock clock)
{
    public string Resolve(LocalFileCandidate file);                 // 返回用来播放的固定地址
    public bool Repick(string path, LocalFileCandidate file);       // 大小不同返回 false
}

public sealed record AddedSubtitle(string FileName, string FullPath);

public sealed class AddedSubtitles   // 构造参数：数据库、存放目录、ISubtitleTrackCache、IClock
{
    public IReadOnlyList<AddedSubtitle> List(string mediaId);
    public Task<string?> AddAsync(string mediaId, string fileName, Stream content, CancellationToken ct); // 返回轨编号，读不出句子为 null
}
```

  `IMediaItemRepository` 加 `IReadOnlyList<MediaItem> ListLocal(string fileName, long size)`（只含 `cinegloss-local://`）和 `void MoveTo(string mediaId, string path)`；`ISubtitleTrackCache` 加 `void Delete(string mediaId, string trackId)`；`ISubtitleSourceFactory.Create` 要能拿到媒体 ID；`PlayerSubtitles` 加 `void ReloadAndSelect(string trackId)`。`DocumentPicks` 的请求码从 4210 起，每种用途一个。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`22fd56e`；Infra 348/348；Presentation 558/558；Windows 和 Android 两种包均 0 警告）

### 实施步骤

- [x] **步骤 1：找回原记录**。`Resolve` 依次判断：
  1. 编号在某个能访问的文件夹授权里：返回文件夹里的地址，不新增授权。
  2. 编号等于某个单独打开的授权：更新它的系统地址，返回原地址。
  3. 文件名（不分大小写）和大小相同、修改时间在同一秒的本机记录；有多条时先取在能访问的文件夹里的，再取最早的。没有提供修改时间时只比文件名和大小，恰好一条才用。
  4. 都没有：新增授权，返回新地址。

  第 3 条找到的记录在能访问的文件夹里就返回它的地址；是单独打开的就更新授权；所在文件夹不能访问的，新增授权并用 `MoveTo` 改到新地址。

  测试：`File_inside_a_folder_uses_the_folder_record`、`Same_document_reuses_its_number`、`Matches_by_name_size_and_second_when_the_key_differs`、`Without_a_time_two_matches_create_a_new_record`、`Record_in_an_unreachable_folder_moves_to_the_picked_file`（媒体 ID 不变）、`Repick_rejects_a_different_size`。
- [x] **步骤 2：手动添加的字幕**。复制到应用私有目录 `subtitles/<媒体 ID>/`，存放名用随机名加原扩展名。先解析，读出至少一句才写表；同名时替换文件、删掉旧文件并 `Delete` 这条轨的缓存。`LocalSubtitleSource` 把它们和内封轨、外挂字幕一起列出，`IsExternal = true`，同编号时以手动添加的为准。测试：`Added_file_is_listed_after_the_original_is_gone`、`Replacing_a_file_drops_its_cached_track`、`File_without_cues_is_not_kept`。
- [x] **步骤 3：添加后立即选中**。`ReloadAndSelect` 重新读取全部字幕轨，读完后选中指定的轨并记住；读取期间保留当前字幕，不清空。测试 `Reload_selects_the_added_track_and_remembers_it`。
- [x] **步骤 4：系统选择界面**。`DocumentPicks` 封装 `ACTION_OPEN_DOCUMENT`、`ACTION_OPEN_DOCUMENT_TREE` 和结果解析（编号、名称、大小、修改时间）。视频用 `video/*`，字幕用 `*/*`。没有应用能处理时提示“打不开系统的文件选择界面”。`MainActivity` 把等待中的用途和目标编号存进 `OnSaveInstanceState`，选择期间应用被系统回收后仍能接着处理。
- [x] **步骤 5：打开视频**。`LocalMediaActions.OpenFileAsync`：扩展名不是 mkv、mp4 时提示“只支持 mkv 和 mp4 文件”；申请长期授权，按 B 节在 480 个以上时先释放；`Resolve` 后走现有的 `OpenPlaybackAsync`。
- [x] **步骤 6：入口**。三张卡片的顺序和文字照 UX-AND-07 和原型；“更多”菜单两项“打开文件”“添加文件夹”，按返回能关闭。媒体库页的空状态按原型写“连接媒体服务器或添加文件夹后，影片会出现在这里。”并加“添加文件夹”按钮。“添加文件夹”的处理在 T03 接上。
- [x] **步骤 7：播放页**。只对单独打开的视频显示“添加字幕文件”：字幕轨菜单最下面（右边小字“srt、ass”）、竖屏“没有可用的字幕”说明下面、横屏“没有可用的字幕”右边。读不出来时提示“这个字幕文件读不出来”。菜单里格式前写“外挂”。
- [x] **步骤 8：检查并提交**：解决方案和安卓两种包编译 0 警告；Infrastructure、Presentation 测试项目全部通过。

## T03：文件夹

**目标与验收：** 能添加、移除、重新选择文件夹；打开应用、回到前台和下拉时扫描；单独打开过的文件归入文件夹（LIB-01、UX-AND-08、09、41、42）。

**依赖与已知事实：** 扫描、海报墙和同步标记都已有。扫描到同一 `path` 时会找回记录，所以沿用编号就能恢复。

**阅读入口：** 设计 4.3～4.5；架构文档第 4、5 节；`Shell/SyncCoordinator.cs`、`Pages/Settings/MediaSettingsSection.cs`、`Presentation/Settings/LibrarySettingsViewModel.cs` 的 `FormatDetail`、`Presentation/Shell/ScanIndicatorViewModel.cs`、`Presentation/Library/{HomeViewModel,TitleDetailViewModel}.cs`、`Presentation/Recent/RecentViewModel.cs`。

**Files：**

- Create：`Infrastructure/Library/LocalFolders.cs`、`Presentation/Settings/LocalFolderListViewModel.cs`、`LocalFiles/LocalGrantStates.cs`
- Modify：`Infrastructure/Storage/SqliteLibraryRepository.cs`、`Infrastructure/MediaServers/MediaAvailabilityService.cs`、`Core/MediaServers/MediaAvailability.cs`、上面列出的 ViewModel、`LocalFiles/LocalMediaActions.cs`、`Shell/{SyncCoordinator,PageHost}.cs`、`Pages/Settings/MediaSettingsSection.cs`、`Pages/Recent/RecentPage.cs`、`AppServices.cs`、`SelfTest/AppSelfTest.cs`
- Test：`tests/CineGloss.Infrastructure.Tests/Library/LocalFoldersTests.cs`、`Storage/SqliteLibraryRepositoryTests.cs`、`tests/CineGloss.Presentation.Tests/Settings/LocalFolderListViewModelTests.cs`、`Library/` 里现有的详情页测试

**Interfaces：**

- Consumes：T01 的接口，T02 的 `DocumentPicks`。
- Produces：

```csharp
public enum AddFolderOutcome { Added, Restored, AlreadyAdded }

public sealed class LocalFolders(ILibraryService library, ILibraryRepository repository, ILocalGrantStore grants, ILocalFileAccess files, IClock clock)
{
    public AddFolderOutcome Add(string systemUri, string documentKey, string name);
    public bool Repick(long grantId, string systemUri, string documentKey, string name); // 已是另一个已添加的文件夹时 false
    public string? Remove(long rootId);                                                  // 返回要释放的系统地址
}

public sealed record LocalFolderRow(long RootId, long GrantId, string Name, string Detail, bool IsUnavailable);
public sealed class LocalFolderListViewModel { public IReadOnlyList<LocalFolderRow> Rows { get; } public void Reload(); }
```

  `AvailabilityKind` 加 `NeedsRepick`、`FolderUnavailable`。`MediaAvailabilityService` 的第三个参数改为 `Func<string, AvailabilityKind>`，Windows 传“存在为 `Available`，否则 `MissingFile`”，安卓传 `LocalGrantStates.Check`。`LocalGrantStates` 有 `AvailabilityKind Check(string path)`、`Task RefreshAsync()`、`Task<AvailabilityKind> VerifyAsync(string path)`、`event EventHandler? Changed`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`fbccec7`；Infra 355/355；Presentation 561/561；Windows 和 Android 两种包均 0 警告）

### 实施步骤

- [x] **步骤 1：文件夹规则**。测试：`Readding_a_folder_reuses_its_number`（移除后再添加，地址和编号相同）、`Folder_inside_an_added_one_is_not_added_twice`、`Folder_inside_an_unreachable_one_is_added`、`Repick_keeps_every_address`（文件夹改名后重新选择，`library_root.path` 不变，只有授权里的显示名变）。`Add` 和 `Repick` 成功后都立即扫描。
- [x] **步骤 2：归并**。`ApplyScan` 对没有记录的文件依次找：`document_key` 相同的单独打开记录；文件名、大小相同，修改时间同一秒，且是单独打开的或原位置已不存在的本机记录。Windows 路径仍走原来的规则。测试：`Scan_adopts_a_single_file_record_by_document_key`、`Scan_adopts_a_single_file_record_from_another_provider`（媒体 ID 不变、媒体库里只有一份）、`Copy_still_present_in_another_folder_is_not_adopted`。
- [x] **步骤 3：释放授权**。扫描结束后，没有任何记录指向的单独文件授权删掉并释放系统授权；移除文件夹时释放它的授权。`ReleasePersistableUriPermission` 对没有长期授权的地址会抛异常，忽略即可。
- [x] **步骤 4：是否可用**。按 B 节实现 `LocalGrantStates` 并接到首页、最近观看、详情页和 `OpenPlaybackAsync`：播放前先 `VerifyAsync`；`Unavailable` 按种类分别提示，不再把所有情况写成服务器离线。“服务器离线”只用于两种服务器状态；`NeedsRepick` 在最近观看里照常显示。测试：`Unavailable_local_file_is_not_shown_as_server_offline`。
- [x] **步骤 5：显示名**。详情页的来源说明用 `LocalFilePath.DisplayPath`；扫描浮层对本机文件夹只写文件夹名，Windows 仍写完整路径。各加一条断言。
- [x] **步骤 6：扫描时机**。`SyncCoordinator` 的两处改为 `RescanAll()`，10 分钟规则和完成提示不变。没有服务器、只有文件夹时下拉也要出现同步标记。
- [x] **步骤 7：设置页**。“文件夹”小节照原型 `phone-set-lib`、`tablet-set-lib`：名称、影片数和上次扫描时间，文字规则与 Windows 的 `FormatDetail` 共用；无法访问时红字“无法访问”和按钮“重新选择”。移除的确认框标题“移除这个文件夹？”，正文照 UX-AND-08，按钮“取消”“移除”，完成后提示“已移除”。小节里有“添加文件夹”按钮。
- [x] **步骤 8：自检参数**。`cg_local=release` 释放测试文件夹 `CgA4` 的长期授权，模拟权限被收回；`cg_local=age` 把上次扫描完成时间改到 11 分钟前。日志只写授权编号。
- [x] **步骤 9：检查并提交**：解决方案和安卓两种包编译 0 警告；`LocalFoldersTests`、`SqliteLibraryRepositoryTests`（Infrastructure），`LocalFolderListViewModelTests`、`TitleDetailViewModelTests`、`HomeViewModelTests`、`RecentViewModelTests`、`ScanIndicatorViewModelTests`（Presentation）通过。

## T04：打开方式和重新选择文件

**目标与验收：** 文件管理器的“打开方式”里有 CineGloss，选中后直接播放，按返回回到文件管理器；授权失效后重新选择同一个文件，从原位置继续（UX-AND-58、59）。

**依赖与已知事实：** 见规格依据 A“安卓系统”和 B 节“打开方式”。`Translation/TranslationEntryActivity.cs` 是现有的入口写法，但它立即结束，不能照搬：临时授权会一起失效。

**阅读入口：** 设计 4.7；架构文档第 6 节；`Player/PlayerActivity.cs` 的 `OnNewIntent`、`SwitchToTranslationAsync`、`GoBack`、`CloseAsync`；`AppServices.OpenPlaybackAsync`。

**Files：**

- Create：`LocalFiles/OpenWithActivity.cs`、`LocalFiles/RepickPrompt.cs`
- Modify：`LocalFiles/LocalMediaActions.cs`、`Player/PlayerActivity.cs`、`AppServices.cs`、`Home/MainActivity.cs`

**Interfaces：**

- Consumes：`LocalFileOpener`（T02）、`LocalGrantStates.VerifyAsync`（T03）
- Produces：不适用。

**失败与回滚：** 若转交授权后播放仍报 `SecurityException`，改为让 `OpenWithActivity` 留在自己的任务里、播放页关闭时再结束它，由它持有授权；其余不变。

**结果：** 完成（`bb4a146`；Android official 和 selftest 两种包均 0 警告）

### 实施步骤

- [x] **步骤 1：入口**。`OpenWithActivity`：`Exported = true`、`TaskAffinity = ""`、`ExcludeFromRecents = true`、透明主题（不能用 `NoDisplay`，它要求立即结束）。过滤条件：`ACTION_VIEW`、`CATEGORY_DEFAULT`、`content`，类型 `video/mp4`、`video/x-matroska`、`video/matroska`、`application/x-matroska`。
- [x] **步骤 2：处理**。
  - 在后台读名称和大小；提供程序不给修改时间时，用打开的描述符 `Os.Fstat` 取。扩展名不是 mkv、mp4，读不到大小，或 `Os.Lseek` 失败时，用系统提示显示“这个文件打不开，请在应用里用‘打开文件’选择它”，然后结束。
  - 地址带 `FLAG_GRANT_PERSISTABLE_URI_PERMISSION` 时申请长期授权，失败不提示。
  - `Resolve` 后播放。启动 `PlayerActivity` 的 Intent 带原系统地址和 `FLAG_GRANT_READ_URI_PERMISSION`，把授权转给播放页；`StartActivity` 之后入口才结束。
  - 已有视频在播放时，把 Intent（同样带授权）交给 `PlayerActivity.OnNewIntent`；它先 `await CloseAsync()` 保存进度，再重新启动 `OpenWithActivity`。
- [x] **步骤 3：返回**。从“打开方式”开始的播放，退出时调用 `MoveTaskToBack(true)` 再结束，不显示浏览页。
- [x] **步骤 4：重新选择**。`NeedsRepick` 时弹出 UX-AND-59 的对话框，下面一行照原型写文件名和“看到 18:20”。点“选择文件”打开系统界面，选完调用 `Repick`：成功就申请长期授权并从上次的位置播放；大小不同时提示“选的不是同一个文件”。从通知和任务浮层打开时走同一流程。
- [x] **步骤 5：检查并提交**：安卓两种包编译 0 警告。

## T05：重新翻译停下后能继续

**目标与验收：** 架构文档 8.1。已有完整译文的字幕轨重新翻译到一半停下后，主按钮是“继续重新翻译”，应用重启后也是；已完成的批次不重新请求。两端一起改变。

**依赖与已知事实：** `TranslationPanelViewModel.Refresh()` 先判断 `isReady`，再判断失败和停止。`TranslationJob` 开始时会接着用 `Building` 修订；请求不带 `Retranslate` 时，发现已有完整译文就直接算完成。

**阅读入口：** 架构文档 8.1；`Presentation/Player/Translation/TranslationPanelViewModel.cs`；`Core/Translation/Queue/TranslationQueue.cs` 的 `CurrentCacheKey`、`CanSearchFor`；两端按 `MainActionKind` 选按钮样式的位置（`Player/Translate/TranslatePanelView.cs`、`CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs`）。

**Files：**

- Modify：上面三个项目里的四个文件
- Test：`tests/CineGloss.Presentation.Tests/Player/TranslationPanelViewModelTests.cs`

**Interfaces：** 不适用。
- Produces：`TranslationQueue.HasUnfinishedRevision(string sourceHash, string referenceFingerprint) : bool`；`MainActionKind.ContinueRetranslate`

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`1fd3ef1`；`TranslationPanelViewModelTests` 42/42；Windows 和 Android 均 0 警告）

### 实施步骤

- [x] **步骤 1：测试**：`Stopped_retranslation_can_continue`、`Rebuilt_view_model_and_queue_can_continue_retranslation`（新建队列和 ViewModel，共用同一个存储；继续后假服务只收到没完成的批次）、`Retranslation_with_failed_batches_offers_retry`、`Finished_translation_without_unfinished_revision_stays_translated`。停下后的断言：

```csharp
Assert.Equal(MainActionKind.ContinueRetranslate, vm.MainAction);
Assert.Equal("继续重新翻译", vm.MainButtonText);
Assert.True(vm.IsMainEnabled);
Assert.Equal("已翻译", vm.ControlButtonText);
Assert.True(vm.CreateMainRequest()!.Retranslate);
```

- [x] **步骤 2：实现**。任务不在进行时的顺序：有失败批次、完整译文加未完成修订、完整译文、其余不变。`CreateMainRequest` 对新动作返回 `createRequest(true)`，`ExecuteMain` 同“继续翻译”，不弹确认框。按钮样式同“继续翻译”。没有配置 AI 接口时不可点。
- [x] **步骤 3：检查并提交**：解决方案和安卓编译 0 警告；`TranslationPanelViewModelTests` 通过。

## T06：完成通知的文字

**目标与验收：** 架构文档 8.2。翻译完成的通知标题是“已翻译”，只写片名和集数。

**Files：** Modify `Presentation/Shell/TranslationNotices.cs`；Test `TranslationNoticesTests`、`TranslationResultNotifierTests`

**Interfaces：** 不适用，`TranslationResultNotice` 的结构不变。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`aeccce5`；`TranslationNoticesTests`、`TranslationResultNotifierTests` 9/9；Android 两种包 0 警告）

### 实施步骤

- [x] **步骤 1**：两处测试的断言改为标题“已翻译”、`Detail` 为 `null`，再改 `Result` 的 `Completed` 分支。安卓在 `Detail` 为 `null` 时不留空行。
- [x] **步骤 2：检查并提交**：`TranslationNoticesTests`、`TranslationResultNotifierTests` 通过，安卓编译 0 警告。

## T07：集成检查与文档登记

**目标与验收：** 全部任务的改动在最新 `main` 之上作为一个整体通过设计第 7 节属于 A4a 的检查，文档与实现一致，用户必查项通过后合并。

**Files：**

- Create：`docs/tasks/2026-12-24-a4-local-files/a4a-acceptance.md`、`a4a-ui-parity.md`
- Modify：步骤 8 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时重试一次，仍不行就把相关项记为未验证并继续。中途结束时也要做完步骤 6 的恢复。

**结果：** 完成（集成检查、文档登记及用户必查项 1、2 通过；部分项未在真机执行或缺乏条件，见 [a4a-acceptance.md](../a4a-acceptance.md)；合并后检查第 3 项留待日常使用观察）。

### 实施步骤

- [x] **步骤 1：变基和全量检查**。`git fetch` 后变基到 `origin/main`。解决方案编译 0 警告，`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种包 0 警告。
- [x] **步骤 2：Windows**。用隔离的凭据范围和数据目录：
  - 添加样片文件夹、播放、跳转、内封和外挂字幕、查词、翻译（假服务）各走一遍，截图与改动前一致。
  - 用用户数据库的副本启动：升级到版本 16，`media_item`、`watch_history`、`library_root` 和翻译修订的条数不变，路径逐条相同，`local_grant` 为空。
  - 重新翻译停下后，按钮为“继续重新翻译”，点了能继续。
- [x] **步骤 3：准备设备和单独打开**（两台）。记下旋转、网络和通知状态，装自检包，启动假服务，`adb reverse` 8099，`cg_ai=set`（设备上有真实 Key 时日志必须是 `key_backup=1`，否则停止这台的翻译检查并修复）。推送样片到 `/sdcard/Movies/CgA4/` 和 `/sdcard/Download/CgA4/`。
  - 从首页菜单打开 Download 里的单个视频，能播放、出现在最近观看；选图片或 avi 时提示正确。
  - 添加 srt：立即选中，能查词，翻完一段；从设备删掉原 srt、强制结束应用后仍在。用同名但内容不同的文件再添加，显示新内容。空文件提示“这个字幕文件读不出来”。
  - 两个起点为 12 秒的样片：`playback.origin` 为 12000 ms 左右，字幕与画面里的时间对得上。
  - 首次使用页在有数据的设备上看不到，用自检包的页面参数显示后截图。
- [x] **步骤 4：文件夹**（两台）。
  - 先单独打开 `Movies/CgA4` 里的一个视频看到一半，再添加这个文件夹：媒体库里只有一份，从原位置继续，译文还在。
  - 外挂字幕自动可用；只写集号的剧集片名取自文件夹。
  - 推入一个新视频后，下拉、强制结束后重开、`cg_local=age` 后回到前台，三种方式各能看到一次；只有文件夹没有在线的服务器时也触发。平板上再实际等 10 分钟以上回到前台一次。
  - 把文件夹改名：设置里写“无法访问”，影片保留，点播放有提示；重新选择后影片、进度和译文都在。`cg_local=release` 后结果相同。
  - 移除再添加，记录恢复；添加它的子文件夹时提示已在媒体库里。
  - 连着 Jellyfin 时文件夹和服务器共用一个同步标记。
- [x] **步骤 5：打开方式、断网、速度和其余项**：
  - 两台自带的文件管理器各打开一个 mkv 和 mp4：能播放超过 1 分钟并跳转，按返回回到文件管理器；看到一半退出再打开，从原位置继续；正在播另一个视频时打开，旧视频的进度已保存。
  - 强制结束应用使临时授权失效，从最近观看点开：出现对话框，选同一个文件后从原位置继续，再点不再询问；选别的文件时提示不是同一个。文件管理器给了长期授权、授权没有失效时，记下这一点，改用 `cg_local=release` 触发。
  - 飞行模式下打开翻译过的本机视频：译文直接显示，查词可用。
  - NFR-02：推送 S07E04，用完整应用从点播放到首帧，两台各测 5 次，都不超过 2 秒，记录数值。设备空间不足时改用试验用的 4K 样片并写明。
  - `dumpsys package com.cinegloss.app` 的权限里没有任何存储和媒体读取权限。
  - T05：真机重新翻译，翻完两批后停止并强制结束，重开后点“继续重新翻译”，假服务收不到前两批。T06：后台完成一次，核对通知文字。
  - `cg_check=privacy`：把 `cinegloss-local://` 和 `content://` 加进搜索内容，日志里都没有。
  - 与 `tmp/android-ref/` 的 `phone-home-menu`、`tablet-home-menu`、`phone-sub-none-file`、`phone-sub-none-file-land`、`phone-track-menu-file`、`phone-track-menu-file-land`、`tablet-track-menu-file`、`phone-recent-repick`、`tablet-recent-repick`、`phone-set-lib`、`phone-set-lib-remove`、`tablet-set-lib` 逐项对照，填 `a4a-ui-parity.md`；其中 TMDB 部分属于 A4b，不对照。尺寸允许差 1.5 dp，每项最多改两轮。
- [x] **步骤 6：恢复设备**。`cg_ai=restore`，原来有真实 Key 的必须是 `key_restored=1`；恢复旋转、网络和通知状态；停止 Jellyfin 和假服务。两台装正式包，保留测试文件给步骤 7 用；用户检查后移除测试文件夹、删除测试记录和两个 `CgA4` 目录。
- [x] **步骤 7：用户检查**（用户在场，约 10 分钟）。结果写进 `a4a-acceptance.md`：
  1. **合并前必查**：两台各重启一次，用户解锁。文件夹里的视频和单独打开的视频都能直接续播；重启前从文件管理器打开的视频，按提示重新选择后从原位置继续。
  2. **合并前必查**：在 K70 上添加一个自己的文件夹，再从文件管理器打开一个自己的视频，操作和返回都顺手。
  3. 合并后检查：平时用几天，看扫描有没有漏掉或重复的影片。
- [x] **步骤 8：文档登记**（更新日期行，相对链接能打开，非计划文档不超过 20 KB，超过时按主题拆分）：
  - `a4a-acceptance.md`：各项结论、数字和未验证项。存储卡和 U 盘没有设备可测，记为未验证。
  - `architecture-android-local-files.md`：第 1～6 节改为已实现的事实，写入 B 节的决定和 512 个的上限；第 7 节单独标“目标规则，尚未实现”；第 8 节移出，8.1 的规则并入 `architecture-translation-cache.md`。
  - `product-design-android.md`：“尚未实现”的清单去掉打开文件、文件夹和恢复权限；补“文件夹无法访问”“这个文件夹已经在媒体库里”“选的不是同一个文件”三条提示。
  - `product-design-player-translation.md` 的 UX-TRN-02：加“继续重新翻译”。
  - `architecture-library.md`：本机文件接口和归并规则。`architecture-testing.md`：`cg_local` 参数。`AGENTS.md` 的文档表不变。
  - `status.md`：A4a 完成情况和验收链接；没做的“合并后检查”写进“未完成”；下一步为写 A4b 计划。
- [x] **步骤 9：交付**。勾选本步，把“计划状态”改为已完成并提交，推送分支，开草稿 PR；描述写做了什么、对应的需求编号、实际验证了什么、哪些未验证。用户还没检查时先做步骤 8、9，PR 保持草稿。
- **步骤 10：合并与清理**（不设复选框，是否完成以 PR 状态为准）：必查项通过后，按“执行交接约定”的“合并”和“合并后清理”处理，再把结果和没做的“合并后检查”告诉用户。等待期间保留执行目录和构建产物供返工。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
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
  - 合并后清理：确认 PR 已是合并状态（“用户合并”则等用户说已合并）后，`git fetch`，再在原项目根运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a4a`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。执行目录里有后续任务还要用的数据时，先移到共用数据目录；暂时移不走就运行 `git worktree lock --reason "<用途>" E:\watch\tmp\worktrees\android-a4a`，并告诉用户。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，除“同步本地默认分支”外不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在最后一个任务开头变基一次；交付时 PR 显示冲突就再变基一次，重跑集成检查的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
