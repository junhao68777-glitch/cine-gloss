# A3a 翻译实施计划

> 面向未参与本次会话的实施者。写完计划不自动执行；用户要求“按计划执行”后，先读“执行授权”和“执行交接约定”，再从第一个任务连续做到最后一个。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。

**目标：** 两台安卓设备上能用自己的 AI 接口翻译一集并看译文：设置里填接口和 Key，“翻译”页开始和停止，锁屏后继续翻译，断网时等待并自动恢复（Windows 同时改），字幕按双语、只译文、模糊遮挡或按需显示。

**架构：** 翻译规则继续用共享的 `TranslationQueue`。断网等待写在 Core 的 `TranslationJob` 里，宿主只实现 `INetworkStatus`。安卓用 `dataSync` 前台服务保持运行；`PlayerTranslationSession` 随播放会话创建，持有共享的 `PlayerTranslations`、`PlayerReference`、`TranslationPanelViewModel`、`TranslationModelChoice`；安卓界面只负责显示和转发操作。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1；安卓原生控件、Media3 1.11.1；WinUI 3；xUnit。不新增依赖。

**规格：**

- [roadmap-android.md](../../../roadmap/roadmap-android.md) A3 一节的 A3a 表。
- [architecture-android-translation.md](../../../architecture/architecture-android-translation.md) 第 1、2、6 节；[architecture-translation-network.md](../../../architecture/architecture-translation-network.md) 全文。
- [product-design-player-translation.md](../../../product-design/product-design-player-translation.md) UX-TRN-01～08、10～12、21；[product-design-settings.md](../../../product-design/product-design-settings.md) 的“字幕”“AI 翻译”两组。
- [product-design-android-player.md](../../../product-design/product-design-android-player.md) UX-AND-17～19、22、34、35、39、57；[product-design-android.md](../../../product-design/product-design-android.md) 第 3 节（含 UX-AND-56 和与 Windows 的区别表）。
- 原型 [android.html](../../../product-design/prototypes/android.html)：“播放”的“翻译”页和“设置 → AI 翻译”，用户已定稿。
- [requirements-translation.md](../../../requirements/requirements-translation.md) TRN-01、02、08、10、13、14、16～18、20、21、23～25；[requirements.md](../../../requirements/requirements.md) SUB-02、SUB-07、DIC-07。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a3a`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a3a/translation`；基线：`d1fccf0`

**合并方式：** 检查后合并。必查项：用真实服务翻译一集并观看，以及 Windows 拔网线（T06 步骤 6）。合并方法：squash。

**本计划：** `E:\watch\docs\tasks\2026-12-24-a3a-translation\plan\plan.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-24 12:00（UTC+08:00）

**计划状态：** 已完成（2026-12-24，最终代码 SHA `fc76c11`）

## 需要用户在场的两次

执行者无法代做的操作只有下面这些，其余全部由执行者完成。

1. **T01 锁屏试验（约 12 分钟，其中 10 分钟是等待）**：在电脑弹出的管理员确认框点“是”（放行一个测试端口）；执行者说可以后，同时拔掉两台设备的数据线，10 分钟后插回并解锁。
2. **T06 合并前检查（约 10 分钟）**：填真实 API Key、翻译并看一段；拔一次电脑网线；再点一次管理员确认框（删除测试端口）。

## 规格依据

### A. 规划时核实的事实（2026-12-24）

**设备和电脑**

- K70 是安卓 16（HyperOS 3），有 SIM 卡，锁屏有密码；平板 5 是安卓 13，没有 SIM 卡。两台的 Wi-Fi 当时都关着，但有保存过的网络，`svc wifi enable` 可以打开。
- 电脑用有线网，网络类型是“专用”；入站默认要放行。加、删防火墙规则需要管理员权限，执行者的进程没有。
- 电脑装了 sing-box、Tailscale 和 VMware。`GetConnectionProfiles` 里 sing-box 的虚拟网卡（IANA 类型 53）级别是 `InternetAccess`。所以拔掉网线后 `GetInternetConnectionProfile` 可能仍返回这块虚拟网卡，只看它会漏判断网。
- `HttpListener` 监听局域网地址要管理员权限，Kestrel 不用。

**翻译代码**（`source/CineGloss.Core/Translation/`）

- `TranslationQueue` 构造时启动工作循环，一次只跑一个 `TranslationJob`，任务内最多 2 批并发。`EnqueueRetry` 不发 `JobAdded`。没有“停止全部”。
- `TranslationJob.RunAsync` 用 `elapsed` 包住整个运行。`RunSingleBatchAsync` 遇到 `OperationCanceledException` 一律把行标为 `Cancelled`。`doneCues` 里的条目不会再请求，所以行退回 `Waiting` 后只请求缺少的条目。
- `BatchRunner.RunAsync` 用 `attempt - 1 >= MaxRetries`（3）判断放弃；`ChatErrorKind.Network` 和 `Timeout` 都会重试，退避走注入的 `IDelay`。取消时写一条 `TraceOutcome.Cancelled` 记录。
- `SeriesContextPreparer.PrepareWithUsageAsync` 被外部取消时不保存；请求出错时保存一条失败记录并返回 `null`，之后修订就锁定为“无对照表”。
- `HttpChatTransport` 90 秒没有数据算超时，能发到 `http` 地址；清单已允许明文 HTTP，且 `allowBackup=false`。
- 返回格式 `{"items":[{"id":120,"translation":"……","glosses":[{"term":"reach","meaning":"到达"}]}]}`；带参考时每条另有 `source`。换行数和标签必须与原文一致。

**界面代码**

- Windows 的组装在 `CineGloss.App.Windows/AppServices.cs`，播放页的接线在 `Pages/PlayerPage.xaml.cs` 的 `OpenAsync` 一段（建 `PlayerTranslations` 到 `BindModelChoice`）、`UpdateView` 里上报播放位置的一段；首次搜索确认的文案在 `Controls/TranslationPanel.xaml.cs` 的 `StartWithSearchConsentAsync`。
- `SubtitleLine.TranslationBlurred` 已由共享代码给出，安卓还没有使用。`PlayerSubtitles.ListItems` 不含模糊译文，只有 `CurrentLines` 含。
- `PlayerViewModel.Handle(TogglePlay)` 才会调用 `OnManualPause`；锁屏和切走走 `PausePolicy.Pause`，不经过它。
- 安卓的 `SubtitleSizes` 目前用原文字号同时决定译文字号；`SubtitleSettings.TranslationSize` 已有。
- `MainActivity` 和 `PlayerActivity` 在同一个任务栈，都是 `SingleTask`；从播放页启动 `MainActivity` 会销毁播放页。
- `Ui/Controls` 已有 `Dialog`、`TextField`、`PillButton`、`SegmentedControl`、`Toggle`、`PopupMenu`、`SettingsGroup`；没有底部面板和带输入框的对话框。
- `TranslationSettingsViewModel`、`TranslationTasksViewModel`、`TranslationPanelViewModel` 都在 Presentation，可直接用。

**测试服务器**：在 `E:\watch\tmp\worktrees\android-a1a` 运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin` 或 `-Target StopJellyfin`，占 `localhost:8096`。S07E04 有英文 SDH 和中文字幕轨。

