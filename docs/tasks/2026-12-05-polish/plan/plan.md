# 体验改进实施计划（多条字幕轨分别翻译、返回键、自动下载更新、扫描标记、下拉框、横排翻页）

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 一个视频的每条英文字幕轨各自翻译、缓存、排队，切换后直接显示该轨的译文和状态，“翻译”页顶部能选字幕轨（TRN-23）；全屏时 Esc / 手柄 B 先退出全屏；安装版发现新版本后在后台自动下载、下次启动安装，可在“关于”里关掉（NFR-09）；浏览页顶栏能看出媒体库正在扫描及其结果（LIB-01）；所有下拉框从框的正下方弹出、不能选中文字；横排卡片行不再吃竖向滚轮，改用标题行右侧的翻页按钮。

**架构：** Core 的翻译队列改以 `TranslationJobKey(MediaId, TrackId)` 为任务身份，`media_translation` 改为每个视频每条字幕轨一行（迁移 `0012`）；Presentation 给字幕轨列表加翻译状态，翻译面板、后台任务、缓存设置按字幕轨显示。Infrastructure 的 `LibraryService` 发出扫描进度，Presentation 的 `ScanIndicatorViewModel` 算顶栏标记的文字。`UpdateViewModel` 按新设置 `Update.AutoDownload` 静默下载。App.Windows 新增 `DropdownBox`（替换全部 `ComboBox`）和 `ShelfPager`（横排翻页与滚轮转发），翻页位置由 Presentation 的纯函数 `ShelfPaging` 计算。

**技术栈：** .NET SDK 10.0.404；WinUI 3（`Microsoft.WindowsAppSDK.WinUI` 1.8.260803003）；`CommunityToolkit.Mvvm` 8.4.2；`Microsoft.Data.Sqlite`；Velopack 1.2.161（已在用，不改版本）；测试 `xunit.v3` 4.0.3（版本见 `source/Directory.Packages.props`）。**不新增 NuGet 包。**

**规格：**

