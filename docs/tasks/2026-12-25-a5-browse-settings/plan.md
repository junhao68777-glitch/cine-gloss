# A5 浏览与设置补齐实施计划

> 面向未参与本次会话的实施者。写完计划不自动执行；用户要求“按计划执行”后，先读“执行授权”和“执行交接约定”，再从第一个任务连续做到最后一个。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。

**目标：** 安卓版补齐搜索、删除观看记录、同步浮层、完整的详情页、保持位置、译文缓存管理和减少动画；删掉的服务器观看记录在两端都不会因为同步又回来；顺带修好 A4 补测发现的问题。

**架构：** 删除规则放在共享层：新表记下删除时间，由 `ProgressConflictResolver` 判断要不要采用服务器的记录。搜索、详情、缓存直接用现有的共享视图模型，只加安卓界面。返回时照旧重建页面，位置存在 `NavigationStack` 的每一条记录里，按影片或段落定位，不按像素。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载；SQLite；xUnit。不新增依赖。

**规格：**

- [A5 设计](design.md) 第 3 节（规则）和第 5 节（验收）。
- [product-design-android.md](../../product-design/product-design-android.md) UX-AND-01、02、04、05、40、41、61、62 和设置表的“缓存”行。
- [product-design.md](../../product-design/product-design.md) UX-BRW-09、10、12；[product-design-settings.md](../../product-design/product-design-settings.md) UX-SET-04、05。
- [architecture-sources-sync.md](../../architecture/architecture-sources-sync.md) 第 2.2～2.4 节。
- [roadmap-android.md](../../roadmap/roadmap-android.md) 的 A5 一节。
- 原型 [android.html](../../product-design/prototypes/android.html)，用户已定稿。
- A4 补测结果：[a4-retest.md](../2026-12-24-a4-local-files/a4-retest.md)。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a5`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a5/browse-settings`；基线：`eebdaad`

**合并方式：** 检查后合并。必查项：T07 步骤 8 第 1、2 项。合并方法：squash。

