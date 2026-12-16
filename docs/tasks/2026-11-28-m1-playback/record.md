# M1 播放：记录

用途：M1 过程中的决定和问题；里程碑完成后在开头写 3～5 行摘要，之后不再修改。
更新：2026-11-28。

- T01～T06 已合并，覆盖 WinUI 播放、本地媒体打开、最近观看、续播和 WASAPI 音频。合成 4K HEVC 样片开播耗时中位数 321 ms，真实 4K HDR10 剧集约 0.4 秒。
- 真机检查首轮 U01、U02 在 Windows HDR 关闭后过曝，经 `m1/fix-hdr-sdr-output`（PR #14）修复后用户目视复测通过。
- 复测中发现单击画面后空格键失效，经 `m1/fix-player-focus`（PR #15）修复（A17）。
- U03～U05、U07 通过；U06 功放直通缺设备未验证；控制栏淡出后指针不隐藏按预案保留为偏差。

## 规划时的决定（2026-11-28）

用户在方案讨论中选了“按推荐来”，并说明本计划不需要执行授权节：

- 需要用户眼睛、耳朵或设备的检查集中在 M1 末尾一次做（[验收](acceptance.md) U01～U07）。各任务的 PR 把这些项写成未验证照常合并，检查不通过时另开修复任务。
- 开发和测试的数据不写 C 盘：数据根目录优先取环境变量 `CINEGLOSS_DATA_DIR`，开发启动脚本设为 `<仓库>\tmp\appdata\`，测试用 `<仓库>\tmp\test-runs\`。T02 把这条写进 architecture 第 4 节。
- 保留命令行打开文件（`CineGloss.exe <视频路径>`），T03 写进 architecture-player 1.1。
- 任务顺序改为 mpv-client → storage-foundation → video-surface → player-page → history-shell → audio，已改 [roadmap.md](../../roadmap/roadmap.md) v1.3：
  - history-shell 提前，因为音频两项设置要加进它建的设置页；
  - storage-foundation 提前，因为开播耗时要写进它提供的日志。
- M1 没有 roadmap 2.6 里需要确认的操作，所以计划不设“执行授权”节；推分支、开 PR、CI 绿灯后自行合并按 roadmap 2.1 走。

规划时还补定了规格没写的细节，以计划“规格依据”节的表为准。其中会影响以后里程碑的有：

- 控制栏和左侧导航只放 M1 能用的项，其余到所属里程碑再加；
- `InputAction` 加 `ToggleFullScreen`、`OpenFile`，`InputCommand` 带数值，以区分键盘跳 5 秒和手柄跳 10 秒；
- `IPlaybackEngine` 加 `SetVolume`，`SetEngineSubtitle` 到 M2 再加；
- 保存的音频设备已不存在时改用 `auto`；
- 直通开关只在设置页，下次打开视频时生效。

规划时核实的技术事实（libmpv 0.42 实测、WinAppSDK 1.8 接口、NuGet 版本、ffmpeg 编码器）写在计划“规格依据”节。本机没有 HDMI 音频端点，PLY-03 预计记为未验证。

## 执行中的决定和问题

### T07 HDR 关闭后过曝

用户在开启 Windows HDR 时看到画面正常，关闭 HDR 后重开 HDR10 或杜比视界 P5 片源时出现过曝。修复前合成 HDR10 和 P5 日志均为 `display.hdr enabled=False`、`trc=pq`、`prim=bt.2020`，与交换链无法查询显示器输出信息相符：mpv 将未知目标视为 HDR。修复时启用 `target-colorspace-hint-mode=target`，统一按显示状态写入 `target-trc`、`target-prim` 和 `target-peak`；HDR 关闭时分别为 `bt.1886`、`bt.709`、`auto`，实测 D3D11 输出为 G22/P709 SDR，目标日志为 `gamma2.2`、203 尼特。HDR 开启时 HDR10/P5 输出 PQ、BT.2020，峰值取整为 446 尼特；同一进程切换也随状态更新，未启用预案 A 或 B。矩阵证据保存在 `tmp/hdr-fix/after/`，详见修复计划 T02 结果。U01 高光层次及 U02 与 PotPlayer 的画面对比仍待用户目视。HDR 切换时用户另报告失焦后重新点窗口，空格键未立即恢复，原因与修复见下文“单击画面后空格键失效”。2026-11-28 用户完成 U01、U02 目视复测并确认均通过：合成与真实 HDR10 的 HDR 高光及 SDR 层次符合预期，P5 在 HDR 开、关时与 PotPlayer 插件对比均无明显偏色或过曝。

### 单击画面后空格键失效

T07 复测时用户报告：切换 HDR 后回到窗口，空格键偶尔不能暂停或恢复，点击播放/暂停按钮后恢复正常。临时焦点日志显示，与 HDR 和窗口失焦无关：单击视频画面时，命中区域没有可聚焦控件，WinUI 把焦点交给窗口内容外层的根 `ScrollViewer`，焦点离开 `PlayerPage`，页面的 `PreviewKeyDown` 不再收到按键。用户切回窗口时点在画面上就会失效，点在标题栏则不会；T04 的焦点脚本点的是标题栏，因此未覆盖这一路径。修复在 `PlayerRoot` 的 `LosingFocus` 中处理：焦点要去的是播放页的外层祖先时，改为留在 `PlayerRoot`；菜单、音量浮层和对话框位于弹出层，不是祖先，仍可获得焦点。复测见验收 A17。

### T04 指针隐藏偏差

淡出后前台仍是 CineGloss，`GetCursorInfo` 仍返回 `showing=True`，光标句柄在淡出前后相同。试过平衡调用 `ShowCursor`、WinUI `ProtectedCursor` 和 `WM_SETCURSOR` 子类绑定透明光标，均未通过。按计划保留指针可见。后续可用 Windows App SDK 的 `IInputCursorStaticsInterop.CreateFromHCursor` 将透明光标直接交给 WinUI 命中区域，再验证指针恢复和窗口失焦行为。
