# 翻译请求记录与“请求与回复”详情页实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 每一批的每一次尝试和剧集背景的生成请求，都把请求和回复（不含 API Key）压缩保存在本机并登记；“翻译”页的批次行展开后显示三行“标签 + 值”和“查看请求与回复”，打开盖在播放页上的详情浮层（过程、原文与译文、原始数据三页）；删除这一集的译文、重新翻译成功、重新生成剧集背景时按规则删除记录；设置页显示记录总大小并可打开文件夹（TRN-22）。

**架构：** Core 新增 `Translation/Tracing`：记录的数据结构、按尝试收集的 `TraceRecorder`（同时是传输层的接收器 `IChatTraceSink`）和存储接口 `IRequestTraceStore`；`BatchRunner`、`SeriesContextPreparer` 每次尝试组装一份 `TraceRecord` 交给存储，`TranslationJob` 填写批次来由并把记录 ID 放进 `BatchSnapshot`。Infrastructure 的 `SqliteRequestTraceStore` 在后台单线程把记录 gzip 写成文件、登记到 `request_trace` 表，负责查询、删除和启动清理。Presentation 的 `RequestTraceViewModel` 及几个小的计算类把记录算成界面要的数据；App.Windows 的 `RequestTraceOverlay` 只负责画。

**技术栈：** .NET SDK 10.0.404；WinUI 3（`Microsoft.WindowsAppSDK.WinUI` 1.8.260803003）；`CommunityToolkit.Mvvm` 8.4.2；`Microsoft.Data.Sqlite`；`System.Text.Json`、`System.IO.Compression`（随 SDK）；测试 `xunit.v3` 4.0.3（版本见 `source/Directory.Packages.props`）。**不新增 NuGet 包。**

**规格：**

- 技术方案：`E:\watch\docs\architecture\architecture-translation-trace.md`（第 1～10 节，全部是“目标规则，尚未实现”）。
- 界面：`E:\watch\docs\product-design\product-design-player-translation.md` UX-TRN-07、UX-TRN-09、第 3 节 UX-TRN-14～20 及其后的“请求记录”段；`E:\watch\docs\product-design\product-design-settings.md` AI 翻译组“请求记录”一行。
- 需求：`E:\watch\docs\requirements-translation.md` TRN-22。
- 原型：`E:\watch\docs\product-design\prototypes\translate-trace.html`（详情页）、`E:\watch\docs\product-design\prototypes\restyle.html`（“翻译”页）；尺寸、颜色、文案换算见附录。
- 本计划“规格依据”节补充的四条决定。

**计划形式：** 单文件计划；附录 `E:\watch\docs\tasks\2026-12-01-translation-trace\plan\appendix-visual.md`（界面的视觉与文案规格）。