### B. 本计划的细化决定

**断网等待**

- 本机地址用 `Uri.IsLoopback` 判断。
- `Sequence` 只在三种状态之间变化时加一。
- 批次因断网退回“等待”时，`Attempt`、`Received` 清零，`Failures` 清空，保留用量和请求记录；重试次数从 0 重新算。
- 剧集背景的请求因 `Network` 或 `Timeout` 失败时，先等 2 秒（走 `IDelay`）再看序号：变过就重新准备；没变照原规则跳过。这样系统报告断网比请求出错晚时，也不会锁定为“无对照表”。
- 等待开始和结束各写一行日志 `translation.wait media=<id> reason=network|wifi|none`。
- Windows 满足下面任一条就算有网络，否则算没有：`GetInternetConnectionProfile` 返回的网卡类型不是 53 或 131（虚拟网卡、隧道）；有一块已连接、类型不是这两种且有默认网关的网卡（只连着局域网、上不了互联网时靠这一条）。同时订阅 `NetworkStatusChanged` 和 `NetworkChange.NetworkAddressChanged`。
- 安卓：默认网络只有 `VPN` 传输类型、没有 Wi-Fi、移动数据、以太网或蓝牙时，算没有网络（VPN 的底层网络已断）。有移动数据且没有 Wi-Fi 和以太网时算“用移动数据”，与 `MeteredNetworkPrompt` 相同。

**后台**

- 服务只跟随 `ActiveJobs`：从空变为非空时启动，变空时停止，不依赖具体事件类型。启动被系统拒绝时写日志，翻译照常进行。
- `onTimeout` 和 `OnTaskRemoved` 的代码随 T01 写好；真机上模拟时限归 A3b，`OnTaskRemoved` 在 T06 检查。
- 本计划的常驻通知只有标题“CineGloss · 正在翻译”和片名，不请求通知权限。进度、停止按钮、权限和结果通知归 A3b。

**界面范围**

- “翻译”页的批次行不能展开，不显示“查看请求与回复”；“更多”菜单只有“重新翻译这条字幕轨”。这些和导出、通知、浏览页状态归 A3b。
- 点“开始翻译”时词典仍在解压：主按钮显示加载状态，就绪或确定不可用后再入队。
- “去设置”打开新的 `AiSettingsActivity`，它复用 `SettingsPage`，返回时直接结束。这样播放页不会被销毁。
- 译文行和“译”按钮按单词的点击规则生效：抬手时触发，不等双击，在画面边缘的忽略区里也有效。点在译文行或按钮范围内时优先于最近的单词。
- 竖屏列表的当前句在两句之间仍显示它的译文行，避免行高跳动；播放中两句之间点开，下一次刷新就恢复模糊。
- 字幕组的“译文字号”和原文字号各自独立，横屏和竖屏列表都生效。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`SelfTest/`、`Lexicon/`、`Translation/`（注明 Core 或 Presentation 的除外）开头的路径，以及 `AppServices.cs`、`MainApplication.cs`，不另注明时都在 `source/CineGloss.App.Android/` 下。
- 共享项目不引用安卓或 Windows API。除 TRN-25 外 Windows 的行为不变。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），与产品设计文档或 B 节不同时以后两者为准。文案逐字照抄；共享 ViewModel 已给出的文案直接用，不在安卓里另写。
- 用到安卓前台服务、网络回调或 WinRT 网络接口时，先查官方文档再写。播放器只在主线程访问；`TranslationQueue.Changed` 来自后台线程，更新界面前切回主线程。
- 日志不写 Key、令牌、请求头、完整地址、服务器地址、设备序列号、IP、字幕内容和查过的单词。自动检查只用假 AI 服务和测试 Key `cg-selftest-key`；真实 Key 只由用户在设备上输入。
- 检查分工照 `AGENTS.md`：命令、日志、截图或测量能判断的由执行者完成；已在原型里定稿的样式由执行者对照截图，不请用户确认。
- 允许写入：执行目录内的 `source/`、`scripts/android/`、`docs/`、`tmp/`。仓库外只有 `E:\watch\tmp\deps\`（依赖脚本的缓存）、`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据、`E:\tools\cinegloss-android\temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的位置、交接约定里的同步和清理除外）；修改 `D:\迅雷云盘` 里的任何文件；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。提交和 PR 不加 AI 署名。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`、`./scripts/Build-Dict.ps1`（预期 `dict: cached`）、`./scripts/android/New-DictAsset.ps1`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个没有加载它的 PowerShell 进程里运行。
  - Windows 测试样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：无新增。测试服务器和样片留在 `android-a1a`、`media-server` 两个已锁定的目录，本计划不搬动。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接。
- 构建命令：
  - 共享和 Windows：`dotnet build source/CineGloss.slnx -c Release`；单个测试项目 `dotnet test --project source/tests/<项目> -c Release --no-build`。
  - 安卓：`dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a3a/official`；自检包加 `-p:CineGlossSelfTest=true` 并改为 `tmp/a3a/selftest`。都要求 0 警告。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；上机检查集中在 T06，只有 T01 因为结论决定做法而提前上机。每项设备检查失败后修复并只重跑这一项。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、移入本计划文件、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布（只有 `v*` 标签触发）。