**本计划：** `E:\watch\docs\tasks\2026-12-25-a5-browse-settings\plan.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-25 13:35（UTC+08:00）

**计划状态：** 已完成（2026-12-25，ef1f491）

## 需要用户在场的两次

1. T07 步骤 3 开始前：两台设备连上电脑并解锁；设备上测试 Jellyfin 或 Emby 显示“登录已失效”时，由用户重新登录。
2. T07 步骤 8，约 10 分钟：看观感和滑动手感。

## 规格依据

### A. 规划时核实的事实（2026-12-25，`origin/main` 为 `eebdaad`）

**原目录里有还没入库的改动**，本计划以它们为前提（T01 步骤 1 处理）：

- 修改：`docs/architecture/architecture-sources-sync.md`、`docs/product-design/{product-design,product-design-android}.md`、`docs/product-design/prototypes/android.html`、`docs/requirements/requirements.md`、`docs/roadmap/{roadmap,roadmap-android,roadmap-android-coverage}.md`、`docs/status.md`、`scripts/android/Export-PrototypeShots.ps1`、`source/CineGloss.App.Android/LocalFiles/SafLocalFileAccess.cs`、`source/CineGloss.App.Android/SelfTest/TmdbSelfTest.cs`。
- 新增：`docs/roadmap/roadmap-android-a0-a3.md`、`docs/tasks/2026-12-24-a4-local-files/a4-retest.md`、`docs/tasks/2026-12-25-a5-browse-settings/{design,plan}.md`。

**观看记录和同步**

- `MediaServerSyncService.SyncAsync` 先对 `applied.Progress` 逐条调用 `ProgressConflictResolver.Resolve(history.Find, repository.GetPushedUtc, UserData)`，再 `pending.ReplayAsync`。本机没有记录时 `pushed_utc` 也没有（它是 `watch_history` 的列），结果总是采用服务器的。
- `ServerPlaybackReporter.ReplayCoreAsync` 一次取出全部待补发的行再逐条发送；发送失败时才 `SavePending`，比退出播放晚几秒到十几秒。所以只在删除那一刻清掉待补发的行不够：正在补发的一条和随后才写入的一条都会让记录回来。
- `SqliteDatabase` 打开连接时已开 `foreign_keys`。最新迁移是 `0016_local_files.sql`，`SqliteMigratorTests` 按文件数核对版本。
- `IWatchHistoryRepository` 的实现和调用：`SqliteWatchHistoryRepository`；`RecentViewModel`；`SelfTest/WatchHistorySeed.cs`；测试替身在 `tests/CineGloss.Presentation.Tests` 的 `Fakes/HistoryFakes.cs`、`Library/HomeViewModelTests.cs`、`Recent/RecentViewModelTests.cs`。

**安卓页面**

- `PageHost.ShowCurrent` 每次导航和返回都新建页面和视图模型；`NavigationStack` 只存 `PageRequest`。播放页是另一个 Activity，从它返回时页面没有重建，但 `Reload` 会重画：`HomePage` 的横向列表会回到开头，`TitleDetailPage` 恢复像素位置。
- `PosterWallPage` 的列表每一项是一行影片，手机 3 列，平板竖屏 4 列、横屏 7 列。
- 旋转时，系统先按新宽度重排，`PageHost.OnSizeChanged` 再 `Post` 一次 `SetViewport`。等到 `SetViewport` 才读位置，`ScrollView` 里的内容可能已经移位。
- `TitleDetailViewModel` 已有 `Cast`、`Facts`、`FileCells`、`Files`，安卓没有显示。`Files` 已按“两个以上本地文件且没有服务器来源”过滤。`Facts` 里多个人名用换行分隔。
- `TitleFacts.Build` 总是写“TMDB 评分”；`LibraryTitleDetail.IsServerSource` 可区分来源。
- `SearchViewModel`（上限 20 条）、`CacheSettingsViewModel` 都在共享项目，安卓没有注册；`ITranslationCacheMaintenance` 已注册。Windows 的注册写法在 `App.Windows/AppServices.cs` 第 215～224 行。
- `CacheSettingsViewModel.DeleteAsync` 内部在后台继续并直接 `Reload()`；`queue.Forget` 只有队列里有这条任务时才通知，所以删除后要另外清 `TranslationStatusCache`。
- `ScanIndicatorViewModel.FolderStatusText` 是静态方法，Windows 的 `LibrarySettingsViewModel` 也用它。
- 同步浮层现在是居中的 `Dialog`（`PageHost.ShowProgress`）；`TranslationTasksPopover` 是要沿用的样式。
- `Toast.Show` 每次都排一个 2.5 秒后隐藏的任务且不取消旧的，前一条的任务会提前藏掉后一条。

**动画**

- 系统“移除动画”把 `animator_duration_scale` 设为 0。`View.Animate()` 和 `ValueAnimator` 随之立即结束，不用处理；不受它影响的有：首页 9 秒的定时轮换、`SubtitleList` 用的 `LinearSmoothScroller`。`SkeletonBlock` 的光带在每次动画结束时重新开始，0 倍时会不停地空转。`TranslateButton`、`TranslationTasksBadge` 的无限闪烁在 0 倍时停在哪一帧没有核实。

**A4 补测发现、归本计划修的问题**

- “登录已失效”横幅盖住海报墙的标题和排序按钮，点排序会误开重新登录；手机详情页上它和返回按钮在同一位置。
- 添加已在媒体库里的子文件夹时，“这个文件夹已经在媒体库里”立刻被同步的“已同步”盖掉。
- 音轨显示成 `und · AUDIO/MP4A-LATM 2.0`：`Media3Tracks` 把 MIME 当编码名传，而 `AudioTrackLabel` 按 mpv 的编码名显示；`ContainerTracks` 里已有换算表。
- 平板竖屏的字幕菜单贴着屏幕右边。

**设备**

- 设备经 `adb reverse` 用 `localhost` 访问测试服务器和假服务，飞行模式断不开它们。要模拟断网，用 `adb reverse --remove tcp:8096`，恢复时重新转发。
- 手机的 `transition_animation_scale` 和 `window_animation_scale` 本来就是 0，`animator_duration_scale` 是 1；平板三项分别是 1、1、没有值。测完按原值恢复，没有值的用 `settings delete`。

### B. 本计划的细化决定

- 删除时间只记给当时有观看记录或待补发进度的服务器影片。断开服务器时随影片一起删除。
- 判断顺序：先看删除时间，再照第 2.2 节现有规则。待补发的进度，记录时间不晚于删除时间的不写入；逐条补发前确认那一行还在。
- 位置包含：海报墙的排序、详情页选中的季、首页各横向列表的位置、搜索的文字和结果位置。
- 影片已被移除时，停在原来序号处的那一部；超出末尾时停在最后一部。
- 横幅：海报墙和最近观看的内容整体下移，让出横幅的高度；首页仍浮在大图上；手机详情页放到返回按钮下面。
- 同步结束的提示要等当前提示显示完，再显示；其他提示照旧立即替换。
- 没有片名和语言的音轨写“音轨 n”，n 是它在音轨里的序号，从 1 开始；语言 `und` 当作没有。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`Shell/`、`SelfTest/`、`LocalFiles/` 开头的路径，不另注明时都在 `source/CineGloss.App.Android/` 下。`Core/`、`Infrastructure/`、`Presentation/`、`App.Windows/` 指 `source/CineGloss.Core/` 等项目，`tests/` 指 `source/tests/`。
- Windows 只有三处可见变化：清空确认框的文字、删除规则、“评分”的名称。
- 删除观看记录时不向服务器发任何请求。
- 共享项目不引用安卓或 Windows API。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。
- 日志不写视频名、文件夹名、搜索词、Key、令牌、服务器地址、设备序列号，只写媒体 ID、数量、耗时和错误类型。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），与产品设计文档或 B 节不同时以后两者为准。文案逐字照抄。可点的控件都要有无障碍名称，触摸高度不小于 48 dp（原型写明 40 的除外）。
- 检查分工照 `AGENTS.md`：命令、日志、截图或测量能判断的由执行者完成；已在原型里定稿的样式由执行者对照截图。自动检查只用假服务和测试 Key；真实的 Key 不读取、不输出、不代填。
- 允许写入：执行目录内的 `source/`、`scripts/android/`、`docs/`、`tmp/`。仓库外只有 `E:\watch\tmp\deps\`、`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据、`E:\tools\cinegloss-android\` 里的 NuGet、Maven 缓存和 `temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的位置、执行授权和交接约定写明的操作除外）；修改 `D:\迅雷云盘` 里的文件或把它们复制进项目；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。提交和 PR 不加 AI 署名。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`、`./scripts/Build-Dict.ps1`（预期 `dict: cached`）、`./scripts/android/New-DictAsset.ps1`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个 PowerShell 进程里运行。
  - Windows 样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`；安卓样片：`./scripts/android/New-A2Samples.ps1 -OutDir tmp/a5-samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：无新增。测试服务器在已锁定的 `E:\watch\tmp\worktrees\android-a1a`；在那个目录运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin|Emby|StopJellyfin`，占 `localhost:8096`，脚本会给两台设备设好转发。`-Target Emby` 要求已有防火墙规则“CineGloss test servers 8096”，没有时退出码为 3，这时不新建规则，Emby 相关项记为未验证。脚本没有停止 Emby 的参数：切回 `-Target Jellyfin` 会停掉它，再用 `StopJellyfin`。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接。
