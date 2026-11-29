# M6 媒体库实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 添加存放视频的文件夹后，软件后台扫描、按文件名识别电影和剧集、截帧并读出技术信息；填了 TMDB Key 时抓取海报和资料；首页三行、电影 / 电视剧海报墙、详情页（剧集分季）、搜索浮层、“重新匹配”可用，并且全部能用手柄操作（LIB-01～LIB-03、LIB-05）。剧集背景用上 TMDB 资料，`series_key` 换成 TMDB 形式后仍能找到旧的对照表。

**架构：** Core `CineGloss.Core.Library` 放模型、`IMediaIdentifier` 链、`ILibraryService` / `IMetadataService` 接口和变化通知 `LibraryChanges`；Infrastructure 放扫描器与文件夹监视（`Library/`）、SQLite 仓储（`Storage/SqliteLibraryRepository`）、无画面 libmpv 探测截帧（`Mpv/MpvMediaProber`）、TMDB 客户端（`Metadata/`）和两条后台队列（截帧串行、TMDB 最多 4 并发）。Presentation 放浏览页 ViewModel（首页、海报墙、详情、搜索、重新匹配、设置“媒体库”组）；App.Windows 放页面、卡片控件、文件夹选择框和主题资源。数据按“作品”（`library_title`）分组：电影一条、剧一条，TMDB 绑定和资料都在作品上，`media_item` 只引用它。

**技术栈：** .NET SDK 10.0.404；WinUI 3 `Microsoft.WindowsAppSDK` 1.8.260921001（App.Windows 目标 `net10.0-windows10.0.19041.0`，文件夹选择用 `Microsoft.Windows.Storage.Pickers.FolderPicker`）；`Microsoft.Data.Sqlite` 10.0.15；`CommunityToolkit.Mvvm` 8.4.2；libmpv v0.42.0 LGPL（规划时核实其 FFmpeg 带 `--enable-libzimg`、`--enable-libplacebo`，含 `zscale`、`tonemap` 滤镜）；测试 `xunit.v3` 4.0.3。**M6 不新增 NuGet 包**：TMDB 用 `HttpClient` + `System.Text.Json`，模糊背景用 WinUI 自带的 `AcrylicBrush`。

**规格：**

- 媒体库方案：`E:\watch\docs\architecture\architecture-library.md`（v1.0，本计划规划时从 architecture-player 第 6 节拆出并补全）；
- 总览：`E:\watch\docs\architecture\architecture.md` 第 2.2 节接口、第 4 节存储、第 5 节密钥与日志（v1.13）；剧集背景：`E:\watch\docs\architecture\architecture-translation.md` 第 8 节（v1.5，本计划补 `series_key` 回退）；
- 界面：`E:\watch\docs\product-design\product-design.md` 第 1 节、第 2.2～2.4 节、第 3 节 UX-BRW-01～11、第 4 节“媒体库”组（v1.4）；按键：`E:\watch\docs\product-design\product-design-player.md` 第 6.2 节；原型 `E:\watch\docs\product-design\prototypes\browse.html`；
- 需求：`E:\watch\docs\requirements.md` LIB-01～LIB-05、TRN-02、TRN-18、NFR-06；
- 本计划“规格依据”节记录会话中定下、规格里没写的决定。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。T02～T06 都依赖 T01 的仓储和服务；T04～T06 依次改同一批文件（`ShellPage`、`PageNavigator`、`ILibraryRepository`、`SqliteLibraryRepository`、`GamepadKeyTable`）；每个任务的 PR 合并后才开始下一个。T07 需要用户的 TMDB Key、真实片源和真手柄。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-29-m6-library\plan\plan.md`

**创建时间：** 2026-11-29 21:30（UTC+08:00）

**计划状态：** 已完成（2026-11-29，最终 SHA `4682f43`）

## 规格依据

### 会话中定下的决定（2026-11-29，用户：“1-8 都按推荐”）

1. **`series_key` 回退**：作品绑定 TMDB 后，剧集背景的键用 `tmdb:tv:<id>` / `tmdb:movie:<id>`；查已有背景时先查这个键，没有再查该集文件名识别出的键（如 `tv:game of thrones`）。新生成的背景存在 TMDB 键下。已锁定的翻译修订照旧按“键 + 修订号”找到对照表。
2. **作品表**：新增 `library_title`，电影一条、剧一条，按文件名识别出的 `series_key` 分组；TMDB ID、片名、简介、评分、类型、海报、背景图、角色名都存在作品上；重新匹配只改这一行，媒体 ID、观看历史、翻译缓存不变（LIB-03）。
3. **移动后重新关联**：扫描遇到索引里没有的文件时，如果某个旧条目的文件名（不含目录，忽略大小写）、大小、修改时间都相同，而旧路径的文件已不存在，就把旧条目改到新路径，不新建条目。
4. **不做季号手选**：季号冲突（文件名季号与 `Season n` 目录不一致）按识别失败处理：作品类型记为电影、片名用文件名，放进电影墙，能播放，能“手动匹配资料”（只搜电影）。删掉 roadmap 和 architecture 里“由用户手选”的说法。
5. **剧集海报的翻译状态**：剧集海报只在有一集正在翻译时显示“翻译中 xx%”（取那一集的进度），其他情况不显示；各集卡片显示各自的状态。电影海报显示它的文件的状态；电影有多个文件时按“翻译中 > 已翻译 > 部分翻译 > 未翻译”取最靠前的一个。
6. **单独打开的文件不进海报墙**：用“打开文件”打开、不在任何媒体库文件夹里的视频只出现在最近观看和“继续观看”；之后它所在的文件夹被添加时，扫描按路径接管这个条目。
7. **TMDB Key 两种都收**：输入是 32 位十六进制时当 v3 API Key，放查询参数 `api_key`；否则当 v4 读访问令牌，放 `Authorization: Bearer`。任何日志都不写请求 URL 和请求头。走系统代理（`SocketsHttpHandler` 默认读取 Windows 代理设置）；规划时本机经系统代理访问 `api.themoviedb.org` 返回 401（未带 Key）、`image.tmdb.org` 返回 404（空路径），即可达。
8. **TMDB 来源声明**：M6 写在设置“媒体库”组底部：“影视资料来自 TMDB；本产品与 TMDB 无隶属关系”；M7 的“关于”页再放一份（roadmap m7/settings-rest 已有）。

### 规划时定下的实现决定

| 项目 | 决定 |
| --- | --- |
| 任务拆分 | roadmap 原来的 4 个任务改为 6 个代码任务加收尾：T01 扫描与识别（合并原 `m6/identify`）、T02 截帧与技术信息、T03 TMDB、T04 海报墙与首页、T05 详情页与重新匹配、T06 搜索、T07 用户检查与收尾 |
| 扫描范围 | 递归枚举 `.mkv`、`.mp4`（扩展名忽略大小写）；`EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = ReparsePoint \| Hidden \| System }` |
| 未变化的文件 | 路径在索引里、大小和修改时间（毫秒）相同、`identify_version` ≥ 识别链版本、未标记缺失：跳过，不重新识别 |
| 离线与缺失 | 根目录 `Directory.Exists` 为假或枚举中抛 `IOException` / `UnauthorizedAccessException`：本次视为离线，不改索引。根目录在线但文件没找到：标记 `is_missing = 1`，从海报墙隐藏，记录保留 |
| 文件夹监视 | 每个根目录一个 `FileSystemWatcher`（含子目录，`InternalBufferSize = 65536`）；任一相关事件后去抖 2 秒，再对整个根目录做一次增量扫描（未变化的文件只比较大小和时间，代价小）；`Error` 事件（缓冲溢出）立即重扫该根目录。所有扫描串行，同一根目录排队中的请求合并为一个 |
| 移除文件夹 | 不弹确认；`media_item.root_id` 置空，条目不再出现在海报墙，观看历史和翻译缓存保留 |
| 识别链版本 | `IMediaIdentifier.Version`；`MediaIdentifierChain.Version` 取各识别器版本之和。V1 只有 `FileNameMediaIdentifier`（版本 = `FileNameIdentifier.Version` = 1） |
| 分组键 | `library_title.group_key` = 识别结果的 `SeriesKey`；识别失败时为 `file:<媒体 ID>`，类型电影，片名为文件名（不含扩展名） |
| 作品的“添加时间” | 作品下文件 `media_item.created_utc` 的最大值，查询时计算，不另存 |
| 截帧与探测 | 每个文件两个短命的 libmpv 句柄：先探测（`vo=null`、`ao=null`、`pause=yes`、`start=10%`）读 `track-list`、`video-params`、`duration`，再截帧（`vo=image`、`ao=null`、`start=10%`、`frames=1`、`vo-image-format=jpg`、`vo-image-jpeg-quality=85`、`vo-image-outdir=<临时目录>`），帧宽缩到 640（`scale=640:-2`）。每个阶段限时 30 秒。HDR 源（`video-params/gamma` 为 `pq` 或 `hlg`）的色调映射按 T02 步骤 1 的实测结果定 |
| 截帧范围 | 在媒体库里（`root_id` 非空）或在观看历史里、未缺失、`probe_version` 为空或小于当前版本的条目；串行执行。失败也写入版本号（技术信息为空），文件大小或修改时间变化时清空版本号重做 |
| 缓存文件 | 截帧 `Cache\frames\<媒体 ID>.jpg`；海报 `Cache\posters\tmdb-<movie\|tv>-<id>-poster.jpg`，背景图 `…-backdrop.jpg`。数据库只存文件名，路径由 `AppDataPaths` 拼出 |
| TMDB 接口 | 基址 `https://api.themoviedb.org/3/`，图片 `https://image.tmdb.org/t/p/<尺寸><路径>`；所有请求带 `language=zh-CN`；单次请求超时 20 秒。电影：`search/movie?query=&year=`，有年份且无结果时去掉年份再搜一次；`movie/{id}?append_to_response=credits`。剧：`search/tv?query=`；`tv/{id}?append_to_response=aggregate_credits`；本地有的每一季 `tv/{id}/season/{n}` 取集名。“测试连接”用 `authentication`。取搜索结果第一条 |
| TMDB 字段 | 片名（`title` / `name`）、原名、简介、评分（`vote_average`，0 视为无）、类型名、上映或首播日期、电影时长（分钟）、季数、海报（`w342`）、背景图（`w780`）、角色名（演员表前 20 个 `character`，去重去空）、集名 |
| TMDB 队列 | 最多 4 个请求同时进行；同一作品排队中或进行中时不重复加入。429 按 `Retry-After`（秒；缺省等 1 秒）等待后重试，最多重试 3 次；其他失败不重试，作品标 `failed`。没有结果标 `unmatched`。没配置 Key 时不发任何请求，作品保持 `pending` |
| TMDB 触发 | 启动时（`pending` 和 `failed`）、扫描产生新作品后（`pending`）、保存或更换 Key 后（`pending` 和 `failed`） |
| 浏览页刷新 | 页面在显示时订阅 `LibraryChanges.Changed` 和 `TranslationQueue.Changed`，用 1 秒的节流器合并后重新加载 |
| 详情页主按钮 | 播放目标：电影取最近看过的文件，否则按路径排第一的文件；剧取最近看过的一集，否则季、集最小的一集。目标有观看记录且未看完：“继续播放 [第 x 季 第 y 集] mm:ss”加“从头播放”；目标已看完或没有记录：“播放 [第 x 季 第 y 集]”（剧带季集，电影不带），从头播放，不显示“从头播放” |
| 首页“全部 ›” | 继续观看 → 最近观看页；电影 → 电影墙；电视剧 → 电视剧墙。每行最多 20 张卡片 |
| 首页空状态 | 没有任何媒体库文件夹时只显示两张大卡片（UX-NAV-10），不显示“继续观看” |
| 搜索 | 片名、TMDB 片名、原名、文件名（不含扩展名）包含输入文字即命中（ASCII 忽略大小写）；片名以输入开头的排前面，其余按添加时间倒序；最多 20 条；只搜海报墙里的作品 |
| 开发用文件夹 | Debug 构建读环境变量 `CINEGLOSS_DEV_LIBRARY`（分号分隔的路径），启动时把还没添加的路径加进媒体库；`scripts/Start-App.ps1` 加 `-Library <路径>` 参数设置它。Release 构建不读 |

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文。
- 构建环境：每个 shell 先 `source tmp/m1-env.sh`（Git Bash）或设置同样的环境变量（NuGet 缓存、`TEMP` 在 E 盘，代理 `127.0.0.1:10808`）。解决方案路径 `source/CineGloss.slnx`。
- 流程（roadmap 2.1）：
  - 改代码的任务（T01～T06）一个分支 `m6/<名称>` 和一个 PR，分支从最新的 `main` 拉出；名称见“任务与依赖”；
  - 提交信息带类型前缀和任务编号（如 `feat: scan library folders and group titles (T01)`），末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`；描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 合并条件：本任务验收满足，且 PR 最新提交的检查全部结束并为 `pass`。等 CI 用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`；有 `pending` 时不合并；
  - 合并用 `gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；
  - 只改文档的提交（规划文档、T07 收尾、计划登记）不开分支和 PR，自审后直接提交到 `main` 并推送；计划复选框和结果行的登记并进下一个任务的 PR；
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- C# 代码：可空引用开启，警告视为错误；不写占位类型；接口只加本计划用到的成员。新文件按职责放进现有目录；单个 `.xaml.cs` 超过 400 行时把独立部分拆成控件。
- 依赖方向（`ProjectDependencyTests`）：Core 不加包、不引用 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；`FileSystemWatcher`、HTTP、SQLite、libmpv 只在 Infrastructure；WinUI、文件夹选择框、`FocusManager` 只在 App.Windows。
- 已有测试不删除、不放宽；改动接口时同步更新受影响的测试替身。`SqliteMigratorTests` 里断言的最新版本号随每次新迁移更新。
- 数据库迁移：T01 `0007_library.sql`、T02 `0008_media_probe.sql`、T03 `0009_metadata.sql`，只加表和列，不改已有列。
- 密钥（TRN-02）：TMDB Key 只经 `ISecretStore` 读写，`TargetName = CineGloss/tmdb/default`；只在发请求前读取；不进 `settings.json`、数据库、日志、异常消息、测试输出、PR 和文档。开发者不读取、不打印、不复制用户的 Key，也不替用户在界面里输入 Key。
- 日志只写白名单字段：`tmdb <接口类别> <状态码> <毫秒>`、`library scan <根目录 ID> <新增>/<更新>/<重新关联>/<缺失> <毫秒>`、`probe <媒体 ID> <ok|failed> <毫秒>`；不写 URL、请求头、文件路径和其他用户数据。
- 配色：新页面和新控件只用 `Themes/BrowseTheme.xaml` 里的画刷，不写死颜色；已有页面（`ShellPage`、`RecentPage`、`SettingsPage`）只在本计划改到的地方换成画刷，其余留给 M7。
- 手柄：从 M6 起每个新页面都要能用手柄操作（roadmap M5 末尾）；浏览页按键见 product-design-player 6.2。
- 开发启动一律用 `scripts/Start-App.ps1`；数据目录用 `tmp/appdata-m6-<任务>`；需要模拟手柄时先设 `CINEGLOSS_GAMEPAD_EMULATION=1`，用 `scripts/Send-Gamepad.ps1` 发键。启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`。
- 测试素材：扫描测试在 `TestPaths.NewTempDirectory()` 里建空文件；截帧测试用 CI 也会生成的 `tmp/samples/sample.mkv` 和 T02 新增的 `tmp/samples/hdr10.mkv`；界面检查用 T01 新增的 `scripts/New-LibrarySamples.ps1` 生成的 `tmp/samples/library/`。真实片源（路径在 `CLAUDE.local.md`）只读使用，只用于 T02 步骤 1 的对照和 T07。
- 开发者检查不调用 AI 接口，不按“开始 / 继续翻译”“测试连接”。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/Start-App.ps1`、`scripts/New-TestSamples.ps1`、`scripts/samples/expected-tracks.json`、`scripts/New-LibrarySamples.ps1`（新建）、本计划集文件夹 `docs/tasks/2026-11-29-m6-library/`、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture-library.md`、`docs/architecture/architecture.md`（第 2.2、3、4、5 节）、`docs/architecture/architecture-translation.md`（第 8 节）、`docs/product-design/product-design.md`（第 1、3、4 节）、`docs/product-design/product-design-player.md`（第 6.2 节）、`E:\watch\tmp\` 下的临时目录。
- 禁止：新增 NuGet 包；改 `.github/workflows/`；安装软件；在 C 盘写测试或开发数据；把真实片源、其字幕或截帧放进仓库（只允许写到不入库的 `tmp/` 下）。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署等均未授权。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条相关主流程；CI 跑全部测试。界面检查用截图并读图，判据写在各步骤里。真实 TMDB 请求、真实片源的 HDR 截帧观感、真手柄手感记为“未验证（T07 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 每个代码任务推送 `m6/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支；
  - 只改文档的提交直接推送到 `main`；
  - 运行本计划列出的构建、测试、脚本，启动开发构建并截图；在 `tmp/` 下建临时目录、目录联接（`mklink /J`，测试用）和样片；
  - T02 步骤 1 只读打开真实片源的一集做截帧对照，结果写到 `tmp/m6-frames/`；
  - 系统凭据里已有 `CineGloss/tmdb/default` 时（`cmdkey /list:CineGloss/tmdb/default` 能列出），T03 步骤 12 在开发构建里让应用用它请求 TMDB（每次检查最多约 30 个请求）。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| HDR10 片源截出的帧发灰、偏淡 | 截帧颜色与播放页在 SDR 显示下看到的接近；实测不可接受时记为已知限制，不阻塞 | T02 步骤 1 的对照实验；`MpvMediaProberTests.Probes_hdr10_sample_and_writes_frame`；T07 U03 |