**执行方式：** 当前会话串行执行（默认）。T01～T09 依次进行，后面的任务用前面任务的接口。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-12-01-translation-trace\plan\plan.md`

**创建时间：** 2026-12-01 12:40（UTC+08:00）

**计划状态：** 执行中

## 规格依据

规则以上列规格文件为准，本节不重复。规划时对照代码发现规格有四处需要补充，按下面的决定实现，并在 T09 写回 `architecture-translation-trace.md`：

1. **没有进行中任务时也显示缓存行。** 现在翻完一集重启后，“翻译”页批次列表是空的（“暂无批次记录”），按规格的“缓存行按条目范围找记录”就找不到入口。决定：当这一集没有任务快照（或快照里没有批次行），而显示的修订（`TranslationDisplay.Revision`）有译文时，按字幕条目顺序把已有译文的连续条目合成“缓存”行（每段一行，编号从 1 起），展开后按第 5 节列出找到的记录。从没翻译过的视频仍显示“暂无批次记录”。
2. **按“批次键”而不是 `cue_ids` 找记录。** 一批补发修补请求后，成功的那次尝试只含修补的几条，用 `cue_ids` 判断会把这一批显示成“第 301–301 条”。决定：索引表不存 `cue_ids`，改存 `batch_key`（每次派发一批时生成的 32 位十六进制 GUID）；`first_cue`、`last_cue` 存这一批（`TranslationRow`）的范围而不是本次发出的条目。缓存行找“`revision_id` 相同、范围落在缓存行内、同一 `batch_key` 下有一次结论为成功”的批次，列出该批次键下的全部尝试。
3. **去掉批次行的译文预览。** 规格要求展开后不再显示预览行，`IBatchObserver.Received` 的 `previewLine` 参数、`BatchSnapshot.Preview` 和 `TranslationJob` 里收集预览的代码一并删除，不留死代码。
4. **批次来由多一种。** 规格列了“从播放位置开始的第一批、向后的批次、回头补的批次、从 #20 拆出、用户点‘重试此批’”；主按钮“重试失败的批次”也会重发，记为“重试失败的批次”。

## 全局约束

- 分支：在已有分支 `feat/translation-trace`（基于 `main`，已有规划文档提交 `8339621`）上完成全部任务，每个任务提交一次；全部完成并通过 T09 后开一个 PR。提交信息英文、带类型前缀和任务编号（如 `feat(trace): T01 report request parts and per-cue validation`），不加 `Co-Authored-By` 或“Generated with”之类的署名行；PR 描述写做了什么、需求 ID、实际验证了什么、哪些未验证，也不署名。暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- C# 代码：可空引用开启，警告视为错误；接口只加本计划用到的成员。依赖方向（`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`）：Core 不加包、不引用 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；WinUI 只在 App.Windows。Core 新代码放在 `source/CineGloss.Core/Translation/Tracing/`，命名空间 `CineGloss.Core.Translation.Tracing`；Presentation 新代码放在 `source/CineGloss.Presentation/Player/Translation/Trace/`，命名空间 `CineGloss.Presentation.Player.Translation.Trace`。
- 已有测试不删除、不放宽。按规格改变行为的测试原地改写，并在 PR 描述里列出：本计划已点名的是 `TranslationPanelViewModelTests` 第 440 行附近断言 `DetailText` 含“思考 未提供”的测试（改为断言 `Details` 的 tokens 行），以及 `RecordingBatchObserver.PreviewLines`（随预览一起删除）。
- 隐私（规格第 6 节）：记录里不出现 API Key；请求头只留 `Content-Type`、`Accept`、`User-Agent`；地址里 `key`、`api_key`、`token`、`access_token`、`secret`、`sig`、`signature`（不分大小写）查询参数的值换成 `••••`（四个 U+2022），去掉地址里的用户名和密码。执行中任何命令、日志、提交、PR 描述都不打印 Key。
- 记录写入失败只写日志（事件名 `translation.trace`，字段 `status=error kind=<异常类型名>`），不影响翻译，不抛给调用方。
- 开发启动一律用 `scripts/Start-App.ps1`，启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`，截图 `-Action Screenshot -Out tmp/trace-shots/<任务>-<名称>.png`，鼠标 `-Action Click -X -Y`、按键 `-Action Key -Keys <键>`（坐标取自刚截的图）。桌面锁屏截不到图时，该项记“未验证（用户检查）”，不阻塞。模拟手柄在本机送不到应用（`docs/status.md`“未完成”），手柄项只写进用户检查清单。
- 允许写入：`E:\watch` 下的 `source/`、本计划集文件夹 `docs/tasks/2026-12-01-translation-trace/`、`docs/status.md`、“规格”所列文档中与本任务对应的小节（去掉“目标规则，尚未实现”、按“规格依据”四条改写）、`docs/architecture/architecture.md` 第 2 节项目表里对新文件的一句话（文件已 19.7 KB，**只能**在不超过 20 KB 时加；加不下就不加，记进 record.md 作为待拆分项）、`E:\watch\tmp\` 下的临时目录。
- 禁止：新增 NuGet 包；改 `.github/workflows/`；安装软件；在 C 盘写测试或开发数据（测试临时目录一律用 `TestPaths.NewTempDirectory()`，它在 `tmp/test-runs/`）；复制真实片源或其字幕进项目；读 `E:\电影翻译\private\`、`E:\电影翻译\data\`；修改 `tmp/appdata-m4-t12` 本身。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。T01～T08 只跑各自列出的构建和定向测试；启动应用、真实请求、截图集中在 T09 跑一轮。界面观感、手柄操作记为“未验证（用户检查）”，不记为通过。验证只用本计划列出的命令与判据，不另加检查；计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 在 `feat/translation-trace` 上提交；T09 推送该分支、开一个 PR、等 CI；
  - 在本机启动、关闭 CineGloss 开发构建，用 `scripts/Invoke-AppWindow.ps1` 操作它；在 `tmp/` 下复制、删除本计划用的数据目录；只读打开真实片源 `D:\迅雷云盘\【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季[全10集][简繁英字幕].Game.of.Thrones.S05.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV\Game.of.Thrones.S05E04.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV.mkv`（文件名以目录里实际为准）；
  - T09 用应用里已配置的 DeepSeek Key 真实翻译 S05E04 整集一次（约 700 条、20 批左右，模型和思考强度沿用数据目录里的设置），以及运行一次只读扫描记录的显式测试。
- 不做：合并 PR、推 tag、发布、改仓库设置或系统设置（包括断网）、在设置里改模型或打开联网搜索、对其他集发起翻译。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。包括：T09 时数据目录里没有可用的 Key（应用提示未配置）；T09 的 Key 扫描找到了 Key。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| Key 经请求头、地址或错误正文进入记录 | 记录里搜不到 Key；只留三种请求头；地址参数脱敏 | T02 `TraceRedactionTests`、`HttpChatTransportTests.Trace_sink_gets_request_and_events_without_key`；T04 `SqliteRequestTraceStoreTests.Saved_record_has_no_api_key`；T09 步骤 4 真实记录扫描 |
| 写盘慢或出错拖慢、打断翻译 | 翻译线程只把记录交给队列，写失败只写日志 | T04 `Save_does_not_block_or_throw_when_directory_is_unwritable`；T03 `BatchRunnerTests.No_trace_without_context` |
| 用户停止或关闭软件时，进行中的尝试没有记录或卡住关闭 | 取消的尝试写一份“已取消”记录；关闭时最多等 2 秒 | T03 `Trace_cancel_records_cancelled`；T04 `Dispose_waits_at_most_two_seconds`；T09 步骤 3 停止一次 |
| 删除这一集或重新翻译后，旧记录文件残留 | 删除这一集：修订文件夹删除；Promote：其他已完成修订的记录删除，`building` 保留；启动清理兜底 | T04 `PruneAfterPromote_removes_other_revisions`、`Cleanup_removes_orphans`、`SqliteTranslationCacheMaintenanceTests.Delete_removes_trace_rows_and_folders`；T09 步骤 7 |
| 原始流几万行时详情页卡顿 | 代码区按行虚拟化，逐条对照默认只建 16 行 | T06 `CueComparisonTests.Shows_first_16_rows_then_rest`；T08 步骤 2 用 `ItemsRepeater`；T09 步骤 5 打开最大的一批原始流 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Translation/Tracing/TraceRecord.cs`（新建） | 记录的数据结构和枚举 | T01、T02 |
| `source/CineGloss.Core/Translation/Requests/TranslationRequestBuilder.cs` | `BuildUserWithParts`：用户消息和各部分起止位置 | T01 |
| `source/CineGloss.Core/Translation/Validation/GlossFilter.cs` | `FilterDetailed`：保留和丢弃的释义及原因 | T01 |
| `source/CineGloss.Core/Translation/Validation/BatchResponseValidator.cs` | `BatchValidation.Reports`、`ItemCount` | T01 |
| `source/CineGloss.Core/Translation/Tracing/IChatTraceSink.cs`、`TraceRecorder.cs`、`TraceRedaction.cs`（新建） | 传输层接收器、按尝试收集、脱敏 | T02 |
| `source/CineGloss.Core/Translation/Chat/ChatTypes.cs` | `ChatRequest.Trace` | T02 |
| `source/CineGloss.Infrastructure/Translation/HttpChatTransport.cs` | 向接收器报告请求、状态、错误正文、SSE 事件 | T02 |
| `source/CineGloss.Core/Translation/Tracing/IRequestTraceStore.cs`（新建） | 存储接口和索引条目 | T03 |
| `source/CineGloss.Core/Translation/Running/BatchWork.cs`、`BatchRunner.cs`、`IdMarkers.cs`（新建） | 批次上下文、每次尝试的记录、`"id":` 计数公用 | T03 |
| `source/CineGloss.Core/Translation/Queue/TranslationJob.cs`、`TranslationQueue.cs`、`TranslationSnapshots.cs` | 来由、记录 ID、修订 ID、Promote 后清理、删除预览 | T03 |
| `source/CineGloss.Core/SeriesContext/SeriesContextPreparer.cs` | 剧集背景记录 | T03 |
| `source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs` | 请求带季、集 | T03 |
| `source/CineGloss.Infrastructure/Storage/Migrations/0011_request_trace.sql`（新建） | 索引表 | T04 |
| `source/CineGloss.Infrastructure/Storage/SqliteRequestTraceStore.cs`、`TraceJson.cs`（新建） | 写入队列、文件、查询、删除、清理、序列化 | T04 |
| `source/CineGloss.Infrastructure/Storage/AppDataPaths.cs` | `RequestTracesDirectory` | T04 |
| `source/CineGloss.Infrastructure/Storage/SqliteTranslationCacheMaintenance.cs` | 删除这一集时删记录 | T04 |
| `source/CineGloss.App.Windows/AppServices.cs` | 注册存储、传给队列、背景生成、缓存管理 | T04 |
| `source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs`、`BatchRowDetails.cs`（新建） | 三行详情、记录入口、无任务时的缓存行、剧集背景记录 | T05 |
| `source/CineGloss.Presentation/Settings/TranslationSettingsViewModel.cs` | 记录总大小、文件夹 | T05 |
| `source/CineGloss.Presentation/Player/Translation/Trace/*.cs`（新建） | 详情页的全部计算和视图模型 | T06 |
| `source/CineGloss.App.Windows/Controls/TranslationPanel.xaml(.cs)` | 批次行展开区、剧集背景入口、打开事件 | T07 |
| `source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)` | “请求记录”小节 | T07 |
| `source/CineGloss.App.Windows/Controls/IconData.cs` | 新图标 | T07 |
| `source/CineGloss.App.Windows/Themes/Theme.xaml` | 新画刷 | T08 |
| `source/CineGloss.App.Windows/Controls/RequestTraceOverlay.xaml(.cs)`（新建） | 详情浮层 | T08 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | 打开时暂停、关闭时按需恢复 | T08 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)`、`PlayerPage.Gamepad.cs` | 放置浮层、输入最上层、焦点 | T08 |
| `source/tests/Shared/TranslationFakes.cs` | `MemoryRequestTraceStore`；去掉预览 | T03、T05 |
| `source/tests/CineGloss.Infrastructure.Tests/Translation/RealTraceKeyScan.cs`（新建） | 显式测试：扫描真实记录里有没有 Key | T09 |
| `docs/tasks/2026-12-01-translation-trace/acceptance.md`、`record.md`（新建）；`docs/status.md` | 验收、记录、状态 | T01、T09 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 用户消息各部分的位置；逐条校验结果 | 无 | Core `TraceRecord.cs`（部分）、`TranslationRequestBuilder`、`GlossFilter`、`BatchResponseValidator`；测试；record.md、status.md、本计划 |
| T02 | 接收器、收集器、脱敏；传输层报告 | T01 | Core `Tracing/` 三个文件、`TraceRecord.cs`、`ChatTypes.cs`；`HttpChatTransport`；测试 |
| T03 | 翻译和背景生成产出记录；快照带记录 ID | T02 | Core `Running/`、`Queue/`、`SeriesContext/SeriesContextPreparer.cs`、`IRequestTraceStore.cs`；`PlayerTranslations`；测试与 Shared 假存储 |
| T04 | 记录落盘、登记、查询、删除、清理；接入应用 | T03 | Infrastructure `Storage/`；`AppServices`、`App.xaml.cs`；测试 |
| T05 | “翻译”页和设置页的视图模型 | T04 | `TranslationPanelViewModel`、`BatchRowDetails`、`TranslationSettingsViewModel`、`TranslationText`；测试 |
| T06 | 详情页的计算和视图模型 | T04 | Presentation `Player/Translation/Trace/`；测试 |
| T07 | “翻译”页展开区和设置页界面 | T05、T06（`TraceTarget`） | `TranslationPanel`、`SettingsPage`、`IconData` |
| T08 | 详情浮层和播放页接线 | T06、T07 | `RequestTraceOverlay`、`PlayerPage`、`PlayerViewModel`；测试 |
| T09 | 真实运行一轮、文档登记、PR | T01～T08 | `RealTraceKeyScan.cs`；文档；PR |

## T01：用户消息各部分的位置和逐条校验结果

**目标与验收：** `TranslationRequestBuilder` 能同时给出用户消息和剧集背景、对照表、前文、本批、后文在消息里的字符位置；`BatchResponseValidator` 对每个发出的条目给出结论（合格、已修复、不合格及原因、缺失）、模型原样的译文、修复后的译文、行数和保留/丢弃的释义。翻译行为（`Accepted`、`Failed`、发出的消息文本）完全不变。

**依赖与已知事实：** `BuildUser` 用 `Utf8JsonWriter` 写到 `ArrayBufferWriter<byte>`；`GlossFilter.Filter` 依次丢弃“不在这一句里”“单个基础词”“超过 8 项”的释义；`LineBreakRepair.Repair` 返回修复后的译文；`BatchValidation` 是位置记录 `(Parsed, Accepted, Failed, ExtraIds, GlossCapHits)`。

**阅读入口：** `architecture-translation-trace.md` 第 2 节“逐条结果”、第 3 节；`source/CineGloss.Core/Translation/Requests/TranslationRequestBuilder.cs`；`source/CineGloss.Core/Translation/Validation/BatchResponseValidator.cs`、`GlossFilter.cs`、`LineBreakRepair.cs`；测试写法参考 `source/tests/CineGloss.Core.Tests/Translation/GlossFilterTests.cs` 里现有的词典替身。

**Files：**

- Create：`source/CineGloss.Core/Translation/Tracing/TraceRecord.cs`（本任务只放下面 Produces 列出的类型，T02 再补其余）。
- Modify：`TranslationRequestBuilder.cs`、`GlossFilter.cs`、`BatchResponseValidator.cs`。
- Test：`source/tests/CineGloss.Core.Tests/Translation/TranslationRequestBuilderTests.cs`、`GlossFilterTests.cs`、`BatchResponseValidatorTests.cs`（追加）。
- 另建：`docs/tasks/2026-12-01-translation-trace/record.md`（开头写用途和日期两行，正文先写“规格依据”节的四条决定）；`docs/status.md`“进行中任务”改为一行“翻译请求记录与‘请求与回复’页（TRN-22）：[计划](tasks/2026-12-01-translation-trace/plan/plan.md)”，“下一步”删去 TRN-22 那半句。
- 禁止写入：传输层、`BatchRunner`。

**Interfaces：**

- Produces（`CineGloss.Core.Translation.Tracing`）：
  - `public enum TracePartName { SeriesBackground, Glossary, ContextBefore, Items, ContextAfter }`
  - `public sealed record TracePart(TracePartName Name, int Start, int Length, int Count);` —— `Start`、`Length` 是 UTF-16 字符位置，覆盖这一部分的**值**（`series_background` 从左引号到右引号，数组从 `[` 到 `]`）；`Count` 是条数（背景为空串时 0，否则 1）。
  - `public enum CueOutcome { Accepted, Repaired, Invalid, Missing }`
  - `public enum GlossDropReason { NotInCue, BasicWord, OverCap }`
  - `public sealed record TraceGloss(string Term, string Meaning);`
  - `public sealed record TraceDroppedGloss(string Term, string Meaning, GlossDropReason Reason);`
  - `public sealed record TraceCue(int CueIndex, CueOutcome Outcome, CueFailureReason? FailureReason, string? Translation, string? RepairedTranslation, int SourceLines, int? TranslationLines, IReadOnlyList<TraceGloss> Kept, IReadOnlyList<TraceDroppedGloss> Dropped);` —— `Translation` 是模型原样的译文（缺失或不是字符串时为 null）；`RepairedTranslation` 只在修复改变了文本时有值；行数按 `\n` 计（先 `ReplaceLineEndings("\n")`）。
- Produces（`CineGloss.Core.Translation.Requests`）：`public sealed record UserMessage(string Json, IReadOnlyList<TracePart> Parts);`，`public static UserMessage BuildUserWithParts(SeriesGlossary? glossary, IReadOnlyList<Cue> before, IReadOnlyList<TranslationItem> items, IReadOnlyList<Cue> after)`；`BuildUser(...)` 改为返回 `BuildUserWithParts(...).Json`。
- Produces（`CineGloss.Core.Translation.Validation`）：
  - `public sealed record GlossFilterResult(IReadOnlyList<Gloss> Kept, IReadOnlyList<TraceDroppedGloss> Dropped, bool CapHit);`，`GlossFilter.FilterDetailed(string cueText, IReadOnlyList<Gloss> glosses, IReadOnlyList<string> unlisted)`；原 `Filter` 改为调用它并返回 `(Kept, CapHit)`。
  - `BatchValidation` 加 `public IReadOnlyList<TraceCue> Reports { get; init; } = [];` 和 `public int ItemCount { get; init; }`（`items` 数组的元素个数，含多出的和格式不对的）。`Reports` 与传入的 `items` 同序，每个发出的条目一项；解析失败时为空。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（`bd7f25f`，构建 0 警告，41 项定向测试通过）。

### 实施步骤

- [x] **步骤 1：写测试**
  - `TranslationRequestBuilderTests.Parts_cover_each_section`：背景 "A town."、对照表 2 项、前文 2 条、本批 3 条（其中一条带 `unlisted`）、后文 1 条。断言：`Parts` 的 `Name` 依次为五个枚举值；`Count` 为 `[1, 2, 2, 3, 1]`；每个 `json.Substring(p.Start, p.Length)` 能被 `JsonDocument.Parse` 解析，背景为 `String`、其余为 `Array`；相邻两部分不重叠且递增；`BuildUser(...)` 与 `BuildUserWithParts(...).Json` 相等。
  - `TranslationRequestBuilderTests.Parts_use_char_positions_for_non_ascii`：前文含 “你好 “quote” café ♪”，本批一条 "Go."；断言 `items` 那一段解析后第一项 `text` 为 "Go."。
  - `GlossFilterTests.Reports_dropped_reasons`：用现有词典替身让 "sign" 为基础词；句子 "That's my father's call sign."，释义 [call sign, sign, absent]；断言 `Kept` 只有 call sign，`Dropped` 为 `[(sign, BasicWord), (absent, NotInCue)]`。
  - `GlossFilterTests.Reports_over_cap_drops`：同一句给 10 个都合格的释义（用句子里的 10 个不同词），断言 `Kept.Count == 8`、`Dropped` 两项原因都是 `OverCap`、`CapHit` 为真。
  - `BatchResponseValidatorTests.Reports_each_cue`：四条：id 1 正常；id 2 原文两行 "Old Pell says.\nNo one believed him."、译文一行 "老佩尔说了。没人信他。"（`LineBreakRepair` 会在“。”后补换行）；id 3 回复里没有；id 4 原文 "<i>Hi</i>"、译文 "嗨"。断言 `Reports` 结论依次为 `Accepted`、`Repaired`、`Missing`、`Invalid`；第二项 `Translation` 为原样一行、`RepairedTranslation` 含 `\n`、`SourceLines == 2`、`TranslationLines == 1`；第四项 `FailureReason == MarkupMismatch`；`ItemCount == 3`；`Accepted`、`Failed` 与改动前相同（id 1、2 合格；3、4 失败）。
- [x] **步骤 2：实现**
  - `BuildUserWithParts`：每部分写属性名后 `writer.Flush()`，记 `buffer.WrittenCount` 为值的起始字节；写完值再 `Flush()` 记结束字节；最后用 `Encoding.UTF8.GetCharCount(buffer.WrittenSpan[..offset])` 把字节位置换成字符位置。输出的 JSON 文本与改动前逐字节相同。
  - `FilterDetailed`：在现有三处 `continue`/截断的地方分别记 `NotInCue`、`BasicWord`、`OverCap`。
  - 校验器：每个 `expected` 生成一个 `TraceCue`，不改变现有判断顺序；`Kept`/`Dropped` 来自 `FilterDetailed`。
- [x] **步骤 3：运行**（目录 `E:\watch`）

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TranslationRequestBuilderTests|FullyQualifiedName~GlossFilterTests|FullyQualifiedName~BatchResponseValidatorTests|FullyQualifiedName~BatchRunnerTests"
```

预期：构建 0 警告；测试全部通过（`BatchRunnerTests` 证明翻译行为没变）。通过后提交（含本计划、record.md、status.md），填“结果”行。

## T02：接收器、收集器和脱敏，传输层报告

**目标与验收：** `ChatRequest` 可带一个接收器；`HttpChatTransport` 有接收器时依次报告请求（地址、请求头、正文）、响应状态（错误时带三个响应头）、错误正文前缀和每个 SSE 事件的 `data` 原文，没有接收器时行为完全不变。`TraceRecorder` 收集这些内容并计时，交出时已脱敏。

**依赖与已知事实：** 传输层设置的请求头是 `Content-Type`、`Authorization`、`Accept`、`User-Agent`；错误时 `ReadErrorPrefixAsync` 读前 4 KB；SSE 事件由 `SseReader.ReadEventsAsync` 逐个给出（`[DONE]` 不会给出）；`ChatRequest` 是位置记录，测试里大量直接构造。

**阅读入口：** `architecture-translation-trace.md` 第 2 节“请求”“回复”行、第 3 节、第 6 节；`source/CineGloss.Infrastructure/Translation/HttpChatTransport.cs` `StreamAsync`；`source/tests/CineGloss.Infrastructure.Tests/Translation/HttpChatTransportTests.cs` 的 `ReplayHandler`。

