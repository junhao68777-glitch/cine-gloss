# M1 播放实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，执行者从第一个任务连续做到 T06，T07 等用户的真机检查结果。计划不授予子代理权限。

**目标：** CineGloss 能当普通播放器用：libmpv 用 gpu-next composition 交换链画进 `SwapChainPanel`，跟随 HDR 状态设置峰值亮度；播放页有控制栏、3 秒淡出、键盘操作、音轨和倍速菜单、全屏；主窗口有标题栏、左侧导航、首页“打开文件”、最近观看、断点续播和设置页“播放”组；音频支持选择输出设备和直通，显示实际输出。

**架构：** `MpvPlaybackEngine`（Infrastructure）用自写 P/Invoke 和一条事件线程实现 Core 的 `IPlaybackEngine`，Windows 专用的选项由 App.Windows 传入；交换链挂接、缩放和 DXGI 亮度读取在 App.Windows，经窄接口 `IMpvVideoOutput` 与引擎交互。SQLite 主库、`settings.json`、日志都在数据目录下，路径由 `AppDataPaths` 统一给出，环境变量 `CINEGLOSS_DATA_DIR` 可改到别处。ViewModel 和页面规则（控制栏淡出、返回顺序、导航栈、续播、记录进度）在 Presentation，用假调度器和假定时器测试。

**技术栈：** .NET SDK 10.0.404；WinUI 3：`Microsoft.WindowsAppSDK` 1.8.260921001（非打包、自包含）；libmpv v0.42.0（客户端 API 2.6）；新增 NuGet：`Microsoft.Data.Sqlite` 10.0.15、`CommunityToolkit.Mvvm` 8.4.2、`Microsoft.Extensions.DependencyInjection` 10.0.15、`Microsoft.Windows.CsWin32` 0.3.371；测试：`xunit.v3` 4.0.3（Microsoft Testing Platform）；脚本：PowerShell 7；CI：沿用 `.github/workflows/ci.yml`。

**规格：**