- 需求：`E:\watch\docs\requirements-translation.md` TRN-15、TRN-19、TRN-23；`E:\watch\docs\requirements.md` LIB-01、NFR-09。
- 界面：`E:\watch\docs\product-design\product-design-player-translation.md` UX-TRN-04、UX-TRN-06、UX-TRN-06a、UX-TRN-06b、UX-TRN-06c、UX-TRN-10、UX-TRN-13；`product-design-player.md` UX-PLY-04；`product-design.md` UX-NAV-02、UX-BRW-02、UX-BRW-07、UX-BRW-08、UX-BRW-12、UX-BRW-14；`product-design-visual.md` UX-VIS-24、UX-VIS-25；`product-design-keys.md` 第 1、3 节的 B / Esc；`product-design-settings.md` 媒体库、缓存、关于三行及 UX-SET-04～07。
- 技术方案（都标了“目标规则，尚未实现”）：`E:\watch\docs\architecture\architecture-translation-cache.md` 第 3 节；`architecture-translation.md` 第 7.2 节；`architecture-library.md` 第 2.1 节；`architecture-release.md` 第 6 节“自动下载”；`architecture-input.md` 第 1.2 节、第 3 节“确认”、第 5 节。
- 原型：`E:\watch\docs\product-design\prototypes\polish.html`（五个场景：字幕轨与翻译、返回键、下拉框、横排翻页、扫描与更新）。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。T01～T09 依次进行；T03 的 `DropdownBox` 被 T04 使用，其余任务互不依赖，但共用 `AppServices.cs`、`SettingsPage` 等文件，不并行。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-12-05-polish\plan\plan.md`

**创建时间：** 2026-12-05 15:58（UTC+08:00）

**计划状态：** 已完成（2026-12-05，f258002）

## 规格依据

规则以上列规格文件为准，本节不重复。规划时对照代码定下的、规格里没写细的几点：

1. **视频状态用哪条字幕轨。** 浏览页拿不到播放时自动选中的轨，所以 `StatusOf(mediaId, preferredTrackId)` 先看进行中的任务，再看 `media_subtitle_choice` 记住的轨，最后看最近开始翻译的轨（`architecture-translation-cache.md` 第 3.3 节）。
2. **屏幕上的返回按钮**不受“先退出全屏”影响：鼠标点它仍直接离开播放页（`architecture-input.md` 第 1.2 节）。
3. **手动“检查更新”**在自动下载打开时，发现新版本也直接下载（`architecture-release.md` 第 6 节）。
4. **“翻译”页的三个选择块**（字幕轨、模型、思考强度）和设置页的下拉框都用同一个 `DropdownBox`；选择块样式由 `Header` 不为空决定。
5. **扫描标记的“一轮”** 和计数口径见 `architecture-library.md` 第 2.1 节：新增只算 `Added`，移除只算 `Missing`。
6. **重新翻译的确认框标题**现在是“重新翻译整集？”，按字幕轨区分后改为“重新翻译这条字幕轨？”，与 UX-TRN-04 的菜单项一致；按钮文字不变。

## 全局约束

- 分支：执行开始时从当前 `main` 新建 `feat/polish`。第一个提交是规划阶段已改好的文档（见 T01 步骤 1 的路径清单），之后每个任务提交一次；全部完成并通过 T09 后开一个 PR。提交信息英文、带类型前缀和任务编号（如 `feat(translation): T01 per-track links and job keys`），不加 `Co-Authored-By` 或“Generated with”之类的署名行；PR 描述写做了什么、需求 ID、实际验证了什么、哪些未验证，也不署名。暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。`README.md` 上已有的用户改动不提交、不还原。
- `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- C# 代码：可空引用开启，警告视为错误；接口只加本计划用到的成员；不留兼容旧签名的转发方法。依赖方向（`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`）：Core 不加包、不引用 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；WinUI 只在 App.Windows。
- 已有测试不删除、不放宽。因接口改签名而要改的测试原地改成新签名，断言的行为不变；按规格改变行为的测试原地改写，并在 PR 描述里列出（本计划已知：`TranslationPanelViewModelTests` 里断言“前面还有 n 个视频”的测试改为“前面还有 n 个翻译任务”；`PlayerViewModelNavigationTests`、`PlayerViewModelLookupTests` 里 `vm.Back()` 改为 `vm.Back(isFullScreen: false)`）。
- 文案按规格原文，不自行改写；中文引号用规格里的弯引号。
- 开发启动一律用 `scripts/Start-App.ps1`，启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`，截图 `-Action Screenshot -Out tmp/polish-shots/<任务>-<名称>.png`，鼠标 `-Action Click -X -Y`、按键 `-Action Key -Keys <键>`（坐标取自刚截的图）。桌面锁屏截不到图时，该项记“未验证（用户检查）”，不阻塞。模拟手柄在本机送不到应用（`docs/status.md`“未完成”），手柄项只写进用户检查清单。
- 允许写入：`E:\watch` 下的 `source/`、本计划集文件夹 `docs/tasks/2026-12-05-polish/`、`docs/status.md`、“规格”所列文档中与本任务对应的小节（去掉“目标规则，尚未实现”、实现后按目标规则改写现状描述）、`docs/architecture/architecture.md` 第 4.1 节 `media_translation` 一行、`E:\watch\tmp\` 下的临时目录。改文档后每份仍不超过 20 KB。
- 禁止：新增 NuGet 包；改 `.github/workflows/`；安装软件；在 C 盘写测试或开发数据（测试临时目录一律用 `TestPaths.NewTempDirectory()`，它在 `tmp/test-runs/`）；复制真实片源或其字幕进项目；读 `E:\电影翻译\private\`、`E:\电影翻译\data\`；修改 `tmp/appdata-m4-t12` 本身；改 `Program.cs` 的 `VelopackApp` 调用。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。T01～T08 只跑各自列出的构建和定向测试；全量测试、启动应用、真实翻译、截图集中在 T09 跑一轮。滚轮手感、下拉动画、界面观感、手柄操作记为“未验证（用户检查）”，不记为通过。验证只用本计划列出的命令与判据，不另加检查；计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 新建 `feat/polish` 分支并在上面提交；T09 推送该分支、开一个 PR、等 CI；
  - 在本机启动、关闭 CineGloss 开发构建，用 `scripts/Invoke-AppWindow.ps1` 操作它；在 `tmp/` 下复制、删除本计划用的数据目录；只读打开用户提供的第六季片源目录中的 `Game.of.Thrones.S06E03.Oathbreaker.2160p.Max.WEB-DL.DDP.5.1.Atmos.DoVi.HDR.H.265-BlackTV.mkv`。原定的 S05E02 已缺失，用户于 2026-12-05 确认替换。
  - T09 用应用里已配置的 DeepSeek Key 对 S06E03 的两条英文字幕轨各真实翻译一次。第一条整集，第二条翻译到第 2 批成功后停止。模型和思考强度沿用数据目录里的设置。
  - 用户于 2026-12-05 授权以同一片源和配置补跑一轮。
- 不做：合并 PR、推 tag、发布、改仓库设置或系统设置、在设置里改模型或打开联网搜索、对其他集发起翻译、真实下载或安装更新。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。包括：T09 时数据目录里没有可用的 Key（应用提示未配置）。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 老用户升级：`media_translation` 已有每视频一行的数据 | 迁移后旧行保留，状态和缓存列表照旧，简称为空时显示“英语字幕” | T01 `SqliteTranslationStoreTests.Migration_0012_keeps_existing_links`；T02 `CacheSettingsViewModelTests.Empty_track_label_shows_default`；T09 步骤 2 用旧数据目录启动 |
| 同一视频两条轨先后开始，第一条还在翻 | 第二条排到队尾显示“排队中”，第一条不中断；切回第一条直接显示其译文 | T01 `TranslationQueueTests.Second_track_of_same_media_queues_behind`；T09 步骤 3 |
| 删除一条轨的缓存时另一条轨正在翻译 | 只停、只删这条轨；另一条不受影响 | T01 `SqliteTranslationCacheMaintenanceTests.Delete_one_track_keeps_other_track`；T02 `CacheSettingsViewModelTests.Delete_stops_only_affected_keys` |
| 竖向滚轮仍被行内 `ScrollViewer` 吃掉 | 指针在卡片行上时竖向滚轮滚动整页 | T06 步骤 3 的预案；T09 步骤 5 实测，手感交用户检查 |
| 静默下载失败或自动下载关闭 | 失败不弹提示条、“关于”显示“下载更新失败，请重试”；关闭时只提示不下载 | T08 `UpdateViewModelTests.Auto_download_failure_hides_banner`、`Auto_download_off_only_prompts` |

## 文件职责

| 文件 | 职责 | 任务 |
| --- | --- | --- |
| `source/CineGloss.Infrastructure/Storage/Migrations/0012_media_translation_track.sql` | `media_translation` 改为（媒体, 字幕轨）主键并迁移旧行 | T01 |
| `source/CineGloss.Core/Translation/Cache/TrackLink.cs` | 视频与字幕轨的链接记录 | T01 |
| `source/CineGloss.Core/Translation/Queue/TranslationJobKey.cs` | 任务身份 | T01 |
| `TranslationQueue.cs`、`TranslationJob.cs`、`TranslationSnapshots.cs`（Core `Translation/Queue/`） | 按键排队、查询、状态 | T01 |
| `ITranslationStore.cs`、`TranslationCacheMaintenance.cs`（Core `Translation/Cache/`）；`SqliteTranslationStore.cs`、`SqliteTranslationCacheMaintenance.cs`（Infrastructure `Storage/`） | 按字幕轨链接、列出、删除 | T01 |
| `source/CineGloss.Presentation/Text/SubtitleTrackLabel.cs`（加 `Short`）、`Text/TrackStatusText.cs`（新） | 字幕轨简称、状态徽标文字 | T02 |
| `PlayerSubtitles.cs`、`SubtitleTrackItem.cs`、`PlayerTranslations.cs`、`TranslationPanelViewModel.cs`、`Shell/TranslationTasksViewModel.cs`、`Settings/CacheSettingsViewModel.cs` | 按字幕轨显示 | T02 |
| `source/CineGloss.App.Windows/Controls/DropdownBox.xaml(.cs)` | 统一下拉框 | T03 |
| `Controls/TranslationPanel.xaml(.cs)`、`Pages/PlayerPage.xaml.cs`、`Controls/CacheSettingsPanel.xaml.cs`、`Pages/ShellPage.xaml.cs` | 字幕轨选择块、菜单徽标、任务和缓存行 | T04 |
| `PlayerViewModel.cs`、`PlayerViewAction.cs` | 返回顺序 | T05 |
| `source/CineGloss.Presentation/Library/ShelfPaging.cs`；`Controls/ShelfPager.xaml(.cs)` | 横排翻页 | T06 |
| Core `Library/LibraryScanStatus.cs`、`ILibraryService.cs`；Infrastructure `Library/LibraryScanner.cs`、`LibraryService.cs`；Presentation `Shell/ScanIndicatorViewModel.cs`、`Settings/LibrarySettingsViewModel.cs` | 扫描进度与标记 | T07 |
| Core `Abstractions/AppSettings.cs`；Presentation `Settings/UpdateViewModel.cs`；`Controls/AboutSettingsPanel.xaml(.cs)` | 自动下载更新 | T08 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 迁移 0012、按字幕轨链接、任务键、按轨删除缓存（Core + Infrastructure，调用方改签名） | 无 | 上表 T01 行；调用方 `PlayerTranslations`、`TranslationPanelViewModel`、`TranslationTasksViewModel`、`CacheSettingsViewModel`、`AppServices.cs`、`PlayerPage.xaml.cs` 只改签名；测试与 `tests/Shared/TranslationFakes.cs` |
| T02 | 字幕轨状态与文字（Presentation） | T01 | 上表 T02 行；测试 |
| T03 | `DropdownBox`，替换全部 `ComboBox`，`FocusDriver` 去掉 `ComboBox` 分支 | 无 | `DropdownBox`、`SettingsPage`、`TranslationPanel`（模型、思考强度）、`FocusDriver.cs`、`PlayerPage.xaml.cs` 的文本框判断 |
| T04 | 字幕轨界面 | T02、T03 | 上表 T04 行 |
| T05 | 返回键先退出全屏 | 无 | `PlayerViewModel.cs`、`PlayerViewAction.cs`、`PlayerPage.xaml.cs`、`PlayerPage.Gamepad.cs`；测试 |
| T06 | 横排卡片翻页与滚轮转发 | 无 | `ShelfPaging.cs`、`ShelfPager`、`HomePage.xaml`、`TitleDetailPage.xaml`、`IconData.cs`；测试 |
| T07 | 媒体库扫描进度、顶栏标记、设置文件夹行 | 无 | 上表 T07 行；`ShellPage`、`LibrarySettingsPanel`、`AppServices.cs`；测试 |
| T08 | 自动下载更新 | 无 | 上表 T08 行；`AppServices.cs`（如需）；测试 |
| T09 | 全量测试、真实运行一轮、文档登记、PR | T01～T08 | 文档；`acceptance.md`；PR |

## T01：按字幕轨链接、任务键和按轨删除缓存

**目标与验收：** `media_translation` 每个视频每条字幕轨一行；翻译队列按（视频, 字幕轨）区分任务，同一视频另一条轨开始时排到队尾；单轨状态和视频状态按 `architecture-translation-cache.md` 第 3.2、3.3 节计算；缓存维护按字幕轨列出和删除（第 3.5 节）。界面文字本任务不变。

**依赖与已知事实：** 现在 `media_translation` 主键是 `media_id`（`0005_translation.sql`），`SqliteTranslationStore.LinkMedia` 按 `media_id` 覆盖；`TranslationQueue` 的 `jobs` 以 `MediaId` 为键（`Start`、`Stop`、`Forget`、`EnqueueRetry` 等），`StatusOf(mediaId)` 用 `LinkedSourceHash`；`SqliteTranslationCacheMaintenance` 的 `ListVideos` 按 `media_id` 分组，`Delete(mediaId)` 按其 `source_hash` 删修订和全部链接。`SqliteMigrator` 有 `internal static Migrate(SqliteConnection, IReadOnlyList<(int Version, string Sql)>)` 重载，可在测试里只执行前 11 个脚本。轨道 ID 为 `mkv:<n>` 或 `file:<文件名>`。

**阅读入口：** `architecture-translation-cache.md` 第 3 节；`source/CineGloss.Core/Translation/Queue/TranslationQueue.cs`；`source/CineGloss.Infrastructure/Storage/SqliteTranslationStore.cs`（`LinkMedia` 以下）、`SqliteTranslationCacheMaintenance.cs`；`source/tests/Shared/TranslationFakes.cs` 的 `MemoryTranslationStore`。

**Files：**

- Create：`Migrations/0012_media_translation_track.sql`、`Core/Translation/Cache/TrackLink.cs`、`Core/Translation/Queue/TranslationJobKey.cs`。
- Modify：`ITranslationStore.cs`、`TranslationCacheMaintenance.cs`、`TranslationSnapshots.cs`、`TranslationJob.cs`、`TranslationQueue.cs`、`SqliteTranslationStore.cs`、`SqliteTranslationCacheMaintenance.cs`；调用方只改签名使其编译：`PlayerTranslations.cs`（`Snapshot(Key)`、`UpdatePosition` 由 `PlayerPage` 传 `translations.Key`）、`TranslationPanelViewModel.cs`、`TranslationTasksViewModel.cs`、`CacheSettingsViewModel.cs`、`AppServices.cs`、`PlayerPage.xaml.cs`。
- Test：`SqliteTranslationStoreTests.cs`、`SqliteTranslationCacheMaintenanceTests.cs`、`TranslationQueueTests.cs`、`MetadataServiceTests.cs`（改签名）、`tests/Shared/TranslationFakes.cs`。
- 另建：`docs/tasks/2026-12-05-polish/record.md`（开头写用途和日期两行，正文先写“规格依据”节六条）。
- 禁止写入：任何 `.xaml`。

**Interfaces：**

- Produces（Core）：
  - `public readonly record struct TranslationJobKey(string MediaId, string TrackId);`（`CineGloss.Core.Translation.Queue`）
  - `public sealed record TrackLink(string MediaId, string TrackId, string TrackLabel, string SourceHash, DateTimeOffset LinkedUtc);`（`CineGloss.Core.Translation.Cache`）
  - `ITranslationStore`：`void LinkMedia(TrackLink link);`、`IReadOnlyList<TrackLink> LinkedTracks(string mediaId);`（按 `LinkedUtc` 倒序）；删除 `LinkedSourceHash`。
  - `TranslationJobRequest` 加 `public string TrackLabel { get; init; } = string.Empty;`、`public TranslationJobKey Key => new(MediaId, TrackId);`
  - `JobSnapshot` 加 `public string TrackId { get; init; } = string.Empty;`、`public string TrackLabel { get; init; } = string.Empty;`、`public TranslationJobKey Key => new(MediaId, TrackId);`；`TranslationChanged` 加 `public string TrackId { get; init; } = string.Empty;`；`VideoTranslationStatus` 加 `public bool IsQueued { get; init; }`。
  - `TranslationQueue`：`JobSnapshot? Snapshot(TranslationJobKey key)`、`void Stop(TranslationJobKey key)`、`Task<bool> StopAndWaitAsync(TranslationJobKey key, TimeSpan timeout, CancellationToken ct)`、`void Forget(TranslationJobKey key)`、`void RetryFailed(TranslationJobKey key)`、`void RetryBatch(TranslationJobKey key, string label)`、`void UpdatePosition(TranslationJobKey key, int cueIndex)`、`int AheadOf(TranslationJobKey key)`（活动顺序里排在它前面、仍在进行中的任务数；它自己不在进行中时为 0）、`VideoTranslationStatus TrackStatus(TranslationJobKey key, string sourceHash)`、`VideoTranslationStatus StatusOf(string mediaId, string? preferredTrackId)`；`Start` 用 `clock.UtcNow` 写 `TrackLink`。
  - `CachedVideo(string MediaId, string TrackId, string TrackLabel, string Title, string? SeriesTitle, int? Season, int? Episode, string SourceHash, DateTimeOffset LastTranslatedUtc)` 加 `public TranslationJobKey Key => new(MediaId, TrackId);`；`ITranslationCacheMaintenance.Plan(TranslationJobKey key)`、`Delete(TranslationJobKey key, bool deleteUnusedGlossaries)`。
- Produces（Presentation，签名）：`PlayerTranslations.Key`（`TranslationJobKey?`，当前轨为空时 null）；`CacheSettingsViewModel` 构造参数改为 `Func<TranslationJobKey, string, VideoTranslationStatus> statusOf`、`Func<TranslationJobKey, TimeSpan, CancellationToken, Task<bool>> stopAndWait`、`Action<TranslationJobKey> forget`；`CacheVideoItem(TranslationJobKey Key, string Title, string StatusText)`；`PrepareDelete(TranslationJobKey key)`；`CacheDeletePrompt` 的 `MediaId` 改为 `TranslationJobKey Key`，`AffectedMediaIds` 改为 `AffectedKeys`。
- Consumes：无。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。迁移脚本有误时只改 `0012`（尚未发布，可直接改）。

**结果：** 6fcc868。Debug 构建 0 警告，97 项定向测试通过。

### 实施步骤

- [x] **步骤 1：建分支并提交规划文档**（目录 `E:\watch`）：`git switch -c feat/polish`；暂存 `docs/requirements.md`、`docs/requirements-translation.md`、`docs/status.md`、`docs/product-design/product-design.md`、`product-design-visual.md`、`product-design-settings.md`、`product-design-player.md`、`product-design-player-translation.md`、`product-design-keys.md`、`docs/product-design/prototypes/polish.html`、`docs/architecture/` 下改动和新增的 `architecture*.md`、本计划；提交 `docs: plan per-track translation, back key, auto update, scan marker, dropdowns and shelf paging`。不暂存 `README.md`。
- [x] **步骤 2：写测试**
  - `SqliteTranslationStoreTests.Migration_0012_keeps_existing_links`：读内嵌脚本，用内部重载只执行版本 1～11；插入一个 `media_item`、一个 `translation_revision`（`source_hash` = "h1"，`created_utc` = 1000）和旧链接（`m1`, `mkv:3`, `h1`）；再 `SqliteMigrator.Migrate(connection)`。断言 `LinkedTracks("m1")` 一项：`TrackId == "mkv:3"`、`SourceHash == "h1"`、`TrackLabel == ""`、`LinkedUtc` 为 1000 毫秒。
  - `SqliteTranslationStoreTests.Two_tracks_link_separately`：同一视频先链 `mkv:3`（时间 t1）再链 `mkv:5`（t2 > t1），再以 t3 重链 `mkv:3` 换新 `source_hash`；断言两行都在，顺序为 `mkv:3`、`mkv:5`，`mkv:3` 的 `SourceHash` 为新值。
  - `TranslationQueueTests.Second_track_of_same_media_queues_behind`：同一视频两条轨先后 `Start`，第一条用会挂起的传输替身；断言第二条 `Snapshot(key2).State == Queued`、`AheadOf(key2) == 1`、`TrackStatus(key2, hash2).IsQueued` 为真；对 `key1` 再 `Start` 不新增任务（`ActiveJobs.Count == 2`）。
  - `TranslationQueueTests.Status_prefers_active_then_choice_then_latest`：两条轨都已有 ready 修订、链接时间 `mkv:5` 较新；断言 `StatusOf(m, null)` 用 `mkv:5` 的条数，`StatusOf(m, "mkv:3")` 用 `mkv:3` 的条数，`StatusOf(m, "file:x.srt")`（没有链接）用 `mkv:5`；再让 `mkv:3` 开始一个挂起任务，`StatusOf(m, "mkv:5").IsActive` 为真。
  - `SqliteTranslationCacheMaintenanceTests.Lists_one_row_per_track`：同一视频两条轨各有修订；断言 `ListVideos` 两行、`TrackId` 不同，`Totals().VideoCount == 1`。
  - `SqliteTranslationCacheMaintenanceTests.Delete_one_track_keeps_other_track`：删 `(m1, mkv:3)`；断言 `mkv:3` 的修订和链接没了，`mkv:5` 的修订和链接都在。
  - 其余用到旧签名的测试改成新签名，断言不变。
- [x] **步骤 3：实现**
  - `0012`：`CREATE TABLE media_translation_new (media_id TEXT NOT NULL REFERENCES media_item(id) ON DELETE CASCADE, track_id TEXT NOT NULL, source_hash TEXT NOT NULL, track_label TEXT NOT NULL DEFAULT '', linked_utc INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (media_id, track_id))`；`INSERT … SELECT media_id, track_id, source_hash, '', COALESCE((SELECT MAX(created_utc) FROM translation_revision tr WHERE tr.source_hash = mt.source_hash), 0) FROM media_translation mt`；`DROP TABLE media_translation`；`ALTER TABLE media_translation_new RENAME TO media_translation`。
  - 队列：`jobs` 改为 `Dictionary<TranslationJobKey, TranslationJob>`；`activeOrder` 比较键；`TranslationJob` 用 `request.Key` 填快照和变化事件的 `TrackId`、`TrackLabel`；`StatusOf` 按第 3.3 节三步。
  - 缓存维护：`ListVideos` 按（`media_id`, `track_id`）分组；`Plan(key)` 的 `SharedWith` 为其他指向同一 `source_hash` 的链接；`Delete(key, …)` 先查这一行的 `source_hash`，再按现有逻辑删修订和指向它的全部链接。
  - 调用方：`AppServices` 里海报状态改为 `id => TranslationText.VideoStatus(queue.StatusOf(id, choices.Find(id)?.TrackId))`（`choices` 为 `ISubtitleChoiceRepository`）；缓存设置传 `queue.TrackStatus`、`queue.StopAndWaitAsync`、`queue.Forget`；`PlayerPage` 的 `UpdatePosition` 传 `translations.Key`（为空时不调用）；`TranslationPanelViewModel` 里的 `mediaId` 查询改为 `translations.Key`；`CreateRequest` 填 `TrackLabel = SubtitleTrackLabel.Name(track.Track)`（T02 换成 `Short`）。
- [x] **步骤 4：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TranslationQueueTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteTranslationStoreTests|FullyQualifiedName~SqliteTranslationCacheMaintenanceTests|FullyQualifiedName~SqliteMigratorTests|FullyQualifiedName~MetadataServiceTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~CacheSettingsViewModelTests|FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~TranslationTasksViewModelTests|FullyQualifiedName~PlayerTranslationsTests"
```