**Files：**

- Create：`source/CineGloss.Core/Translation/Tracing/IChatTraceSink.cs`、`TraceRecorder.cs`、`TraceRedaction.cs`。
- Modify：`TraceRecord.cs`（补下面列出的类型）、`source/CineGloss.Core/Translation/Chat/ChatTypes.cs`、`HttpChatTransport.cs`。
- Test：`source/tests/CineGloss.Core.Tests/Translation/TraceRedactionTests.cs`、`TraceRecorderTests.cs`（新建）；`HttpChatTransportTests.cs`（追加）。

**Interfaces：**

- Produces：
  - `public sealed record TraceHeader(string Name, string Value);`
  - `public interface IChatTraceSink { void RequestSent(string method, string url, IReadOnlyList<TraceHeader> headers, string body); void ResponseStarted(int statusCode, IReadOnlyList<TraceHeader> headers); void ErrorBody(string prefix); void StreamEvent(string data); }`
  - `ChatRequest` 加 `public IChatTraceSink? Trace { get; init; }`（不改位置参数）。
  - `public sealed record TraceHttpRequest(string Method, string Url, IReadOnlyList<TraceHeader> Headers, string Body);`
  - `public sealed record TraceEvent(long Ms, string Data);`
  - `public sealed record TraceHttpResponse(int? Status, IReadOnlyList<TraceHeader> ErrorHeaders, string? ErrorBodyPrefix, IReadOnlyList<TraceEvent> Events, long? FirstDataMs, string Content, string? FinishReason, ChatUsage? Usage, long TotalMs);`
  - `public static class TraceRedaction { public static string Url(string url); public static IReadOnlyList<TraceHeader> Headers(IEnumerable<TraceHeader> headers); }`
  - `public sealed class TraceRecorder(DateTimeOffset sentUtc) : IChatTraceSink`：`public DateTimeOffset SentUtc { get; }`；`public TraceHttpRequest? Request { get; }`；`public TraceHttpResponse BuildResponse(string content, ChatStreamUpdate.Completed? completed);`；构造时启动 `Stopwatch`，各事件的毫秒数是离构造时刻的毫秒；所有成员内部加锁（剧集背景超时时另一线程会读它）；不抛异常。
- Consumes：T01 的 `TraceRecord.cs`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（`412447a`，构建 0 警告，4 项 Core + 40 项 Infrastructure 测试通过）。

### 实施步骤

- [x] **步骤 1：写测试**
  - `TraceRedactionTests.Masks_secret_query_values`：`Url("https://user:pw@api.x.com/v1/chat/completions?api_key=abc&Token=t&model=m")` 等于 `"https://api.x.com/v1/chat/completions?api_key=••••&Token=••••&model=m"`；没有查询串的地址原样返回。
  - `TraceRedactionTests.Keeps_only_allowed_headers`：输入 Authorization、Content-Type、X-Api-Key、User-Agent、Accept，输出按输入顺序为 Content-Type、User-Agent、Accept。
  - `TraceRecorderTests.Records_events_with_first_data_time`：`RequestSent`（含 Authorization 头和 `?key=s` 地址）→ `ResponseStarted(200, [])` → 三个 `StreamEvent`；`BuildResponse("{}", completed: stop 带用量)`。断言 `Request.Headers` 没有 Authorization、`Request.Url` 含 `key=••••`；`Events.Count == 3` 且 `Ms` 不递减；`FirstDataMs == Events[0].Ms`；`Status == 200`；`FinishReason == "stop"`；`Usage` 与传入相同。
  - `TraceRecorderTests.Error_keeps_status_headers_and_prefix`：`ResponseStarted(429, [Retry-After: 3])`、`ErrorBody("{\"error\":1}")`、`BuildResponse("", null)`：`Status == 429`、`ErrorHeaders` 一项、`ErrorBodyPrefix` 原样、`Events` 空、`FirstDataMs` 为 null、`FinishReason` 为 null。
  - `HttpChatTransportTests.Trace_sink_gets_request_and_events_without_key`：`MemorySecretStore` 里的 Key 为 `"sk-test-SECRET-123"`；替身返回两段内容、一个带 `finish_reason` 的事件和一个用量事件，再 `[DONE]`；请求带 `TraceRecorder`。断言 `Request.Url` 以 `/chat/completions` 结尾、请求头名集合为 {Content-Type, Accept, User-Agent}、`Body` 含 `"model"`；`Events.Count == 4`；`JsonSerializer.Serialize(recorder.Request) + JsonSerializer.Serialize(recorder.BuildResponse(...))` 不含 `"SECRET"`；流的结果（`ChatStreamUpdate` 序列）与不带接收器时相同。
  - `HttpChatTransportTests.Trace_sink_gets_error_status_and_prefix`：替身返回 429、`Retry-After: 3`、正文 `{"error":{"message":"slow down"}}`；断言抛出的异常不变，`ResponseStarted` 收到 429 且请求头含 Retry-After，错误前缀含 `slow down`。