- 需求：`E:\watch\docs\requirements.md` 的 PLY-01～05、PLY-08～11、LIB-04、NFR-02、INP-01（键盘部分）。
- 界面：`E:\watch\docs\product-design\product-design-player.md` 第 1 节（UX-PLY-01～04）、第 6.3 节键盘表；`E:\watch\docs\product-design\product-design.md` 第 1 节（UX-NAV-01～08、UX-NAV-10、UX-NAV-13）、UX-BRW-09、UX-BRW-11、第 4 节设置（“播放”组三项）。
- 技术方案：`E:\watch\docs\architecture\architecture-player.md` 第 1、2 节和 5.1；`E:\watch\docs\architecture\architecture.md` 第 2 节（项目与接口）、第 3 节、第 4 节（存储）、第 5 节（日志规则）、第 7 节（测试策略）。
- 任务与验收：`E:\watch\docs\roadmap.md` 第 2 节流程、第 3 节 M1 表。
- 会话中定稿的内容和规划时核实的事实：本计划“规格依据”节。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。任务之间有先后依赖，每个任务的 PR 合并后才开始下一个。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-28-m1-playback\plan\plan.md`

**创建时间：** 2026-11-28 02:34（UTC+08:00）

**计划状态：** 已完成（2026-11-28，最终 SHA e0fd8ec）

“计划状态”只取三种值：`待执行`、`执行中`、`已完成（<本地日期>，最终 SHA <短 SHA>）`。它是判断计划是否仍在进行的唯一标记，执行开始和整体交付时各更新一次。

## 规格依据

### 会话中定下的决定（2026-11-28，用户选“按推荐来”）

1. **用户真机检查集中在 M1 末尾一次做**：HDR10、杜比视界 P5 与 PotPlayer 对比、4K 真实片源、7.1 耳机、直通开关、功放直通、30 分钟断点续播。T01～T06 的 PR 把这些项写成“未验证（T07 用户检查）”照常合并；检查不通过时另开修复任务，不回滚已合并的 PR。
2. **开发和测试的数据不写 C 盘**：数据根目录取环境变量 `CINEGLOSS_DATA_DIR`，未设置时为 `%LOCALAPPDATA%\CineGloss\`（做法同 `CINEGLOSS_DEPS_DIR`）。开发启动脚本把它设为 `<仓库>\tmp\appdata\`；测试一律用 `<仓库>\tmp\test-runs\` 下的临时目录，不用 `Path.GetTempPath()`。
3. **命令行打开文件保留为正式功能**：`CineGloss.exe <视频路径>` 直接进入播放页；退出播放页回到首页。
4. **任务顺序**：mpv-client → storage-foundation → video-surface → player-page → history-shell → audio。history-shell 在 audio 之前，因为音频两项设置要加进 history-shell 建的设置页；storage-foundation 提到 video-surface 之前，因为开播耗时（NFR-02）要写进它提供的日志。
5. **本计划不设“执行授权”节**：M1 不建仓库、不装软件、不推 tag，没有 roadmap 2.6 里需要确认的操作；推分支、开 PR、CI 绿灯后自行 squash 合并是 roadmap 2.1 的固定流程。

### 规划时补定的细节（规格没写，按此执行）

| 项 | 决定 |
| --- | --- |
| 键盘音量步长 | ↑ / ↓ 每次 ±5，范围 0～100；不跨视频记忆，每次打开为 100 |
| 键盘跳转 | ← / → 为 ∓5 秒（键盘表 6.3），夹在 0 到总时长之间 |
| 屏幕上方短暂提示 | 显示 2 秒；文案：`音轨：<音轨名>`、`倍速 1.25×`、`音量 55` |
| 时间文字 | 不足 1 小时 `mm:ss`，否则 `h:mm:ss`；控制栏 `当前 / 总时长`，最近观看 `看到 <时间>` |
| 观看时间文字 | 本地时间 `yyyy-MM-dd HH:mm` |
| 音轨名 | `<标题，没有时用语言代码，都没有时为“音轨 <id>”> · <编码> <声道>`；编码 `ac3→AC3`、`eac3→E-AC3`、`truehd→TrueHD`、`dts→DTS`（有 `codec-profile` 且以 DTS 开头时用它，如 `DTS-HD MA`）、`aac→AAC`、`flac→FLAC`、`opus→Opus`、`mp3→MP3`、`pcm_*→PCM`，其余转大写；声道数 1/2/6/8 写 `1.0`/`2.0`/`5.1`/`7.1`，其他写 `<n> 声道`，未知则省略 |
| 实际输出文字（T06） | `audio-out-params.format` 以 `spdif-` 开头：`直通：<编码>`（编码按上一行映射 `audio-codec-name`）；否则 `PCM <声道>`，声道取 `hr-channels`，去掉括号部分（`5.1(side)→5.1`），`stereo→2.0`、`mono→1.0`；没有输出参数时不显示 |
| 打不开文件 | 弹窗标题“无法播放这个文件”，正文为 mpv 的错误文字，按钮“确定”，然后退出播放页；日志记 `playback.failed` |
| 保存的音频设备已不存在 | 打开视频时改用 `auto`，设置里的值不改 |
| 首页（M1） | 只显示“打开文件（Ctrl + O 打开本地视频播放）”一张大卡片；“添加文件夹”到 M6 再加 |
| 左侧导航（M1） | 只有首页、最近观看，底部设置；电影、电视剧到 M6 再加 |
| 控制栏（M1） | 只放 M1 能用的按钮：播放 / 暂停、音量、时间；右侧音轨、倍速、全屏；进度条固定灰色（未翻译）。上一句、下一句、显示模式、字幕轨、翻译、右侧面板开关不显示，到所属里程碑再加 |
| Esc 与全屏 | Esc 按键表 6.3 走返回顺序（菜单 → 退出播放页），不单独退出全屏；退出播放页时恢复窗口模式 |
| 最近观看的缩略图、翻译状态 | 缩略图用占位图（截帧在 M6），进度条照常；翻译状态一律写“未翻译” |
| 全部清空确认框 | 标题“全部清空观看记录？”，正文“所有观看记录和播放位置都会被删除，翻译缓存不受影响”（UX-BRW-09 原文），按钮“清空”“取消” |
| 文件选择框 | WinAppSDK 1.8 的 `Microsoft.Windows.Storage.Pickers.FileOpenPicker`，过滤 `.mkv`、`.mp4` |
| `media_item.path` | `Path.GetFullPath` 后存储，`UNIQUE COLLATE NOCASE`；同一路径的大小或修改时间变化时更新这两列，保留媒体 ID |
| 数据库版本比程序新 | 迁移抛 `InvalidOperationException`，启动失败并写日志，不改库 |

### 规划时核实的事实（2026-11-28）

- **libmpv 探测**（规划时用 `E:\watch\tmp\deps\libmpv\extracted\libmpv-2.dll` 和 `tmp/samples/sample.mkv` 跑了一个临时程序，`vo=null`、`ao=null`、`hwdec=no`）：
  - `mpv-version` 为 `mpv v0.42.0`，头文件 `MPV_CLIENT_API_VERSION` 为 2.6。
  - 架构表里的全部初始化选项（`vo`、`gpu-api`、`gpu-context`、`d3d11-output-mode=composition`、`d3d11-composition-size=640x360`、`hwdec=auto-safe`、`target-colorspace-hint`、`target-peak=auto`、`sub-visibility`、`secondary-sub-visibility`、`keep-open`、`input-default-bindings`、`input-vo-keyboard`、`osc`、`audio-spdif=`、`audio-exclusive`、`audio-channels=auto-safe`）用 `mpv_set_option_string` 设置均返回 0。
  - `mpv_get_property_string` 取 `track-list`、`video-params`、`audio-out-params`、`audio-device-list` 返回 JSON 文本。音轨字段：`id`（按类型各自从 1 编号）、`type`（`video`/`audio`/`sub`）、`title`、`lang`、`codec`、`codec-profile`（可缺）、`demux-channel-count`、`default`、`forced`、`external`、`selected`。
  - `sample.mkv`：`duration` 为 `60.032000`；音轨 `1`（AC3、6 声道、标题 `5.1`）、`2`（FLAC、8 声道、标题 `7.1`）；字幕轨 4 条，mpv 自动选中了强制轨 `3`。
  - 暂停后 `seek 30 absolute+exact`，收到 `MPV_EVENT_PLAYBACK_RESTART`（21）后 `time-pos` 为 `30.000000`；暂停中设 `aid=2`，位置保持 30.000，`audio-out-params` 变为 8 声道 `7.1`、`format` `s32`；`speed=1.5` 立即生效。
  - `keep-open=yes` 时播到结尾 `eof-reached=yes`，`time-pos` 约 59.99，`idle-active=no`。
  - 事件编号：`SHUTDOWN`=1、`LOG_MESSAGE`=2、`START_FILE`=6、`END_FILE`=7、`FILE_LOADED`=8、`VIDEO_RECONFIG`=17、`AUDIO_RECONFIG`=18、`PLAYBACK_RESTART`=21、`PROPERTY_CHANGE`=22。格式编号：`STRING`=1、`FLAG`=3、`INT64`=4、`DOUBLE`=5、`NODE`=6。`mpv_event` 布局为 `int event_id; int error; uint64 reply_userdata; void* data`；`mpv_event_property` 为 `char* name; int format; void* data`；`mpv_event_end_file` 为 `int reason; int error; int64 playlist_entry_id; …`。
  - `audio-device-list` 第一项为 `{"name":"auto","description":"Autoselect device"}`，其余为 `wasapi/{GUID}`。本机读到 3 个 WASAPI 端点，没有 HDMI 端点，所以 PLY-03 预计记为未验证。
  - `vo=null` 时 `display-swapchain`、`video-target-params` 取不到值（预期如此，需要真实视频输出）。
- **WinAppSDK 1.8**（本机 NuGet 缓存 `microsoft.windowsappsdk.winui/1.8.260803003`、`microsoft.windowsappsdk.interactiveexperiences/1.8.260708001`）：
  - `include/microsoft.ui.xaml.media.dxinterop.idl`：`ISwapChainPanelNative` 的 IID 为 `63aad0b8-7c24-40ff-85a8-640d944cc325`，继承 `IUnknown`，第一个方法是 `HRESULT SetSwapChain(IDXGISwapChain*)`，所以位于 vtable 第 3 槽。
  - `Microsoft.Graphics.Display.DisplayInformation` 有 `CreateForWindowId(WindowId)`（要在有 `DispatcherQueue` 的线程调用）、`AdvancedColorInfoChanged` 事件、`GetAdvancedColorInfo()`。本计划按 architecture-player 1.2 用 DXGI 读 HDR 状态和亮度，只把 `AdvancedColorInfoChanged` 当作“高级颜色信息变化”的触发器。
- **ffmpeg 9.1 essentials**（`tmp/deps/ffmpeg`）带 `libx265` 和 `libaom-av1` 编码器，可以生成 HEVC 10 位 HDR10 元数据样片和 AV1 样片。
- **NuGet**：`Microsoft.Data.Sqlite`、`Microsoft.Extensions.DependencyInjection` 已有 11.0.0，本项目是 .NET 10，取 10.0.x 最新补丁 10.0.15；`CommunityToolkit.Mvvm` 最新 8.4.2；`Microsoft.Windows.CsWin32` 最新 0.3.371（仅开发依赖）。
- **现有代码**：
  - `source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs` 只枚举 `source/` 下一层目录里的 csproj，新增 `source/tests/*` 测试项目不会触发 `Every_source_project_has_a_rule`；它已允许 Presentation 引用 `CommunityToolkit.Mvvm`。
  - App.Windows 已把 `$(DepsDir)libmpv\extracted\libmpv-2.dll` 复制到输出目录；`Program.Main` 先跑 `VelopackApp.Build().Run()`，再 `Application.Start`。
  - CI 在构建前下载 libmpv 和工具、生成 `tmp/samples/`，所以 Infrastructure 集成测试在 CI 上有样片和 DLL。
  - `package-smoke.yml` 只在打包相关文件变化时运行，M1 不会触发它。
  - M0 已卸载本机 winget 装的 ffmpeg 和 mkvtoolnix，工具都从 `tmp/deps/` 取。
  - 推送时直连 `github.com:443` 可能超时；M0 改用本机代理 `127.0.0.1:10808`，按命令传入 Git 配置。
- **鼠标指针**：WinUI 3 的 `UIElement.ProtectedCursor` 只能在子类里设，没有隐藏指针的现成形状（Microsoft Learn：UIElement.ProtectedCursor）。本计划先用 Win32 `ShowCursor`，并用外部进程的 `GetCursorInfo` 核对；不行就按 T04“失败与回滚”处理。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文。
- 流程（roadmap 2.1）：
  - 每个任务一个分支 `m1/<名称>` 和一个 PR，分支从最新的 `main` 拉出；
  - 提交信息带类型前缀和任务编号，末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`。描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前先自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 本任务验收满足、`gh pr checks <号>` 全部 `pass` 后，`gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；只改文档的 PR（T07）没有检查，`gh pr checks` 报告无检查时直接合并。
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 结果只用 `gh pr checks <号>`、`gh run list`、`gh run view` 读取；运行未结束时等它结束再读，不写轮询脚本。失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 仓库里不放密钥、个人数据、影视字幕原文（C-02）。用户的真实片源路径只写进 `CLAUDE.local.md`（不入库），不写进计划、验收、日志和 PR。
- **数据目录**：任何开发启动都通过 `scripts/Start-App.ps1`，它在 `CINEGLOSS_DATA_DIR` 未设置时设为 `<仓库>\tmp\appdata\`；直接运行 `CineGloss.exe` 前先设好该变量。测试的临时目录在 `<仓库>\tmp\test-runs\<Guid>\`，测试结束删除；删除前先 `SqliteConnection.ClearAllPools()`，否则 Windows 上文件被占用。
- **日志白名单**（architecture 第 5 节）：每行是 `<本地时间 ISO 8601> <事件名> <key=value …>`。M1 只写这些事件和字段，不写文件路径、文件名、片名、设备 GUID：
  - `app.started version=`
  - `playback.started ms= codec= width= height= hwdec=`（`ms` 为从调用 `OpenAsync` 到首次 `PLAYBACK_RESTART`）
  - `playback.failed reason=`（mpv 错误文字）
  - `display.hdr enabled= peak= scale=`（`scale` 为播放页的 `CompositionScaleX`）
  - `video.target trc= peak=`（`video-target-params` 的 `gamma`、`max-luma`，取不到写 `unknown`）
  - `audio.output format= channels= spdif=`（T06）
- C# 代码：可空引用开启，警告视为错误；用 P/Invoke 或 CsWin32 的项目单独设 `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`。App.Windows 里引用 `Windows.*` 命名空间（含 CsWin32 生成的 `Windows.Win32`）时用文件顶部的 `using` 或 `global::Windows.`，因为 `CineGloss.App.Windows` 里的 `Windows` 会解析到自身。不写占位类型；接口只加本计划用到的成员，architecture 2.2 里 `IPlaybackEngine.SetEngineSubtitle` 到 M2 再加。
- 依赖方向（architecture 第 2 节）：Core 不加包；Presentation 只加 `CommunityToolkit.Mvvm`，不引用 Infrastructure 和 WinUI 类型；Infrastructure 不用 Windows 专用 API（`ao=wasapi`、d3d11 选项由 App.Windows 传入）。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/`、本计划集文件夹 `docs/tasks/2026-11-28-m1-playback/`、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture.md`、`docs/architecture/architecture-player.md`、`E:\watch\CLAUDE.local.md`（只在用户给出片源路径时），以及 `E:\watch\tmp\` 下的临时目录。
- 禁止：读取或复制 `E:\电影翻译` 的 `private/`、`data/`；改动与本计划无关的用户文件；改 `.github/workflows/`（M1 不需要改 CI）；在 C 盘写测试数据或开发数据。
- 外部操作：只有上面“流程”里的推分支、开 PR、合并；其余（发布、推 tag、改仓库设置、安装软件、改系统设置如显示缩放和 HDR 开关）都不做。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条主流程；CI 跑全部测试。界面检查用 `scripts/Invoke-AppWindow.ps1` 截图并读图，判据写在各步骤里。需要用户眼睛、耳朵或设备的项记为“未验证（T07 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| composition 交换链挂进 `SwapChainPanel` 后黑屏，或尺寸、缩放不对 | 有画面、铺满面板、随窗口尺寸变化 | T03 步骤 5（最小挂接截图）、步骤 9（两种窗口尺寸）；失败按 T03“失败与回滚” |
| 事件线程在释放时死锁，或在 UI 线程上阻塞 | `DisposeAsync` 5 秒内完成，界面线程不调用 `mpv_terminate_destroy` | T01 测试 `Dispose_completes_within_five_seconds`；T03 步骤 7 退出播放页检查 |
| 显示器 HDR 关闭、或取不到 `IDXGIOutput6` | `target-peak=auto`，照常播放 | T03 测试 `TargetPeak_is_auto_when_hdr_off_or_unknown_luminance`、步骤 10 日志 |
| 播放中频繁写观看记录拖慢界面 | 只每 5 秒、暂停时、关闭时写，不按 `time-pos` 事件写 | T05 测试 `Saves_every_five_seconds_while_playing`、`Does_not_save_periodically_while_paused` |
| 设置文件损坏或值非法 | 备份为 `settings.json.bad`，用默认值，应用照常启动 | T02 测试 `Corrupt_file_is_backed_up_and_defaults_are_used`、`Invalid_threshold_falls_back_to_three` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/Directory.Packages.props` | 新增 4 个包版本 | T01～T04 各加自己的 |
| `source/CineGloss.slnx` | 加入 `tests/CineGloss.Infrastructure.Tests`、`tests/CineGloss.Presentation.Tests` | T01、T04 |
| `source/tests/Directory.Build.props`、`source/tests/Shared/TestPaths.cs` | 测试共用的仓库根、样片目录、临时目录定位 | T01 |
| `source/CineGloss.Core/Playback/*.cs` | `IPlaybackEngine`、`PlaybackState`、`MediaTrack`、`IVideoSource`、`VideoIdentity`、`IVideoSourceFactory`、`PlaybackOpenException`、`DisplayHdrState`（T03）、`WatchRecord` 与 `ResumePolicy`（T05）、`AudioOutputInfo` 与 `AudioDevice`、`IAudioDeviceCatalog`（T06） | T01、T03、T05、T06 |
| `source/CineGloss.Core/Library/MediaItem.cs` | 媒体项模型（M1 字段） | T02 |
| `source/CineGloss.Core/Abstractions/*.cs` | `IClock`、`IAppLog`、`AppSettings`、`PlaybackSettings`、`ISettingsStore`、`IMediaItemRepository`、`IWatchHistoryRepository`（T05） | T02、T05、T06 |
| `source/CineGloss.Core/Input/*.cs` | `InputAction`、`InputCommand`、`InputKey`、`KeyChord`、`KeyboardBindings` | T04 |
| `source/CineGloss.Infrastructure/Mpv/*.cs` | libmpv P/Invoke、事件线程、`MpvPlaybackEngine`、`IMpvVideoOutput`、`MpvTrackListParser`；T06 加 `MpvAudioOptions`、`MpvAudioDeviceCatalog` | T01、T06 |
| `source/CineGloss.Infrastructure/Playback/LocalFileVideoSource*.cs` | 本地文件的 `IVideoSource` 与工厂 | T01 |
| `source/CineGloss.Infrastructure/Storage/*.cs`、`Storage/Migrations/*.sql` | `AppDataPaths`、`SqliteDatabase`、`SqliteMigrator`、仓储、`JsonSettingsStore`、`FileAppLog`、`SystemClock` | T02、T05 |
| `source/CineGloss.Presentation/**` | `IUiDispatcher`、`ITimer`、`PlayerSession`、`PlayerViewModel`、`ControlsAutoHide`、`TimeText`、`AudioTrackLabel`；T05 加导航栈、启动播放、最近观看、设置、记录进度；T06 加 `AudioOutputText` | T03～T06 |
| `source/CineGloss.App.Windows/**` | 依赖注入组装、`PlayerPage`、`SwapChainBinder`、`NativeSwapChainPanel`、`DisplayHdrMonitor`、`WindowsMpvOptions`、键盘转换、指针隐藏；T05 加 `ShellPage`、首页、最近观看页、设置页、标题栏 | T03～T06 |
| `source/tests/CineGloss.Infrastructure.Tests/**` | mpv 集成测试、存储测试、音频选项测试 | T01、T02、T05、T06 |
| `source/tests/CineGloss.Presentation.Tests/**` | ViewModel 与页面规则测试，假调度器、假定时器、假引擎 | T04～T06 |
| `source/tests/CineGloss.Core.Tests/**` | 新增：`TargetPeakTests`、`KeyboardBindingsTests`、`ResumePolicyTests` | T03～T05 |
| `scripts/Start-App.ps1`、`scripts/Invoke-AppWindow.ps1` | 带开发数据目录启动应用；对运行中的窗口截图、改尺寸、点击、按键、查指针状态 | T03 |
| `scripts/New-DecodeSamples.ps1` | 本机生成 H.264 / HEVC HDR10 / AV1 的 1080p 和 4K 解码样片到 `tmp/samples/decode/`（不进 CI） | T03 |
| `docs/tasks/2026-11-28-m1-playback/acceptance.md`、`record.md` | 验收结果；过程决定 | 各任务登记，T07 收尾 |
| `docs/architecture/architecture.md`、`architecture-player.md`、`docs/roadmap.md`、`docs/status.md` | 接口与实现标注同步；里程碑状态 | 各任务按步骤 |

### 共享接口

以下名称和签名在各任务中保持一致。命名空间为 `CineGloss.<项目>.<文件夹>`。

**Core.Playback（T01）**

```csharp
public sealed record VideoIdentity(string Path, long Size, DateTimeOffset LastWriteTimeUtc);
public interface IVideoSource {
    string PlaybackUri { get; }
    ValueTask<Stream> OpenReadAsync(CancellationToken ct);
    VideoIdentity Identity { get; }
}
public interface IVideoSourceFactory { IVideoSource? TryCreate(string path); }   // 文件不存在时返回 null
public enum MediaTrackKind { Video, Audio, Subtitle }
public sealed record MediaTrack(string Id, MediaTrackKind Kind, string? Title, string? Language,
    string? Codec, string? CodecProfile, int? ChannelCount, bool IsDefault, bool IsForced, bool IsExternal, bool IsSelected);
public sealed record VideoParams(int Width, int Height, string? Primaries, string? Gamma);
public sealed record PlaybackState(
    TimeSpan Position, TimeSpan? Duration, bool IsPaused, double Speed, double Volume,
    IReadOnlyList<MediaTrack> Tracks, string? SelectedAudioTrackId,
    bool IsLoaded, bool HasStarted, bool IsEnded, VideoParams? Video)
{
    public static PlaybackState Initial { get; }   // 位置 0、无时长、未暂停、倍速 1、音量 100、空轨道、其余 false/null
    public AudioOutputInfo? AudioOutput { get; init; }   // T06 加入
}
public interface IPlaybackEngine : IAsyncDisposable {
    ValueTask OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct); // FILE_LOADED 后完成；失败抛 PlaybackOpenException
    void SetPaused(bool paused);
    void Seek(TimeSpan position);          // seek <秒> absolute+exact
    void SetSpeed(double speed);
    void SetVolume(double volume);         // 0～100
    void SelectAudioTrack(string id);      // aid
    IObservable<PlaybackState> State { get; }   // 订阅时先收到当前状态
}
public sealed class PlaybackOpenException(string message) : Exception(message);
```

`IsLoaded` 在 `FILE_LOADED` 时为真；`HasStarted` 在之后第一次 `PLAYBACK_RESTART` 时为真；`IsEnded` 跟随 `eof-reached`。

**Core.Playback（T03、T05、T06）**

```csharp
public sealed record DisplayHdrState(bool IsHdrEnabled, double MaxLuminanceNits) {
    public double? TargetPeakNits { get; }   // HDR 开启且亮度 > 0 时为亮度，否则 null（即 target-peak=auto）
}
public sealed record WatchRecord(string MediaId, DateTimeOffset LastWatchedUtc, TimeSpan Position, TimeSpan? Duration, bool IsCompleted);
public static class ResumePolicy {
    public static bool IsCompleted(TimeSpan position, TimeSpan? duration, int thresholdPercent);
    public static TimeSpan? GetStartPosition(WatchRecord? record);   // 无记录或已看完 → null（从头）
}
public sealed record AudioOutputInfo(string? CodecName, string? Format, int ChannelCount, string? Channels);
public sealed record AudioDevice(string Name, string Description);
public interface IAudioDeviceCatalog { IReadOnlyList<AudioDevice> List(); }   // 第一项总是 auto
```

**Core.Library、Core.Abstractions（T02、T05）**

```csharp
public sealed record MediaItem(string Id, string Path, long Size, DateTimeOffset LastWriteTimeUtc, string Title); // Title 为不含扩展名的文件名
public interface IClock { DateTimeOffset UtcNow { get; } }
public interface IAppLog { void Write(string eventName, string fields); }   // fields 形如 "ms=812 codec=hevc"，只放白名单字段
public sealed record AppSettings { public PlaybackSettings Playback { get; init; } = new(); }
public sealed record PlaybackSettings {
    public int WatchedThresholdPercent { get; init; } = 3;   // 只允许 3、5、10
    public string AudioDevice { get; init; } = "auto";        // T06 加入
    public bool AudioPassthrough { get; init; }               // T06 加入
}
public interface ISettingsStore { AppSettings Current { get; } void Update(Func<AppSettings, AppSettings> change); event EventHandler? Changed; }
public interface IMediaItemRepository { MediaItem GetOrAdd(VideoIdentity identity); MediaItem? Find(string id); }
public sealed record WatchHistoryEntry(MediaItem Item, WatchRecord Record);
public interface IWatchHistoryRepository {
    void Save(WatchRecord record); WatchRecord? Find(string mediaId);
    IReadOnlyList<WatchHistoryEntry> List();   // 按 LastWatchedUtc 降序
    void Delete(string mediaId); void Clear();
}
```

**Core.Input（T04）**

```csharp
public enum InputAction { Point, Confirm, Back, TogglePlay, ShowLineTranslation, CycleSubtitleMode, PreviousCue, NextCue,
    RaiseVolume, LowerVolume, SeekBack, SeekForward, ReplayCue, TemporarySpeedUp, PointFirstWord, ToggleControls,
    ToggleSidePanel, Navigate, ToggleFullScreen, OpenFile }
public readonly record struct InputCommand(InputAction Action, int Amount = 0);   // 跳转为秒数，音量为步长
public enum InputKey { Space, A, D, S, T, M, L, Left, Right, Up, Down, F, Escape, O }
public readonly record struct KeyChord(InputKey Key, bool Control = false);
public static class KeyboardBindings { public static IReadOnlyDictionary<KeyChord, InputCommand> Default { get; } }
```

**Infrastructure（T01、T02、T06）**

```csharp
public interface IMpvVideoOutput {               // 只给 App.Windows 用
    event EventHandler? VideoReconfigured;        // 在事件线程上触发
    long GetSwapChainHandle();                    // display-swapchain，取不到为 0
    void SetCompositionSize(int width, int height);
    void SetTargetPeak(double? nits);             // null → "auto"
    string? GetPropertyString(string name);       // 诊断用：hwdec-current、video-target-params
}
public sealed class MpvPlaybackEngine : IPlaybackEngine, IMpvVideoOutput {
    public MpvPlaybackEngine(IEnumerable<KeyValuePair<string, string>> options,     // 在固定选项之后、mpv_initialize 之前设置
                             Action<string, string>? mpvLog = null);                 // 非 null 时请求 warn 级日志，回调 (prefix, text)，只供开发调试
}
public sealed class AppDataPaths {
    public AppDataPaths(string root);
    public static AppDataPaths Resolve(Func<string, string?> getEnvironmentVariable, string localApplicationData);
    public static AppDataPaths ResolveForCurrentUser();
    public string Root { get; } public string DatabaseFile { get; } public string SettingsFile { get; } public string LogsDirectory { get; }
    public void EnsureCreated();
}
public static class MpvAudioOptions {            // T06
    public const string PassthroughCodecs = "ac3,eac3,dts,dts-hd,truehd";
    public static IReadOnlyList<KeyValuePair<string, string>> Create(PlaybackSettings settings, IReadOnlyList<AudioDevice> available);
}
```

`MpvPlaybackEngine` 的固定选项：`keep-open=yes`、`input-default-bindings=no`、`input-vo-keyboard=no`、`osc=no`、`sub-visibility=no`、`secondary-sub-visibility=no`。

**Presentation（T03～T06）**

```csharp
public interface IUiDispatcher { void Post(Action action); }
public interface ITimer : IDisposable { event EventHandler? Tick; bool IsRunning { get; } void Start(); void Stop(); }
public interface ITimerFactory { ITimer Create(TimeSpan interval, bool repeating); }
public sealed record PlayerSession(string MediaId, string Title, IVideoSource Source, TimeSpan? StartAt);   // T03
public enum PlayerViewAction { None, CloseMenu, ExitPlayer, ToggleFullScreen }                              // T04
public enum PageKey { Home, Recent, Settings, Player }                                                       // T05
```

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | libmpv 绑定、事件线程、`MpvPlaybackEngine`、本地文件源；`Infrastructure.Tests` 集成测试；本计划集入库 | M0 已完成 | Core.Playback、Infrastructure.Mpv/Playback、测试项目、本计划集与规划改动的文档 |
| T02 | 数据目录、SQLite 迁移、`media_item`、`settings.json`、日志、时钟 | T01 已合并 | Core.Abstractions/Library、Infrastructure.Storage、测试、architecture 第 4 节 |
| T03 | 交换链挂接、缩放、HDR 亮度、命令行打开、依赖注入、开播耗时；开发启动与截图脚本；解码样片 | T02 已合并 | App.Windows、Presentation（`PlayerSession`）、Core（`DisplayHdrState`）、`scripts/`、architecture-player 第 1 节 |
| T04 | 播放页控制栏、淡出、键盘、菜单、全屏、指针隐藏、`PlayerViewModel` | T03 已合并 | Presentation、Core.Input、App.Windows 播放页、`Presentation.Tests`、architecture-player 5.1 |
| T05 | 主窗口骨架、首页、最近观看、断点续播、导航栈、找不到源文件、设置页与看完阈值 | T04 已合并 | Presentation、Core.Playback、Infrastructure.Storage、App.Windows |
| T06 | 音频设备与直通设置、实际输出显示；本机打包启动检查 | T05 已合并 | Infrastructure.Mpv、Presentation、App.Windows、Core.Playback |
| T07 | 用户真机检查结果、M1 收尾文档 | T06 已合并、用户给出检查结果 | `acceptance.md`、`record.md`、`status.md`、本计划、`CLAUDE.local.md` |

## T01：libmpv 客户端与播放引擎

**目标与验收：** Infrastructure 里有自写的 libmpv P/Invoke 绑定、一条专用事件线程和 `MpvPlaybackEngine : IPlaybackEngine, IMpvVideoOutput`。集成测试用合成样片在 `vo=null`、`ao=null`、`hwdec=no` 下覆盖：打开、时长、轨道列表、带起始位置打开、暂停时精确跳转、切音轨不丢位置、倍速、音量、播完停住、打不开时报错、释放不卡死（roadmap m1/mpv-client，architecture-player 1.3）。本地和 CI 都通过。

**依赖与已知事实：** “规格依据”的 libmpv 探测结果（事件编号、结构布局、字段名、`track-list` 为 JSON、暂停跳转精确）。样片 `tmp/samples/sample.mkv`、`sample.mp4` 由 `scripts/New-TestSamples.ps1` 生成，CI 已在构建前生成。本计划集和 roadmap、status 的规划改动尚未提交，随本任务提交。

**阅读入口：** architecture.md 2.2（`IPlaybackEngine`、`IVideoSource`）、第 3 节（mpv 事件线程）；architecture-player 1.3；本计划“共享接口”Core.Playback 与 Infrastructure 两段；`E:\watch\tmp\deps\libmpv\extracted\include\mpv\client.h`（函数签名）。

**Files：**

- Create：
  - `source/CineGloss.Core/Playback/IPlaybackEngine.cs`、`PlaybackState.cs`、`MediaTrack.cs`、`IVideoSource.cs`（含 `VideoIdentity`、`IVideoSourceFactory`）、`PlaybackOpenException.cs`；
  - `source/CineGloss.Infrastructure/Mpv/MpvNative.cs`（`[LibraryImport("libmpv-2", StringMarshalling = Utf8)]` 的函数与 `MpvEvent`、`MpvEventProperty`、`MpvEventEndFile` 结构）、`MpvException.cs`、`MpvTrackListParser.cs`、`MpvPlaybackEngine.cs`、`IMpvVideoOutput.cs`、`StateObservable.cs`（最新值广播：新订阅者先收到当前值）；
  - `source/CineGloss.Infrastructure/Playback/LocalFileVideoSource.cs`、`LocalFileVideoSourceFactory.cs`；
  - `source/tests/Shared/TestPaths.cs`（`RepoRoot`：从 `AppContext.BaseDirectory` 向上找含 `source/CineGloss.slnx` 的目录；`SamplesDir` = `<RepoRoot>/tmp/samples`；`NewTempDirectory()` 在 `<RepoRoot>/tmp/test-runs/<Guid>/` 建目录）；
  - `source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj`、`Mpv/MpvTrackListParserTests.cs`、`Mpv/MpvPlaybackEngineTests.cs`、`Mpv/EngineTestExtensions.cs`（`WaitForAsync(this IPlaybackEngine, Func<PlaybackState,bool>, TimeSpan)`，超时抛出并带最后一次状态）。
- Modify：
  - `source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj`（`AllowUnsafeBlocks`）；
  - `source/tests/Directory.Build.props`（`<Compile Include="$(MSBuildThisFileDirectory)Shared/**/*.cs" />`）；
  - `source/CineGloss.slnx`（加 Infrastructure.Tests）；
  - `docs/architecture/architecture.md` 2.2 的 `IPlaybackEngine` 片段：加 `SetVolume(double volume)`，`SetEngineSubtitle` 注明“M2 加入”；版本行改为 v1.5，写明本次改动；
  - 本计划“计划状态”改为“执行中”。