- 允许的操作：
  - 在全局约束列出的位置读写、删除本计划产生的文件；NuGet、Maven 还原；依赖和词典脚本；用 `t10-switch.ps1` 启停测试服务器；启停本计划的 `Slow-Chat.cs`。
  - 修改完成对应任务所必需的接线文件；原清单外的改动补进该任务的 Files，并在“结果”里用一句话说明原因。
  - 防火墙：加一条名为 `CineGloss Slow-Chat test` 的入站规则，TCP 8099，只对专用网络、只对本地子网；T06 结束时删除。两次都用 `Start-Process pwsh -Verb RunAs` 弹出管理员确认框，由用户点“是”。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input tap`、`swipe`、`text`、`keyevent`（含锁屏、点亮、桌面键）、`settings put system accelerometer_rotation` 和 `user_rotation`、`svc wifi enable|disable`、`svc data enable|disable`、`dumpsys battery unplug|reset`、`dumpsys deviceidle force-idle|unforce`。只用来操作和测量本应用，测完恢复原来的旋转、Wi-Fi、移动数据和电池状态；锁屏密码由用户输入。
  - 在 Windows 上用 `Start-App.ps1 -TestInput` 和 `Invoke-AppWindow.ps1 -ProcessId` 后台操作自己启动的应用，数据目录为执行目录的 `tmp/appdata`。启动前必须设 `$env:CINEGLOSS_CREDENTIAL_SCOPE='a3a-test'`：Windows 的 Key 存在凭据管理器里，不随数据目录隔离，不设会覆盖用户真实的 Key。检查完在应用里清除测试 Key。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。T01 锁屏试验有一台不通过也属于这一类：路线图要求先和用户定办法。
- 等用户点确认框、拔线、解锁不算停下。用户暂时不在时，先做 T02（它不依赖锁屏试验的结论），T03 起要等 T01 有结论。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 小米系统锁屏后冻结进程 | 不改省电策略、不做省电引导、不换后台方案；接受中断，已完成译文保留，解锁后可继续 | T01 步骤 7 实测（`GreezeManager` `FZ`）与 K70 锁屏 1 分钟恢复检查 |
| 请求出错早于系统报告断网 | 不计次数，也不锁定为“无对照表” | T02 测试 `Failure_after_sequence_change_does_not_count`、`Series_context_failure_before_offline_report_is_redone` |
| 断网取消和用户停止同时发生 | 以用户停止为准，立即停止 | T02 测试 `Stop_while_waiting_stops_at_once` |
| Windows 开着代理软件时拔网线 | 识别为没有网络 | T02 步骤 5 的规则；T06 步骤 6 第 2 项 |
| 自检写入的测试接口和 Key 覆盖用户的真实配置 | 不覆盖；检查完恢复 | 安卓：T01 步骤 3 的 `cg_ai` 规则，T06 步骤 6 前恢复；Windows：执行授权里的凭据范围，T06 步骤 5 核对 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `scripts/android/Slow-Chat.cs` | 假 AI 服务：流式返回合格译文，耗时和故障可调，记录请求 | T01 |
| `Translation/TranslationForegroundService.cs`、`Translation/TranslationServiceController.cs` | 前台服务；按队列启停和唤醒锁 | T01、T02 |
| `Playback/PlayerTranslationSession.cs` | 一个播放会话的翻译对象，上报播放位置 | T01 |
| `SelfTest/TranslationSelfTest.cs` | 自检：写入和恢复测试接口，开始和停止翻译 | T01 |
| `source/CineGloss.Core/Abstractions/INetworkStatus.cs` | 网络状态接口和共用的序号实现 | T02 |
| `source/CineGloss.Core/Translation/Queue/NetworkGate.cs` | 由网络状态、设置和接口地址算出是否等待 | T02 |
| `source/CineGloss.App.Windows/Network/WindowsNetworkStatus.cs`、`Translation/AndroidNetworkStatus.cs` | 两端的网络状态来源 | T02 |
| `Pages/Settings/AiSettingsSection.cs`、`Ui/Controls/InputDialog.cs`、`Ui/Controls/ModelMenu.cs` | “AI 翻译”组、输入对话框、模型菜单 | T03 |
| `Player/TranslationLineView.cs` | 译文行：清楚、模糊，以及“译”按钮 | T04 |
| `Player/Translate/`（`TranslatePanelView`、`TranslateSheet`、`TranslateButton`、`SummaryCard`、`BatchRows`、`SelectionBlock`） | “翻译”页及其入口 | T05 |
| `Pages/Settings/AiSettingsActivity.cs` | 从播放页打开的“AI 翻译”设置 | T05 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 队列接入安卓、前台服务、假服务和锁屏结论 | 无 | `Translation/`、`Playback/`、`SelfTest/`、`AppServices.cs`、清单、`scripts/android/`、Core 的 `StopAll` |
| T02 | 断网等待，两端生效 | T01 的服务控制器和组装 | Core 的 `Queue/`、`Running/`、`SeriesContext/`，Presentation 的状态文案，两端网络来源 |
| T03 | “AI 翻译”设置组 | T02 的 `WifiOnly` | `Pages/Settings/`、`Ui/Controls/`、`TranslationSettingsViewModel` |
| T04 | 译文显示和字幕组设置 | T01 的 `PlayerTranslationSession` | `Player/` 的字幕部分、`PlayerSubtitles` |
| T05 | “翻译”页 | T01～T04 | `Player/Translate/`、控制栏、`SubtitlePanel`、`AiSettingsActivity` |
| T06 | 集成检查、文档、PR | T01～T05 | 检查中发现问题的源码、`docs/` |

## T01：接入翻译队列与锁屏试验

**目标与验收：** 自检包能对正在播放的视频开始翻译；亮屏翻译 `Extsub` 到完成无卡死且释放唤醒锁；记录两台设备模拟深度休眠实测结论（用户决定接受小米 `GreezeManager` 锁屏冻结造成的中断，不改省电策略、不做省电引导、不换后台方案）；K70 翻译中锁屏 1 分钟再解锁不崩溃、已完成的译文保留、重试或继续能翻完且不重复请求已完成条目。步骤 8（拔线锁屏 10 分钟）按用户决定取消。

**依赖与已知事实：** 规格依据 A。组装照抄 Windows 的 `AppServices.cs`。

**阅读入口：** `source/CineGloss.App.Windows/AppServices.cs`、`Pages/PlayerPage.xaml.cs`；`Playback/PlayerHost.cs`；`Core/Translation/Requests/TranslationPrompt.cs` 和 `Validation/BatchResponseValidator.cs`（假服务要满足的格式）；`scripts/android/Slow-Proxy.cs`（脚本写法）。

**Files：**

- Create：`scripts/android/Slow-Chat.cs`、`Translation/TranslationForegroundService.cs`、`Translation/TranslationServiceController.cs`、`Playback/PlayerTranslationSession.cs`、`SelfTest/TranslationSelfTest.cs`
- Modify：`source/CineGloss.Core/Translation/Queue/TranslationQueue.cs`（`StopAll` 与 worker 异常日志）、`source/CineGloss.Core/Translation/Queue/TranslationJob.cs`（意外异常结束任务）、`source/CineGloss.Infrastructure/Storage/SqliteTranslationStore.cs`（记录 `SqliteErrorCode`、`SqliteExtendedErrorCode` 与方法名）、`AppServices.cs`、`MainApplication.cs`、`Playback/PlayerHost.cs`、`Home/MainActivity.cs`（自检参数）、`Lexicon/AndroidLexicon.cs`（`WhenSettledAsync`）、`SelfTest/SelfTestDiagnostics.cs`、`AndroidManifest.xml`
- Test：`source/tests/CineGloss.Core.Tests/Translation/TranslationQueueTests.cs`
- 禁止写入：浏览页的翻译状态（`Func<string, VideoTranslationStatus>` 保持现状，归 A3b）

**Interfaces：**

- Consumes：无
- Produces：
  - `void TranslationQueue.StopAll()`
  - `internal sealed class PlayerTranslationSession : IDisposable`，属性 `PlayerTranslations Translations`、`PlayerReference Reference`、`LineTranslationReveal Reveal`、`TranslationPanelViewModel Panel`、`TranslationModelChoice ModelChoice`；方法 `void Attach(PlayerSubtitles subtitles)`、`Task<string?> StartAsync(TranslationJobRequest request, bool? searchDecision)`（等词典就绪再调用 `Panel.Start`，返回提示文字）
  - `PlayerTranslationSession? PlayerHost.Translation`
  - `Task AndroidLexicon.WhenSettledAsync()`：状态离开 `Preparing` 时完成
  - `Slow-Chat.cs` 参数：`--port 8099`、`--batch-seconds <秒>`、`--log <jsonl>`、`--control <json>`；`--report <jsonl> --from <时间> --to <时间>` 只打印统计

**失败与回滚：** 前台服务启动报错时先核对清单里的类型和权限。锁屏试验不通过时，先排除 Wi-Fi 掉线（设备 `dumpsys wifi`）和假服务自身出错，重做一次；仍不通过就按“执行授权”停下，向用户说明是哪台、哪种情况和假服务的记录，给出两个选项：引导用户放开省电限制，或改用第二种后台方案。

**结果：** 已完成（`c458315`）。平板 5（Android 13）深度休眠两批 240 秒请求正常完成；K70（Android 16 / HyperOS 3）被 `GreezeManager`（`fz_timeout=5000`，`FZ uid=10534`）冻结导致中断，用户决定接受中断、不改省电策略、不做省电引导、不换后台方案。亮屏 `Extsub` 短检查两台通过并释放唤醒锁；K70 锁屏 1 分钟不崩溃、保留 `272/572`、解锁继续完成到 `572/572`。已撤回 `busy_timeout`，改为记录 `SqliteErrorCode`/`SqliteExtendedErrorCode` 与方法名，并在意外异常时结束任务（未复现平板 5 的同毫秒异常，原因待查）。额外修改 `SqliteTranslationStore.cs`、`TranslationJob.cs`（修复静默卡死并记录诊断码）。

### 实施步骤

- [x] **步骤 1：`TranslationQueue.StopAll`**。在 `TranslationQueueTests` 加 `StopAll_stops_running_and_queued_jobs_without_starting_the_next`：排两个任务，第一个请求挂起，调用后两个快照都是 `Stopped`，`ActiveJobs` 为空，`transport.Requests.Count` 为 1。实现时先清空 `pending`，再逐个 `RequestStop`。
- [x] **步骤 2：组装和会话**。
  - `AppServices` 按 Windows 注册聊天传输、模型列表、`ConnectionTester`、译文缓存、参考选择、请求记录、剧集背景、`DeepSeekSearchProvider`、`TranslationQueue`、`TranslationTasksViewModel`、`TranslationSettingsViewModel`。词典参数为 `() => AndroidLexicon.Lexicon`。
  - `PlayerHost.BeginAsync` 建 `PlayerTranslationSession`，把三个对象传给 `PlayerSubtitles`，把 `ResultFor` 和 `Glossary` 传给 `PlayerLookup`；`CloseCurrentAsync` 在释放 `PlayerViewModel` 之后释放它。关闭播放不停止翻译。
  - `Attach` 订阅 `CurrentListIndex`：调用 `Panel.SetCurrentCue`；字幕轨变了或序号相差大于 1 时调用 `queue.UpdatePosition`（同 Windows）。引擎的时长变化时调用 `Translations.SetDuration`。
- [x] **步骤 3：自检参数**（只在 `CINEGLOSS_SELFTEST` 下编译）。
  - `cg_ai=set`，配合 `cg_ai_url`、`cg_ai_batch`：先把当前翻译设置存到数据目录的 `selftest-ai.json`，再写入兼容接口、地址、模型 `slow-chat` 和测试 Key。已经存有不是 `cg-selftest-key` 的 Key 时拒绝执行，日志写 `ai.selftest result=refused`。
  - `cg_ai=restore`：恢复保存的设置，删除测试 Key 和这个文件。
  - `cg_translate=start|stop|stopall|status`：作用于当前播放会话；`start` 先等字幕读完。`status` 写任务状态、完成条数和总条数。
  - `CheckPrivacy` 的搜索内容加上 AI Key。
- [x] **步骤 4：前台服务**。
  - 清单加 `FOREGROUND_SERVICE`、`FOREGROUND_SERVICE_DATA_SYNC`、`WAKE_LOCK`、`POST_NOTIFICATIONS`；服务不导出，类型 `dataSync`。
  - 服务：静音渠道，`FOREGROUND_SERVICE_IMMEDIATE`，返回 `NotSticky`；`OnTimeout(int, int)` 先 `StopAll` 再 `StopSelf`；`OnTaskRemoved` 同样处理。
  - `TranslationServiceController` 在 `MainApplication.OnCreate` 里创建，按 B 节启停服务；有活动任务时持有 `PARTIAL_WAKE_LOCK`，没有时释放。
- [x] **步骤 5：`Slow-Chat.cs`**。
  - 用 `#:sdk Microsoft.NET.Sdk.Web`，Kestrel 监听所有网卡。实现 `POST …/chat/completions`（SSE，最后一段带用量）和 `GET …/models`（返回 `slow-chat`、`slow-chat-2`）。
  - 按用户消息的 JSON 区分：有 `items` 的按格式返回译文，保留每条的换行数和标签，并给一个原文里的单词配释义；有 `reference` 时加 `"source":"own"`；有 `title` 没有 `items` 的返回剧集背景和 2 项对照表；其余返回 `OK`。
  - 每批的内容均匀分散在 `--batch-seconds` 里，间隔不超过 20 秒。控制文件 `{"batchSeconds":5,"mode":"ok|http500|truncate"}` 改了立即对新请求生效。
  - 记录每个请求的编号、到达时间、条数、结束时间，以及是正常结束还是对方断开；不记请求内容、请求头和地址。
  - 本机用 `curl` 各请求一次确认格式，再在自检包里翻译 `Extsub`，状态到 `Completed`、没有失败批次。