- [x] **步骤 2：实现**：传输层在 `SendAsync` 之前调 `RequestSent`（正文是 `payload` 的 UTF-8 文本，请求头只传 Content-Type、Accept、User-Agent 三个，不把 Authorization 交出去）；拿到响应后调 `ResponseStarted`（非成功时带 `Content-Type`、`Retry-After`、`retry-after-ms` 中存在的几个，成功时传空列表）；非成功读到前缀后调 `ErrorBody`；每个 SSE 事件在 `ParseEvent` 之前调 `StreamEvent`。`TraceRecorder.RequestSent` 自己再用 `TraceRedaction` 过一遍（双重保险）。`BuildResponse` 的 `FinishReason` 取 `completed?.RawFinishReason`，`Usage` 取 `completed?.Usage`，`TotalMs` 取此刻毫秒。
- [x] **步骤 3：运行**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TraceRedactionTests|FullyQualifiedName~TraceRecorderTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~HttpChatTransportTests"
```

预期：0 警告，全部通过。提交，填“结果”行。

## T03：翻译和剧集背景生成产出记录

**目标与验收：** 每一批的每一次尝试结束时（成功、校验转修补、整批重试、截断拆分、失败、取消）组装一份 `TraceRecord` 交给 `IRequestTraceStore`；登记后 `BatchSnapshot.TraceIds` 按尝试顺序列出记录 ID 并发出批次变化事件。剧集背景生成一次产出一份记录。`JobSnapshot.RevisionId` 给出这次任务的修订。`Promote` 之后请存储清理旧修订的记录。去掉译文预览。翻译结果、重试和拆分行为不变。

**依赖与已知事实：** `BatchRunner.RunAsync` 有多处 `return`/`continue`/异常出口；`TranslationJob` 规划时知道 `positionCue`、`BatchPlanner.PriorityOrder`；拆分时新建两个 `MutableRow`；`PrepareRetry(singleLabel)` 重置失败行；`store.Promote` 在 `InitializeFirstRunAsync` 和 `ExecuteWaitingBatchesAsync` 各调用一次。`SeriesContextPreparer` 的生成可能被 60 秒时限放弃（`ObserveCancelledWorkAsync`）。`MediaIdentification` 有 `Season`、`Episode`。

**阅读入口：** `architecture-translation-trace.md` 第 1～3 节、第 5 节、第 7 节第 2、3 条；`BatchRunner.cs`；`TranslationJob.cs` 全文；`SeriesContextPreparer.cs`；`source/tests/Shared/TranslationFakes.cs`（`FakeChatTransport`、`RecordingBatchObserver`）；`BatchRunnerTests.cs`、`TranslationQueueTests.cs`、`SeriesContextPreparerTests.cs` 现有写法。

**Files：**

- Create：`source/CineGloss.Core/Translation/Tracing/IRequestTraceStore.cs`；`source/CineGloss.Core/Translation/Running/IdMarkers.cs`。
- Modify：`TraceRecord.cs`（补类型）、`BatchWork.cs`、`BatchRunner.cs`、`TranslationJob.cs`、`TranslationQueue.cs`、`TranslationSnapshots.cs`、`SeriesContextPreparer.cs`、`source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs`、`TranslationPanelViewModel.cs`（只删 `Preview` 的使用，保证编译）。
- Test：`source/tests/Shared/TranslationFakes.cs`（加 `MemoryRequestTraceStore`，`RecordingBatchObserver` 去掉预览、加 `TraceIds`）；`BatchRunnerTests.cs`、`TranslationQueueTests.cs`、`SeriesContextPreparerTests.cs`（追加）。

**Interfaces：**

- Produces（`Tracing`）：
  - `public enum TraceKind { Batch, Series }`
  - `public enum BatchOrigin { FirstFromPosition, Forward, Backfill, SplitFrom, UserRetry, RetryFailed }`
  - `public enum TraceOutcome { Succeeded, RepairNext, RetryNext, Split, Failed, Cancelled }`
  - `public enum NotSentReason { NoLetters, AlreadyAccepted }`
  - `public sealed record TraceVideo(string MediaId, string Title, int? Season, int? Episode);`
  - `public sealed record TraceConfig(ChatProvider Provider, string Host, string Model, string? ReasoningEffort, int PromptVersion, int OutputFormatVersion, int GlossRuleVersion);`（`Host` 取 `Profile.BaseUrl.Host`，`ReasoningEffort` 是实际发送的值，没发送为 null）
  - `public sealed record TraceEstimate(int EstimatedInput, int EstimatedOutput, int MaxTokens, int CueCount, double OutputPerCue, bool OutputPerCueIsInitial, int ReasoningReserve, int MaxOutputLimit, bool CappedByLimit);`
  - `public sealed record TraceNotSent(int CueIndex, string Text, NotSentReason Reason);`
  - `public sealed record TraceComposition(int SystemChars, int UserChars, IReadOnlyList<TracePart> Parts, IReadOnlyList<TraceNotSent> NotSent);`
  - `public sealed record TraceResult(TraceOutcome Outcome, BatchFailureKind? FailureKind, ChatErrorKind? TransportError, bool? Parsed, int? ItemCount, int ExtraIds, IReadOnlyList<TraceCue> Cues);`
  - `public sealed record TraceSearch(string Query, int Results, long Ms, bool Failed);`
  - `public sealed record TraceSeries(string SeriesKey, string Title, int? GlossaryRevision, bool UsedTmdb, IReadOnlyList<TraceSearch> Searches, string? Background, IReadOnlyList<GlossaryEntry>? Glossary, string? ParseError);`
  - `public sealed record TraceRecord`，全部为 `required ... { get; init; }` 属性：`int FormatVersion`（=1）、`TraceKind Kind`、`TraceVideo? Video`、`long? RevisionId`、`string? BatchKey`、`string? BatchLabel`、`int? FirstCue`、`int? LastCue`（这一批 `TranslationRow` 的范围）、`BatchOrigin? Origin`、`string? SplitFrom`、`int Attempt`、`bool IsRepair`、`DateTimeOffset SentUtc`、`TraceConfig Config`、`TraceEstimate? Estimate`、`TraceComposition? Composition`、`TraceHttpRequest? Request`、`TraceHttpResponse? Response`、`TraceResult Result`、`TraceSeries? Series`。
  - `public sealed record BatchTraceContext(TraceVideo Video, long RevisionId, string BatchKey, BatchOrigin Origin, string? SplitFrom);`
  - `public sealed record TraceBatchGroup(string BatchLabel, int FirstCue, int LastCue, IReadOnlyList<long> AttemptIds);`
  - `public interface IRequestTraceStore`：
    - `void Save(TraceRecord record, Action<long>? onSaved = null);` —— 交给后台写入，立即返回，不抛异常；登记成功后在写入线程上调用 `onSaved(id)`。
    - `IReadOnlyList<TraceBatchGroup> RecordedBatches(long revisionId, int firstCue, int lastCue);` —— 规格依据第 2 条，按 `FirstCue`、再按最小 ID 排序；`AttemptIds` 按尝试次数、ID 排序。
    - `long? LatestSeries(string seriesKey);`
    - `Task<TraceRecord?> ReadAsync(long id, CancellationToken ct);` —— 没有登记或文件读不到时返回 null。
    - `string? FilePath(long id);`
    - `void PruneAfterPromote(long revisionId);`
    - `long TotalBytes();`
    - `string RootDirectory { get; }`
- Produces（其他）：
  - `BatchWork` 加 `public BatchTraceContext? Trace { get; init; }`。
  - `BatchRunner` 构造函数末尾加 `IRequestTraceStore? traces = null, IClock? clock = null`；两者都有且 `work.Trace` 不为 null 时才记录。
  - `IBatchObserver.Received(int itemCount)`（删掉 `previewLine`）；新增 `void TraceSaved(long traceId);`。
  - `BatchSnapshot` 删除 `Preview` 位置参数，加 `public IReadOnlyList<long> TraceIds { get; init; } = [];`；`JobSnapshot` 加 `public long? RevisionId { get; init; }`。
  - `TranslationJobRequest` 加 `public int? Season { get; init; }`、`public int? Episode { get; init; }`（`PlayerTranslations` 从 `MediaItem.Identification` 填）。
  - `TranslationQueue` 构造函数末尾加 `IRequestTraceStore? traces = null`，传给每个 `TranslationJob`；`SeriesContextPreparer` 构造函数末尾加 `IRequestTraceStore? traces = null`。
  - `public static class IdMarkers { public static int CountNew(StringBuilder text, int previousLength); }`（从 `BatchRunner.CountNewIdMarkers` 原样移出，`BatchRunner` 改为调用它；T06 的柱状图复用）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（`d4d6f53`，构建 0 警告，Core 362 项 + Presentation 定向 27 项测试通过）。

### 实施步骤

- [x] **步骤 1：Shared 假存储**：`MemoryRequestTraceStore : IRequestTraceStore`：`Saved`（`List<(long Id, TraceRecord Record)>`），ID 从 1 递增，`Save` 里同步调用 `onSaved`；`Pruned`（`List<long>`）；`Groups`（测试可设的 `List<(long RevisionId, TraceBatchGroup Group)>`，`RecordedBatches` 按范围过滤返回）；`SeriesLatest`（`Dictionary<string,long>`）；`RecordedBatchesCalls`（调用次数）；`ReadAsync` 从 `Saved` 返回（ID 在 `Missing` 集合里时返回 null）；`TotalBytes` 返回可设的值；`RootDirectory` 返回 `"memory"`。
- [x] **步骤 2：写测试**（`BatchRunnerTests` 统一给 `work` 加 `Trace = new BatchTraceContext(new("m1","Show",5,4), 7, "k1", BatchOrigin.Forward, null)`，构造 runner 时传假存储和一个返回固定时间的 `IClock`，写法参照 `TranslationQueueTests.FixedClock`）
  - `Trace_success_records_one_attempt`：3 条全部合格。断言存储一份：`Kind == Batch`、`Attempt == 1`、`IsRepair == false`、`Result.Outcome == Succeeded`、`Result.Cues.Count == 3`、`Composition.Parts.Count == 5`、`Estimate.MaxTokens` 等于传输层收到的 `MaxTokens`、`BatchKey == "k1"`、`RevisionId == 7`；`observer.TraceIds` 为 `[1]`。
  - `Trace_repair_records_two_attempts`：第一次回复缺 1 条。断言两份：第一份 `RepairNext`、`IsRepair == false`；第二份 `Succeeded`、`IsRepair == true`、`Composition.NotSent` 含另外两条且原因为 `AlreadyAccepted`；两份 `FirstCue`/`LastCue` 都等于这一批的范围。
  - `Trace_truncation_records_split`：4 条，`finish_reason=length`，结论 `Split`。
  - `Trace_transport_failure_records_failed`：`EnqueueError(Unauthorized, 401)`，结论 `Failed`、`TransportError == Unauthorized`。
  - `Trace_retryable_failure_records_retry_next`：先 `EnqueueError(ServerError, 500)` 再成功：两份，`RetryNext`、`Succeeded`，`Attempt` 为 1、2。
  - `Trace_cancel_records_cancelled`：`EnqueueHang` 后取消：仍抛 `OperationCanceledException`；存一份 `Cancelled`。
  - `No_trace_without_context`：`Trace` 为 null 时存储为空。
  - `NotSent_lists_passthrough_cues`：这一批 `TranslationRow.CueIds` 含一条 "♪ ♪"（不在 `Items` 里），断言 `NotSent` 有它、原因 `NoLetters`。
  - `TranslationQueueTests.Batch_snapshot_lists_trace_ids`：用假存储跑完一集两批：每个 `Batch` 行 `TraceIds` 非空；`JobSnapshot.RevisionId` 等于 `MemoryTranslationStore` 建的修订 ID；`Pruned` 恰好含这次 Promote 的修订 ID 一次。
  - `TranslationQueueTests.Origins_follow_plan_order`：起始位置在中间（`StartCueIndex` 落在第二批），三批：断言记录里第二批 `FirstFromPosition`、第三批 `Forward`、第一批 `Backfill`。
  - `TranslationQueueTests.Retry_marks_origin_and_clears_trace_ids`：一批失败后 `RetryBatch(label)`：重跑前该行 `TraceIds` 为空；新记录 `Origin == UserRetry`；`RetryFailed` 路径（`PrepareRetry(null)`）为 `RetryFailed`。
  - `TranslationQueueTests.Split_rows_record_origin`：截断拆分后两小批的记录 `Origin == SplitFrom`、`SplitFrom` 为原批编号。
  - `SeriesContextPreparerTests.Saves_series_trace_with_searches`：开启搜索、两条查询各返回结果：一份 `Kind == Series` 记录，`Series.Searches.Count` 等于查询数、`GlossaryRevision` 等于保存的修订号、`Result.Outcome == Succeeded`、`Series.Glossary.Count` 等于解析出的条数、`Video` 为 null。
  - `SeriesContextPreparerTests.Series_trace_on_parse_failure`：回复 "not json"：`Failed`、`ParseError` 非空、`GlossaryRevision` 为 null。
  - `SeriesContextPreparerTests.Reused_context_saves_no_trace`：已有可用背景时不存记录。
- [x] **步骤 3：实现 `BatchRunner`**
  - 每次尝试开始：`recorder = new TraceRecorder(clock.UtcNow)`；`request = request with { Trace = recorder }`；用户消息改用 `BuildUserWithParts`；`NotSent` = `work.Row.CueIds` 中不在 `pending` 里的条目，`TranslationItems.IsPassthrough(text)` 为真记 `NoLetters`，否则 `AlreadyAccepted`；`Estimate.CappedByLimit` = 不设上限时算出的值大于 `MaxOutputTokens`；`OutputPerCueIsInitial` = `work.Limits.OutputPerCue == TokenEstimator.InitialOutputPerCue`。
  - 每个出口在返回、`continue` 或重新抛出前保存一次，结论按下表；`Result.Cues` 取 `validation.Reports`（没走到校验时为空）；`Response` 用 `recorder.BuildResponse(content, completed)`；`Video`、`RevisionId`、`BatchKey`、`Origin`、`SplitFrom` 取自 `work.Trace`，`BatchLabel`、`FirstCue`、`LastCue` 取自 `work.Row`。

    | 出口 | `Outcome` | `FailureKind` |
    | --- | --- | --- |
    | 校验全部合格 | `Succeeded` | null |
    | 校验有失败且还能重试 | `RepairNext` | `Validation` |
    | 传输错误可重试、`InsufficientResource`/`Aborted`、空回复、解析失败，且还能重试 | `RetryNext` | 对应类型 |
    | `finish_reason=length` 且多于 1 条 | `Split` | `Truncated` |
    | 其余失败出口（配置错误、Retry-After 过长、重试用尽、单条截断、内容过滤、工具调用、未知结束） | `Failed` | 对应类型 |
    | `OperationCanceledException` | `Cancelled` | null |

  - 保存用 `traces.Save(record, id => observer.TraceSaved(id))`，整个组装和保存包在 `try/catch`，异常只写 `translation.trace` 日志。
- [x] **步骤 4：实现 `TranslationJob` 与队列**
  - `MutableRow` 加 `Origin`、`SplitFrom`、`BatchKey`（每次 `RunSingleBatchAsync` 开始时新生成 `Guid.NewGuid().ToString("N")`）、`List<long> TraceIds`。
  - 规划后：`PriorityOrder(批次行, positionCue)` 的第一行为 `FirstFromPosition`；其余 `FirstCue >= positionCue` 为 `Forward`，否则 `Backfill`。拆出的两行为 `SplitFrom`，`SplitFrom` = 被拆行的 `Label`。`PrepareRetry` 把重置的行设为 `UserRetry`（`singleLabel` 非 null）或 `RetryFailed`，并清空 `TraceIds`。
  - `RunSingleBatchAsync` 构造 `BatchWork` 时填 `Trace`（`TraceVideo` 用 `request.MediaId`、`request.Title`、`request.Season`、`request.Episode`）；runner 构造时传 `traces` 和 `clock`。
  - `RowObserver.TraceSaved`：加锁追加 ID、重建快照、`notify(Batch)`。
  - 两处 `store.Promote(id)` 之后调用 `traces?.PruneAfterPromote(id)`。
  - 快照带 `TraceIds`、`RevisionId = activeRevisionId`（Ready 直接完成的路径用那个 ready 修订的 ID）。
  - 删除预览：`MutableRow.Preview`、`Received` 的预览参数、`BatchRunner` 里 `previewSent` 那段。
- [x] **步骤 5：实现 `SeriesContextPreparer`**：只在真正生成时（不走 `LatestReady` 复用）记录一份。`TraceRecorder` 放进 `PreparationProgress`，生成请求带 `Trace = recorder`；每次搜索记 `TraceSearch`（查询、条数、耗时毫秒、是否失败）；在 `PrepareWithUsageAsync` 的 `finally` 里组装并保存：成功 `Succeeded`（`GlossaryRevision` = 保存记录的 `Revision`，`Background`、`Glossary` 为解析结果）；传输错误、结束原因不是 stop、解析失败为 `Failed`（解析失败时 `ParseError` 写 `JsonException.Message` 或“缺少 background 或 glossary 字段”）；超过时限或用户取消为 `Cancelled`。`Config` 用传入的 `profile`；`Estimate`、`Composition` 为 null；`UsedTmdb = request.Facts is not null`。
- [x] **步骤 6：运行**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~PlayerTranslations"
```

预期：0 警告；Core 全部测试通过（改动面广，跑整个 Core 项目）；Presentation 定向测试通过（`DetailText` 那条测试此时仍应通过，T05 才改写）。提交，填“结果”行。

## T04：记录落盘、登记、查询和删除

**目标与验收：** `SqliteRequestTraceStore` 按规格第 4 节写 gzip 文件并登记；按第 5 节和“规格依据”第 2 条查询；按第 7 节删除和清理；应用启动时接入，关闭时最多等 2 秒；删除这一集的译文时记录一并删除。

**依赖与已知事实：** 迁移按 `Storage/Migrations/NNNN_name.sql` 嵌入资源，版本必须连续（现有到 0010）；连接打开时 `PRAGMA foreign_keys=ON`；`SqliteTranslationCacheMaintenance.Delete` 在一个事务里删修订（`cue_result` 级联）和 `series_context`；`AppDataPaths.EnsureCreated` 建 `Cache\posters`、`Cache\frames`；`App.xaml.cs` 在主窗口 `Closed` 里 `Services.Dispose()`。

**阅读入口：** `architecture-translation-trace.md` 第 4、5、7 节；`SqliteTranslationStore.cs` `Promote`；`SqliteTranslationCacheMaintenance.cs` `Delete`；`AppServices.cs`；测试写法参考 `SqliteTranslationStoreTests.cs`、`SqliteTranslationCacheMaintenanceTests.cs`。

**Files：**

- Create：`source/CineGloss.Infrastructure/Storage/Migrations/0011_request_trace.sql`、`SqliteRequestTraceStore.cs`、`TraceJson.cs`。
- Modify：`AppDataPaths.cs`、`SqliteTranslationCacheMaintenance.cs`、`source/CineGloss.App.Windows/AppServices.cs`。
- Test：`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteRequestTraceStoreTests.cs`（新建）、`SqliteTranslationCacheMaintenanceTests.cs`、`AppDataPathsTests.cs`（追加）。

**Interfaces：**

- Consumes：T03 的 `IRequestTraceStore`、`TraceRecord` 全部类型；T02 的 `TraceRecorder`（测试用）。
- Produces：
  - 表（`0011_request_trace.sql`）：

    ```sql
    CREATE TABLE request_trace (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      kind TEXT NOT NULL CHECK (kind IN ('batch','series')),
      revision_id INTEGER REFERENCES translation_revision(id) ON DELETE CASCADE,
      series_key TEXT,
      batch_key TEXT,
      batch_label TEXT,
      first_cue INTEGER,
      last_cue INTEGER,
      attempt INTEGER NOT NULL,
      is_repair INTEGER NOT NULL,
      outcome TEXT NOT NULL,
      bytes INTEGER NOT NULL,
      created_utc INTEGER NOT NULL
    );
    CREATE INDEX ix_request_trace_revision ON request_trace(revision_id, first_cue);
    CREATE INDEX ix_request_trace_series ON request_trace(series_key, id) WHERE kind = 'series';
    ```

    `outcome` 存 `TraceOutcome` 的蛇形小写（`succeeded`、`repair_next`…）；`created_utc` 为 Unix 毫秒。
  - `AppDataPaths.RequestTracesDirectory => Path.Combine(Root, "Cache", "request-traces")`，`EnsureCreated` 一并创建。
  - `internal static class TraceJson`：`JsonSerializerOptions`：`PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower`，枚举用 `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)`，`Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping`，不缩进。
  - `public sealed class SqliteRequestTraceStore(SqliteDatabase database, string rootDirectory, IAppLog log) : IRequestTraceStore, IDisposable`，另有：
    - `public bool Flush(TimeSpan timeout)` —— 等写入队列清空；
    - `public void DeleteRevisionFolders(IEnumerable<long> revisionIds)`、`public void DeleteSeriesFolder(string seriesKey)` —— 同步删除文件夹，失败只写日志；
    - `Dispose()` —— 停止接收、最多等 2 秒写完，剩下的丢弃。
  - 文件路径：批次 `batches\<revision_id>\<id>.json.gz`；剧集背景 `series\<SHA-256(series_key) 小写十六进制前 16 位>\<id>.json.gz`。
  - `SqliteTranslationCacheMaintenance(SqliteDatabase database, SqliteRequestTraceStore? traces = null)`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。若 `SqliteMigratorTests` 或其他测试写死了版本号 10：不改断言的含义，只把写死的数改为从嵌入资源数出的总数，并在 PR 里列出。