- Test：`MpvTrackListParserTests`、`MpvPlaybackEngineTests`。
- 允许写入：上述文件；本计划集文件夹、`docs/roadmap.md`、`docs/status.md` 的规划改动随本任务提交。
- 禁止写入：App.Windows、Presentation。

**Interfaces：**

- Consumes：不适用。
- Produces：“共享接口”Core.Playback（T01）全部类型；`MpvPlaybackEngine`、`IMpvVideoOutput`；`LocalFileVideoSource`、`LocalFileVideoSourceFactory : IVideoSourceFactory`；`TestPaths`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。CI 上 mpv 测试失败而本地通过时，读失败日志：缺 DLL 或样片就修测试项目的复制或路径；是时序问题就把等待条件改成等对应事件后的状态，不加固定延时，不放宽断言数值。

**结果：** PR #7 已合并（`ff36954`），CI 通过。

### 实施步骤

- [x] **步骤 1：开分支并提交规划文档**

运行目录：`E:\watch`。确认 `git status --short` 只有本计划集、`docs/roadmap.md`、`docs/status.md` 的改动；有其他改动时不暂存它们，照常继续。

```powershell
git switch main; git pull --ff-only; git switch -c m1/mpv-client
git add docs/tasks/2026-11-28-m1-playback docs/roadmap.md docs/status.md
git commit -m "docs: add M1 playback plan" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

然后把本计划“计划状态”改为“执行中”，随本任务代码提交。

- [x] **步骤 2：建 Infrastructure.Tests 项目**

csproj：`net10.0`，引用 `xunit.v3` 和 `..\..\CineGloss.Infrastructure\CineGloss.Infrastructure.csproj`；加 `<None Include="$(DepsDir)libmpv\extracted\libmpv-2.dll" Link="libmpv-2.dll" CopyToOutputDirectory="PreserveNewest" Visible="false" />`。加进 `CineGloss.slnx` 的 `/tests/` 文件夹。在 `tests/Directory.Build.props` 加共享文件的 `Compile`。

- [x] **步骤 3：写轨道解析测试（不需要 mpv）**

`MpvTrackListParserTests`，输入为探测得到的 JSON 形状（手写精简夹具，只含用到的字段）：

```csharp
[Fact] public void Parses_audio_tracks_with_channels_and_codec()
{
    var tracks = MpvTrackListParser.Parse("""
      [{"id":1,"type":"video","codec":"h264","selected":true},
       {"id":1,"type":"audio","title":"5.1","lang":"en","codec":"ac3","demux-channel-count":6,"default":true,"selected":true},
       {"id":2,"type":"audio","codec":"dts","codec-profile":"DTS-HD MA","demux-channel-count":8},
       {"id":3,"type":"sub","title":"Forced","lang":"en","codec":"subrip","forced":true,"external":false}]
      """);
    var first = tracks.Single(t => t.Kind == MediaTrackKind.Audio && t.Id == "1");
    Assert.Equal(("5.1", "en", "ac3", 6, true, true), (first.Title, first.Language, first.Codec, first.ChannelCount, first.IsDefault, first.IsSelected));
    var second = tracks.Single(t => t.Kind == MediaTrackKind.Audio && t.Id == "2");
    Assert.Equal(("DTS-HD MA", (string?)null, false), (second.CodecProfile, second.Title, second.IsSelected));
    Assert.True(tracks.Single(t => t.Kind == MediaTrackKind.Subtitle).IsForced);
}
[Fact] public void Unknown_track_types_are_skipped() { /* type "unknown" → 不出现在结果里 */ }
[Fact] public void Empty_or_null_json_gives_empty_list() { /* "" 和 "[]" → 空列表 */ }
```

- [x] **步骤 4：写引擎集成测试**

`MpvPlaybackEngineTests`，每个测试新建引擎，选项 `vo=null`、`ao=null`、`hwdec=no`，`await using`。样片缺失时测试失败并提示运行 `scripts/New-TestSamples.ps1`（不跳过）。等待一律用 `WaitForAsync`，超时 10 秒。

| 测试 | 关键断言 |
| --- | --- |
| `Open_reports_duration_and_tracks` | 打开 `sample.mkv` 后 `IsLoaded`；`Duration` 在 60.0±0.1 秒；音轨 2 条，Id `1`/`2`，声道 6/8，编码 `ac3`/`flac`，标题 `5.1`/`7.1`；字幕轨 4 条；视频轨 1 条；`Video` 宽 640、高 360 |
| `Open_mp4_reports_tracks` | `sample.mp4`：音轨 1 条（`aac`），字幕轨 1 条（`mov_text`），视频轨 1 条 |
| `Open_with_start_position_starts_there` | `startAt` 20 秒，`HasStarted` 后 `Position` 在 [19.5, 21.0] 秒 |
| `Seek_while_paused_lands_exactly` | `SetPaused(true)`，`Seek(30 s)`，等 `Position` 在 30±0.05 秒且 `IsPaused` |
| `Selecting_audio_track_keeps_position` | 暂停于 30 秒，`SelectAudioTrack("2")`，1 秒内 `SelectedAudioTrackId == "2"`，`Position` 仍在 30±0.05 秒（PLY-05） |
| `Speed_and_volume_apply_within_one_second` | `SetSpeed(1.5)`、`SetVolume(50)`，1 秒内状态为 1.5 和 50 |
| `Playback_stops_at_end_with_keep_open` | `Seek(59.5 s)` 后播放，5 秒内 `IsEnded`，`Position` ≥ 59.0 秒 |
| `Opening_missing_file_throws` | 打开 `<临时目录>/missing.mkv` 抛 `PlaybackOpenException` |
| `Dispose_completes_within_five_seconds` | 播放中 `DisposeAsync` 在 5 秒内完成 |
| `New_subscriber_receives_current_state` | 打开后再订阅 `State`，第一条就是 `IsLoaded == true` |
| `Log_callback_receives_messages_when_requested` | 传入 `mpvLog` 回调后打开不存在的文件，回调至少被调用一次 |

- [x] **步骤 5：运行测试，确认因类型未实现而编译失败**

```powershell
dotnet build source/CineGloss.slnx -c Debug
```

预期：缺少 `MpvTrackListParser`、`MpvPlaybackEngine` 等类型而失败。

- [x] **步骤 6：实现 Core 类型与 `LocalFileVideoSource`**

按“共享接口”写 Core.Playback 类型。`LocalFileVideoSource(string path)`：`PlaybackUri` 为 `Path.GetFullPath(path)`；`Identity` 取 `FileInfo` 的长度和 `LastWriteTimeUtc`；`OpenReadAsync` 返回 `FileShare.Read`、`useAsync: true` 的 `FileStream`。工厂在文件不存在时返回 `null`。

- [x] **步骤 7：实现 P/Invoke 和 `MpvPlaybackEngine`**

- `MpvNative`：`mpv_create`、`mpv_initialize`、`mpv_terminate_destroy`、`mpv_set_option_string`、`mpv_set_property_string`、`mpv_get_property_string`、`mpv_free`、`mpv_command`（参数为以 `null` 结尾的 `string?[]`）、`mpv_observe_property`、`mpv_wait_event`、`mpv_wakeup`、`mpv_error_string`、`mpv_request_log_messages`。返回值 < 0 时抛 `MpvException(int code, string message)`。
- 构造时 `mpvLog` 非 null：`mpv_request_log_messages(handle, "warn")`，事件线程收到 `LOG_MESSAGE` 时用 `mpv_event_log_message` 的 `prefix`、`text` 回调。
- 构造：`mpv_create` → 固定选项 → 调用方选项 → `mpv_initialize` → 订阅属性：`time-pos`、`duration`、`speed`、`volume`（DOUBLE），`pause`、`eof-reached`（FLAG），`track-list`、`aid`、`video-params`（STRING）→ 启动名为 `mpv-events` 的后台线程，循环 `mpv_wait_event(handle, -1)`。
- 事件处理：
  - `PROPERTY_CHANGE`：`format` 为 0 时视为不可用（时长置 null 等），其余按订阅格式读 `data`，生成新的 `PlaybackState` 并广播。`aid` 为 `no` 时 `SelectedAudioTrackId` 为 null。
  - `FILE_LOADED`：`IsLoaded = true`，完成 `OpenAsync`。
  - `PLAYBACK_RESTART`：已加载且 `HasStarted` 为假时置真。
  - `END_FILE` 且 `error` < 0：`OpenAsync` 以 `PlaybackOpenException(mpv_error_string(error))` 失败。
  - `VIDEO_RECONFIG`：触发 `VideoReconfigured`。
  - `SHUTDOWN`：退出循环。
- `OpenAsync`：命令 `loadfile <PlaybackUri> replace -1 start=<秒>`（没有 `startAt` 时不带第四个参数），秒数用 `CultureInfo.InvariantCulture`；`ct` 取消时 `OpenAsync` 抛 `OperationCanceledException`。
- 控制方法直接设属性：`pause`、`speed`、`volume`、`aid`；`Seek` 用命令 `seek <秒> absolute+exact`。`IMpvVideoOutput` 的方法：`display-swapchain` 用 `mpv_get_property_string` 后解析为 `long`；`SetCompositionSize` 设 `d3d11-composition-size` 为 `<宽>x<高>`；`SetTargetPeak` 设 `target-peak`。
- `DisposeAsync`：置标志 → `mpv_wakeup` → 在线程池上等事件线程结束（最多 5 秒）→ `mpv_terminate_destroy` → 完成所有观察者。不在调用线程上阻塞等待。

- [x] **步骤 8：运行测试，确认通过**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
```

预期：构建 0 警告 0 错误；两个测试项目全部通过，退出码 0。

- [x] **步骤 9：更新 architecture 2.2 并登记验收**

按 Files 改 `architecture.md`；在 `acceptance.md` 把 A01 记为通过，依据写测试数量和日期。