预期：构建 0 警告；测试全部通过。通过后提交（含 record.md），填“结果”行。

## T02：字幕轨的状态与文字

**目标与验收：** 字幕菜单项带翻译状态徽标；“翻译”页能列出可选字幕轨、显示排队说明“前面还有 n 个翻译任务”、重新翻译确认框写轨名；后台任务和缓存设置行带字幕轨简称；删除确认框按 UX-SET-05 写字幕轨；切换字幕轨后译文、批次、进度条都换成新轨的，另一条轨的任务继续。

**依赖与已知事实：** `PlayerSubtitles.RebuildTrackItems` 生成 `SubtitleTrackItem(Id, Label, IsSelected, IsEnabled, IsAss)`，只列英文或未标注语言的轨；`PlayerSubtitles` 已订阅 `translations.Changed`；`PlayerTranslations.OnQueueChanged` 现在按 `MediaId` 或快照 `SourceHash` 过滤；`TranslationPanelViewModel.Refresh` 第 268 行附近计算“前面还有 {ahead} 个视频”；`CacheSettingsViewModel.FormatStatus` 生成状态文字。

**阅读入口：** `architecture-translation-cache.md` 第 3.2～3.5 节；UX-TRN-04、UX-TRN-06b、UX-TRN-06c、UX-TRN-10、UX-SET-04、UX-SET-05；`source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`、`Player/Translation/PlayerTranslations.cs`、`TranslationPanelViewModel.cs`、`Settings/CacheSettingsViewModel.cs`、`Shell/TranslationTasksViewModel.cs`。