- [x] **步骤 6：准备锁屏试验**。
  - 两台装自检包，启动 Jellyfin，`adb reverse tcp:8096 tcp:8096`，`svc wifi enable`。
  - 弹出管理员确认框加防火墙规则。用 `adb shell nc -z -w 3 <电脑的有线网地址> 8099` 确认两台都能连到假服务。连不上时检查设备是否和电脑在同一网段；不在时请用户把设备连到同一个 Wi-Fi；仍不通就属于第 3 类停下。
  - `cg_ai=set`，地址用电脑的有线网地址，每批 20 条。播放 S07E04，开始翻译，两台同时进行。按批次数设置 `batchSeconds`，让一次任务至少 45 分钟。
- [x] **步骤 7：模拟深度休眠**（两台，实测 15 分钟）：平板 5（Android 13）两批 240 秒请求正常完成（0 断开）；K70（Android 16 / HyperOS 3）被小米 `GreezeManager`（`fz_timeout=5000`，`FZ uid=10534`）冻结导致 `disconnected=12`。用户决定接受小米锁屏冻结中断，不改省电策略、不做省电引导、不换后台方案；不重跑步骤 7。
- [x] **步骤 8：短检查（替代原拔线锁屏 10 分钟，按用户决定取消拔线测试）**：两台亮屏翻译 `Extsub` 到完成且唤醒锁释放；K70 翻译中锁屏 1 分钟再解锁，不崩溃、保留已完成译文、重试/继续可翻完且不重复请求已完成条目。
- [x] **步骤 9：写回结论**：把两台的结果写进 `architecture-android-translation.md` 第 2 节末段（更新日期行留给 T06）。`cg_translate=stopall`，停止假服务。编译和 `CineGloss.Core.Tests` 通过后提交。