- [x] **步骤 10：提交、开 PR、合并**

```powershell
git add source/CineGloss.Core/Playback source/CineGloss.Infrastructure source/tests docs/architecture/architecture.md docs/tasks/2026-11-28-m1-playback
git commit -m "feat: add libmpv playback engine (T01)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/mpv-client
gh pr create --title "feat: add libmpv playback engine (T01)" --body-file tmp/pr-body.md
```

`gh pr checks <号>` 全部 `pass` 后按“全局约束”合并。把合并提交的短 SHA 写进本任务“结果”行（这次计划更新随 T02 提交）。

## T02：存储基础

**目标与验收：** 数据目录按 `CINEGLOSS_DATA_DIR` 优先、否则 `%LOCALAPPDATA%\CineGloss\` 解析；SQLite 主库用 `PRAGMA user_version` 加内嵌 SQL 顺序迁移，在一个事务里升级，WAL 模式；`media_item` 只建单个文件需要的字段，`GetOrAdd` 按路径找到或新建媒体 ID；`settings.json` 原子写入、损坏时备份并用默认值；日志按天滚动保留 7 天。临时库测试覆盖迁移、重复升级、版本过新、脚本失败回滚、读写（roadmap m1/storage-foundation，architecture 第 4 节）。

**依赖与已知事实：** T01 已合并，`Infrastructure.Tests` 和 `TestPaths` 可用。“规格依据”定下了 `media_item.path` 的规则和数据库版本过新时的行为。

**阅读入口：** architecture.md 第 4 节、4.1 节（`media_item` 字段职责）、第 5 节（日志规则）；本计划“共享接口”Core.Library、Core.Abstractions、`AppDataPaths`；“全局约束”的日志白名单。

**Files：**

- Create：
  - `source/CineGloss.Core/Library/MediaItem.cs`；
  - `source/CineGloss.Core/Abstractions/IClock.cs`、`IAppLog.cs`、`AppSettings.cs`（含 `PlaybackSettings`，本任务只有 `WatchedThresholdPercent`）、`ISettingsStore.cs`、`IMediaItemRepository.cs`；
  - `source/CineGloss.Infrastructure/Storage/AppDataPaths.cs`、`SqliteDatabase.cs`（连接字符串、`OpenConnection()` 打开后执行 `PRAGMA foreign_keys=ON`）、`SqliteMigrator.cs`、`Migrations/0001_media_item.sql`、`SqliteMediaItemRepository.cs`、`JsonSettingsStore.cs`、`FileAppLog.cs`、`SystemClock.cs`；
  - `source/tests/CineGloss.Infrastructure.Tests/Storage/AppDataPathsTests.cs`、`SqliteMigratorTests.cs`、`SqliteMediaItemRepositoryTests.cs`、`JsonSettingsStoreTests.cs`、`FileAppLogTests.cs`。
- Modify：
  - `source/Directory.Packages.props`：`Microsoft.Data.Sqlite` 10.0.15；
  - `source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj`：引用 `Microsoft.Data.Sqlite`；`<EmbeddedResource Include="Storage/Migrations/*.sql" LogicalName="migrations/%(Filename)%(Extension)" />`；
  - `docs/architecture/architecture.md` 第 4 节：开头标注改为“根目录、主数据库迁移、`media_item`、`settings.json`、日志已实现（M1）；其余表和缓存目录仍是目标规则，尚未实现”；根目录一句后加“开发和测试可用环境变量 `CINEGLOSS_DATA_DIR` 改到别处（如 `<仓库>\tmp\appdata\`），未设置时用默认位置”；版本行改为 v1.6。
- Test：上述 5 个测试类。
- 允许写入：上述文件。
- 禁止写入：App.Windows、Presentation。

**Interfaces：**

- Consumes：T01 的 `VideoIdentity`、`TestPaths`。
- Produces：`MediaItem`、`IClock`、`IAppLog`、`AppSettings`、`PlaybackSettings`、`ISettingsStore`、`IMediaItemRepository`；`AppDataPaths`、`SqliteDatabase`、`SqliteMigrator`、`SqliteMediaItemRepository`、`JsonSettingsStore`、`FileAppLog`、`SystemClock`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** PR #8 已合并（`a1beafc`），CI 通过。

### 实施步骤

- [x] **步骤 1：开分支**

```powershell
git switch main; git pull --ff-only; git switch -c m1/storage-foundation
```

- [x] **步骤 2：写存储测试**

全部用 `TestPaths.NewTempDirectory()`，`Dispose` 时 `SqliteConnection.ClearAllPools()` 后删除目录。

| 测试 | 关键断言 |
| --- | --- |
| `AppDataPathsTests.Environment_variable_overrides_default` | `Resolve(n => n == "CINEGLOSS_DATA_DIR" ? @"E:\x\data" : null, @"C:\Users\u\AppData\Local")` 的 `Root` 为 `E:\x\data`，`DatabaseFile` 为 `E:\x\data\Data\cinegloss.db`，`SettingsFile` 为 `…\Settings\settings.json`，`LogsDirectory` 为 `…\Logs` |
| `AppDataPathsTests.Default_is_local_app_data_cinegloss` | 变量为空字符串或 null 时 `Root` 为 `C:\Users\u\AppData\Local\CineGloss` |
| `SqliteMigratorTests.Fresh_database_reaches_latest_version` | 内嵌脚本迁移后 `user_version` 等于最大版本号，`media_item` 表存在，`journal_mode` 为 `wal` |
| `SqliteMigratorTests.Running_twice_is_a_no_op` | 第二次迁移不执行任何脚本，版本不变 |
| `SqliteMigratorTests.Upgrades_from_older_version` | 用测试脚本 `[(1, "CREATE TABLE a(x)"), (2, "CREATE TABLE b(y)")]`：先只迁到 1，再给两条脚本迁移，版本为 2，两表都在 |
| `SqliteMigratorTests.Failing_script_rolls_back` | 脚本 2 为非法 SQL：抛异常，`user_version` 仍为 1，表 `b` 不存在 |
| `SqliteMigratorTests.Newer_database_is_rejected` | 库的 `user_version` 为 9、脚本最大为 1：抛 `InvalidOperationException`，版本仍为 9 |
| `SqliteMigratorTests.Version_gap_is_rejected` | 脚本版本 `[1, 3]`：抛 `InvalidOperationException` |
| `SqliteMediaItemRepositoryTests.GetOrAdd_creates_then_reuses_id` | 同一 `VideoIdentity` 两次得到同一 `Id`；`Title` 为不含扩展名的文件名 |
| `SqliteMediaItemRepositoryTests.Path_match_ignores_case_and_updates_identity` | 路径大小写不同、大小变化：`Id` 不变，`Size` 为新值 |
| `SqliteMediaItemRepositoryTests.Find_unknown_returns_null` | — |
| `JsonSettingsStoreTests.Missing_file_gives_defaults` | `WatchedThresholdPercent == 3` |
| `JsonSettingsStoreTests.Update_persists_and_raises_changed` | `Update` 改为 5 后 `Changed` 触发一次，新实例读到 5，目录里没有 `.tmp` 文件 |
| `JsonSettingsStoreTests.Corrupt_file_is_backed_up_and_defaults_are_used` | 文件内容 `{not json`：`Current` 为默认值，`settings.json.bad` 存在且内容为原文 |
| `JsonSettingsStoreTests.Invalid_threshold_falls_back_to_three` | 文件里阈值为 7 → `Current` 为 3 |
| `JsonSettingsStoreTests.Unknown_properties_are_ignored` | 多一个未知字段不报错 |
| `FileAppLogTests.Writes_one_line_per_event` | `Write("app.started", "version=1.0.0")` 后当天文件 `cinegloss-yyyyMMdd.log` 有一行，以事件名和字段结尾 |
| `FileAppLogTests.Prunes_files_older_than_seven_days` | 构造时目录里有 8 天前和 6 天前的日志：前者删除，后者保留（日期按文件名，用传入的 `IClock`） |

- [x] **步骤 3：运行测试，确认因类型未实现而编译失败**

```powershell
dotnet build source/CineGloss.slnx -c Debug
```

- [x] **步骤 4：实现**

- `0001_media_item.sql`：

```sql
CREATE TABLE media_item (
  id TEXT PRIMARY KEY,
  path TEXT NOT NULL UNIQUE COLLATE NOCASE,
  size INTEGER NOT NULL,
  last_write_utc INTEGER NOT NULL,
  title TEXT NOT NULL,
  created_utc INTEGER NOT NULL
);
```

  时间列存 Unix 毫秒；`id` 为 `Guid.NewGuid().ToString("N")`。
- `SqliteMigrator`：
  - `Migrate(SqliteConnection connection)` 用内嵌脚本，`Migrate(SqliteConnection connection, IReadOnlyList<(int Version, string Sql)> scripts)` 供测试；
  - 内嵌脚本按资源名 `migrations/NNNN_*.sql` 的数字排序，版本号须从 1 连续；
  - 先执行 `PRAGMA journal_mode=WAL`，再在一个事务里执行所有高于当前版本的脚本，最后 `PRAGMA user_version = N`。
- `SqliteDatabase(string databaseFile)`：构造时确保目录存在并迁移。
- `JsonSettingsStore(string settingsFile)`：
  - `System.Text.Json`，camelCase，缩进；
  - 写入先写 `settings.json.tmp`，再 `File.Move(tmp, file, overwrite: true)`；
  - 读失败时把原文件复制为 `settings.json.bad`（覆盖），再用默认值；阈值不是 3、5、10 时用 3；
  - `Update` 在锁内完成。
- `FileAppLog(string logsDirectory, IClock clock)`：锁内追加写入，时间用本地时间 `yyyy-MM-ddTHH:mm:ss.fffzzz`。

- [x] **步骤 5：运行测试，确认通过**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
```

预期：全部通过；`tmp/test-runs/` 下没有残留目录。

- [x] **步骤 6：更新 architecture 第 4 节，登记 A02，提交、开 PR、合并**

```powershell
git add source/Directory.Packages.props source/CineGloss.Core source/CineGloss.Infrastructure source/tests docs/architecture/architecture.md docs/tasks/2026-11-28-m1-playback
git commit -m "feat: add data directory, SQLite migrations and settings store (T02)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/storage-foundation
gh pr create --title "feat: add storage foundation (T02)" --body-file tmp/pr-body.md
```

检查通过后合并，SHA 写进“结果”行。

## T03：视频画面、HDR 与开播

**目标与验收：** `CineGloss.exe <视频路径>` 打开播放页，libmpv 的 composition 交换链挂进 `SwapChainPanel`，铺满窗口，随窗口尺寸和缩放比例更新；读窗口中心所在显示器的 HDR 状态和峰值亮度，设置 `target-peak`，窗口换显示器、显示设置变化、高级颜色信息变化时重读；日志记录开播耗时。开发者用截图检查画面，用生成的解码样片检查 H.264 / HEVC / AV1 的 1080p 和 4K；HDR 效果、杜比视界、4K 真实片源留给 T07 用户检查（roadmap m1/video-surface，architecture-player 1.1、1.2，PLY-01、PLY-02、PLY-09、NFR-02）。

**依赖与已知事实：** T02 已合并。WinAppSDK 1.8 的 `ISwapChainPanelNative` IID 和 vtable 位置、`DisplayInformation` API 见“规格依据”。`vo=null` 时取不到 `display-swapchain`，所以本任务的画面只能用真实窗口检查。本机显示器是否开启 HDR 在步骤 10 读到后才知道。

**阅读入口：** architecture-player 1.1（选项表、挂接流程、尺寸与缩放）、1.2（HDR 判定和重读时机）；architecture.md 第 3 节（依赖注入）；本计划“共享接口”`IMpvVideoOutput`、`DisplayHdrState`、`PlayerSession`、`AppDataPaths`；“全局约束”日志白名单。

**Files：**

- Create：
  - `source/CineGloss.Core/Playback/DisplayHdrState.cs`；`source/tests/CineGloss.Core.Tests/Playback/TargetPeakTests.cs`；
  - `source/CineGloss.Presentation/Playback/PlayerSession.cs`；
  - `source/CineGloss.App.Windows/AppServices.cs`（依赖注入组装：`AppDataPaths.ResolveForCurrentUser()` 并 `EnsureCreated`、`FileAppLog`、`SystemClock`、`JsonSettingsStore`、`SqliteDatabase`、`SqliteMediaItemRepository`、`LocalFileVideoSourceFactory`，全部单例）；
  - `source/CineGloss.App.Windows/NativeMethods.txt`、`NativeMethods.json`（`{"allowMarshaling": false, "public": false}`）；
  - `source/CineGloss.App.Windows/Video/NativeSwapChainPanel.cs`（`static void SetSwapChain(SwapChainPanel panel, nint swapChain)`：从 `((WinRT.IWinRTObject)panel).NativeObject.ThisPtr` 用 `Marshal.QueryInterface` 取 IID `63aad0b8-7c24-40ff-85a8-640d944cc325`，调用 vtable 第 3 槽，HRESULT 失败时 `Marshal.ThrowExceptionForHR`，最后 `Release`）；
  - `Video/SwapChainBinder.cs`、`Video/DisplayHdrMonitor.cs`、`Video/WindowsMpvOptions.cs`；
  - `Pages/PlayerPage.xaml(.cs)`、`Pages/StartPage.xaml(.cs)`（本任务的空白起始页，T05 换成 `ShellPage`）；
  - `scripts/Start-App.ps1`、`scripts/Invoke-AppWindow.ps1`、`scripts/New-DecodeSamples.ps1`。
- Modify：
  - `source/Directory.Packages.props`：`Microsoft.Extensions.DependencyInjection` 10.0.15、`Microsoft.Windows.CsWin32` 0.3.371；
  - `source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`：两个包（CsWin32 加 `PrivateAssets="all"`）、`AllowUnsafeBlocks`；
  - `App.xaml.cs`（建 `AppServices`，写 `app.started`；读 `Environment.GetCommandLineArgs()` 里第一个不以 `--` 开头的参数，文件存在时导航到播放页，否则导航到 `StartPage`）；
  - `MainWindow.xaml(.cs)`（内容换成根 `Frame`，名为 `RootFrame`）；
  - `docs/architecture/architecture-player.md` 第 1 节开头标注改为“1.1、1.2 已实现（M1）；1.3 已实现，上一句、下一句和 AB 循环除外（M2）；1.4 目标规则，尚未实现”；1.1 节末加一句“命令行 `CineGloss.exe <视频路径>` 直接打开播放页”；版本行改为 v1.2。
- Test：`TargetPeakTests`；界面检查见步骤 5、8～11。
- 允许写入：上述文件；`tmp/screens/`、`tmp/samples/decode/`、`tmp/appdata/`。
- 禁止写入：Infrastructure（除非修 T01 的缺陷，需在结果行写明）、`.github/`。

**Interfaces：**

- Consumes：T01 的 `MpvPlaybackEngine`、`IMpvVideoOutput`、`LocalFileVideoSourceFactory`；T02 的 `AppDataPaths`、`IAppLog`、`IMediaItemRepository` 等。
- Produces：`DisplayHdrState`；`PlayerSession`；`AppServices.Provider`（`IServiceProvider`）；`WindowsMpvOptions.Create(int widthPx, int heightPx, double? targetPeakNits)`（返回 architecture-player 1.1 表中的视频选项，加 `ao=wasapi`，以及第 2 节“默认（直通关闭）”行的 `audio-device=auto`、`audio-spdif=`、`audio-exclusive=no`、`audio-channels=auto-safe`；T06 改为接收音频选项）；脚本接口见步骤 3、4、11。

**失败与回滚：**

- 步骤 5 最小挂接没有画面（截图标准差 ≤ 10）：依次排查。
  1. 是否在 `VIDEO_RECONFIG` 之后读 `display-swapchain`，指针是否非 0；
  2. `SetSwapChain` 的 HRESULT；
  3. `d3d11-composition-size` 是否为非零的物理像素；
  4. 用 `Start-App.ps1 -MpvLog` 记录 mpv 的 `warn` 级日志到 `tmp/appdata/Logs/mpv-<时间>.log`（只开发时用，不写进应用日志），按日志修正。
  全部做完仍黑屏，说明技术选型 T14 的前提在本机不成立，按“执行交接约定”停下，报告事实和日志路径。
- `New-DecodeSamples.ps1` 生成某个 AV1 样片超过 10 分钟：改为 `-cpu-used 8 -row-mt 1`、时长 3 秒后重跑；仍失败时该项记为“未验证（T07 用户用真实 AV1 片源）”，继续。
- 本机显示器 HDR 关闭：步骤 10 只核对 `target-peak=auto` 的路径，HDR 开启的路径记为“未验证（T07 用户检查）”，继续。

**结果：** PR #9 已合并（`8fe20c0`），CI 通过。开启 HDR 后的画面、峰值匹配和高 DPI 清晰度留到 T07。

### 实施步骤

- [x] **步骤 1：开分支**

```powershell
git switch main; git pull --ff-only; git switch -c m1/video-surface
```

- [x] **步骤 2：写并实现峰值亮度规则（Core）**

`TargetPeakTests`：

```csharp
[Fact] public void TargetPeak_is_max_luminance_when_hdr_on() =>
    Assert.Equal(1015.0, new DisplayHdrState(true, 1015.0).TargetPeakNits);
[Theory, InlineData(false, 1015.0), InlineData(true, 0.0)]
public void TargetPeak_is_auto_when_hdr_off_or_unknown_luminance(bool hdr, double nits) =>
    Assert.Null(new DisplayHdrState(hdr, nits).TargetPeakNits);
```

先运行确认失败，再实现，然后运行 `dotnet test --project source/tests/CineGloss.Core.Tests -c Debug` 确认通过。

- [x] **步骤 3：写开发启动脚本 `scripts/Start-App.ps1`**

参数：`[-File <path>] [-Configuration Debug|Release = Debug] [-Exe <path>] [-MpvLog]`。

- `CINEGLOSS_DATA_DIR` 未设置时设为 `<仓库>\tmp\appdata`；
- `-Exe` 缺省时为 `source/CineGloss.App.Windows/bin/<Configuration>/net10.0-windows10.0.19041.0/win-x64/CineGloss.exe`，不存在时报错退出 1；
- `-MpvLog` 设置环境变量 `CINEGLOSS_MPV_LOG=1`（应用读到时给引擎传 `mpvLog` 回调，写到 `<数据目录>\Logs\mpv-<yyyyMMdd-HHmmss>.log`；这份文件不受日志白名单约束，只在开发时产生）；
- 启动后输出进程 ID，退出码 0。

- [x] **步骤 4：写窗口操作脚本 `scripts/Invoke-AppWindow.ps1`**

参数：`-Action Screenshot|Resize|Click|Key|Type|MoveCursor|CursorState [-Out <png>] [-Width] [-Height] [-X] [-Y] [-Keys <string>] [-Text <string>] [-ProcessName CineGloss]`。

- 用 `Add-Type` 写一段 C#：
  - 先 `SetProcessDpiAwarenessContext(-4)`（每显示器 DPI 感知 v2），使坐标为物理像素；
  - 窗口矩形取 `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS = 9)`；
  - 各动作前 `SetForegroundWindow`。
- `Screenshot`：`Graphics.CopyFromScreen` 截窗口矩形，保存到 `-Out`（必须在 `<仓库>\tmp\` 下，否则报错），并输出 `width=<w> height=<h> mean=<均值> stddev=<标准差>`（灰度，0～255）。
- `Resize`：`SetWindowPos` 改外框尺寸。
- `Click`、`MoveCursor`：`X`、`Y` 是相对窗口左上角的物理像素，用 `SetCursorPos` 和 `SendInput`。
- `Key`：`-Keys` 如 `F`、`Escape`、`Space`、`Left`、`Ctrl+O`，用 `SendInput`。
- `Type`：逐字符 `KEYEVENTF_UNICODE`。
- `CursorState`：`GetCursorInfo`，输出 `showing=True|False`。

- [x] **步骤 5：最小挂接，先确认有画面**

- `PlayerPage`：
  - 根 `Grid` 黑色背景，里面一个 `SwapChainPanel`（`x:Name="VideoPanel"`）；
  - `OnNavigatedTo(PlayerSession)` 等面板 `Loaded` 且尺寸非零后，按 `CompositionScaleX/Y` 算物理像素尺寸，用 `WindowsMpvOptions.Create(w, h, 当前 TargetPeakNits)` 建 `MpvPlaybackEngine`，接上 `SwapChainBinder`，再 `OpenAsync(session.Source, session.StartAt)`。
- `SwapChainBinder(SwapChainPanel panel, IMpvVideoOutput output, DispatcherQueue queue)`：
  - `VideoReconfigured` 时切到 UI 线程，读 `GetSwapChainHandle()`；非 0 且和上次不同时 `NativeSwapChainPanel.SetSwapChain`，然后应用一次缩放变换。
  - `Detach()` 时 `SetSwapChain(panel, 0)`。
- `App.xaml.cs` 的命令行路径：`LocalFileVideoSourceFactory.TryCreate` → `IMediaItemRepository.GetOrAdd` → `PlayerSession(item.Id, item.Title, source, null)`。
- 构建并截图：

```powershell
dotnet build source/CineGloss.slnx -c Debug
pwsh scripts/Start-App.ps1 -File tmp/samples/sample.mkv
pwsh scripts/Invoke-AppWindow.ps1 -Action Screenshot -Out tmp/screens/t03-first.png
```

预期：输出 `stddev` 大于 10；读图可见 `testsrc2` 彩色图样铺满客户区，没有黑边以外的空白。失败按“失败与回滚”处理。

- [x] **步骤 6：尺寸与缩放**

`SwapChainBinder` 订阅面板 `SizeChanged`、`CompositionScaleChanged`。每次：

1. 宽 = `Math.Max(1, (int)Math.Round(ActualWidth * CompositionScaleX))`，高同理；
2. `SetCompositionSize(宽, 高)`；
3. 重新读 `GetSwapChainHandle()`（不缓存指针），非 0 时 `QueryInterface` 为 `IDXGISwapChain2`，`SetMatrixTransform` 设 `_11 = 1/CompositionScaleX`、`_22 = 1/CompositionScaleY`，其余为 0，用完 `Release`。

新交换链挂上后也执行第 3 步。

- [x] **步骤 7：退出时的释放顺序**

播放页 `OnNavigatedFrom`：

1. `SwapChainBinder.Detach()`（UI 线程）；
2. `await engine.DisposeAsync()`（不在 UI 线程阻塞）。

本任务没有返回按钮，关闭窗口时同样走这两步：`MainWindow.Closed` 里调用当前页的清理。

检查：启动样片 → 关闭窗口 → 5 秒内进程退出（`Get-Process CineGloss` 查不到）。

- [x] **步骤 8：HDR 状态读取（`DisplayHdrMonitor`）**

`DisplayHdrMonitor(Window window)`，事件 `Changed(DisplayHdrState)`，属性 `Current`。

- 读取：
  1. 窗口中心点用 `MonitorFromPoint(MONITOR_DEFAULTTONEAREST)` 得到 `HMONITOR`；
  2. 每次新建 `CreateDXGIFactory1`（旧工厂的输出信息不会更新），遍历 `EnumAdapters1` / `EnumOutputs`，用 `GetDesc().Monitor` 找到对应输出；
  3. 对它 `QueryInterface` 为 `IDXGIOutput6`，调用 `GetDesc1`：`ColorSpace == DXGI_COLOR_SPACE_RGB_FULL_G2084_NONE_P2020` 为 HDR 开启，亮度取 `MaxLuminance`；
  4. 找不到输出或取不到 `IDXGIOutput6` 时为 `new DisplayHdrState(false, 0)`。
- 重读时机：
  - `AppWindow.Changed` 且 `DidPositionChange` 时，`HMONITOR` 变了才重读；
  - `SetWindowSubclass` 收到 `WM_DISPLAYCHANGE`；
  - `DisplayInformation.CreateForWindowId(AppWindow.Id).AdvancedColorInfoChanged`。
- 子类过程用 `[UnmanagedCallersOnly]` 静态方法，经 `GCHandle` 找回实例。
- 值变化时触发 `Changed`。播放页在打开视频时和每次收到 `Changed` 时调用 `engine.SetTargetPeak(state.TargetPeakNits)`，并写日志 `display.hdr enabled=<bool> peak=<nits|auto> scale=<CompositionScaleX>`。

`NativeMethods.txt` 列出：`CreateDXGIFactory1`、`IDXGIFactory1`、`IDXGIAdapter1`、`IDXGIOutput6`、`IDXGISwapChain2`、`DXGI_COLOR_SPACE_TYPE`、`MonitorFromPoint`、`SetWindowSubclass`、`RemoveWindowSubclass`、`DefSubclassProc`、`WM_DISPLAYCHANGE`。

- [x] **步骤 9：两种窗口尺寸的截图检查**

```powershell
pwsh scripts/Start-App.ps1 -File tmp/samples/sample.mkv
pwsh scripts/Invoke-AppWindow.ps1 -Action Resize -Width 960 -Height 600
pwsh scripts/Invoke-AppWindow.ps1 -Action Screenshot -Out tmp/screens/t03-960.png
pwsh scripts/Invoke-AppWindow.ps1 -Action Resize -Width 1600 -Height 1000
pwsh scripts/Invoke-AppWindow.ps1 -Action Screenshot -Out tmp/screens/t03-1600.png
```

预期：两张图 `stddev` 都大于 10；读图时画面保持 16:9、左右或上下的黑边对称，图样边缘清晰（没有被拉伸或只占一角）。当前系统缩放比例取日志 `display.hdr` 的 `scale` 字段，写进验收依据；为 1.0 时 125% / 150% 缩放的清晰度记为“未验证（T07）”。

- [x] **步骤 10：开播耗时与 HDR 日志**

- `PlayerPage` 用 `Stopwatch`，从调用 `OpenAsync` 起计时，到状态第一次 `HasStarted` 为止；写 `playback.started`，字段 `ms`、`codec`（视频轨编码）、`width`、`height`、`hwdec`（`GetPropertyString("hwdec-current")`）。
- 同时写 `video.target`：取 `video-target-params` 的 `gamma` 和 `max-luma`，取不到写 `unknown`。
- 打开失败时写 `playback.failed`，弹“规格依据”里的“无法播放这个文件”对话框，然后导航到 `StartPage`。

- [x] **步骤 11：解码样片与 PLY-01 检查**

写 `scripts/New-DecodeSamples.ps1 [-OutDir tmp/samples/decode] [-DepsDir <默认取 CINEGLOSS_DEPS_DIR 或 tmp/deps>]`。

- 工具从 `deps.lock.json` 的 `bin` 找 `ffmpeg.exe` 和 `ffprobe.exe`；输出目录必须在 `<仓库>\tmp\` 下，先删除再重建；每条 ffmpeg 命令带 `-y -v error`；视频源都是 `testsrc2`，24 fps，无音频。
- 生成 6 个文件：

| 文件 | 编码参数 | 尺寸 | 时长 |
| --- | --- | --- | --- |
| `h264-1080p.mkv` | `-c:v libx264 -pix_fmt yuv420p -preset veryfast` | 1920×1080 | 10 秒 |
| `h264-2160p.mkv` | 同上 | 3840×2160 | 10 秒 |
| `hevc-1080p.mkv` | `-c:v libx265 -pix_fmt yuv420p10le -preset ultrafast` | 1920×1080 | 10 秒 |
| `hevc-2160p-hdr10.mkv` | `-c:v libx265 -pix_fmt yuv420p10le -preset ultrafast -color_primaries bt2020 -color_trc smpte2084 -colorspace bt2020nc -x265-params "hdr10=1:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc:master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,1):max-cll=1000,400"` | 3840×2160 | 10 秒 |
| `av1-1080p.mkv` | `-c:v libaom-av1 -cpu-used 8 -row-mt 1 -b:v 2M` | 1920×1080 | 5 秒 |
| `av1-2160p.mkv` | 同上，`-b:v 6M` | 3840×2160 | 3 秒 |

- 最后用 ffprobe 核对每个文件的编码和宽高；HDR10 文件的 `color_transfer` 必须为 `smpte2084`。不一致时退出 1。

运行脚本后，逐个用 `Start-App.ps1 -File` 打开，等 3 秒截图（`tmp/screens/t03-<文件名>.png`）后关闭。预期：每张 `stddev` 大于 10；日志里每个文件都有一行 `playback.started`，`width`、`height` 与表一致。

再把 `hevc-2160p-hdr10.mkv` 打开 3 次，取 3 个 `ms` 的中位数，记入验收（NFR-02：≤ 2000 为通过，> 2000 记为失败并写建议）。

HDR 判据：
- 日志 `display.hdr enabled=True` 时，HDR10 样片的 `video.target` 应为 `trc=pq`，`peak` 与 `display.hdr` 的 `peak` 一致；
- `enabled=False` 时 `peak=auto`，HDR 项记为“未验证（T07）”。

- [x] **步骤 12：登记验收、更新 architecture-player，提交、开 PR、合并**

在 `acceptance.md` 登记 A03～A06。把截图结论写成依据，不链接 `tmp/`。

```powershell
git add source scripts/Start-App.ps1 scripts/Invoke-AppWindow.ps1 scripts/New-DecodeSamples.ps1 docs/architecture/architecture-player.md docs/tasks/2026-11-28-m1-playback
git commit -m "feat: render libmpv into SwapChainPanel with HDR peak tracking (T03)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/video-surface
gh pr create --title "feat: video surface and HDR (T03)" --body-file tmp/pr-body.md
```

PR 描述列出未验证项：HDR 画面、杜比视界 P5、4K 真实片源、125% / 150% 缩放下的清晰度（若本机缩放为 100%）。检查通过后合并，SHA 写进“结果”行。

## T04：播放页

**目标与验收：** 播放页有顶部返回按钮和片名、底部控制栏（进度条、播放 / 暂停、音量、时间、音轨菜单、倍速菜单、全屏），两者下方有渐变暗角；约 3 秒没有操作时顶部和控制栏淡出、指针隐藏，暂停、菜单打开、指针停在控制栏上时不淡出；键盘按 6.3 节转成 `InputCommand`；菜单从按钮上方弹出，选中后关闭并在上方短暂提示，进度不变；F 和双击画面切换全屏；Esc 按“菜单 → 退出播放页”返回。Presentation 测试覆盖淡出和返回顺序；PLY-05 由开发者截图和日志检查（roadmap m1/player-page，UX-PLY-01～04，PLY-05）。

**依赖与已知事实：** T03 已合并，播放页能出画面。控制栏只放 M1 的按钮、提示文案、步长、时间格式都在“规格依据”的补定细节表里。指针隐藏的做法和预案见本任务“失败与回滚”。

**阅读入口：** product-design-player 第 1 节 UX-PLY-01～04、6.3 节；architecture.md 2.0（Presentation 与 App.Windows 的分工、`IUiDispatcher`、`ITimer`）；architecture-player 5.1；本计划“共享接口”Core.Input、Presentation 两段。

**Files：**

- Create：
  - `source/CineGloss.Core/Input/InputAction.cs`（含 `InputCommand`）、`KeyChord.cs`（含 `InputKey`）、`KeyboardBindings.cs`；`source/tests/CineGloss.Core.Tests/Input/KeyboardBindingsTests.cs`；
  - `source/CineGloss.Presentation/Threading/IUiDispatcher.cs`、`ITimer.cs`（含 `ITimerFactory`）；
  - `Player/ControlsAutoHide.cs`、`Player/PlayerViewModel.cs`、`Player/PlayerViewAction.cs`、`Player/AudioTrackItem.cs`、`Text/TimeText.cs`、`Text/AudioTrackLabel.cs`；
  - `source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj`、`Fakes/ImmediateDispatcher.cs`、`Fakes/ManualTimerFactory.cs`（`Advance(TimeSpan)` 按到期顺序触发）、`Fakes/FakePlaybackEngine.cs`（记录调用，`Push(PlaybackState)`）、`Player/ControlsAutoHideTests.cs`、`Player/PlayerViewModelTests.cs`、`Text/TextFormatTests.cs`；
  - `source/CineGloss.App.Windows/Threading/DispatcherQueueUiDispatcher.cs`、`DispatcherQueueTimerFactory.cs`；`Input/VirtualKeyMap.cs`（`VirtualKey` + Ctrl 状态 → `KeyChord?`）；`Pages/PlayerRootGrid.cs`（指针隐藏）。
- Modify：
  - `source/Directory.Packages.props`：`CommunityToolkit.Mvvm` 8.4.2；`source/CineGloss.Presentation/CineGloss.Presentation.csproj` 引用它；
  - `source/CineGloss.slnx` 加 Presentation.Tests；
  - `Pages/PlayerPage.xaml(.cs)`：布局和绑定，逻辑移进 `PlayerViewModel`；`AppServices` 注册调度器和定时器工厂；
  - `docs/architecture/architecture-player.md` 5.1 动作清单加 `ToggleFullScreen`、`OpenFile`，并写明 `InputCommand` 带数值（跳转秒数、音量步长）；版本行改为 v1.3。
- Test：`KeyboardBindingsTests`、`ControlsAutoHideTests`、`PlayerViewModelTests`、`TextFormatTests`；界面检查见步骤 8、9。
- 允许写入：上述文件。
- 禁止写入：Infrastructure；音频直通相关（T06）。

**Interfaces：**

- Consumes：T01 的 `IPlaybackEngine`、`PlaybackState`、`MediaTrack`；T03 的 `PlayerSession`、`SwapChainBinder`、`WindowsMpvOptions`。
- Produces：
  - Core.Input 全部类型；
  - `IUiDispatcher`、`ITimer`、`ITimerFactory`；
  - `ControlsAutoHide`：
    ```csharp
    ControlsAutoHide(ITimerFactory timers);
    bool IsVisible { get; }
    event EventHandler? Changed;
    void ReportActivity();
    void SetPaused(bool);
    void SetMenuOpen(bool);
    void SetPointerOverControls(bool);
    ```
  - `PlayerViewModel`：
    ```csharp
    PlayerViewModel(PlayerSession session, IPlaybackEngine engine, IUiDispatcher dispatcher, ITimerFactory timers);
    Task OpenAsync(CancellationToken ct);
    PlayerViewAction Handle(InputCommand command);
    PlayerViewAction Back();
    void SeekTo(TimeSpan position);
    void SelectAudioTrack(string id);
    void SetSpeed(double speed);
    void SetVolume(double volume);
    void ReportActivity();
    void SetMenuOpen(bool open);
    void SetPointerOverControls(bool over);
    ```
    可绑定属性：`Title`、`Position`、`Duration`、`PositionText`、`DurationText`、`IsPaused`、`Volume`、`Speed`、`AudioTracks`（`IReadOnlyList<AudioTrackItem>`，`AudioTrackItem(string Id, string Label, bool IsSelected)`）、`Speeds`（0.75、1.0、1.25、1.5）、`AreControlsVisible`、`Toast`（`string?`）；
  - `TimeText.Format(TimeSpan)`；`AudioTrackLabel.Format(MediaTrack)`。

**失败与回滚：**

- 指针隐藏：`PlayerRootGrid` 在 `AreControlsVisible` 变为假时调用一次 Win32 `ShowCursor(false)`，变为真、页面卸载、窗口失焦时调用一次 `ShowCursor(true)`，自己记录状态，保证计数平衡。
- 步骤 9 的 `CursorState` 仍为 `showing=True` 时，改为在 `PlayerRootGrid` 构造时用 `InputSystemCursor.Create(InputSystemCursorShape.Arrow)` 先设一次 `ProtectedCursor`，隐藏时把 `ProtectedCursor` 设为一个从 1×1 全透明 `.cur` 文件创建的光标。
  - 该 `.cur` 由脚本生成，作为内容文件复制到输出目录；用 `InputDesktopResourceCursor` 不可行时，用 `CreateCursor` 建透明 `HCURSOR` 并在 `WM_SETCURSOR` 子类过程里 `SetCursor`。
  - 仍不行就保留指针可见，在结果行写偏差，在 `record.md` 写建议，继续后面的步骤。
- 其余为本地代码问题，修复后重跑本任务检查。

**结果：** 本地构建、定向测试和窗口主流程通过。按预案保留指针可见。

### 实施步骤

- [x] **步骤 1：开分支，建 Presentation.Tests 项目**

```powershell
git switch main; git pull --ff-only; git switch -c m1/player-page
```

csproj：`net10.0`，引用 `xunit.v3`、`CineGloss.Presentation`、`CineGloss.Core`；加进 `CineGloss.slnx`。

- [x] **步骤 2：写键盘绑定测试（Core）**

```csharp
[Theory]
[InlineData(InputKey.Space, false, InputAction.TogglePlay, 0)]
[InlineData(InputKey.A, false, InputAction.PreviousCue, 0)]
[InlineData(InputKey.D, false, InputAction.NextCue, 0)]
[InlineData(InputKey.S, false, InputAction.ReplayCue, 0)]
[InlineData(InputKey.T, false, InputAction.ShowLineTranslation, 0)]
[InlineData(InputKey.M, false, InputAction.CycleSubtitleMode, 0)]
[InlineData(InputKey.L, false, InputAction.ToggleSidePanel, 0)]
[InlineData(InputKey.Left, false, InputAction.SeekBack, 5)]
[InlineData(InputKey.Right, false, InputAction.SeekForward, 5)]
[InlineData(InputKey.Up, false, InputAction.RaiseVolume, 5)]
[InlineData(InputKey.Down, false, InputAction.LowerVolume, 5)]
[InlineData(InputKey.F, false, InputAction.ToggleFullScreen, 0)]
[InlineData(InputKey.Escape, false, InputAction.Back, 0)]
[InlineData(InputKey.O, true, InputAction.OpenFile, 0)]
public void Default_bindings_follow_keyboard_table(InputKey key, bool ctrl, InputAction action, int amount) =>
    Assert.Equal(new InputCommand(action, amount), KeyboardBindings.Default[new KeyChord(key, ctrl)]);
[Fact] public void Bare_O_is_not_bound() => Assert.False(KeyboardBindings.Default.ContainsKey(new KeyChord(InputKey.O)));
```

- [x] **步骤 3：写淡出测试**

`ControlsAutoHideTests`（`ManualTimerFactory`）：

| 测试 | 关键断言 |
| --- | --- |
| `Starts_visible` | 新建后 `IsVisible` |
| `Hides_after_three_seconds_without_activity` | 推进 2.9 秒仍可见，推进到 3.0 秒隐藏，`Changed` 触发一次 |
| `Activity_restarts_the_countdown` | 2 秒时 `ReportActivity`，再推进 2 秒仍可见，再推进 1 秒隐藏 |
| `Activity_while_hidden_shows_again` | 隐藏后 `ReportActivity` 立即可见 |
| `Never_hides_while_paused` | `SetPaused(true)` 后推进 10 秒仍可见；`SetPaused(false)` 后 3 秒隐藏 |
| `Never_hides_while_menu_open_or_pointer_over_controls` | 两种条件分别推进 10 秒仍可见；条件解除后 3 秒隐藏 |
| `Pausing_while_hidden_shows_controls` | 隐藏后 `SetPaused(true)` 立即可见 |

- [x] **步骤 4：写 ViewModel 与文字格式测试**

`PlayerViewModelTests`（`FakePlaybackEngine`、`ImmediateDispatcher`、`ManualTimerFactory`），状态里时长 600 秒、音轨两条：

| 测试 | 关键断言 |
| --- | --- |
| `Space_toggles_pause` | 播放中 `Handle(TogglePlay)` → 引擎收到 `SetPaused(true)`；推送暂停状态后再按 → `SetPaused(false)` |
| `Seek_back_clamps_at_zero` | 位置 3 秒，`SeekBack 5` → `Seek(0)` |
| `Seek_forward_clamps_at_duration` | 位置 598 秒，`SeekForward 5` → `Seek(600 s)` |
| `Volume_steps_clamp_and_show_toast` | 音量 98，`RaiseVolume 5` → `SetVolume(100)`，`Toast == "音量 100"`；推进 2 秒后 `Toast` 为 null |
| `Selecting_audio_track_shows_toast` | `SelectAudioTrack("2")` → 引擎收到 `"2"`，`Toast == "音轨：7.1 · FLAC 7.1"` |
| `Setting_speed_shows_toast` | `SetSpeed(1.25)` → `Toast == "倍速 1.25×"` |
| `Back_closes_menu_first_then_exits` | `SetMenuOpen(true)` 时 `Back()` 为 `CloseMenu`；`SetMenuOpen(false)` 后为 `ExitPlayer` |
| `F_requests_full_screen_toggle` | `Handle(ToggleFullScreen)` 为 `ToggleFullScreen` |
| `Actions_of_later_milestones_do_nothing` | `NextCue`、`PreviousCue`、`ReplayCue`、`ShowLineTranslation`、`CycleSubtitleMode`、`ToggleSidePanel` 都返回 `None`，引擎无调用 |
| `State_updates_bindable_properties` | 推送位置 65 秒的状态后，`PositionText == "01:05"`，`DurationText == "10:00"`，`AudioTracks` 只含音轨、两条，选中项与 `SelectedAudioTrackId` 一致 |
| `Controls_stay_visible_while_paused` | 推送暂停状态后推进 10 秒，`AreControlsVisible` 仍为真 |

`TextFormatTests`：`TimeText.Format` 对 65 秒为 `01:05`、3725 秒为 `1:02:05`；`AudioTrackLabel.Format`：
- 标题 `5.1`、ac3、6 声道 → `5.1 · AC3 5.1`；
- 无标题、语言 `en`、eac3、6 声道 → `en · E-AC3 5.1`；
- 无标题无语言、id 3、dts、`codec-profile` `DTS-HD MA`、8 声道 → `音轨 3 · DTS-HD MA 7.1`；
- truehd 声道未知 → `音轨 1 · TrueHD`。

- [x] **步骤 5：运行测试，确认因类型未实现而编译失败**

```powershell
dotnet build source/CineGloss.slnx -c Debug
```

- [x] **步骤 6：实现 Core.Input、Presentation 类型**

- `PlayerViewModel` 继承 `ObservableObject`，用 `[ObservableProperty]` 部分属性。
- 订阅 `engine.State`，经 `IUiDispatcher.Post` 更新属性，并把 `IsPaused` 转给 `ControlsAutoHide.SetPaused`。
- `Toast` 用一个 2 秒单次定时器清空，新提示重启定时器。
- `Handle` 只处理 `TogglePlay`、`SeekBack`、`SeekForward`、`RaiseVolume`、`LowerVolume`、`ToggleFullScreen`、`Back`，其余返回 `None`。
- `DisposeAsync` 取消订阅、释放定时器；引擎由播放页释放。

- [x] **步骤 7：实现播放页界面**

- 布局（UX-PLY-01、02）：
  - 视频面板铺满，背景黑色；
  - 顶部叠加返回按钮（`Back()`）和 `Title`；底部叠加控制栏，两者下方各有一个线性渐变暗角；
  - 控制栏第一行是进度条：`Slider`，0～`Duration` 秒，底色灰色，拖动结束时 `SeekTo`；
  - 控制栏第二行左侧：播放 / 暂停、音量（按钮弹出竖直 `Slider`，0～100）、`当前 / 总时长`；右侧：音轨、倍速、全屏。
- 菜单：`MenuFlyout`，`Placement="Top"`，打开和关闭时调用 `SetMenuOpen`；音轨列表绑定 `AudioTracks`，用单选项；倍速列表为 0.75× / 1.0× / 1.25× / 1.5×。
- `Toast` 显示在画面上方居中。
- 淡出：`AreControlsVisible` 控制顶部和控制栏的 `Opacity` 动画（约 200 ms）和 `IsHitTestVisible`。
- 输入：
  - 根元素 `PointerMoved`、`PointerPressed` 调用 `ReportActivity`；控制栏 `PointerEntered` / `PointerExited` 调用 `SetPointerOverControls`；
  - 页面 `PreviewKeyDown`：菜单未打开时，`VirtualKeyMap` 转出的按键在 `KeyboardBindings.Default` 里有绑定，就交给 `Handle` 并设 `Handled = true`；菜单打开时只处理 Esc；
  - 双击视频区域切换全屏。
- `PlayerViewAction` 的处理：
  - `ToggleFullScreen`：`AppWindow.SetPresenter(FullScreen / Overlapped)`；
  - `CloseMenu`：关闭打开的 Flyout；
  - `ExitPlayer`：恢复窗口模式；`RootFrame.CanGoBack` 时 `GoBack()`，否则导航到 `StartPage`。
- 指针隐藏按“失败与回滚”第一段实现。

- [x] **步骤 8：运行测试**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
```

预期：全部通过。

- [x] **步骤 9：界面检查（PLY-05、淡出、指针、全屏）**

1. `Start-App.ps1 -File tmp/samples/sample.mkv`。
2. 截图 `t04-controls.png`：读图可见顶部返回按钮和片名 `sample`，底部控制栏按“规格依据”只有 M1 的按钮。
3. 点击音轨按钮并截图 `t04-audio-menu.png`：菜单在按钮上方，列出 `5.1 · AC3 5.1`、`7.1 · FLAC 7.1`。点击第二项，截图 `t04-audio-switched.png`：上方提示 `音轨：7.1 · FLAC 7.1`。切换前后两张截图里的时间文字相差不超过 2 秒（PLY-05：进度不丢）。
4. 倍速选 1.5×，截图可见提示 `倍速 1.5×`。
5. `MoveCursor` 到画面中心，4 秒不操作，`CursorState` 应为 `showing=False`；截图 `t04-faded.png` 里控制栏和顶部都不在。
6. 按 `Space` 暂停，等 5 秒截图：控制栏仍在。
7. 按 `F`，截图宽高等于显示器分辨率；再按 `F` 恢复。
8. 按 `Escape`：回到起始页。

坐标从上一张截图读出。每一步不符合时修复后重做该步。

- [x] **步骤 10：更新 architecture-player 5.1，登记 A07～A09，提交、开 PR、合并**

```powershell
git add source docs/architecture/architecture-player.md docs/tasks/2026-11-28-m1-playback
git commit -m "feat: add player page with control bar, keyboard and menus (T04)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/player-page
gh pr create --title "feat: player page (T04)" --body-file tmp/pr-body.md
```

检查通过后合并，SHA 写进“结果”行。

## T05：主窗口、最近观看与断点续播

**目标与验收：**

- **主窗口与导航**：主窗口有 44px 标题栏（☰、图标和名称）和 208px 左侧导航（收起为 56px，只显示图标），导航项为首页、最近观看，设置在底部。首页显示“打开文件”卡片，Ctrl+O 打开系统文件选择框。返回栈按 UX-NAV-07 处理。
- **最近观看**（PLY-10）：按最近观看时间排列；每条显示占位缩略图和进度、片名、`看到 mm:ss · 观看时间 · 未翻译`、删除按钮；源文件不在时片名后标红“源文件已移动或删除”；有“全部清空”和确认框；为空时显示“还没有观看记录”。
- **找不到源文件**（UX-NAV-08）：要打开的文件不在时弹窗“找不到源文件”，按钮“删除这条记录”和“确定”，不进入播放页。
- **断点续播**（PLY-11）：播放中每 5 秒、暂停时、离开播放页时写进 `watch_history`；剩余不到设定比例时记为看完，下次从头播放，否则从记录位置打开。
- **设置页**：骨架有“播放”组，含“播到多少算看完：最后 3% / 5% / 10%”，默认 3%，改动即时生效。

满足 PLY-10、PLY-11、LIB-04 的验收步骤（roadmap m1/history-shell）。

**依赖与已知事实：** T04 已合并。合成样片只有 60 秒，“30 分钟处关闭再打开”用比例换算检查（开发者在 30 秒处关闭），真实 30 分钟留给 T07。首页卡片、导航项、确认框文字见“规格依据”。

**阅读入口：** product-design.md 第 1 节（UX-NAV-01～08、10、13）、UX-BRW-09、UX-BRW-11、第 4 节；architecture-player 1.4；architecture.md 4.1（`watch_history` 职责、清空只删 `watch_history`）；本计划“共享接口”`WatchRecord`、`ResumePolicy`、`IWatchHistoryRepository`、`PageKey`。

**Files：**

- Create：
  - `source/CineGloss.Core/Playback/WatchRecord.cs`、`ResumePolicy.cs`；`source/CineGloss.Core/Abstractions/IWatchHistoryRepository.cs`（含 `WatchHistoryEntry`）；`source/tests/CineGloss.Core.Tests/Playback/ResumePolicyTests.cs`；
  - `source/CineGloss.Infrastructure/Storage/Migrations/0002_watch_history.sql`、`SqliteWatchHistoryRepository.cs`；`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteWatchHistoryRepositoryTests.cs`；
  - `source/CineGloss.Presentation/Navigation/PageKey.cs`、`NavigationStack.cs`；`Playback/PlaybackLauncher.cs`、`Player/WatchProgressTracker.cs`；`Recent/RecentViewModel.cs`、`Recent/RecentItem.cs`；`Settings/SettingsViewModel.cs`；
  - Presentation.Tests：`Navigation/NavigationStackTests.cs`、`Playback/PlaybackLauncherTests.cs`、`Player/WatchProgressTrackerTests.cs`、`Recent/RecentViewModelTests.cs`、`Settings/SettingsViewModelTests.cs`，以及 `Fakes/` 下的内存仓储、假设置、假时钟；
  - App.Windows：`Pages/ShellPage.xaml(.cs)`（标题栏、导航、内容 `Frame`）、`Pages/HomePage.xaml(.cs)`、`Pages/RecentPage.xaml(.cs)`、`Pages/SettingsPage.xaml(.cs)`、`Navigation/PageNavigator.cs`（把 `NavigationStack` 映射到根 `Frame` 和内容 `Frame`）、`Files/VideoFilePicker.cs`。
- Modify：
  - `PlayerViewModel`：构造加 `WatchProgressTracker?`；
  - `PlayerPage`、`App.xaml.cs`（无参数时进 `ShellPage`；命令行打开经 `PlaybackLauncher`，退出播放页回首页）、`MainWindow`（`ExtendsContentIntoTitleBar = true`，`SetTitleBar` 为 `ShellPage` 的标题栏元素；进入播放页时把标题栏元素换成播放页的顶部区域）；
  - `AppServices`（注册新仓储、ViewModel 工厂）；删除 `StartPage`；
  - `docs/architecture/architecture-player.md` 第 1 节标注改为“已实现（M1），1.3 的上一句、下一句和 AB 循环除外（M2）”；版本行改为 v1.4。
- Test：上述测试类；界面检查见步骤 7。
- 允许写入：上述文件。
- 禁止写入：音频相关（T06）；媒体库（M6）。

**Interfaces：**

- Consumes：T02 的 `ISettingsStore`、`IMediaItemRepository`、`IClock`、`SqliteDatabase`；T04 的 `PlayerViewModel`、`ITimerFactory`、`TimeText`。
- Produces：
  - `ResumePolicy`、`WatchRecord`、`IWatchHistoryRepository`、`SqliteWatchHistoryRepository`；
  - `NavigationStack`：
    ```csharp
    PageKey Current { get; }
    bool CanGoBack { get; }
    void Navigate(PageKey page, bool fromNavigationMenu);   // 来自左侧导航时清空返回栈
    bool GoBack();
    ```
  - `PlaybackLauncher`：
    ```csharp
    PlaybackLauncher(IVideoSourceFactory sources, IMediaItemRepository items, IWatchHistoryRepository history);
    LaunchResult Prepare(string path);
    ```
    `LaunchResult` 为 `Ready(PlayerSession Session)` 或 `MissingFile()`。
  - `WatchProgressTracker`：
    ```csharp
    WatchProgressTracker(string mediaId, IWatchHistoryRepository history, ISettingsStore settings, IClock clock, ITimerFactory timers);
    void Update(PlaybackState state);
    void Stop();
    ```
  - `RecentViewModel`：
    ```csharp
    RecentViewModel(IWatchHistoryRepository history, Func<string, bool> fileExists, TimeZoneInfo timeZone);   // App 传 TimeZoneInfo.Local
    IReadOnlyList<RecentItem> Items { get; }
    bool IsEmpty { get; }
    void Reload();
    void Delete(string mediaId);
    void ClearAll();
    ```
    `RecentItem(string MediaId, string Path, string Title, string Detail, double Progress, bool IsSourceMissing)`。
  - `SettingsViewModel`：
    ```csharp
    SettingsViewModel(ISettingsStore settings);
    IReadOnlyList<int> WatchedThresholdOptions { get; }   // [3, 5, 10]
    int WatchedThresholdPercent { get; set; }
    ```

**失败与回滚：** 纯本地代码问题，修复后重跑本任务检查。系统文件选择框无法用 `Type` 输入路径时，LIB-04 的“从首页打开”改为点击“打开文件”后截图确认选择框出现，再关闭它；打开流程改用命令行 `Start-App.ps1 -File` 走同一个 `PlaybackLauncher`。在结果行写明这项偏差。

**结果：** PR #11 已合并（`04a2ce3`），CI 通过。

### 实施步骤

- [x] **步骤 1：开分支**

```powershell
git switch main; git pull --ff-only; git switch -c m1/history-shell
```

- [x] **步骤 2：写续播规则测试（Core）**

`ResumePolicyTests`，时长 60 分钟：

| 测试 | 关键断言 |
| --- | --- |
| `Middle_position_is_not_completed` | 30 分钟、阈值 3 → 假 |
| `Remaining_below_threshold_is_completed` | 剩余 1 分钟（< 1.8 分钟）、阈值 3 → 真 |
| `Remaining_exactly_threshold_is_not_completed` | 剩余正好 1.8 分钟、阈值 3 → 假（“不到”为严格小于） |
| `Threshold_ten_percent` | 剩余 5 分钟、阈值 10 → 真；阈值 5 → 假 |
| `Unknown_duration_is_never_completed` | 时长 null → 假 |
| `Start_position_resumes_unfinished` | 未看完、位置 30 分钟 → 30 分钟 |
| `Start_position_is_null_for_completed_or_missing` | 已看完 → null；无记录 → null |

- [x] **步骤 3：写观看记录仓储测试（Infrastructure）**

`0002_watch_history.sql`：

```sql
CREATE TABLE watch_history (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  last_watched_utc INTEGER NOT NULL,
  position_ms INTEGER NOT NULL,
  duration_ms INTEGER,
  is_completed INTEGER NOT NULL
);
CREATE INDEX ix_watch_history_last_watched ON watch_history(last_watched_utc DESC);
```

`SqliteWatchHistoryRepositoryTests`：

| 测试 | 关键断言 |
| --- | --- |
| `Save_inserts_then_updates` | 同一媒体保存两次，`Find` 得到第二次的位置 |
| `List_orders_by_last_watched_descending` | 3 个媒体按时间 t1 < t2 < t3 保存 → 顺序 3、2、1，`Item.Title` 正确 |
| `Delete_removes_one` | 删除后 `List` 少一条，`media_item` 仍在 |
| `Clear_removes_history_only` | 清空后 `List` 为空，`media_item` 行数不变 |
| `Upgrade_from_version_one_keeps_media_items` | 先只用脚本 1 建库并插一条 `media_item`，再用内嵌脚本迁移：版本 2，原行仍在 |

- [x] **步骤 4：写 Presentation 测试**

| 测试 | 关键断言 |
| --- | --- |
| `NavigationStackTests.Back_returns_to_previous_page` | Home → Recent → Player：`GoBack` 后为 Recent，再 `GoBack` 为 Home，再 `GoBack` 返回假 |
| `NavigationStackTests.Menu_navigation_clears_stack` | Home → Recent 后 `Navigate(Settings, fromNavigationMenu: true)`：`CanGoBack` 为假 |
| `NavigationStackTests.Exiting_player_returns_to_page_before_it` | Recent → Player → `GoBack` 为 Recent |
| `PlaybackLauncherTests.Missing_file_is_reported` | 假工厂返回 null → `MissingFile` |
| `PlaybackLauncherTests.Unfinished_history_resumes` | 历史位置 30 分钟未看完 → `Session.StartAt == 30 分钟` |
| `PlaybackLauncherTests.Completed_or_new_starts_from_beginning` | 已看完 → `StartAt` 为 null；没有历史 → null，且仓储新增了媒体项 |
| `WatchProgressTrackerTests.Saves_every_five_seconds_while_playing` | 推送播放中状态，推进 4.9 秒无保存，5.0 秒保存 1 次，10 秒共 2 次 |
| `WatchProgressTrackerTests.Does_not_save_periodically_while_paused` | 由播放转为暂停时立即保存 1 次，之后推进 20 秒不再保存 |
| `WatchProgressTrackerTests.Stop_saves_final_position` | `Stop()` 保存当前位置，且之后不再保存 |
| `WatchProgressTrackerTests.Completed_uses_threshold_or_end` | 设置阈值 10%、剩余 5% → 保存时 `IsCompleted` 为真；`IsEnded` 状态 → 真 |
| `WatchProgressTrackerTests.Nothing_saved_before_loaded` | 未加载的状态推进 10 秒不保存 |
| `RecentViewModelTests.Items_show_detail_text` | 时区用 `TimeZoneInfo.CreateCustomTimeZone("utc8", TimeSpan.FromHours(8), "utc8", "utc8")`；位置 30:00、时长 60:00、`LastWatchedUtc` 为 2026-11-27 18:34 UTC → `Detail == "看到 30:00 · 2026-11-28 02:34 · 未翻译"`，`Progress == 0.5` |
| `RecentViewModelTests.Missing_source_is_flagged` | `fileExists` 返回假的项 `IsSourceMissing` |
| `RecentViewModelTests.Delete_and_clear` | `Delete` 后少一条；`ClearAll` 后 `IsEmpty` |
| `SettingsViewModelTests.Threshold_change_is_saved` | 选 10 → 设置存储为 10；选项为 `[3, 5, 10]` |

- [x] **步骤 5：运行测试，确认因类型未实现而编译失败，然后实现，再确认通过**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
```

实现要点：

- `WatchProgressTracker` 持有一个 5 秒重复定时器，只在“已加载且未暂停”时运行；
  - 每次保存写 `WatchRecord(mediaId, clock.UtcNow, Position, Duration, ResumePolicy.IsCompleted(...) || IsEnded)`；
  - 阈值每次从 `settings.Current` 读。
- `PlayerViewModel` 把每次状态转给 tracker；播放页离开时先 `tracker.Stop()`，再释放引擎。

- [x] **步骤 6：实现界面**

- `ShellPage`：
  - 标题栏高 44px：☰ 收起 / 展开导航、图标和 “CineGloss”。搜索框和任务标记到 M4、M6 再加；系统窗口按钮保留。
  - 左侧导航宽 208px，收起为 56px：分组标题“媒体库”，下面是首页、最近观看，底部是设置。当前项浅色底，左侧蓝色竖条。
  - 内容区是左上角圆角的浅色面板。
  - 点导航项调用 `Navigate(page, fromNavigationMenu: true)`；Esc 调用 `GoBack`。
- `HomePage`：一张大卡片“打开文件”和说明“Ctrl + O 打开本地视频播放”；点击或按 Ctrl+O 时，`VideoFilePicker` 用 `Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id)` 过滤 `.mkv`、`.mp4`，选中后走 `PlaybackLauncher`。Ctrl+O 在 `ShellPage` 任何内容页都有效。
- `RecentPage`：
  - 右上角“全部清空”，确认框按“规格依据”；
  - 列表行：占位缩略图加进度条、片名（缺失时后面红字“源文件已移动或删除”）、`Detail`、“删除”按钮；
  - 点一行走 `PlaybackLauncher`：`MissingFile` 时弹“找不到源文件”，“删除这条记录”调用 `Delete`；
  - 为空时居中显示“还没有观看记录”。
- `SettingsPage`：左侧分组列表（M1 只有“播放”），右侧设置行（左边名称、右边控件）：“播到多少算看完”，下拉为“最后 3%”“最后 5%”“最后 10%”。
- 播放页入口：根 `Frame` 从 `ShellPage` 导航到 `PlayerPage`（`ShellPage` 用 `NavigationCacheMode.Required` 保留内容页），退出时 `GoBack`；命令行启动时根 `Frame` 先放 `ShellPage`（首页），再进入播放页。

- [x] **步骤 7：界面检查（PLY-10、PLY-11、LIB-04、UX-NAV-08）**

在 `tmp/appdata` 为空的状态下进行（先删除 `tmp/appdata`）：

1. 无参数启动 → 截图：首页只有“打开文件”卡片，导航有首页、最近观看、设置。点“最近观看”→ 截图显示“还没有观看记录”。
2. LIB-04：在首页按 Ctrl+O，在选择框里 `Type` 输入 `<仓库>\tmp\samples\sample.mp4` 的完整路径并按 Enter → 截图在播放页、有画面；按 Esc 回到首页。
3. PLY-10：
   - 再用命令行依次打开 `tmp/samples/sample.mkv`、`tmp/samples/external/clip.mp4`，每个播放约 5 秒后按 Esc；
   - 打开“最近观看”截图：顺序为 clip、sample（mkv）、sample（mp4），每行有“看到 00:0x · … · 未翻译”；
   - 删除第二条后截图少一条；
   - 关闭应用再启动，列表仍在（记录保存在本机）。
4. PLY-11（比例换算）：
   - 打开 `sample.mkv`，用进度条或 → 键跳到 30 秒左右，按 Esc 退出；
   - 从最近观看再打开，截图时间在 00:28～00:33；
   - 再跳到 59 秒（剩余 < 3%），等播完后按 Esc；
   - 再打开，截图时间在 00:00～00:03。
5. UX-NAV-08：
   - 把 `tmp/samples/external/clip.mp4` 复制成 `tmp/samples/moved.mp4`，命令行打开 `moved.mp4` 播几秒后退出；
   - 删除 `moved.mp4`，在最近观看截图：该条有红字；
   - 点这一条：截图出现“找不到源文件”弹窗、没有进入播放页；点“删除这条记录”后该条消失。
6. 全部清空：点“全部清空”→ 截图确认框文字 → 点“清空”→ 显示“还没有观看记录”。
7. 设置：截图看到“播放”组和“最后 3%”；改为“最后 10%”后重启应用，仍为 10%；再改回 3%。

每步不符合时修复后重做该步。

- [x] **步骤 8：登记 A10～A13，更新 architecture-player 第 1 节标注，提交、开 PR、合并**

```powershell
git add source docs/architecture/architecture-player.md docs/tasks/2026-11-28-m1-playback
git commit -m "feat: add shell, recent history and resume playback (T05)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/history-shell
gh pr create --title "feat: shell, recent history and resume (T05)" --body-file tmp/pr-body.md
```

PR 描述写明：真实 30 分钟片源的续播留给 T07。检查通过后合并，SHA 写进“结果”行。

## T06：音频设备、直通与实际输出

**目标与验收：** 设置页“播放”组加“音频输出设备”（来自 mpv 的 `audio-device-list`，`auto` 显示为“系统默认”）和“音频直通”开关（默认关），下次打开视频时按 architecture-player 第 2 节的两行设置生效，不需要重启软件；保存的设备已不存在时用 `auto`。音轨菜单顶部显示实际输出（`直通：TrueHD` 或 `PCM 7.1`），正在直通的音轨标“直通”。日志写 `audio.output`。自动测试覆盖选项映射和文字；耳机 7.1 播放（PLY-04）、直通开关的听感（PLY-08）由用户在 T07 检查，PLY-03 没有功放时记为未验证（roadmap m1/audio）。最后本机打一次包，确认打包后的程序能启动。

**依赖与已知事实：** T05 已合并，设置页已有“播放”组。`audio-device-list` 的形状和本机没有 HDMI 端点，见“规格依据”。WASAPI 遇到非 PCM 会自动独占，所以 `audio-exclusive` 一直为 `no`（architecture-player 第 2 节）。

**阅读入口：** architecture-player 第 2 节；product-design.md 第 4 节“播放”组；UX-PLY-04（“正在直通的标‘直通’”）；本计划“共享接口”`AudioOutputInfo`、`AudioDevice`、`IAudioDeviceCatalog`、`MpvAudioOptions`，“规格依据”实际输出文字一行。

**Files：**

- Create：
  - `source/CineGloss.Core/Playback/AudioOutputInfo.cs`、`AudioDevice.cs`（含 `IAudioDeviceCatalog`）；
  - `source/CineGloss.Infrastructure/Mpv/MpvAudioOptions.cs`、`MpvAudioDeviceCatalog.cs`（用一个 `vo=null`、`ao=null`、`idle=yes` 的临时 mpv 句柄读 `audio-device-list`，只保留 `auto` 和以 `wasapi/` 开头的项，用完释放）；
  - `source/tests/CineGloss.Infrastructure.Tests/Mpv/MpvAudioOptionsTests.cs`、`MpvAudioDeviceCatalogTests.cs`；
  - `source/CineGloss.Presentation/Text/AudioOutputText.cs`；`source/tests/CineGloss.Presentation.Tests/Text/AudioOutputTextTests.cs`。
- Modify：
  - `PlaybackSettings` 加 `AudioDevice`、`AudioPassthrough`；`JsonSettingsStore` 测试加一条旧文件（没有这两个字段）读出默认值；
  - `PlaybackState` 加 `AudioOutput`；`MpvPlaybackEngine` 加订阅 `audio-codec-name`、`audio-out-params`（STRING）并解析，`MpvPlaybackEngineTests` 加一条；
  - `PlayerViewModel` 加 `AudioOutputText`（`string?`），`AudioTracks` 的选中项在直通时追加 ` · 直通`；
  - `SettingsViewModel` 加 `AudioDevices`（`IReadOnlyList<AudioDevice>`，`auto` 的描述换成“系统默认”）、`SelectedAudioDevice`、`AudioPassthrough`；
  - `PlayerPage`（菜单顶部显示 `AudioOutputText`；状态里 `AudioOutput` 第一次非空且之后变化时写 `audio.output`）、`SettingsPage`、`AppServices`（注册 `MpvAudioDeviceCatalog`）；
  - `docs/architecture/architecture-player.md` 第 2 节删去“目标规则，尚未实现”，并写明“设置改动在下次打开视频时生效；保存的设备已不存在时用 `auto`”；“播放中切换直通开关时，只改 `audio-spdif` 属性……”一条改为“V1 的直通开关在设置页，下次打开视频时生效，不需要重启软件”；版本行改为 v1.5。
  - `WindowsMpvOptions.Create` 的签名改为 `Create(int widthPx, int heightPx, double? targetPeakNits, IReadOnlyList<KeyValuePair<string, string>> audioOptions)`，音频部分不再写死。
- Test：上述测试类；检查见步骤 5、6。
- 允许写入：上述文件；`tmp/package/`。
- 禁止写入：`.github/`、打包脚本。

**Interfaces：**

- Consumes：T01 引擎；T02 设置存储；T05 设置页和 `SettingsViewModel`；T03 的 `WindowsMpvOptions`。
- Produces：`AudioOutputInfo`、`AudioDevice`、`IAudioDeviceCatalog`、`MpvAudioOptions`、`MpvAudioDeviceCatalog`；`AudioOutputText.Format(AudioOutputInfo?) → string?`。

**失败与回滚：**

- `MpvAudioDeviceCatalogTests` 在 CI 运行器上没有声卡：测试只断言第一项为 `auto`，不断言 WASAPI 项数量。
- 步骤 6 打包或启动检查失败时，先看是否缺 `e_sqlite3.dll` 等原生文件（`tmp/package/publish/`）。修 App.Windows 的发布设置后重跑；打包脚本不在写入范围内，确需修改时属于计划外操作，按“执行交接约定”停下。

**结果：** PR #12 已合并（`e0fd8ec`），CI 通过。`main` 的 Debug 构建通过，U01～U07 结果见 T07。

### 实施步骤

- [x] **步骤 1：开分支**

```powershell
git switch main; git pull --ff-only; git switch -c m1/audio
```

- [x] **步骤 2：写测试**

| 测试 | 关键断言 |
| --- | --- |
| `MpvAudioOptionsTests.Default_is_follow_system_without_passthrough` | 默认设置 → `audio-device=auto`、`audio-spdif=`（空）、`audio-exclusive=no`、`audio-channels=auto-safe` |
| `MpvAudioOptionsTests.Passthrough_sets_spdif_codecs_and_keeps_device` | 设备 `wasapi/{x}`（在可用列表中）、直通开 → `audio-device=wasapi/{x}`、`audio-spdif=ac3,eac3,dts,dts-hd,truehd`、`audio-exclusive=no` |
| `MpvAudioOptionsTests.Missing_device_falls_back_to_auto` | 设备不在可用列表 → `audio-device=auto` |
| `MpvAudioDeviceCatalogTests.First_device_is_auto` | `List()[0].Name == "auto"`；其余项名字都以 `wasapi/` 开头 |
| `MpvPlaybackEngineTests.Audio_output_is_reported` | 打开 `sample.mkv`，`AudioOutput` 非空，`CodecName == "ac3"`，`ChannelCount == 6` |
| `AudioOutputTextTests` | `("truehd","spdif-truehd",8,"7.1")` → `直通：TrueHD`；`("eac3","spdif-eac3",2,"stereo")` → `直通：E-AC3`；`("flac","s32",8,"7.1")` → `PCM 7.1`；`("ac3","floatp",6,"5.1(side)")` → `PCM 5.1`；`("aac","floatp",2,"stereo")` → `PCM 2.0`；null → null |
| `PlayerViewModelTests.Passthrough_marks_selected_track` | 状态 `AudioOutput.Format == "spdif-ac3"` 时选中音轨标签以 ` · 直通` 结尾，`AudioOutputText == "直通：AC3"` |
| `SettingsViewModelTests.Audio_settings_are_saved` | 设备列表首项描述为“系统默认”；选第二项、开直通后设置存储为对应值 |
| `JsonSettingsStoreTests.Old_file_without_audio_fields_reads_defaults` | 只有阈值字段的文件 → `AudioDevice == "auto"`、`AudioPassthrough == false` |

- [x] **步骤 3：确认编译失败，实现，再运行测试确认通过**

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
```