**结果：** 已完成（`1d94a22`，构建 0 警告，96 项 Storage 测试通过；`SqliteMigratorTests` 改为从嵌入资源计数）。

### 实施步骤

- [x] **步骤 1：写测试**（每个测试用 `TestPaths.NewTempDirectory()` 下的数据库和记录目录；需要修订时用 `SqliteTranslationStore.CreateBuilding` 建）
  - `Save_writes_gzip_and_registers`：存一份批次记录后 `Flush(5s)`：`batches\<rev>\1.json.gz` 存在；`ReadAsync(1)` 读回的 `Attempt`、`Result.Outcome`、`Response.Events.Count`、`Composition.Parts[0].Name` 与存入相同；`TotalBytes()` 等于文件长度。
  - `Saved_record_has_no_api_key`：用 `HttpChatTransport`（`ReplayHandler` 返回一段 SSE）+ `TraceRecorder` 发一次请求，Key 为 `"sk-test-SECRET-123"`，地址 `https://api.example.com/v1?api_key=sk-test-SECRET-123`；组装记录存入后解压文件全文，断言不含 `SECRET`。
  - `RecordedBatches_groups_attempts_within_range`：修订 R：批次键 A（第 281–320 条，尝试 1 `RepairNext`、尝试 2 `Succeeded`）；B（321–360，只有 `Failed`）；C（361–400，`Succeeded`）。`RecordedBatches(R, 281, 400)` 返回 A（`AttemptIds` 两个，按尝试顺序）和 C；`RecordedBatches(R, 281, 320)` 只返回 A；别的修订不返回。
  - `Series_save_keeps_latest_only`：同一 `series_key` 存两次：只剩第二份的行和文件；`LatestSeries` 返回第二份 ID。
  - `PruneAfterPromote_removes_other_revisions`：同一 `source_hash` 下 R1（ready→被 R3 取代后 superseded）、R2（另一指纹的 building）、R3（新 promote），各有一份记录；`PruneAfterPromote(R3)` 后 `Flush`：R1 的行和文件夹没了，R2、R3 保留。
  - `Cleanup_removes_orphans`：先建库并登记一份 → 手工放一个未登记的 `batches\<rev>\999.json.gz`、一个 `x.tmp`、一个不存在的修订文件夹 `batches\424242\`，并删掉已登记那份的文件；新建一个存储实例（启动清理）后 `Flush`：三处多余文件和文件夹都被删、缺文件的那一行被删。
  - `Fk_failure_discards_file`：`RevisionId` 指向不存在的修订：`Flush` 后没有行，也没有文件（含临时文件）。
  - `Save_does_not_block_or_throw_when_directory_is_unwritable`：`rootDirectory` 指向一个已存在的**文件**路径；`Save` 立即返回不抛异常、`onSaved` 不被调用；日志里有 `translation.trace`。
  - `Dispose_waits_at_most_two_seconds`：连续 `Save` 200 份后立即 `Dispose`，用 `Stopwatch` 断言耗时 < 2.5 秒。
  - `SqliteTranslationCacheMaintenanceTests.Delete_removes_trace_rows_and_folders`：这一集两个修订各有记录、剧集背景有一份记录且对照表会被删除（`deleteUnusedGlossaries: true`）：删除后 `request_trace` 里这些行都没了，`batches\<rev>\` 两个文件夹和 `series\<hash>\` 都不存在。
  - `AppDataPathsTests`：`RequestTracesDirectory` 在 `Root\Cache\request-traces`，`EnsureCreated` 后存在。
- [x] **步骤 2：实现存储**
  - 写入队列：一个 `Channel`（无界）加一个长期运行的后台任务，按顺序处理“保存”“Promote 清理”“启动清理”三种工作；构造时先放入“启动清理”。
  - 保存：序列化 → `GZipStream(CompressionLevel.Optimal)` 写到目标文件夹里的 `<guid>.tmp` → 一个事务里 `INSERT` 拿到 ID → `File.Move(tmp, "<id>.json.gz")` → 提交；任何一步失败回滚并删临时文件，写日志，不调用 `onSaved`。剧集背景记录提交后删掉同一 `series_key` 更早的行和文件。
  - `RecordedBatches` 的 SQL：`kind='batch' AND revision_id=$r AND first_cue>=$f AND last_cue<=$l`，按 `batch_key` 分组，保留组内存在 `outcome='succeeded'` 的组。
  - `PruneAfterPromote`：放进写入队列；查 `revision_id` 的 `source_hash`，删同一 `source_hash` 下状态为 `ready` 或 `superseded`、ID 不等于它的修订的记录行，提交后删这些修订的文件夹。
  - 启动清理：删 `*.tmp`；删文件名不是已登记 ID 的 `*.json.gz`；删修订已不存在的 `batches\<id>\` 文件夹；删文件不存在的行。
  - `ReadAsync`：在线程池上解压、反序列化；文件不存在或损坏返回 null 并写日志。
- [x] **步骤 3：缓存管理**：`Delete` 在事务里先查出要删的修订 ID 和要删的对照表键，删对照表时一并 `DELETE FROM request_trace WHERE kind='series' AND series_key=$key`；提交后调 `traces?.DeleteRevisionFolders(ids)`、`DeleteSeriesFolder(key)`。
- [x] **步骤 4：接入应用**：`AppServices` 注册 `SqliteRequestTraceStore`（单例，`paths.RequestTracesDirectory`）和 `IRequestTraceStore` 指向它；`SqliteTranslationCacheMaintenance` 改为工厂注册并传入存储；`TranslationQueue`、`SeriesContextPreparer` 传入 `IRequestTraceStore`（`SeriesContextPreparer` 改为工厂注册，显式传参）。关闭：`ServiceProvider.Dispose` 会调用存储的 `Dispose`（最多 2 秒），不另加代码；在 `App.xaml.cs` 的 `Closed` 处理里确认 `Services.Dispose()` 仍在最后。
- [x] **步骤 5：运行**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~Storage"
```

预期：0 警告，`Storage` 下全部测试通过（含迁移相关测试）。提交，填“结果”行。

## T05：“翻译”页和设置页的视图模型

**目标与验收：** 批次行展开数据变为三行“标签 + 值”和记录入口；缓存行（含“规格依据”第 1 条的无任务情形）按范围列出找到的批次；剧集背景给出最近一次记录；设置页视图模型给出记录总大小和文件夹。

**依赖与已知事实：** `BatchRowItem` 现有 `DetailText`、`Preview`；`TranslationPanelViewModel.Refresh` 很频繁（每次批次变化）；`translations.Display` 有 `Revision` 和 `Results`；`translations.Track.Cues` 是字幕条目顺序。

**阅读入口：** `product-design-player-translation.md` UX-TRN-07、UX-TRN-09；`architecture-translation-trace.md` 第 5 节、第 7 节最后一条；`TranslationPanelViewModel.cs` `Refresh`、`BuildRows`；`TranslationSettingsViewModel.cs`；`TranslationPanelViewModelTests.cs` 的构造写法。

**Files：**

- Create：`source/CineGloss.Presentation/Player/Translation/BatchRowDetails.cs`。
- Modify：`TranslationPanelViewModel.cs`、`TranslationSettingsViewModel.cs`、`source/CineGloss.Presentation/Text/TranslationText.cs`、`AppServices.cs`（给 `TranslationSettingsViewModel` 传存储）、`PlayerPage.xaml.cs`（构造 `TranslationPanelViewModel` 时传存储，只这一行）。
- Test：`TranslationPanelViewModelTests.cs`（改写 1 条、追加）、`TranslationSettingsViewModelTests.cs`（追加）。

**Interfaces：**

- Consumes：T03 `IRequestTraceStore`、`BatchSnapshot.TraceIds`、`JobSnapshot.RevisionId`；Shared `MemoryRequestTraceStore`。
- Produces：
  - `public sealed record BatchDetail(string Label, string Value);`
  - `public sealed record TraceLink(string Text, IReadOnlyList<long> AttemptIds);`
  - `BatchRowItem`：删除 `DetailText`、`Preview` 位置参数；加 `public IReadOnlyList<BatchDetail> Details { get; init; } = [];`、`public IReadOnlyList<TraceLink> TraceLinks { get; init; } = [];`。
  - `TranslationPanelViewModel` 构造函数末尾加 `IRequestTraceStore? traces = null`；加 `[ObservableProperty] public partial long? ContextTraceId { get; private set; }` 和 `public void RefreshContextTrace()`。
  - `public static class BatchRowDetails { public static IReadOnlyList<BatchDetail> For(BatchSnapshot row); }`
  - `TranslationText.TraceSize(long bytes)`、`TranslationText.Origin(BatchOrigin origin, string? splitFrom)`（T06 也用）。
  - `TranslationSettingsViewModel` 构造函数加 `IRequestTraceStore traces`；`public string TraceSizeText { get; }`（每次读取时现算）、`public string TraceDirectory => traces.RootDirectory`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（`c725c84`，构建 0 警告，37 项 Presentation 定向测试通过；改写了 `Reasoning_not_provided_text` 断言 `Details`）。

### 实施步骤

- [x] **步骤 1：写测试**
  - 改写第 440 行附近那条：断言 `Assert.Single(vm.Rows).Details` 的第二项 `Label == "tokens"`、`Value` 以“输入 ”开头（原断言的“思考 未提供”随规格去掉，PR 里写明）。
  - `BatchRowDetailsTests.Three_rows`（新建在 `Player/` 下）：两次尝试（第 2 次是修补），用量输入 3,912（命中 2,880）+ 2,504（命中 2,048），输出 1,640 + 38，耗时 8.38 + 1.90 秒：`[("耗时","10.3 秒（重试过，含 2 次尝试）"), ("tokens","输入 6,416（缓存命中 77%）· 输出 1,678"), ("尝试次数","2 次，其中修补 1 次")]`。只有一次、无缓存命中数时：`("耗时","8.4 秒")`、`("tokens","输入 3,912 · 输出 1,640")`、`("尝试次数","1 次")`。没有用量的批次：tokens 行为“服务没有返回用量”。等待中和缓存行返回空列表。
  - `TranslationPanelViewModelTests.Run_row_links_its_traces`：快照行 `TraceIds [5, 6]` → `TraceLinks` 一项，文字“查看请求与回复”，`AttemptIds [5, 6]`；`TraceIds` 为空时没有链接。
  - `TranslationPanelViewModelTests.Cached_row_lists_recorded_batches`：快照里一个缓存行第 1–80 条，`JobSnapshot.RevisionId = 7`，假存储 `Groups` 有修订 7 的两组（label "1" 第 1–40 条 ids [1,2]；"2" 第 41–80 条 ids [3]）→ 该行 `TraceLinks` 文字依次为“#1 第 1–40 条 · 查看请求与回复”“#2 第 41–80 条 · 查看请求与回复”；连续两次 `Refresh` 只查一次存储（假存储计数）。
  - `TranslationPanelViewModelTests.Ready_episode_without_job_shows_cached_row`：没有任务、显示修订为 ready 且 120 条全有译文 → `Rows` 一行，`StateText` 为“缓存”、`RangeText` 为“第 1–120 条”；该修订没有记录时 `TraceLinks` 为空；从没翻译过时 `Rows` 为空。
  - `TranslationPanelViewModelTests.Context_trace_id_follows_latest_series_record`：快照 `ContextRecord.SeriesKey = "s1"`、假存储 `SeriesLatest["s1"] = 9` → `RefreshContextTrace()` 后 `ContextTraceId == 9`。
  - `TranslationSettingsViewModelTests.Trace_size_text`：0 →“暂无记录”；524,288 →“共 512 KB”；13,002,342 →“共 12.4 MB”。
