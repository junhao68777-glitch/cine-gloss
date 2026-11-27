# T14 视频嵌入方式实测调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

- **推荐 ② `gpu-next`，并用 mpv 的 composition 模式把画面交给 WinUI 的 `SwapChainPanel`（R3）。**
  - 第一轮 ① `render` 的 HDR10 色条高亮层次丢失（C1），杜比视界 P5 明显偏色（C3）。按 R3，① 的 HDR10 不正常时推荐 ②。
  - ② 有两种承载方式，都实测通过：
    - **composition 模式（推荐）**：设 `d3d11-output-mode=composition` 后，mpv 不建窗口，只创建合成交换链。应用读 `display-swapchain` 属性拿到交换链，放进 `SwapChainPanel`，再用 `d3d11-composition-size` 同步尺寸。HDR10、P5 都正常（C7、C8），XAML 的字幕、文字和光标直接叠在视频上。
    - **`wid` + 原生子窗口**：HDR10、P5 都正常（C2′、C4′），但子窗口会盖住所有 XAML。产品设计里叠在视频上的顶栏、控制栏、菜单、右侧面板、字幕、查词卡和光标，都得改成 mpv 位图叠加。首轮黑屏（C2、C4）就是这种遮挡造成的，见下方“② 黑屏原因”。