`MpvPlaybackEngine` 解析 `audio-out-params` 的 `format`、`channel-count`、`hr-channels`；`PlayerPage` 打开视频前从 `IAudioDeviceCatalog.List()` 和 `ISettingsStore.Current.Playback` 生成音频选项。

- [x] **步骤 4：设置页加两项**

“音频输出设备”下拉（显示描述）和“音频直通”开关，放在“播到多少算看完”之前，顺序与 product-design 第 4 节一致。

- [x] **步骤 5：界面与日志检查（PLY-08 的开发者部分）**

1. 启动，设置里直通保持关，打开 `sample.mkv` → 打开音轨菜单截图：顶部 `PCM 5.1`。切到 7.1 轨后再截图：`PCM 7.1`。日志 `audio.output … spdif=False`。按 Esc。
2. 不重启，在设置里打开直通，再打开 `sample.mkv`：日志 `audio.output` 的 `spdif=True`。AC3 轨走直通时 `format` 以 `spdif-` 开头；本机端点不支持时 mpv 回退 PCM，界面显示 `PCM …`，不弹错误框。两种结果都符合 architecture-player 第 2 节，在验收依据里写实际看到哪种。
3. 关掉直通，恢复原状。

- [x] **步骤 6：本机打包启动检查**

```powershell
$env:CINEGLOSS_DATA_DIR = "E:\watch\tmp\appdata"
pwsh scripts/Build-Package.ps1 -Version 0.1.0-m1
pwsh scripts/Test-AppStarts.ps1 -Exe tmp/package/publish/CineGloss.exe
```