## T02：断网等待

**目标与验收：** TRN-25 的规则在 Core 生效并有测试；两端显示 UX-TRN-21；安卓的“只在 Wi-Fi 下翻译”按 UX-AND-39 生效。现有翻译测试不改断言，全部通过。

**依赖与已知事实：** T01 的组装和 `TranslationServiceController`。规则见架构文档第 1～5 节和 B 节。

**阅读入口：** `Core/Translation/Queue/TranslationJob.cs`（`RunAsync` 到 `RunSingleBatchAsync`）、`Running/BatchRunner.cs`、`SeriesContext/SeriesContextPreparer.cs`；`Presentation/Player/Translation/TranslationPanelViewModel.cs` 的 `Refresh` 和 `BuildQueue`、`Presentation/Shell/TranslationTasksViewModel.cs`；`tests/Shared/TranslationFakes.cs`。

**Files：**

- Create：`source/CineGloss.Core/Abstractions/INetworkStatus.cs`、`source/CineGloss.Core/Translation/Queue/NetworkGate.cs`、`source/CineGloss.App.Windows/Network/WindowsNetworkStatus.cs`、`Translation/AndroidNetworkStatus.cs`
- Modify：上面阅读入口列出的 Core 和 Presentation 文件；`Core/Translation/Running/BatchWork.cs`、`Queue/TranslationSnapshots.cs`、`Queue/TranslationQueue.cs`、`Core/Abstractions/AppSettings.cs`；两端的 `AppServices.cs`；Windows 的 `Pages/PlayerPage.xaml.cs`（圆点颜色）；`Translation/TranslationServiceController.cs`
- Test：Create `source/tests/CineGloss.Core.Tests/Translation/TranslationNetworkWaitTests.cs`；Modify `source/tests/Shared/TranslationFakes.cs`、`TranslationPanelViewModelTests.cs`、`TranslationTasksViewModelTests.cs`

**Interfaces：**

- Consumes：T01 的 `TranslationServiceController`
- Produces：

```csharp
public enum NetworkConnection { None, Cellular, Other }
public readonly record struct NetworkState(NetworkConnection Connection, long Sequence);
public interface INetworkStatus { NetworkState Current { get; } event EventHandler? Changed; }
public sealed class NetworkStatusTracker(NetworkConnection initial) : INetworkStatus // Report(NetworkConnection)：状态不同才加序号并发事件
public enum TranslationWait { None, Network, WiFi }
// JobSnapshot：public TranslationWait Wait { get; init; }
// TranslationSettings：public bool WifiOnly { get; init; }  默认 false
// TranslationQueue 构造函数末尾：INetworkStatus? network = null（null 时从不等待）
// BatchOutcome：public sealed record Interrupted : BatchOutcome;
// ControlDot 增加 Waiting
```

  测试用 `FakeNetworkStatus`，方法 `Set(NetworkConnection)`。

**失败与回滚：** 修复后重跑本任务检查。现有测试失败时改实现，不改断言。

**结果：** 已完成（`77f6f87`）。Core 断网等待、两端网络状态来源与 Presentation 状态文案均已实现，`Core.Tests`（516/516）、`Presentation.Tests`（533/533）与两端构建 0 警告通过。

### 实施步骤

- [x] **步骤 1：写 `TranslationNetworkWaitTests`**，每个测试的关键断言如下。

| 测试 | 关键断言 |
| --- | --- |
| `Starting_offline_waits_without_sending` | `Wait == Network`，任务在 `ActiveJobs` 里，`Requests` 为空；恢复后到 `Completed` |
| `Offline_during_receive_returns_batches_to_waiting` | 断网后批次都是 `Waiting`，`JobState.Running` 不变，请求记录为 `Cancelled`；恢复后完成，每批 `Attempt == 1`、`Failures` 为空，已收下的条目不再请求 |
| `Offline_during_backoff_does_not_count` | 第一次请求返回 `Network` 错误，退避时断网；恢复后再连续失败 3 次仍会继续重试第 4 次 |
| `Failure_after_sequence_change_does_not_count` | 请求途中断网又恢复，随后抛 `Network` 错误：批次回到 `Waiting` 并立即重发，`Failures` 为空 |
| `Offline_while_preparing_context_restarts_preparation` | 恢复后重新请求背景，修订带对照表，`ContextState.Ready` |
| `Series_context_failure_before_offline_report_is_redone` | 背景请求先报 `Network` 错误，2 秒等待期间断网；恢复后重新准备并得到对照表 |
| `Stop_while_waiting_stops_at_once` | `Stopped`，`Wait == None`，批次为 `Cancelled` |
| `Wifi_only_waits_on_cellular_and_resumes_when_turned_off` | `Wait == WiFi`；关掉设置后继续 |
| `Service_unreachable_while_online_fails_after_three_retries` | 共 4 次请求后 `CompletedWithFailures`，`Wait` 始终为 `None` |
| `Loopback_address_never_waits` | `localhost`、`127.0.0.1`、`[::1]` 在断网时都照常完成 |
| `Waiting_time_is_not_counted_and_resume_uses_current_position` | 等待期间 `Elapsed` 不增加；等待时调用 `UpdatePosition`，恢复后第一个请求是新位置所在的批次 |