**Files：**

- Create：`source/CineGloss.Presentation/Text/TrackStatusText.cs`。
- Modify：`SubtitleTrackLabel.cs`、`SubtitleTrackItem.cs`、`PlayerSubtitles.cs`、`PlayerTranslations.cs`、`TranslationPanelViewModel.cs`、`TranslationTasksViewModel.cs`、`CacheSettingsViewModel.cs`。
- Test：`SubtitleTrackLabelTests.cs`、新建 `Text/TrackStatusTextTests.cs`、`PlayerSubtitlesTrackChoiceTests.cs`、`PlayerTranslationsTests.cs`、`TranslationPanelViewModelTests.cs`、`TranslationTasksViewModelTests.cs`、`CacheSettingsViewModelTests.cs`。
- 禁止写入：App.Windows。

**Interfaces：**

- Consumes：T01 的 `TranslationJobKey`、`TrackStatus`、`StatusOf`、`AheadOf`、`JobSnapshot.TrackLabel`、`CachedVideo.TrackLabel`、`VideoTranslationStatus.IsQueued`。
- Produces（Presentation）：
  - `SubtitleTrackLabel.Short(SubtitleTrack track)`：内封“名称 · 格式”（格式 SRT、ASS、SSA、MP4 文字），外挂“外挂 ”+ 小写格式名（`srt`、`ass`、`ssa`）。
  - `public enum TrackBadgeKind { None, Done, Partial, Running, Queued }`；`public static (string? Text, TrackBadgeKind Kind) TrackStatusText.Badge(VideoTranslationStatus status)`，按顺序判断：`IsQueued` →“排队中”/`Queued`；`IsActive` →“翻译中 45%”/`Running`；`Translated` →“已翻译”/`Done`；`Partial` →“45%”/`Partial`；其余 `(null, None)`。百分比向下取整，总数 0 时为 0。
  - `SubtitleTrackItem` 加 `string? Badge`、`TrackBadgeKind BadgeKind`（放在现有参数之后）。
  - `PlayerTranslations.StatusFor(string trackId, string sourceHash)` → `VideoTranslationStatus`（转调 `queue.TrackStatus`）；`PlayerTranslations.Changed` 在同一视频任何一条轨的任务变化时都触发，只有当前轨的变化才重新解析译文。
  - `TranslationPanelViewModel`：排队说明“前面还有 {n} 个翻译任务”（n 来自 `AheadOf`）；`RetranslateConfirmText`：“会重新请求‘{SubtitleTrackLabel.Name(track)}’的全部 {n} 批，产生费用。新译文全部成功之前，继续显示现有译文；重新翻译失败时，也不会覆盖现有译文。”（取代现有确认文案）；`CreateRequest` 填 `TrackLabel = SubtitleTrackLabel.Short(track.Track)`。
  - `TranslationTasksViewModel` 的行加 `TrackLabel`。
  - `CacheSettingsViewModel`：状态行“{简称} · {状态}”，简称为空时用“英语字幕”；删除确认第一段按 UX-SET-05，只有这个视频只有一行时省略“；这个视频的其他字幕轨不受影响”。