- [x] **步骤 2：实现**
  - `BatchRowDetails.For`：耗时 = 各次 `Elapsed` 之和，`0.0` 秒；多于一次时加“（重试过，含 n 次尝试）”。tokens：输入、输出为各次之和，千分位；有任一次 `CacheHitTokens` 时括号里写命中合计 ÷ 输入合计取整百分比。尝试次数 = `Usage.Count`，有修补时加“，其中修补 n 次”。
  - `BuildRows`：去掉 `DetailText`、`Preview`；`Details = BatchRowDetails.For(row)`；批次行 `TraceLinks` 来自 `row.TraceIds`；缓存行用 `RevisionId` 调 `RecordedBatches`，结果按 `(revisionId, first, last)` 缓存在字典里，修订变化时清空。
  - 无任务快照（或快照没有行）且 `display.Revision` 不为 null 时，按 `translations.Track.Cues` 顺序把 `display.Results` 里有的连续条目合成缓存行（`BatchState.Cached`，标签从 "1" 起，`Kind = Cached`），走同一套 `BuildRows` 逻辑；筛选“已完成”时显示它们。
  - `RefreshContextTrace`：`ContextRecord` 为 null 时置 null，否则 `traces?.LatestSeries(ContextRecord.SeriesKey)`；`Refresh` 里只在 `ContextRecord` 引用变化时调用。
  - `TraceSize`：0 →“暂无记录”；小于 1 MiB →“共 {KB:0} KB”；否则“共 {MB:0.0} MB”（1 MB = 1,048,576 字节）。
  - `Origin`：`FirstFromPosition`“从播放位置开始的第一批”、`Forward`“向后的批次”、`Backfill`“回头补的批次”、`SplitFrom`“从 #{splitFrom} 拆出”、`UserRetry`“点“重试此批”重发”、`RetryFailed`“重试失败的批次”。
