# M1 播放：记录

用途：M1 过程中的决定和问题；里程碑完成后在开头写 3～5 行摘要，之后不再修改。
更新：2026-11-28。

- T01～T06 已合并，覆盖 WinUI 播放、本地媒体打开、最近观看、续播和 WASAPI 音频。合成 4K HEVC 样片三次开播耗时的中位数为 321 ms。
- 真机检查中，U03、U04 通过。U01、U02 在 Windows HDR 关闭后重开影片时过曝，M1 继续进行。
- U05～U07 未验证，分别涉及直通开关后重开、功放解码和真实片源的 30 分钟续播。

## 规划时的决定（2026-11-28）

用户在方案讨论中选了“按推荐来”，并说明本计划不需要执行授权节：

- 需要用户眼睛、耳朵或设备的检查集中在 M1 末尾一次做（[验收](acceptance.md) U01～U07）。各任务的 PR 把这些项写成未验证照常合并，检查不通过时另开修复任务。
- 开发和测试的数据不写 C 盘：数据根目录优先取环境变量 `CINEGLOSS_DATA_DIR`，开发启动脚本设为 `<仓库>\tmp\appdata\`，测试用 `<仓库>\tmp\test-runs\`。T02 把这条写进 architecture 第 4 节。
- 保留命令行打开文件（`CineGloss.exe <视频路径>`），T03 写进 architecture-player 1.1。
- 任务顺序改为 mpv-client → storage-foundation → video-surface → player-page → history-shell → audio，已改 [roadmap.md](../../roadmap.md) v1.3：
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

用户在开启 Windows HDR 时看到画面正常，关闭 HDR 后重开 HDR10 或杜比视界 P5 片源时出现过曝。同一轮日志有两次 HEVC 开播报告 `display.hdr enabled=False peak=auto`，同时渲染目标仍为 `trc=pq`，峰值分别为约 1001 和 1200 尼特。后续在 `m1/fix-hdr-sdr-output` 核对交换链输出色彩空间和 HDR 到 SDR 色调映射。

### T04 指针隐藏偏差

淡出后前台仍是 CineGloss，`GetCursorInfo` 仍返回 `showing=True`，光标句柄在淡出前后相同。试过平衡调用 `ShowCursor`、WinUI `ProtectedCursor` 和 `WM_SETCURSOR` 子类绑定透明光标，均未通过。按计划保留指针可见。后续可用 Windows App SDK 的 `IInputCursorStaticsInterop.CreateFromHCursor` 将透明光标直接交给 WinUI 命中区域，再验证指针恢复和窗口失焦行为。