- 磁盘：E 盘规划时约剩 11 GB。开始构建前少于 8 GB 时，先删执行目录里可重新生成的构建产物，再删 `E:\watch\tmp\a4c\`（A4 补测的构建输出），不删别处的文件。
- 构建命令（都要求 0 警告）：
  - 共享和 Windows：`dotnet build source/CineGloss.slnx -c Release`；按测试类运行 `dotnet test --project source/tests/<项目> -c Release --no-build --filter-class "*<类名>" "*<类名>"`。
  - 安卓：`dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a5/official`；自检包加 `-p:CineGlossSelfTest=true` 并改为 `tmp/a5/selftest`。两种包不能共用输出目录。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和本任务列出的测试类；整个测试项目、全量测试和上机检查集中在 T07，每项失败后修复并只重跑这一项。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、移入本计划文件、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布（只有 `v*` 标签触发）。
- 原目录的未入库改动：按 T01 步骤 1 复制进执行目录。PR 合并后，对“规格依据 A”列出的文件逐个比较原目录的内容和 T01 提交里的内容：完全相同的才在原目录还原（已跟踪的用 `git restore -- <路径>`，新增的删除），好让本地 `main` 能快进；有任何不同就保留，并告诉用户。清单以外的文件不动。
- 允许的操作：
  - 在全局约束列出的位置读写、删除本计划产生的文件；NuGet、Maven 还原；依赖和词典脚本；用 `t10-switch.ps1` 切换和停止测试服务器；启停本计划的 `Slow-Chat.cs`（8099）和 `Fake-Tmdb.cs`（8098）。
  - 修改完成对应任务所必需的接线文件；原清单外的改动补进该任务的 Files，并在“结果”里用一句话说明原因。
  - 自检期间，应用在自己的加密存储里暂存并放回用户的真实 AI Key、TMDB Key（`cg_ai`、`cg_tmdb` 的 `set` 和 `restore`）。结束时删除测试模型 `slow-chat` 生成的译文和请求记录，以及假 TMDB 写入的资料。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input`、`cmd connectivity airplane-mode enable|disable`、`settings` 读写 `accelerometer_rotation`、`user_rotation` 和三个动画倍数。测完恢复原值；锁屏密码由用户输入。
  - 在设备的 `/sdcard/Movies/CgA4b/`、`/sdcard/Movies/CgA5/`、`/sdcard/Download/CgA4b/` 和应用自己的外部文件目录里新建、改名、拉取、删除测试文件；测完删除这些目录，并在应用里移除对应的文件夹。设备上的其他文件不动。
  - 在应用里播放、删除测试 Jellyfin、Emby 和测试文件夹里影片的观看记录。“全部清空”只在平板上做，并且先确认列表里只有测试影片；有别的记录就不点“清空”，改由单元测试和 Windows 检查覆盖，如实登记。
  - 在 Windows 上用 `Start-App.ps1 -TestInput` 和 `Invoke-AppWindow.ps1 -ProcessId` 后台操作自己启动的应用，数据目录为执行目录的 `tmp/appdata`。启动前必须设 `$env:CINEGLOSS_CREDENTIAL_SCOPE='a5-test'`，否则会覆盖用户真实的 Key。旧数据库升级用自己造的数据库，不用用户的。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 等用户连接设备、解锁或登录不算停下，先做不需要它的项。
- 其他失败：按“执行交接约定”的“失败处理”办，不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 删除时正在补发，或删除后才写入失败的进度 | 记录不回来，服务器进度不变 | T02 测试 `Pending_saved_after_deletion_is_ignored`、`Replay_skips_rows_deleted_meanwhile` |
| 旋转时先重排、后读位置 | 原来的影片仍在屏幕内 | T05 步骤 3；T07 步骤 5 |
| 删除译文后各页仍显示“已翻译” | 立即显示未翻译 | T06 步骤 1；T07 步骤 6 |
| 删除等待停止翻译时离开设置页 | 删除照常完成，不崩溃 | T06 步骤 2；T07 步骤 6 |
| 手机窄屏同时有同步、翻译、搜索和更多 | 四个按钮都完整可见 | T03 步骤 3；T07 步骤 4 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `Infrastructure/Storage/Migrations/0017_history_deletion.sql` | 删除时间表 | T02 |
| `Core/MediaServers/ProgressConflictResolver.cs` | 要不要采用服务器的记录 | T02 |
| `Shell/AnchoredPopover.cs` | 右上角浮层的共用外框 | T03 |
| `Shell/ScanSourcesPopover.cs` | 同步状态浮层 | T03 |
| `Pages/Search/SearchPage.cs` | 搜索 | T03 |
| `Ui/Controls/DetailControls.cs` | 演员、资料、文件三种控件 | T04 |
| `Presentation/Navigation/PageState.cs` | 每条导航记录里的位置，以及按影片找位置的规则 | T05 |
| `Pages/Settings/CacheSection.cs` | 缓存组 | T06 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 写入边界 |
| --- | --- | --- | --- |
| T01 | 未入库改动入库；A4 补测发现的四个问题修好 | 无 | `Shell/`、`Player/TrackMenu.cs`、`Playback/Media3Tracks.cs`、`Ui/Controls/`、音轨标签 |
| T02 | 两端的删除和清空 | T01 | Core、Infrastructure、`Presentation/Recent/`、两端最近观看页 |
| T03 | 搜索和同步浮层 | T01 | `Shell/`、`Pages/Search/`、`Pages/Library/`、导航控件 |
| T04 | 完整的详情页 | T01 | `Pages/Detail/`、`Ui/Controls/`、`TitleFacts` |
| T05 | 保持位置 | T03、T04 | `Presentation/Navigation/`、`PageHost`、四个浏览页、搜索页 |
| T06 | 缓存管理和减少动画 | T01 | `Pages/Settings/`、`AppServices.cs`、动画调用处 |
| T07 | 集成检查与文档登记 | 全部 | 文档；检查中发现问题的源码 |

## T01：入库已有改动，修 A4 补测发现的问题

**目标与验收：** A5 的规格、原型和补测时的三处修复（`SafLocalFileAccess` 两处、`TmdbSelfTest` 一处）进入任务分支；横幅不再挡住按钮，提示不再互相覆盖，音轨文字可读，平板竖屏菜单与屏幕边缘有间距。

**依赖与已知事实：** 见规格依据 A“A4 补测发现”。`SafLocalFileAccess` 的修复已在平板上验证过：文件管理器打开的文件不见后会要求重新选择，选对文件能从原位置继续。

**阅读入口：** `Shell/PageHost.cs` 的 `PlaceContent`、`RefreshIndicators`、`OnSyncCompleted`；`Ui/Controls/OverlayControls.cs` 的 `Toast`；`Player/TrackMenu.cs` 的弹出位置；`Playback/Media3Tracks.cs`；`Core/Library/ContainerTracks.cs`；`Presentation/Text/AudioTrackLabel.cs`；`Presentation/Player/PlayerViewModel.cs` 第 345 行附近。

**Files：**