- `PlayerSubtitles` 在 `ApplyLoaded`、`SelectTrack`、`translations.Changed` 时重建 `TrackItems`（徽标由 `translations.StatusFor` + `TrackStatusText.Badge` 得出；没有 `translations` 时徽标为空）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 8b90632。Debug 构建 0 警告，90 项定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试**
  - `SubtitleTrackLabelTests.Short_labels`：`("mkv:4","en","SDH",false,Srt)` →“SDH · SRT”；无标题英文 ASS →“英语 · ASS”；外挂 `IsExternal = true` 的 Srt →“外挂 srt”。
  - `TrackStatusTextTests.Badges`：`(Translated, 670, 670, false)` →(“已翻译”, Done)；`(Partial, 300, 670, false)` →(“44%”, Partial)；`(Partial, 300, 670, true)` →(“翻译中 44%”, Running)；`IsQueued = true` →(“排队中”, Queued)；`(NotTranslated, 0, 0, false)` →(null, None)。
  - `PlayerSubtitlesTrackChoiceTests.Track_items_show_translation_badges`：两条轨，轨 A 有 ready 修订；断言 A 的 `Badge == "已翻译"`、B 为 null；B 开始挂起的任务后 B 变为“排队中”或“翻译中 0%”（看替身状态），A 不变。
  - `PlayerTranslationsTests.Other_track_progress_does_not_change_display`：当前轨 A，B 的任务写入结果；断言 `Display` 不变而 `Changed` 触发。
  - `TranslationPanelViewModelTests`：把“前面还有 n 个视频”的断言改为“前面还有 n 个翻译任务”；新增 `Retranslate_confirm_names_track`。
  - `TranslationTasksViewModelTests.Rows_show_track_label`。
  - `CacheSettingsViewModelTests.Rows_show_track_label_and_status`、`Empty_track_label_shows_default`、`Delete_prompt_mentions_other_tracks`（两行同视频时有后半句，单行时没有）、`Delete_stops_only_affected_keys`（另一条轨在翻译时只对要删的键调用 `stopAndWait`）。
- [x] **步骤 2：实现**：按 Interfaces。
- [x] **步骤 3：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~SubtitleTrackLabelTests|FullyQualifiedName~TrackStatusTextTests|FullyQualifiedName~PlayerSubtitles|FullyQualifiedName~PlayerTranslationsTests|FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~TranslationTasksViewModelTests|FullyQualifiedName~CacheSettingsViewModelTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T03：统一的下拉框

**目标与验收：** 设置页 10 个、翻译面板 2 个 `ComboBox` 全部换成 `DropdownBox`：菜单从框的正下方左对齐弹出（下方放不下时在上方），不盖住框；框不能输入、点击不选中文字；模型菜单底部有输入框和“使用”，回车或点“使用”生效；手柄 A 打开、方向键移动、A 选中、B 关闭。

**依赖与已知事实：** 现有 `ComboBox`：`SettingsPage.xaml` 的 `DevicePicker`、`Threshold`、`OriginalSizePicker`、`TranslationSizePicker`、`BottomOffsetPicker`、`OriginalModeTranslationPicker`、`CueStripPlacementPicker`、`ProviderPicker`、`ModelBox`（可输入）、`CursorSpeedPicker`；`TranslationPanel.xaml` 的 `ModelPicker`（可输入，`OnModelTextSubmitted`）、`EffortPicker`。`FocusDriver.Confirm`、`ClosePopup` 有 `ComboBox` 专用分支；`FocusDriver.Track(flyout)` 打开时聚焦 `Flyout` 内容里第一个可聚焦元素。`PlayerPage.OnPreviewKeyDown` 在焦点是 `TextBox` 时不处理快捷键。

**阅读入口：** UX-VIS-24、UX-TRN-06a、`architecture-input.md` 第 3、5.1 节；`polish.html` 的“下拉框”场景；`source/CineGloss.App.Windows/Input/FocusDriver.cs`；`SettingsPage.xaml(.cs)` 与 `TranslationPanel.xaml(.cs)` 里上述控件的事件处理。

**Files：**

- Create：`source/CineGloss.App.Windows/Controls/DropdownBox.xaml`、`DropdownBox.xaml.cs`。
- Modify：`SettingsPage.xaml(.cs)`、`TranslationPanel.xaml(.cs)`、`FocusDriver.cs`、`IconData.cs`（如需箭头图标）。
- 禁止写入：Presentation 的视图模型（选项和保存逻辑不变）。

**Interfaces：**

- Produces（App.Windows，命名空间 `CineGloss.App.Windows.Controls`）：
  - `public enum DropdownMark { None, Green, Amber, BluePulse, Grey }`
  - `public sealed record DropdownItem(string Label, string? Aside = null, DropdownMark Mark = DropdownMark.None, object? Value = null);`
  - `DropdownBox`：`IReadOnlyList<DropdownItem> Items`、`int SelectedIndex`（-1 时框里显示 `PlaceholderText`）、`string? Header`（不为空时为“选择块”样式：上方小字标题、下方值）、`bool CanOpen`（默认 true；false 时不显示箭头、不能点开）、`string? MenuNote`（菜单顶部的弱化说明）、`string? InputPlaceholder`（不为空时菜单底部显示输入框和“使用”）、`string? PlaceholderText`；事件 `SelectionChanged`（`EventHandler`）、`Opening`（`EventHandler`，打开前触发，供模型菜单去读模型列表后再设 `Items`）、`TextSubmitted`（`EventHandler<string>`，文本已去掉首尾空白且非空）。
  - 外观和动效按 UX-VIS-24：框 9 px 圆角、7% 填充、悬停 12%、打开时 20% 且箭头转 180°；菜单 14 px 圆角磨砂、与框间隔 6 px、最小宽度等于框宽、项高 36 px、当前项左侧冰蓝短竖条加白字、右侧 `Aside` 小字和 `Mark` 圆点、超过 8 项滚动；约 150 ms、下滑 4 px。
- 菜单用 `Flyout`（`Placement = BottomEdgeAlignedLeft`）+ `ListView`；打开时 `FocusDriver.Track`，焦点落在当前项；选中后关闭并把焦点还给框。

**失败与回滚：** 纯本地代码任务。某个设置项换控件后保存不生效时，对照原 `SelectionChanged` 处理逐项修正，不改视图模型。

**结果：** 340e23b。Debug 构建 0 警告，暂存源码搜索无 ComboBox。

### 实施步骤

- [x] **步骤 1：实现 `DropdownBox`**，再逐个替换上面 12 处，原有事件处理改接 `SelectionChanged` / `TextSubmitted` / `Opening`；`SettingsPage` 的“模型名”和翻译面板的“模型”都用 `InputPlaceholder`（文案按 UX-TRN-06a 和设置页规格）。
- [x] **步骤 2：删 `FocusDriver` 里的 `ComboBox` 分支**（`OpenComboBox`、`ComboIndex`、`FocusComboItem`、`CloseComboBox` 及其调用），`architecture-input.md` 第 3 节的对应说明在 T09 改写。
- [x] **步骤 3：运行**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug`，0 警告；暂存本任务文件后 `git grep -n -w ComboBox -- source/CineGloss.App.Windows` 没有结果。提交，填“结果”行。界面和手柄在 T09 检查。

## T04：字幕轨界面

**目标与验收：** “翻译”页汇总卡片顶部有“字幕轨”选择块（UX-TRN-06b），单轨时不能点开；菜单列出各轨和状态徽标，选择后与字幕菜单改选相同并提示；字幕菜单（UX-PLY-04）每条英文轨后显示同样的徽标；顶栏后台任务列表和翻译页的任务卡片每行带弱化色的字幕轨简称；设置“缓存”每行第二行是“简称 · 状态”。

**依赖与已知事实：** 字幕菜单在 `PlayerPage.xaml.cs` 第 855 行附近用 `subs.TrackItems` 生成；`SelectTrack` 返回提示文字（“字幕：…”）由页面显示为屏幕上方提示；顶栏任务列表在 `ShellPage.xaml.cs`（`TasksListHost`）；缓存行在 `CacheSettingsPanel.xaml.cs`。徽标颜色：`Done` 绿、`Partial` 琥珀、`Running` 蓝且闪烁、`Queued` 灰（用现有画刷，原型 `polish.html` 的“字幕轨与翻译”场景）。

**阅读入口：** UX-TRN-06b、UX-TRN-10、UX-PLY-04、UX-BRW-08、UX-SET-04；`polish.html`“字幕轨与翻译”场景；上面列的三个文件。

**Files：**

- Modify：`TranslationPanel.xaml(.cs)`、`PlayerPage.xaml.cs`（字幕菜单项、把 `PlayerSubtitles` 交给翻译面板）、`ShellPage.xaml.cs`、`CacheSettingsPanel.xaml.cs`。
- Presentation 原则上不改；确实缺接口时补上并补测试，写进 record.md。

**Interfaces：**

- Consumes：T02 的 `SubtitleTrackItem.Badge/BadgeKind`、`PlayerSubtitles.TrackItems`、`PlayerSubtitles.SelectTrack`、`TranslationTasksViewModel` 行的 `TrackLabel`、`CacheVideoItem`；T03 的 `DropdownBox`（`Header = "字幕轨"`，`CanOpen = 可选轨数 > 1`，`DropdownMark` 由 `TrackBadgeKind` 对应：`Done→Green`、`Partial→Amber`、`Running→BluePulse`、`Queued→Grey`）。
- Produces：无跨任务接口。

**失败与回滚：** 纯本地代码任务，修复后重跑构建。

**结果：** 044d4ef。Debug 构建 0 警告，模型目录的定向测试通过。

### 实施步骤

- [x] **步骤 1：实现**：选择块只列 `IsEnabled` 的轨；值为当前轨的 `Label`；选择时调用 `SelectTrack` 并显示它返回的提示；`TrackItems` 变化时刷新。“更多”菜单的 `RetranslateMenuItem` 文字改为“重新翻译这条字幕轨”，`PlayerPage.xaml.cs` 第 449 行的确认框标题改为“重新翻译这条字幕轨？”（正文已由 T02 的 `RetranslateConfirmText` 给出）。
- [x] **步骤 2：运行**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug`，0 警告。提交，填“结果”行。界面在 T09 检查。

