# A3b 翻译过程、通知与浏览页状态实施计划

> 面向未参与本次会话的实施者。写完计划不自动执行；用户要求“按计划执行”后，先读“执行授权”和“执行交接约定”，再从第一个任务连续做到最后一个。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。

**目标：** 安卓上能看清每一批翻译的过程和原始请求，失败时单独重试；能导出双语字幕；翻译在后台时通知里能看进度、停止、知道结果并点回来；浏览页各处显示翻译状态和后台任务。

**架构：** 批次、请求记录、导出和任务标记的规则都已在共享的 Presentation 里，安卓只做界面。通知的文字和“发不发”的规则写在 Presentation 并测试，安卓的服务和 `NotificationManager` 只负责显示。通知、任务浮层和详情页的状态按钮共用一个打开入口。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1；安卓原生控件；xUnit。不新增依赖。

**规格：**

- [roadmap-android.md](../../../roadmap/roadmap-android.md) A3 一节的 A3b 表。
- [product-design-android-player.md](../../../product-design/product-design-android-player.md) UX-AND-18、37～39、53～55；[product-design-android.md](../../../product-design/product-design-android.md) UX-AND-01、04、05、11。
- [product-design-player-translation.md](../../../product-design/product-design-player-translation.md) UX-TRN-09、13、21；[product-design-player-translation-trace.md](../../../product-design/product-design-player-translation-trace.md) 全文；[product-design.md](../../../product-design/product-design.md) UX-BRW-06、08、09。
- [architecture-android-translation.md](../../../architecture/architecture-android-translation.md) 第 3～6 节。
- 原型 [android.html](../../../product-design/prototypes/android.html)，用户已定稿。
- [requirements-android.md](../../../requirements/requirements-android.md) AND-05、AND-07；[requirements-translation.md](../../../requirements/requirements-translation.md) TRN-09、11、22。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a3b`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a3b/translation-background`；基线：`4423caf`

**合并方式：** 检查后合并。必查项：用真实服务翻译一集时通知的样子和操作（T07 步骤 7 第 1 项）。合并方法：squash。

**本计划：** `E:\watch\docs\tasks\2026-12-24-a3b-translation-background\plan\plan.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-24 18:00（UTC+08:00）

**计划状态：** 已完成（2026-12-24，`2002c58`）

## 需要用户在场的一次

T07 步骤 7，约 8 分钟，在 K70 上看通知。之前的检查都由执行者完成。K70 锁屏后需要用户解锁时，先做平板和不需要解锁的项。

## 规格依据

### A. 规划时核实的事实（2026-12-24）

**已有的共享代码**（`source/CineGloss.Presentation/`，都有测试）

- `BatchRowItem` 已带 `Steps`、`Details`、`FailureLines`、`TraceLinks`、`CanRetry`。显示用的 `Label` 带 `#`，`TranslationPanelViewModel.RetryBatch` 要不带 `#` 的。
- `RequestTraceViewModel(IRequestTraceStore)` 给出“请求与回复”页的全部数据和文案。`PlayerViewModel.PauseForOverlay()` 和 `ResumeAfterOverlay(bool)` 负责打开时暂停、关闭后恢复。
- `TranslationPanelViewModel.Export("srt"|"ass")` 返回 `ExportFile`，不能导出时为 `null`；`ContextTraceId` 是剧集背景的请求记录。
- `TranslationTasksViewModel` 给出标记文字、是否闪烁和任务行，任务行的 `StatusText` 已含百分比。
- `ReloadThrottle` 用于合并频繁的刷新。

**队列**（`source/CineGloss.Core/Translation/Queue/`）

- `Changed` 在后台线程触发。`ActiveJobs` 只含排队、准备背景和运行中的任务。
- 用户停止、`StopAll` 和异常结束都是 `Stopped`，队列不区分。
- 重试时，`PrepareRetry` 发事件的那一刻任务还没回到 `ActiveJobs`，但 `Snapshot(key)` 已是 `Queued`。
- `StatusOf` 对每个翻译过的视频都会读出全部译文，浏览页每秒对整个库调用一次会卡界面。

**安卓现状**

- `MainActivity` 和 `PlayerActivity` 都是 `SingleTask`、同一任务栈；启动 `MainActivity` 会销毁它上面的播放页。`PlayerActivity` 没有 `OnNewIntent`，`PlayerHost.Current` 为空时直接结束。
- `PlayerActivity.OnResume` 第一次显示时自动播放。`ShowTranslatePage()` 在打开影片期间直接返回，不会补开。
- `PlayerSession.OpenTranslationPanel` 只有 Windows 在用。
- `AppServices` 里 `Func<string, VideoTranslationStatus>` 写死为未翻译，`RecentViewModel` 没有传翻译状态。
- 应用的目标版本是 36，所以安卓 15 起 `dataSync` 服务 24 小时内累计 6 小时的时限会生效；应用回到前台时重新计时。到时系统调用 `OnTimeout`，几秒内不停止服务就会崩溃。平板是安卓 13，没有这个时限。
- 安卓 13 起，没有通知权限时前台服务照常运行，只是通知栏里看不到。

**A3a 留下的问题，本计划一起修**

- 等待 Wi-Fi 的说明与 UX-AND-39 不一致。
- “翻译”页的后台任务行在断网时写“进行中”，UX-TRN-21 要求写“等待网络 · xx%”（共享代码，Windows 也有）。
- `Slow-Chat.cs` 没有 `http401`，所以 Key 错误时的提示一直没有检查。
- 设备上存有真实 Key 时 `cg_ai=set` 会拒绝执行；用户已经填过真实 Key。

**设备**：K70 `23113RKC6C`（安卓 16，411×914 dp，有 SIM，锁屏有密码）；平板 5 `21051182C`（安卓 13，711×1138 dp）。规划时只有平板连着。

### B. 本计划的细化决定

**批次和“请求与回复”**