预期：两条命令都返回 0，输出 `running after 10 s`；`tmp/package/publish/` 里有 `libmpv-2.dll` 和 SQLite 原生库。

- [x] **步骤 7：登记 A14、A15，更新 architecture-player 第 2 节，提交、开 PR、合并**

```powershell
git add source docs/architecture/architecture-player.md docs/tasks/2026-11-28-m1-playback
git commit -m "feat: add audio device and passthrough settings with output display (T06)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/audio
gh pr create --title "feat: audio device and passthrough (T06)" --body-file tmp/pr-body.md
```

检查通过后合并，SHA 写进“结果”行。

- [x] **步骤 8：交给用户做真机检查**

在 `main` 上本机构建 Debug。然后在回复里给用户列出 `acceptance.md` 的 U01～U07：每项写要用的文件、启动命令（`pwsh scripts/Start-App.ps1 -File <文件>`）、怎么判断通过。还要说明需要的真实片源：HDR10、杜比视界 P5、4K HEVC 或 AV1、带 TrueHD 或 DTS-HD 的片子，以及可选的片源目录。

到此结束本轮回复，等用户给出结果；这是计划内的等待点，不是中途停下。

## T07：用户真机检查与 M1 收尾

**目标与验收：** 记录用户检查的结果，并完成里程碑收尾：
- 用户的检查结果逐项写进 `acceptance.md`；
- `record.md` 开头写 3～5 行摘要；
- `status.md` 更新阶段，写下一步编写 M2 计划，移除已完成的待办；
- 本计划状态改为已完成；
- 只改文档的 PR 合并。

