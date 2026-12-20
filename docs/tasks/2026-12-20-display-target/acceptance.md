# 显示设备类型验收

用途：记录 PLY-12（电视、投影按 BT.1886 原样输出）的自动测试、实机检查与用户检查。
更新：2026-12-20。

实机：笔记本（RTX 4060 HDMI，内置屏 BOE 2560 × 1600）接 Vidda M2 Pro（EDID `HEC0030`，3840 × 2160 60 Hz，投影伽马 BT.1886、电影制作人模式），Windows HDR 关闭。素材为近黑阶梯（背景 Y16，方块 Y17～58），不入库。

| 检查项 | 结果 | 日期 |
| --- | --- | --- |
| App.Windows Debug x64 构建 0 警告、0 错误 | 通过 | 2026-12-20 |
| Core.Tests 481 项、Presentation.Tests 490 项全部通过（含新增 `DisplayIdsTests`、`DisplaySettingsViewModelTests`） | 通过 | 2026-12-20 |
| Infrastructure.Tests 中 `MpvVideoOptionsTests`、`MpvPlaybackEngineTests`、`JsonSettingsStoreTests` 共 56 项通过（含运行中切换 hint 和色域、设置往返和清理） | 通过 | 2026-12-20 |
| 投影的屏幕标识读成 `HEC0030`，与 WMI `WmiMonitorID` 的厂商 HEC、产品码 0030 一致；内置屏读成 `BOE0A1F` | 通过 | 2026-12-20 |
| 投影按默认“电脑显示器”：`display.target kind=Monitor hint=yes`，`video.target trc=gamma2.2`（与现版本相同） | 通过 | 2026-12-20 |
| 投影设为“电视或投影 · BT.709”：`display.target kind=TvBt709 hint=no`，`video.target trc=bt.1886 prim=bt.709` | 通过 | 2026-12-20 |
| 播放中把窗口移到内置屏：`kind=Monitor hint=yes`，1 秒后 `trc=gamma2.2`；移回投影：`kind=TvBt709 hint=no`，`trc=bt.1886`（运行中开关 hint 生效） | 通过 | 2026-12-20 |
| 投影设为“电视或投影 · BT.2020”：`hint=no`，`video.target trc=bt.1886 prim=bt.2020` | 通过 | 2026-12-20 |
| 设置 → 播放 → “显示设备”列出 HISENSE（3840 × 2160 · 60 Hz · HDMI）和内置屏幕（2560 × 1600 · 165 Hz · 内置 · 窗口所在），读回已存的类型 | 通过 | 2026-12-20 |
| 选 BT.2020 弹出确认框（三项设备设置和偏淡提醒），点“取消”后下拉框回到“电脑显示器”，设置文件不变 | 通过 | 2026-12-20 |
| HISENSE 从 BT.2020 改选 BT.709：确认框无提醒段，点“已设置好”后存为 `tvBt709`，再弹出“记得改回色彩空间” | 通过 | 2026-12-20 |

## 未验证

| 项 | 说明 |
| --- | --- |
| 播放中在设置页改类型后即时生效 | 代码会在设置变化时重新应用；本次只验证了窗口换屏触发的运行中切换，未在播放时改设置 |
| Windows HDR 打开时的“HDR 已打开”提示和 HDR 输出 | 投影未开 HDR，只有单元测试覆盖 |
| 同型号两块屏幕共用一项设置 | 没有两块同型号屏幕 |

## 用户检查

| 检查项 | 结果 | 日期 |
| --- | --- | --- |
| 投影设为 BT.709 时近黑阶梯观感与绿联播放器一致（第 5 格起不再明显） | 未验证 | 2026-12-20 |
| BT.2020 模式加投影手动固定 BT.2020，与 BT.709 组合在同一片段上的色彩对比 | 未验证 | 2026-12-20 |
| 确认框文字、手柄在下拉框和对话框里的操作 | 未验证 | 2026-12-20 |
