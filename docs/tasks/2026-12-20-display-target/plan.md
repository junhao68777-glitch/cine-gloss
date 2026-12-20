# 显示设备类型（电视、投影按 BT.1886 原样输出）计划

用途：PLY-12 的实现计划：设置里按屏幕选“电脑显示器 / 电视或投影 · BT.709 / 电视或投影 · BT.2020”，电视和投影按 BT.1886 原样输出。
更新：2026-12-20。

## 1. 背景

在 Vidda M2 Pro 投影上实测（近黑阶梯 Y17～58，投影伽马 BT.1886、电影制作人模式）：

- 现版本从第 5 格起就能看到暗部方块；绿联播放器（电脑经 HDMI、投影本机）几乎看不到。
- 原因：`target-colorspace-hint=yes` 时，D3D11 的 SDR 交换链只接受 G22 标记，视频目标实际变成 `gamma2.2`。mpv 按完整的 BT.1886 公式（黑位约 1000:1）把信号换算到 2.2，近黑被抬起；投影再按 BT.1886 显示一遍，暗部就比片源亮。
- 测试构建关掉 hint、`target-trc=bt.1886` 后，视频目标读回 `bt.1886`，阶梯观感与绿联一致。

对电脑显示器（2.2 伽马）来说，现有换算是对的；对按 BT.1886 显示的电视和投影则是多抬了一次暗部。用户决定对齐专业影院：电视和投影按 BT.1886 原样输出，不额外提亮暗部；支持在设备固定为 BT.2020 时按 BT.2020 色域输出。

界面选定 [display.html](../../product-design/prototypes/display.html) 的方案 A（按屏幕列出）。

## 2. 范围

| 项 | 内容 |
| --- | --- |
| 需求 | 新增 PLY-12；`requirements.md` 接近 20KB，先把 4.7 节（多端与视频来源）拆到 `requirements-sources.md` |
| 产品设计 | `product-design-settings.md` 播放组加“显示设备”，新规则 UX-SET-08（列表、对话框、改回提示） |
| 架构 | `architecture-player.md` 1.2 节移到新文件 `architecture-player-display.md` 并改写：显示设备识别、目标选项表、运行中切换 |
| Core | `DisplayKind`（Monitor / TvBt709 / TvBt2020）、`ConnectedDisplay`、`IDisplayCatalog`；`PlaybackSettings.DisplayKinds`（屏幕标识 → 类型，只存非默认值） |
| Infrastructure | `MpvVideoOptions.ForDisplay(hdr, kind)` 输出 `target-colorspace-hint` 和三项目标；`IMpvVideoOutput.ApplyDisplay`；设置文件读写和清理 |
| Presentation | `DisplaySettingsViewModel`：屏幕行、选项、对话框文字 |
| App.Windows | `WindowsDisplayCatalog`（QueryDisplayConfig 读 EDID 厂商和型号、名称、分辨率、刷新率、接口、HDR）；`DisplayHdrMonitor` 改为 `WindowDisplayMonitor`，同时报告窗口所在屏幕的标识；播放页按“屏幕类型 + HDR”应用目标，设置变化时即时更新；设置页新小节和对话框 |

不做：亮度、伽马、暗部提亮等额外调节；自动猜测屏幕是不是电视（EDID 不可靠）；Windows HDR 打开时的行为变化。

## 3. 目标选项

| 情况 | `target-colorspace-hint` | `target-trc` | `target-prim` | `target-peak` |
| --- | --- | --- | --- | --- |
| Windows HDR 打开（任何类型） | `yes` | `auto` | `auto` | MaxLuminance |
| SDR，电脑显示器（默认，同现状） | `yes` | `bt.1886` | `bt.709` | `auto` |
| SDR，电视或投影 · BT.709 | `no` | `bt.1886` | `bt.709` | `auto` |
| SDR，电视或投影 · BT.2020 | `no` | `bt.1886` | `bt.2020` | `auto` |

## 4. 屏幕标识

`QueryDisplayConfig` 的每条活动路径取 `DISPLAYCONFIG_TARGET_DEVICE_NAME`：EDID 厂商码（三个字母）加产品码（四位十六进制），如 `HEC0089`；EDID 无效时退回 `monitorDevicePath`。同型号的两块屏幕共用一项设置。名称用 `monitorFriendlyDeviceName`，内置屏或名称为空时写“内置屏幕”/“显示器”。

## 5. 验证

- 单元测试：`MpvVideoOptionsTests`（四种情况）、`MpvPlaybackEngineTests`（运行中切换 hint 和色域，读回属性）、`JsonSettingsStoreTests`（往返、未知值清理）、`DisplaySettingsViewModelTests`（行文字、保存、改回默认时删除键、对话框文字）。
- 构建：受影响项目 Debug 构建，App.Windows Release x64 构建。
- 实机（Vidda M2 Pro，HDMI）：HISENSE 设为“电视或投影 · BT.709”后播放近黑阶梯，日志 `video.target` 为 `trc=bt.1886`；窗口移到笔记本屏读回 `gamma2.2`，再移回投影读回 `bt.1886`（验证运行中切换 hint）。BT.2020 读回 `prim=bt.2020`。
- 用户检查：阶梯观感与绿联一致；“电视或投影 · BT.2020”加投影固定 BT.2020 与 BT.709 组合在同一片段上的色彩对比；对话框文字和手柄操作。