- [x] **步骤 2：实现 Core**。
  - `NetworkGate` 由网络状态、实时的 `WifiOnly` 和任务的接口地址算出 `TranslationWait`，网络或设置变化时通知。
  - 任务的每一段可中断工作（准备背景、执行批次）用一个单独的取消源，它连到任务的取消令牌，需要等待时由 `NetworkGate` 取消。取消后等在途批次都退出，再把快照的 `Wait` 设上、停表、写日志、发 `JobState` 通知；条件解除后清除并继续。
  - 只有任务自己的令牌没有取消时，才按“等待”处理被取消的批次；否则按用户停止或配置错误处理。
  - `BatchRunner` 在发出请求前记下序号；`Network` 或 `Timeout` 失败时序号变过，就把这次记录写成 `Cancelled` 并返回 `Interrupted`，不报告失败。
  - 任务到了配置检查、缓存命中检查之后才开始等待：没配置或已翻译完时，断网也立即得到结果。
- [x] **步骤 3：状态文案**。`TranslationPanelViewModel`、`TranslationTasksViewModel` 按 UX-TRN-21 和 UX-AND-39 显示；Wi-Fi 的写法把“等待网络”换成“等待 Wi-Fi”。各加一个测试：`Waiting_for_network_shows_amber_status`（标题、说明、`ControlButtonText == "等待网络 50%"`、`Dot == Waiting`、`StatusStyle == "warn"`、主按钮仍是“停止翻译”），`Waiting_job_changes_badge_and_row`（`BadgeText == "等待网络"`，行为“等待网络 · 50%”）。
- [x] **步骤 4：安卓来源**。`AndroidNetworkStatus` 用 `RegisterDefaultNetworkCallback`，处理 `OnAvailable`、`OnCapabilitiesChanged`、`OnLost`、`OnBlockedStatusChanged`，判断规则见 B 节；初始值同步读一次。`TranslationServiceController` 在当前任务等待时释放唤醒锁，恢复时重新持有，服务不停。
- [x] **步骤 5：Windows 来源**。`WindowsNetworkStatus` 按 B 节判断；状态变化时写日志 `network.state value=none|other`。圆点 `Waiting` 用 `CgWarningBrush`，不闪烁；顶栏任务标记等待时不闪烁。
- [x] **步骤 6：检查并提交**。解决方案和安卓两种包编译 0 警告；`CineGloss.Core.Tests`、`CineGloss.Presentation.Tests` 全部通过。

## T03：设置“AI 翻译”组

**目标与验收：** 设置里有“AI 翻译”组的全部项（TRN-01、TRN-20、TRN-21），输入方式按 UX-AND-56，测试连接能区分成功和常见错误，Key 只存在系统安全存储里（TRN-02）。

**依赖与已知事实：** T02 的 `WifiOnly`；规则都在 `TranslationSettingsViewModel`。

**阅读入口：** 原型“设置 → AI 翻译”；`Pages/Settings/SettingsPage.cs`、`Ui/Controls/SettingsControls.cs`、`OverlayControls.cs`；连接服务器页的键盘处理（UX-AND-06 的现有实现）；`Presentation/Settings/TranslationSettingsViewModel.cs`、`TranslationModelOptions`。

**Files：**

- Create：`Pages/Settings/AiSettingsSection.cs`、`Ui/Controls/InputDialog.cs`、`Ui/Controls/ModelMenu.cs`
- Modify：`Pages/Settings/SettingsPage.cs`、`Ui/Controls/SettingsControls.cs`（值加右箭头的行、小节标题、折叠）、`source/CineGloss.Presentation/Settings/TranslationSettingsViewModel.cs`（`WifiOnly` 属性）、`Home/MainActivity.cs`（`cg_page=settings-ai`）
- 禁止写入：`TranslationSettingsViewModel` 现有属性的行为

**Interfaces：**

- Consumes：`TranslationSettings.WifiOnly`
- Produces：
  - `SettingsPage` 构造参数增加 `Action? exit = null`：不为空时，手机上组内的返回调用它，不回分组列表；组名键 `"ai"`
  - `InputDialog(Context)`：`Show(string title, string value, string hint, InputKind kind, Action<string> save, Action? clear = null)`，`InputKind { Text, Url, Number, Secret }`；`save` 之外的关闭方式都不改值
  - `ModelMenu`：`Show(View anchor, IReadOnlyList<string> models, string current, string? note, Action<string> pick)`，底部带输入框和“使用”

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`7d1a238`）。`InputDialog`、`ModelMenu`、`AiSettingsSection` 与 `SettingsPage` 接入已完成，`Presentation.Tests`（533/533）与安卓两种包 0 警告通过。对话框按 UX-AND-56；`Secret` 用密码输入类型，关闭输入法联想和自动填充，打开时总是空的，有值时左下角显示“清除”。返回手势先关对话框。
- [x] **步骤 2：`AiSettingsSection`**。小节和文案照原型：接口（服务、接口地址、API Key、测试连接）、模型（模型名、思考强度、上下文长度、最大输出）、批次（默认折叠）、剧集背景、网络、请求记录（只显示大小）。API Key 的说明为“加密保存在这台设备上，卸载后清除”。换服务后整组按 ViewModel 的新值重画。地址不合格时对话框不关闭，在输入框下显示 `BaseUrlError`。
- [x] **步骤 3：接入 `SettingsPage`**：分组排在“查词”和“媒体库”之间，图标 `ic_spark`，手机上的说明照原型。
- [x] **步骤 4：检查并提交**：安卓两种包编译 0 警告，`CineGloss.Presentation.Tests` 通过。界面在 T06 检查。

## T04：译文显示

**目标与验收：** 横屏和竖屏按 SUB-02、SUB-07 显示译文；点模糊译文变清楚，换句后恢复（UX-AND-22、34、35）；字幕组有和译文相关的设置；释义卡显示本句释义（DIC-07、TRN-17）；锁屏引起的暂停不显示译文。

**依赖与已知事实：** T01 已把翻译对象传给 `PlayerSubtitles` 和 `PlayerLookup`，双语和本句释义由共享代码给出。

**阅读入口：** `Player/SubtitleOverlay.cs`、`SubtitleList.cs`、`SubtitleSizes.cs`、`GestureLayer.cs`、`WordTapResolver.cs`；`Presentation/Player/Subtitles/PlayerSubtitles.cs` 的 `RefreshCurrentLines`、`PresentCue`；原型的模糊数值（CSS `blur()`）。

**Files：**

- Create：`Player/TranslationLineView.cs`
- Modify：上面列出的安卓文件；`Player/PlayerActivity.cs`、`Pages/Settings/SubtitleSettingsSection.cs`；`source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`、`source/CineGloss.Presentation/Player/PlayerViewModel.cs`
- Test：`source/tests/CineGloss.Presentation.Tests/Player/PlayerSubtitlesTranslationTests.cs`

**Interfaces：**

