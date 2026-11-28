# M1 HDR 与 SDR 输出修复实施计划

**完成摘要：** 修复 Windows HDR 关闭时 HDR10／杜比视界 P5 向 SDR 显示器输出 PQ 导致过曝的问题，HDR 和 SDR 目标选项统一用于冷启动与运行时切换。

七条件输出矩阵、三次同进程切换、Debug 构建与 51 项测试通过；用户确认 U01、U02 目视复测通过。

PR #14 的 `build-test` CI 通过后 squash 合并；main 快进至 `92bf965`。M1 后续仍需完成 U05～U07。

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和 `tmp/hdr-fix/` 的日志里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，“执行授权”节列出的操作视为已授权，执行者从 T01 连续做到 T03 步骤 4，在 T03 步骤 5 等用户的目视结果后继续到结束。计划不授予子代理或授权清单以外的外部操作权限。


**目标：** Windows HDR 关闭时，HDR10 和杜比视界 P5 片源由 libmpv 映射到 SDR（BT.1886／BT.709），不再以 PQ 输出而过曝；HDR 开启时保持现有 PQ 输出和取整后的峰值；开播与运行中切换 HDR 使用同一套目标色彩选项。交付修复代码、回归测试、HDR 切换脚本、诊断日志和同步后的文档，经一个 PR squash 合并。

**架构：** `MpvVideoOptions.ForDisplay(DisplayHdrState)`（Infrastructure）是目标传输、色域、峰值三项选项的唯一来源。`WindowsMpvOptions.Create` 在引擎创建时展开它，`MpvPlaybackEngine.ApplyDisplayHdr` 在运行时逐项设置它；`PlayerPage` 只把 `DisplayHdrMonitor` 的状态交给这两个入口。交换链挂接（`SwapChainBinder`）和 HDR 状态通知（`DisplayHdrMonitor.Changed`）不变。

**技术栈：** .NET SDK 10.0.404（`global.json`）；WinUI 3 / Windows App SDK 1.8；libmpv v0.42.0（`vo=gpu-next`、`gpu-context=d3d11`、`d3d11-output-mode=composition`）；xunit.v3 + Microsoft Testing Platform；PowerShell 7；FFmpeg 9.1 便携版的 `ffprobe`（`tmp/deps/ffmpeg/extracted/ffmpeg-9.1-essentials_build/bin/ffprobe.exe`）。

**规格：**

- 需求：`E:\watch\docs\requirements.md` 的 PLY-02（第 61 行）、PLY-09（第 68 行）。
- 技术方案：`E:\watch\docs\architecture\architecture-player.md` 第 1.1 节初始化选项表、第 1.2 节 HDR 与显示器亮度。
- 失败记录与验收：`E:\watch\docs\tasks\2026-11-28-m1-playback\acceptance.md` 的 U01、U02；`E:\watch\docs\tasks\2026-11-28-m1-playback\record.md` 的“T07 HDR 关闭后过曝”。
- 流程：`E:\watch\docs\roadmap.md` 第 2.1 节（分支、PR、squash）、第 2.3 节（真机检查分工）、第 2.5 节（完成标准）。
- libmpv 选项：[v0.42.0 options.rst](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst) 的 `--target-colorspace-hint`、`--target-colorspace-hint-mode`、`--target-prim`、`--target-trc`、`--target-peak`、`--d3d11-output-csp`。
- 会话中定稿的决定和规划时核实的事实：本计划“规格依据”节。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。三个任务依次依赖，且真机检查共用一台显示器。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-28-m1-fix-hdr-sdr-output\plan\plan.md`

**创建时间：** 2026-11-28 12:30（UTC+08:00）

**计划状态：** 已完成（2026-11-28，最终 SHA 92bf965）

“计划状态”只取三种值：`待执行`、`执行中`、`已完成（<本地日期>，最终 SHA <短 SHA>）`。它是判断计划是否仍在进行的唯一标记，执行开始和整体交付时各更新一次。

## 规格依据

### 定稿的决定

1. **Windows HDR 关闭时的目标：** `target-trc=bt.1886`、`target-prim=bt.709`、`target-peak=auto`。显式设 `target-prim`：v0.42.0 文档说明 `target` 模式下取不到的目标属性会逐项回退到片源参数，而 composition 模式取不到显示器信息，色域可能沿用 BT.2020。
2. **Windows HDR 开启时的目标：** `target-trc=auto`、`target-prim=auto`，`target-peak` 为 `MpvVideoOptions.FormatTargetPeak(DisplayHdrState.TargetPeakNits)`：有效亮度四舍五入（远离零）后限制在 10～10000 尼特，否则为 `auto`。这与当前已验证正常的 HDR 输出一致。
3. **色彩提示：** 保留 `target-colorspace-hint=yes`，新增显式 `target-colorspace-hint-mode=target`。不改用 `auto`：文档说明 `auto` 只在已知显示参数时才设置提示，而实测日志有 `Failed to query swap chain's output information`，改用 `auto` 可能让 HDR 开启时也不再设置交换链色彩空间。
4. **单一来源：** 引擎创建和运行时更新都用 `MpvVideoOptions.ForDisplay`；删除 `IMpvVideoOutput.SetTargetPeak`，不保留旧入口。
5. **色调映射、色域映射：** 保留 libmpv 默认值，不新增选项（architecture-player 1.2 末句）。
6. **已有改动：** 工作区里的峰值取整修复（`MpvVideoOptions.FormatTargetPeak`、`WindowsMpvOptions`、`MpvPlaybackEngine.SetTargetPeak` 的调用、原生回归 `Target_peak_accepts_fractional_display_luminance`、architecture-player v1.6、status.md 链接）随 T01 提交保留；该回归只改调用入口，断言不变。
7. **诊断：** mpv 日志级别可调（默认 `warn`，诊断用 `v`），`video.target` 日志补色域、播放位置和触发原因；HDR 状态变化后 1 秒再记一次，用来判断运行时更新是否生效。
8. **切换 Windows HDR：** 由新脚本 `scripts/Set-WindowsHdr.ps1` 通过 DisplayConfig API 完成，使复测矩阵不必等用户逐次切换；脚本失败时才请用户手动切换。
9. **用户目视：** U01 的高光层次、U02 与 PotPlayer 加杜比视界插件的对比由用户确认（roadmap 2.3）。目视通过、CI 绿灯后才合并。
10. **实际 SDR 输出：** `target-trc` 属性仍设置为 `bt.1886`。D3D11 的 SDR 交换链实测为 `RGB_FULL_G22_NONE_P709`，`video-target-params` 读回 `gamma2.2`。用户确认按非 PQ、BT.709 与 203 尼特验收 SDR 输出。