- [x] **步骤 3：运行**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~BatchRowDetailsTests|FullyQualifiedName~TranslationSettingsViewModelTests"
```

预期：0 警告，全部通过。（`TranslationPanel.xaml.cs` 引用了 `DetailText`/`Preview`，本任务把那两行改成不显示，T07 再按附录重做；保证编译通过即可。）提交，填“结果”行。

## T06：详情页的计算和视图模型

**目标与验收：** 给定一组记录 ID，`RequestTraceViewModel` 在后台读出记录，算好头部、尝试切换、六格数字、时间线、组成色带、用量对比、接收柱状图、逐条对照、请求组成四块、原始数据各行（带五类着色）和文件路径；剧集背景记录走“生成结果”页。界面不碰原始 JSON。

**依赖与已知事实：** 记录的请求正文是完整的请求 JSON，用户消息在 `messages` 里 `role == "user"` 的 `content` 字符串中（它本身是 JSON）；`TracePart` 的位置指向用户消息文本；条目在请求里的 `id` 是 `Cue.Index`（从 0 起），界面上“第 n 条”= `Index + 1`；输出估算和 `max_tokens` 公式见 `architecture-translation.md` 第 4.2 节和 `TokenEstimator.MaxTokens`。

**阅读入口：** `product-design-player-translation.md` 第 3 节；`architecture-translation-trace.md` 第 8 节；附录第 6～9 节的文案；原型 `translate-trace.html` 第 332～511 行的数据组织（只作参照，数据从记录来）。

**Files：**

- Create（都在 `source/CineGloss.Presentation/Player/Translation/Trace/`）：`TraceViewTypes.cs`、`TraceStats.cs`、`TraceTimeline.cs`、`CompositionBand.cs`、`UsageComparison.cs`、`ArrivalHistogram.cs`、`CueComparison.cs`、`TraceRequestParts.cs`、`JsonHighlighter.cs`、`RawText.cs`、`PathText.cs`、`RequestTraceViewModel.cs`。
- Test：`source/tests/CineGloss.Presentation.Tests/Player/Trace/` 下同名 `*Tests.cs`；测试用记录由一个测试内的小工厂 `TraceSamples` 生成（同目录）。

**Interfaces：**

- Consumes：T03 `IRequestTraceStore`、`TraceRecord` 全部类型、`IdMarkers.CountNew`；T05 `TranslationText.Origin`。
- Produces（`TraceViewTypes.cs`）：

```csharp
public sealed record TraceTarget(IReadOnlyList<long> AttemptIds);
public enum TraceTab { Process, Compare, Raw }
public enum TracePartKey { System, Background, Glossary, Before, Items, After, Json, SeriesInput }
public enum CueFilter { All, Attention, Glosses }
public enum CueRowTone { Normal, Flag, Missing, Context }
public enum CodeKind { Plain, Key, String, Number, Literal, Punct, Comment, Header, Time, Redacted }
public sealed record AttemptItem(string Label, string DotStyle, string Summary);
public sealed record TraceStat(string Label, string Value, string Note);
public sealed record TraceStep(string Style, string Title, string Time, string Text, bool ShowArrivals);
public sealed record ArrivalChart(IReadOnlyList<int> Buckets, string StartLabel, string MiddleLabel, string EndLabel);
public sealed record CompositionSlice(TracePartKey Key, string Name, string Note, int Tokens, int ColorIndex);
public sealed record UsageRow(string Label, string Estimate, string? EstimateSuffix, string Actual, double? Meter, string MeterStyle);
public sealed record RequestPart(TracePartKey Key, string Title, string Note, bool Enabled);
public sealed record ParamRow(string Name, string Value);
public sealed record GlossChip(string Term, string Meaning, bool Dropped, bool Unlisted);
public sealed record CueRow(string Number, string Source, IReadOnlyList<string> Unlisted, string? Translation, string? RepairedTranslation, IReadOnlyList<GlossChip> Glosses, string ResultText, string ResultStyle, string? ResultNote, CueRowTone Tone, bool NeedsAttention, bool HasGlosses);
public sealed record CodeSpan(string Text, CodeKind Kind);
public sealed record CodeLine(IReadOnlyList<CodeSpan> Spans);
public sealed record SeriesResultView(string? Background, IReadOnlyList<GlossaryEntry> Glossary, IReadOnlyList<string> SearchLines, string? ParseError);
```

  - 计算类（静态，入参都是一份 `TraceRecord`，`CueComparison`、`RawText` 另带开关）：`TraceStats.For`、`TraceTimeline.For`、`CompositionBand.For(record, out string total, out string note)`、`UsageComparison.For(record, out string note)`、`ArrivalHistogram.For`（无流事件返回 null）、`CueComparison.Build(record)` 返回 `(IReadOnlyList<CueRow> Before, IReadOnlyList<CueRow> Items, IReadOnlyList<CueRow> After, string ItemsGroupLabel)`、`TraceRequestParts.For(record)` 返回 `(IReadOnlyList<RequestPart> Parts, string SystemPrompt, string? Background, IReadOnlyList<GlossaryEntry> Glossary, IReadOnlyList<ParamRow> Params)`、`JsonHighlighter.Line(string text) -> CodeLine`、`RawText.Request(record, bool expandUser) -> IReadOnlyList<CodeLine>`、`RawText.Response(record, bool stream) -> IReadOnlyList<CodeLine>`、`RawText.CopyRequest(record)`、`RawText.CopyResponse(record, bool stream)`、`PathText.EllipsizeMiddle(string path, int maxChars)`。
  - `public sealed partial class RequestTraceViewModel(IRequestTraceStore store) : ObservableObject`：
    - `Task LoadAsync(TraceTarget target, CancellationToken ct)`（读文件在线程池，属性赋值回到调用线程）；`string? LoadError`（任何一份读不到：“这次请求的记录读不到，可能已被删除。”）；`bool IsSeries`。
    - 头部：`HeaderTitle`、`StatusText`、`StatusStyle`、`HeaderLine`、`Attempts`、`int SelectedAttempt { get; set; }`（默认最后一次）。
    - 分页：`TraceTab Tab { get; set; }`、`string TabHint`、`string CompareTabLabel`（“原文与译文”或“生成结果”）。
    - 所选尝试：`Stats`、`Steps`、`Arrivals`、`Composition`、`CompositionTotal`、`CompositionNote`、`Usage`、`UsageNote`、`RequestParts`、`TracePartKey? OpenPart { get; set; }`、`SystemPrompt`、`Background`、`Glossary`、`Params`、`CueFilter Filter { get; set; }`、`AttentionLabel`、`BeforeRows`、`AfterRows`、`bool BeforeOpen { get; set; }`、`bool AfterOpen { get; set; }`、`BeforeLabel`、`AfterLabel`、`ItemsGroupLabel`、`VisibleRows`、`int HiddenCount`、`void ShowAll()`、`SeriesResultView? SeriesResult`、`bool ExpandUser { get; set; }`（默认 true）、`bool ShowStream { get; set; }`（默认 false）、`RequestLines`、`RequestSize`、`ResponseLines`、`ResponseLabel`、`string CopyRequest()`、`string CopyResponse()`、`string? FilePath`、`string FilePathShort`、`void SelectPart(TracePartKey key)`（色带点击：System/Background/Glossary → `Tab=Compare`、`OpenPart=key`；Before/After → `Tab=Compare`、展开对应前后文；Items → `Tab=Compare`；Json → `Tab=Raw`）。
    - 切换 `SelectedAttempt` 时重算所选尝试的全部属性，`Filter` 回到 `All`、收起前后文、`OpenPart` 置 null、`HiddenCount` 恢复。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（`9e8aa7e`，构建 0 警告，14 项 `Player.Trace` 定向测试通过）。

### 实施步骤

- [x] **步骤 1：写测试**（`TraceSamples` 提供：一份成功批次记录 `Success()`——前文 2 条、本批 3 条、后文 1 条、一条未发送、用量输入 3,912 命中 2,880 输出 1,640 思考 null、思考强度 "none"、4 个流事件；`RepairFirst()`；`Http429()`；`Cancelled()`；`Truncated()`；`Series()`）
  - `TraceStatsTests.Six_tiles`：`Success()` → 六项标签依次“模型”“思考强度”“用时”“输入”“输出”“思考”；输入值“3,912 tokens”注“缓存命中 2,880（74%）”；输出注“上限 {max:N0}”；思考强度值“none”注“reasoning_effort = "none"”；思考值“未提供”注“服务没有返回思考用量”。`ReasoningEffort` 为 null 时思考强度值“跟随服务默认”注“不发送”。用量为 null 时输入、输出、思考值都为“未提供”。
  - `TraceTimelineTests.Success_steps`：标题依次为“组装请求”“发出请求”“收到第一段数据”“接收译文”“结束”“解析”“逐条校验”“写入缓存”；只有“接收译文”`ShowArrivals` 为真；“组装请求”文案含“**本批 3 条**”和“不含字母，不发给模型”。
  - `TraceTimelineTests.Failure_and_cancel`：`Http429()` → 最后一步标题“请求失败”、`Style == "bad"`、文案含“HTTP 429”；`Cancelled()` → 最后一步“已取消”、`Style == "plain"`；`Truncated()` → 含 `Style == "warn"` 的“结束”和最后一步“截断并拆分”。`RepairFirst()` 第一次的“写入缓存”含“马上发修补请求（第 2 次尝试）”、`Style == "warn"`。
  - `CompositionBandTests.Shares_split_actual_input`：系统 1,000 字符；用户 3,000 字符，其中背景 400、对照表 200、前文 300、本批 1,500、后文 300；用量输入 4,000 → 依次 系统 1,000、背景 400、对照表 200、前文 300、本批 1,500、后文 300、JSON 300，合计 4,000；`total == "共 4,000 tokens"`。用量为 null、估算输入 3,840 → 合计 3,840、`total == "约 3,840 tokens（估算）"`。为 0 的部分不出现。
  - `ArrivalHistogramTests.Counts_id_markers_per_quarter_second`：事件在 1,000、1,100、1,600、1,700 毫秒，内容依次为 `{"items":[{"id":1,`、`"translation":"a"},{"id":2,"t":""},{"i`、`d":3`、`,"t":""}]}`（各自包在 `{"choices":[{"index":0,"delta":{"content":…}}]}` 里，内容按 JSON 转义）→ `Buckets == [2, 0, 1]`；标签“1.0 秒”“1.4 秒”“1.7 秒”。超过 80 个桶时桶宽按 0.25 秒的整数倍放大到不超过 80 个。
  - `CueComparisonTests.Rows_merge_items_reports_and_not_sent`：`RepairFirst()` 的第一次：本批 id 10、11、13，未发送 12（`NoLetters`），前文 8、9，后文 14；报告：10 合格（保留 a、丢弃 b `BasicWord`），11 已修复，13 缺失。断言 `Items` 的 `Number` 为 ["11","12","13","14"]；`"13"` 那行 `ResultText == "未发送"`、`ResultNote == "不含字母（如只有音乐符号），直接用原文作译文"`；`"14"` 那行 `ResultText == "缺失"`、`ResultNote == "回复里没有这一条，转入第 2 次修补请求"`、`Tone == Missing`；`"12"` 那行 `ResultText == "已修复"`、`Tone == Flag`；`"11"` 那行 `Glosses` 第二项 `Dropped` 为真、`ResultNote` 含“丢弃 1 项：b（基础词）”；`NeedsAttention` 依次 [true, true, false, true]；`ItemsGroupLabel == "本批 · 3 条要翻译（第 13 条未发送）"`。
  - `CueComparisonTests.Shows_first_16_rows_then_rest`：40 条 → 视图模型 `VisibleRows.Count == 16`、`HiddenCount == 24`；`ShowAll()` 后 40；`Filter = Attention` 时不受 16 条限制。
  - `JsonHighlighterTests.Classifies_five_kinds`：`  "id": 12, "ok": true, "t": "a\"b", "n": null,` → 依次 `Plain`（两个空格）、`Key "id"`、`Punct :`、`Plain 空格`、`Number 12`、`Punct ,`…、`Literal true`、`String "a\"b"`、`Literal null`、`Punct ,`；把所有 `Text` 拼起来等于原行。
  - `RawTextTests.Request_truncates_system_and_expands_user`：系统消息 500 字符：有一行的文字含系统消息前 200 字符后接“……（系统规则全文 500 字符，见“原文与译文”页）”；前三行为 `Header` 的“POST https://…”、请求头若干行，其中一行是“Authorization: Bearer ”加一个 `Redacted` 片段“sk-••••（记录里不保存）”；`expandUser: true` 时有一行去掉缩进后等于 `"items": [`，`false` 时 user 的 `content` 是一整行字符串；`CopyRequest` 与记录的 `Body` 完全相同。
  - `RawTextTests.Stream_lines_have_time_prefix`：1,210 毫秒的事件那行第一个片段为 `Time` 的“+1.21s ”，后面是“data: ”加着色的 JSON；JSON 模式第一行是 `Comment`“// 把流里各段 content 拼起来，就是模型输出的完整 JSON”；内容不是合法 JSON 时第一行改为“// 不是完整的 JSON，原样显示”并原样分行。错误回复（429）两种模式都显示“HTTP 429”、错误响应头和错误正文前缀。
  - `PathTextTests.Ellipsize_middle`：长度不超过时原样；超过时保留开头和结尾、中间“…”，总长等于 `maxChars`。
  - `RequestTraceViewModelTests.Loads_attempts_and_switches`：假存储放 `RepairFirst()` 两次尝试 → `Attempts` 标签 ["第 1 次","第 2 次 · 修补"]、圆点 ["warn","ok"]、小结 ["2 / 3 合格","1 / 1 合格"]；默认 `SelectedAttempt == 1`；改为 0 后 `Stats` 第一项注释变化且 `Filter == All`；`HeaderTitle == "第 1 批 · 第 11–14 条"`（`RepairFirst()` 的批次范围是条目 10～13）；`HeaderLine` 含“第 5 季第 4 集”和 `TranslationText.Origin` 的文字。
  - `RequestTraceViewModelTests.Missing_file_sets_load_error` 和 `Series_record_uses_result_tab`：`Series()` → `IsSeries`、`CompareTabLabel == "生成结果"`、`HeaderTitle == "剧集背景 · <剧名>"`、`Attempts` 一项小结为空、`SeriesResult.SearchLines.Count` 等于搜索数。
- [x] **步骤 2：实现**，文案规则：
  - 头部：批次“第 {label} 批 · 第 {first+1}–{last+1} 条”；第二行“{片名} 第 {季} 季第 {集} 集 · {来由} · {发出时间本地 yyyy-MM-dd HH:mm:ss}”（没有季、集时省略那段）；状态胶囊取最后一次尝试：`Succeeded` 且多于一次“成功 · 重试过”（ok），一次“成功”（ok）；`Failed`“失败”（bad）；`Split`“已拆分”（warn）；`Cancelled`“已取消”（wait）；`RetryNext`/`RepairNext`（正在进行，最后一次还没写入）“进行中”（run）。剧集背景按附录第 9 节。
  - 尝试圆点：结论 `Succeeded` 且所有 `Cues` 为 `Accepted` → ok；`Succeeded` 但有 `Repaired`/丢弃，或 `RepairNext`/`RetryNext`/`Split` → warn；`Failed`/`Cancelled` → bad。小结“{合格+已修复数} / {本次条数} 合格”。
  - 时间线（每步的 `Time` 为“0.00 秒”格式；区间写“1.21 – 8.30 秒”）：
    - 组装请求（修补请求为“组装修补请求”）：“系统规则（提示词 v{PromptVersion}）＋剧集背景＋对照表 {n} 项＋前文 {b} 条＋**本批 {k} 条**＋后文 {a} 条。”（各部分为 0 时省略）；有 `NoLetters` 的追加“第 {x} 条不含字母，不发给模型，直接用原文。”（多条用“、”连接，超过 5 条写“等 n 条”）；修补请求改为“只翻第 {…} 条；前文、后文只供理解。系统规则、剧集背景、对照表和第 1 次相同。”
    - 发出请求（时间取 `Request` 记录时刻；`Events` 为空且没有状态时仍列出）：“`POST {host}{path}`，流式返回，最多输出 `{max:N0}` tokens（{k} 条 × 每条约 {q:0} × 1.5 ＋ 256{＋思考预留 r}，向上取整到 128 的倍数{，被上限 {L:N0} 截住}）。”
    - 收到第一段数据（`FirstDataMs` 有值时）：“等了 {s:0.0} 秒；{p}% 的输入命中了服务端缓存。”没有命中数时后半句为“服务没有返回缓存命中数。”
    - 接收译文（批次且有内容事件时）：“边收边数 `"id":`，共收到 {n} 条。下图是每 0.25 秒收到的条数：”
    - 结束：“`finish_reason = {r}`（{stop：正常结束，不是被截断；length：输出达到上限，被截断；其他：原样}），{服务返回了用量 / 服务没有返回用量}。”stop 为 ok，length 为 warn，其他 bad。
    - 请求失败（有 HTTP 错误或传输错误时代替上面三步之后的所有步）：“HTTP {status}：{TranslationText.Failure(kind, status)}”或没有状态时只写后半句。
    - 已取消（`Cancelled` 时作为最后一步）：“这次请求被停止或软件关闭取消，只记录了已收到的部分。”
    - 解析：成功“是一个完整的 JSON 对象，`items` 里有 {n} 条。”失败（bad）“不是完整的 JSON（{len:N0} 字符），{整批重试 / 已重试 3 次，标为失败}。”
    - 逐条校验：“{a} 条直接合格；第 x 条换行不一致，已自动修复后合格；第 y 条的释义丢弃 {m} 项；**第 z 条缺失**；第 w 条{不合格原因}。”（没有的分句省略；全部合格时“全部 {k} 条合格。”）
    - 写入缓存：“{c} 条译文{和第 x 条（不含字母）}一起写入，字幕里立即可见。”后接：`RepairNext`“第 {…} 条马上发修补请求（第 {attempt+1} 次尝试）。”；`Succeeded`“本批全部完成。”；`Failed`“已重试 {MaxRetries} 次，剩下的条目标为失败。”
    - 截断并拆分（`Split`）：“输出被截断，这一批拆成两小批重新请求。”
    - 剧集背景记录：联网搜索（有搜索时）“搜索 {n} 次，共 {r} 条结果{，其中 f 次失败}。”→ 发出请求 → 收到第一段数据 → 结束 → 解析（“剧情背景 {len} 字，对照表 {n} 项。”或“解析失败：{ParseError}”）→ 保存（“保存为第 {rev} 版对照表，之后这部剧的各集共用。”）。
  - 六格的思考：用量里 `ReasoningTokens` 为 null 时值“未提供”、注“服务没有返回思考用量”；有值时值“{n:N0} tokens”，思考强度为 "none" 时注“思考强度为 none”，否则注为空。模型的注：“{DeepSeek 或 兼容 OpenAI 的接口} · {Host}”。用时注：“第一段数据 {s:0.00} 秒”，没有数据时“没有收到数据”。
  - 剧集背景记录的组成色带：`Composition` 为 null，从请求正文取系统消息和用户消息的长度，只分“系统规则”（C1）和“剧集资料（片名、TMDB 资料、搜索结果）”（`SeriesInput`，C4）两段。
  - 请求参数（`Params`，从请求正文读）：`model`；`stream`“true（include_usage）”；`max_tokens` 或 `max_completion_tokens`（哪个在写哪个）；`reasoning_effort`（没有时“不设，用服务默认值”）；`response_format`（有时 `json_object`，没有时“不设，用服务默认值”）；`temperature / top_p`“不设，用服务默认值”。
  - 不合格原因：`Duplicate`“回复里出现了两次”、`EmptyTranslation`“译文为空”、`MarkupMismatch`“格式标签和原文不一致”、`LineBreakMismatch`“换行和原文对不上，无法自动修复”、`InvalidGlosses`“释义格式不对”。丢弃原因：`NotInCue`“不在这一句里”、`BasicWord`“基础词”、`OverCap`“超过 8 项”。
  - 着色扫描器：逐字符扫描，字符串（处理 `\"` 转义）后紧跟可选空白和 `:` 的为 `Key`，否则 `String`；`-`/数字开头的数字串为 `Number`；`true`/`false`/`null` 为 `Literal`；`{}[]:,` 为 `Punct`；其余 `Plain`。
  - 原始数据：请求区第一行“POST {url}”、各请求头、固定的“Authorization: Bearer ”+`Redacted`“sk-••••（记录里不保存）”，空一行，再是请求 JSON 缩进 2 格逐行着色；系统消息正文按上面的测试截断；`RequestSize` 为正文 UTF-8 字节“{KB:0.0} KB”。回复区 `ResponseLabel`“{输出:N0} tokens · {秒:0.0} 秒”（无用量时只写秒）。复制：请求复制原样正文；回复 JSON 模式复制缩进后的合并正文，原始流模式复制每个事件“data: {data}”用空行隔开。
  - 逐条对照的数据从请求正文解析 user 消息得到（原文、`unlisted`、前文、后文），和 `Result.Cues`、`Composition.NotSent` 按条目序号合并排序；`unlisted` 词出现在某个释义的 `Term` 里（不分大小写）时该小标签 `Unlisted` 为真。
- [x] **步骤 3：运行**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~Player.Trace"
```

预期：0 警告，全部通过。提交，填“结果”行。

## T07：“翻译”页展开区和设置页界面

**目标与验收：** 批次行展开后按附录第 11 节显示步骤、三行详情、失败记录和按钮；缓存行列出各记录按钮；剧集背景展开区有“查看请求与回复”；点击时 `TranslationPanel` 发出打开事件。设置页 AI 翻译组末尾有“请求记录”小节。

**依赖与已知事实：** 展开区由 `TranslationPanel.BuildBatchBody` 用代码构建；`SettingsRow` 是现有控件；打开文件夹的写法参考 `AboutSettingsPanel.xaml.cs` 第 113 行（`explorer.exe`，`UseShellExecute = false`）。

**阅读入口：** 附录第 10、11 节；`TranslationPanel.xaml.cs` `RenderBatchRows`、`BuildBatchBody`、`RenderContext`；`SettingsPage.xaml` 第 304～311 行“剧集背景”小节。

**Files：**

- Modify：`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml(.cs)`、`source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)`、`source/CineGloss.App.Windows/Controls/IconData.cs`（附录第 10 节六个图标）。
- 允许写入：上述文件；禁止改 `TranslationPanelViewModel`（T05 已定）。

**Interfaces：**

- Consumes：T05 `BatchRowItem.Details`、`TraceLinks`、`ContextTraceId`、`RefreshContextTrace()`、`TranslationSettingsViewModel.TraceSizeText`、`TraceDirectory`。
- Produces：`TranslationPanel` 的 `public event Action<TraceTarget, UIElement>? TraceRequested;`（第二个参数是被点的按钮，用于关闭后还焦点）；剧集背景按钮用 `new TraceTarget([ContextTraceId.Value])`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（`d982cc0`，构建 0 警告；界面在 T09 截图检查）。

### 实施步骤

- [x] **步骤 1：展开区**：按附录第 11 节重写 `BuildBatchBody`（删掉 `DetailText`、`Preview` 两段）；按钮点击触发 `TraceRequested`。剧集背景展开时调用 `vm.RefreshContextTrace()`，`ContextTraceId` 有值才显示按钮。
- [x] **步骤 2：设置页**：在“剧集背景”小节后加小节标题“请求记录”和一个 `CgListStyle` 卡片，内含 `SettingsRow Label="请求与回复" Hint="保存在本机，用于翻译页的“查看请求与回复”；不含 API Key，删除这一集的译文时一并删除"`，右侧横排：`TextBlock`（`TraceSizeText`，13px `CgSubBrush`）和 `CgSmallButtonStyle` 按钮“打开文件夹”（先 `Directory.CreateDirectory`，再 `explorer.exe "<dir>"`）。进入 AI 翻译组时刷新大小文字。
- [x] **步骤 3：运行** `dotnet build source/CineGloss.slnx -c Debug`，预期 0 警告。界面在 T09 截图检查。提交，填“结果”行。

## T08：详情浮层和播放页接线

**目标与验收：** 点“查看请求与回复”后，浮层盖住整个播放页（视频、控制栏、右侧面板），按附录第 1～10 节显示；打开时若在播放则暂停，关闭时只在打开前在播放的情况下恢复；浮层打开时 Esc、手柄 B、右上角按钮关闭，播放页快捷键不生效，Tab 和手柄方向键只在浮层内移动，关闭后焦点回到打开它的按钮；“打开所在文件夹”用 `explorer.exe /select,"<文件>"`；不实时刷新。

**依赖与已知事实：** `PlayerPage.xaml` 根 `PlayerRoot` 是两列 `Grid`（视频列、侧栏列）；键盘在 `OnPreviewKeyDown`，手柄在 `PlayerPage.Gamepad.cs` `OnGamepad`；`FocusDriver.Move(XamlRoot, direction, scope, placeFocus)`、`FocusDriver.Confirm`；`PlayerViewModel` 有 `IsPaused` 和 `engine.SetPaused`。

**阅读入口：** `architecture-translation-trace.md` 第 9 节；`architecture-input.md`（输入层次）；附录全文；原型 `translate-trace.html`；`PlayerPage.xaml(.cs)`、`PlayerPage.Gamepad.cs`；`TranslationPanel.xaml.cs` 的代码建界面写法和画刷用法。

**Files：**

- Create：`source/CineGloss.App.Windows/Controls/RequestTraceOverlay.xaml`、`RequestTraceOverlay.xaml.cs`。
- Modify：`source/CineGloss.App.Windows/Themes/Theme.xaml`（附录第 1 节新画刷）、`PlayerPage.xaml`、`PlayerPage.xaml.cs`、`PlayerPage.Gamepad.cs`、`source/CineGloss.Presentation/Player/PlayerViewModel.cs`。
- Test：`source/tests/CineGloss.Presentation.Tests/Player/PlayerViewModelOverlayTests.cs`（新建）。

**Interfaces：**

- Consumes：T06 `RequestTraceViewModel` 全部成员；T07 `TranslationPanel.TraceRequested`。
- Produces：
  - `PlayerViewModel.public bool PauseForOverlay()`（正在播放时暂停并返回 true，否则返回 false）、`public void ResumeAfterOverlay(bool pausedByOverlay)`（为 true 时恢复播放）。
  - `RequestTraceOverlay`：`public bool IsOpen { get; }`、`public Task OpenAsync(RequestTraceViewModel vm, TraceTarget target, UIElement returnFocus)`、`public void Close()`、`public event EventHandler? Closed;`、`public DependencyObject FocusScope { get; }`（浮层根，供手柄移动焦点）。

**失败与回滚：** 纯本地代码任务。若 `ItemsRepeater` 在横向滚动的 `ScrollViewer` 里宽度随滚动跳动：给 `ItemsRepeater` 设 `HorizontalAlignment="Left"`，并在加载完行后把它的 `MinWidth` 设为已实现行的最大宽度；仍不行时改为固定行高（20）的 `ListView`（`SelectionMode="None"`、去掉项容器边距），在“结果”行写明。

**结果：** 未完成

### 实施步骤

- [x] **步骤 1：写测试** `PlayerViewModelOverlayTests.Resumes_only_if_it_paused`：播放中 `PauseForOverlay()` 返回 true 且引擎收到暂停，`ResumeAfterOverlay(true)` 后收到继续；已暂停时返回 false，`ResumeAfterOverlay(false)` 不发继续。（用 `PlayerViewModel` 现有测试的引擎替身。）
- [x] **步骤 2：浮层**：结构和样式按附录；三页的内容按 `Tab` 显示其一；逐条对照的表和原始数据的代码行都只为可见数据建元素（原始数据用 `ItemsRepeater`，逐条对照默认 16 行）；分段按钮可复用 `Controls/Segmented.cs`（尝试切换需要圆点和小结时自己用按钮拼）；`TraceStep.Text` 里的 `` `…` `` 和 `**…**` 拆成 Run；复制用 `DataPackage` + `Clipboard.SetContent`，然后显示“已复制”；“打开所在文件夹”`Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false })`；`LoadError` 不为 null 时内容区只显示这句话和关闭按钮。根元素 `TabFocusNavigation="Cycle"`，打开后焦点放在关闭按钮。
- [x] **步骤 3：接线**：`PlayerPage.xaml` 在 `PlayerRoot` 最后加 `<controls:RequestTraceOverlay x:Name="TraceOverlay" Grid.ColumnSpan="2" Visibility="Collapsed" />`。`TranslationPanel.TraceRequested` → `paused = vm.PauseForOverlay()` → `new RequestTraceViewModel(services.GetRequiredService<IRequestTraceStore>())` → `OpenAsync`；`Closed` → `vm.ResumeAfterOverlay(paused)`、焦点回 `returnFocus`。`OnPreviewKeyDown` 开头：浮层打开时 Esc → `Close()` 并 `Handled`，其他键一律 `return`（不走播放页快捷键）。`OnGamepad` 开头：浮层打开时 `Back` → `Close()`；`Navigate` → `FocusDriver.Move(XamlRoot, dir, TraceOverlay.FocusScope, …)`；`Confirm` → `FocusDriver.Confirm(XamlRoot)`；其他动作忽略。离开播放页时浮层若开着先关闭（不恢复播放）。
- [x] **步骤 4：运行**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerViewModel"
```