- 展开的批次按“标签 + 条目范围”记住，刷新进度时不收起；换字幕轨后全部收起。
- “请求与回复”是盖在播放页最上层的视图，不另开 Activity。打开时调用 `PauseForOverlay()`，关闭时恢复；横竖切换只重排，不关闭。返回键先关它。
- 底部只有盾牌说明，不显示记录文件路径（原型如此）。
- 原始数据按行显示，用 `RecyclerView` 复用；一块最高占屏幕高度的 60%，超过时在块内滚动。
- 复制后显示“已复制”；内容太长、系统拒绝时显示“复制失败，内容太长”。

**导出**

- 菜单照原型：“重新翻译这条字幕轨”、分隔线、“导出双语字幕（srt）”、“导出双语字幕（ass）”；不可用的项变淡、不可点。
- `ACTION_CREATE_DOCUMENT` 的类型两种都用 `application/octet-stream`，否则有的系统会在 `.ass` 后面再加扩展名。编码同 Windows：UTF-8 带 BOM。
- 选好格式时就生成内容并留在内存里，用户选完位置再写。写入失败时尽量删掉刚建的空文件；用户取消时不提示。

**通知**

- 视频名统一写成“片名 第 x 季 第 y 集”，电影只写片名。片名依次取库里绑定的标题、识别出的标题、任务自己的标题。
- “当前”任务是第一个不在排队的；都在排队时取第一个。“还有 n 个在排队”放在通知的副标题。准备剧集背景时也写“正在翻译”，进度为 0%。
- “正在前台看这个视频”：播放页在 `OnStart` 和 `OnStop` 之间，且播放的就是它。
- 停止原因的短写法：Key 无效“API Key 无效”；余额不足“余额不足”；没有权限“没有访问权限”；模型不存在“模型不存在”；参数不支持“服务不支持当前的思考强度或参数”；没填 Key“还没有填写 API Key”；其余“AI 接口配置有误”。
- 到系统时限时，每个还在进行或排队的任务各发一条“翻译已暂停”，再停止全部。从最近任务划掉时不发通知。
- “开始翻译”“继续翻译”“重新翻译”和重试都算开始。第一次开始时请求权限，不等用户回答就开始翻译。问过没有存在应用自己的 `SharedPreferences` 里。用户同意后立即刷新一次通知。

**打开入口**

- 通知打开无界面的 `TranslationEntryActivity`，由它决定去处：有播放会话就启动 `PlayerActivity`，没有就启动 `MainActivity`。不能用服务或广播中转，安卓 12 起系统会拦截。
- `PlayerActivity` 收到后：是同一个视频就打开“翻译”页，播放状态不变；是另一个视频就先按平常流程关闭，再启动 `MainActivity` 打开目标视频。
- 目标字幕轨不是当前选中的那条时，字幕读完后换过去并记住，因为任务是那条轨的。
- 浏览页的任务行和详情页的状态按钮直接走 `AppServices.OpenTranslationAsync`，也保持暂停。详情页打开“播放”按钮对应的那个文件。

**浏览页**

- 任务标记与“同步中”标记显示在同一位置，排在它右边：手机的首页和媒体库页，平板的整个顶栏。
- 任务浮层按原型：平板宽 380、靠右；手机左右各留 12。底部说明照原型：“锁屏或切到别的应用后继续翻译；从最近任务里划掉时停止，下次启动不自动继续”。
- 翻译状态变化时最多每秒刷新一次，只改徽标和状态文字：不重新加载图片，不动滚动位置和首页轮播。浏览页不可见时不刷新，回到前台时补一次。
- 状态按视频缓存，避免每秒读一遍全部译文；队列事件只让对应视频失效，设置变化和浏览页回到前台时全部失效。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`Shell/`、`SelfTest/`、`Translation/`（注明 Core 或 Presentation 的除外）开头的路径，以及 `AppServices.cs`、`MainApplication.cs`、`AndroidManifest.xml`，不另注明时都在 `source/CineGloss.App.Android/` 下。
- 共享项目不引用安卓或 Windows API。Windows 的行为只改一处：“翻译”页后台任务行的等待状态。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），与产品设计文档或 B 节不同时以后两者为准。文案逐字照抄；共享 ViewModel 已给出的文案直接用。
- 用到通知、前台服务、`PendingIntent`、文档选择器时，先查官方文档再写。播放器只在主线程访问；`TranslationQueue.Changed` 来自后台线程，更新界面前切回主线程。
- 日志不写 Key、令牌、请求头、完整地址、服务器地址、设备序列号、IP、字幕内容、视频名和查过的单词。自动检查只用假 AI 服务和测试 Key `cg-selftest-key`；真实 Key 只由用户在设备上输入，执行者不读取、不输出。
- 检查分工照 `AGENTS.md`：命令、日志、截图或测量能判断的由执行者完成；已在原型里定稿的样式由执行者对照截图，不请用户确认。
- 允许写入：执行目录内的 `source/`、`scripts/android/`、`docs/`、`tmp/`。仓库外只有 `E:\watch\tmp\deps\`（依赖脚本的缓存）、`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据、`E:\tools\cinegloss-android\temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的位置、交接约定里的同步和清理除外）；修改 `D:\迅雷云盘` 里的任何文件；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。提交和 PR 不加 AI 署名。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`、`./scripts/Build-Dict.ps1`（预期 `dict: cached`）、`./scripts/android/New-DictAsset.ps1`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个没有加载它的 PowerShell 进程里运行。
  - Windows 测试样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：无新增。测试服务器留在已锁定的 `E:\watch\tmp\worktrees\android-a1a`，本计划不搬动；在那个目录运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin` 或 `-Target StopJellyfin`，占 `localhost:8096`。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接。
- 构建命令：
  - 共享和 Windows：`dotnet build source/CineGloss.slnx -c Release`；单个测试项目 `dotnet test --project source/tests/<项目> -c Release --no-build`。
  - 安卓：`dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a3b/official`；自检包加 `-p:CineGlossSelfTest=true` 并改为 `tmp/a3b/selftest`。两种包不能共用输出目录，否则启动时崩溃。都要求 0 警告。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；上机检查全部集中在 T07，每项失败后修复并只重跑这一项。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、移入本计划文件、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布（只有 `v*` 标签触发）。
- 允许的操作：
  - 在全局约束列出的位置读写、删除本计划产生的文件；NuGet、Maven 还原；依赖和词典脚本；用 `t10-switch.ps1` 启停测试服务器；启停本计划的 `Slow-Chat.cs`。
  - 修改完成对应任务所必需的接线文件；原清单外的改动补进该任务的 Files，并在“结果”里用一句话说明原因。
  - 自检期间，应用在自己的加密存储里把用户的真实 Key 暂存到另一个名字，结束时放回（T01 步骤 2）。Key 不离开设备的加密存储，也不写进日志。
  - 自检结束时删除测试模型 `slow-chat` 生成的译文和请求记录；其他译文不动。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`am kill`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input tap`、`swipe`、`text`、`keyevent`（含锁屏、点亮、桌面键、最近任务键）、`cmd statusbar expand-notifications|collapse`、`settings put system accelerometer_rotation` 和 `user_rotation`、`svc wifi enable|disable`、`svc data enable|disable`、`pm grant|revoke com.cinegloss.app android.permission.POST_NOTIFICATIONS`；从设备的 `Download` 取出本计划导出的字幕，并删除设备上的这几个文件。只用来操作和测量本应用，测完恢复原来的旋转、Wi-Fi、移动数据和通知权限；锁屏密码由用户输入。
  - 只对 K70：`device_config get|put|delete activity_manager data_sync_fgs_timeout_duration`。改前记下原值，测完原来没有值就 `delete`，有值就写回。
  - 查看通知时只读本应用的：`dumpsys notification --noredact` 的输出在管道里先按包名过滤，不保存完整输出；不对展开的通知栏截图，里面有别的应用的内容。
  - 在 Windows 上用 `Start-App.ps1 -TestInput` 和 `Invoke-AppWindow.ps1 -ProcessId` 后台操作自己启动的应用，数据目录为执行目录的 `tmp/appdata`。启动前必须设 `$env:CINEGLOSS_CREDENTIAL_SCOPE='a3b-test'`，否则会覆盖用户真实的 Key。检查完在应用里清除测试 Key。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 等用户连接设备或解锁不算停下，先做不需要它的项。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 自检覆盖或丢失用户的真实 Key | 暂存后放回，放回前不删暂存 | T01 步骤 2；T07 步骤 2 先核对暂存成功，步骤 6 核对放回 |
