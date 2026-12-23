# A2a 看字幕实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 在两台安卓设备上播放 Jellyfin 和 Emby 影片时能看字幕：点播放立即进入播放页；边播边读字幕，断线后能重读；横屏叠加显示，竖屏列表跟随；句子条、跳句、单句循环、双击两侧；播放和字幕两组设置。

**架构：** 字幕的读取、选轨、时间线和导航直接复用 Presentation 的 `PlayerSubtitles`，共享代码只补重读、失败原因、自动重试、轨道明细和三个设置项。`PlayerHost` 负责组装，并在引擎打开完成之前就给出会话。`Media3PlaybackEngine` 负责时间起点换算、循环和“能否跳转”。界面全在 `App.Android/Player`，一个文件一种控件，由 `PlayerActivity` 接线。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1（`E:\tools\cinegloss-android`）；`Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1；`Xamarin.AndroidX.RecyclerView`（已引用）；Jellyfin 12.4.0、Emby 4.10.3.0；FFmpeg 9.1 和 MKVToolNix（只用来做样片）。不新增依赖。

**规格：**

- [roadmap-android.md](../../../roadmap/roadmap-android.md) 第 1 节“A2 字幕与查词”的 A2a 表。
- [product-design-android-player.md](../../../product-design/product-design-android-player.md)：UX-AND-13～UX-AND-16、UX-AND-19、UX-AND-20、UX-AND-24、UX-AND-30、UX-AND-46～UX-AND-49、UX-AND-51 和字号表；原型 [android.html](../../../product-design/prototypes/android.html) 的“播放”和“设置”。
- [product-design-android.md](../../../product-design/product-design-android.md) 第 3 节（UX-AND-44、UX-AND-50 和区别表）。
- [product-design-player.md](../../../product-design/product-design-player.md) UX-PLY-04、UX-PLY-06、UX-SUB-01～UX-SUB-04、UX-SUB-13、UX-SUB-15。
- [architecture-android.md](../../../architecture/architecture-android.md) 第 4.3、5、6 节。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a2a`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a2a/subtitles`；基线：`d7cf818`

**本计划：** `E:\watch\docs\tasks\2026-12-23-a2a-subtitles\plan\plan.md`（合并到 `main` 后）；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-23 18:41（UTC+08:00）

**计划状态：** 已完成（2026-12-23，`6523c2b`）

## 开始前用户要做的事

1. 本计划和 A2 的设计文档已合并到 `main`。执行者开始时检查 `origin/main` 里有本文件和 `docs/product-design/product-design-android-player.md`，没有就按第 3 类停下。
2. 保留 `E:\watch\tmp\worktrees\android-a1a` 和 `E:\watch\tmp\worktrees\media-server`：测试服务器的数据和程序在里面。不要对它们运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接，这条命令会顺着链接删掉片源。
3. 防火墙规则“CineGloss test servers 8096”还在。没有它就不启动 Emby，Emby 的检查记为未验证。
4. 两台设备用 USB 接到电脑，亮屏、解锁、插电。E 盘至少留 6 GB。
5. T08 的用户检查时段在场，约 40 分钟。登录已失效时由用户在设备上重新登录，执行者不接触密码。

## 规格依据

### A. 规划时核实的事实（2026-12-23）

**共享代码**

- `PlayerSubtitles`（`source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`）：构造参数见源码，`translations`、`reveal`、`reference` 可以不传。界面要用的属性：`Status`（`Loading`、`Ready`、`NoCandidates`、`Failed`）、`LoadProgress`、`TrackItems`、`Mode`、`EffectiveMode`、`IsDisplayOnly`、`CurrentLines`、`ListItems`、`CurrentListIndex`、`Timeline`、`HasCues`、`IsLooping`、`Position`。`Start()` 只生效一次，现在没有重读入口。
- `CurrentListIndex` 是“当前参考句”：两句之间仍指向上一句。`CurrentLines` 在两句之间为空。
- `PlayerViewModel` 已有 `Handle(InputCommand)`（`PreviousCue`、`NextCue`、`ToggleCueLoop`、`SeekBack`、`SeekForward`，`Amount` 是秒数）、`JumpToCue(int)`、`SelectSubtitleTrack`、`SetSubtitleMode`、`HasCues`、`Toast`。没有字幕时跳句和循环会提示“没有可用的字幕”。`SeekTo` 会关闭单句循环。
- `CueStripWindow.Build(cues, now, HalfSpan)` 返回各段的起止比例和是否当前句。
- `ServerSubtitleSource` 把外挂字幕列表和下载失败缓存在实例里，用同一个实例重读只会得到同样的失败。
- `HttpRangeStream` 每次请求 1 MB，请求头是有终点的 `Range: bytes=a-b`；ExoPlayer 的请求是没有终点的 `bytes=a-`。测试代理靠这一点区分字幕读取和视频读取。读取超时抛 `OperationCanceledException`，而传入的取消令牌并没有取消。
- `JsonSettingsStore.Normalize` 对每个枚举设置做 `Enum.IsDefined` 检查，不合法时改回默认值。
- `SettingsViewModel` 的构造需要 `IAudioDeviceCatalog`，安卓没有，所以安卓设置页直接用 `ISettingsStore`。

**安卓现状**

- `Media3PlaybackEngine.SetLoop` 是空方法；`IsBuffering` 在首次就绪之前就会为真；`StreamFailed` 在首次打开失败时也会为真。`ServerReconnectMonitor.Update` 见到缓冲持续 5 秒或 `StreamFailed` 就进入重连。
- `AppServices.OpenPlaybackAsync` 先等 `host.OpenAsync` 完成再启动 `PlayerActivity`。`PlayerHost.OpenAsync` 在等待打开之前已经设好 `Current`、`Engine`、`Session`。
- `PlayerActivity` 的控制栏给句子条留了 24 dp 空位；`LandscapeControls`、`PortraitControls` 是两套布局；`ShowMenu` 用 `PopupWindow` 显示 `Ui/Controls.PopupMenu`。
- `source/CineGloss.slnx` 不含安卓项目，Windows 构建不需要安卓工作负载。
- 图标已有 `ic_previous`、`ic_next`、`ic_loop`、`ic_cc`；`Palette` 已有 `Translation`、`AccentSoft`、`FaintText`。

**Media3 1.11.1**（读源码和绑定得到）

- `MatroskaExtractor` 用“簇时间 + 块时间”作时间，不减首个簇的时间；`MatroskaSubtitleReader` 会减。两者的差就是首个簇的时间。
- 没有 `Cues` 的 MKV 报告为不可跳转，`ProgressiveMediaPeriod` 把任何跳转都当成跳到 0。`IPlayer.IsCurrentMediaItemSeekable` 可以判断。
- 按位置触发：`player.CreateMessage(target)`，再 `SetLooper(Looper.MainLooper)`、`SetPosition(毫秒)`、`SetDeleteAfterDelivery(false)`、`Send()`；`Cancel()` 取消。绑定里都有这些成员，`target` 实现 `PlayerMessage.ITarget`。跳转默认是精确的。

**测试服务器和片源**

- 启动、切换服务器：在 `E:\watch\tmp\worktrees\android-a1a` 目录下运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin`、`-Target Emby` 或 `-Target StopJellyfin`。它只停自己启动过的进程，并在启动 Emby 前检查防火墙规则。Jellyfin 已在运行时要先 `-Target StopJellyfin` 再启动。脚本不能单独停 Emby，切到 Jellyfin 时会停掉它。两台轮流占用 `localhost:8096`。
- Jellyfin 的电影库指向 `E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\`，剧集库和 Emby 的“A1 Shows”指向同级的 `a1-emby-shows\`。放进新文件后触发 Jellyfin 扫描：Jellyfin 停止时新建 `jellyfin-wizard\config\ScheduledTasks\7738148f-fcd0-7979-c7ce-b148e06b3aed.js`，内容 `[{"Type":"StartupTrigger"}]`，启动后日志出现“扫描媒体库 Completed”再删除它。
- 真实片源：《权力的游戏》S07E04（7.4 GB，只读）有英文轨 2 条（371 条；SDH 572 条）、中文轨 3 条（各 473 条）、未标明语言的 1 条（382 条），起始时间约为 0。
- 自检包已有 `cg_play`、`cg_episode`、`cg_audio`；`cg_play` 按片名子串匹配。Jellyfin 会把 `CineGloss Sample …` 开头的片名认错，所以新样片用独特的首词。

### B. 本计划的细化决定

- **打开影片**：`PlayerHost.BeginAsync(session)` 建好引擎和 `PlayerViewModel` 后就完成，打开放在 `Opening` 任务里继续。`PlayerActivity` 随即启动。打开中点返回等于关闭：取消打开，释放播放器，回到原页面。打开失败时在播放页弹出现有的错误对话框，点“确定”退出；这时不进入重连流程。
- **打开中的画面**：只有返回按钮和片名可用。时间写 `--:--`，其余按钮透明度 0.35，点了没有反应。8 秒从进入页面算起。
- **字幕失败原因**：`Read`（连接、超时、读流中断）和 `Content`（文件内容读不出）。`HttpRequestException`、`IOException`（含 `EndOfStreamException`）、`MediaServerException`、`TimeoutException`、`OperationCanceledException`（令牌未取消时）算 `Read`，其余算 `Content`。只有服务器影片的 `Read` 显示“和服务器的连接中断了……”，其他情况显示“这个文件的字幕读不出来。”。
- **自动重读**：失败原因为 `Read` 时每 5 秒试一次连接，连上就重读，连续最多 3 次；读成功、用户点“重试”、播放重连成功或从后台回来后重新计数，后三种情况立即重读一次。失败原因为 `Content` 时不自动重读，“重试”仍可用。
- **缓冲时字幕不走**：`SubtitleClock` 在缓冲时按暂停处理，否则字幕会比画面最多早 1 秒。Windows 同样生效。
- **时间起点**：打开影片的同时另外读首个簇的时间，读到后设给引擎；读失败按 0 处理，只记日志。从上次位置续播时允许有这一段误差。
- **单句循环**：终点用 `PlayerMessage`；终点不早于时长减 50 ms 时，改在播放结束时跳回起点并继续播放，这时不向外报告 `IsEnded`，否则影片会被记为已看完。重新打开媒体后重新登记。跳转的毫秒数向上取整，避免落在句子开始之前。
- **不能跳转的视频**：`PlayerActivity` 里所有跳转入口先问引擎的 `CanSeek`；为假时提示“这个视频没有索引，不能跳转”，不调用 ViewModel。
- **显示模式**：双语和译文模式在 A3 之前照常可选，译文位置显示“未翻译”，译文模式显示原文加“未翻译，显示原文”（现有 `SubtitleLinePresenter` 的结果）。
- **暂不出现的控件**（位置留空，不挪动其他控件）：翻译按钮、横屏的字幕列表按钮（A2b）、“ASS 字幕样式”（A2b）、“译文字号”和其他和译文有关的设置（A3，原型里画了“译文字号”，以文档为准）、“查词”设置组（A2b）。单词的考试下划线也在 A2b，A2a 的英文不画下划线。
- **点当前句**：A2a 没有反应；点其他句跳转。点横屏字幕也没有反应，事件交给手势层。
- **字幕位置**：横屏的“离底边”从播放区域的底边算起，上下有黑边的影片字幕落在黑边里。控制栏显示时，字幕底边在控制栏顶边上方 12 dp。句子条设为“常驻”且控制栏隐藏时，句子条离底边 12 dp，字幕在它上方至少 12 dp。
- **字幕描边**：先用同一文字画 3 dp 宽、85% 黑色、圆角连接的描边，再画填充。多行居中，最大宽度为画面的 82%。
- **竖屏列表**：当前句滚到列表顶部下方 72 dp 处。跟随滚动约 200 ms；手指拖动后停止跟随，直到点“回到当前句”、点任意一句或跳句。横竖切换后恢复跟随并直接定位，不做动画。
- **自检脚本**（`#if CINEGLOSS_SELFTEST`）：`cg_play` 加 `cg_player=nav` 时，字幕就绪后自动执行：下一句 5 次、上一句 3 次、跳到第 10 句，再对第 11 句循环 20 次。每次跳转后等到不再缓冲，写 `player.nav target_ms= position_ms=`；每次循环写 `player.loop end_ms= late_ms=`（送达时的位置减终点）。加 `cg_subcache=off` 时，本次打开不使用已缓存的字幕，读到的结果照常保存；用来重复测首次读取，不需要清应用数据。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。下文以 `Playback/`、`Player/`、`Ui/`、`Pages/`、`Home/`、`SelfTest/` 开头的路径和 `AppServices.cs`，不另注明时都在 `source/CineGloss.App.Android/` 下。
- 共享项目不引用安卓 API；共享改动只有 T01 列出的几处，跑 Windows 相关测试。Windows 宿主不改。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺控件时先加进 `Ui/Controls`。界面以原型 CSS 的数值为准（px 对应 dp），原型与产品设计文档不同时以文档为准。文案逐字照抄产品设计文档。
- ExoPlayer 只在主线程访问。认证信息只放请求头，不放 URL。
- 日志不写令牌、请求头、完整地址、服务器地址、设备序列号、IP 和字幕内容。
- 允许写入：执行目录内的 `source/CineGloss.App.Android/`、`source/CineGloss.Core/`、`source/CineGloss.Infrastructure/`、`source/CineGloss.Presentation/`（后三个只限 T01 列出的文件）、`source/tests/` 对应测试、`scripts/android/`、`docs/`、执行目录的 `tmp/`。仓库外：`E:\tools\cinegloss-android\temp\`；`E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\` 下新建的样片文件夹；`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据。
- 禁止：改动原目录和其他 worktree 里的文件（上面列出的仓库外位置，以及用清理脚本移除已合并的 worktree 除外）；修改 `D:\迅雷云盘` 里的任何文件；读取签名目录里的文件内容、`*.dpapi` 和任何口令文件；删除已有样片和文件夹链接。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个没有加载它的 PowerShell 进程里运行。
  - Windows 测试样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1`，输出到 `tmp/android-ref/`。
- 清理脚本：`$HOME\.agents\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。它先删除文件夹链接本身再移除目录，并保留未合并、有改动、已锁定或未完成计划提到的目录。清理 worktree 只用它，不直接运行 `git worktree remove`。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署等均未授权。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和登录，只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；上机、播放、截图集中在 T08；观感和手感写进用户检查清单。
- 每项设备检查有时间上限（写在步骤里），超时按失败处理，失败项只重跑一次。勾选复选框一次只改一处。推荐执行者推理强度 `high`。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、提交到任务分支、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；交付时删除 T08 步骤 9 列出的构建产物，并用 `git worktree lock` 锁定 `android-a1a` 和 `media-server`。
- 允许的操作：
  - 在全局约束列出的位置读写、复制和删除本计划产生的文件；NuGet 还原；`Get-Deps.ps1`。
  - T02～T07 可修改 `source/CineGloss.App.Android/` 下完成对应任务所必需的接线。原清单外的改动补进对应任务的 Files，并在“结果”里用一句话说明原因。
  - 用 `t10-switch.ps1` 启动和停止测试服务器；按规格依据 A 触发 Jellyfin 扫描；只读查询防火墙规则。启动和停止自己写的测试代理（只监听 `127.0.0.1:8097`）。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`input tap`、`input swipe`、`input keyevent`（含 `KEYCODE_POWER`、`KEYCODE_WAKEUP`、`KEYCODE_HOME`）、`settings put system accelerometer_rotation` 和 `user_rotation`（测完恢复自动旋转）。只用来操作和测量本应用；锁屏密码由用户输入。
  - 推送分支 `a2a/subtitles`（变基后用 `--force-with-lease`），开一个 PR（用户检查未做完时为草稿），读取 CI 结果，更新 PR 描述。不合并。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 服务器响应慢，打开超过 5 秒 | 仍显示“正在打开…”，不进入重连流程 | T02 步骤 1；T08 步骤 4 的“慢打开” |