预期：0 警告，全部通过。提交，填“结果”行。

## T09：真实运行、文档登记与 PR

**目标与验收：** 用真实片源和真实请求走一遍 TRN-22 的验收（记录可看、搜不到 Key、删除后不存在），实测记录大小写进规格，规格去掉“尚未实现”标注并按“规格依据”改写，登记验收、开 PR，把用户检查清单交给用户。

### 实施步骤

- [ ] **步骤 1：全量构建和测试**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug` 0 警告；`dotnet test source/CineGloss.slnx` 全部通过（显式测试除外）。失败时回到对应任务修复，只重跑失败项。
- [ ] **步骤 2：准备数据**：`Remove-Item -Recurse -Force tmp/appdata-trace-real -ErrorAction SilentlyContinue; Copy-Item -Recurse tmp/appdata-m4-t12 tmp/appdata-trace-real`；`$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-trace-real'`。新建 `tmp/trace-shots/`。
- [ ] **步骤 3：真实翻译一集**：`scripts/Start-App.ps1 -File "<S05E04 的完整路径>"`（后台）；打开右侧“翻译”页，点“开始翻译”。等第 2 批成功后截图 `t09-panel-running`，再点“停止翻译”，截图；再点“继续翻译”直到“已翻译”（每 30 秒截一次图看进度，最长 15 分钟）。判据：停止那一刻请求中的批次显示“已取消”；翻完后状态“已翻译”；`tmp/appdata-trace-real/Cache/request-traces/batches/` 下有文件。数据目录提示未配置 Key 时按“执行授权”第 3 条停下。
- [ ] **步骤 4：Key 扫描**：新建显式测试 `source/tests/CineGloss.Infrastructure.Tests/Translation/RealTraceKeyScan.cs`：`[Fact(Explicit = true)] Records_do_not_contain_api_key`，读环境变量 `CINEGLOSS_TRACE_DIR`（未设时 `Assert.Skip`），用 `RealTranslationTrial` 里同样的 `UserCredentialReader` 读 Key（只在内存里用，不输出），递归解压所有 `*.json.gz`，断言没有一个文件包含 Key，输出只有扫描的文件数。构建后运行 `$env:CINEGLOSS_TRACE_DIR='E:\watch\tmp\appdata-trace-real\Cache\request-traces'; source/tests/CineGloss.Infrastructure.Tests/bin/Debug/net10.0/CineGloss.Infrastructure.Tests.exe --explicit only --filter-class "*RealTraceKeyScan"`（若参数不被接受，先运行同一 exe 的 `--help`，按 xUnit v3 列出的显式测试和过滤选项改写后照跑）。判据：1 项通过，且输出的扫描文件数 > 0。找到 Key 时按“执行授权”第 3 条停下。
- [ ] **步骤 5：详情页检查**（同一次运行，不重启）：展开一批已成功的批次，截图 `t09-row-expanded`（判据：步骤标签、三行“耗时 / tokens / 尝试次数”、“查看请求与回复”按钮，没有译文预览行）；点按钮，截图 `t09-proc`（判据：画面压暗、浮层居中、六格数字有值、时间线每步都有说明、组成色带和用量卡片有数；播放按钮变为暂停状态；对照原型 `translate-trace.html` 看布局是否一致）；切“原文与译文”截图 `t09-cmp`（判据：表格最多 16 行加“显示其余 n 条”；译文淡黄色）；切“原始数据”截图 `t09-raw`（判据：请求区有“Authorization: Bearer sk-••••（记录里不保存）”，回复区切“原始流”后每行有“+x.xxs”）；选条数最多的一批再打开原始流，滚动到底部截图 `t09-raw-long`（判据：能滚到底、没有卡死）；按 Esc，截图 `t09-closed`（判据：浮层消失、继续播放）。再展开剧集背景（若这部剧这次生成了背景）点“查看请求与回复”截图 `t09-series`；若复用了已有对照表（`appdata-m4-t12` 已为这部剧生成过）则没有按钮，记一句。
- [ ] **步骤 6：重启后查看**：关闭应用（确认 2 秒内退出），用同一数据目录重新打开 S05E04，打开“翻译”页。判据：有一行“缓存”第 1–n 条，展开后列出各批次“#… 第 …–… 条 · 查看请求与回复”；点其中一个能打开详情页。截图 `t09-restart`。打开设置 → AI 翻译，截图 `t09-settings`（判据：“请求记录”一行显示“共 x.x MB”）。
- [ ] **步骤 7：大小实测和删除**：关闭应用；用 PowerShell 统计 `Cache\request-traces` 下 `.json.gz` 的总字节和解压后的总字节（脚本放 `tmp/trace-size.ps1`），记下这一集的批次数、尝试数、压缩前后大小。再启动应用，设置 → 缓存管理里删除 S05E04 的译文。判据：`Cache\request-traces\batches\` 下不再有这一集修订的文件夹；设置页“请求记录”大小变小（或“暂无记录”）。截图 `t09-deleted`。
- [ ] **步骤 8：文档登记**：
  - `architecture-translation-trace.md`：删去各节“目标规则，尚未实现”；第 4.1 节写入步骤 7 的实测数字；第 3 节“`BuildUser` 顺带返回起止位置”改为 `BuildUserWithParts`；第 4.2 节表格把 `cue_ids` 换成 `batch_key`、`first_cue`/`last_cue` 改为“这一批的范围”；第 5 节写入“规格依据”第 1、2 条；第 2 节来由加“重试失败的批次”。更新日期和版本（v1.1，写一句改了什么）。
  - `product-design-player-translation.md`：UX-TRN-09 写明“没有进行中的任务时，已翻译的部分显示为‘缓存’行”；更新日期和版本。
  - `architecture.md` 第 2 节：只在文件加完不超过 20 KB 时加一句 `request_trace` 表和 `Tracing` 目录；超了就不加，写进 record.md。
  - 新建 `docs/tasks/2026-12-01-translation-trace/acceptance.md`（用途、日期两行；表格 A01～A08 对应 T01～T08 的自动检查，A09 为本任务步骤 3～7，每项“通过 / 失败 / 未验证”、日期、依据；“用户检查”一节列出下面的清单）；record.md 补上实测大小、遇到的问题和偏差，开头写 3～5 行摘要。
  - `docs/status.md`：“进行中任务”保留本任务一行并注明“等用户检查”；“未完成”加“断网后查看请求记录、手柄关闭详情页只由用户检查”。
  - 本计划：勾选、各任务“结果”行、计划状态。
- [ ] **步骤 9：提交并开 PR**：只暂存本任务改动的路径，提交；`git push -u origin feat/translation-trace`；`gh pr create --base main --title "feat: translation request records and the request/response page (TRN-22)"`，正文写做了什么、TRN-22、实际验证了什么（引用 acceptance.md 的编号）、哪些未验证、改写了哪些测试，不署名。等 CI：失败按全局约束修复后推送。CI 绿灯后结束，不合并。
- [ ] **步骤 10：交给用户检查**：在回复里列出用户检查清单：
  1. 断网后打开任意一批的“查看请求与回复”，三个分页都能看（TRN-22 验收第一条）。
  2. 用记事本打开解压后的任意一份记录（或用 7-Zip 直接看），搜索自己的 API Key，搜不到。
  3. 手柄：B 关闭详情页；方向键只在浮层里移动；关闭后焦点回到原来的按钮。
  4. 观感：详情页的间距、颜色、字号和原型是否一致；原始流很长时滚动是否顺畅。
  5. 播放中打开详情页会暂停，关闭后继续；暂停时打开，关闭后仍暂停。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（`git log`、`git status`、测试），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 的 `feat/translation-trace` 分支上实施全部任务，每完成一个任务提交一次；全部任务完成后在 T09 开一个 PR，不按任务分别开 PR。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 尚未入库的本计划文件（`plan.md`、`appendix-visual.md`）和 T01 的 record.md、status.md 改动随 T01 一起提交。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次并推送到同一分支，使工作区不留本计划的未提交改动。
  - 未列入执行授权的合并、发布或部署不执行。