## T05：返回键先退出全屏

**目标与验收：** 全屏时 Esc / 手柄 B 依次关闭卡片 → 菜单 → 控制栏焦点 → 面板 → 退出全屏 → 退出播放页，每次只做一项；不是全屏时跳过“退出全屏”；左上角返回按钮仍直接离开（全屏时先退全屏再返回）。

**依赖与已知事实：** `PlayerViewModel.Back()` 第 167 行；`PlayerViewModel.Handle` 第 148 行 `InputAction.Back => Back()`；`PlayerPage.ApplyAction` 第 956 行；Esc 在 `OnPreviewKeyDown`（菜单打开时直接 `vm.Back()`）；手柄在 `PlayerPage.Gamepad.cs`；返回按钮 `OnBackClick`。

**阅读入口：** `architecture-input.md` 第 1.2 节；`product-design-keys.md` 第 1、3 节；`polish.html`“返回键”场景；上述代码。

**Files：**

- Modify：`PlayerViewAction.cs`（加 `ExitFullScreen`）、`PlayerViewModel.cs`、`PlayerPage.xaml.cs`、`PlayerPage.Gamepad.cs`。
- Test：`PlayerViewModelNavigationTests.cs`、`PlayerViewModelLookupTests.cs`（改签名）。

**Interfaces：**

- Produces：`PlayerViewAction ExitFullScreen`；`PlayerViewModel.Back(bool isFullScreen)`；`PlayerViewModel.Handle(InputCommand command, bool isFullScreen = false)` 把 `isFullScreen` 传给 `Back`（只有 `Back` 用它）。
- Consumes：无。

**失败与回滚：** 纯本地代码任务。

**结果：** 7240173。Debug 构建 0 警告，播放器视图模型定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试** `PlayerViewModelNavigationTests.Back_exits_full_screen_before_player`：面板打开、全屏；连续调用 `Back(true)` 依次得到 `None`（关面板）、`ExitFullScreen`；`Back(false)` 得到 `ExitPlayer`。`Back_skips_full_screen_when_windowed`：没有面板时 `Back(false)` 直接 `ExitPlayer`。其余旧调用改为 `Back(isFullScreen: false)`。
- [x] **步骤 2：实现**：`PlayerPage` 用 `HostWindow.AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen` 作为参数；`ApplyAction` 处理 `ExitFullScreen`（只切回窗口）；`OnBackClick` 传 `false`。
- [x] **步骤 3：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerViewModel"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T06：横排卡片翻页与滚轮转发

**目标与验收：** 首页三行和详情页的“全部文件”“剧集”“演员”行：竖向滚轮在行上时滚动整页；标题行右侧有左右翻页按钮（放得下时隐藏，到头禁用），点右把第一张没完全显示的卡片翻到最前，点左让原来的第一张成为最后一张完整显示的；触摸板和 Shift+滚轮仍可横向滚动；手柄和键盘焦点不进入翻页按钮。

**依赖与已知事实：** 行是 `ScrollViewer Style="{StaticResource ShelfRowStyle}"`（`HomePage.xaml` 第 105、114、123 行，`TitleDetailPage.xaml` 第 81、93、101 行），内容是 `StackPanel`，`Padding="56,14,56,22"`、`Spacing="22"`；标题行有的只有 `TextBlock`，有的是带“全部 ›”的 `Grid` 或带季切换的 `StackPanel`。

**阅读入口：** UX-VIS-25、UX-BRW-02、UX-BRW-07、UX-BRW-12；`architecture-input.md` 第 5.2 节；`polish.html`“横排翻页”场景。

**Files：**

- Create：`source/CineGloss.Presentation/Library/ShelfPaging.cs`；`source/CineGloss.App.Windows/Controls/ShelfPager.xaml(.cs)`。
- Modify：`HomePage.xaml`、`TitleDetailPage.xaml`（标题行改为 `Grid`，右侧放 `ShelfPager`，`Target` 绑定该行的 `ScrollViewer`）、`IconData.cs`（左右箭头，已有则复用）。
- Test：新建 `source/tests/CineGloss.Presentation.Tests/Library/ShelfPagingTests.cs`。

**Interfaces：**

- Produces（`CineGloss.Presentation.Library`）：`public readonly record struct ShelfCard(double Start, double Width);`；`public static class ShelfPaging` 的 `double Next(IReadOnlyList<ShelfCard> cards, double offset, double viewport, double margin, double maxOffset)`、`double Previous(IReadOnlyList<ShelfCard> cards, double offset, double viewport, double margin)`，规则按 `architecture-input.md` 第 5.2 节。
- Produces（App.Windows）：`ShelfPager.Target`（`ScrollViewer` 依赖属性）。

**失败与回滚：** 纯本地代码任务。

**结果：** 9a10bda。Debug 构建 0 警告，4 项翻页测试通过；滚轮预案取决于 T09 实测。

### 实施步骤

- [x] **步骤 1：写测试** `ShelfPagingTests`：卡片宽 200、间距 22、`margin` 56、视口 1000，第 i 张 `Start = 56 + 222·i`，共 10 张，`maxOffset = 56 + 222·9 + 200 + 56 − 1000 = 1310`。`Next_moves_first_hidden_card_to_front`：`Next(…, 0, …) == 888`。`Previous_makes_old_first_card_last_visible`：`Previous(…, 888, …) == 222`。`Next_clamps_to_end`：`Next(…, 1200, …) == 1310`。`Previous_clamps_to_start`：`Previous(…, 100, …) == 0`。
- [x] **步骤 2：实现** `ShelfPaging` 与 `ShelfPager`：卡片位置用 `TransformToVisual(content)` 取；滚轮转发按 `architecture-input.md` 第 5.2 节，在 `Target.Content` 的 `PointerWheelChanged` 里处理。
- [x] **步骤 3：预案**：T09 实测竖向滚轮仍让行横向滚动时，改为在 `ShelfPager` 里给 `Target` 用 `AddHandler(UIElement.PointerWheelChangedEvent, handler, handledEventsToo: true)` 先记下外层位置，并在行的 `ViewChanging` 里把行的 `HorizontalOffset` 拉回、只滚外层；仍不行就把行的 `HorizontalScrollMode` 设为 `Disabled`，横向滚轮和 Shift+滚轮在处理器里用 `ChangeView` 手动横滚（这样触摸板两指横扫不再横滚，写进 record.md 和 PR 未验证项）。
- [x] **步骤 4：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~ShelfPagingTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T07：媒体库扫描进度与顶栏标记