“必须”项失败时，M1 保持进行中，失败项写进 `status.md`“未完成”，作为修复任务 `m1/fix-<名称>`，另写计划（roadmap 2.5）。

**依赖与已知事实：** T06 已合并；用户已在对话里给出 U01～U07 的结果（或说明某项没有设备或片源）。

**阅读入口：** `acceptance.md`；roadmap 2.4、2.5；AGENTS.md“文档维护”。

**Files：**

- Modify：`docs/tasks/2026-11-28-m1-playback/acceptance.md`、`record.md`、本计划（状态、T07 结果）、`docs/status.md`；用户给了片源目录时 `E:\watch\CLAUDE.local.md`（不入库）。
- 允许写入：上述文件。
- 禁止写入：代码。

**Interfaces：** 不适用。

**失败与回滚：** 不适用（只改文档）。用户检查发现缺陷时只登记，不在本任务里修代码。

**结果：** 已登记 U01～U07。U01、U02 失败，U03、U04 通过，U05～U07 未验证。M1 保持进行中，由 `m1/fix-hdr-sdr-output` 修复并复测过曝。

### 实施步骤

- [x] **步骤 1：开分支，登记结果**

```powershell
git switch main; git pull --ff-only; git switch -c m1/acceptance
```

按用户原话的结论填 U01～U07：通过 / 失败 / 未验证，以及日期和依据。没有设备或片源的项记“未验证”并写原因。用户给了片源目录时写进 `CLAUDE.local.md`；路径不进入入库文档。