- Modify：上列各文件；`Home/MainActivity.cs` 和 `SelfTest/`（`cg_server`）
- Test：`tests/CineGloss.Presentation.Tests/Text/TextFormatTests.cs`、`tests/CineGloss.Core.Tests/Library/ContainerTracksTests.cs`

**Interfaces：**

- Consumes：不适用。
- Produces：

```csharp
public static string? ContainerTracks.AudioCodecName(string? mimeType);             // 现有换算表改为公开
public static string AudioTrackLabel.Name(MediaTrack track, int? ordinal = null);   // "und" 当作没有语言；没有片名和语言时用 ordinal ?? Id
public void Toast.ShowWhenIdle(string value);   // 当前提示显示完再显示；只保留最新一条等待的
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（f857298）：解决方案和安卓两种包 0 警告；TextFormatTests 8 项、ContainerTracksTests 19 项通过

### 实施步骤

- [x] **步骤 1：入库已有改动**。`origin/main` 已包含“规格依据 A”清单里的内容时跳过。否则把清单里的文件从原目录原样复制到执行目录的同一路径，核对执行目录 `git status` 只多出这些文件，单独提交一次。
- [x] **步骤 2：横幅**。按 B 节让出高度：横幅可见时，传给海报墙和最近观看的 `topInset` 加上横幅实际高度和 8 dp；手机详情页的横幅上边距加上返回按钮的高度。横幅高度变化时重新布局。自检包加 `cg_server=expire|restore`：只在内存里把测试服务器（地址为 `localhost`）的状态改成登录失效或改回，不动保存的登录。
- [x] **步骤 3：提示**。`Toast` 只保留一个隐藏任务，新提示取消旧任务；同步结束改用 `ShowWhenIdle`。
- [x] **步骤 4：音轨文字**。`Media3Tracks` 的音轨用 `AudioCodecName` 传编码名，字幕轨仍传 MIME（`AssPlayback` 等按它判断）；改之前搜一遍 `MediaTrack.Codec` 的读取处，确认没有别处要音轨的 MIME。`PlayerViewModel` 传入序号。测试加两行：`und` + `aac` + 2 声道、序号 1 得到“音轨 1 · AAC 2.0”；`en` + `eac3` + 6 声道仍是“en · E-AC3 5.1”。
- [x] **步骤 5：字幕菜单**。不是底部弹出的那种，左右都与屏幕边缘至少留 12 dp。
- [x] **步骤 6：检查并提交**：解决方案和安卓两种包编译 0 警告；`TextFormatTests`、`ContainerTracksTests` 通过。

## T02：删除观看记录

**目标与验收：** 两端都能删除单条和全部清空；服务器影片只在本机删除，同步后不再出现，在别处又看过后重新出现（PLY-10、UX-AND-04、UX-BRW-09）。

**依赖与已知事实：** T01；规格依据 A“观看记录和同步”、B 节前两条。

**阅读入口：** `Infrastructure/MediaServers/{MediaServerSyncService,ServerPlaybackReporter}.cs`、`Infrastructure/Storage/{SqliteWatchHistoryRepository,SqliteMediaServerRepository}.cs`、`Presentation/Recent/RecentViewModel.cs`、`App.Windows/Pages/RecentPage.xaml.cs`、`Pages/Recent/RecentPage.cs`、`Pages/Settings/SettingsPage.cs` 的 `ShowRemoveFolder`（确认框写法）；原型 `phone-recent`、`phone-recent-clear`、`tablet-recent-clear`。

**Files：**

- Create：`Infrastructure/Storage/Migrations/0017_history_deletion.sql`
- Modify：阅读入口列出的文件（`SettingsPage` 除外）、`Core/Abstractions/IWatchHistoryRepository.cs`、`Core/MediaServers/{ProgressConflictResolver,IMediaServerRepository}.cs`、`App.Windows/AppServices.cs`、`Shell/PageHost.cs`、`SelfTest/WatchHistorySeed.cs`
- Test：`MediaServerRulesTests`（Core.Tests）；`SqliteWatchHistoryRepositoryTests`、`SqliteMediaServerRepositoryTests`、`MediaServerSyncServiceTests`、`ServerPlaybackReporterTests`、`SqliteMigratorTests`（Infrastructure.Tests）；`RecentViewModelTests`（Presentation.Tests）；规格依据 A 列出的三处替身

**Interfaces：**

- Consumes：不适用。
- Produces：

```sql
CREATE TABLE server_history_deletion (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  deleted_utc INTEGER NOT NULL
);
```

```csharp
// IWatchHistoryRepository：参数是删除时间；只对 server_id 不为空的影片记下
void Delete(string mediaId, DateTimeOffset deletedUtc);
void Clear(DateTimeOffset deletedUtc);
// IMediaServerRepository
DateTimeOffset? GetHistoryDeletedUtc(string mediaId);
// ProgressConflictResolver
RemoteDecision Resolve(WatchRecord? local, DateTimeOffset? pushedUtc, DateTimeOffset? deletedUtc, ServerUserData remote);
// RecentViewModel
public string ClearText(string deviceName);
```

**失败与回滚：** 纯本地代码任务。迁移只加表，不改现有数据。

**结果：** 完成（34c519b）：解决方案和安卓两种包 0 警告；MediaServerRulesTests 13、RecentViewModelTests 7、Infrastructure 五个类 36 项通过。Windows 注册未改（不传 IClock）。另改 PillButton、IconButton、EpisodeRow（清空按钮和 × 所需）及 ConnectServerViewModelTests 的仓库替身

### 实施步骤

- [x] **步骤 1：测试**。
  - `MediaServerRulesTests`，本机没有记录、`deletedUtc = T`：服务器时间为 `T-1 天`、`T`、`T+60 秒` 都是 `KeepLocal`，`T+61 秒` 是 `TakeRemote`；`deletedUtc` 为空时仍是 `TakeRemote`。
  - `SqliteWatchHistoryRepositoryTests`：`Delete_records_time_for_server_items_only`；`Clear_removes_history_and_pending_together`（一部本机、一部服务器、一部只有待补发进度的服务器影片，清空后两张表都为空，后两部有删除时间，第一部没有）。
  - `SqliteMediaServerRepositoryTests.Pending_saved_after_deletion_is_ignored`：记录时间早于或等于删除时间的不写入，晚于的写入。
  - `ServerPlaybackReporterTests.Replay_skips_rows_deleted_meanwhile`：两条待补发，发送第一条期间删除第二条，第二条没有发出请求。
  - `MediaServerSyncServiceTests.Deleted_history_stays_deleted_until_watched_elsewhere`：删除后同步没有记录；服务器时间晚于删除时间 5 分钟后再同步，记录出现。
  - `SqliteMigratorTests.Upgrade_keeps_watch_history`：先迁移到 16 并写入一条观看记录，再迁移到 17，各字段不变。
- [x] **步骤 2：共享实现**。`Delete`、`Clear` 各用一个事务完成三件事（删记录、删待补发、写删除时间，已有的取较晚值）。`Resolve` 先判断 `deletedUtc`：服务器时间不晚于它加 `OwnPushWindow` 时 `KeepLocal`。`SavePending` 的条件写在 SQL 里。`RecentViewModel` 用 `clock` 取当前时间，没有时用系统时间；Windows 注册时传入 `IClock` 会改变日期的显示方式，所以不传。`WatchHistorySeed` 传 `DateTimeOffset.UnixEpoch`，不挡住以后的同步。
- [x] **步骤 3：确认框文字**。`ClearText("这台设备")`：没有连接服务器时为“所有观看记录和播放位置都会被删除，翻译缓存不受影响”；连接了服务器时为“所有观看记录和播放位置都会被删除，翻译缓存不受影响。只删除这台设备上的记录，服务器上的进度不变。”。`RecentViewModelTests` 各测一次。Windows 传“这台电脑”。
- [x] **步骤 4：安卓界面**。每行右边加 ×，无障碍名称“删除这条记录”，点了直接删除并提示“已删除这条记录”，点 × 不会触发播放。有记录时标题行右边是“全部清空”，确认框标题“全部清空观看记录？”，按钮“取消”“清空”（危险色）；返回键先关闭确认框。删除后只重画列表，滚动位置不变。
- [x] **步骤 5：检查并提交**：解决方案和安卓两种包编译 0 警告；上面列出的测试类通过。

## T03：搜索和同步浮层

**目标与验收：** 两种设备都能搜索媒体库；点“同步中”弹出与后台翻译任务同样式的浮层（UX-AND-01、40、41）。

**依赖与已知事实：** T01。“返回后结果还在”依赖 T05 的导航记录，本任务只提供接口。

**阅读入口：** `Shell/{PageHost,TranslationTasksPopover,TranslationTasksBadge}.cs`；`Pages/Detail/RematchPage.cs`（浮层页面和输入框写法）；`Ui/Controls/{OverlayPanel,NavigationControls}.cs`；`Pages/Library/PosterWallPage.cs`；`Presentation/Library/SearchViewModel.cs`；`Presentation/Shell/ScanIndicatorViewModel.cs`；原型 `phone-search-empty`、`tablet-search`、`phone-home-scan`、`tablet-home-scan` 和 CSS `.sbar`、`.sfield`、`.res`、`.spanel`。

**Files：**

- Create：`Shell/AnchoredPopover.cs`、`Shell/ScanSourcesPopover.cs`、`Pages/Search/SearchPage.cs`
- Modify：`Shell/{PageHost,TranslationTasksPopover}.cs`、`Ui/Controls/NavigationControls.cs`、`Pages/Library/PosterWallPage.cs`、`Presentation/Library/SearchViewModel.cs`、`Presentation/Shell/ScanIndicatorViewModel.cs`、`AppServices.cs`
- Test：`ScanIndicatorViewModelTests`、`SearchViewModelTests`

**Interfaces：**

- Consumes：现有 `IOverlayPage`。
- Produces：

```csharp
public ScanIndicatorViewModel(ILibraryService library, IUiDispatcher dispatcher, ITimerFactory timers,
    string retryText = "下次启动时再试");            // 安卓传 "下次同步时再试"