**目标与验收：** 启动扫描、添加文件夹、立即重新扫描、监视器重扫时，浏览页顶栏任务标记左边出现“扫描媒体库”胶囊（转圈），点开或指向时浮层按文件夹显示进度；一轮结束后显示“新增 n 个视频”“移除 n 个视频”或“媒体库已是最新”，约 4 秒后淡出；设置“媒体库”的文件夹行显示扫描进度，扫描中“立即重新扫描”不可点。

**依赖与已知事实：** `LibraryService.ProcessQueueAsync` 串行处理队列，`SetScanning` 通过 `LibraryChanges.Notify()` 通知；`LibraryScanner.ScanAsync(root, ct)` 先 `TryEnumerate` 再识别；`ScanApplyResult(Added, Updated, Relinked, Missing)`；`LibrarySettingsViewModel.ScanText` 现在只写“正在扫描…”；顶栏任务标记是 `ShellPage.xaml` 的 `TasksButton`（第 82 行）。`LibraryServiceTests` 已有可控的延时替身和扫描计数仓储。

**阅读入口：** `architecture-library.md` 第 2、2.1、6 节；UX-NAV-02、UX-BRW-14；设置“媒体库”一行；`polish.html`“扫描与更新”场景；`LibraryService.cs`、`LibraryScanner.cs`、`LibrarySettingsViewModel.cs`、`ShellPage.xaml(.cs)`。

**Files：**

- Create：`source/CineGloss.Core/Library/LibraryScanStatus.cs`；`source/CineGloss.Presentation/Shell/ScanIndicatorViewModel.cs`。
- Modify：`ILibraryService.cs`、`LibraryScanner.cs`、`LibraryService.cs`、`LibrarySettingsViewModel.cs`、`AppServices.cs`、`ShellPage.xaml(.cs)`、`LibrarySettingsPanel.xaml(.cs)`；实现 `ILibraryService` 的测试替身同步改。
- Test：`LibraryScannerTests.cs`、`LibraryServiceTests.cs`、新建 `Presentation.Tests/Shell/ScanIndicatorViewModelTests.cs`、`LibrarySettingsViewModelTests.cs`。

**Interfaces：**

- Produces（Core `CineGloss.Core.Library`）：`public enum RootScanPhase { Waiting, Scanning, Done, Offline }`；`public sealed record RootScanState(long RootId, string Path, RootScanPhase Phase, int CheckedFiles);`；`public sealed record LibraryScanStatus(bool IsScanning, IReadOnlyList<RootScanState> Roots, int Added, int Missing) { public static LibraryScanStatus Idle { get; } = new(false, [], 0, 0); }`；`ILibraryService` 加 `LibraryScanStatus ScanStatus { get; }`、`event EventHandler? ScanStatusChanged;`。
- Produces（Infrastructure）：`LibraryScanner.ScanAsync(LibraryRoot root, IProgress<int>? checkedFiles, CancellationToken ct)`。
- Produces（Presentation `CineGloss.Presentation.Shell`）：`ScanIndicatorViewModel(ILibraryService library, IUiDispatcher dispatcher, ITimerFactory timers)`，属性 `bool IsVisible`、`bool IsScanning`、`string Text`（扫描中“扫描媒体库”，结束后为结果文字）、`IReadOnlyList<ScanFolderRow> Folders`；`public sealed record ScanFolderRow(string Path, string Status);`；结果文字和文件夹状态文字按 `architecture-library.md` 第 2.1 节；结束后 4 秒隐藏。
- Consumes：无。

**失败与回滚：** 纯本地代码任务。

**结果：** c3553f4。Debug 构建 0 警告，扫描器、扫描服务和视图模型定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试**
  - `LibraryScannerTests.Reports_checked_files`：根目录放 250 个文件（其中 3 个 `.mkv`），传一个同步记录数值的 `IProgress<int>` 替身（不用 `Progress<T>`，它异步回调）；断言依次报告 100、200、250。
  - `LibraryServiceTests.Scan_status_tracks_a_round`：两个根目录，一个离线；`Start()` 后在扫描中读 `ScanStatus`：`IsScanning`、第二个为 `Waiting`；`WhenIdleAsync` 后：`IsScanning` 为假、在线根目录 `Done`、离线根目录 `Offline`、`Added` 为在线根目录新增数；`ScanStatusChanged` 至少触发一次；扫描进度不调用 `LibraryChanges.Notify()`（只有现有的写入和结束通知）。
  - `ScanIndicatorViewModelTests`：`Shows_up_to_date_when_nothing_changed`（“媒体库已是最新”）；`Joins_added_and_removed`（`Added` 3、`Missing` 1 →“新增 3 个视频 · 移除 1 个视频”）；`Hides_after_four_seconds`（触发计时器后 `IsVisible` 为假）；`New_round_cancels_hide`；`Folder_rows_use_phase_text`（四种阶段的文字）。
  - `LibrarySettingsViewModelTests.Folder_row_shows_scan_progress`。
- [x] **步骤 2：实现**：`LibraryService` 在 `ProcessQueueAsync` 开始时建新一轮状态（已排队的根目录为 `Waiting`），入队时把新根目录加到本轮，扫描前置为 `Scanning`，结束后按结果置 `Done` / `Offline` 并累加；外壳在 `TasksButton` 左边放胶囊和浮层（同 `TasksFlyout` 的磨砂样式），播放页不显示。
- [x] **步骤 3：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~LibraryScannerTests|FullyQualifiedName~LibraryServiceTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~ScanIndicatorViewModelTests|FullyQualifiedName~LibrarySettingsViewModelTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T08：自动下载更新

**目标与验收：** 安装版默认自动下载：启动或手动检查发现新版本后直接后台下载，下载中和失败时不显示提示条，“关于”页显示进度或“下载更新失败，请重试”加“重试”；下载完成显示“新版本 x.y.z 已下载，下次启动时安装”加“立即重启”。“关于”页有“自动下载更新”开关（只有安装版显示），关掉后恢复“发现新版本 → 下载更新”的流程。

**依赖与已知事实：** `UpdateViewModel` 的阶段和文案已覆盖下载中、已下载、下载失败；`IsBannerVisible` 现在在 `Available`、`Downloading`、`Downloaded`、`DownloadFailed` 时为真；`CheckCoreAsync` 发现新版本后置 `Available`。`VelopackApp.Build().Run()` 默认在下次启动时安装已下载的包。设置由 `ISettingsStore` 读写，缺字段时用记录的默认值。

**阅读入口：** NFR-09、UX-SET-06、UX-SET-07；`architecture-release.md` 第 6 节；`polish.html`“扫描与更新”场景（提示条的几种状态和“关于”页的开关）；`source/CineGloss.Presentation/Settings/UpdateViewModel.cs`、`UpdateViewModelTests.cs`；`AboutSettingsPanel.xaml(.cs)`。

**Files：**

- Modify：`AppSettings.cs`（加 `UpdateSettings`）、`UpdateViewModel.cs`、`AboutSettingsPanel.xaml(.cs)`、`AppServices.cs`（构造参数）。
- Test：`UpdateViewModelTests.cs`。

**Interfaces：**

- Produces（Core）：`public sealed record UpdateSettings { public bool AutoDownload { get; init; } = true; }`；`AppSettings.Update`（`UpdateSettings`，默认 `new()`）。
- Produces（Presentation）：`UpdateViewModel` 构造加 `ISettingsStore settings`；属性 `bool AutoDownload { get; set; }`（写回设置）、`bool ShowsAutoDownload`（安装版为真）；检查发现新版本且 `AutoDownload` 为真时调用下载并记为静默；静默下载中或失败时 `IsBannerVisible` 为假；`CanDownload` 在失败后为真（“重试”）。
- Consumes：无。

**失败与回滚：** 纯本地代码任务。