### 规划时核实的事实（2026-11-28）

- **libmpv v0.42.0 文档**（options.rst）：
  - `--target-colorspace-hint-mode` 默认为 `target`。文档写明：为兼容起见，显示器在未报告为 SDR 时被视为 HDR，可用 `--target-trc` 覆盖。这解释了 HDR 关闭时日志仍为 `trc=pq`。
  - 文档针对无法判断 HDR／SDR 的目标，给出的 SDR 输出做法是：`target` 模式加 SDR 的 `--target-trc`，任何输入都转换到 SDR。
  - `--target-peak`：SDR 传输下 `auto` 取 203 尼特，文档提示 SDR 时设置具体值可能产生意外结果。
  - `--d3d11-output-csp=<auto|srgb|linear|pq|bt.2020>`：`auto` 选择交换链所在桌面的色彩空间。本计划只把它用作预案 B。
- **现有代码：**
  - `PlayerPage.StartIfReady` 用 `WindowsMpvOptions.Create(width, height, hdrMonitor.Current.TargetPeakNits, audioOptions)` 创建引擎。
  - `ApplyHdrState` 只调用 `SetTargetPeak`。`LogStartup` 从 `video-target-params` JSON 的 `gamma`、`max-luma` 写 `video.target trc=… peak=…`。
  - `MpvPlaybackEngine` 构造时固定 `RequestLogMessages(handle, "warn")`。
  - 引擎测试用 `vo=null`；这种输出下取不到 `video-target-params`，但可以读回 `target-*` 属性，现有峰值测试即依赖这一点。
- **libmpv-2.dll 中的日志文本**：包含 `Failed to query swap chain's output information`、`Selected swapchain color space %s (%d), attempting to utilize it.`、`Swapchain successfully configured to color space %s (%d)!`；这些消息所属的日志级别未核实。
- **已有日志**（`tmp/appdata/Logs/cinegloss-20261128.log`）：
  - HDR 关闭时，两次开播分别记录 `trc=pq peak=1000.603271` 和 `trc=pq peak=1200.000000`。
  - HDR 开启时，开播记录 `peak=445.760986328125`，输出为 `trc=pq peak=446.000000`。
  - HDR 开启时打开 SDR 片源，输出为 `trc=bt.1886`。
- **片源**（用上述 `ffprobe` 核对）：

  | 用途 | 路径（原项目根相对） | 视频流 |
  | --- | --- | --- |
  | HDR10 合成样片 | `tmp/samples/decode/hevc-2160p-hdr10.mkv` | HEVC 3840×2160，smpte2084／bt2020 |
  | 真实 HDR10 片源 | `tmp/samples/external/exodus-gods-and-kings-hdr10-20s.mp4` | HEVC 3840×2160，smpte2084／bt2020 |
  | 杜比视界 P5 | `tmp/Sol-Levante-Dolby-Vision-P5-1080p.mp4` | HEVC 1920×1080，`dv_profile=5`、兼容 ID 0 |
  | SDR 参照 | `tmp/samples/decode/hevc-1080p.mkv` | HEVC 1920×1080，未标色彩（按 BT.709） |

- **环境：**
  - 单显示器 `\\.\DISPLAY1`，2560×1440；Windows 11 家庭版 10.0.26200。
  - 本地 `main` 与 `origin/main` 均为 `2fc15ce`；工作区只有决定 6 列出的改动和本计划。
  - 未设全局 `NUGET_PACKAGES`，构建前须按“全局约束”设置环境变量。

## 全局约束

- 目标数值：SDR 为 `bt.1886`／`bt.709`／`auto`；HDR 为 `auto`／`auto`／取整峰值（10～10000）。选项名、取值的拼写与“规格依据”一致。
- 保持不变：打开文件、进度、DPI 缩放、全屏、`hwdec=auto-safe`；HDR10 合成样片开播日志 `hwdec=d3d11va`，宽高与片源一致（PLY-02）。
- 构建、测试前在同一 PowerShell 会话设置（保证缓存不落 C 盘）：

```powershell
$env:NUGET_PACKAGES='E:\watch\tmp\nuget\packages'; $env:NUGET_HTTP_CACHE_PATH='E:\watch\tmp\nuget\http'; $env:NUGET_PLUGINS_CACHE_PATH='E:\watch\tmp\nuget\plugins'; $env:NUGET_SCRATCH='E:\watch\tmp\nuget\scratch'; $env:TEMP='E:\watch\tmp\dotnet-temp'; $env:TMP='E:\watch\tmp\dotnet-temp'
```