- [x] **步骤 2：写摘要和状态**

- `record.md` 开头写 3～5 行摘要：做成了什么、关键数值（开播耗时中位数）、未验证项。
- `status.md`：
  - 开发阶段行写 M1 完成（或进行中及原因）、下一步编写 M2（字幕）计划；
  - “未完成”删掉已完成的项，保留片源目录（若用户仍未提供）和发布前事项，加入失败项对应的修复任务；
  - “进行中任务”在 M1 完成时改为“无”。
- 本计划“计划状态”改为 `已完成（<日期>，最终 SHA <T06 合并提交>）`，填写 T07 结果行。

- [x] **步骤 3：提交、开 PR、合并**

```powershell
git add docs/tasks/2026-11-28-m1-playback docs/status.md
git commit -m "docs: record M1 acceptance results" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -u origin m1/acceptance
gh pr create --title "docs: record M1 acceptance results" --body-file tmp/pr-body.md
```

只改文档，CI 不运行；`gh pr checks` 报告无检查后直接合并。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T06 步骤 8；任务之间不询问是否继续，不在中途结束回复。T07 在用户给出检查结果后执行。
- 必须停下的情况，仅限：
  1. 需要执行“全局约束”外部操作以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作；
  3. 现场状态与计划前提不符，且对应任务没有预案（例如 T03 最小挂接按预案排查后仍黑屏）。
  停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；
  - T06 的结果和 T07 的收尾随 T07 的 PR 提交；
  - 不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场（`git status`、`git branch -a`、`gh pr list --state all`），已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。每个任务在自己的 `m1/*` 分支上提交，PR 合并后回到 `main`。
  - 只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 本计划集与规划时改动的 `docs/roadmap.md`、`docs/status.md` 尚未提交，随 T01 提交（T01 步骤 1）。