**结果：** a02a39b。Debug 构建 0 警告，更新状态和设置读写的定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试**：`Auto_download_starts_after_startup_check`（替身返回新版本，断言调用了 `DownloadAsync`，下载中 `IsBannerVisible` 为假，完成后为真且 `BannerText` 为“新版本 x.y.z 已下载，下次启动时安装”）；`Auto_download_failure_hides_banner`（下载抛异常：`Stage == DownloadFailed`、`IsBannerVisible` 为假、`StatusText` 为“下载更新失败，请重试”、`CanDownload` 为真）；`Auto_download_off_only_prompts`（`AutoDownload = false`：没有调用下载，`BannerActionText == "下载更新"`）；`Manual_check_also_auto_downloads`。现有测试构造时设置替身 `AutoDownload = false`，断言不变。
- [x] **步骤 2：实现**；“关于”页开关的说明文字按设置页规格。
- [x] **步骤 3：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~UpdateViewModelTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~JsonSettingsStoreTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T09：集成检查、文档登记与 PR

**目标与验收：** 全量测试通过；用真实片源和旧数据目录走一遍各项主流程；规格去掉“尚未实现”并改写为现状；登记验收、开 PR，把用户检查清单交给用户。

**结果：** f258002。Debug 构建 0 警告、0 错误。全量测试 1192 通过，7 项显式测试跳过。旧缓存、下拉菜单位置、扫描标记和结果、Esc 及左右翻页已验证。S06E03 补验确认了真实排队、在第 2 批成功后手动停止、切轨恢复译文和单轨删除。修正后台任务行长片名截断轨名后，构建和 34 项定向测试通过。[PR #72](https://github.com/junhao68777-glitch/cine-gloss/pull/72) 的 Windows CI 通过。见[验收](../acceptance.md)。

### 实施步骤

- [x] **步骤 1：全量构建和测试**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug` 0 警告；`dotnet test source/CineGloss.slnx` 全部通过（显式测试除外）。失败时回到对应任务修复，只重跑失败项。
- [x] **步骤 2：用旧数据启动**：`Remove-Item -Recurse -Force tmp/appdata-polish -ErrorAction SilentlyContinue; Copy-Item -Recurse tmp/appdata-m4-t12 tmp/appdata-polish`；`$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-polish'`；新建 `tmp/polish-shots/`。`scripts/Start-App.ps1`（后台）。判据：启动不报错；浏览页顶栏出现扫描胶囊，结束后显示结果文字并消失（截图 `t09-scan`、`t09-scan-done`）；设置 → 缓存列表的旧条目仍在，第二行为“英语字幕 · …”（截图 `t09-cache-old`）；设置页各下拉框从框下方弹出（截图 `t09-dropdown`）。
- [x] **步骤 3：两条字幕轨**：打开 S06E03（`scripts/Start-App.ps1 -File "<完整路径>"`）；在“翻译”页记下当前轨，点“开始翻译”；第 2 批成功后在选择块里换到另一条英文轨（截图 `t09-track-menu`，菜单里第一条显示“翻译中 xx%”），点“开始翻译”：判据为状态“排队中”、说明“前面还有 1 个翻译任务”（截图 `t09-queued`）；第一条翻完后第二条开始，第 2 批成功后点“停止翻译”；切回第一条：直接显示译文、状态“已翻译”，不再发请求（截图 `t09-rerun-track-back`）；字幕菜单两条轨分别为“已翻译”“xx%”（截图 `t09-rerun-subtitle-menu`）；设置 → 缓存有这一集的两行，删除第二条那一行后第一条仍是“已翻译”（截图 `t09-rerun-cache-tracks`）。数据目录提示未配置 Key 时按“执行授权”第 3 条停下。
- [x] **步骤 4：返回键**：播放中按 F 全屏，按 Esc：仍在播放页且退出全屏；再按 Esc 回到浏览页（截图 `t09-esc`）。
- [x] **步骤 5：横排翻页**：首页把指针停在“最近添加的电视剧”行上滚动鼠标滚轮（`Invoke-AppWindow.ps1` 不支持滚轮时，此项记“未验证（用户检查）”）；点右翻页按钮、左翻页按钮各一次（截图 `t09-shelf-next`、`t09-shelf-prev`），判据按 UX-VIS-25。滚轮仍横滚时执行 T06 步骤 3 的预案并重跑本步。
- [x] **步骤 6：结束应用**，按进程 ID 结束本次启动的 CineGloss 进程。
- [x] **步骤 7：文档登记**：
  - 删去各规格文档里本计划已实现的“目标规则，尚未实现”（requirements 两份的对应条目不带此标注则不动；`product-design-*.md` 各节开头的标注行；`architecture-translation-cache.md` 第 3 节、`architecture-translation.md` 第 7.2 节、`architecture-library.md` 第 2.1 节、`architecture-release.md` 第 6 节“自动下载”、`architecture-input.md` 第 1.2、3、5 节）；`architecture-translation-cache.md` 第 4 节按第 3.5 节改写为“按字幕轨删除翻译缓存”，第 3.5 节并入后删除；`architecture-release.md` 第 6 节把“有新版时在浏览页顶部提示；用户点‘下载更新’后下载”改为按自动下载开关的现状；`architecture-input.md` 第 3 节“下拉框由应用直接打开、选中”一句改为按弹出菜单处理；`architecture.md` 第 4.1 节 `media_translation` 一行改为“媒体 ID + 轨道 ID → `source_hash`、字幕轨简称、链接时间；按它查视频和字幕轨的翻译状态”。偏离规格的地方（如 T06 预案）按实际写。每份改过的文档更新日期和版本，写一句改了什么，仍不超过 20 KB。
  - 新建 `docs/tasks/2026-12-05-polish/acceptance.md`（用途、日期两行；表格 A01～A08 对应 T01～T08 的自动检查，A09 为本任务步骤 2～5，每项“通过 / 失败 / 未验证”、日期、依据；“用户检查”一节列出步骤 9 的清单）；`record.md` 补上遇到的问题和偏差，开头写 3～5 行摘要。
  - `docs/status.md`：“进行中任务”保留本任务一行并注明“等用户检查”；“下一步”删去本任务那一段；“未完成”加“横排卡片滚轮手感、下拉框动画、手柄操作下拉框只由用户检查”。
  - 本计划：勾选、各任务“结果”行、计划状态。
- [x] **步骤 8：提交并开 PR**：只暂存本任务改动的路径，提交；`git push -u origin feat/polish`；`gh pr create --base main --title "feat: per-track translation, back key, auto update, scan marker, dropdowns and shelf paging"`，正文写做了什么、需求 ID（TRN-15、TRN-19、TRN-23、LIB-01、NFR-09、INP-01、INP-02）、实际验证了什么（引用 acceptance.md 的编号）、哪些未验证、改写了哪些测试，不署名。等 CI：失败按全局约束修复后推送。CI 绿灯后结束，不合并。
- [x] **步骤 9：交给用户检查**：在回复里列出：
  1. 指针停在卡片行上滚动鼠标滚轮，整页上下滚动，不再横滚；触摸板两指横扫仍能横滚。
  2. 下拉框：从框下方弹出、不盖住框，动画顺滑；“翻译”页的模型框点击时文字不变蓝；手柄 A 打开、方向键移动、A 选中、B 关闭。
  3. 手柄 B：全屏时先退出全屏，再按一次退出播放页。
  4. “字幕轨”选择块和字幕菜单的状态圆点颜色、“翻译中”蓝点闪烁是否和原型一致。有长片名任务时核对后台任务列表仍能显示字幕轨简称。
  5. 安装版的自动下载要等下一个正式版发布后，在已安装的旧版本上确认：发现新版本后不弹“发现新版本”，下载完成后出现“已下载，下次启动时安装”，重启后是新版本。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（`git log`、`git status`、测试），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 的 `feat/polish` 分支上实施全部任务，每完成一个任务提交一次；全部任务完成后在 T09 开一个 PR，不按任务分别开 PR。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`；执行前已有的、与本计划无关的用户改动（如 `README.md`）不提交，也不 stash 或还原。
  - 规划文档随 T01 步骤 1 单独提交；T01 的 record.md 随 T01 的代码提交。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次并推送到同一分支，使工作区不留本计划的未提交改动。
  - 未列入执行授权的合并、发布或部署不执行。