- 启动应用：每次运行先设 `$env:CINEGLOSS_DATA_DIR` 为该次的证据目录，再运行 `pwsh scripts/Start-App.ps1 -File <片源> -MpvLog -MpvLogLevel v`。应用日志在 `<数据目录>\Logs\cinegloss-*.log`，mpv 日志在 `<数据目录>\Logs\mpv-*.log`。每次检查完用 `Get-Process CineGloss -ErrorAction SilentlyContinue | Stop-Process` 结束进程。
- 证据目录：`tmp/hdr-fix/before/<条件>/`、`tmp/hdr-fix/after/<条件>/`；文档里不链接 `tmp/`。
- 允许写入：本计划“文件职责”表列出的路径和 `tmp/hdr-fix/`。
- 禁止／不包含：
  - 不做音频直通与 30 分钟续播（U05～U07，仍按 M1 验收另记）。
  - 不开放色调映射设置。
  - 不改 `SwapChainBinder`、`DisplayHdrMonitor` 的检测逻辑。
  - 不提交 `tmp/`。
  - 不 stash 或还原用户已有的改动。
- 外部操作：见“执行授权”节。
- 验证强度：单人开发，以“定向测试 + 日志判据 + 用户目视 + CI 绿灯”为准。
  - 本地只跑 Debug 构建、`CineGloss.Infrastructure.Tests` 和各任务列出的真机运行，CI 跑全部测试。
  - 需要用户眼睛的项（U01 高光、U02 对比）不由执行者判为通过。
  - 计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - `git fetch origin`；从 `main` 建分支 `m1/fix-hdr-sdr-output` 并带上工作区改动；按任务提交。
  - `git push -u origin m1/fix-hdr-sdr-output`；`gh pr create`；`gh pr checks`；T03 判据满足后 `gh pr merge --squash --delete-branch`；合并后 `git switch main && git pull --ff-only`。
  - 用 `scripts/Set-WindowsHdr.ps1` 切换本机显示器的 Windows HDR，全部检查结束后恢复到 T01 步骤 1 记录的初始状态。
  - 启动、结束 CineGloss 进程；对其窗口截图、发送空格键（`scripts/Invoke-AppWindow.ps1 -Action Screenshot|Key`）。
  - 不直接向 `main` 推送；合并后的计划状态更新按 T03 步骤 6 留给下一个任务的分支。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案（例如预案 B 之后 SDR 仍为 PQ）。