- **P5 只能走 `gpu-next`。** mpv 只在 `gpu-next` 里做杜比视界重塑，libmpv render API 目前只能接旧的 `vo_gpu`，所以 ① 的 P5 偏色是结构限制，调参数解决不了（[mpv wiki](https://github-wiki-see.page/m/mpv-player/mpv/wiki/GPU-Next-vs-GPU)）。
- **composition 模式要应用自己提供显示器亮度。**
  - 没有窗口时，mpv 查不到显示器，日志会报 `Failed to query swap chain's output information`，也读不到峰值亮度。
  - 所以应用要用 DXGI 读出所在显示器的 HDR 状态和 `MaxLuminance`，作为 `target-peak` 传给 mpv（C7、C8 就是这样做的）。窗口移到另一台显示器或切换 HDR 时，要重新设置。
  - 交换链的色彩空间仍由 `target-colorspace-hint` 自动切到 PQ/BT.2020，日志显示切换成功。
- **手柄维持 WGI 首选，XInput 留作备选。**
  - 在同一只 Xbox 协议手柄上，用户确认 C5、C6 都能用 A 暂停和恢复、右摇杆移动可见光标，重新接入后 A 仍有效；C8 中 XAML 光标也跟手。
  - 暂停和摇杆逻辑实际走 WGI，XInput 只读取状态，没有做 XInput 控制的对照。
  - 正式版仍按 [T03](T03-gamepad-input.md) 只在应用激活时处理手柄输入。
- **官方 LGPL 版能用 D3D11VA 硬解本次两类 4K HEVC 样片。** 没有测其他编码，也没有测 HDMI 直通。

### ② 黑屏原因

测试程序原来把 WinUI 顶层窗口的句柄传给 `wid`，mpv 在这个句柄下创建自己的子窗口。WinUI 3 的 XAML 内容却在另一个铺满客户区的子窗口 `Microsoft.UI.Content.DesktopChildSiteBridge` 里，层级更高，把 mpv 窗口整个盖住了。

改为让应用建一个原生子窗口，置于最上层，再把它的句柄传给 mpv 后，视频就能显示。日志记录的子窗口 Z 序（从上到下）：
- 修复前：`DesktopChildSiteBridge` → `mpv`
- 修复后：自建承载窗口（内含 `mpv`）→ `DesktopChildSiteBridge`

### 实测记录

开启 Windows HDR 后，DXGI 报告 RTX 4060 Laptop 的测试输出：HDR 已开启，峰值 446 尼特，输出位深字段为 8。

- ①：用应用创建的 10-bit PQ 交换链，`target-peak` 设为 446。
- ②：用 `gpu-next` / D3D11 并打开 `target-colorspace-hint`，交换链切到 R10G10B10A2、PQ/BT.2020。composition 模式另由应用传入 `target-peak=446`。

两组本地样片都是 3840×2160 HEVC，输入为 BT.2020/PQ：
- HDR10 样片是 1000 尼特的色调映射与剪切测试图；
- P5 样片由容器元数据和 mpv 的 `dvprofile=5` 共同确认。

“首次播放事件”指从发出加载请求到首次 `PLAYBACK_RESTART`，不是从用户打开文件到看见画面的耗时。截图都经过 Windows 转换，只作参考。

| 用例 | 样片及视频输出 | 首次播放事件 | 用户观察与日志 |
| --- | --- | ---: | --- |
| C1 | HDR10，① | 382 ms | 有画面，用户认为亮暗不太正常；截图中七条色条从 240 尼特起几乎全部融成一片。XAML 白字舒适，播放流畅。 |
| C2 | HDR10，② 传顶层句柄 | 568 ms | 黑屏，只有 XAML 字样。 |
| C3 | P5，① | 59 ms | 有画面，明显偏色。 |
| C4 | P5，② 传顶层句柄 + 位图 | 505 ms | 黑屏，位图不可见。 |
| C5 | HDR10，①，测手柄 | 322 ms | 前台 A 和右摇杆有效；重连后仍有效；失焦时按 A 不切换暂停。 |
| C6 | HDR10，② 传顶层句柄 + 位图，测手柄 | 588 ms | 手柄表现同 C5。右摇杆移动的是 XAML 光标，位图不可见。 |
| C2′ | HDR10，② 子窗口 | 595 ms | 能出画，播放流畅。截图中白、黄、青色条到约 900 尼特仍能分辨方格，绿约 820，红、品红约 620～650 尼特开始融合。屏幕峰值只有 446 尼特，这属于色调映射的压缩。 |
| C4′ | P5，② 子窗口 + 位图 | 465～468 ms | 颜色正常，肤色、天空、云层不偏紫也不偏绿。位图白字和灰阶方块清晰；黄色位图光标随右摇杆移动，跟手、不闪烁。用户觉得网易爆米花更鲜艳。 |
| C7 | HDR10，② composition + XAML 叠加 | 730 ms | 用户认为和 C2′ 差不多；同屏截图中高亮层次比 PotPlayer 多。叠在视频上的 XAML 白字没问题，播放流畅。 |
| C8 | P5，② composition + XAML 光标 | 432 ms | 颜色正常，和网易爆米花同场景截图接近；PotPlayer 明显偏绿。XAML 光标随右摇杆移动，跟手。 |

C5、C6 都记录了 WGI 设备加入和 XInput 连接，但没有记录到断开再接入，“重连后仍可用”来自用户观察。

## 选项与取舍

| 选项 | 画质与 PLY-09 | 叠加成本与 UX-DIC-02 |
| --- | --- | --- |
| ① 全用 `render` | HDR10 高光层次丢失；P5 偏色，且是结构限制，不满足 PLY-09。 | XAML 直接可用。 |
| ② composition + `SwapChainPanel`（推荐） | HDR10、P5 都正常；峰值亮度由应用提供。 | XAML 照常叠加：顶栏、控制栏、菜单、面板、字幕、卡片、光标按产品设计实现，词的边界直接取自 XAML 排版。 |
| ② `wid` + 原生子窗口 | HDR10、P5 都正常；mpv 自己读显示器。 | 屏内所有界面都要改成 mpv 叠加（位图或 ASS），坐标、命中、菜单焦点都得自己实现，成本最高。 |

## 需求对照

| 需求 | 本轮结果 | 依据 |
| --- | --- | --- |
| PLY-01 本地视频 | 部分 | 两类 4K HEVC 样片在 ② 中可见；其他编码和容器没测。 |
| PLY-02 不降质、HDR10 输出 | ② 通过（肉眼） | C2′、C7 为 10-bit PQ 输出，高光层次明显好于 ①；没有用仪器测亮度。 |
| PLY-09 杜比视界 | ② P5 通过（肉眼） | C4′、C8 颜色正常；P7、P8 没测。 |
| NFR-02 本地 4K 两秒内开始播放 | 仅供参考 | ② 从加载到首次播放事件 432～730 ms。 |
| INP-02 手柄播放控制 | 部分 | WGI 下 A 暂停、恢复有效；正式按键表还没实现。 |
| UX-DIC-02 右摇杆指词 | 部分 | C8 中 XAML 光标可见、跟手；词级命中和吸附没验证。 |

## 许可证与条款

- 本轮用官方 Windows x64 的 libmpv v0.42.0 LGPL 构建，压缩包内有 `LICENSE.LGPL`。正式分发时按 LGPLv3 保留许可声明和文本，使用用户可替换的独立 `libmpv-2.dll`，并提供这个 DLL 的完整对应源码和构建材料，见 [T12](T12-licenses.md)。
- composition 模式只用到 WinUI 的 `SwapChainPanel` 和 DXGI，不引入新依赖。

## 待用户决定

1. **② 的承载方式**：推荐 composition 模式（`SwapChainPanel`）代替原生子窗口，产品设计里的界面层都不用改。

## 未核实

- 网易爆米花更鲜艳的原因：可能是 gpu-next 默认的色调映射和色域映射比较保守（推断）。可以调 `tone-mapping`、`gamut-mapping-mode`、`target-peak` 对照，这轮没做。
- composition 模式下的高 DPI 缩放（本机为 100%）、窗口拖到另一台显示器、运行中开关 HDR、全屏切换；HDR10 实景片段（只测了色条）。
- 杜比视界 P7/P8、原生 Dolby Vision 显示器输出、其他编解码器和容器、其他型号手柄；没有 HDMI 功放，PLY-03 多声道直通没测。

## 来源

- 当前测试包的本机 DXGI、libmpv 日志，以及 C1～C8、C2′、C4′ 的对话回答。样片和截图不入库。
- mpv v0.42.0：[`d3d11-output-mode`、`d3d11-composition-size`、`wid`、`target-colorspace-hint` 等选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)、[D3D11 render API](https://github.com/mpv-player/mpv/blob/v0.42.0/include/mpv/render_d3d11.h)、[`overlay-add` 命令](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)、[vo 文档](https://github.com/mpv-player/mpv/blob/master/DOCS/man/vo.rst)、[发行说明](https://github.com/mpv-player/mpv/releases/tag/v0.42.0)。
- [mpv wiki：GPU Next vs GPU](https://github-wiki-see.page/m/mpv-player/mpv/wiki/GPU-Next-vs-GPU)、[Windows HDR 与 Advanced Color](https://learn.microsoft.com/en-us/windows/win32/direct3darticles/high-dynamic-range)、[WinUI 文本控件](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/text-block)。
- 项目依据：[T02 字幕叠加](T02-subtitle-overlay.md)、[T03 手柄](T03-gamepad-input.md)、[T12 许可](T12-licenses.md)、[G05 计划](../plan-validation/G05-embedding-test.md)、[主计划 R1～R4](../plan-validation/master.md)。