public void SearchViewModel.Refresh();               // 媒体库变化后用同一个词重查
internal sealed class SearchPage : FrameLayout, IOverlayPage
{
    public SearchPage(Context context, SearchViewModel model, BitmapLoader images, Action<long> open, Action close);
    public string Query { get; }
    public void Start(string? query, bool showKeyboard);
    public void Refresh();
}
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（3b598e4）：解决方案和安卓两种包 0 警告；ScanIndicatorViewModelTests、SearchViewModelTests 共 10 项通过。另改 PrimitiveControls（只留图标）和 OverlayPanel（限高面板改为共用）

### 实施步骤

- [x] **步骤 1：共享文字**。`FolderStatusText` 加同样的可选参数，Windows 的文字不变。`ScanIndicatorViewModelTests` 加一项：传“下次同步时再试”时，文件夹为“无法访问，下次同步时再试”，服务器为“无法连接，下次同步时再试”。`SearchViewModelTests` 加一项：`Refresh` 后结果更新，搜索词不变。
- [x] **步骤 2：同步浮层**。把 `TranslationTasksPopover` 的遮罩、卡片、标题和定位提取成 `AnchoredPopover`，任务浮层的外观不变。`ScanSourcesPopover` 每行为图标（文件夹或服务器）、名称、状态；标题同步时“正在同步”，结束后“同步结果”，内容随 `ScanIndicatorViewModel` 更新。替换 `ShowProgress` 的对话框；两个浮层和“更多”菜单同时只开一个，返回键先关闭它们。
- [x] **步骤 3：入口**。首页和平板顶部导航加搜索图标，位置在“更多”左边；手机海报墙放在标题行最右。手机上“同步中”和任务标记同时显示时，“同步中”只留图标，无障碍名称仍是“同步中”。
- [x] **步骤 4：`SearchPage`**。
  - 手机满页：返回按钮加输入框（高 48）；平板：宽 640、离顶 90 的面板（输入框高 56），窗口变暗，点面板外关闭。提示文字“搜索片名或文件名”，打开时弹出键盘，边输入边出结果；滚动结果时收起键盘。
  - 结果行：海报 44×66、圆角 6，片名，原名（没有就不留空行），“电影或电视剧 · 年份”。没有结果写“没有找到”，没有输入时留空。
  - 点结果交给 `open`。键盘弹出时面板高度不超过可用高度，结果可滚动到底。
