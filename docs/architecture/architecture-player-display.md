# 架构：视频输出目标（HDR 与显示设备类型）

用途：播放页按窗口所在屏幕决定 mpv 视频输出目标的技术方案：Windows HDR 检测、显示设备类型（电脑显示器 / 电视或投影）、屏幕识别、运行中切换（PLY-02、PLY-12）；嵌入方式和初始化选项见 [architecture-player.md](architecture-player.md) 第 1.1 节，界面见 [product-design-settings.md](../product-design/product-design-settings.md) UX-SET-08。
更新：2026-12-20，v1.0（从 architecture-player.md 1.2 节移出；加显示设备类型、屏幕识别和 hint 开关）。

## 1. 为什么要区分显示设备

composition 模式下 mpv 无法查询交换链的目标显示器信息；未知目标会被当作 HDR，因此 Windows HDR 关闭时，默认输出仍可能是 PQ。应用用 `target-colorspace-hint-mode=target` 加 `target-trc`、`target-prim`、`target-peak` 明确指定目标。

`target-colorspace-hint=yes` 时，D3D11 的 SDR 交换链只接受 `RGB_FULL_G22_NONE_P709`，视频目标读回 `gamma2.2`、BT.709、203 尼特（mpv 的 SDR 参考峰值）。mpv 按完整的 BT.1886 公式（按约 1000:1 的黑位）把片源换算到 2.2：这对按 2.2 显示的电脑显示器是对的，但电视、投影本身就按 BT.1886 显示，再换算一次会把近黑抬亮。Vidda M2 Pro 实测：现做法从近黑阶梯第 5 格（Y21）起就能看到方块，投影自带播放器和电脑上的绿联播放器几乎看不到；关掉 hint、目标为 `bt.1886` 后读回 `bt.1886`，观感与它们一致。

因此按屏幕区分类型（`DisplayKind`）：`Monitor`（默认）、`TvBt709`、`TvBt2020`。

## 2. 目标选项

`MpvVideoOptions.ForDisplay(DisplayHdrState, DisplayKind)` 统一提供开播及运行中的四项选项：

| 情况 | `target-colorspace-hint` | `target-trc` | `target-prim` | `target-peak` |
| --- | --- | --- | --- | --- |
| Windows HDR 打开（任何类型） | `yes` | `auto` | `auto` | 有效 `MaxLuminance` 四舍五入并限制在 10～10000，否则 `auto` |
| SDR，`Monitor` | `yes` | `bt.1886` | `bt.709` | `auto` |
| SDR，`TvBt709` | `no` | `bt.1886` | `bt.709` | `auto` |
| SDR，`TvBt2020` | `no` | `bt.1886` | `bt.2020` | `auto` |

- HDR 打开时屏幕类型不起作用：交换链按 PQ / BT.2020 输出，由系统和设备处理。
- hint 关闭时交换链不带色彩空间标记，Windows 按默认 SDR 原样送出像素值；`bt.1886` → `bt.1886` 不做伽马换算，HDR 片源按 BT.1886 色调映射到 SDR。
- `TvBt2020`：像素按 BT.2020 色域编码，设备的色彩空间要手动固定为 BT.2020（设备看不到标记，“自动”会按 BT.709 解读，颜色偏淡）。界面（XAML）不受 mpv 影响，仍是 BT.709，所以在这个模式下会偏艳。
- `target-colorspace-hint-mode=target` 固定在初始化选项里；`target-colorspace-hint` 从初始化选项移进 `ForDisplay`。
- 色调映射、色域映射等参数用 mpv 默认值，不开放给用户。

## 3. 屏幕识别

`WindowsDisplayCatalog`（App.Windows）用 `QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS)` 枚举活动路径，每条路径用 `DisplayConfigGetDeviceInfo` 读：

| 信息 | 来源 |
| --- | --- |
| 标识 | `DISPLAYCONFIG_TARGET_DEVICE_NAME` 的 EDID 厂商码（解码成三个字母）加产品码（四位十六进制），如 `HEC0089`；EDID 无效时用 `monitorDevicePath` |
| 名称 | `monitorFriendlyDeviceName`；为空时内置屏写“内置屏幕”，其他写“显示器” |
| 接口 | `outputTechnology`：内置（`INTERNAL`、`DISPLAYPORT_EMBEDDED`、`UDI_EMBEDDED`）、HDMI、DisplayPort，其余不写 |
| 分辨率、刷新率 | 路径的源模式宽高、目标模式的 `vSyncFreq` |
| HDR | `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO.advancedColorEnabled` |
| 窗口所在 | 源设备的 GDI 名（`viewGdiDeviceName`）等于主窗口所在 `HMONITOR` 的 `MONITORINFOEX.szDevice` |

同型号的两块屏幕标识相同，共用一项设置。设置存为 `PlaybackSettings.DisplayKinds`（标识 → 类型），只存非 `Monitor` 的项；读设置时丢掉未知类型。

## 4. 播放页的更新流程

1. `WindowDisplayMonitor` 跟踪窗口中心所在的 `HMONITOR`：读 DXGI 输出的 `IDXGIOutput6`，`ColorSpace` 为 `RGB_FULL_G2084_NONE_P2020` 时视为 HDR 开启，再读 `MaxLuminance`；同时用第 3 节的方法查这块屏幕的标识和名称。
2. 窗口移动或缩放后中心所在显示器变了（`AppWindow.Changed`）、`WM_DISPLAYCHANGE` 或显示器高级颜色信息变化时重读；结果（标识、HDR 状态）有变化才通知。
3. 播放页用“HDR 状态 + 设置里这块屏幕的类型”调用 `IMpvVideoOutput.ApplyDisplay`，四项选项都在运行中写入引擎。设置变化（在设置页改了这块屏幕的类型）时同样重新应用，不用重开视频。
4. 每次应用写日志 `display.target`：`id`、`kind`、`hdr`、`peak`、`hint`、`scale`；1 秒后再写一条 `video.target`（读 `video-target-params` 的 `trc`、`prim`、`peak`），用来确认目标真正生效。