| 到系统时限时没有及时停止服务 | 不崩溃，译文保留，留一条“翻译已暂停” | T04 测试 `Time_limit_posts_paused_for_each_active_job_and_survives_the_stop`；T07 步骤 4 |
| 点通知时另一个视频正开着 | 旧视频的进度先保存，再打开目标视频，不崩溃 | T05 步骤 3；T07 步骤 4 |
| 应用已被系统结束后点结果通知 | 正常启动并打开目标视频 | T05 步骤 2；T07 步骤 4 |
| 翻译期间浏览页每秒刷新 | 不卡、不闪、不跳位置 | T06 测试 `Queue_change_only_recomputes_that_video`、步骤 3；T07 步骤 5 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `Player/Translate/BatchRows.cs` | 批次行和展开内容 | T01 |
| `scripts/android/Slow-Chat.cs`、`SelfTest/TranslationSelfTest.cs` | 假服务的故障模式；自检的 Key 暂存、清理和新命令 | T01、T04 |
| `Player/Translate/Trace/`（`RequestTraceView`、`TraceProcessTab`、`TraceCompareTab`、`TraceRawTab`、`CodeBlockView`） | “请求与回复”页 | T02 |
| `Player/Translate/SubtitleExport.cs` | 打开系统保存界面、写文件、清理失败的空文件 | T03 |
| `source/CineGloss.Presentation/Text/VideoNameText.cs` | “片名 第 x 季 第 y 集” | T04 |
| `source/CineGloss.Presentation/Shell/TranslationNotices.cs` | 进行中和结果通知的文字 | T04 |
| `source/CineGloss.Presentation/Shell/TranslationResultNotifier.cs` | 什么时候发和撤结果通知、到时限时的处理 | T04 |
| `Translation/TranslationNotifications.cs` | 渠道、建通知、发和撤 | T04 |
| `Translation/NotificationPermission.cs` | 只问一次通知权限 | T04 |
| `Translation/TranslationLink.cs`、`Translation/TranslationEntryActivity.cs` | 打开入口的 Intent 和分流 | T05 |
| `source/CineGloss.Presentation/Library/TranslationStatusCache.cs` | 按视频缓存翻译状态 | T06 |
| `Shell/TranslationTasksBadge.cs`、`Shell/TranslationTasksPopover.cs` | 任务标记和浮层 | T06 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 批次展开和重试、A3a 遗留修正、自检工具 | 无 | `Player/Translate/`、`SelfTest/`、`Slow-Chat.cs`、`TranslationPanelViewModel` |
| T02 | “请求与回复”页 | T01 的 `TraceRequested` | `Player/Translate/Trace/`、`TranslatePanelView`、`PlayerActivity` |
| T03 | 导出双语字幕 | 无 | “更多”菜单、`SubtitleExport`、`PlayerActivity` |
| T04 | 进行中通知、停止、权限、结果通知、时限 | 无 | Presentation 的通知规则、`Translation/`、`PlayerHost` |
| T05 | 从通知打开 | T04 的通知 | `Translation/`、`PlayerActivity`、`MainActivity`、`AppServices` |
| T06 | 四处翻译状态和任务标记 | T04 的视频名、T05 的打开方法 | `Shell/`、`Pages/`、`AppServices` |
| T07 | 集成检查、文档、PR | T01～T06 | 检查中发现问题的源码、`docs/` |

## T01：批次展开与自检工具

**目标与验收：** 点一批能看到步骤、耗时、tokens、尝试次数和失败记录，失败的能单独重试（UX-TRN-09）；等待状态的文字符合 UX-AND-39 和 UX-TRN-21；设备上有真实 Key 时也能安全自检。

**依赖与已知事实：** 规格依据 A。