| 字幕读到一半断线，视频靠缓冲继续播 | 连上后不退出播放页就能读完 | T01 测试 `Retries_after_ping_succeeds`；T08 步骤 4 的“字幕中断” |
| MKV 起始时间不为 0 | 字幕与声音对得上，跳句落在句首 | T01 测试 `Start_time_is_first_cluster_time`；T08 步骤 5 的 `Offsetcue` |
| MKV 没有索引 | 点跳转只提示，不回到开头 | T02 步骤 1、T07；T08 步骤 5 的 `Noindex` |
| 循环的句子紧接着下一句，或是最后一句 | 不播出下一句；最后一句也能循环 | T02 步骤 3；T08 步骤 5 的 `Loopcue` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Subtitles/SubtitleLoader.cs` | 结果带上每条失败轨道的原因 | T01 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs`、`source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | 三个新设置项及其校验 | T01 |
| `source/CineGloss.Infrastructure/Subtitles/ServerSubtitleSource.cs` | 有失败时重新取外挂字幕 | T01 |
| `source/CineGloss.Infrastructure/Subtitles/EmbeddedSubtitleReader.cs`、同目录 `Matroska/MatroskaSubtitleReader.cs` | 读出视频的起始时间 | T01 |
| `source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`、`SubtitleTrackItem.cs`、`SubtitleFailureReason.cs`、`SubtitleAutoRetry.cs` | 重读、失败原因、轨道明细、自动重试 | T01 |
| `source/CineGloss.Presentation/Player/AudioTrackItem.cs`、`source/CineGloss.Presentation/Player/PlayerViewModel.cs`、`source/CineGloss.Presentation/Text/AudioTrackLabel.cs`、`source/CineGloss.Presentation/Text/SubtitleTrackLabel.cs` | 名称和明细分开给出 | T01 |
| `source/CineGloss.App.Android/Playback/Media3PlaybackEngine.cs` | 时间起点、循环、能否跳转、首次打开的状态 | T02 |
| `source/CineGloss.App.Android/Playback/PlayerHost.cs` | 先给会话再打开；组装字幕和自动重试 | T03、T04 |
| `source/CineGloss.App.Android/Player/OpeningView.cs` | “正在打开…” | T03 |
| `source/CineGloss.App.Android/Player/SubtitleStatusView.cs` | 读取中、失败、没有字幕（横屏胶囊和竖屏说明两种样式） | T04 |
| `source/CineGloss.App.Android/Player/TrackMenu.cs` | 音轨和字幕菜单 | T04 |
| `source/CineGloss.App.Android/Player/SubtitleOverlay.cs`、`Ui/Controls/OutlinedTextView.cs`、`Player/SubtitleSizes.cs` | 画面上的字幕、描边、字号表 | T05 |
| `source/CineGloss.App.Android/Player/CueStripView.cs` | 句子条 | T05 |
| `source/CineGloss.App.Android/Pages/Settings/SubtitleSettingsSection.cs`、`PlaybackSettingsSection.cs`、`Ui/Controls/SettingsControls.cs` | 两组设置、选项行 | T05、T07 |
| `source/CineGloss.App.Android/Player/PortraitSubtitleList.cs` | 竖屏字幕列表 | T06 |
| `source/CineGloss.App.Android/Player/CueButtons.cs` | 上一句、下一句、单句循环 | T07 |
| `source/CineGloss.App.Android/SelfTest/PlayerScript.cs`、`SelfTest/BypassSubtitleCache.cs` | 自检脚本；可跳过读取的字幕缓存包装 | T07 |
| `scripts/android/New-A2Samples.ps1`、`scripts/android/Slow-Proxy.cs` | 样片；可延迟和中断的测试代理 | T08 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 共享代码：重读、自动重试、轨道明细、起始时间、设置项 | 无 | 上表 T01 的文件和测试 |
| T02 | 引擎：起点换算、循环、能否跳转、首次打开的状态 | 无 | `Playback/Media3PlaybackEngine.cs` |
| T03 | 立即进入播放页和打开状态 | T02 | `Playback/PlayerHost.cs`、`AppServices.cs`、`Player/` |
| T04 | 字幕接入、状态显示、音轨和字幕菜单 | T01、T03 | `Playback/PlayerHost.cs`、`AppServices.cs`、`Player/`、`Ui/Controls/` |
| T05 | 横屏字幕、显示模式、句子条、字幕设置 | T04 | `Player/`、`Ui/Controls/`、`Pages/Settings/` |
| T06 | 竖屏字幕列表和画面上的字幕 | T05 | `Player/` |
| T07 | 跳句、循环、双击两侧、播放设置、自检脚本 | T05、T06 | `Player/`、`Pages/Settings/`、`SelfTest/` |
| T08 | 样片、代理、集成检查、用户检查、文档、PR | T01～T07 | 见 T08 |

## T01：共享代码

**目标与验收：** 字幕失败后能重读；读取类失败能自动重试且次数有限；轨道的名称和明细分开；能读出 MKV 的起始时间；三个设置项能保存。Windows 的现有测试全部通过。

**依赖与已知事实：** 规格依据 A“共享代码”；B“字幕失败原因”“自动重读”“缓冲时字幕不走”。

**阅读入口：** `PlayerSubtitles.cs` 的 `Start`、`RunLoadAsync`、`ApplyLoaded`、`ApplyFailed`、`RebuildTrackItems`；`SubtitleTrackLabel.Format`；`JsonSettingsStore.Normalize`；测试替身 `source/tests/CineGloss.Presentation.Tests/Fakes/`（`FakeSubtitleSource.ListError`、`ManualTimerFactory.Advance`）和 `EbmlTestWriter.BuildFile`。

**Files：**

- Create：`source/CineGloss.Presentation/Player/Subtitles/SubtitleFailureReason.cs`、`SubtitleAutoRetry.cs`
- Modify：文件职责表 T01 的其余文件
- Test：`source/tests/CineGloss.Presentation.Tests/Player/` 下的 `PlayerSubtitlesTests.cs`、`PlayerSubtitlesTrackChoiceTests.cs`、`SubtitleAutoRetryTests.cs`（新建）；`source/tests/CineGloss.Infrastructure.Tests/Subtitles/MatroskaSubtitleReaderTests.cs`、同目录 `ServerSubtitleSourceTests.cs`
- 允许写入：上述文件。
- 禁止写入：Windows 宿主；现有 `Label` 的文字。

**Interfaces：**

- Consumes：不适用。
- Produces：
  - `enum SubtitleFailureReason { None, Read, Content }`；`PlayerSubtitles.FailureReason`（可观察属性）；`bool PlayerSubtitles.Retry()`（状态为 `Failed` 时改回 `Loading` 并重读，返回真；否则不做事，返回假）。
  - `SubtitleLoadResult.FailureReasons`：`IReadOnlyDictionary<string, string>`，init 属性，默认空，键是轨道 ID，值是读取器给出的异常类型名。
  - `sealed class SubtitleAutoRetry(PlayerSubtitles subtitles, Func<CancellationToken, Task> ping, ITimerFactory timers) : IDisposable`，方法 `void RetryNow()`（清零计数并立即重读）。
  - `SubtitleTrackItem` 加 init 属性 `Name`、`Detail`、`IsAuto`；`AudioTrackItem` 加 init 属性 `Name`、`Detail`。`Label` 不变。
  - `ValueTask<TimeSpan> EmbeddedSubtitleReader.ReadStartTimeAsync(Func<CancellationToken, ValueTask<Stream>> open, EmbeddedContainer container, CancellationToken ct)`：Matroska 返回首个簇的时间，其他返回 0。
  - `enum DoubleTapSides { Cue, Seek }`；`PlaybackSettings.DoubleTapSides`（默认 `Cue`）、`PlaybackSettings.SwipeAdjustsLevels`（默认真）；`SubtitleSettings.ShowOnPortraitVideo`（默认假）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`c8c9530`）：Windows 构建 0 警告 0 错误；Core 485、Infrastructure 328（跳过 8）、Presentation 515 通过。

### 实施步骤

- [x] **步骤 1：写测试**：沿用各测试类现有的构造写法，关键断言如下。

  ```csharp
  // PlayerSubtitlesTests.Retry_reloads_after_failure：source.ListError = new IOException()，Start() 后等到 Failed
  Assert.Equal(SubtitleFailureReason.Read, subs.FailureReason);
  source.ListError = null;
  Assert.True(subs.Retry());                 // 等到 Ready
  Assert.Equal(SubtitleFailureReason.None, subs.FailureReason);
  Assert.False(subs.Retry());

  // PlayerSubtitlesTests.Invalid_content_is_not_a_read_failure：ListError = new InvalidDataException()
  Assert.Equal(SubtitleFailureReason.Content, subs.FailureReason);

  // PlayerSubtitlesTests.Clock_stops_while_buffering：位置 5 秒、未暂停、IsBuffering = true，之后外部时钟前进 800 ms
  Assert.Equal(TimeSpan.FromSeconds(5), subs.Position);

  // SubtitleAutoRetryTests.Retries_after_ping_succeeds：Read 失败；前两次 ping 抛 HttpRequestException，第三次成功
  timers.Advance(TimeSpan.FromSeconds(10));  // ping 2 次
  Assert.Equal(SubtitleLoadStatus.Failed, subs.Status);
  timers.Advance(TimeSpan.FromSeconds(5));   // 第 3 次，之后等到 Ready

  // SubtitleAutoRetryTests.Stops_after_three_failed_retries：ping 总成功，读取总失败；每次前进 5 秒并等到 Failed，共 5 次
  Assert.Equal(1 + 3, listCalls);            // 首次读取加 3 次自动重读
  retry.RetryNow();                          // 等到 Failed
  Assert.Equal(1 + 3 + 1, listCalls);

  // SubtitleAutoRetryTests.Ignores_content_failures：Content 失败后前进 30 秒
  Assert.Equal(0, pings);

  // PlayerSubtitlesTrackChoiceTests.Track_items_split_name_and_detail：标题 "Signs"、强制、外挂 SRT、2 条；另有一条被自动选中的轨
  Assert.Equal("Signs", item.Name);
  Assert.Equal("SRT · 外挂 · 强制 · 2 条", item.Detail);
  Assert.True(auto.IsAuto);
  Assert.DoesNotContain("自动选择", auto.Detail);

  // MatroskaSubtitleReaderTests.Start_time_is_first_cluster_time：首个簇时间 12000，时间刻度 1 ms，字幕块相对时间 0
  Assert.Equal(TimeSpan.FromSeconds(12), start);
  Assert.Equal(TimeSpan.Zero, cues[0].Start);

  // ServerSubtitleSourceTests.List_retries_failed_external_download：第一次下载失败；再次 ListTracksAsync 后 ReadCuesAsync
  Assert.Empty(result.Failures);
  Assert.NotEmpty(result.Cues[id]);
  ```

- [x] **步骤 2：实现**
  - `Retry()` 重置 `LoadProgress`、上次进度和 `FailureReason`，换新的取消源。部分轨道失败而没有任何轨道可用时，从 `FailureReasons` 判断原因：有任一读取类异常名即为 `Read`。
  - `OnPlaybackState` 里 `clock.Update` 的暂停参数改为 `state.IsPaused || state.IsBuffering`。
  - `ServerSubtitleSource.ListTracksAsync` 开头：上次有失败时清空 `externalTracks` 和 `failures`。
  - `SubtitleAutoRetry` 监听 `PlayerSubtitles.PropertyChanged`，用 5 秒重复计时器；ping 进行中不重叠；`Dispose` 取消进行中的 ping 并退订。
  - `Detail` 由 `SubtitleTrackLabel` 和 `AudioTrackLabel` 的新方法给出，`Format` 复用它们，输出不变。
- [x] **步骤 3：检查并提交**：预期构建成功、三个测试项目 0 失败。

  ```powershell
  dotnet build source/CineGloss.slnx -c Release
  dotnet test --project source/tests/CineGloss.Core.Tests -c Release --no-build
  dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Release --no-build
  dotnet test --project source/tests/CineGloss.Presentation.Tests -c Release --no-build
  ```

## T02：引擎

**目标与验收：** 位置、时长、跳转和循环都以视频起点为 0；单句循环在终点跳回；能报告是否可以跳转；首次打开期间不触发重连。

**依赖与已知事实：** 规格依据 A“Media3 1.11.1”；B“时间起点”“单句循环”“不能跳转的视频”。

**阅读入口：** `Media3PlaybackEngine` 的 `OpenAsync`、`Seek`、`ReadPosition`、`OnEvents` 和发布状态的方法；`IPlaybackEngine.SetLoop`；`ServerReconnectMonitor.Update`；循环语义见 `PlayerSubtitles.JumpTo`、`ToggleLoop`（先 `SetLoop` 再 `Seek`）。

**Files：**

- Modify：`source/CineGloss.App.Android/Playback/Media3PlaybackEngine.cs`
- Test：编译；上机在 T08
- 允许写入：上述文件。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：不适用。
- Produces：`void SetTimeOrigin(TimeSpan origin)`；`bool CanSeek`（首次就绪前为假）；`SetLoop` 按接口语义工作；`internal event Action<TimeSpan, TimeSpan>? LoopReached`（终点、送达时的位置，仅自检包编译）。

**失败与回滚：** `PlayerMessage` 的 .NET 绑定不能用（编译不过或运行时抛异常）时，改为循环期间每 15 ms 检查一次 `CurrentPosition` 的主线程计时器，其余不变，在“结果”里写明。

**结果：** 完成（`bceeb9d`）：`Media3PlaybackEngine` 补时间起点、循环、`CanSeek` 和首次打开状态；`PlayerMessage` 绑定可用；两种构建 0 警告 0 错误。

### 实施步骤

- [x] **步骤 1：状态**：`IsBuffering` 只在本次打开已经就绪后为真。`StreamFailed` 只在这个引擎曾经就绪过之后才报告（重连时的重新打开仍要报告）。`OnEvents` 里更新 `CanSeek`；`Seek` 和 `SetLoop` 在已就绪且不可跳转时直接返回。
- [x] **步骤 2：时间起点**：`ReadPosition` 和时长减去起点且不小于 0；`Seek`、循环点和 `startAt` 加上起点。设置起点后立即发布一次状态。跳转的毫秒数向上取整。
- [x] **步骤 3：循环**：按规格依据 B 登记、取消和重新登记。消息送达时先核对它仍是当前的循环，再跳回起点。播放结束时有循环，则不报告 `IsEnded`，跳回起点，并在没有被 `playbackBlocked` 挡住时继续播放。释放播放器前取消消息。
- [x] **步骤 4：编译并提交**：在加载了安卓工具链的 PowerShell 里构建正式包和自检包，预期都成功、0 警告。两者的中间目录必须分开，共用会让正式包启动即崩溃。以后各任务的“两种构建”都指这两条命令。

  ```powershell
  dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a2a-release/official
  dotnet build source/CineGloss.App.Android -c Release -p:CineGlossSelfTest=true --artifacts-path tmp/a2a-release/selftest
  ```

## T03：立即进入播放页

**目标与验收：** UX-AND-46：点播放后立即进入播放页；打开中返回会取消；失败时在播放页弹出对话框。移动数据询问仍在进入播放页之前。

**依赖与已知事实：** T02；规格依据 B“打开影片”“打开中的画面”。

**阅读入口：** `AppServices.OpenPlaybackAsync`、`PlayerHost.OpenAsync`、`PlayerActivity.OnCreate`、`CloseAsync`、`ShowError`；原型 `.opening` 样式和 `S.open`。

**Files：**

- Create：`source/CineGloss.App.Android/Player/OpeningView.cs`
- Modify：`Playback/PlayerHost.cs`、`AppServices.cs`、`Player/PlayerActivity.cs`、`Player/LandscapeControls.cs`、`Player/PortraitControls.cs`、`Ui/Controls/PlaybackControls.cs`、`Player/GestureLayer.cs`
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T02 的引擎状态。
- Produces：`Task PlayerHost.BeginAsync(PlayerSession session)`；`Task PlayerHost.Opening`（成功、`PlaybackOpenException` 或取消）；`LandscapeControls`、`PortraitControls` 的 `SetOpening(bool)`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`2a9962b`）：点播放立即进入播放页，打开中显示 `OpeningView` 且 8 秒换文；`GestureLayer.cs` 补 `!Enabled` 判断以屏蔽打开中手势；双包 0 警告 0 错误。

### 实施步骤

- [x] **步骤 1：宿主**：把 `OpenAsync` 拆成 `BeginAsync` 和 `Opening`。打开用一个可取消的令牌，`CloseAsync` 先取消它再释放。打开失败时保留会话，等页面关闭时释放，这样页面还能显示片名。`Opening` 的异常必须有人观察，不留下未观察异常。
- [x] **步骤 2：入口**：`OpenPlaybackAsync` 在 `BeginAsync` 后启动 `PlayerActivity`；自检参数 `cg_audio` 改为 `Opening` 成功后再选轨。
- [x] **步骤 3：页面**：`OpeningView` 按原型 `.opening`：转圈加文字，8 秒后换文字。打开中隐藏缓冲转圈，手势层不响应，控制栏不自动隐藏。`Opening` 失败时调用 `ShowError`。
- [x] **步骤 4：编译并提交**：两种构建都成功。

## T04：字幕接入、状态和菜单

**目标与验收：** 打开视频的同时开始读字幕；读取中、失败、没有字幕按 UX-AND-20、UX-AND-47、UX-AND-48 显示；音轨和字幕菜单按 UX-AND-49；选中的轨道按视频记住；第二次打开直接用缓存。

**依赖与已知事实：** T01、T03；Windows 的接法在 `source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs` 第 235～275 行，注册在 `source/CineGloss.App.Windows/AppServices.cs` 第 141、142、180、187 行。

**阅读入口：** 原型 `trackMenu`、`subPill`、`.tracks`、`.substate`；参考图 `phone-sub-*`、`phone-track-menu*`、`tablet-track-menu`、`tablet-sub-fail`。

**Files：**

- Create：`source/CineGloss.App.Android/Player/SubtitleStatusView.cs`、`Player/TrackMenu.cs`、`docs/tasks/2026-12-23-a2a-subtitles/ui-parity.md`
- Modify：`Playback/PlayerHost.cs`、`AppServices.cs`、`Player/PlayerActivity.cs`、`Player/LandscapeControls.cs`、`Player/PortraitControls.cs`、`Ui/Controls/OverlayControls.cs`（`PopupMenu`）
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T01 的全部产出；T02 `SetTimeOrigin`；T03 `Opening`。
- Produces：`PlayerViewModel.Subtitles` 在安卓上非空；`PlayerHost.SubtitleRetry`（`SubtitleAutoRetry?`，本机文件为空）；`FrameLayout PortraitControls.SubtitleArea`（T06 往里放列表）；`TrackMenu`、`SubtitleStatusView` 只在播放页内使用。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`e81d68f`）：注册字幕缓存/选择/工厂并接入 `PlayerSubtitles`、`SubtitleAutoRetry` 与 MKV 起始时间读取；补状态视图、音轨字幕菜单和 `PopupMenu` 样式及 `ui-parity.md` 目标栏；双包 0 警告 0 错误。

### 实施步骤

- [x] **步骤 1：注册和组装**：注册 `ISubtitleTrackCache`、`ISubtitleChoiceRepository`、`ISubtitleSourceFactory`（缓存目录 `Cache/server-subtitles`）、`SubtitleLoader`。`BeginAsync` 里建 `PlayerSubtitles`（不传翻译相关参数）并交给 `PlayerViewModel`，随后 `Start()`。服务器影片另建 `SubtitleAutoRetry`，ping 与重连监视器相同；关闭时释放。
- [x] **步骤 2：时间起点**：服务器影片在后台调用 `ReadStartTimeAsync`（容器取 `EmbeddedSubtitleReader.FromServerContainer(Media.Container)`），成功后 `SetTimeOrigin`。写 `playback.origin ms=`；失败写 `playback.origin failed=<异常类型>`。页面关闭时取消。
- [x] **步骤 3：状态显示**：`SubtitleStatusView` 两种样式，文案逐字照 UX-AND-20、UX-AND-47、UX-AND-48。横屏的读取中一直显示，失败和没有字幕跟随控制栏。`ConnectionPhase` 从别的状态回到 `Connected`、`OnStart`（首次进入除外）、点“重试”时调用 `RetryNow()`。
- [x] **步骤 4：菜单**：`TrackMenu` 按 UX-AND-49 的两种形态；数据取 `AudioTracks` 和 `TrackItems`（`IsDisplayOnly` 分到“中文字幕”）；读取失败的轨道变暗不可点。选中后关闭菜单。返回键先关菜单。没有“ASS 字幕样式”一行。`PopupMenu` 的当前项改为 UX-AND-50 的样式：白色半粗体、左侧 3×18 强调色短线，其他项次要色，不显示滚动条。
- [x] **步骤 5：界面对照表**：从原型取出 T03～T07 每个控件的大小、间距、字号、颜色，写进 `ui-parity.md` 的“目标”一栏，格式同 A1b 的 `ui-parity.md`。
- [x] **步骤 6：编译并提交**：两种构建都成功。

## T05：横屏字幕、显示模式、句子条、字幕设置

**目标与验收：** 横屏字幕按字号表和位置规则显示，不与控制栏重叠；三种显示模式可切换并记住；句子条随播放移动，点一段跳到该句；字幕组设置即时生效。

**依赖与已知事实：** T04；规格依据 B“显示模式”“字幕位置”“字幕描边”；UX-SUB-01～UX-SUB-04、UX-SUB-15、UX-PLY-06。

**阅读入口：** `SubtitleLine`、`SubtitleListItem.OriginalText` 的拼接写法；原型 `drawSubs`、句子条的绘制和 `groupBody('sub')`；参考图 `phone-a2-land`、`phone-set-sub`、`phone-set-sub-menu`、`tablet-set-sub`。

**Files：**

- Create：`source/CineGloss.App.Android/Player/SubtitleOverlay.cs`、`Player/SubtitleSizes.cs`、`Player/CueStripView.cs`、`Ui/Controls/OutlinedTextView.cs`、`Pages/Settings/SubtitleSettingsSection.cs`
- Modify：`Player/PlayerActivity.cs`、`Player/LandscapeControls.cs`、`Player/PortraitControls.cs`、`Ui/Controls/SettingsControls.cs`、`Ui/Controls/PrimitiveControls.cs`、`Pages/Settings/SettingsPage.cs`、`ui-parity.md`
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：`PlayerSubtitles.CurrentLines`、`EffectiveMode`、`Timeline`、`Position`；`CueStripWindow.Build`；`ISettingsStore`。
- Produces：`static class SubtitleSizes`，方法 `(float Original, float Translation) Landscape(bool tablet, SubtitleTextSize size)`、`ListCurrent(SubtitleTextSize size)`、`ListOther(SubtitleTextSize size)`（返回类型相同，数值为字号表）和 `float BottomOffset(bool tablet, SubtitleBottomOffset offset)`；`SettingsGroup.AddChoiceRow(string title, string? description, IReadOnlyList<string> options, int selected, Action<int> changed)` 和 `AddToggleRow(string title, string? description, bool value, Action<bool> changed)`；`PlayerActivity` 里统一的 `bool TryJump()`（不可跳转时提示并返回假）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`ddd7e25`）：补字幕叠层与描边、显示模式分段按钮、句子条、`SubtitleSizes`、字幕设置组；`PrimitiveControls.cs` 的 `SegmentedControl` 补静默选中和禁用方法；双包 0 警告 0 错误。

### 实施步骤

- [x] **步骤 1：字幕叠层**：放在画面上、手势层下，不拦截触摸。每行按 `SubtitleLine` 显示原文、译文、`StatusText` 或“未翻译，显示原文”。控制栏显示和隐藏时用 200 ms 移动位置。
- [x] **步骤 2：显示模式**：横竖屏各一个分段按钮“原文 / 双语 / 译文”，走 `SetSubtitleMode`。选中轨道只显示时停在“原文”并变暗不可点。位置和尺寸按原型。
- [x] **步骤 3：句子条**：自绘 View，占用现有的 24 dp 空位，整个高度都能点。只在可见且播放时逐帧重绘。点一段先 `TryJump()` 再 `JumpToCue`。没有字幕时不显示。按“显示句子条”和“句子条位置”决定是否显示；“常驻”只对横屏有效。
- [x] **步骤 4：字幕设置**：设置页加“字幕”组，顺序和文案按原型和区别表：原文字号、字幕离底部的距离、竖屏时画面上也显示字幕、显示句子条、句子条位置。选项行点开 `PopupMenu`，选中后保存并关闭。播放页在 `OnStart` 重新读设置。
- [x] **步骤 5：编译并提交**：两种构建都成功。

## T06：竖屏字幕列表

**目标与验收：** UX-AND-15、UX-AND-16、UX-AND-30：当前句大字高亮并保持在上部；手指滚动后不被拉走；点其他句跳到该句；画面上的字幕按设置显示。

**依赖与已知事实：** T05；规格依据 B“竖屏列表”“点当前句”；列表可能有一千多句，用 `RecyclerView`。

**阅读入口：** `PlayerSubtitlesListTests`（列表语义）；`PosterWallPage` 里 `RecyclerView` 的写法；原型 `drawList`、`.line`、`.back2cur`；参考图 `phone-a2`、`phone-sub-zh`、`tablet-a2`。

**Files：**

- Create：`source/CineGloss.App.Android/Player/PortraitSubtitleList.cs`
- Modify：`Player/PortraitControls.cs`、`Player/PlayerActivity.cs`、`Player/SubtitleOverlay.cs`（竖屏画面字幕）、`ui-parity.md`
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：`ListItems`、`CurrentListIndex`、`SubtitleSizes`、`TryJump()`。
- Produces：`PortraitSubtitleList.FollowCurrent(bool animate)`（T07 跳句后调用）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`01dbb0e`）：补竖屏 `RecyclerView` 字幕列表（当前句高亮置顶、拖动停止跟随、“回到当前句”按钮、切换方向无动画复位）及竖屏画面字幕支持；正式包 0 警告 0 错误。

### 实施步骤

- [x] **步骤 1：列表**：替换 A1 的片名和集名区域；字幕未就绪时该区域显示 T04 的状态说明。`ListItems` 换新时整体刷新，`CurrentListIndex` 变化时只刷新新旧两行。底部留 260 dp 空白，让最后一句也能滚到上部。
- [x] **步骤 2：跟随**：按规格依据 B 停止和恢复跟随。跟随滚动由代码触发时不得误判为手指滚动。跟随停止时显示“回到当前句”。
- [x] **步骤 3：画面上的字幕**：`ShowOnPortraitVideo` 打开时只显示原文，字号固定为手机 15、平板 26。
- [x] **步骤 4：编译并提交**：两种构建都成功。

## T07：跳句、循环、双击两侧、播放设置

**目标与验收：** 上一句、下一句、单句循环按钮和双击两侧可用；没有字幕或不能跳转时按 UX-AND-48、UX-AND-51 处理；播放组设置生效；自检脚本可用。

**依赖与已知事实：** T05、T06；`GestureLayer` 已能识别 `DoubleTapLeft`、`DoubleTapRight`。

**阅读入口：** 原型 `groupBody('play')` 和 `.pbar`；参考图 `phone-set-play`。

**Files：**

- Create：`source/CineGloss.App.Android/Player/CueButtons.cs`、`Pages/Settings/PlaybackSettingsSection.cs`、`SelfTest/PlayerScript.cs`、`SelfTest/BypassSubtitleCache.cs`
- Modify：`Player/GestureLayer.cs`、`Player/PlayerActivity.cs`、`Player/LandscapeControls.cs`、`Player/PortraitControls.cs`、`Ui/Controls/PlaybackControls.cs`、`Pages/Settings/SettingsPage.cs`、`Home/MainActivity.cs` 和 `AppServices.cs`（自检参数）、`ui-parity.md`
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T01 的 `DoubleTapSides`、`SwipeAdjustsLevels`；T02 的 `CanSeek`、`LoopReached`；`TryJump()`。
- Produces：自检参数 `cg_player=nav`、`cg_subcache=off`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 完成（`4ba6b9c`）：补上一句/下一句/单句循环按钮、双击两侧、不可跳转统一拦截、播放设置组和自检参数（`cg_player=nav`、`cg_subcache=off`）；双包 0 警告 0 错误。

### 实施步骤

- [x] **步骤 1：按钮**：横屏中间是上一句、播放、下一句，右侧是单句循环；竖屏底栏是单句循环、上一句、播放、下一句，右端留 48 dp 空位。循环打开时图标用强调色。没有字幕时按钮透明度 0.35，点了仍调用 ViewModel，由它提示“没有可用的字幕”。跳句后列表恢复跟随。
- [x] **步骤 2：双击两侧**：设置为 `Cue` 且有字幕时跳句，其他情况后退或前进 10 秒。
- [x] **步骤 3：不能跳转**：进度条、左右滑动、双击两侧、三个按钮、句子条、列表都先过 `TryJump()`。进度条松手后回到当前位置，左右滑动不显示目标时间。
- [x] **步骤 4：播放设置**：设置页加“播放”组：双击画面左右两侧、用滑动调亮度和音量、播到多少算看完（最后 3% / 5% / 10%）。关闭滑动后上下滑不起作用，左右滑照常。
- [x] **步骤 5：自检参数**：按规格依据 B 实现两个参数。`BypassSubtitleCache` 包住 `ISubtitleTrackCache`，打开开关时 `Find` 返回空、`Save` 照常。正式包里都不包含。
- [x] **步骤 6：编译并提交**：两种构建都成功。

## T08：样片、集成检查、用户检查、文档登记、PR

**目标与验收：** 在最新 `main` 之上，Windows 构建和测试通过；路线图 A2a 五个任务的验收项在两台设备上逐项有结论；用户确认字幕和列表的观感；文档登记完成，开一个 PR。

**依赖与已知事实：** T01～T07；规格依据 A“测试服务器和片源”。

**阅读入口：** `scripts/android/New-A1Samples.ps1`、`scripts/New-TestSamples.ps1`（`Find-Tool`、`--no-cues`）；`docs/tasks/2026-12-20-a1b-playback/acceptance.md` 和 `ui-parity.md`（格式）。

**Files：**

- Create：`scripts/android/New-A2Samples.ps1`、`scripts/android/Slow-Proxy.cs`、`docs/tasks/2026-12-23-a2a-subtitles/acceptance.md`、`docs/architecture/architecture-android-subtitles.md`
- Modify：步骤 8 列出的文档；检查失败时改对应任务的文件
- 允许写入：上述文件和全局约束列出的仓库外位置。
- 禁止写入：已有样片；其他里程碑的任务记录。

**Interfaces：** 不适用。

**失败与回滚：** 代理或服务器异常、检查中断时，按下面顺序恢复，再决定重跑还是继续：控制文件改回全部默认值；停掉自己启动的代理和服务器；删除扫描触发文件（若还在）；两台设备 `adb reverse tcp:8096 tcp:8096`，恢复自动旋转。样片生成失败只删除本次新建的文件夹。检查失败时回到对应任务修复，只重跑失败的项。修复一次后仍不通过的，如实写进 `acceptance.md` 和 `status.md` 的“未完成”，继续其他项。

**结果：** 未完成

### 实施步骤

- [x] **步骤 1：变基并全量检查**：变基到 `origin/main`；`dotnet build source/CineGloss.slnx -c Release`、`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种构建成功。
- [x] **步骤 2：样片**（时间上限 20 分钟）：`New-A2Samples.ps1` 沿用 `New-A1Samples.ps1` 的工具查找、路径保护和“先写临时文件再改名”，输出到 `…\servers\a1-movies\`，每个样片一个同名文件夹：
  - `Loopcue Sample (2026).mkv`：1080p H.264、AAC、3 分钟；每 3 秒换一个音高。英文 SRT 55 句：前 40 句每句 3 秒、首尾相接；后 15 句从 120 秒起每 4 秒一句、每句显示 3 秒，最后一句延长到片尾；另有英文强制轨 2 句、简体中文轨。所有轨道写索引。
  - `Offsetcue Sample (2026).mkv`：上一个文件加 `-output_ts_offset 12` 复制流；用 `ffprobe` 确认 `start_time` 约为 12。再生成同样偏移的 `Offsetmp Sample (2026).mp4`（字幕 `mov_text`）。
  - `Noindex Sample (2026).mkv`：1080p H.264、25 Mbps、10 分钟，英文 SRT 200 句，`mkvmerge --no-cues`；另生成有索引的 `Withindex Sample (2026).mkv` 作对照。
  - `Zhonly Sample (2026).mkv`：60 秒，只有一条中文 SRT 轨。
  - `Extsub Sample (2026).mkv`：60 秒，无内嵌字幕，旁边放 `Extsub Sample (2026).en.ass`。
- [x] **步骤 3：代理和环境**（时间上限 15 分钟）：
  - `Slow-Proxy.cs` 是单文件 .NET 程序（写法同 `scripts/Capture-Window.cs`，目标框架 `net10.0`），监听 `127.0.0.1:8097`，把请求转发到 `127.0.0.1:8096`，流式转发响应，保留 `Range` 和状态码。每次请求和每 64 KB 数据前重读控制文件（`--control <路径>`，JSON）：`delaySeconds`（响应前等待）、`offline`（真时断开现有连接并拒绝新请求）、`failBoundedRange`（真时断开带终点的 `Range` 请求，即字幕读取）、`boundedRangeKbps`（字幕读取限速，0 为不限）。控制台只写状态码和字节数，不写请求头、路径和查询串。
  - 启动 Jellyfin 并扫描新样片，启动代理；两台设备 `adb reverse tcp:8096 tcp:8097`，覆盖安装自检包，下拉同步。以后 Jellyfin 的检查都经过代理。
- [x] **步骤 4：打开、断线和重读**（每台时间上限 25 分钟，片源 `Withindex`；它的字幕耗时在步骤 5 用 `cg_subcache=off` 另测）：
  - 慢打开：`delaySeconds=10`。点播放后 1 秒内进入播放页并显示“正在打开…”，8 秒后换文字，全程没有“正在重新连接…”，随后正常播放。再开一次，打开中按返回：回到原页面，之后 15 秒内没有 `playback.first_frame`，也没有声音。
  - 短断线：播放 1 分钟后 `offline=true`，进入重连提示后 8 秒内恢复：自动从原位置继续，误差不超过 2 秒。缓冲较多、一直没有进入重连时，先拖到未缓冲的位置再试。
  - 长断线：断开直到弹出“服务器连接中断”；恢复后点“重试”，从原位置继续。
  - 字幕中断：用 `cg_subcache=off` 打开，`boundedRangeKbps=4000`，出现读取百分比后改为 `failBoundedRange=true`：显示失败说明，画面不停。恢复并取消限速后，10 秒内开始自动重读并读完，全程没有退出播放页。再试一次改为手动点“重试”。
- [x] **步骤 5：字幕内容**（每台时间上限 30 分钟）：
  - S07E04：用 `cg_subcache=off` 打开，画面先播放、显示读取进度，读完自动出现字幕（AND-09），`subtitle.loaded` 记录耗时；自动选中的不是强制轨；退出后不带参数再打开，日志为 `read=0`。换到中文轨，显示中文、模式按钮不可点；退出重进仍是中文轨；最后换回英文轨。
  - `Loopcue`、`Offsetcue` 各跑一次 `cg_player=nav`：每次 `position_ms` 与 `target_ms` 相差 0～300 ms；20 次循环都回到句首，`late_ms` 不超过 100。`Offsetcue` 的 `playback.origin` 约为 12000，第一句在开头出现，音高变化与换句同时发生。另对 `Loopcue` 最后一句手动打开循环，至少循环 3 次。
  - `Offsetmp`：只记录字幕和音高是否对得上。对不上时写进“未完成”，不在本计划修。
  - `Noindex` 与 `Withindex`：都用 `cg_subcache=off`，不限速，记录两者 `subtitle.loaded` 的 `ms`、`method` 和播放 2 分钟的 `rebuffers`。`Noindex` 点下一句、拖进度条、双击右侧，都只提示“这个视频没有索引，不能跳转”，位置不回到 0。`Noindex` 出现重缓冲而 `Withindex` 没有时，写进“未完成”，不在本计划加限速。
  - `Zhonly` 自动显示中文；`Extsub` 显示外挂字幕，没有样式代码露出来；A1 的 `CineGloss Sample EAC3` 显示“没有可用的字幕”，双击两侧变成 10 秒。
  - Emby（只用一台设备）：切换到 Emby，`adb reverse tcp:8096 tcp:8096`，S07E04 能读出并显示字幕，跳句正常。没有防火墙规则时跳过并记为未验证。完成后切回 Jellyfin。
- [x] **步骤 6：界面和生命周期**（每台时间上限 25 分钟）：
  - 播放中连续切换横竖屏 5 次（AND-03）：`playback.open` 不增加，位置连续，显示模式不变，竖屏列表停在当前句。
  - 竖屏把列表滚到别处等 15 秒，列表不动；点“回到当前句”后恢复。点任意一句，跳到该句。
  - 设置里改原文字号、离底部的距离、竖屏画面字幕、句子条显示和位置、双击两侧、滑动开关，回到播放页各自生效；结束进程重开后仍保留；测完改回默认。
  - 四档字号的尺寸与字号表一致；点句子条至少 5 段，都跳到对应的句子。
  - 播放中切到桌面再回来、锁屏再点亮各一次：保持暂停，位置、字幕和列表都在原处。需要锁屏密码时，只做切到桌面这一次，锁屏记为未验证。
  - 截图与 `tmp/android-ref/` 的参考图左右拼图，逐项填 `ui-parity.md`，写“一致”“已改并复核”或“不适用（原因）”：打开中、读取中、失败、没有字幕、中文轨、横屏字幕（控制栏显示和隐藏）、竖屏列表、菜单（竖屏、横屏、平板）、两组设置。尺寸用 `uiautomator dump` 换算成 dp，允许差 1.5。每项最多改两轮。
- [x] **步骤 7：用户检查**（用户在场，约 10 分钟，以 K70 为主，平板只扫一眼）：两台装正式包，`adb reverse tcp:8096 tcp:8096`。结果写进 `acceptance.md`：
  1. S07E04 横屏字幕在亮、暗画面上都清楚，大小合适。
  2. 竖屏列表滚动平稳，当前句位置舒服。
  3. 跳句、双击两侧、单句循环的手感，循环时听不到下一句。
- [x] **步骤 8：文档登记**：
  - `acceptance.md`：各项结论、数字和未验证项。
  - [product-design-android-player.md](../../../product-design/product-design-android-player.md) 和 [product-design-android.md](../../../product-design/product-design-android.md)：把“尚未实现”的说明改成只剩 A2b、A3、A5 的部分。
  - [architecture-android.md](../../../architecture/architecture-android.md) 已接近 20 KB：先把第 6 节拆成 `architecture-android-subtitles.md`，改好引用和文件开头的用途，再更新已实现的规则、起始时间和无索引文件的实测结果，删去第 10 节里已经定下的项。
  - `docs/status.md`：A2a 完成情况、未验证项、下一步 A2b；A1 的断线重连已补测时删去对应未完成项。
  - 各文档更新日期行；检查相对链接都能打开。
- [x] **步骤 9：交付**：提交并推送，开 PR（描述不署名 AI），CI 两端通过；PR 显示冲突时再变基一次并重跑步骤 1。停止代理，运行 `t10-switch.ps1 -Target StopJellyfin`；设备上保留正式包，`adb reverse` 恢复为 `tcp:8096 tcp:8096`。样片保留，在 `acceptance.md` 写明位置。然后收尾：
  - 锁定 A2b 还要用的两个目录，已锁定的跳过。本计划标为已完成后，清理脚本不再因为它而保留这两个目录，所以必须加锁：

    ```powershell
    git -C E:\watch worktree lock --reason "A2b 还要用测试服务器" E:\watch\tmp\worktrees\android-a1a
    git -C E:\watch worktree lock --reason "A2b 还要用测试服务器和样片" E:\watch\tmp\worktrees\media-server
    ```

    预期：`git -C E:\watch worktree list --porcelain` 里这两项都有 `locked`。
  - PR 转为正式后，删除执行目录里可重新生成的构建产物：`source/` 下各项目的 `bin/`、`obj/`，以及 `tmp/a2a-release/`。PR 还是草稿时先保留，用户检查可能要返工。
  - 告诉用户执行目录，并说明合并后回复“已合并”就会清理它；`android-a1a` 和 `media-server` 已锁定，留给 A2b。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续；只有“执行授权”节列出的三类情况才停下。T08 步骤 7 需要用户在场，执行者提前告诉用户大约开始时间；用户不在时先做步骤 8、9，用户检查记为未验证，PR 开成草稿，用户检查通过后再补记录并转为正式。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行（不超过三行）；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点（在执行目录的计划里看，目录可用 `git worktree list` 按任务分支找到），先只读核对现场实际状态（执行目录、设备上装的包、哪台服务器和代理在运行、`adb reverse` 指向哪里），已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：全部任务在独立执行目录的一个任务分支上实施，原目录不切换分支、不暂存、不提交。每完成一个任务提交一次；全部完成后开一个 PR。
  - 清理旧目录：`git fetch` 后，在没有加载安卓工具链的 PowerShell 里先运行第一条命令预览，确认 `android-a1a` 和 `media-server` 都列在“保留”里，再运行第二条执行。把输出的“清理”和“保留”两部分告诉用户，然后继续。被保留的不手动补删。预览没有保留这两个目录、脚本不可用或报错时，跳过清理，说明原因后继续。

    ```powershell
    pwsh -NoProfile -File "$HOME\.agents\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1" -Repo E:\watch -Base main -Within tmp
    pwsh -NoProfile -File "$HOME\.agents\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1" -Repo E:\watch -Base main -Within tmp -Apply
    ```

  - 开始执行：从 `origin/main` 在执行目录建 worktree 和分支 `a2a/subtitles`，填基线短 SHA；核对“开始前用户要做的事”第 1、2 项；准备不入库输入。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于 `a2a/subtitles`、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 公共文件（`docs/status.md`、规格文档的更新日期行）只在 T08 变基之后改一次。
  - 提交信息用英文，写明任务编号，不加 `Co-Authored-By` 或 “Generated with” 之类的行。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次。
  - 已推送后再次变基时，只对本任务分支用 `git push --force-with-lease`。
  - 合并后清理：用户说已合并后，`git fetch`，在 `E:\watch` 运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a2a`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。
- 并行现场预案：

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `a2a/subtitles-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T08 开头变基一次；交付时 PR 显示冲突就再变基一次并重跑步骤 1 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
  | 8096 端口被不是自己启动的进程占用 | `t10-switch.ps1` 会报错并拒绝停止；不结束那个进程，按第 3 类停下 |
  | 设备上的登录失效 | 请用户在设备上重新登录；用户不在时先做不需要服务器的步骤 |
  | S07E04 不在了 | 用 `Withindex Sample` 代替，“8 GB 影片”一项记为未验证 |