- [x] **步骤 5：检查并提交**：解决方案和安卓两种包编译 0 警告；上面两个测试类通过。

## T04：完整的详情页

**目标与验收：** 详情页按“简介、视频文件、剧集、演员、资料（电影）、来源、文件、来源说明”的顺序显示，没有内容的整段不显示（UX-AND-05、UX-BRW-12）。

**依赖与已知事实：** T01。视图模型已有全部数据。

**阅读入口：** `Pages/Detail/TitleDetailPage.cs`；`Presentation/Library/{TitleDetailViewModel,TitleFacts,MediaTechText}.cs`；`Ui/Controls/CardControls.cs`；原型 `phone-detail-movie-full`、`phone-detail-tv-full`、`phone-detail-movie-files`、`tablet-detail-movie-files` 和 CSS `.cast`、`.facts`、`.files`、`.cell`。

**Files：**

- Create：`Ui/Controls/DetailControls.cs`
- Modify：`Pages/Detail/TitleDetailPage.cs`、`Presentation/Library/{TitleDetailViewModel,TitleFacts}.cs`、`Ui/Theme/`（缺的尺寸）
- Test：`TitleDetailViewModelTests`

**Interfaces：**

- Consumes：不适用。
- Produces：

```csharp
public string? TitleDetailViewModel.MetadataServerName { get; }   // 资料来自服务器时的名称，否则为空
public sealed class CastCard : LinearLayout;    // 头像 64、宽 80
public sealed class FactGrid : LinearLayout;    // 手机 2 列、平板 4 列
public sealed class FileCell : LinearLayout;    // 手机竖排、平板 3 列
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（b592e73）：解决方案和安卓两种包 0 警告；TitleDetailViewModelTests 20 项通过

### 实施步骤

- [x] **步骤 1：评分名称**。`TitleFacts.Build` 在 `detail.IsServerSource` 时写“评分”，否则写“TMDB 评分”。`TitleDetailViewModelTests` 加一项服务器来源的断言，现有断言不改。
- [x] **步骤 2：控件**。演员横向滑动，左右可滑到屏幕边缘，第一张与页面边距对齐；没有头像时用姓名的第一个字（按文字元素取，不拆开组合字符）；没有角色名时不占一行。资料里多个人名原样换行。文件用 `FileCells` 的三格。
- [x] **步骤 3：视频文件**。`Files` 不为空时，手机用 `EpisodeRow`、平板用 `EpisodeCard`，文件名可换行显示完整；带进度和翻译状态，点了播放那个文件。`RefreshStatus` 也更新它们的翻译状态。
- [x] **步骤 4：顺序和来源说明**。按验收里的顺序放好。最下面：`MetadataServerName` 不为空时写“片名、简介、演员和图片来自服务器‘名称’”，否则 `UsesTmdb` 时写现有的 TMDB 声明。按钮下面原有的“资料来自服务器…”保留。
- [x] **步骤 5：检查并提交**：解决方案和安卓两种包编译 0 警告；`TitleDetailViewModelTests` 通过。

## T05：保持位置

**目标与验收：** 首页、海报墙、最近观看、详情页返回后停在原处，海报墙保留排序，搜索保留文字和结果；平板旋转后原来最上面的影片仍在屏幕内；从导航栏重新进入时从顶部开始（UX-AND-61、40）。

**依赖与已知事实：** T03、T04；规格依据 A“安卓页面”前三条。

**阅读入口：** `Presentation/Navigation/{NavigationStack,PageRequest}.cs`；`Shell/PageHost.cs`；四个浏览页；`Home/MainActivity.cs` 的 `OnConfigurationChanged`。

**Files：**

- Create：`Presentation/Navigation/PageState.cs`
- Modify：`Presentation/Navigation/NavigationStack.cs`、`Shell/PageHost.cs`、`Pages/{Home/HomePage,Library/PosterWallPage,Recent/RecentPage,Detail/TitleDetailPage,Search/SearchPage}.cs`
- Test：`tests/CineGloss.Presentation.Tests/Navigation/{NavigationStackTests,PageStateTests}.cs`

**Interfaces：**

- Consumes：T03 的 `SearchPage`；T04 的段落。
- Produces：

```csharp
/// <summary>The item at the top of a list; Offset is its top edge relative to the viewport, in pixels.</summary>
public sealed record ScrollAnchor(string Key, int Index, int Offset)
{
    public static int Find(IReadOnlyList<string> keys, ScrollAnchor anchor); // 找不到时取 min(Index, 末尾)；空列表为 -1
}

public sealed record PageState
{
    public ScrollAnchor? Position { get; init; }
    public PosterSort? Sort { get; init; }
    public int? Season { get; init; }
    public IReadOnlyDictionary<string, ScrollAnchor> Shelves { get; init; }   // 首页横向列表，默认空
    public string? SearchQuery { get; init; }
    public ScrollAnchor? SearchPosition { get; init; }
}

public sealed class NavigationStack
{
    public PageState? CurrentState { get; }
    public void SaveState(PageState state);   // 存到当前这一条
}

// IBrowserPage 增加
PageState Capture();
void Restore(PageState state);   // 在第一次 Reload 之前调用
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（141b29e）：解决方案和安卓两种包 0 警告；NavigationStackTests、PageStateTests 共 10 项通过；设备上的行为留到 T07。位置记录集中在新增的 Ui/Controls/ScrollTracker.cs

### 实施步骤

- [x] **步骤 1：测试**。
  - `PageStateTests`：影片换了序号时按 `Key` 找到新位置；被移除时返回原序号；原序号超出末尾时返回最后一个；空列表返回 -1。
  - `NavigationStackTests`：海报墙存状态、进详情、返回，拿回同一状态；从导航栏进入时 `CurrentState` 为空；两层返回各拿回自己的状态。