| 移动硬盘换了盘符、改了文件夹名 | 观看历史、TMDB 绑定、翻译状态跟着条目走，媒体 ID 不变 | T01 `SqliteLibraryRepositoryTests.Relinks_moved_file_keeping_media_id_and_history`、`LibraryScannerTests.Moved_root_relinks_items` |
| 绑定 TMDB 后同剧下一集找不到已有对照表 | 先查 TMDB 键，再查文件名键，复用已有对照表 | T03 `SeriesContextPreparerTests.Reuses_context_under_fallback_key`、`SeriesRequestsTests.Bound_title_uses_tmdb_key_with_file_name_fallback` |
| 国内网络连不上 TMDB 或返回 429 | 作品标 `failed`，用截帧当海报，海报墙照常；429 按 `Retry-After` 重试最多 3 次 | T03 `TmdbMetadataProviderTests.Retries_after_429_up_to_three_times`、`MetadataServiceTests.Failure_marks_failed_and_retries_on_start` |
| 文件夹里有上千个文件、监视事件密集 | 扫描在后台串行，界面不卡；事件合并成一次扫描 | T01 `LibraryServiceTests.Watcher_events_are_debounced_into_one_scan`；T01 步骤 11 的开发者检查 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Library/LibraryTypes.cs` | `MediaFileInfo`、`LibraryRoot`、`ScannedFile`、`IndexedFile`、`ScanChanges`、`ScanApplyResult`、`LibraryTitleSummary`、`LibraryFileEntry`、`LibraryTitleDetail` | T01（T02、T03 加 init 属性） |
| `source/CineGloss.Core/Library/MediaIdentifiers.cs` | `IMediaIdentifier`、`FileNameMediaIdentifier`、`MediaIdentifierChain` | T01 |
| `source/CineGloss.Core/Library/ILibraryService.cs` | 文件夹增删、重扫、扫描状态（给设置页和首页用） | T01 |
| `source/CineGloss.Core/Library/LibraryChanges.cs` | 媒体库变化通知 | T01 |
| `source/CineGloss.Core/Abstractions/ILibraryRepository.cs` | 媒体库仓储接口 | T01（T02、T03、T06 加成员） |
| `source/CineGloss.Infrastructure/Storage/Migrations/0007_library.sql` | `library_root`、`library_title`、`media_item` 新列 | T01 |
| `source/CineGloss.Infrastructure/Storage/SqliteLibraryRepository.cs` | 扫描写入、重新关联、作品查询；后续任务的探测、资料、搜索 | T01～T06 |
| `source/CineGloss.Infrastructure/Library/LibraryScanner.cs` | 枚举根目录、找出变化、调用识别链、写入 | T01 |
| `source/CineGloss.Infrastructure/Library/LibraryWatcher.cs` | `ILibraryWatcher`、`FileSystemLibraryWatcher` | T01 |
| `source/CineGloss.Infrastructure/Library/LibraryService.cs` | `ILibraryService` 实现：串行扫描队列、去抖、启动扫描 | T01 |
| `source/CineGloss.Infrastructure/Storage/AppDataPaths.cs` | 加 `PostersDirectory`、`FramesDirectory` | T02 |
| `source/CineGloss.Core/Library/MediaProbe.cs` | `MediaTechInfo`、`VideoDynamicRange`、`IMediaProber`、`MediaProbeResult`、`ProbeTarget` | T02 |
| `source/CineGloss.Infrastructure/Mpv/MpvMediaProber.cs` | 两个无画面 libmpv 句柄：探测与截帧 | T02 |
| `source/CineGloss.Infrastructure/Library/MediaProbeWorker.cs` | 截帧串行队列 | T02 |
| `source/CineGloss.Infrastructure/Storage/Migrations/0008_media_probe.sql` | `media_item` 的截帧和技术信息列 | T02 |
| `source/CineGloss.Core/Library/MetadataTypes.cs` | `MetadataCandidate`、`MediaMetadata`、`EpisodeName`、`MetadataState`、`MetadataException`、`IMetadataProvider`、`MetadataSecrets` | T03 |
| `source/CineGloss.Core/Library/IMetadataService.cs` | 给界面用的资料服务：候选搜索、重新匹配、Key 变化、测试连接 | T03 |
| `source/CineGloss.Infrastructure/Metadata/TmdbMetadataProvider.cs` | TMDB 请求、鉴权、429 重试、图片下载 | T03 |
| `source/CineGloss.Infrastructure/Metadata/TmdbJson.cs` | TMDB 响应解析 | T03 |
| `source/CineGloss.Infrastructure/Library/MetadataService.cs` | TMDB 队列与匹配流程 | T03 |
| `source/CineGloss.Infrastructure/Storage/Migrations/0009_metadata.sql` | 作品资料列、`library_episode_name` | T03 |
| `source/CineGloss.Core/Library/MediaItem.cs` | 加 `TitleBinding` | T03 |
| `source/CineGloss.Core/SeriesContext/SeriesRequests.cs` | 从媒体项构造 `SeriesRequest`、带回退键的查找 | T03 |
| `source/CineGloss.Core/Translation/Queue/TranslationSnapshots.cs` | `SeriesRequest` 加 `FallbackSeriesKey`、`Facts`；`SeriesFacts` | T03 |
| `source/CineGloss.Core/SeriesContext/SeriesContextPreparer.cs`、`SeriesContextPrompt.cs` | 回退查找；请求正文带 TMDB 资料 | T03 |
| `source/CineGloss.Presentation/Settings/LibrarySettingsViewModel.cs` | 设置“媒体库”组 | T01（T03 加 TMDB Key） |
| `source/CineGloss.App.Windows/Controls/LibrarySettingsPanel.xaml(.cs)` | 设置“媒体库”组界面 | T01、T03 |
| `source/CineGloss.App.Windows/Files/LibraryFolderPicker.cs` | 系统文件夹选择框 | T01 |
| `source/CineGloss.App.Windows/Themes/BrowseTheme.xaml` | 浏览页浅色 / 深色画刷 | T01 |
| `source/CineGloss.Presentation/Library/*.cs` | `LibraryImages`、`TitleStatus`、`PosterCardItem`、`PosterWallViewModel`、`HomeViewModel`、`ReloadThrottle`、`TitleDetailViewModel`、`MediaTechText`、`RematchViewModel`、`SearchViewModel` | T04～T06 |
| `source/CineGloss.Presentation/Navigation/PageKey.cs`、`NavigationStack.cs` | 加页面与 `PageRequest` | T04 |
| `source/CineGloss.App.Windows/Controls/PosterCard.xaml(.cs)`、`WideCard.xaml(.cs)` | 海报卡片、横版卡片 | T04 |
| `source/CineGloss.App.Windows/Pages/HomePage.xaml(.cs)`、`LibraryWallPage.xaml(.cs)`、`TitleDetailPage.xaml(.cs)` | 首页、海报墙、详情页 | T01、T04、T05 |
| `source/CineGloss.App.Windows/Controls/RematchDialog.xaml(.cs)` | 重新匹配对话框 | T05 |
| `source/CineGloss.App.Windows/Controls/SearchFlyout.xaml(.cs)` | 搜索浮层 | T06 |
| `source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)`、`Navigation/PageNavigator.cs`、`AppServices.cs`、`App.xaml(.cs)` | 导航项、路由、依赖注入、启动 | T01～T06 |
| `source/CineGloss.Core/Input/InputAction.cs`、`GamepadBindings.cs`、`KeyboardBindings.cs`；`source/CineGloss.Presentation/Settings/GamepadKeyTable.cs` | 搜索动作、Y 和 Ctrl+F、按键表 | T05、T06 |
| `scripts/New-LibrarySamples.ps1`、`scripts/Start-App.ps1` | 界面检查用的媒体库样片；`-Library` 参数 | T01 |
| `scripts/New-TestSamples.ps1`、`scripts/samples/expected-tracks.json` | 加 `hdr10.mkv` | T02 |
| `docs/tasks/2026-11-29-m6-library/acceptance.md`、`record.md` | 验收与记录 | T01 建立，各任务登记 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 `m6/library-scan` | 添加文件夹、扫描、识别、作品分组、监视、设置“媒体库”组、首页空状态 | 无 | Core `Library/`、`Abstractions/ILibraryRepository.cs`；Infrastructure `Library/`、`Storage/`（0007、仓储）；Presentation `Settings/LibrarySettingsViewModel.cs`；App.Windows 设置面板、首页、选择框、主题、依赖注入；两个脚本 |
| T02 `m6/frames-probe` | 截帧、技术信息、截帧队列 | T01 | Core `Library/MediaProbe.cs`；Infrastructure `Mpv/MpvMediaProber.cs`、`Library/MediaProbeWorker.cs`、`Storage/`（0008、`AppDataPaths`、仓储）；样片脚本 |
| T03 `m6/tmdb` | TMDB 资料、海报、集名、Key 设置、剧集背景接入 | T01 | Core `Library/`、`SeriesContext/`、`Translation/Queue/`；Infrastructure `Metadata/`、`Library/MetadataService.cs`、`Storage/`（0009、仓储、`SqliteMediaItemRepository`）；Presentation 设置与翻译面板调用处；App.Windows 设置面板、依赖注入 |
| T04 `m6/poster-walls` | 首页三行、电影 / 电视剧海报墙、基本详情页、导航 | T02、T03 | Presentation `Library/`、`Navigation/`、`Recent/`、`Playback/PlaybackLauncher.cs`；App.Windows 页面、卡片、Shell、导航 |
| T05 `m6/detail-page` | 完整详情页：背景图、技术信息、季与集、多文件、重新匹配 | T04 | Presentation `Library/`；App.Windows 详情页、对话框；按键表 |
| T06 `m6/search` | 标题栏搜索、Ctrl+F、手柄 Y、搜索浮层 | T04 | Core `Input/`；Presentation `Library/SearchViewModel.cs`、按键表；App.Windows Shell、浮层；仓储 `Search` |
| T07 | 用户检查与 M6 收尾 | T01～T06 | 只改文档；修复走单独分支 |

开始执行前的文档状态（规划时已提交到 `main`）：

- 本计划；`docs/architecture/architecture-library.md`（新建，architecture-player 第 6 节移入）；`architecture-player.md` v1.18 删去第 6 节；`architecture.md` v1.13；`architecture-translation.md` 第 8 节回退规则；
- `docs/product-design/product-design.md` v1.4（UX-NAV-04、UX-BRW-04、UX-BRW-06、UX-VIS-05、“媒体库”组）；
- `docs/roadmap.md` v1.9（M6 改为 7 个任务）；`docs/status.md`（M6 进行中）；`AGENTS.md` 文档表加 architecture-library。

## T01：扫描、识别与设置“媒体库”组

**目标与验收：** 用户在设置“媒体库”组或首页添加文件夹后，后台递归扫描 `.mkv` / `.mp4`，识别结果按作品分组写入数据库：添加“3 部电影 + 1 部剧（2 季）”的文件夹后，`ListTitles(Movie)` 有 3 条、`ListTitles(Tv)` 有 1 条，季为 [1, 2]（LIB-01 的结构）；识别经 `IMediaIdentifier` 链（LIB-05 的结构）；重启后新增的文件能被扫到；运行中新增的文件约 2 秒后出现；目录离线时索引保留；文件移动后条目重新关联。设置页列出文件夹（路径、影片数、上次扫描时间），可移除、立即重新扫描、添加。首页在没有文件夹时显示两张大卡片。

**依赖与已知事实：**

- `media_item` 现有列：`id, path UNIQUE NOCASE, size, last_write_utc, title, created_utc` 和 0006 加的 `kind, identified_title, year, season, episode, series_key, identify_version`。`SqliteMediaItemRepository.ReadItem` 对 `identify_version` 小于 `FileNameIdentifier.Version` 的条目就地识别，这条路径保留，供单独打开的文件使用。
- `PlaybackLauncher.Prepare(path)` 用 `IMediaItemRepository.GetOrAdd` 按路径建条目，`root_id` 为空。
- 迁移在 `SqliteMigrator` 里按内嵌资源 `migrations/NNNN_*.sql` 顺序执行，`SqliteMigratorTests` 第 17 行断言最新版本 6。
- 设置页 `SettingsPage.xaml` 左侧是按钮列表（播放、字幕、查词、AI 翻译、手柄），右侧各组；`SettingsPage.xaml.cs` 已有 335 行。
- `ShellPage` 固定 `RequestedTheme="Light"`；首页现在只有一个“打开文件”按钮。

**阅读入口：** `docs/architecture/architecture-library.md` 第 1～3、6 节；product-design 第 1.4 节 UX-NAV-10、第 3.1 节 UX-BRW-01、UX-BRW-11、第 4 节“媒体库”组；`source/CineGloss.Core/Library/MediaIdentification.cs`（`FileNameIdentifier`）；`source/CineGloss.Infrastructure/Storage/SqliteMediaItemRepository.cs`；`source/CineGloss.App.Windows/Files/VideoFilePicker.cs`（选择框写法）；`source/CineGloss.App.Windows/AppServices.cs`。

**Files：**

- Create：`source/CineGloss.Core/Library/LibraryTypes.cs`、`MediaIdentifiers.cs`、`ILibraryService.cs`、`LibraryChanges.cs`；`source/CineGloss.Core/Abstractions/ILibraryRepository.cs`；`source/CineGloss.Infrastructure/Storage/Migrations/0007_library.sql`、`SqliteLibraryRepository.cs`；`source/CineGloss.Infrastructure/Library/LibraryScanner.cs`、`LibraryWatcher.cs`、`LibraryService.cs`；`source/CineGloss.Presentation/Settings/LibrarySettingsViewModel.cs`；`source/CineGloss.App.Windows/Controls/LibrarySettingsPanel.xaml(.cs)`、`Files/LibraryFolderPicker.cs`、`Themes/BrowseTheme.xaml`；`scripts/New-LibrarySamples.ps1`；`docs/tasks/2026-11-29-m6-library/acceptance.md`、`record.md`
- Modify：`source/CineGloss.App.Windows/App.xaml`（合并主题）、`App.xaml.cs`（`AddLibraryFolderAsync`、启动扫描、`CINEGLOSS_DEV_LIBRARY`）、`AppServices.cs`、`Pages/HomePage.xaml(.cs)`、`Pages/SettingsPage.xaml(.cs)`（“媒体库”导航项和面板宿主）；`scripts/Start-App.ps1`（`-Library`）
- Test：`source/tests/CineGloss.Core.Tests/Library/MediaIdentifierChainTests.cs`；`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteLibraryRepositoryTests.cs`、`SqliteMigratorTests.cs`（版本 7）；`source/tests/CineGloss.Infrastructure.Tests/Library/LibraryScannerTests.cs`、`LibraryServiceTests.cs`；`source/tests/CineGloss.Presentation.Tests/Settings/LibrarySettingsViewModelTests.cs`
- 允许写入：上述文件；`docs/status.md` 不改。
- 禁止写入：播放页、翻译代码；`FileNameIdentifier` 的规则。

**Interfaces：**

- Consumes：`FileNameIdentifier.Identify(string path)`、`FileNameIdentifier.Version`；`MediaIdentification`、`MediaKind`；`IClock`、`IDelay.DelayAsync(TimeSpan, CancellationToken)`、`IAppLog`；`SqliteDatabase.OpenConnection()`。
- Produces（后续任务直接引用）：

```csharp
// Core/Library/LibraryTypes.cs
public sealed record MediaFileInfo(string Path, long Size, DateTimeOffset LastWriteTimeUtc);
public sealed record LibraryRoot(long Id, string Path, int ItemCount, DateTimeOffset? LastScanUtc);
public sealed record ScannedFile(MediaFileInfo File, MediaIdentification? Identification, int IdentifyVersion);
public sealed record IndexedFile(string MediaId, string Path, long Size, DateTimeOffset LastWriteTimeUtc, int? IdentifyVersion, bool IsMissing);
public sealed record ScanChanges(IReadOnlyList<ScannedFile> Changed, IReadOnlyList<string> MissingMediaIds);
public sealed record ScanApplyResult(int Added, int Updated, int Relinked, int Missing);
public sealed record LibraryTitleSummary(long Id, MediaKind Kind, string Title, int? Year, DateTimeOffset AddedUtc,
    int FileCount, IReadOnlyList<int> Seasons)
{
    public string? OriginalTitle { get; init; }   // T03
    public string? ReleaseDate { get; init; }     // T03，yyyy-MM-dd
    public double? Rating { get; init; }          // T03
    public string? PosterFile { get; init; }      // T03，Cache\posters 下的文件名
    public string? FrameFile { get; init; }       // T02，最近添加的文件的截帧文件名
    public bool IsMatched { get; init; }          // T03
}
public sealed record LibraryFileEntry(string MediaId, string Path, int? Season, int? Episode, DateTimeOffset AddedUtc)
{
    public string? FrameFile { get; init; }       // T02
    public MediaTechInfo? Tech { get; init; }     // T02
    public string? EpisodeName { get; init; }     // T03
}
public sealed record LibraryTitleDetail(LibraryTitleSummary Summary, IReadOnlyList<LibraryFileEntry> Files)
{
    public string? Overview { get; init; }                 // T03
    public IReadOnlyList<string> Genres { get; init; } = [];// T03
    public int? RuntimeMinutes { get; init; }              // T03
    public int? SeasonCount { get; init; }                 // T03
    public string? BackdropFile { get; init; }             // T03
    public int? TmdbId { get; init; }                      // T03
}

// Core/Library/MediaIdentifiers.cs
public interface IMediaIdentifier
{
    int Version { get; }
    ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct);
}
public sealed class FileNameMediaIdentifier : IMediaIdentifier;           // Version = FileNameIdentifier.Version
public sealed class MediaIdentifierChain(IReadOnlyList<IMediaIdentifier> identifiers) : IMediaIdentifier; // 第一个非空结果；Version = 各版本之和

// Core/Library/LibraryChanges.cs
public sealed class LibraryChanges { public event EventHandler? Changed; public void Notify(); }

// Core/Library/ILibraryService.cs
public interface ILibraryService
{
    IReadOnlyList<LibraryRoot> Roots { get; }
    bool IsScanning { get; }
    LibraryRoot AddFolder(string path);   // 规范化为完整路径；已存在时返回原有的；随后排队扫描
    void RemoveFolder(long rootId);
    void RescanAll();
}

// Core/Abstractions/ILibraryRepository.cs
public interface ILibraryRepository
{
    IReadOnlyList<LibraryRoot> ListRoots();
    LibraryRoot AddRoot(string path, DateTimeOffset addedUtc);
    void RemoveRoot(long rootId);
    IReadOnlyList<IndexedFile> ListFiles(long rootId);
    ScanApplyResult ApplyScan(long rootId, ScanChanges changes, Func<string, bool> fileExists, DateTimeOffset scannedUtc);
    IReadOnlyList<LibraryTitleSummary> ListTitles(MediaKind kind);   // 只含海报墙作品：至少一个 root_id 非空且未缺失的文件
    LibraryTitleDetail? GetTitle(long titleId);                      // Files 同样只含这类文件，按季、集、路径排序
}
```

`MediaTechInfo` 由 T02 在 `Core/Library/MediaProbe.cs` 定义；T01 的 `LibraryFileEntry` 先不写 `Tech` 属性，T02 加上。其余 init 属性 T01 就写出，值先为默认。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。目录联接建不出来（`mklink /J` 失败）时，`Skips_reparse_points` 改用 `Directory.CreateSymbolicLink`；两者都失败就在结果行写明该测试的偏差，不跳过其他测试。

**结果：** 已合并（`89e82f0`，PR #49；CI 通过；因桌面锁屏未抓屏，视觉留 T07 真机覆盖）

### 实施步骤

- [x] **步骤 1：提交规划文档（若尚未提交），从 `main` 拉分支 `m6/library-scan`；建 `acceptance.md`、`record.md`**

`acceptance.md` 开头两行写用途和更新日期，表头与 M5 验收相同（编号、检查、来源、结果、日期、依据），先列 A01～A11 和 U01～U05（标题见各任务和 T07），结果都写“未验证”。`record.md` 开头两行写用途和更新日期，留“已知限制”节。计划状态改为“执行中”。

- [x] **步骤 2：写识别链测试**

`MediaIdentifierChainTests`：

- `Chain_returns_first_non_null_result`：链 = [始终返回 null 的假识别器, 返回 `Tv("Show", 1, 2)` 的假识别器]，结果等于第二个的返回值；
- `Chain_version_is_sum_of_identifier_versions`：版本 1 和 2 的两个假识别器，链版本为 3；
- `FileName_identifier_matches_static_rules`：对 `D:\TV\Show.Name.S01E02.mkv`、`D:\Movies\Some.Movie.2019.1080p.mkv`，`FileNameMediaIdentifier` 的结果与 `FileNameIdentifier.Identify` 相同，`Version == FileNameIdentifier.Version`。

- [x] **步骤 3：写仓储测试**

`SqliteLibraryRepositoryTests`（临时库，`TestPaths.NewTempDirectory()`，结束前 `SqliteConnection.ClearAllPools()`）：

- `Apply_scan_groups_movies_and_seasons`：一个根目录，`ApplyScan` 写入 3 部电影（`Alpha.Movie.2019.mkv`、`Beta.Film.2021.mp4`、`Gamma.mkv`）和 `Sample.Show.S01E01`、`S01E02`、`S02E01`；`ListTitles(Movie).Count == 3`；`ListTitles(Tv)` 只有一条，`Title == "Sample Show"`、`Seasons` 为 `[1, 2]`、`FileCount == 3`；`GetTitle` 的 `Files` 按 (1,1)、(1,2)、(2,1) 排序；
- `Rescan_updates_identification_without_new_media_id`：同一路径再 `ApplyScan` 一次（大小变化），媒体 ID 不变，`Updated == 1`；
- `Relinks_moved_file_keeping_media_id_and_history`：旧根目录下的文件有观看记录（`SqliteWatchHistoryRepository.Save`）；新根目录 `ApplyScan` 一个文件名、大小、时间相同的新路径，`fileExists` 对旧路径返回 false：`Relinked == 1`，媒体 ID 与旧的相同，`IWatchHistoryRepository.Find` 仍有记录，`media_item.path` 为新路径；`fileExists` 对旧路径返回 true 时改为新增（`Added == 1`）；
- `Missing_files_leave_walls_but_keep_history`：`MissingMediaIds` 包含剧的全部 3 集后，`ListTitles(Tv)` 为空，观看记录仍在；文件重新出现（作为 `Changed` 再写入）后作品回到列表；
- `Remove_root_hides_titles_and_keeps_history`：`RemoveRoot` 后 `ListRoots()` 为空、`ListTitles` 为空、`IMediaItemRepository.Find` 仍能找到条目、观看记录仍在；
- `Failed_identification_becomes_movie_titled_by_file_name`：`Identification == null` 的文件 `Season 2\Show.S01E03.mkv` 成为电影作品，`Title` 为 `Show.S01E03`；
- `Single_opened_file_is_not_listed_until_scanned`：先 `SqliteMediaItemRepository.GetOrAdd` 一个路径，`ListTitles` 为空；再对包含它的根目录 `ApplyScan`，媒体 ID 不变且作品出现；
- `Root_item_count_and_last_scan_are_reported`：`ListRoots()` 的 `ItemCount` 等于未缺失的文件数，`LastScanUtc` 等于传入的扫描时间。

`SqliteMigratorTests` 第 17 行的版本号改为 7。

- [x] **步骤 4：运行测试，确认因目标行为未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~MediaIdentifierChainTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteLibraryRepositoryTests|FullyQualifiedName~SqliteMigratorTests"
```

预期：缺少类型而编译失败。

- [x] **步骤 5：实现 Core 类型、识别链、迁移和仓储**

`0007_library.sql`：

```sql
CREATE TABLE library_root (
  id INTEGER PRIMARY KEY,
  path TEXT NOT NULL UNIQUE COLLATE NOCASE,
  added_utc INTEGER NOT NULL,
  last_scan_utc INTEGER
);
CREATE TABLE library_title (
  id INTEGER PRIMARY KEY,
  group_key TEXT NOT NULL UNIQUE,
  kind TEXT NOT NULL CHECK (kind IN ('movie','tv')),
  title TEXT NOT NULL,
  year INTEGER
);
ALTER TABLE media_item ADD COLUMN root_id INTEGER REFERENCES library_root(id) ON DELETE SET NULL;
ALTER TABLE media_item ADD COLUMN title_id INTEGER REFERENCES library_title(id) ON DELETE SET NULL;
ALTER TABLE media_item ADD COLUMN is_missing INTEGER NOT NULL DEFAULT 0;
CREATE INDEX ix_media_item_root ON media_item(root_id);
CREATE INDEX ix_media_item_title ON media_item(title_id);
```

`SqliteLibraryRepository.ApplyScan` 在一个事务里按“规划时定下的实现决定”处理：已有路径就更新大小、时间、识别列、`root_id`、`is_missing = 0`、`title_id`；否则按决定 3 找重新关联的候选（同大小、同时间、文件名忽略大小写相同、`fileExists(旧路径)` 为假，多个候选取 `created_utc` 最早的）；都没有就新建（`id = Guid.NewGuid().ToString("N")`，`title` 为不含扩展名的文件名，`created_utc = scannedUtc`）。作品按 `group_key` 插入或更新 `kind`、`title`、`year`；事务末尾删除没有任何条目引用的作品，更新根目录的 `last_scan_utc`。`RemoveRoot` 只删 `library_root` 行（外键把 `root_id` 置空）。`ListTitles` 的 `AddedUtc` 取海报墙文件 `created_utc` 的最大值，`Seasons` 取不重复的季号升序。

- [x] **步骤 6：重跑步骤 4 的命令，确认通过**

- [x] **步骤 7：写扫描器与服务测试**

`LibraryScannerTests`（真实临时目录，空文件，`File.SetLastWriteTimeUtc` 控制时间；识别器用计数的包装器）：

- `Scan_indexes_mkv_and_mp4_recursively`：`a.MKV`、`sub/b.mp4`、`c.avi`、`d.txt`，只索引前两个；
- `Rescan_processes_only_new_and_changed_files`：首次扫描识别 2 次；不变时再扫识别 0 次；改一个文件的时间后再扫识别 1 次；
- `Offline_root_keeps_index`：扫描后把根目录改名，再扫结果 `WasOffline == true`，`ListFiles` 不变、没有缺失；
- `Deleted_file_is_marked_missing`：删一个文件后再扫，`Missing == 1`；
- `Moved_root_relinks_items`：扫描根目录 A 后把 A 改名为 B，添加 B 为新根目录并扫描：`Relinked == 2`，媒体 ID 不变；
- `Skips_reparse_points`：根目录下建一个指向另一个含视频目录的联接（`cmd /c mklink /J`），联接里的视频不被索引。

`LibraryServiceTests`（假仓储或临时库，假监视器 `FakeWatcher`，可手动完成的假 `IDelay`）：

- `Add_folder_scans_and_notifies`：`AddFolder` 后等扫描结束，`LibraryChanges.Changed` 至少触发一次，`Roots` 含该路径；
- `Watcher_events_are_debounced_into_one_scan`：2 秒内连续触发 5 次 `Changed`，假延时只有最后一次完成，扫描器只运行 1 次；
- `Overflow_rescans_immediately`：触发 `Overflowed` 不经延时即排队扫描；
- `Queued_scans_for_same_root_are_merged`：扫描进行中再请求同一根目录 3 次，之后只再扫 1 次。

- [x] **步骤 8：实现 `LibraryScanner`、`LibraryWatcher`、`LibraryService`**

签名：

```csharp
public sealed record ScanResult(long RootId, bool WasOffline, ScanApplyResult Applied);
public sealed class LibraryScanner(ILibraryRepository repository, IMediaIdentifier identifier, IClock clock)
{
    public Task<ScanResult> ScanAsync(LibraryRoot root, CancellationToken ct);
}
public interface ILibraryWatcher : IDisposable { event EventHandler? Changed; event EventHandler? Overflowed; }
public sealed class FileSystemLibraryWatcher(string rootPath) : ILibraryWatcher;
public sealed class LibraryService(ILibraryRepository repository, LibraryScanner scanner, LibraryChanges changes,
    IDelay delay, IAppLog log, Func<string, ILibraryWatcher> createWatcher) : ILibraryService, IDisposable
{
    public void Start();          // 为每个根目录建监视器并排队扫描
    public Task WhenIdleAsync();  // 测试用：等待队列清空
}
```

枚举在线程池上执行；`FileSystemLibraryWatcher` 只对目录事件和扩展名为 `.mkv` / `.mp4` 的文件事件触发 `Changed`；根目录不存在时创建不出监视器，返回不触发事件的监视器。扫描完成且 `Applied` 有任何非零计数、根目录增删、`IsScanning` 变化时调用 `changes.Notify()`。日志按全局约束的格式。

- [x] **步骤 9：重跑扫描器和服务测试，确认通过**

```bash
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~LibraryScannerTests|FullyQualifiedName~LibraryServiceTests"
```

- [x] **步骤 10：设置“媒体库”组、首页空状态、主题和依赖注入**

- `LibrarySettingsViewModelTests`：`Folder_detail_shows_count_and_last_scan`（`"6 个视频 · 上次扫描 2026-11-29 21:05"`，按传入时区）、`Never_scanned_folder_says_not_scanned`（`"0 个视频 · 尚未扫描"`）、`Offline_folder_is_labelled`（`directoryExists` 为假时前缀 `"离线 · "`）、`Changes_reload_folders`（`LibraryChanges.Notify()` 后经 `IUiDispatcher` 重新加载）。
- `LibrarySettingsViewModel(ILibraryService library, LibraryChanges changes, IUiDispatcher dispatcher, Func<string, bool> directoryExists, TimeZoneInfo timeZone)`：`IReadOnlyList<LibraryFolderItem> Folders`、`bool IsScanning`、`string ScanText`（扫描中为 `"正在扫描…"`，否则空）、`Add(string path)`、`Remove(long rootId)`、`RescanAll()`；`LibraryFolderItem(long Id, string Path, string Detail)`。通知方式沿用 `TranslationSettingsViewModel`。
- `Themes/BrowseTheme.xaml`：`ThemeDictionaries` 的 `Light` 和 `Dark` 各定义画刷 `BrowseWindowBrush`、`BrowseContentBrush`、`BrowseCardBrush`、`BrowseHoverBrush`、`BrowseSelectedBrush`、`BrowseDividerBrush`、`BrowseTextBrush`、`BrowseTextSecondaryBrush`、`BrowseTextWeakBrush`、`BrowseAccentBrush`、`BrowsePrimaryButtonBrush`、`BrowsePrimaryButtonTextBrush`、`BrowseSuccessBrush`、`BrowseWarningBrush`、`BrowseDangerBrush`，颜色值取 product-design 第 2.2 节表格；在 `App.xaml` 合并。
- `LibrarySettingsPanel`：文件夹列表（每行路径、`Detail`、“移除”按钮）、“立即重新扫描”“添加文件夹”按钮、`ScanText`；放进 `SettingsPage` 左侧第一项“媒体库”。
- `LibraryFolderPicker.PickAsync(WindowId)`：`Microsoft.Windows.Storage.Pickers.FolderPicker` 的 `PickSingleFolderAsync()`，返回路径或 null。
- `App.AddLibraryFolderAsync()`：选择框 → `ILibraryService.AddFolder`；首页和设置面板共用；选择框打开期间重复调用直接返回。
- `HomePage`：没有根目录时居中两张大卡片“打开文件 / Ctrl + O 打开本地视频播放”和“添加文件夹 / 扫描存放视频的文件夹，生成海报墙”；有根目录时显示标题“首页”和右侧“打开文件”“添加文件夹”按钮（内容区由 T04 填）。订阅 `LibraryChanges` 切换两种状态。
- `AppServices` 注册 `LibraryChanges`、`ILibraryRepository`、`IMediaIdentifier`（`new MediaIdentifierChain([new FileNameMediaIdentifier()])`）、`LibraryScanner`、`LibraryService`（同时注册为 `ILibraryService`，`createWatcher = p => new FileSystemLibraryWatcher(p)`）、`LibraryFolderPicker`、`LibrarySettingsViewModel`。主窗口显示后调用 `LibraryService.Start()`；Debug 构建先处理 `CINEGLOSS_DEV_LIBRARY`。
- `scripts/Start-App.ps1` 加 `[string] $Library`，非空时设置 `CINEGLOSS_DEV_LIBRARY`。
- `scripts/New-LibrarySamples.ps1`：参数和 tmp 目录检查照抄 `New-DecodeSamples.ps1`，默认输出 `tmp/samples/library`；用 `tmp/deps` 里的 ffmpeg（`testsrc2` 加 `sine`，12 秒，640×360，H.264 + AAC，每个文件 `testsrc2` 的不同 `hue` 便于区分）生成 `Movies/Alpha.Movie.2019.1080p.WEB-DL.x264-GRP.mkv`、`Movies/Beta.Film.2021.mp4`、`Movies/Gamma.mkv`、`Shows/Sample.Show/Season 1/Sample.Show.S01E01.mkv`、`Sample.Show.S01E02.mkv`、`Shows/Sample.Show/Season 2/Sample.Show.S02E01.mkv`，以及不会被索引的 `Movies/notes.txt`；`Alpha` 那个文件另带一条 `language=eng` 的 SRT 字幕轨（来自 `scripts/samples/dialogue.txt` 的前 5 句）。

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~LibrarySettingsViewModelTests"
dotnet build source/CineGloss.slnx -c Debug
```

预期：测试通过，构建零警告。

- [x] **步骤 11：开发者检查**

运行 `scripts/New-LibrarySamples.ps1`；数据目录 `tmp/appdata-m6-t01`（先删除旧的），`scripts/Start-App.ps1 -Library <tmp/samples/library 的完整路径>`：

1. 设置“媒体库”组截图：一行文件夹，`Detail` 为 `6 个视频 · 上次扫描 …`；
2. 应用运行时往 `Movies/` 复制一份 `Gamma.mkv` 为 `Delta.mkv`，约 3 秒后截图显示 `7 个视频`；
3. 关闭应用，删除 `Delta.mkv`，再复制 `Gamma.mkv` 为 `Epsilon.mkv`，重新启动，截图显示 `7 个视频`（重启后检查新增，LIB-01）；
4. “立即重新扫描”后短暂出现“正在扫描…”，界面可继续操作；
5. 模拟手柄：LB / RB 到设置页、方向键到“媒体库”组的“移除”和“添加文件夹”按钮，焦点描边可见（不按下“添加文件夹”）；
6. 另用一个空数据目录不带 `-Library` 启动，首页显示两张大卡片。

`acceptance.md` 登记 A01（扫描与识别测试）、A02（设置与首页检查）。

- [x] **步骤 12：同步文档、开 PR、合并**

architecture-library 第 1～3、6 节开头的“目标规则，尚未实现”在已实现的部分删除；architecture.md 第 4 节开头的“已实现”清单加 `library_root`、`library_title`。PR 写 LIB-01、LIB-05（结构）。CI 通过后合并，在本任务“结果”行登记。

## T02：截帧与技术信息

**目标与验收：** 媒体库和观看历史里的视频在后台逐个截帧（`Cache\frames\<媒体 ID>.jpg`，宽 640）并读出技术信息（分辨率、HDR 类型、音频格式、英文字幕轨数量、时长）；SDR 和 HDR10 样片都能截出帧，HDR 帧按步骤 1 选定的方式色调映射；失败不重试，文件变化后重做；截帧期间界面不卡。

**依赖与已知事实：**

- T01 已合并：`ILibraryRepository`、`LibraryChanges`、`LibraryService`。
- `MpvNative` 是 Infrastructure 内部类：`Create`、`Initialize`、`SetOptionString`、`GetPropertyString`、`Command`、`WaitEvent`、`TerminateDestroy`、`Free`；`MpvPlaybackEngine` 演示了事件循环写法。
- `tmp/samples/sample.mkv`（CI 也生成）的轨道见 `scripts/samples/expected-tracks.json`；`tmp/samples/decode/hevc-2160p-hdr10.mkv` 只在本机，CI 没有，所以本任务给 `New-TestSamples.ps1` 加一个小的 HDR10 样片。
- libmpv 的 FFmpeg 带 `zscale` 和 `tonemap` 滤镜（规划时在 `libmpv-2.dll` 里找到 `--enable-libzimg` 和滤镜名）。

**阅读入口：** architecture-library 第 4 节；`source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs`（事件循环、`MpvException.Check`）、`MpvTrackListParser.cs`（`track-list` 解析可复用）；`scripts/New-DecodeSamples.ps1` 第 34～36 行（HDR10 的 x265 参数）。

**Files：**

- Create：`source/CineGloss.Core/Library/MediaProbe.cs`；`source/CineGloss.Infrastructure/Mpv/MpvMediaProber.cs`；`source/CineGloss.Infrastructure/Library/MediaProbeWorker.cs`；`source/CineGloss.Infrastructure/Storage/Migrations/0008_media_probe.sql`
- Modify：`source/CineGloss.Core/Library/LibraryTypes.cs`（`LibraryFileEntry.Tech`）；`source/CineGloss.Core/Abstractions/ILibraryRepository.cs`；`source/CineGloss.Infrastructure/Storage/SqliteLibraryRepository.cs`、`AppDataPaths.cs`；`source/CineGloss.App.Windows/AppServices.cs`、`App.xaml.cs`（启动截帧队列）；`scripts/New-TestSamples.ps1`、`scripts/samples/expected-tracks.json`
- Test：`source/tests/CineGloss.Infrastructure.Tests/Mpv/MpvMediaProberTests.cs`；`source/tests/CineGloss.Infrastructure.Tests/Library/MediaProbeWorkerTests.cs`；`SqliteLibraryRepositoryTests.cs`、`SqliteMigratorTests.cs`（版本 8）、`AppDataPathsTests.cs`
- 允许写入：上述文件；`tmp/m6-frames/`。
- 禁止写入：`MpvPlaybackEngine` 的播放行为。

**Interfaces：**

- Consumes：T01 的 `ILibraryRepository`、`LibraryChanges`。
- Produces：

```csharp
// Core/Library/MediaProbe.cs
public enum VideoDynamicRange { Sdr, Hdr10, Hlg, DolbyVision }
public sealed record MediaTechInfo(int? Width, int? Height, VideoDynamicRange DynamicRange, string? AudioCodec,
    int? AudioChannels, int EnglishSubtitleTracks, TimeSpan? Duration);
public sealed record MediaProbeResult(MediaTechInfo Tech, bool FrameWritten);
public sealed record ProbeTarget(string MediaId, string Path);
public interface IMediaProber
{
    int Version { get; }
    Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct); // null = 打不开
}
// ILibraryRepository 新成员
IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit);
void SaveProbe(string mediaId, MediaTechInfo? tech, string? frameFile, int version);
// AppDataPaths 新成员
public string PostersDirectory => Path.Combine(Root, "Cache", "posters");
public string FramesDirectory => Path.Combine(Root, "Cache", "frames");
```

`AudioCodec` 存 mpv 的编码名（如 `eac3`），显示文字由 T05 的 `MediaTechText` 生成。`LibraryTitleSummary.FrameFile` 取该作品最近添加的、有截帧的海报墙文件。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。步骤 1 的候选都不理想时选 C1 并在 `record.md`“已知限制”写明 HDR 截帧偏淡，由 T07 U03 让用户判断，不停下。

**结果：** 已合并（`a872b7a`，PR #50；CI 通过；HDR 对照实验选用 C1 `scale=640:-2`）

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m6/frames-probe`；HDR 色调映射对照实验**

先实现 `MpvMediaProber` 的截帧部分（步骤 5 的签名），让滤镜串可由内部参数替换。用本机的 `tmp/samples/decode/hevc-2160p-hdr10.mkv` 和真实片源第一集（路径见 `CLAUDE.local.md`，只读）各截一帧到 `tmp/m6-frames/<候选>-<名称>.jpg`，候选依次为：

- C1：只加 `scale=640:-2`（mpv 自带的转换）；
- C2：`lavfi=[zscale=t=linear:npl=203,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p,scale=640:-2]`；
- C3（仅当 C2 报滤镜错误时）：`lavfi=[libplacebo=w=640:h=-2:colorspace=bt709:color_primaries=bt709:color_trc=bt709:tonemapping=bt.2390:format=yuv420p]`。

对照：在 Windows HDR 关闭时用开发构建播放同一文件，跳到 10% 处截图（播放页走 `gpu-next` 色调映射）。读图比较：暗部是否发灰、肤色和饱和度是否接近播放截图。选最接近的一个作为 HDR 源的滤镜串；SDR 源始终只用 `scale=640:-2`。把选择和理由写进 `record.md` 和 architecture-library 第 4 节。截图和帧只留在 `tmp/m6-frames/`。

- [x] **步骤 2：加 HDR10 测试样片**

`New-TestSamples.ps1` 生成 `hdr10.mkv`：`testsrc2` 4 秒、640×360、`libx265` `yuv420p10le`，x265 参数与 `New-DecodeSamples.ps1` 第 35～36 行相同，并加一条 `language=eng` 的 SRT 轨；`expected-tracks.json` 加对应条目（`hevc`、`eng` 字幕）；产物列表（第 96 行）加入该文件。运行 `scripts/New-TestSamples.ps1` 两次，ffprobe 校验通过且结果相同。

- [x] **步骤 3：写测试**

- `MpvMediaProberTests`（输出到临时目录）：
  - `Probes_sdr_sample_tracks_and_writes_frame`：`sample.mkv`：`Width`、`Height` 与 `tmp/samples/tracks.json` 里视频流一致；`DynamicRange == Sdr`；`AudioCodec == "ac3"`、`AudioChannels == 6`（第一条音轨）；`EnglishSubtitleTracks` 等于 `expected-tracks.json` 里 `sample.mkv` 的 `eng` 字幕流数量；`Duration` 大于 0；`FrameWritten`，文件前两个字节为 `FF D8`；
  - `Probes_hdr10_sample_and_writes_frame`：`hdr10.mkv`：`DynamicRange == Hdr10`、`EnglishSubtitleTracks == 1`、帧已写出；
  - `Missing_file_returns_null`：不存在的路径返回 null，30 秒内结束；
- `MediaProbeWorkerTests`（假 `IMediaProber`，临时库）：
  - `Processes_pending_items_serially`：3 个待处理条目，同时进行的探测最多 1 个，结束后 `ListProbePending` 为空，`LibraryChanges.Changed` 至少触发一次；
  - `Failure_is_recorded_and_not_retried_until_file_changes`：探测返回 null 后不再出现在待处理列表；同一路径以新的大小 `ApplyScan` 后重新出现；
  - `History_only_items_are_probed`：`GetOrAdd` 加 `SqliteWatchHistoryRepository.Save` 的条目出现在待处理列表；只 `GetOrAdd`、没有观看记录的不出现；
- `SqliteLibraryRepositoryTests.Title_summary_uses_latest_frame`：两集都有截帧时 `FrameFile` 是后添加那一集的；
- `AppDataPathsTests`：`PostersDirectory`、`FramesDirectory` 在根目录的 `Cache` 下，`EnsureCreated` 会创建它们；
- `SqliteMigratorTests` 版本号改为 8。

- [x] **步骤 4：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~MpvMediaProberTests|FullyQualifiedName~MediaProbeWorkerTests|FullyQualifiedName~SqliteLibraryRepositoryTests|FullyQualifiedName~SqliteMigratorTests|FullyQualifiedName~AppDataPathsTests"
```

- [x] **步骤 5：实现迁移、探测器、队列**

`0008_media_probe.sql`：`ALTER TABLE media_item ADD COLUMN frame_file TEXT;`、`ADD COLUMN probe TEXT;`（`MediaTechInfo` 的 JSON）、`ADD COLUMN probe_version INTEGER;`。`ApplyScan` 在大小或时间变化时把 `probe_version`、`frame_file` 置空。

`MpvMediaProber`（`Version = 1`）：按“规划时定下的实现决定”的“截帧与探测”。探测句柄在 `MPV_EVENT_VIDEO_RECONFIG` 后读 `video-params/w`、`video-params/h`、`video-params/gamma`、`duration`、`track-list`；`track-list` 里视频轨带 `dolby-vision-profile` 时记为 `DolbyVision`，否则 `gamma` 为 `pq` 记 `Hdr10`、`hlg` 记 `Hlg`、其余 `Sdr`；音频取第一条音轨的 `codec`、`demux-channel-count`；英文字幕数沿用 `SubtitleLanguage` 判断英文的规则。截帧句柄等 `MPV_EVENT_END_FILE`，把临时目录里唯一的 JPEG 移到 `frameFile`（覆盖）。每个阶段 30 秒超时，超时或 `END_FILE` 带错误时返回 null（探测失败）或 `FrameWritten = false`（只有截帧失败）。句柄用完立即 `TerminateDestroy`。

`MediaProbeWorker(ILibraryRepository repository, IMediaProber prober, LibraryChanges changes, AppDataPaths paths, IAppLog log)`：`Start()` 和收到 `LibraryChanges.Changed` 时唤醒；每次取 `ListProbePending(prober.Version, 20)`，逐个探测；每处理完 5 个或队列空时 `changes.Notify()`；自身写入引起的 `Changed` 不重复唤醒正在运行的循环（运行中只记一个“再来一轮”标记）。`App` 在 `LibraryService.Start()` 之后调用它的 `Start()`。

- [x] **步骤 6：重跑步骤 4 的命令，确认通过；`dotnet build source/CineGloss.slnx -c Debug` 零警告**

- [x] **步骤 7：开发者检查**

数据目录 `tmp/appdata-m6-t02`，`-Library` 指向 `tmp/samples/library`：启动后 30 秒内 `tmp/appdata-m6-t02/Cache/frames/` 里有 6 个 JPEG，读其中两个确认是对应样片的画面；截帧期间切换设置页各组，界面无停顿。`acceptance.md` 登记 A03（探测与截帧测试）、A04（HDR 对照实验结论）。

- [x] **步骤 8：同步文档、开 PR、合并**

architecture-library 第 4 节写入步骤 1 选定的滤镜串并删除该节的“目标规则，尚未实现”。PR 写 LIB-02（截帧部分）。CI 通过后合并并登记。

## T03：TMDB 资料与剧集背景接入

**目标与验收：** 填了 TMDB Key 后，作品在后台匹配 TMDB：片名、原名、简介、评分、类型、日期、时长或季数、海报、背景图、角色名、集名写入作品；不填 Key 时不发任何 TMDB 请求（LIB-02）；“重新匹配”的服务端逻辑可用且媒体 ID、观看历史、翻译缓存不变（LIB-03 的存储部分）；设置“媒体库”组有 TMDB Key（密码样式、保存后只显示“已配置”、清除、测试连接）、申请方法和来源声明；剧集背景请求带上 TMDB 资料，绑定 TMDB 后能找到文件名键下的旧对照表（决定 1）。

**依赖与已知事实：**

- T01 已合并；`library_title` 只有 `group_key, kind, title, year`。
- `SeriesRequest(string SeriesKey, string Title, int? Year, int? Season)` 定义在 `Core/Translation/Queue/TranslationSnapshots.cs`；`PlayerTranslations` 构造函数里用 `media.Find(mediaId).Identification` 生成它；`store.LatestReady(...)` 的调用点：`SeriesContextPreparer.PrepareWithUsageAsync`、`TranslationQueue.CanSearchFor`、`TranslationQueue.PreparedContext(string)`（被 `TranslationPanelViewModel` 第 380 行调用）。
- `SeriesContextPreparer` 的请求正文是 `{title, year, season, search_results}`；`SeriesContextPrompt.System` 第 8 行描述输入字段。
- Key 的读写方式见 `TranslationSettingsViewModel`（`TranslationSecrets.ApiKey`）和 `SecretLeakTests`。
- `HttpChatTransport.CreateHandler()` 返回 `SocketsHttpHandler`（使用系统代理）。

**阅读入口：** architecture-library 第 3 节（`series_key`）、第 5 节；architecture-translation 第 8 节；product-design 第 4 节“媒体库”组、UX-SET-01；`source/CineGloss.Infrastructure/Translation/DeepSeekSearchProvider.cs`（Key 读取、日志写法）；`source/tests/CineGloss.Infrastructure.Tests/Storage/SecretLeakTests.cs`。

**Files：**

- Create：`source/CineGloss.Core/Library/MetadataTypes.cs`、`IMetadataService.cs`；`source/CineGloss.Core/SeriesContext/SeriesRequests.cs`；`source/CineGloss.Infrastructure/Metadata/TmdbMetadataProvider.cs`、`TmdbJson.cs`；`source/CineGloss.Infrastructure/Library/MetadataService.cs`；`source/CineGloss.Infrastructure/Storage/Migrations/0009_metadata.sql`
- Modify：`source/CineGloss.Core/Library/MediaItem.cs`；`source/CineGloss.Core/Abstractions/ILibraryRepository.cs`；`source/CineGloss.Core/Translation/Queue/TranslationSnapshots.cs`、`TranslationQueue.cs`；`source/CineGloss.Core/SeriesContext/SeriesContextPreparer.cs`、`SeriesContextPrompt.cs`；`source/CineGloss.Infrastructure/Storage/SqliteLibraryRepository.cs`、`SqliteMediaItemRepository.cs`；`source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs`、`TranslationPanelViewModel.cs`；`source/CineGloss.Presentation/Settings/LibrarySettingsViewModel.cs`；`source/CineGloss.App.Windows/Controls/LibrarySettingsPanel.xaml(.cs)`、`AppServices.cs`、`App.xaml.cs`
- Test：`source/tests/CineGloss.Infrastructure.Tests/Metadata/TmdbMetadataProviderTests.cs` 与 `Metadata/Fixtures/tmdb-*.json`；`source/tests/CineGloss.Infrastructure.Tests/Library/MetadataServiceTests.cs`；`source/tests/CineGloss.Core.Tests/SeriesContext/SeriesRequestsTests.cs`、`SeriesContextPreparerTests.cs`；`source/tests/CineGloss.Core.Tests/Translation/TranslationQueueTests.cs`（调用点改动）；`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteLibraryRepositoryTests.cs`、`SqliteMediaItemRepositoryTests.cs`、`SqliteMigratorTests.cs`（版本 9）、`SecretLeakTests.cs`；`source/tests/CineGloss.Presentation.Tests/Settings/LibrarySettingsViewModelTests.cs`
- 允许写入：上述文件。
- 禁止写入：翻译批次、校验、缓存身份的代码；`series_context` 表结构。

**Interfaces：**

- Consumes：T01 的仓储和 `LibraryChanges`；T02 的 `AppDataPaths.PostersDirectory`；`ISecretStore`、`IDelay`、`IAppLog`。
- Produces：

```csharp
// Core/Library/MetadataTypes.cs
public static class MetadataSecrets { public const string TmdbKey = "CineGloss/tmdb/default"; }
public enum MetadataState { Pending, Matched, Unmatched, Failed }
public enum MetadataErrorKind { Unauthorized, NotFound, RateLimited, Network, Server }
public sealed class MetadataException(MetadataErrorKind kind) : Exception { public MetadataErrorKind Kind { get; } = kind; }
public sealed record MetadataCandidate(MediaKind Kind, int TmdbId, string Title, string? OriginalTitle, int? Year, string? PosterPath);
public sealed record MediaMetadata(MediaKind Kind, int TmdbId, string Title, string? OriginalTitle, string? Overview,
    double? Rating, IReadOnlyList<string> Genres, string? ReleaseDate, int? RuntimeMinutes, int? SeasonCount,
    string? PosterPath, string? BackdropPath, IReadOnlyList<string> Characters);
public sealed record EpisodeName(int Season, int Episode, string Name);
public interface IMetadataProvider
{
    bool IsConfigured { get; }                    // 凭据里有非空 Key
    Task<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaKind kind, string query, int? year, CancellationToken ct);
    Task<MediaMetadata> GetAsync(MediaKind kind, int tmdbId, CancellationToken ct);
    Task<IReadOnlyList<EpisodeName>> GetSeasonAsync(int tvId, int season, CancellationToken ct);
    Task DownloadImageAsync(string imagePath, string size, string destinationFile, CancellationToken ct);
    Task TestAsync(CancellationToken ct);         // 失败抛 MetadataException
}
public sealed record MetadataTarget(long TitleId, MediaKind Kind, string Title, int? Year, IReadOnlyList<int> Seasons);

// Core/Library/IMetadataService.cs
public interface IMetadataService
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<MetadataCandidate>> SearchCandidatesAsync(MediaKind kind, string query, CancellationToken ct);
    Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct);
    void KeyChanged();                            // 重新排队 pending 和 failed
    Task<string> TestConnectionAsync(CancellationToken ct); // "连接成功" / "Key 无效" / "无法连接 TMDB"
}

// ILibraryRepository 新成员
IReadOnlyList<MetadataTarget> ListMetadataPending(bool includeFailed);
void SaveMetadata(long titleId, MediaMetadata metadata, IReadOnlyList<EpisodeName> episodes,
    string? posterFile, string? backdropFile, bool isManual, DateTimeOffset utc);
void SetMetadataState(long titleId, MetadataState state, DateTimeOffset utc);

// Core/Library/MediaItem.cs
public sealed record TitleBinding(long TitleId, MediaKind Kind, int? TmdbId, string? Title, string? OriginalTitle,
    string? Overview, IReadOnlyList<string> Characters);
// MediaItem 加 init 属性：public TitleBinding? Binding { get; init; }

// Core/Translation/Queue/TranslationSnapshots.cs
public sealed record SeriesFacts(string? Title, string? OriginalTitle, string? Overview, IReadOnlyList<string> Characters);
// SeriesRequest 加 init 属性：FallbackSeriesKey（string?）、Facts（SeriesFacts?）

// Core/SeriesContext/SeriesRequests.cs
public static class SeriesRequests
{
    public static SeriesRequest? From(MediaItem item);
    public static SeriesContextRecord? LatestReady(ISeriesContextStore store, SeriesRequest request); // 先 SeriesKey，再 FallbackSeriesKey
}
// TranslationQueue.PreparedContext(string) 改为 PreparedContext(SeriesRequest series)
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。步骤 12 时系统凭据里没有 `CineGloss/tmdb/default`：真实 TMDB 检查记为“未验证（T07 U02）”，继续下一步，不停下。

**结果：** 已合并（`69b7fc6`，PR #51；CI 通过；本机无 TMDB 凭据，真实请求留 T07 U02）

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m6/tmdb`；写 TMDB 客户端测试**

夹具放 `Metadata/Fixtures/`：`tmdb-search-movie.json`、`tmdb-search-movie-empty.json`、`tmdb-movie.json`（含 `credits.cast`）、`tmdb-search-tv.json`、`tmdb-tv.json`（含 `aggregate_credits.cast[].roles[].character`）、`tmdb-season.json`，内容用虚构影片名。`TmdbMetadataProviderTests`（假 `HttpMessageHandler` 记录请求，`RecordingLog`，可手动完成的假 `IDelay`，内存 `ISecretStore`）：

- `Uses_query_key_for_v3_and_bearer_for_v4`：Key 为 32 位十六进制时请求 URL 带 `api_key=` 且没有 `Authorization` 头；为其他字符串时带 `Authorization: Bearer <Key>`、URL 没有 `api_key`；
- `Every_request_asks_for_simplified_chinese`：每个请求的查询串含 `language=zh-CN`；
- `Parses_movie_details_and_characters`：`GetAsync(Movie, …)` 得到片名、原名、简介、评分、类型、日期、时长、海报和背景图路径，`Characters` 去重去空且最多 20 个；`vote_average` 为 0 时 `Rating` 为 null；
- `Parses_tv_details_and_season_names`：`GetAsync(Tv, …)` 的 `SeasonCount`、角色名；`GetSeasonAsync` 的集号和集名；
- `Retries_after_429_up_to_three_times`：连续 3 次 429（`Retry-After: 2`）后 200：成功，假延时收到 3 次 2 秒；连续 4 次 429：抛 `MetadataException(RateLimited)`；
- `Maps_errors`：401 → `Unauthorized`、404 → `NotFound`、500 → `Server`、`HttpRequestException` → `Network`，都不重试；
- `Without_key_sends_nothing`：Key 为空时 `IsConfigured == false`，调用任一方法都抛 `InvalidOperationException`，处理器收到 0 个请求；
- `Logs_never_contain_url_or_key`：上述请求完成后，日志里搜不到 `api.themoviedb.org`、`api_key` 和 Key 本身。

- [x] **步骤 2：写资料服务与仓储测试**

`MetadataServiceTests`（假 `IMetadataProvider`、临时库、假时钟）：

- `Matches_pending_titles_with_at_most_four_requests`：10 个待匹配作品，假提供者记录同时进行的请求数，最大值 ≤ 4；结束后都为 `Matched`，海报文件名为 `tmdb-movie-<id>-poster.jpg`；
- `Merges_requests_for_same_title`：匹配进行中再次触发（`KeyChanged()`、`LibraryChanges.Notify()`），同一作品只搜索 1 次；
- `Movie_search_retries_without_year`：带年份搜索无结果后，不带年份再搜一次并取第一条；
- `No_result_marks_unmatched`：两次都无结果 → `Unmatched`，之后的触发不再处理它；
- `Failure_marks_failed_and_retries_on_start`：提供者抛 `MetadataException(Network)` → `Failed`；新服务实例 `Start()` 后再处理一次；
- `Tv_fetches_names_for_local_seasons_only`：作品本地季为 [5]，只请求第 5 季；
- `Without_key_sends_nothing`：`IsConfigured == false` 时 `Start()`、`KeyChanged()` 都不调用提供者，作品保持 `Pending`；
- `Rematch_keeps_media_ids_and_history`：作品的一集有观看记录和 `media_translation` 行；`RematchAsync` 到另一个候选后作品的 `TmdbId` 和片名更新、`IsManual` 为真，媒体 ID、观看记录、`media_translation` 不变。

`SqliteLibraryRepositoryTests`：`Saved_metadata_appears_in_summary_and_detail`（摘要的 `Title` 用 TMDB 片名、`IsMatched`、`Rating`、`PosterFile`；详情的 `Overview`、`Genres`、`TmdbId`，集的 `EpisodeName`）。`SqliteMediaItemRepositoryTests.Find_includes_title_binding`。`SqliteMigratorTests` 版本号改为 9。`SecretLeakTests` 加一条：写入 TMDB Key 后在 `settings.json`、数据库、日志目录里都搜不到它。

- [x] **步骤 3：写剧集背景测试**

- `SeriesRequestsTests`：
  - `Bound_title_uses_tmdb_key_with_file_name_fallback`：识别键 `tv:game of thrones`、绑定 `TmdbId = 1399` → `SeriesKey == "tmdb:tv:1399"`、`FallbackSeriesKey == "tv:game of thrones"`，`Facts` 来自绑定；
  - `Unbound_title_keeps_file_name_key`：无绑定或 `TmdbId` 为空 → 识别键，`FallbackSeriesKey` 为空、`Facts` 为空；
  - `Unidentified_item_has_no_request`：`Identification == null` → null；
- `SeriesContextPreparerTests`：`Reuses_context_under_fallback_key`（存储里只有 `tv:sample` 的 ready 记录，请求键 `tmdb:tv:7` 回退键 `tv:sample` → 复用，不调用传输层）；`Sends_tmdb_facts_in_body`（请求正文 JSON 有 `tmdb` 对象，含 `title`、`original_title`、`overview`、`characters`；没有 `Facts` 时 `tmdb` 为 null）；`New_context_is_saved_under_primary_key`；
- `TranslationQueueTests`：`CanSearchFor` 在回退键下已有 ready 记录时返回 false。

- [x] **步骤 4：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~TmdbMetadataProviderTests|FullyQualifiedName~MetadataServiceTests|FullyQualifiedName~SqliteLibraryRepositoryTests|FullyQualifiedName~SqliteMediaItemRepositoryTests|FullyQualifiedName~SqliteMigratorTests|FullyQualifiedName~SecretLeakTests"
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~SeriesRequestsTests|FullyQualifiedName~SeriesContextPreparerTests|FullyQualifiedName~TranslationQueueTests"
```

- [x] **步骤 5：实现迁移和仓储**

`0009_metadata.sql`：

```sql
ALTER TABLE library_title ADD COLUMN metadata_state TEXT NOT NULL DEFAULT 'pending'
  CHECK (metadata_state IN ('pending','matched','unmatched','failed'));
ALTER TABLE library_title ADD COLUMN metadata_utc INTEGER;
ALTER TABLE library_title ADD COLUMN tmdb_id INTEGER;
ALTER TABLE library_title ADD COLUMN is_manual INTEGER NOT NULL DEFAULT 0;
ALTER TABLE library_title ADD COLUMN display_title TEXT;
ALTER TABLE library_title ADD COLUMN original_title TEXT;
ALTER TABLE library_title ADD COLUMN overview TEXT;
ALTER TABLE library_title ADD COLUMN rating REAL;
ALTER TABLE library_title ADD COLUMN genres TEXT;
ALTER TABLE library_title ADD COLUMN release_date TEXT;
ALTER TABLE library_title ADD COLUMN runtime_minutes INTEGER;
ALTER TABLE library_title ADD COLUMN season_count INTEGER;
ALTER TABLE library_title ADD COLUMN poster_file TEXT;
ALTER TABLE library_title ADD COLUMN backdrop_file TEXT;
ALTER TABLE library_title ADD COLUMN characters TEXT;
CREATE TABLE library_episode_name (
  title_id INTEGER NOT NULL REFERENCES library_title(id) ON DELETE CASCADE,
  season INTEGER NOT NULL,
  episode INTEGER NOT NULL,
  name TEXT NOT NULL,
  PRIMARY KEY (title_id, season, episode)
);
```

摘要和详情的显示片名为 `COALESCE(display_title, title)`。`SaveMetadata` 替换该作品的全部集名。`SqliteMediaItemRepository.Find` / `GetOrAdd` 左连接 `library_title` 填 `Binding`（`title_id` 为空时 `Binding` 为 null）。

- [x] **步骤 6：实现 TMDB 客户端与资料服务**

`TmdbMetadataProvider(HttpMessageHandler handler, ISecretStore secrets, IDelay delay, IAppLog log)`：按“规划时定下的实现决定”的“TMDB 接口”“TMDB 字段”。`DownloadImageAsync` 先写到 `<目标>.tmp` 再改名。`TestAsync` 请求 `authentication`。

`MetadataService(ILibraryRepository repository, IMetadataProvider provider, LibraryChanges changes, AppDataPaths paths, IClock clock, IAppLog log) : IMetadataService`：`Start()` 处理 `ListMetadataPending(includeFailed: true)`；收到 `LibraryChanges.Changed` 时处理 `ListMetadataPending(false)`（自身写入引起的通知不再触发新一轮）；`KeyChanged()` 同 `Start()`。匹配流程：`SearchAsync(kind, title, year)`；电影带年份无结果时 `SearchAsync(kind, title, null)`；取第一条 → `GetAsync` → 剧对本地每一季 `GetSeasonAsync` → 下载海报（`w342`）和背景图（`w780`）→ `SaveMetadata(isManual: false)`。`RematchAsync` 走同样的取资料和下载，`isManual: true`。`SearchCandidatesAsync` 直接转给提供者（不带年份）。每个作品处理完 `changes.Notify()`。

`App` 在 `MediaProbeWorker.Start()` 之后调用 `MetadataService.Start()`。依赖注入：`TmdbMetadataProvider` 用新的 `SocketsHttpHandler { ConnectTimeout = 20 s, AutomaticDecompression = All }`。

- [x] **步骤 7：实现剧集背景接入**

- `SeriesRequests.From`：键按决定 1；`Title`、`Year`、`Season` 仍用识别结果；`Facts` 来自 `Binding`（只有 `TmdbId` 非空时）。
- `SeriesRequests.LatestReady` 替换三个调用点的 `store.LatestReady(request.SeriesKey)`；`PreparedContext(SeriesRequest)` 同步改 `TranslationPanelViewModel`。
- `SeriesContextPreparer` 请求正文加 `tmdb`：`{title, original_title, overview（最多 800 个字符）, characters}` 或 null。
- `SeriesContextPrompt.System` 第 8 行的输入说明改为 `{"title", "year", "season", "tmdb", "search_results"}`，并说明 `tmdb` 可为 null，是 TMDB 的中文资料和角色名（英文原名），只作参考数据。
- `PlayerTranslations` 用 `SeriesRequests.From(media.Find(mediaId))`。

- [x] **步骤 8：重跑步骤 4 的两条命令，确认通过**

- [x] **步骤 9：设置“媒体库”组的 TMDB 部分**

`LibrarySettingsViewModelTests` 加：`Saving_key_marks_configured_and_requeues`（`SaveKey("abc")` 后 `HasKey`，凭据里有值，`IMetadataService.KeyChanged()` 被调用一次）、`Clearing_key_deletes_secret`、`Blank_key_is_not_saved`。

`LibrarySettingsViewModel` 构造函数加 `ISecretStore secrets, IMetadataService metadata`；成员 `bool HasKey`、`SaveKey(string key)`（去掉首尾空白；空串不保存）、`ClearKey()`、`Task<string> TestConnectionAsync()`。面板在文件夹列表下方加一组：“TMDB API Key”（`PasswordBox`，已配置时显示“已配置”，“保存”“清除”“测试连接”按钮和结果文字），说明“在 TMDB 官网注册账号 → 账户设置 → API → 申请个人用途的 Key（免费）→ 复制到这里。不填也能用：片名用文件名，海报用视频截帧。”，最底部一行弱化色的“影视资料来自 TMDB；本产品与 TMDB 无隶属关系”。

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~LibrarySettingsViewModelTests|FullyQualifiedName~TranslationPanelViewModelTests"
dotnet build source/CineGloss.slnx -c Debug
```

- [x] **步骤 10：开发者检查（不用真实 Key）**

数据目录 `tmp/appdata-m6-t03`，`-Library` 指向样片，环境变量 `CINEGLOSS_CREDENTIAL_SCOPE=m6-t03`（凭据名与用户的隔离）：设置“媒体库”组截图显示 Key 输入框、申请方法、来源声明；未配置 Key 时运行 1 分钟，日志里没有 `tmdb` 开头的行（LIB-02 的“不发请求”）。模拟手柄能把焦点移到 Key 输入框和三个按钮。

- [x] **步骤 11：`acceptance.md` 登记 A05（TMDB 客户端与服务测试）、A06（剧集背景回退测试）、A07（设置检查与无 Key 不发请求）**

- [x] **步骤 12：真实 TMDB 检查（仅当用户凭据存在）**

`cmdkey /list:CineGloss/tmdb/default` 能列出凭据时：不设 `CINEGLOSS_CREDENTIAL_SCOPE`，数据目录 `tmp/appdata-m6-t03-real`，`-Library` 指向样片，再把真实片源文件夹加入（只读）；等 1 分钟后截图设置页（确认没有错误文字），读数据库确认 `Game of Thrones` 作品 `metadata_state = 'matched'`、有中文片名和第 5 季集名，`Cache/posters/` 有海报文件。没有凭据时记为“未验证（T07 U02）”。

- [x] **步骤 13：同步文档、开 PR、合并**

architecture-library 第 3、5 节，architecture.md 第 2.2、5 节，architecture-translation 第 8 节已实现部分删除“目标规则，尚未实现”。PR 写 LIB-02、LIB-03（存储部分）、TRN-02、TRN-18。CI 通过后合并并登记。

## T04：海报墙、首页与基本详情页

**目标与验收：** 左侧导航有“电影”“电视剧”；两面海报墙按添加时间（默认）、片名、年份、评分排序；海报卡片左上角翻译状态、右下角评分、下方片名和日期（未匹配时日期位置写“未匹配资料”，海报用截帧）；首页有“继续观看”“电影”“电视剧”三行和“全部 ›”；点海报进入详情页，详情页有海报、片名、信息行、简介和播放按钮，能播放和继续播放；最近观看加缩略图；页面随扫描、截帧、TMDB、翻译进度自动刷新；手柄能走遍首页、两面海报墙和详情页（LIB-01）。

**依赖与已知事实：**

- T01～T03 已合并：`ILibraryRepository.ListTitles` / `GetTitle` 返回带截帧、海报、评分的摘要。
- `NavigationStack` 只存 `PageKey`；`PageNavigator.ShowContent(PageKey)` → `ShellPage.ShowContent(PageKey)` 用 `ContentFrame.Navigate(type)`；`ShellPage.Sections = [Home, Recent, Settings]` 用于 LB / RB。
- `PlaybackLauncher.Prepare(string path)` 按 `ResumePolicy` 决定起始位置；`App.OpenPathAsync(path, root, deleteHistory, openTranslationPanel)`。
- `TranslationQueue.StatusOf(mediaId)` 返回 `VideoTranslationStatus`；`TranslationText.VideoStatus(status)` 生成“翻译中 xx% / 已翻译 / 部分翻译 / 未翻译”。
- `RecentViewModel(history, fileExists, timeZone, statusText)`；`RecentItem(MediaId, Path, Title, Detail, Progress, IsSourceMissing, TranslationText)`。
- `FocusDriver.Move` 按方向找最近的可聚焦元素并滚入视野（M5）。

**阅读入口：** product-design 第 1.1～1.3 节、第 2.3～2.5 节、第 3.1～3.3 节（UX-BRW-01～06）、UX-VIS-03～06；原型 `prototypes/browse.html`（首页、海报墙）；`source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)`、`RecentPage.xaml(.cs)`；`source/CineGloss.Presentation/Recent/RecentViewModel.cs`。

**Files：**

- Create：`source/CineGloss.Presentation/Library/LibraryImages.cs`、`TitleStatus.cs`、`PosterCardItem.cs`、`PosterWallViewModel.cs`、`HomeViewModel.cs`、`ReloadThrottle.cs`、`TitleDetailViewModel.cs`；`source/CineGloss.Presentation/Navigation/PageRequest.cs`；`source/CineGloss.App.Windows/Controls/PosterCard.xaml(.cs)`、`WideCard.xaml(.cs)`；`source/CineGloss.App.Windows/Pages/LibraryWallPage.xaml(.cs)`、`TitleDetailPage.xaml(.cs)`
- Modify：`source/CineGloss.Presentation/Navigation/PageKey.cs`、`NavigationStack.cs`；`source/CineGloss.Presentation/Playback/PlaybackLauncher.cs`；`source/CineGloss.Presentation/Recent/RecentItem.cs`、`RecentViewModel.cs`；`source/CineGloss.App.Windows/Pages/HomePage.xaml(.cs)`、`RecentPage.xaml(.cs)`、`ShellPage.xaml(.cs)`；`Navigation/PageNavigator.cs`；`App.xaml.cs`、`AppServices.cs`
- Test：`source/tests/CineGloss.Presentation.Tests/Library/PosterWallViewModelTests.cs`、`HomeViewModelTests.cs`、`TitleStatusTests.cs`、`ReloadThrottleTests.cs`、`TitleDetailViewModelTests.cs`；`Navigation/NavigationStackTests.cs`；`Recent/RecentViewModelTests.cs`；`Playback/PlaybackLauncherTests.cs`
- 允许写入：上述文件。
- 禁止写入：播放页；`SettingsPage` 除导航外的部分。

**Interfaces：**

- Consumes：T01～T03 的仓储摘要与详情；`IWatchHistoryRepository`、`IMediaItemRepository`、`TranslationQueue.StatusOf`、`TranslationQueue.Changed`、`LibraryChanges`、`ITimerFactory`。
- Produces：

```csharp
// Presentation/Navigation
public enum PageKey { Home, Recent, Movies, Tv, Detail, Settings, Player }
public sealed record PageRequest(PageKey Page, long? TitleId = null);
// NavigationStack：Current 改为 PageRequest；Navigate(PageRequest page, bool fromNavigationMenu)；GoBack() 不变

// Presentation/Library
public sealed class LibraryImages(string postersDirectory, string framesDirectory, Func<string, bool> fileExists)
{
    public string? Poster(LibraryTitleSummary title);   // 海报 → 截帧 → null，返回完整路径
    public string? Frame(string? frameFile);
    public string? Backdrop(string? backdropFile);
}
public enum StatusTone { None, Success, Warning, Accent }
public sealed record StatusTag(string Text, StatusTone Tone);
public static class TitleStatus
{
    public static StatusTag? ForMovie(IEnumerable<VideoTranslationStatus> files);  // 决定 5
    public static StatusTag? ForShow(IEnumerable<VideoTranslationStatus> episodes);
    public static StatusTag? ForFile(VideoTranslationStatus status);               // “未翻译”返回 null
}
public sealed record PosterCardItem(long TitleId, string Title, string Subtitle, string? ImagePath, StatusTag? Status, string? RatingText);
public sealed record WideCardItem(string MediaId, string Path, string Title, string Detail, double Progress, string? ImagePath, StatusTag? Status);
public enum PosterSort { AddedTime, Title, Year, Rating }
public sealed class PosterWallViewModel(MediaKind kind, ILibraryRepository library, LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf)
{
    public PosterSort Sort { get; set; }   // 改动后立即重排
    public IReadOnlyList<PosterCardItem> Items { get; }
    public void Reload();
}
public sealed class HomeViewModel(ILibraryRepository library, IWatchHistoryRepository history, IMediaItemRepository items,
    LibraryImages images, Func<string, VideoTranslationStatus> statusOf, Func<string, bool> fileExists, TimeZoneInfo timeZone)
{
    public bool IsLibraryEmpty { get; }
    public IReadOnlyList<WideCardItem> ContinueWatching { get; }
    public IReadOnlyList<PosterCardItem> RecentMovies { get; }
    public IReadOnlyList<PosterCardItem> RecentShows { get; }
    public void Reload();
}
public sealed class ReloadThrottle(ITimerFactory timers, TimeSpan interval, Action reload) : IDisposable { public void Request(); }
public sealed record PlayAction(string MediaId, string Path, bool FromStart);
public sealed class TitleDetailViewModel(long titleId, ILibraryRepository library, IWatchHistoryRepository history,
    LibraryImages images, Func<string, VideoTranslationStatus> statusOf)
{
    public bool Exists { get; }
    public string Title { get; }
    public string InfoLine { get; }
    public string? Overview { get; }
    public string? PosterPath { get; }
    public string PrimaryLabel { get; }
    public PlayAction? Primary { get; }
    public PlayAction? FromStart { get; }   // 为空时不显示“从头播放”
    public void Reload();
}
// PlaybackLauncher.Prepare(string path, bool fromStart = false)；App.OpenPathAsync 同步加 fromStart
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已合并（`ba3b6bb`，PR #52；CI 通过；桌面锁屏未抓屏，视觉留 T07 真机覆盖）

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m6/poster-walls`；写 ViewModel 测试**

用内存假仓储（`ILibraryRepository` 的测试替身）和 `ManualTimerFactory`：

- `TitleStatusTests`：`Movie_prefers_active_then_translated_then_partial`；`Show_tag_only_while_an_episode_translates`（无翻译中的集 → null；一集 40% 翻译中 → `翻译中 40%`、`Accent`）；`Untranslated_file_has_no_tag`；
- `PosterWallViewModelTests`：`Default_sort_is_added_time_descending`；`Title_sort_uses_chinese_culture`（`StringComparer.Create(CultureInfo.GetCultureInfo("zh-CN"), true)`）；`Year_and_rating_sort_descending_with_missing_last`；`Unmatched_title_subtitle_says_unmatched`（`Subtitle == "未匹配资料"`，`ImagePath` 为截帧）；`Matched_title_shows_release_date_and_rating`（`Subtitle == "2015-04-12"`、`RatingText == "8.4"`）；
- `HomeViewModelTests`：`Empty_when_no_roots`；`Continue_excludes_missing_sources_and_formats_episode`（`"第 5 季 第 2 集 · 看到 12:34"`；电影 `"看到 12:34"`；源文件不存在的不出现）；`Rows_are_limited_to_twenty_recent_titles`；
- `ReloadThrottleTests`：`Coalesces_requests_within_interval`（1 秒内请求 5 次只重载 1 次；之后再请求再重载 1 次）；
- `TitleDetailViewModelTests`：`Unwatched_show_plays_first_episode`（`PrimaryLabel == "播放 第 1 季 第 1 集"`、`FromStart` 为 null）；`Partly_watched_episode_continues`（`"继续播放 第 1 季 第 2 集 12:34"`，`FromStart` 指向同一集）；`Completed_target_plays_from_start`（`"播放 第 1 季 第 2 集"`、`Primary.FromStart == true`）；`Movie_labels_omit_episode`（`"继续播放 45:00"`）；`Info_line_joins_rating_year_genres_runtime_status`（`"8.4 · 2019 · 剧情／科幻 · 2 小时 10 分 · 已翻译"`；剧用 `"共 n 季"`，n 取 TMDB 季数，没有时取本地季数）；
- `NavigationStackTests`：现有用例改用 `PageRequest`；加 `Detail_requests_keep_title_id_on_back`；
- `RecentViewModelTests`：加 `Items_carry_frame_thumbnail`；
- `PlaybackLauncherTests.From_start_ignores_resume_position`。

- [x] **步骤 2：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~Library|FullyQualifiedName~NavigationStackTests|FullyQualifiedName~RecentViewModelTests|FullyQualifiedName~PlaybackLauncherTests"
```

- [x] **步骤 3：实现 Presentation 类型，重跑步骤 2 的命令确认通过**

时长格式：不足 1 小时 `"m 分"`，否则 `"h 小时 m 分"`；评分保留一位小数（`InvariantCulture`）；日期原样用 TMDB 的 `yyyy-MM-dd`，没有日期但有年份时用年份。

- [x] **步骤 4：导航**

`PageNavigator` 和 `ShellPage.ShowContent(PageRequest)`：`Movies`、`Tv` → `LibraryWallPage`（参数为 `MediaKind`），`Detail` → `TitleDetailPage`（参数为 `TitleId`）；同一 `PageRequest` 不重复导航。左侧导航在“最近观看”后加“电影”（`&#xE8B2;`）、“电视剧”（`&#xE7F4;`），选中样式同现有项；`Sections = [Home, Recent, Movies, Tv, Settings]`。`FocusContent` 的导航项回退映射补上两项。

- [x] **步骤 5：卡片控件与页面**

- `PosterCard`：`Button` 内 128×192 海报（`BitmapImage.DecodePixelWidth = 256`，无图时 `BrowseHoverBrush` 底加片名首字）、左上角状态标签（`Success` 绿、`Warning` 橙、`Accent` 蓝）、右下角评分、下方 13px 片名和 12px 弱化色副标题；悬停和获得焦点时上移 3px 并加 `ThemeShadow`（UX-VIS-04），焦点描边沿用 M5 `FocusVisuals`。
- `WideCard`：16:9 截帧（最小宽 220、默认 256）、底部 3px 进度条、左上角状态标签、标题和详情。
- `HomePage`：有根目录时三行（`ScrollViewer` 横向，行标题 16px 粗体，右侧“全部 ›”按钮），每行为空时整行不显示；点“继续观看”卡片走 `App.OpenPathAsync` 直接播放（UX-NAV-06），点海报进入详情。
- `LibraryWallPage`：标题“电影”或“电视剧”（22px 粗体），右上角排序 `ComboBox`（添加时间、片名、年份、评分），海报墙用 `ItemsRepeater` + `UniformGridLayout`（列间距 16、行间距 22）；空时显示“还没有电影”或“还没有电视剧”。
- `TitleDetailPage`（T04 的基本版）：左侧 200×300 海报，右侧 28px 粗体片名、信息行、简介、主按钮（`BrowsePrimaryButtonBrush`）和“从头播放”；`Exists` 为假时显示“这部作品已不在媒体库里”。
- `RecentPage` 每行加 128×72 缩略图。
- 每个页面在 `Loaded` 时订阅 `LibraryChanges.Changed` 和 `TranslationQueue.Changed`（通过 `ReloadThrottle`，间隔 1 秒），`Unloaded` 时退订。
- 页面进入后手柄第一次按方向键或 A 把焦点放到内容区第一个卡片（沿用 `ShellPage.FocusContent`）。

```bash
dotnet build source/CineGloss.slnx -c Debug
```

预期：零警告；`ShellPage.xaml.cs` 不超过 400 行。

- [x] **步骤 6：开发者检查**

数据目录 `tmp/appdata-m6-t04`，`-Library` 指向样片，先用开发构建播放 `Sample.Show.S01E02.mkv` 到 50% 后退出（制造观看记录），`CINEGLOSS_GAMEPAD_EMULATION=1`：

1. 首页截图：三行都有内容，“继续观看”卡片显示 `第 1 季 第 2 集 · 看到 …` 和进度条；
2. 电影墙截图：3 张海报（截帧）、副标题“未匹配资料”；切到“片名”排序后顺序变为 Alpha、Beta、Gamma；
3. 电视剧墙 1 张海报 → 点开详情：主按钮“继续播放 第 1 季 第 2 集 …”，按下后进入播放页并从断点开始；B 返回详情页，再 B 返回电视剧墙；
4. 只用模拟手柄：LB / RB 依次切换首页、最近观看、电影、电视剧、设置；方向键在海报墙里上下左右移动，焦点卡片上移且描边可见；A 进入详情；
5. 最近观看页每行有缩略图。

`acceptance.md` 登记 A08（ViewModel 测试）、A09（海报墙与首页检查）。

- [x] **步骤 7：开 PR、合并**

PR 写 LIB-01、UX-BRW-01～06。CI 通过后合并并登记。

## T05：完整详情页与重新匹配

**目标与验收：** 详情页顶部用背景图（没有时用海报，再没有用截帧）的模糊放大图作背景；信息行下方有技术信息标签；剧集有季标签（手柄 LB / RB 切换）和各集横版卡片（截帧、进度条、翻译状态、“第 n 集 · 集名”“时长 · 已看完 / 看到 mm:ss”）；点一集按断点规则播放；电影有多个文件时列出文件；“重新匹配”（未匹配时“手动匹配资料”，手柄 X）弹出搜索框，搜 TMDB 并改选，改选后海报和资料更新、观看历史和翻译缓存不受影响（LIB-03）。

**依赖与已知事实：** T04 已合并：`TitleDetailPage` 基本版、`TitleDetailViewModel`、`WideCard`。T03 的 `IMetadataService.SearchCandidatesAsync` / `RematchAsync`。`ShellPage` 处理浏览页手柄动作：`SwitchSection` 切导航、`More` 调 `FocusDriver.More`（`IGamepadTarget.TryMore`）。`GamepadKeyTable` 浏览页的 X 和 LB / RB 行文字需要更新。

**阅读入口：** product-design UX-BRW-05～07；product-design-player 6.2；`source/CineGloss.App.Windows/Input/IGamepadTarget.cs`、`FocusDriver.cs`（`More`、`ClosePopup`）；`source/CineGloss.Presentation/Settings/GamepadKeyTable.cs`。

**Files：**

- Create：`source/CineGloss.Presentation/Library/MediaTechText.cs`、`RematchViewModel.cs`；`source/CineGloss.App.Windows/Controls/RematchDialog.xaml(.cs)`；`source/CineGloss.App.Windows/Input/IGamepadSwitchTarget.cs`
- Modify：`source/CineGloss.Presentation/Library/TitleDetailViewModel.cs`；`source/CineGloss.App.Windows/Pages/TitleDetailPage.xaml(.cs)`、`ShellPage.xaml.cs`（`SwitchSection` 先交给页面）；`source/CineGloss.Presentation/Settings/GamepadKeyTable.cs`
- Test：`source/tests/CineGloss.Presentation.Tests/Library/TitleDetailViewModelTests.cs`、`MediaTechTextTests.cs`、`RematchViewModelTests.cs`；`Settings/GamepadKeyTableTests.cs`
- 允许写入：上述文件；`docs/product-design/product-design-player.md` 不改（6.2 已写好）。
- 禁止写入：仓储、TMDB 客户端（如需新查询，先回到计划外建议）。

**Interfaces：**

- Consumes：T04 的 `TitleDetailViewModel`、`LibraryImages`、`WideCardItem`、`PlayAction`；T03 的 `IMetadataService`、`MetadataCandidate`；T02 的 `MediaTechInfo`。
- Produces：

```csharp
// TitleDetailViewModel 新成员
public string? BackdropPath { get; }
public IReadOnlyList<string> TechTags { get; }
public IReadOnlyList<int> Seasons { get; }
public int? SelectedSeason { get; }
public bool SwitchSeason(int delta);                 // 越界时不动并返回 false
public IReadOnlyList<WideCardItem> Episodes { get; } // 当前季
public IReadOnlyList<WideCardItem> Files { get; }    // 电影且多于一个文件时
public string RematchLabel { get; }                  // "重新匹配" / "手动匹配资料"
public MediaKind Kind { get; }
// Presentation/Library/MediaTechText.cs
public static class MediaTechText { public static IReadOnlyList<string> Tags(MediaTechInfo? tech); }
// Presentation/Library/RematchViewModel.cs
public sealed record CandidateItem(MetadataCandidate Candidate, string Title, string Detail, string? ThumbnailUrl);
public sealed class RematchViewModel(long titleId, MediaKind kind, string initialQuery, IMetadataService metadata)
{
    public string Query { get; set; }
    public IReadOnlyList<CandidateItem> Results { get; }
    public string StatusText { get; }   // "" / "正在搜索…" / "没有找到结果" / "还没有配置 TMDB Key" / "无法连接 TMDB"
    public Task SearchAsync(CancellationToken ct);
    public Task<bool> ChooseAsync(CandidateItem item, CancellationToken ct);
}
// App.Windows/Input/IGamepadSwitchTarget.cs
internal interface IGamepadSwitchTarget { bool TrySwitch(int amount); }
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已合并（`e2f4e8c`，PR #53；CI 通过；桌面锁屏未抓屏，视觉留 T07 真机覆盖）

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m6/detail-page`；写测试**

- `MediaTechTextTests`：`Tags_for_4k_hdr10_eac3_with_subtitles`（`3840×2160`、`Hdr10`、`eac3`、6 声道、2 条英文字幕 → `["4K", "HDR10", "E-AC-3 5.1", "英文字幕 2 条"]`）；`Resolution_buckets`（高 ≥ 2000 或宽 ≥ 3800 为 `4K`，高 ≥ 1000 为 `1080p`，高 ≥ 700 为 `720p`，其余 `<高>p`）；`Dynamic_range_labels`（`DolbyVision` → `杜比视界`、`Hlg` → `HLG`、`Sdr` 不出标签）；`Audio_names_and_channels`（`ac3` AC-3、`eac3` E-AC-3、`truehd` TrueHD、`dts` DTS、`aac` AAC、`flac` FLAC、`opus` Opus，其余大写原名；2 → 2.0、6 → 5.1、8 → 7.1，其余 `n 声道`）；`No_subtitle_tag_when_zero`；`Null_tech_has_no_tags`；
- `TitleDetailViewModelTests` 加：`Selected_season_follows_play_target`；`Switch_season_moves_within_bounds`（[1, 2] 从 1 切到 2 返回 true，再 +1 返回 false）；`Episode_card_text`（`"第 2 集 · 集名"`；没有集名 `"第 2 集"`；副标题 `"45 分 · 已看完"`、`"45 分 · 看到 12:34"`、没看过 `"45 分"`、时长未知时省去时长）；`Movie_lists_files_only_when_multiple`；`Backdrop_falls_back_to_poster_then_frame`；`Rematch_label_depends_on_match`；
- `RematchViewModelTests`（假 `IMetadataService`）：`Search_lists_candidates_of_same_kind`（`Detail` 为 `"2015 · 电视剧"`，缩略图 `https://image.tmdb.org/t/p/w92<路径>`）；`Empty_result_says_not_found`；`Not_configured_says_so_without_calling`；`Choose_rematches_and_returns_true`；`Network_error_is_reported`；
- `GamepadKeyTableTests`：浏览页 X 行为“当前项的更多操作（如删除观看记录、重新匹配资料）”，LB / RB 行为“切换左侧导航的上一项 / 下一项；在剧集详情页切换季”。

- [x] **步骤 2：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~TitleDetailViewModelTests|FullyQualifiedName~MediaTechTextTests|FullyQualifiedName~RematchViewModelTests|FullyQualifiedName~GamepadKeyTableTests"
```

- [x] **步骤 3：实现 ViewModel 与按键表，重跑步骤 2 的命令确认通过**

技术标签取播放目标文件的 `Tech`。默认季为播放目标所在的季。集卡片点击用 `PlayAction(FromStart: false)`（交给 `ResumePolicy`：看完的从头、看了一半的续播）。

- [x] **步骤 4：详情页界面与对话框**

- 背景：顶部区域放 `Image`（`Stretch = UniformToFill`）加覆盖的 `Rectangle`（`AcrylicBrush`，`TintColor` 取 `BrowseContentBrush` 的颜色、`TintOpacity = 0.6`），下缘渐变到内容区底色。
- 技术标签：信息行下方一排小标签（6px 圆角、`BrowseCardBrush` 底）。
- 季标签：一排按钮“第 1 季”“第 2 季”……，当前季为选中样式；`TitleDetailPage` 实现 `IGamepadSwitchTarget.TrySwitch`：调用 `SwitchSeason`，只要作品有两季以上就返回 true（在第一季或最后一季时停在原处，不切换左侧导航）；电影和只有一季的剧返回 false。`ShellPage` 收到 `SwitchSection` 时先问当前页面，页面返回 false 再切换左侧导航。
- 各集：`ItemsRepeater` + `UniformGridLayout`（`MinItemWidth = 220`，`ItemsStretch = Fill`）放 `WideCard`。
- 电影多文件：“文件”小标题下列出 `WideCard`（标题为文件名）。
- “重新匹配”按钮；`TitleDetailPage` 实现 `IGamepadTarget.TryMore` 打开对话框。`RematchDialog`（`ContentDialog`）：搜索框（初始为当前片名）、“搜索”按钮、结果列表（92px 宽缩略图、片名、`Detail`），选中一条即调用 `ChooseAsync`，成功后关闭并重新加载详情；未配置 Key 时显示状态文字和“去设置”按钮（导航到设置页）。手柄 B 关闭对话框（`FocusDriver.ClosePopup` 已支持）。

```bash
dotnet build source/CineGloss.slnx -c Debug
```

- [x] **步骤 5：开发者检查**

数据目录沿用 `tmp/appdata-m6-t04`（有观看记录），`CINEGLOSS_GAMEPAD_EMULATION=1`：

1. 电视剧详情截图：模糊背景（无 TMDB 时用截帧）、技术标签 `360p` 和 `AAC 2.0`（样片为 640×360、AAC 立体声）、季标签，第 1 季两张集卡片，第 2 集有进度条；
2. 模拟 RB 切到第 2 季，再按 RB 仍停在第 2 季、左侧导航不变；LB 切回第 1 季；在电影详情页按 RB 切换左侧导航；
3. A 播放第 1 集，从头开始；B 返回详情；
4. X 打开重新匹配对话框，未配置 Key 时显示“还没有配置 TMDB Key”，B 关闭；
5. `Alpha` 电影详情显示 `英文字幕 1 条`。

`acceptance.md` 登记 A10（详情页与重新匹配测试和检查）。

- [x] **步骤 6：开 PR、合并**

PR 写 LIB-03、UX-BRW-05～07。CI 通过后合并并登记。

## T06：搜索

**目标与验收：** 标题栏中间有搜索框；点它、按 Ctrl+F 或手柄 Y 弹出搜索浮层，输入时即时显示结果（海报、片名、电影或电视剧、年份），按片名和文件名匹配；返回键（Esc / B）关闭浮层；选中结果进入详情页（LIB-01、UX-BRW-10）。

**依赖与已知事实：** T04 已合并（`PageRequest`、详情页）。`KeyboardBindings.Default` 是 `KeyChord → InputCommand` 的字典，`ShellPage.OnKeyDown` 只处理 `OpenFile` 和 `Back`；`GamepadBindings` 浏览页没有绑定 Y；`FocusDriver.Track(flyout)` 后 `ClosePopup` 能关闭该浮层。

**阅读入口：** product-design UX-NAV-02、UX-BRW-10；product-design-player 6.2；`source/CineGloss.Core/Input/KeyboardBindings.cs`、`GamepadBindings.cs`、`InputAction.cs`；`source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)`。

**Files：**

- Create：`source/CineGloss.Presentation/Library/SearchViewModel.cs`；`source/CineGloss.App.Windows/Controls/SearchFlyout.xaml(.cs)`
- Modify：`source/CineGloss.Core/Input/InputAction.cs`（加 `Search`）、`KeyboardBindings.cs`（`[new(InputKey.F, true)] = new(InputAction.Search)`）、`GamepadBindings.cs`（`Browse` 的 `Y` → `Search`）；`source/CineGloss.Core/Abstractions/ILibraryRepository.cs`、`source/CineGloss.Infrastructure/Storage/SqliteLibraryRepository.cs`（`Search`）；`source/CineGloss.Presentation/Settings/GamepadKeyTable.cs`（浏览页加 `Row("Y", "搜索", Y)`）；`source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)`
- Test：`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteLibraryRepositoryTests.cs`；`source/tests/CineGloss.Presentation.Tests/Library/SearchViewModelTests.cs`；`source/tests/CineGloss.Core.Tests/Input/KeyboardBindingsTests.cs`、`GamepadBindingsTests.cs`；`source/tests/CineGloss.Presentation.Tests/Settings/GamepadKeyTableTests.cs`
- 允许写入：上述文件。
- 禁止写入：播放页按键。

**Interfaces：**

- Consumes：T04 的 `LibraryImages`、`PageRequest`；T01 的仓储。
- Produces：

```csharp
// ILibraryRepository 新成员
IReadOnlyList<LibraryTitleSummary> Search(string text, int limit);
// Presentation/Library/SearchViewModel.cs
public sealed record SearchResultItem(long TitleId, string Title, string Detail, string? ImagePath); // Detail："电视剧 · 2015"
public sealed class SearchViewModel(ILibraryRepository library, LibraryImages images)
{
    public string Query { get; set; }      // 设置后立即重新查询
    public IReadOnlyList<SearchResultItem> Results { get; }
    public string StatusText { get; }      // 空查询 ""；无结果 "没有找到"
}
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已合并（`4682f43`，PR #54；CI 通过）

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m6/search`；写测试**

- `SqliteLibraryRepositoryTests`：`Search_matches_title_original_title_and_file_name`（片名 `Sample Show`、TMDB 原名、文件名 `Alpha.Movie.2019.1080p…` 各能命中；`alpha` 忽略大小写命中）；`Search_ranks_prefix_matches_first`；`Search_excludes_items_outside_walls`（缺失文件、单独打开的文件不命中）；`Search_escapes_like_wildcards`（输入 `%` 和 `_` 按字面匹配）；`Search_limits_results`（limit 20）；
- `SearchViewModelTests`：`Blank_query_has_no_results`；`No_match_says_not_found`；`Result_detail_shows_kind_and_year`（`"电影 · 2019"`；没有年份时 `"电影"`）；
- `KeyboardBindingsTests.Ctrl_F_maps_to_search`、`GamepadBindingsTests.Browse_Y_maps_to_search`；
- `GamepadKeyTableTests` 加浏览页 Y 行。

- [x] **步骤 2：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteLibraryRepositoryTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~SearchViewModelTests|FullyQualifiedName~GamepadKeyTableTests"
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~Input"
```

- [x] **步骤 3：实现，重跑步骤 2 的命令确认通过**

`Search` 按“规划时定下的实现决定”的“搜索”：SQL `LIKE ... ESCAPE '\'`，对显示片名、`library_title.title`、`original_title` 和海报墙文件的 `media_item.title` 匹配。

- [x] **步骤 4：界面**

标题栏中间放一个按钮样式的搜索框（放大镜图标和“搜索片名或文件名”，宽 320），点击、Ctrl+F（`ShellPage.OnKeyDown` 处理 `Search`）或手柄 Y（`IGamepadHandler.OnGamepad` 处理 `Search`）打开 `SearchFlyout`（`Flyout`，`FocusDriver.Track` 跟踪）。浮层宽 420：顶部 `TextBox` 自动获得焦点，`TextChanged` 时设置 `Query`；下方结果列表（48×72 海报、片名、`Detail`），方向键 ↓ 从输入框进入列表；A / Enter 选中结果 → 关闭浮层 → 导航到 `PageRequest(Detail, id)`；Esc 和手柄 B 关闭浮层，且不触发页面返回。

```bash
dotnet build source/CineGloss.slnx -c Debug
```

- [x] **步骤 5：开发者检查**

数据目录 `tmp/appdata-m6-t04`：Ctrl+F 打开浮层，输入 `sam` 截图显示 `Sample Show`；输入 `alpha` 显示 Alpha 电影；Enter 进入详情。模拟手柄：Y 打开浮层，↓ 到结果，A 进入详情；再 Y 打开，B 关闭浮层且仍停在当前页。`acceptance.md` 登记 A11（搜索测试与检查）。

- [x] **步骤 6：开 PR、合并**

PR 写 LIB-01（搜索）、UX-BRW-10。CI 通过后合并并登记。

## T07：用户检查与 M6 收尾

**目标与验收：** 用户用真实片源、自己的 TMDB Key 和真手柄完成检查；按反馈修复；验收表走完一遍；记录写摘要；`status.md` 标 M6 完成；计划状态标已完成。只改文档，直接提交到 `main`；修复走 `m6/<简短英文名>` 分支和 PR。

**依赖与已知事实：** T01～T06 已合并。真实片源路径只在 `CLAUDE.local.md`；TMDB Key 由用户自己在设置里填写。

**阅读入口：** `acceptance.md`、`record.md`；`docs/status.md`；roadmap 2.5。

**Files：**

- Modify：`docs/tasks/2026-11-29-m6-library/acceptance.md`、`record.md`、`plan/plan.md`（结果行、计划状态）；`docs/status.md`
- Interfaces：不适用。

**失败与回滚：** 某项不通过时照实记“失败”，在 `status.md`“未完成”写一条并向用户提出修复任务；M6 只在失败项修复并复测通过后才标完成，否则 `status.md` 写“M6 进行中：等待 <修复任务>”。HDR 截帧观感用户不满意但可接受时记“通过（有限制）”并写进“已知限制”。

**结果：** 已完成（用户真机检查 U01～U05 全部通过，M6 收尾）

### 实施步骤

- [x] **步骤 1：交给用户检查**

在回复里给出启动命令（PowerShell：`$env:CINEGLOSS_DATA_DIR='E:\watch\tmp\appdata'` 后运行 `scripts/Start-App.ps1`）和检查单，等用户给出结果：

- **U01 真实文件夹（LIB-01）**：在设置“媒体库”组添加真实片源所在的文件夹；电视剧墙出现《权力的游戏》，详情页第 5 季列出 E02～E10；重启软件后仍在；
- **U02 TMDB（LIB-02、LIB-03）**：在设置里填自己的 TMDB Key，“测试连接”显示连接成功；1 分钟内出现海报、中文片名、简介、评分和集名；对一部作品“重新匹配”到别的条目再改回来，观看进度和翻译状态不变；
- **U03 截帧（LIB-02）**：清除 Key 或看一个未匹配的作品，4K HDR 片源的截帧颜色是否可以接受；
- **U04 只用手柄走遍（INP-02、UX-NAV-09）**：首页 → 电视剧墙 → 详情页 LB / RB 切季 → A 播放一集 → B 返回 → X 重新匹配对话框 → B 关闭 → Y 搜索并进入结果 → 设置“媒体库”组；
- **U05 剧集背景**：用已翻译过的那一集所在的剧，在绑定 TMDB 后翻译另一集（会产生少量费用，可选），翻译过程面板的“剧集背景与对照表”显示“已生成”并沿用之前的对照表。

- [x] **步骤 2：按反馈修复并复测**

- [x] **步骤 3：登记验收、记录和状态**

`acceptance.md` 每项写“通过 / 失败 / 未验证”和日期；`record.md` 开头写 3～5 行摘要；`status.md`：阶段表写 M6 完成及链接，“进行中任务”改为“无”，下一步写 M7 发布计划；计划状态改为 `已完成（<日期>，最终 SHA <最后一个代码任务的 SHA>）`。

- [x] **步骤 4：自审并提交推送到 `main`**

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T07 步骤 1，再在步骤 1 等用户的检查结果；任务之间不询问是否继续，不在中途结束回复。
- 必须停下的情况：只限“执行授权”节列出的三类。停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；
  - T06 的结果和 T07 的收尾随 T07 的提交；
  - 不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场（`git log`、`gh pr list`、分支），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“已合并”“已通过”必须有本轮实际工具结果；没有依据时写“未知”。
- 版本：每个任务一个分支和 PR；只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。未列入执行授权的 push、发布或部署不执行。