- Consumes：`PlayerHost.Translation`
- Produces：
  - `SubtitleLine? PlayerSubtitles.CurrentListLine`（可观察）：`CurrentListIndex` 那一句，允许模糊和显示；没有字幕时为 `null`
  - `bool PlayerSubtitles.UsesOnDemandButton`：只显示原文、设置为按需显示、不是中文字幕轨
  - `void PlayerViewModel.ToggleTranslation(int cueIndex)`：显示或隐藏指定句的译文，需要时弹提示
  - `SubtitleSizes.Landscape`、`ListCurrent`、`ListOther` 改为分别接收原文字号和译文字号
  - `GestureLayer` 增加参数 `Func<float, float, int?>? translationAt`、`Action<int>? onTranslationTap`

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`0ee6954`）。`TranslationLineView`、横竖屏译文显示、模糊遮挡与按需“译”按钮、字幕组译文设置已完成，`Presentation.Tests`（535/535）与安卓两种包 0 警告通过。

### 实施步骤

- [x] **步骤 1：共享部分**。先写两个测试：`Current_list_line_keeps_blurred_translation_between_cues`（两句之间 `CurrentLines` 为空，`CurrentListLine.TranslationBlurred` 为真），`Toggling_a_cue_reveals_only_that_cue_until_it_ends`（点开后变清楚，进入下一句后下一句是模糊的）。再实现上面三个成员；现有的 `ToggleLineTranslation()` 行为不变。
- [x] **步骤 2：`TranslationLineView`**。模糊用 `RenderEffect.CreateBlurEffect`，半径取原型数值：画面上 7，列表里 6。无障碍描述为“译文已遮挡，点一下显示”，不读出内容。“译”按钮的样式照原型，点击范围 48×48。
- [x] **步骤 3：横屏**。`SubtitleOverlay` 用 `TranslationLineView` 画译文，`UsesOnDemandButton` 为真时在原文右侧放“译”按钮，两行原文时垂直居中，按钮不改变原文的居中位置。点击按 B 节优先级处理。
- [x] **步骤 4：竖屏列表**。当前行用 `CurrentListLine`，其他行照旧只列原文；点译文行或“译”按钮不跳句、不查词。画面上的竖屏字幕仍只显示原文。
- [x] **步骤 5：字幕组设置**：加“译文字号”“原文模式下的译文”（模糊遮挡 / 按需显示，说明用安卓的写法）、“手动暂停时自动显示译文”，顺序和说明照原型。
- [x] **步骤 6：检查并提交**：`CineGloss.Presentation.Tests` 通过，安卓两种包编译 0 警告。

## T05：“翻译”页

**目标与验收：** 横屏面板和竖屏底部页都能开始、停止、继续、重试失败的批次和重新翻译，能换字幕轨、参考译文、模型和思考强度，能看剧集背景、批次和后台任务（UX-AND-17、18、57，UX-TRN-01～08、10～12）。

**依赖与已知事实：** 状态、文案和规则都来自 `TranslationPanelViewModel`、`PlayerReference`、`TranslationModelChoice`、`PlayerSubtitles.TrackItems`；安卓只画界面。

**阅读入口：** 原型“播放”里 `tr=` 的各状态；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs`（各字段怎么用、搜索确认和重新翻译的文案）；`Player/SubtitlePanel.cs`、`PortraitControls.cs`、`LandscapeControls.cs`、`LookupCardHost.cs`（底部升起和下划关闭的现有写法）。

**Files：**

- Create：`Player/Translate/` 下的 `TranslatePanelView.cs`、`TranslateSheet.cs`、`TranslateButton.cs`、`SummaryCard.cs`、`BatchRows.cs`、`SelectionBlock.cs`；`Pages/Settings/AiSettingsActivity.cs`
- Modify：`Player/SubtitlePanel.cs`、`PortraitControls.cs`、`LandscapeControls.cs`、`PlayerActivity.cs`、`Ui/Theme/`、`Ui/Controls/`；缺少的图标（`ic_more`）
- 禁止写入：批次展开详情、“请求与回复”、导出、通知权限、浏览页

**Interfaces：**

- Consumes：`PlayerTranslationSession`（T01）、`ModelMenu` 和 `SettingsPage` 的 `exit`（T03）
- Produces：`TranslatePanelView(Context, PlayerTranslationSession, PlayerSubtitles, bool tablet)`，横竖屏共用同一个视图；`PlayerActivity.ShowTranslatePage()`，供 A3b 从通知打开

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成（`81286a7`）。`TranslateButton`、`TranslatePanelView`、`TranslateSheet`、`SummaryCard`、`BatchRows`、`SelectionBlock`、`AiSettingsActivity` 与双标签 `SubtitlePanel` 均已实现并完成真机截图核对。

### 实施步骤

- [x] **步骤 1：入口和容器**。
  - `TranslateButton` 显示 `ControlButtonText` 和圆点：进行中闪烁，等待为琥珀色不闪烁。横屏放在控制栏原型所示的位置，竖屏放在底部按钮行右侧现在的空位；字幕没读完时不可点（UX-AND-20）。
  - `SubtitlePanel` 改为“字幕”“翻译”两个标签页，各自保留滚动位置。横屏点翻译按钮打开面板并切到“翻译”。
  - 竖屏用 `TranslateSheet`，高度为屏幕的 88%，可下划、点遮罩或返回关闭，打开时继续播放。横竖切换时，打开着的“翻译”页在另一种布局里继续打开。
- [x] **步骤 2：页面内容**。顺序照原型：未配置提示、字幕轨、参考译文和说明、模型和思考强度、状态和百分比、分段进度条（含播放位置）、四格数字、剧集背景、批次和筛选、后台任务。ViewModel 一次刷新会连发多个通知，合并到下一帧只画一次；批次行按编号复用，不整表重建。剧情背景默认模糊，点一下显示。
- [x] **步骤 3：操作**。主按钮和“更多”固定在底部。开始、继续先查 `NeedsSearchConsent`，需要时弹确认，文案同 Windows；拒绝时照常翻译但不搜索。重新翻译先弹 `RetranslateConfirmText`。所有开始都走 `PlayerTranslationSession.StartAsync`。换模型、换参考和停止后的提示用播放页现有的提示条。
- [x] **步骤 4：“去设置”**。`AiSettingsActivity` 只显示“AI 翻译”组，不导出；手机竖屏，平板跟随系统。关闭后“翻译”页仍打开，在 `OnStart` 调用 `Panel.Refresh()`，主按钮立即可用。
- [x] **步骤 5：检查并提交**：安卓两种包编译 0 警告，`CineGloss.Presentation.Tests` 通过。

## T06：集成检查与文档登记

**目标与验收：** 全部任务的改动在最新 `main` 之上作为一个整体通过检查，文档与实现一致，用户必查项通过后合并。

**Files：**

- Create：`docs/tasks/2026-12-24-a3a-translation/acceptance.md`、`ui-parity.md`
- Modify：步骤 7 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时重试一次，仍不行就把相关项记为未验证并继续。中途结束时，也要恢复设备的 Wi-Fi、移动数据、电池状态和测试配置，并删除防火墙规则。

**结果：** 已完成（`0886a69`、`d643dcf`、`fc76c11`，合并为 `c42b250`）。集成检查和两项合并前必查通过，见 [验收记录](../acceptance.md)；从最近任务划掉应用未单独验证（验收只做了强制结束进程），随 A3b 补测。

### 实施步骤

- [x] **步骤 1：变基和全量检查**。`git fetch` 后变基到 `origin/main`。解决方案编译 0 警告，`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种包 0 警告。两台装自检包，启动 Jellyfin 和假服务，`adb reverse` 8096 和 8099。
- [x] **步骤 2：翻译流程**（两台，S07E04，假服务经 `http://127.0.0.1:8099`，每批约 5 秒）：
  - 没有 Key 时主按钮不可点；点“去设置”，填测试 Key 后返回，仍在“翻译”页且主按钮可用；视频没有重新打开。
  - 开始后 1 秒内出现第一批状态，先生成剧集背景，从播放位置开始。翻到一半停止，再继续：假服务记录里已完成的条目不再请求。
  - 控制文件设为 `http500`，出现失败批次后恢复 `ok`，点“重试失败的批次”完成。
  - 重新翻译途中仍显示旧译文；停止后旧译文还在（TRN-08）。
  - 换到另一条英文字幕轨显示未翻译，换回仍为已翻译；换参考译文和模型的提示正确，翻译进行中不能改。
  - 退出播放页后翻译继续；从最近任务划掉应用后，假服务不再收到请求，再次启动不自动继续。