- [x] **步骤 2：导航**。`PageHost` 离开页面前 `SaveState(Capture())`；`GoBack` 后先 `Restore` 再 `Reload`。从搜索结果进入详情时，`SearchQuery` 和 `SearchPosition` 一并存进当前这一条；返回时先显示原页面，再打开搜索并恢复，不弹键盘。关闭搜索后清掉这两项。
- [x] **步骤 3：各页的位置**。
  - 键：海报墙用影片 ID；最近观看用媒体 ID；首页用段落名，横向列表用影片或媒体 ID；详情页用段落名，剧集区用 `episode:<媒体 ID>`，先恢复选中的季。
  - 位置在用户滚动时记录，重新布局和重画期间不记录；宽度变化、`Reload` 重画后都按最后记录的位置恢复，在新布局完成后再滚动。旋转后只要求影片在屏幕内，偏移按新的高度夹住。
  - 海报墙按影片换算成新列数下的行号。用户改排序时仍回到顶部。
  - 大图的序号不算位置，照旧从第一张开始。
- [x] **步骤 4：检查并提交**：解决方案和安卓两种包编译 0 警告；上面两个测试类通过。

## T06：缓存管理和减少动画

**目标与验收：** 设置里能查看翻译过的视频并按字幕轨删除译文，其他字幕轨不受影响（TRN-15、UX-SET-04、05）；系统关闭动画后不自动播放动画（UX-AND-62）。

**依赖与已知事实：** T01；规格依据 A 的“安卓页面”第 6、7 条和“动画”。

**阅读入口：** `Presentation/Settings/CacheSettingsViewModel.cs`、`Presentation/Library/{TranslationStatusCache,ReloadThrottle}.cs`；`App.Windows/AppServices.cs` 第 215～224 行；`Pages/Settings/{SettingsPage,MediaSettingsSection}.cs`；`Ui/Theme/Motion.cs`、`Pages/Home/HomePage.cs`、`Player/SubtitleList.cs`、`Player/Translate/TranslateButton.cs`、`Shell/TranslationTasksBadge.cs`；原型 `phone-set-cache*`、`tablet-set-cache`。

**Files：**

- Create：`Pages/Settings/CacheSection.cs`
- Modify：`AppServices.cs`、`Pages/Settings/SettingsPage.cs`、`Ui/Controls/OverlayControls.cs`（`Dialog`、`SkeletonBlock`）、`Home/MainActivity.cs`（自检入口 `cg_page=settings-cache`），以及 `Ui/Theme/Motion.cs`、首页、字幕列表和两处闪烁
- Test：`CacheSettingsViewModelTests` 已覆盖规则，不加新测试

**Interfaces：**

- Consumes：不适用。
- Produces：
  - `public static bool Motion.Enabled { get; }`，取 `ValueAnimator.AreAnimatorsEnabled()`，每次用到时读取。
  - `public void Dialog.SetBody(View body)`：放在正文和按钮之间；正文和它一起滚动，按钮始终可见。现有对话框外观不变。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（107ca6e）：解决方案和安卓两种包 0 警告；CacheSettingsViewModelTests 8 项通过；设备上的行为留到 T07。删除出现意外异常时提示“删除缓存失败，请稍后再试。”；另改 TranslateButton，回到应用时按动画开关重新决定是否闪烁

### 实施步骤

- [x] **步骤 1：接线**。照 Windows 注册 `CacheSettingsViewModel`。删除成功后调用 `TranslationStatusCache.Clear()`。
- [x] **步骤 2：`CacheSection`**。
  - 设置组放在“媒体库”和“关于”之间，图标 `ic_db`，说明“翻译过的视频，删除译文”。上面是总数，下面每行片名、“字幕轨 · 状态”和“删除缓存”；没有缓存时只写“还没有翻译过的视频”。
  - 读列表、准备删除和删除都在后台线程，同一时间只做一件；翻译进行中时最多每秒刷新一次。
  - 确认框标题“删除翻译缓存？”，按 `Paragraphs` 分段；`GlossaryCheckboxText` 不为空时下面是一行开关，默认关；按钮“取消”“删除”。确认框内容超过屏幕时可滚动。
  - 点“删除”后按钮显示进行中，两个按钮都不可再点，返回键不关闭。成功提示“已删除”；返回的错误原样提示，列表不变。期间离开设置页时删除照常完成，不再碰已释放的界面。
- [x] **步骤 3：减少动画**。`Motion.Enabled` 为假时：首页不启动轮换；字幕列表直接跳到当前句；两处闪烁不启动，圆点保持不透明；`SkeletonBlock` 的光带不动。从系统设置回到应用后按新值生效。
- [x] **步骤 4：检查并提交**：解决方案和安卓两种包编译 0 警告；`CacheSettingsViewModelTests` 通过。

## T07：集成检查与文档登记

**目标与验收：** 全部改动在最新 `main` 之上通过设计第 5 节的验收，A4 留给手机的项有结论，文档与实现一致，用户必查项通过后合并。

**Files：**

- Create：`docs/tasks/2026-12-25-a5-browse-settings/{acceptance,ui-parity}.md`
- Modify：步骤 9 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时重试一次，仍不行就把相关项记为未验证并继续。中途结束时也要做完步骤 7 的恢复。

**结果：** 步骤 1～7、9、10 完成（Emby 的删除和同步、手机空缓存截图、动画关闭时字幕直接跳句未验证）；步骤 8 的用户必查项通过，平板已清理、Jellyfin 已停止，手机清理未做（未连接），见 [acceptance.md](acceptance.md)

### 实施步骤