- 计划内的用户关口：T03 步骤 5 等用户的目视结果；`Set-WindowsHdr.ps1` 失败时请用户在“设置 › 系统 › 屏幕 › 使用 HDR”手动切换。两处都不属于异常停止。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 播放中切换 Windows HDR 后，`target-*` 属性已变而渲染目标不变 | 继续播放的画面也换到对应传输；做不到时以当前位置重开同一文件 | T02 步骤 7（`video.target reason=display` 判据）、预案 A |
| `video-target-params` 已为 SDR，但交换链色彩空间仍为 PQ，画面仍过曝 | 交换链色彩空间与目标传输一致 | T02 步骤 7（mpv 日志色彩空间行）、预案 B |
| HDR 开启时打开 SDR 片源 | 保持现状：`trc=bt.1886`，亮度由 Windows 按 SDR 内容处理 | T02 步骤 6 矩阵行 S-on |
| HDR 开启但 DXGI 亮度无效（0 或非有限数） | `target-peak=auto`，传输仍为 `auto` | T02 步骤 1 `Display_options_restore_hdr_defaults_with_rounded_peak` |
| DisplayConfig 切换失败或系统未及时报告新状态 | 不臆测状态，以应用日志 `display.hdr enabled=` 为准；失败时请用户手动切换 | T01 步骤 3、T02 步骤 6 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `scripts/Set-WindowsHdr.ps1`（新建） | 查询、开启、关闭本机活动显示器的 Windows HDR | T01 |
| `scripts/Start-App.ps1` | 新增 `-MpvLogLevel`，传给应用 | T01 |
| `source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs` | 构造参数 `mpvLogLevel`（T01）；`ApplyDisplayHdr` 替换 `SetTargetPeak`（T02） | T01、T02 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs` | 读日志级别；`video.target` 日志字段与运行时复记（T01）；改用 `ApplyDisplayHdr`、预案 A（T02） | T01、T02 |
| `source/CineGloss.Infrastructure/Mpv/MpvVideoOptions.cs`（工作区已有） | `FormatTargetPeak`（已有）、`ForDisplay`（新增） | T01 提交、T02 修改 |
| `source/CineGloss.Infrastructure/Mpv/IMpvVideoOutput.cs` | `SetTargetPeak` 换成 `ApplyDisplayHdr` | T02 |
| `source/CineGloss.App.Windows/Video/WindowsMpvOptions.cs` | 创建选项改收 `DisplayHdrState`，展开 `ForDisplay`，加 `target-colorspace-hint-mode` | T02 |
| `source/tests/CineGloss.Infrastructure.Tests/Mpv/MpvVideoOptionsTests.cs`（新建） | `ForDisplay`、`FormatTargetPeak` 的纯函数测试 | T02 |
| `source/tests/CineGloss.Infrastructure.Tests/Mpv/MpvPlaybackEngineTests.cs` | 原生回归：创建选项被接受、运行时更新、峰值取整 | T02 |
| `docs/architecture/architecture-player.md` | 1.1 选项表、1.2 SDR／HDR 目标规则与运行时更新 | T03 |
| `docs/tasks/2026-11-28-m1-playback/acceptance.md`、`record.md` | U01、U02 结果，新增自动检查 A16；修复的根因与决定 | T03 |
| `docs/status.md` | 移除本修复的未完成项，更新 M1 行 | T03 |
| 本计划 | 进度、结果行、完成摘要 | 全部 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 诊断能力（日志级别、`video.target` 字段、HDR 切换脚本）与修复前证据 | 无 | `scripts/`、`MpvPlaybackEngine` 构造、`PlayerPage` 日志部分、`tmp/hdr-fix/before/` |
| T02 | SDR／HDR 目标选项修复、回归测试与修复后复测矩阵 | T01 的脚本、日志格式和修复前证据 | Infrastructure `Mpv/`、`WindowsMpvOptions`、`PlayerPage` 的 HDR 部分、测试、`tmp/hdr-fix/after/` |
| T03 | 文档同步、PR、用户目视确认、合并与状态更新 | T02 的提交和证据 | `docs/` 下列出的文件、本计划 |

## T01：诊断能力与修复前证据

**目标与验收：**

- `Start-App.ps1 -MpvLog -MpvLogLevel v` 产生 `v` 级 mpv 日志。
- 应用日志的 `video.target` 行含 `reason`、`trc`、`prim`、`peak`、`pos`；HDR 状态变化 1 秒后再记一行 `reason=display`。
- `Set-WindowsHdr.ps1` 能查询并切换 HDR。
- `tmp/hdr-fix/before/` 留有修复前在 HDR 关闭条件下复现 `trc=pq` 的证据。
- 构建和 `CineGloss.Infrastructure.Tests` 全部通过。

**依赖与已知事实：** 见“规格依据·规划时核实的事实”。工作区已有改动随本任务提交。

**阅读入口：**

- `source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs`：`StartIfReady`、`ApplyHdrState`、`CreateMpvLog`、`LogStartup`、`ReadTarget`。
- `source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs` 构造函数。
- `scripts/Start-App.ps1`。
- `scripts/Invoke-AppWindow.ps1` 的 `Add-Type` 写法，供新脚本参照。

**Files：**

- Create：`scripts/Set-WindowsHdr.ps1`。
- Modify：`scripts/Start-App.ps1`；`MpvPlaybackEngine` 构造函数；`PlayerPage.xaml.cs` 的 `CreateMpvLog` 调用处、`ApplyHdrState`、`LogStartup`、`ReadTarget`。
- Test：复用 `CineGloss.Infrastructure.Tests` 全部现有测试；本任务的行为由真机日志检查。
- 允许写入：上述文件，`tmp/hdr-fix/before/`。
- 禁止写入：目标色彩选项的取值（属于 T02）。

**Interfaces：**

- Consumes：不适用。
- Produces：
  - `MpvPlaybackEngine(IEnumerable<KeyValuePair<string, string>> options, Action<string, string>? mpvLog = null, string mpvLogLevel = "warn")`：`mpvLog` 不为空时请求 `mpvLogLevel` 级日志，否则在需要监视音频初始化时请求 `warn`。
  - 环境变量 `CINEGLOSS_MPV_LOG_LEVEL`（`warn`／`v`／`debug`，缺省或其他值按 `warn`）。
  - 日志行 `video.target reason=<start|display> trc=<gamma> prim=<primaries> peak=<max-luma> pos=<time-pos>`，取不到的字段写 `unknown`。
  - `pwsh scripts/Set-WindowsHdr.ps1 -State <On|Off|Query>`：标准输出一行 `hdr=on` 或 `hdr=off`，成功退出码为 0。

**失败与回滚：**

- 代码问题修复后重跑本任务检查。
- 若 `Set-WindowsHdr.ps1` 两种设置方式都失败，或 5 秒内读回不一致：脚本退出码为 1。本计划后续所有切换都改为请用户手动切换，以应用日志 `display.hdr enabled=` 为准，并在结果行注明。

**结果：** 诊断与切换脚本已实现，构建通过且 Infrastructure.Tests 44 项通过；HDR 初始状态由用户确认关闭，脚本查询／切换 API 返回错误（查询 31、设置 122），按预案改为手动保持关闭；修复前用合成 HDR10 和 P5 均复现 `trc=pq`，证据在 `tmp/hdr-fix/before/`。本轮修复前采集使用了合成片，真实 HDR10 在修复后矩阵复测。提交 `483b627`。

### 实施步骤

- [x] **步骤 1：建分支并记录初始 HDR 状态**

```powershell
git fetch origin
git switch -c m1/fix-hdr-sdr-output origin/main
```

工作区改动随切换保留；若 `origin/main` 已不是 `2fc15ce` 且切换报冲突，改为先 `git switch -c m1/fix-hdr-sdr-output`（基于本地 `main`），在 T03 开 PR 前 `git rebase origin/main`。初始 HDR 状态在步骤 3 写好脚本后立即记录。

- [x] **步骤 2：实现日志级别与 `video.target` 字段**
  - `Start-App.ps1`：新增 `[ValidateSet('warn', 'v', 'debug')] [string] $MpvLogLevel = 'warn'`；传 `-MpvLog` 时同时设置 `CINEGLOSS_MPV_LOG_LEVEL`。
  - `MpvPlaybackEngine`：按上方签名改造构造函数。
  - `PlayerPage`：
    - 创建引擎时传入 `CINEGLOSS_MPV_LOG_LEVEL`。
    - `ReadTarget` 返回 `(string Transfer, string Primaries, string Peak)`，色域取 JSON 的 `primaries`。
    - 新增 `LogTarget(IAppLog log, MpvPlaybackEngine active, string reason)`，`pos` 取 `time-pos` 属性字符串。`LogStartup` 改为调用它并传 `start`。
    - `hdrMonitor.Changed` 改订阅新的 `OnHdrChanged(DisplayHdrState state)`：先调用 `ApplyHdrState(state)`，再在界面线程 `await Task.Delay(1000)`，之后若 `engine` 仍是同一实例，调用 `LogTarget(…, "display")`。开播时直接调用 `ApplyHdrState` 的那一处保持不变。
- [x] **步骤 3：实现 `scripts/Set-WindowsHdr.ps1`**

  仿照 `Invoke-AppWindow.ps1`，用 `Add-Type` 声明 user32 的 `GetDisplayConfigBufferSizes`、`QueryDisplayConfig`（`QDC_ONLY_ACTIVE_PATHS=2`）、`DisplayConfigGetDeviceInfo`、`DisplayConfigSetDeviceInfo`。对每条活动路径的目标（`DISPLAYCONFIG_PATH_INFO` 72 字节，`targetInfo.adapterId` 在偏移 20，`targetInfo.id` 在偏移 28）执行下列操作：

  | 操作 | 首选 | 回退 |
  | --- | --- | --- |
  | 读 | `type=15` GET_ADVANCED_COLOR_INFO_2，36 字节；偏移 32 的 `activeColorMode==2` 为 HDR | `type=9` GET_ADVANCED_COLOR_INFO，32 字节；偏移 20 值的第 1 位（advancedColorEnabled） |
  | 写 | `type=16` SET_HDR_STATE，24 字节；偏移 20 的第 0 位 `enableHdr` | `type=10` SET_ADVANCED_COLOR_STATE，24 字节；第 0 位 `enableAdvancedColor` |

  头部为 `type`、`size`、`adapterId`（LUID，8 字节）、`id`，共 20 字节。写入后每 250 ms 读回一次，最多 5 秒，与请求一致才输出 `hdr=…` 并以 0 退出，否则以 1 退出并在标准错误写明使用的类型和返回码。

  写好后立即运行 `pwsh scripts/Set-WindowsHdr.ps1 -State Query | Out-File tmp/hdr-fix/initial-state.txt`，作为全部检查结束后要恢复的初始状态。
- [x] **步骤 4：构建并运行现有测试**

运行目录：`E:\watch`，先设置“全局约束”中的环境变量。

```powershell
dotnet build source/CineGloss.slnx -c Debug 2>&1 | Tee-Object tmp/hdr-fix/t01-build.log
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build 2>&1 | Tee-Object tmp/hdr-fix/t01-infrastructure.log
```

预期：构建 0 错误；测试全部通过，0 失败。

- [x] **步骤 5：采集修复前证据**
  1. `Set-WindowsHdr.ps1 -State Off`。
  2. 分别以 `CINEGLOSS_DATA_DIR=E:\watch\tmp\hdr-fix\before\off-<hdr10|p5>` 冷启动真实 HDR10 片源和 P5，等待 8 秒后结束进程。
  3. 判据：两次应用日志均有 `display.hdr enabled=False` 和 `video.target reason=start trc=pq`，即复现了缺陷。
  4. 在两份 mpv 日志里搜索 `color space|colorspace|swap chain|swapchain`，记录交换链色彩空间行。没有这类行时，用 `-MpvLogLevel debug` 重跑 hdr10 一次；仍没有时，在结果行记“交换链色彩空间无日志”，后续以 `video-target-params` 为准。
  5. 未复现 `trc=pq` 时，在结果行写明实际值，并继续 T02：T02 的判据不依赖复现。
- [x] **步骤 6：自审并提交**

  对照本任务目标和写入边界检查 diff。显式暂存：工作区已有的五个文件、`MpvVideoOptions.cs`、本计划、本任务改动的文件。提交信息 `chore: add HDR diagnostics and toggle script (T01)`。填写结果行。

## T02：SDR／HDR 目标选项修复与复测矩阵

**目标与验收：**

- 新增和修改的回归测试先失败后通过。
- 引擎创建与运行时更新都写入“全局约束”中的目标数值。
- 修复后复测矩阵各行满足判据，证据在 `tmp/hdr-fix/after/`。
- 用户目视项留给 T03。

**依赖与已知事实：** T01 的 `Set-WindowsHdr.ps1`、`video.target` 日志格式和修复前证据。

**阅读入口：**

- 本计划“规格依据·定稿的决定”1～5。
- `source/CineGloss.Infrastructure/Mpv/MpvVideoOptions.cs`、`IMpvVideoOutput.cs`。
- `MpvPlaybackEngine.SetTargetPeak`、`WindowsMpvOptions.Create`、`PlayerPage.ApplyHdrState`。
- `source/tests/CineGloss.Infrastructure.Tests/Mpv/MpvPlaybackEngineTests.cs` 的 `NewEngine`、`Target_peak_accepts_fractional_display_luminance`。

**Files：**

- Modify：
  - `MpvVideoOptions.cs`（`ForDisplay`）。
  - `IMpvVideoOutput.cs`、`MpvPlaybackEngine.cs`（`ApplyDisplayHdr`，删除 `SetTargetPeak`）。
  - `WindowsMpvOptions.cs`。
  - `PlayerPage.xaml.cs`（`StartIfReady` 的 `Create` 调用、`ApplyHdrState`）。
- Test：新建 `source/tests/CineGloss.Infrastructure.Tests/Mpv/MpvVideoOptionsTests.cs`；修改 `MpvPlaybackEngineTests.cs`。
- 允许写入：上述文件，`tmp/hdr-fix/after/`。
- 禁止写入：`SwapChainBinder`、`DisplayHdrMonitor`、`DisplayHdrState`、音频相关代码。

**Interfaces：**

- Consumes：T01 的 `MpvPlaybackEngine` 构造签名、`LogTarget` 日志格式、`Set-WindowsHdr.ps1`。
- Produces：
  - `public static KeyValuePair<string, string>[] MpvVideoOptions.ForDisplay(DisplayHdrState state)`：按顺序返回 `target-trc`、`target-prim`、`target-peak`。启用预案 B 时追加 `d3d11-output-csp`。
  - `void IMpvVideoOutput.ApplyDisplayHdr(DisplayHdrState state)`：`MpvPlaybackEngine` 对 `ForDisplay(state)` 的每一项调用 `SetProperty`。
  - `WindowsMpvOptions.Create(int widthPx, int heightPx, DisplayHdrState display, IReadOnlyList<KeyValuePair<string, string>> audioOptions)`：在 `target-colorspace-hint=yes` 之后依次加入 `target-colorspace-hint-mode=target` 和 `.. MpvVideoOptions.ForDisplay(display)`，替换原来单独的 `target-peak`。

**失败与回滚：**

- 测试或构建失败：修复后重跑本任务检查。
- 预案 A（运行时未生效）：步骤 7 中 `reason=display` 的 `trc` 未随 HDR 状态改变，而 `target-trc` 属性已变时：
  1. 在 `PlayerPage.ApplyHdrState` 中记住上次应用的 `IsHdrEnabled`。
  2. 只有在它改变、`viewModel` 已完成首次打开且没有正在进行的打开时，调用 `active.OpenAsync(session.Source, viewModel.Position, CancellationToken.None)`，以当前位置重开同一文件；暂停状态由引擎保留。
  3. 日志记 `display.reopen pos=<秒>`，重跑步骤 7。
- 预案 B（交换链色彩空间仍为 PQ，或日志已为 SDR 而截图仍明显过曝）：
  1. `ForDisplay` 在 SDR 时追加 `d3d11-output-csp=srgb`，在 HDR 时追加 `d3d11-output-csp=auto`。
  2. 同步修改步骤 1 的期望数组，重跑步骤 2～7。
  3. 仍不满足时停止（执行授权第 3 类），把修复前后证据路径交给用户。
- 每次退出本任务前都运行 `Set-WindowsHdr.ps1 -State <初始状态>`。

**结果：** Debug 构建 0 错误、0 警告，Infrastructure.Tests 51/51。HDR Off 下冷启动真实 HDR10、P5 和 SDR 均为 SDR/G22／BT.709／203 尼特，交换链 G22/P709，用户确认接受；HDR On 下合成／真实 HDR10 和 P5 均为 PQ／BT.2020／446 尼特，交换链重配 G2084/P2020；HDR On 下 SDR 仍为 bt.1886。七个矩阵条件均完成且截图哈希不同（短片 H-on-syn 的截图间隔提前至 2 秒）。同一进程 HDR → SDR → HDR → SDR 三次切换后 `video.target reason=display` 均随状态正确变化，最后 `pos=90.667643`；日志在 `tmp/hdr-fix/after/toggle/`，冷启动复开证据在 `tmp/hdr-fix/after/toggle-reopen-{on,off}/`。用户报告：HDR 开关后播放可暂停、续播，但窗口失焦后重新点击窗口，空格键未立即恢复，点击播放/暂停按钮后空格又正常；不阻断本修复，建议后续单独排查焦点。测试进程结束时用户显示状态为 Off（应用状态日志确认）；DisplayConfig 查询仍返回 31，因此未能用脚本读回。未启用预案 A 或 B。

### 实施步骤

- [x] **步骤 1：写 `MpvVideoOptionsTests`**

```csharp
public sealed class MpvVideoOptionsTests
{
    [Fact]
    public void Display_options_use_sdr_target_when_windows_hdr_is_off()
    {
        KeyValuePair<string, string>[] expected = [new("target-trc", "bt.1886"), new("target-prim", "bt.709"), new("target-peak", "auto")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(false, 445.760986328125)));
    }

    [Fact]
    public void Display_options_restore_hdr_defaults_with_rounded_peak()
    {
        KeyValuePair<string, string>[] expected = [new("target-trc", "auto"), new("target-prim", "auto"), new("target-peak", "446")];
        Assert.Equal(expected, MpvVideoOptions.ForDisplay(new DisplayHdrState(true, 445.760986328125)));
        Assert.Equal("auto", MpvVideoOptions.ForDisplay(new DisplayHdrState(true, 0)).Single(o => o.Key == "target-peak").Value);
    }

    [Theory]
    [InlineData(5.0, "10")]
    [InlineData(20000.0, "10000")]
    [InlineData(double.NaN, "auto")]
    public void Target_peak_is_clamped_to_libmpv_range(double nits, string expected) =>
        Assert.Equal(expected, MpvVideoOptions.FormatTargetPeak(nits));
}
```

- [x] **步骤 2：改写和新增 `MpvPlaybackEngineTests` 的原生回归**
  - `Target_peak_accepts_fractional_display_luminance`：`SetTargetPeak(445.760986328125)` 改为 `ApplyDisplayHdr(new DisplayHdrState(true, 445.760986328125))`，`SetTargetPeak(null)` 改为 `ApplyDisplayHdr(new DisplayHdrState(false, 445.760986328125))`；两条断言 `"446"`、`"auto"` 不变。
  - 新增 `Display_hdr_state_updates_target_properties_at_runtime`：同一引擎先应用 `(false, 445.760986328125)`，断言 `target-trc`、`target-prim`、`target-peak` 读回 `("bt.1886", "bt.709", "auto")`；再应用 `(true, 445.760986328125)`，断言 `("auto", "auto", "446")`。
  - 新增 `Initial_display_options_are_accepted`：以 `vo=null`、`ao=null`、`hwdec=no`、`target-colorspace-hint=yes`、`target-colorspace-hint-mode=target` 加 `.. MpvVideoOptions.ForDisplay(new DisplayHdrState(false, 0))` 构造引擎，断言三项读回 `("bt.1886", "bt.709", "auto")`，并且 `target-colorspace-hint-mode` 为 `"target"`。
- [x] **步骤 3：运行测试，确认因目标行为未实现而失败**

```powershell
dotnet build source/CineGloss.slnx -c Debug 2>&1 | Tee-Object tmp/hdr-fix/t02-red.log
```

预期：编译失败，错误只指向缺少 `ForDisplay` 和 `ApplyDisplayHdr`。若出现与此无关的错误，先修复环境。

- [x] **步骤 4：实现**

  按 Interfaces 实现 `ForDisplay`、`ApplyDisplayHdr`，删除 `SetTargetPeak`，并修改 `WindowsMpvOptions.Create`。`PlayerPage` 改用 `WindowsMpvOptions.Create(width, height, hdrMonitor.Current, audioOptions)`，`ApplyHdrState` 改调用 `active.ApplyDisplayHdr(state)`；`display.hdr` 日志格式不变。

- [x] **步骤 5：构建并运行测试**

```powershell
dotnet build source/CineGloss.slnx -c Debug 2>&1 | Tee-Object tmp/hdr-fix/t02-build.log
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build 2>&1 | Tee-Object tmp/hdr-fix/t02-infrastructure.log
```

预期：构建 0 错误；测试全部通过，包括步骤 1、2 的 6 个测试方法（其中 Theory 有 3 组数据）。

- [x] **步骤 6：冷启动复测矩阵**
  - 每行用独立的 `CINEGLOSS_DATA_DIR=E:\watch\tmp\hdr-fix\after\<行号>`。
  - 先用 `Set-WindowsHdr.ps1` 设好 HDR 状态，再冷启动并等待 8 秒。
  - 每次运行间隔 2 秒，用 `Invoke-AppWindow.ps1 -Action Screenshot` 截两张图；两张图的 SHA-256 不同，作为“画面在播放”的依据。
  - 判据中的值取自应用日志：

  | 行 | HDR | 片源 | 判据 |
  | --- | --- | --- | --- |
  | H-on-syn | 开 | HDR10 合成样片 | `display.hdr enabled=True`；`playback.started` 为 3840×2160、`hwdec=d3d11va`；`video.target` 为 `trc=pq`，`peak` 等于 `display.hdr` 中的峰值四舍五入 |
  | H-on-real | 开 | 真实 HDR10 | 尺寸 3840×2160；`trc=pq`，峰值同上 |
  | P-on | 开 | P5 | 尺寸 1920×1080；`trc=pq` |
  | H-off-real | 关 | 真实 HDR10 | `display.hdr enabled=False`；`trc=gamma2.2 prim=bt.709 peak=203.000000`（或 `peak=203`）；交换链为 `RGB_FULL_G22_NONE_P709` |
  | P-off | 关 | P5 | 同 H-off-real，尺寸 1920×1080 |
  | S-on | 开 | SDR 参照 | `trc=bt.1886`（与修复前相同） |
  | S-off | 关 | SDR 参照 | 同 H-off-real |

- [x] **步骤 7：同一进程双向切换**
  1. 在 HDR 开启时启动真实 HDR10 片源，数据目录 `after\toggle`，等待 5 秒。
  2. 手动关闭 Windows HDR，等待 3 秒：日志依次出现 `display.hdr enabled=False` 和 `video.target reason=display trc=gamma2.2 prim=bt.709 peak=203.000000`，交换链改为 `RGB_FULL_G22_NONE_P709`，且 `pos` 大于开播时的位置。
  3. 手动开启 Windows HDR，等待 3 秒：出现 `reason=display trc=pq`，`peak` 与取整峰值一致。
  4. 每次切换后，用 `Invoke-AppWindow.ps1 -Action Key -Keys Space` 暂停再恢复，确认界面可操作；再关掉该进程，冷启动同一片源，记录到 `after\toggle-reopen-<off|on>`，确认得到对应的传输。
  5. 不满足时按预案 A 或 B 处理。
- [x] **步骤 8：恢复 HDR、自审并提交**
  1. 恢复 `initial-state.txt` 记录的状态（Off）；脚本设置／查询均失败时，以 `display.hdr enabled=False` 日志确认。
  2. 对照本任务目标、写入边界和全局约束检查 diff。
  3. 显式暂存本任务改动的文件和本计划，提交信息 `fix: map HDR sources to SDR when Windows HDR is off (T02)`。
  4. 填写结果行，注明是否启用了预案 A 或 B。

## T03：文档、PR、用户确认与合并

**目标与验收：**

- architecture-player 1.1、1.2 与实现一致。
- M1 验收记录 A16，以及用户确认后的 U01、U02 结果；M1 记录写明根因与决定。
- PR 写明需求 ID、实际验证项和未验证项，CI 全部通过。
- 用户确认 U01、U02 通过后 squash 合并。
- `status.md` 和本计划进入完成状态。

**依赖与已知事实：** T02 的提交、矩阵证据，以及是否启用了预案 A、B。

**阅读入口：**

- `docs/architecture/architecture-player.md` 第 1.1、1.2 节。
- `docs/tasks/2026-11-28-m1-playback/acceptance.md` 的自动检查表、U01、U02。
- `record.md` 的“T07 HDR 关闭后过曝”。
- `docs/status.md`。
- `docs/roadmap.md` 第 2.1、2.5 节。

**Files：**

- Modify：
  - `docs/architecture/architecture-player.md`。
  - `docs/tasks/2026-11-28-m1-playback/acceptance.md`、`record.md`。
  - `docs/status.md`。
  - 本计划。
- Test：只检查文档改动内容与链接。
- 允许写入：上述文件。
- 禁止写入：源码。

**Interfaces：**

- Consumes：T02 的 `ForDisplay` 取值、预案启用情况、证据路径（不链接 `tmp/`）。
- Produces：不适用。

**失败与回滚：**

- CI 失败：在分支上修复，重跑相关检查后推送。
- 用户报告 U01 或 U02 失败：
  1. 在 acceptance 中把对应行写为失败并记下用户描述。
  2. 不合并，保留 PR 和分支。
  3. 计划状态保持“执行中”，结束执行并汇报。

**结果：** PR #14 在 U01、U02 通过目视复测且 CI `build-test` 通过后 squash 合并；main 已快进到 `92bf965`。M1 仍待 U05～U07。

### 实施步骤

- [x] **步骤 1：同步架构文档**
  - architecture-player 1.1 表格：
    - `target-colorspace-hint` 一行说明改为“交换链按目标设置色彩空间”。
    - 新增 `target-colorspace-hint-mode` 为 `target` 的一行。
    - `target-peak` 一行改为 `target-trc`／`target-prim`／`target-peak`，“见 1.2”。
  - 1.2 第 2 条改写：
    - HDR 开启时为 `auto`／`auto`／取整峰值。
    - 关闭时为 `bt.1886`／`bt.709`／`auto`；启用预案 B 时加上 `d3d11-output-csp`。
    - 原因：composition 模式取不到显示器信息，mpv 默认把显示器视为 HDR。
    - 开播和运行中更新使用同一组选项；启用预案 A 时写明切换 HDR 后以当前位置重开。
  - 更新日期行改为 `v1.7（SDR 输出目标）`。
- [x] **步骤 2：更新 M1 验收与记录**
  - 在 acceptance 自动检查表新增 A16：“HDR 开关下的目标选项与运行时更新”。来源写 `MpvVideoOptionsTests`、`MpvPlaybackEngineTests` 和本计划 T02 的矩阵，结果按 T02 实际情况填写。
  - U01、U02 先写“未验证（等待用户复测）”。
  - 在 record 的“T07 HDR 关闭后过曝”末尾写一段：根因（mpv 把未知显示器视为 HDR）、采用的选项、预案启用情况、证据目录名。
- [x] **步骤 3：检查文档改动**

  通读 diff；确认相对链接指向的文件存在、没有链接到 `tmp/`、acceptance 与 architecture-player 均小于 20KB。

- [x] **步骤 4：提交、推送、开 PR**
  1. 提交信息 `docs: sync HDR SDR output rules and acceptance (T03)`。
  2. 若步骤 1 用了本地 `main` 作基，先 `git rebase origin/main`。
  3. `git push -u origin m1/fix-hdr-sdr-output`。
  4. `gh pr create --base main --title "fix: map HDR sources to SDR when Windows HDR is off" --body-file tmp/hdr-fix/pr-body.md`。PR 描述写：做了什么；PLY-02、PLY-09；实际验证（测试、矩阵各行）；未验证项（U01、U02 待用户目视，U05～U07 不在本 PR）。
- [x] **步骤 5：请用户目视复测并等待结果**

  给用户一份清单，用户回复每项通过或失败：
  - 每项运行 `pwsh scripts/Start-App.ps1 -File <片源>`；本机 `Set-WindowsHdr.ps1` 读写失败，用户在 Windows 设置中手动切换 HDR，复测后恢复关闭。
  - U01：HDR 开启时，合成样片和真实 HDR10 的高光明显亮于 SDR 界面；HDR 关闭时，真实 HDR10 不过曝，高光保留层次。
  - U02：HDR 关闭与开启各一次，P5 与 PotPlayer 加杜比视界插件对比，无明显偏色或过曝。
  - 播放中切换 HDR 后，画面随之变化，界面可操作。
- [ ] **步骤 6：记录结果、合并、更新状态**
  1. 用户结果写入 acceptance 的 U01、U02 行（日期 + 用户原话摘要）。失败时按“失败与回滚”处理。
  2. 全部通过后：
     - `docs/status.md` 删掉 `m1/fix-hdr-sdr-output` 一条。
     - M1 行改为“U01、U02 复测通过，待补 U05～U07”。M1 仍为进行中，因为 U05～U07 未完成。
     - 本计划开头写 3～5 行完成摘要。
     - 提交 `docs: record HDR fix acceptance (T03)` 并推送。
  3. `gh pr checks <编号>` 全部通过后，`gh pr merge <编号> --squash --delete-branch`，然后 `git switch main && git pull --ff-only`。
  4. 在 `main` 的工作区把计划状态改为“已完成（日期，合并后 main 的短 SHA）”并填写 T03 结果行，不提交。这两行改动随下一个任务的分支一起提交，做法同 M1 计划由 PR #13 记录完成状态。向用户汇报时说明这处未提交改动。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序执行。只有“执行授权”节列出的三类情况和两处计划内用户关口才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”。
  - 每完成一步勾选，每完成一个任务填写其“结果”行。
  - 全部完成后按 T03 步骤 6 更新“计划状态”。
  - 不另写执行日志。
- 中断恢复：以复选框和“结果”行为断点。先只读核对现场：当前分支、`git log`、`Set-WindowsHdr.ps1 -State Query`、`tmp/hdr-fix/` 已有证据。已完成的步骤跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在分支 `m1/fix-hdr-sdr-output` 上实施，每个任务提交一次，合并时 squash 成一个提交。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进结果行；这次计划更新随下一个任务提交。
  - 未列入执行授权的 push、发布或部署不执行。