**阅读入口：** 原型 `batchRow`（参考图 `phone-tr-batch`）；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs` 建展开内容的一段（按钮何时出现）；`Player/Translate/TranslatePanelView.cs`。

**Files：**

- Modify：`Player/Translate/BatchRows.cs`、`Player/Translate/TranslatePanelView.cs`、`source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs`、`SelfTest/TranslationSelfTest.cs`、`scripts/android/Slow-Chat.cs`
- Test：`source/tests/CineGloss.Presentation.Tests/Player/TranslationPanelViewModelTests.cs`

**Interfaces：**

- Consumes：无
- Produces：
  - `event Action<TraceTarget>? TranslatePanelView.TraceRequested`
  - `Slow-Chat.cs` 控制文件的 `mode` 增加 `http401`、`http402`
  - 自检 `cg_translate=retryfailed`

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`63daf22`）。`Presentation.Tests` 新增测试通过（全量 539/540，偶发失败的 `Current_list_line_keeps_blurred_translation_between_cues` 单独重跑通过），安卓双包 0 警告，`Slow-Chat.cs` 验证 `http401`/`http402` 返回 401/402。

### 实施步骤

- [x] **步骤 1：等待文案**。写两个测试：`Wifi_wait_uses_mobile_data_description`，等待 Wi-Fi 时 `Description` 为 `正在使用移动数据，翻译已暂停，连上 Wi-Fi 后自动继续`；`Queue_row_shows_network_wait`，等待网络时 `Queue` 里这一行的 `StatusText` 为 `等待网络`，等待 Wi-Fi 时为 `等待 Wi-Fi`。再改 `TranslationPanelViewModel`，其余状态不变。
- [x] **步骤 2：自检工具**（只在 `CINEGLOSS_SELFTEST` 下编译）。
  - `cg_ai=set` 遇到真实 Key 时不再拒绝：先用 `ISecretStore` 以 `ai.key.selftest-backup` 为名写一份，读回一致后才写测试 Key，日志写 `ai.selftest result=set key_backup=1`。已有暂存时不覆盖。
  - 同时把当时的 `CacheIdentity.Fingerprint` 追加到 `selftest-ai.json`。
  - `cg_ai=restore`：恢复设置；有暂存就写回原名，读回一致后才删暂存；再删除 `selftest-ai.json` 里各指纹对应的译文修订、译文和请求记录（含记录文件）。日志写 `result=restored key_restored=0|1 revisions=<n>`。
  - `cg_translate=retryfailed` 对当前视频调用 `TranslationQueue.RetryFailed`。
  - `Slow-Chat.cs` 的 `http401`、`http402` 对聊天请求返回对应状态码，写法同 `http500`。
- [x] **步骤 3：展开内容**。
  - 点一行展开，再点收起，箭头随之转向。内容依次为：步骤标签（完成绿、修补琥珀、进行中蓝、失败红）、三行“标签 + 值”、失败记录、按钮。没有步骤的批次只写共享代码给出的那句说明。
  - 按钮规则同 Windows：状态为“缓存”或有多条记录时逐行列出链接；否则一个“查看请求与回复”，失败的批次加“重试此批”。整个任务还在进行时队列不接受单批重试，这个按钮变淡、不可点，任务结束后可用。
  - 刷新进度时只更新变化的文字，不重建已展开的行。
  - 后台任务下方的说明改为：“退出播放页、锁屏或切到别的应用后继续翻译；从最近任务里划掉时停止，下次启动不自动继续”。
- [x] **步骤 4：检查并提交**：`CineGloss.Presentation.Tests` 通过，安卓两种包编译 0 警告；本机启动 `Slow-Chat.cs`，用 `curl` 确认 `http401` 和 `http402` 返回对应状态码。

## T02：“请求与回复”页

**目标与验收：** 从批次和剧集背景都能打开；头部、尝试切换、六格数字、三个分页的内容与 UX-TRN-14～20 一致，布局符合 UX-AND-18；断网可看。

**依赖与已知事实：** 数据和文案全部来自 `RequestTraceViewModel`，不在安卓里另算。原型是示意数据，内容以 UX-TRN-14～20 和 Windows 的实现为准，样式以安卓原型为准。

**阅读入口：** 原型 `drawTrace`（参考图 `phone-trace`、`tablet-trace`）；`source/CineGloss.App.Windows/Controls/RequestTraceOverlay.xaml.cs`（各字段怎么用、颜色对应、折叠和筛选）；`Trace/TraceViewTypes.cs`。

**Files：**

- Create：`Player/Translate/Trace/` 下的 `RequestTraceView.cs`、`TraceProcessTab.cs`、`TraceCompareTab.cs`、`TraceRawTab.cs`、`CodeBlockView.cs`
- Modify：`Player/Translate/TranslatePanelView.cs`、`Player/PlayerActivity.cs`、`Ui/Theme/`、`scripts/android/Export-PrototypeShots.ps1`（加 `tablet-trace-land`，参数 `scene=trace&dev=tablet&land=true&ttab=raw`）

**Interfaces：**

- Consumes：`TranslatePanelView.TraceRequested`（T01）
- Produces：`RequestTraceView(Context context, IRequestTraceStore store, bool tablet)`，方法 `Task OpenAsync(TraceTarget target)`、`bool Close()`、`void SetLandscape(bool landscape)`，属性 `bool IsOpen`，事件 `Action? Closed`、`Action<string>? ToastRequested`

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`1447034`）。安卓双包 0 警告，`tablet-trace-land` 原型参考图导出成功。

### 实施步骤

- [x] **步骤 1：容器和头部**。铺满播放页，层级高于侧栏、底部页和提示条以外的一切；避开状态栏、挖孔和导航条。返回按钮和标题“请求与回复”固定在顶部，其余一起滚动。六格数字手机两列、平板竖屏三列、横屏（手机和平板）一行。读不到记录时显示 `LoadError`。
- [x] **步骤 2：三个分页**。
  - 过程：时间线（含接收译文的小柱状图、可展开的明细）、“发出去的内容由什么组成”、“用量：估算和实际”。平板横屏时时间线在左、两张卡片在右，其余上下排。点组成项调用 `SelectPart` 跳到对应内容。
  - 原文与译文：请求组成项点开在下方展开，剧集背景默认模糊、点一下显示；筛选、前后文折叠、修复前后、本句释义标签、参考译文的标记都要有；默认 16 条，下面“显示其余 n 条”。剧集背景的记录改为显示“生成结果”。
  - 原始数据：请求和回复各一块，手机和平板竖屏上下排、平板横屏左右排；各带“复制”和对应的切换（“user 展开 / 原样（字符串）”“合并后的 JSON / 原始流”）；语法颜色取原型，原型没有的照 Windows 的色值加进 `Palette`。
- [x] **步骤 3：接线**。`PlayerActivity` 处理 `TraceRequested`：暂停、打开、关闭后恢复。剧集背景展开且 `ContextTraceId` 不为空时，卡片底部显示“查看请求与回复”。`GoBack()` 最先判断这一页；横竖切换调用 `SetLandscape`。
- [x] **步骤 4：检查并提交**：安卓两种包编译 0 警告；`Export-PrototypeShots.ps1` 能导出 `tablet-trace-land`。

## T03：导出双语字幕

**目标与验收：** 从“更多”菜单导出 srt 或 ass，文件名为共享代码给出的 `<标题>.zh-en.<扩展名>`，内容与 Windows 相同（UX-AND-55、TRN-11）。

**依赖与已知事实：** 有译文就能导出（`CanExport`），与能不能重新翻译无关；现在“更多”按钮只在能重新翻译时可点。

**阅读入口：** 原型 `transFoot`（参考图 `phone-tr-more`）；`source/CineGloss.App.Windows/Files/SubtitleExportPicker.cs`。

**Files：**

- Create：`Player/Translate/SubtitleExport.cs`
- Modify：`Player/Translate/TranslatePanelView.cs`、`Player/PlayerActivity.cs`、`Ui/Controls/OverlayControls.cs`

**Interfaces：**

- Consumes：无
- Produces：`event Action<ExportFile>? TranslatePanelView.ExportRequested`；弹出菜单支持不可用的项和分隔线

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`ba2aa75`）。安卓双包 0 警告。

### 实施步骤

- [x] **步骤 1：菜单**。三项和分隔线照 B 节。任一项可用时“更多”按钮就可点；现有的弹出列表用法不变。
- [x] **步骤 2：保存**。`PlayerActivity` 用 `StartActivityForResult` 打开 `ACTION_CREATE_DOCUMENT`，在 `OnActivityResult` 里于后台线程写入返回的 URI。成功提示“已导出”，失败提示“导出失败，请换一个位置再试”。日志只写 `subtitle.export result=ok|failed|cancelled ext=<扩展名>`。
- [x] **步骤 3：检查并提交**：安卓两种包编译 0 警告。

## T04：通知、停止和系统时限

**目标与验收：** 通知内容和规则符合 UX-AND-37、38、54；拒绝权限后照常翻译；到系统时限时不崩溃，译文保留。

**依赖与已知事实：** 前台服务、渠道 `translation_progress` 和通知编号 `4101` 已有，标题固定、没有进度。`TranslationServiceController` 负责启停服务，保持不变。

**阅读入口：** `Translation/TranslationForegroundService.cs`、`Translation/TranslationServiceController.cs`；原型 `notifHtml`（参考图 `phone-lock-run`、`phone-lock-net`、`phone-lock-limit`）；`source/CineGloss.Presentation/Text/TranslationText.cs`；`source/tests/CineGloss.Presentation.Tests/Shell/TranslationTasksViewModelTests.cs`（队列的测试替身）。

**Files：**

- Create：`source/CineGloss.Presentation/Text/VideoNameText.cs`、`source/CineGloss.Presentation/Shell/TranslationNotices.cs`、`source/CineGloss.Presentation/Shell/TranslationResultNotifier.cs`、`Translation/TranslationNotifications.cs`、`Translation/NotificationPermission.cs`
- Modify：`source/CineGloss.Presentation/Text/TranslationText.cs`、`Translation/TranslationForegroundService.cs`、`Playback/PlayerHost.cs`、`Player/PlayerActivity.cs`、`Player/Translate/TranslatePanelView.cs`、`AppServices.cs`、`MainApplication.cs`、`SelfTest/TranslationSelfTest.cs`、`Home/MainActivity.cs`（自检参数）
- Test：`source/tests/CineGloss.Presentation.Tests/Shell/TranslationNoticesTests.cs`、`TranslationResultNotifierTests.cs`；`source/tests/CineGloss.Presentation.Tests/Text/VideoNameTextTests.cs`

**Interfaces：**

- Consumes：无
- Produces：
  - `static string VideoNameText.For(MediaItem? item, string fallback)`
  - `static string TranslationText.StopReason(ChatErrorKind? error)`
  - `sealed record TranslationProgressNotice(TranslationJobKey Key, string Title, string Text, int Percent, string? QueueText)`
  - `sealed record TranslationResultNotice(TranslationJobKey Key, string Title, string VideoName, string? Detail)`
  - `static TranslationProgressNotice? TranslationNotices.Progress(IReadOnlyList<JobSnapshot> active, Func<JobSnapshot, string> videoName)`
  - `static TranslationResultNotice? TranslationNotices.Result(JobSnapshot job, string videoName)`
  - `interface ITranslationResultSink { void Show(TranslationResultNotice notice); void Cancel(TranslationJobKey key); }`
  - `sealed class TranslationResultNotifier(TranslationQueue queue, ITranslationResultSink sink, Func<JobSnapshot, string> videoName, Func<string, bool> isWatching) : IDisposable`，方法 `void StopForTimeLimit()`
  - `string? PlayerHost.WatchingMediaId`
  - 自检 `cg_notify=reset`（清除“问过权限”的标记）、`cg_translate=timelimit`（直接走时限处理）

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`8dd0586`）。`Presentation.Tests` 含新增测试通过（`TranslationResultNotifierTests` 5/5），安卓双包 0 警告。

### 实施步骤

- [x] **步骤 1：文字规则**。`VideoNameTextTests`：剧集为 `最后的守灯人 第 1 季 第 3 集`；没有绑定时用识别出的标题；`item` 为空时用 `fallback`。`TranslationNoticesTests`：

```csharp
// 一个在翻译（62/100），一个在排队
Assert.Equal("CineGloss · 正在翻译", notice.Title);
Assert.Equal("最后的守灯人 第 1 季 第 3 集 · 62%", notice.Text);
Assert.Equal("还有 1 个在排队", notice.QueueText);
// 等待网络时标题变，进度不变
Assert.Equal("CineGloss · 等待网络", waiting.Title);
Assert.Equal(62, waiting.Percent);
// 结果
Assert.Equal("有 2 批没翻好", failed.Title);
Assert.Equal("点开可以重试", failed.Detail);
Assert.Equal("翻译已停止", config.Title);
Assert.Equal("余额不足", config.Detail);
Assert.Null(TranslationNotices.Result(stopped, "x"));
```

  没有任务时 `Progress` 返回 `null`；只有一个任务时 `QueueText` 为 `null`。失败批数只数 `Kind` 为 `Batch`、状态为 `Failed` 的行。
- [x] **步骤 2：结果通知的规则**。`TranslationResultNotifierTests`：
  - `Completed_job_posts_one_result`：后续事件不重复发。
  - `User_stop_posts_nothing`；`Watching_the_video_posts_nothing`。
  - `Starting_again_cancels_the_old_result`：重新开始和重试都会撤掉。
  - `Time_limit_posts_paused_for_each_active_job_and_survives_the_stop`：两个任务各一条“翻译已暂停”，说明为 `系统限制了后台运行时间，点开后可以继续`；随后的 `Stopped` 事件不撤掉它。

  实现时按 `Snapshot(key)` 的状态判断任务从“不在进行”变为“在进行”、或反过来，不依赖 `ActiveJobs`；结果在事件线程里直接发，因为任务一结束唤醒锁就会释放。
- [x] **步骤 3：进行中的通知**。
  - 服务在主线程订阅队列，用 `ReloadThrottle` 每秒最多更新一次；`OnDestroy` 时取消订阅，之后不再更新，避免留下撤不掉的通知。没有通知权限时照常运行。
  - 按钮“停止翻译”用 `PendingIntent.GetService` 发回服务，带当前任务的媒体 ID 和字幕轨 ID，只调用 `queue.Stop(key)`；换到下一个任务时按钮跟着换。
  - 小图标用 `ic_spark`，不再用系统的下载图标。
- [x] **步骤 4：结果通知**。新渠道 `translation_result`，名称“翻译结果”，静音。通知编号 `4102`，用“媒体 ID|字幕轨 ID”作 tag，可划掉，点开后自动消失。收起时显示标题和视频名，展开后多一行说明。`TranslationResultNotifier` 在 `MainApplication.OnCreate` 里创建，早于任何翻译开始。
- [x] **步骤 5：时限和划掉**。`OnTimeout` 依次为：`StopForTimeLimit()`、`StopForeground`、`StopSelf`，都在回调里同步完成。`OnTaskRemoved` 保持现在的做法，不发通知。
- [x] **步骤 6：权限**。`NotificationPermission.RequestOnce(Activity)` 在每次开始翻译时调用，按 B 节只问一次；`OnRequestPermissionsResult` 里同意时刷新进行中的通知。
- [x] **步骤 7：检查并提交**：`CineGloss.Presentation.Tests` 通过，安卓两种包编译 0 警告。

## T05：从通知打开

**目标与验收：** 点进行中或结果通知，都能到那个视频播放页的“翻译”页，行为符合 UX-AND-53；应用已退出时也能打开。

**依赖与已知事实：** 规格依据 A 的“安卓现状”和 B 的“打开入口”。

**阅读入口：** `Player/PlayerActivity.cs` 的 `OnCreate`、`OnResume`、`ApplyOpening`、`ShowTranslatePage`、`CloseAsync`；`Home/MainActivity.cs`；`AppServices.OpenPlaybackAsync`；`Playback/PlayerHost.cs`。

**Files：**

- Create：`Translation/TranslationLink.cs`、`Translation/TranslationEntryActivity.cs`
- Modify：`Translation/TranslationNotifications.cs`、`Player/PlayerActivity.cs`、`Home/MainActivity.cs`、`AppServices.cs`、`AndroidManifest.xml`

**Interfaces：**

- Consumes：`TranslationNotifications`（T04）
- Produces：
  - `static PendingIntent TranslationLink.Pending(Context context, TranslationJobKey key)`
  - `static Intent TranslationLink.For(Context context, Type activity, string mediaId, string? trackId)`
  - `static bool TranslationLink.TryRead(Intent? intent, out string mediaId, out string? trackId)`
  - `Task AppServices.OpenTranslationAsync(Activity activity, string mediaId, string? trackId, Action<string> showMessage, Action? openLibrarySettings = null)`

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`806106f`）。安卓双包 0 警告。

### 实施步骤

- [x] **步骤 1：入口**。`PendingIntent` 不可变，每个任务用不同的 `Data`（ID 要转义），避免两条通知互相覆盖。`TranslationEntryActivity` 不导出，主题 `Theme.NoDisplay`，在 `OnCreate` 里分流后立即 `Finish()`；不设 `ExcludeFromRecents`，它可能是任务栈的第一个。
- [x] **步骤 2：打开视频**。`OpenTranslationAsync` 按媒体 ID 找到路径，走 `OpenPlaybackAsync` 现有的流程（离线提示、移动数据询问都照常），会话设 `OpenTranslationPanel = true`，字幕轨 ID 随 Intent 传给 `PlayerActivity`；找不到媒体时提示“找不到源文件”。`MainActivity` 在 `OnCreate`（只在 `savedInstanceState` 为空时）和 `OnNewIntent` 里处理，处理过的 Intent 不再处理第二次。
- [x] **步骤 3：播放页**。
  - 会话的 `OpenTranslationPanel` 为真时不自动播放；影片打开完成后显示“翻译”页。打开期间收到的请求也等到完成后再显示。
  - `OnNewIntent`：同一个视频直接打开“翻译”页，不改播放状态；另一个视频先 `await` 现有的关闭流程，再启动 `MainActivity`。`OnCreate` 时会话不是目标视频的，同样处理。
  - 需要换字幕轨时，等字幕读完（`SubtitleLoadStatus.Ready`）且该轨可选，再调用 `SelectTrack`。
- [x] **步骤 4：检查并提交**：安卓两种包编译 0 警告。

## T06：浏览页状态和任务标记

**目标与验收：** 海报、首页、详情页、最近观看的翻译状态一致并随翻译更新（UX-TRN-13）；顶部有任务标记，点开能看任务并打开（UX-BRW-08、UX-AND-01）；详情页的状态按钮能打开“翻译”页（UX-BRW-06）。

**依赖与已知事实：** 状态的算法在共享代码里，Windows 的接法见 `source/CineGloss.App.Windows/AppServices.cs`：`id => queue.StatusOf(id, choices.Find(id)?.TrackId)`，最近观看另传 `TranslationText.VideoStatus(...)`。

**阅读入口：** `Shell/PageHost.cs`（“同步中”标记的位置和显示条件、浮层）；`Pages/` 下的 `Home/HomePage.cs`、`Library/PosterWallPage.cs`、`Detail/TitleDetailPage.cs`、`Recent/RecentPage.cs`；原型 `pills`、`tasksPop`（参考图 `phone-home-tasks`、`tablet-home-tasks`）。

**Files：**

- Create：`source/CineGloss.Presentation/Library/TranslationStatusCache.cs`、`Shell/TranslationTasksBadge.cs`、`Shell/TranslationTasksPopover.cs`
- Modify：`source/CineGloss.Presentation/Shell/TranslationTasksViewModel.cs`、`AppServices.cs`、`Shell/PageHost.cs`、上面四个页面、`Ui/Controls/CardControls.cs`、`Ui/Controls/NavigationControls.cs`
- Test：`source/tests/CineGloss.Presentation.Tests/Library/TranslationStatusCacheTests.cs`、`source/tests/CineGloss.Presentation.Tests/Shell/TranslationTasksViewModelTests.cs`

**Interfaces：**

- Consumes：`VideoNameText.For`（T04）、`AppServices.OpenTranslationAsync`（T05）
- Produces：
  - `sealed class TranslationStatusCache(TranslationQueue queue, Func<string, VideoTranslationStatus> compute) : IDisposable`，方法 `VideoTranslationStatus Of(string mediaId)`、`void Clear()`
  - `TranslationTasksViewModel` 构造函数增加可选参数 `Func<JobSnapshot, string>? videoName = null`；不传时行为不变
  - `void IBrowserPage.RefreshStatus()`

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`424bd30`）。`CineGloss.Presentation.Tests` 556/556 通过，安卓双包 0 警告。

### 实施步骤

- [x] **步骤 1：状态缓存**。`TranslationStatusCacheTests`：`Queue_change_only_recomputes_that_video`（两个视频各算一次后，其中一个收到队列事件，再查时只有它重算）；`Change_during_compute_is_not_cached`（计算途中收到该视频的事件，结果不留在缓存里）。`AppServices` 用它提供 `Func<string, VideoTranslationStatus>`，并给 `RecentViewModel` 传翻译状态；`ISettingsStore.Changed` 和 `MainActivity.OnStart` 时调用 `Clear()`。
- [x] **步骤 2：任务名**。给 `TranslationTasksViewModel` 加测试 `Uses_the_supplied_video_name`，再加可选参数；安卓传 `VideoNameText`。
- [x] **步骤 3：页面刷新**。`PageHost` 订阅队列，用 `ReloadThrottle` 每秒最多一次调用当前页的 `RefreshStatus()`，规则见 B 节“浏览页”。各页重新取数据后只更新徽标和状态文字；条目集合变了才改走 `Reload()`。最近观看补上“部分翻译”的徽标；第二行的状态文字已由共享代码拼好。
- [x] **步骤 4：任务标记和浮层**。标记进行中时蓝点闪烁，等待为琥珀点，排队为灰点。浮层点外面或按返回关闭，进度条只增不退，任务都结束时自动关闭；点一行先关浮层再打开。没有任务时标记隐藏。
- [x] **步骤 5：详情页**。翻译状态胶囊改为按钮，打开主按钮对应的那个文件；服务器离线或没有可播放的文件时不可点。
- [x] **步骤 6：检查并提交**：`CineGloss.Presentation.Tests` 通过，安卓两种包编译 0 警告。

## T07：集成检查与文档登记

**目标与验收：** 全部任务的改动在最新 `main` 之上作为一个整体通过检查，文档与实现一致，用户必查项通过后合并。

**Files：**

- Create：`docs/tasks/2026-12-24-a3b-translation-background/acceptance.md`、`ui-parity.md`
- Modify：步骤 8 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时重试一次，仍不行就把相关项记为未验证并继续。中途结束时也要做完步骤 6 的恢复，并还原 `device_config`。

**结果：** 已完成（`3a7ce0f`）。见 [acceptance.md](../acceptance.md) 与 [ui-parity.md](../ui-parity.md)；用户合并前必查（步骤 7 第 1 项）待用户确认。

### 实施步骤

- [x] **步骤 1：变基和全量检查**。`git fetch` 后变基到 `origin/main`。解决方案编译 0 警告，`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种包 0 警告。
- [x] **步骤 2：准备设备**。记下两台的通知权限、旋转、Wi-Fi 和移动数据状态，再装自检包，启动 Jellyfin 和假服务，`adb reverse` 8096 和 8099。`cg_ai=set`，地址 `http://127.0.0.1:8099`。原来有真实 Key 的设备，日志必须是 `key_backup=1`，不是就停止这台的自检并修复。视频用 S07E04；它已有真实译文时，用“重新翻译”开始，真实译文不会被覆盖（缓存按模型区分）。
- [x] **步骤 3：过程、记录和导出**（两台）：
  - 翻到第 2 批后控制文件设为 `http500`：展开失败的批次能看到是哪一批和每次失败的原因；恢复 `ok`，等任务结束后点“重试此批”，只重发这一批并成功。
  - 打开“请求与回复”：播放中打开会暂停，关闭后继续；原来暂停的，关闭后仍暂停。三个分页、筛选、“显示其余”、两处切换和复制都可用；横竖切换后仍开着。关掉 Wi-Fi 和移动数据，强制结束应用后重开，仍能查看已翻好批次的记录。
  - `cg_check=privacy`：除安全存储文件外搜不到 Key，请求记录也在搜索范围内。
  - 导出 srt 和 ass 到 `Download`：文件名与共享代码给出的一致，没有多出的扩展名。取回电脑，用 `E:\watch\tmp\deps\ffmpeg\` 里的 `ffmpeg.exe` 各转成 srt，没有错误，条数等于这条轨的条数；再各选一个作外挂字幕，在 Windows 应用里播放并截图，中英文都显示。在保存界面按返回，不出现提示，也没有留下文件。
- [x] **步骤 4：通知和打开**（除注明外两台都做；每批约 10 秒）：
  - 清除权限和标记后点“开始翻译”：出现系统询问，翻译同时开始。选不允许：翻译照常完成，再次开始不再询问。用 `pm grant` 允许后继续下面各项。
  - 按桌面键后，通知的标题、视频名、百分比、进度和排队数正确；两个任务时点“停止翻译”只停当前这个，下一个接着翻。停止后假服务不再收到这个任务的请求。
  - 断网时标题变为“等待网络”、进度保留。K70 打开“只在 Wi-Fi 下翻译”并关掉 Wi-Fi：通知为“等待 Wi-Fi”，“翻译”页的说明符合 UX-AND-39，假服务不再收到请求；恢复 Wi-Fi 后自动继续。
  - 结果通知：完成、有失败批次、`http401`、`http402` 各一次，文字正确；用户停止、正在前台看这个视频时不发；重新开始后旧的消失。
  - 点通知：视频正开着时回到它并显示“翻译”页，`player.activity_created` 不增加；正在看另一个视频时，旧视频的进度已保存、目标视频停在上次的位置且暂停；任务结束后回到桌面，用 `am kill com.cinegloss.app` 结束进程（不用 `am force-stop`，它会清掉通知），再点结果通知也能打开。K70 用移动数据时先出现询问。
  - 系统时限（只在 K70）：时限设为 60000 毫秒，开始翻译后回到桌面。应用不崩溃、进程号不变，日志有 `timeout`，留下“翻译已暂停”；点开后继续，已完成的条目不重新请求。测完立即还原设置并核对。命令被系统拒绝时，改用 `cg_translate=timelimit`，并把“系统真实触发”记为未验证。
  - 从最近任务划掉应用：假服务不再收到请求，没有结果通知；再次打开显示“继续翻译”。
- [x] **步骤 5：浏览页、遗留项和界面对照**：
  - 准备翻译中、部分翻译、已翻译的视频各一个：海报、首页、详情页、最近观看四处一致。翻译进行时停在首页和海报墙各 1 分钟：滚动位置和轮播不跳，图片不闪；翻译时与不翻译时各滑动海报墙 20 次，用 `dumpsys gfxinfo com.cinegloss.app` 比较，掉帧比例增加不超过 5 个百分点。
  - 点任务标记里的任务、点详情页的状态按钮，都按 UX-AND-53 打开。
  - A3a 遗留：`http401` 时设置里的“测试连接”显示 Key 无效的提示；按需显示时点“译”按钮能显示和收起译文。
  - Windows：用隔离的凭据范围和假服务翻译样片。断网无法在后台模拟，等待文字以 T01 的测试为准；截图确认“翻译”页其余部分不变。
  - 与 `tmp/android-ref/` 的 `phone-tr-batch`、`phone-tr-more`、`phone-trace`、`tablet-trace`、`tablet-trace-land`、`phone-home-tasks`、`tablet-home-tasks` 逐项对照，填 `ui-parity.md`。尺寸允许差 1.5 dp，每项最多改两轮。通知由系统绘制，只核对文字。
- [x] **步骤 6：恢复设备**。删除导出的字幕；两台执行 `cg_ai=restore`，原来有真实 Key 的必须是 `key_restored=1`，再确认设置里显示“已配置”；`cg_notify=reset`，把通知权限恢复到步骤 2 记下的状态；恢复旋转、Wi-Fi 和移动数据；装正式包。停止 Jellyfin 和假服务。
- [x] **步骤 7：用户检查**（用户在场，约 8 分钟）。结果写进 `acceptance.md`：
  1. **合并前必查**：在 K70 上用真实 Key 翻译一集没翻过的（没有就用“重新翻译”），开始后回到桌面，下拉通知栏看进度；再翻一集，点一次“停止翻译”；翻完后点结果通知回到视频。通知的样子、文字和操作都顺手。设备上没有 Key 时由用户填写。
  2. 合并后检查：平时用一两天，看系统的电量统计里 CineGloss 的后台耗电是否正常。
  3. 合并后检查：在任意一台上看一次“请求与回复”，内容容易看懂。
- [x] **步骤 8：文档登记**（更新日期行，相对链接能打开，非计划文档不超过 20 KB，超过时按主题拆分）：
  - `acceptance.md`：各项结论、数字和未验证项。
  - `architecture-android-translation.md`：第 3～5 节去掉“尚未实现”，写入 B 节关于通知、入口、导出和状态缓存的决定；第 6 节补时限的模拟方法、假服务的新模式和自检的 Key 暂存。
  - `product-design-android-player.md`：去掉 UX-AND-37、38、53～55 和第 1 节里已实现部分的“尚未实现”。
  - `product-design-android.md`：“尚未实现”的清单里去掉后台翻译标记。
  - `architecture-testing.md`：补新的自检参数。
  - `status.md`：A3 完成情况和验收链接；没做的“合并后检查”写进“未完成”；下一步为 A4。A3a 的“合并后检查”若用户还没答复，保留原条目。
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
  - 合并后清理：确认 PR 已是合并状态（“用户合并”则等用户说已合并）后，`git fetch`，再在原项目根运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a3b`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。执行目录里有后续任务还要用的数据时，先移到共用数据目录；暂时移不走就运行 `git worktree lock --reason "<用途>" E:\watch\tmp\worktrees\android-a3b`，并告诉用户。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，除“同步本地默认分支”外不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在最后一个任务开头变基一次；交付时 PR 显示冲突就再变基一次，重跑集成检查的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