- [x] **步骤 1：变基和全量检查**。`git fetch` 后变基到 `origin/main`。解决方案编译 0 警告，`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种包 0 警告。
- [x] **步骤 2：Windows**。隔离的凭据范围和数据目录：用 `eebdaad` 的迁移造一个版本 16 的数据库，放两条样片的观看记录，用新版打开后记录不变；删除一条、全部清空各走一遍；没有服务器时确认框没有“只删除这台电脑”那一句。
- [x] **步骤 3：准备设备**（两台）。记下旋转、网络和三个动画倍数，确认剩余空间。装自检包，`cg_ai=set`，有真实 Key 时日志必须是 `key_backup=1`，否则停止这台的相关检查并修复。启动 Jellyfin 和 `Slow-Chat.cs`。`/sdcard/Movies/CgA5/` 放两个文件名识别为同一部电影、但版本不同的样片，和一个有两条英文字幕轨的样片；手机上 A4 补测留下的 `CgA4b` 继续用，没有时按 [a4-retest.md](../2026-12-24-a4-local-files/a4-retest.md) 重新推送。
- [x] **步骤 4：删除、搜索、同步浮层**。
  - Jellyfin 和 Emby 各一部：平板看一段后删除，下拉同步两次都不出现；手机同步后仍有这部的进度（说明服务器没变）；距删除超过 1 分钟后，手机再看一会儿并退出，平板同步，记录重新出现。
  - 平板先播放，再取消 8096 的转发，看到提示进度没有同步后退出并删除；恢复转发并同步，记录不出现，手机同步后的进度也没有变。
  - 平板“全部清空”（条件见执行授权），同步后不出现。
  - 搜索：中文名、原名、本机文件名都能搜到；`zzz` 写“没有找到”；进详情返回后文字和结果还在，再返回关闭搜索。小米输入法会改写 `adb input text` 的内容，输入后先核对输入框的文字。
  - 手机首页同时有同步和翻译任务时截图：四个按钮完整可见，逐个点开。取消 8096 的转发后同步，浮层写“无法连接，下次同步时再试”。
  - “登录已失效”横幅出现时，海报墙四种排序都能点；用 `cg_server=expire` 触发，测完 `restore`。
- [x] **步骤 5：详情和位置**。
  - TMDB 资料的电影、只在服务器上的剧集、有两个本地文件的电影各一部，与参考图对照；第二个文件能播放。
  - 海报墙按评分排序并滚到中部，进详情再返回，排序和最上面的影片不变；首页横向列表、最近观看、详情页（播放后返回）同样；从导航栏重新进入时在顶部。
  - 平板在首页、海报墙、详情页各旋转两次：旋转前用 `uiautomator dump` 记下最上面的影片，旋转后它的范围与屏幕有重叠。
- [x] **步骤 6：缓存和动画**。
  - 用假 AI 翻完同一视频的两条字幕轨，删掉一条：这条从列表消失，视频里它显示为未翻译，另一条仍是“已翻译”，这条的请求记录不存在；各浏览页的状态随之更新。
  - 翻译进行中删除：先停止再删除，`Slow-Chat` 不再收到新批次；删除时立刻返回上一页，不崩溃。飞行模式下能查看和删除。
  - 三个动画倍数设为 0：首页停留 20 秒大图不变；播放时字幕列表直接跳到当前句；浮层、菜单、对话框都能打开和关闭，两处圆点不半透明；`logcat` 没有崩溃。
  - 界面对照：`phone-search-empty`、`tablet-search`、`phone-home-scan`、`tablet-home-scan`、`phone-recent-clear`、`tablet-recent-clear`、`phone-detail-movie-full`、`phone-detail-tv-full`、`phone-detail-movie-files`、`tablet-detail-movie-files`、`phone-set-cache`、`phone-set-cache-empty`、`phone-set-cache-delete`、`phone-set-cache-delete-run`、`tablet-set-cache`。填 `ui-parity.md`，尺寸允许差 1.5 dp，每项最多改两轮。
  - `cg_check=privacy` 两台都是 0。
- [x] **步骤 7：手机补测 A4 的项，恢复设备**。做 [a4-retest.md](../2026-12-24-a4-local-files/a4-retest.md)“手机未测”列出的各项，发现的小问题直接修，需要改设计的记为建议。然后 `cg_ai=restore`（手机一定要运行一次 `cg_tmdb=restore`，清掉 A4b 可能留下的假资料；日志没有 `result=restored` 就是没恢复），备份过真实 Key 的必须是 `key_restored=1`；恢复旋转、网络和动画倍数；停止假服务；两台装正式包。为步骤 8 保留测试文件和 Jellyfin。
- [ ] **步骤 8：用户检查**（用户在场，约 10 分钟）。结果写进 `acceptance.md`：
  1. **合并前必查**：手机和平板各搜索一部影片、从详情页返回，看位置是否自然；平板在海报墙旋转一次。
  2. **合并前必查**：演员横向滑动、海报墙和详情页上下滑动的手感。
  3. 合并后检查：平时用几天，看删掉的服务器影片有没有又出现。

  检查后停止 Jellyfin，移除测试文件夹，删除测试记录和两台设备上的 `CgA4b`、`CgA5` 目录。
- [x] **步骤 9：文档登记**（更新日期行，相对链接能打开，非计划文档不超过 20 KB，超过时按主题拆分）：
  - `acceptance.md`：各项结论、数字和未验证项，A4 手机项逐条写结论。
  - 去掉已实现内容的“目标规则，尚未实现”：`product-design-android.md` 两处、`product-design.md` 的 UX-BRW-09 和 12、`architecture-sources-sync.md` 第 2.4 节；后者补 B 节第二条的规则。
  - `architecture-android.md`：保持位置的做法。`architecture-testing.md`：新的自检入口。
  - `status.md`：A5 完成情况和验收链接，去掉有结论的 A4 项；没做的“合并后检查”写进“未完成”；安卓下一步为 A6。
- [x] **步骤 10：交付**。勾选本步，把“计划状态”改为已完成并提交，推送分支，开草稿 PR；描述写做了什么、对应的需求编号、实际验证了什么、哪些未验证。用户还没检查时先做步骤 9、10，PR 保持草稿。
- **步骤 11：合并与清理**（不设复选框，是否完成以 PR 状态为准）：必查项通过后，按“执行交接约定”的“合并”和“合并后清理”处理，并按“执行授权”还原原目录里已入库的文件；再把结果和没做的“合并后检查”告诉用户。等待期间保留执行目录和构建产物供返工。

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
  - 合并后清理：确认 PR 已是合并状态（“用户合并”则等用户说已合并）后，`git fetch`，再在原项目根运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a5`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。执行目录里有后续任务还要用的数据时，先移到共用数据目录；暂时移不走就运行 `git worktree lock --reason "<用途>" E:\watch\tmp\worktrees\android-a5`，并告诉用户。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，除 T01 步骤 1 的复制、“执行授权”写明的还原和“同步本地默认分支”外，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在最后一个任务开头变基一次；交付时 PR 显示冲突就再变基一次，重跑集成检查的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