- [x] **步骤 3：断网**（两台，假服务改用电脑的有线网地址，每批约 30 秒）：
  - 翻到一半关闭 Wi-Fi 和移动数据 2 分钟再恢复。10 秒内显示“等待网络”，恢复后不操作就翻完，没有失败批次，断网前完成的批次没有再请求。
  - 断网期间点“停止翻译”立即停止；断网时点“开始翻译”直接等待。
  - K70 打开“只在 Wi-Fi 下翻译”，只关 Wi-Fi：显示“等待 Wi-Fi”；关掉这个设置后离开等待。
- [x] **步骤 4：显示和设置**（两台，横屏和竖屏）：
  - 双语、只译文、模糊、按需四种显示；点模糊译文变清楚，再点恢复，换句后重新模糊；点“译”同理。点单词仍能查词，卡片里有本句释义。
  - 打开“手动暂停时自动显示译文”：点暂停会显示；播放中按桌面键再回来，译文仍是模糊的。测完恢复默认。
  - “AI 翻译”组每一项改一次，重启后保留；数字越界时按规则收回；测试连接成功和 Key 错误（控制文件或停掉假服务）各看一次。
  - `cg_check=privacy`：除安全存储文件外都搜不到 Key。
  - 截图和 `tmp/android-ref/` 的 A3 参考图逐项对照填 `ui-parity.md`，尺寸允许差 1.5 dp，每项最多改两轮。A3b 的内容写“不适用（A3b）”。
- [x] **步骤 5：Windows**。按执行授权设好凭据范围，`Start-App.ps1 -TestInput` 打开样片，先确认 AI 设置里显示未配置 Key（不是就停止填写并检查范围），再填测试 Key，用假服务翻译一次到完成，截图确认面板和控制栏与改动前一致；回归 S07E04 在两台安卓上播放 1 分钟、查词 20 次命中、横竖切换 5 次不重新打开。
- [x] **步骤 6：用户检查**（用户在场，约 10 分钟）。先对两台执行 `cg_ai=restore`，再装正式包；Windows 应用沿用步骤 5 的凭据范围，用假服务（电脑的有线网地址，每批约 30 秒）开始翻译，并在后台记录日志；第 2 项做完后清除测试 Key。结果写进 `acceptance.md`：
  1. **合并前必查**：在一台设备上填真实 API Key，完整翻译一集并看几分钟。译文显示、模糊和点开的手感、“翻译”页的操作都顺手。
  2. **合并前必查**：执行者说可以后，拔掉电脑网线 1 分钟再插回。执行者事后看日志：`translation.wait` 依次为 `network`、`none`，没有失败批次，任务完成。
  3. 合并后检查：另一台设备上看一段双语字幕，字号和行距合适。

  最后请用户点一次管理员确认框删除防火墙规则，用 `Get-NetFirewallRule` 确认已经没有。
- [x] **步骤 7：文档登记**（更新日期行，相对链接能打开，非计划文档不超过 20 KB，超过时按主题拆分）：
  - `acceptance.md`：各项结论、数字和未验证项。
  - `architecture-translation-network.md`：去掉“尚未实现”，补 B 节的断网细化决定（Windows 的虚拟网卡规则、安卓的 VPN 规则、剧集背景的 2 秒复查）。
  - `architecture-android-translation.md`：第 1、2 节和第 6 节的假服务改为已实现，第 3～5 节保留“目标规则，尚未实现”。
  - `architecture-translation.md`：失败分类一节链接断网规则；`architecture-testing.md`：补假服务和新的自检参数。
  - `product-design-player-translation.md` UX-TRN-21、`product-design-android.md` UX-AND-56 和分组说明、`product-design-android-player.md` 第 3、4 节：去掉已实现部分的“尚未实现”，A3b 的条目保留。
  - `status.md`：A3a 完成情况和验收链接，没做的“合并后检查”写进“未完成”，下一步为 A3b。
- [x] **步骤 8：交付**。停止 Jellyfin 和假服务；设备保留正式包，恢复旋转、Wi-Fi 和移动数据的原状态。勾选本步，把“计划状态”改为已完成并提交，推送分支，开草稿 PR；描述写做了什么、对应的需求编号、实际验证了什么、哪些未验证。用户还没检查时先做步骤 7、8，PR 保持草稿。
- **步骤 9：合并与清理**（不设复选框，是否完成以 PR 状态为准）：两个必查项通过后，按“执行交接约定”的“合并”和“合并后清理”处理，再把结果和没做的“合并后检查”告诉用户。等待期间保留执行目录和构建产物供返工。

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
  - 合并后清理：确认 PR 已是合并状态（“用户合并”则等用户说已合并）后，`git fetch`，再在原项目根运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a3a`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。执行目录里有后续任务还要用的数据时，先移到共用数据目录；暂时移不走就运行 `git worktree lock --reason "<用途>" E:\watch\tmp\worktrees\android-a3a`，并告诉用户。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，除“同步本地默认分支”外不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在最后一个任务开头变基一次；交付时 PR 显示冲突就再变基一次，重跑集成检查的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
