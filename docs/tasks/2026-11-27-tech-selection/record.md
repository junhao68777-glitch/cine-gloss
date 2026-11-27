# 技术选型记录

用途：技术选型阶段的讨论过程和决定理由；定稿后的技术方案见 [docs/architecture/](../../architecture/architecture.md)。
更新：2026-11-27。状态：已完成。

> 摘要：按播放内核与界面框架 → 数据来源 → 翻译流程 → 工程 4 块推进，12 份调研和 T14 嵌入实测、T15 音标调研后，D01～D19 逐项由用户决定（[decisions.md](decisions.md)）。
> 定为 C# / .NET 10 + WinUI 3 + libmpv，视频用 `gpu-next` composition 交换链放进 `SwapChainPanel`；自有代码 MIT，libmpv 用官方 LGPL 版。
> 产出 [docs/architecture/](../../architecture/architecture.md) 三份架构文档、根目录 `LICENSE` 和 `THIRD-PARTY-NOTICES.md`。写架构时自行补充的规则见下表第 7 行。

## 过程

按 4 块推进：播放内核与界面框架 → 数据来源 → 翻译流程 → 工程。第 1 块先调研，再在 `tmp/spike-player/`（不入库）做用完即弃的可行性验证；其余调研按 [plan/master.md](plan/master.md) 交给执行者，结论写进 [research/](research/)，由主对话汇总后交用户决定。

12 份调研报告已由执行者完成并合入 main（提交 f87861f），主对话逐份重跑格式检查全部通过。待决定事项汇总在 [decisions.md](decisions.md)，按其中顺序逐项和用户讨论。

## 决定

| # | 问题 | 决定 | 理由 / 备注 |
| --- | --- | --- | --- |
| 1 | 技术栈有没有偏好 | 没有偏好，按需求挑最合适的 | 用户选择；Flutter + mpv 只是初始想法 |
| 2 | 是否改造现成开源播放器 | 不整体改造；复用 libmpv 做播放内核，媒体库等参考 Jellyfin、Kodi 的做法自行实现 | mpv.net、MPC-BE 只支持 Windows；Kodi 过大；libmpv 已覆盖解码、HDR、杜比视界、直通、ASS 渲染 |
| 3 | 界面框架 | C# + WinUI 3 + libmpv（方案 A） | Flutter 在 Windows 上把视频画进 8 位纹理，大概率丢 HDR（PLY-02）；Qt 叠加 HDR 有已知问题且 C++ 成本高。核心逻辑写成不依赖界面的 .NET 库，安卓以后复用核心、重写界面 |
| 4 | 视频嵌入方式 | ②：mpv 用 `gpu-next` + `d3d11-output-mode=composition`，交换链放进 WinUI 的 `SwapChainPanel`，XAML 界面照常叠在视频上；峰值亮度由应用读 DXGI 后传给 mpv。手柄 WGI 首选 | 实测见 [T14](research/T14-embedding-test.md)：①render API 只能用旧渲染器，HDR10 高光层次丢失、P5 偏色（结构限制）。②首轮黑屏是 WinUI 的 XAML 子窗口盖住了 mpv 窗口；改用原生子窗口能出画但会盖住全部 XAML 界面，故改用 composition，HDR10、P5、XAML 叠加均正常。直通（PLY-03）无功放，未验证 |
| 5 | 调研后的待决定事项 | D01～D17 已逐项决定，详见 [decisions.md](decisions.md) | 要点：搜索只接 DeepSeek；MIT + LGPL libmpv；改名 CineGloss；TMDB 资料照常给模型；坚持英美音标；译文与释义都合格才显示；ASS 默认学习模式；批次首批 40、后续 150；新增 LIB-05 |
| 6 | 英美音标数据来源（D05 补调研） | 推荐英音 Britfone → ECDICT，美音 CMUdict，见 [T15](research/T15-phonetics.md) | 主对话直接调研并实测覆盖率，覆盖 G06 的验收问题；用户已定：只有一种口音时只显示有的那种并标明；美音按国内词典习惯记音 |
| 7 | 写架构时主对话自行定下的实现取舍 | 内嵌字幕改用自写的 MKV、MP4 读取器，不随包带 FFmpeg 命令行；翻译缓存指纹不含批次大小、思考强度等运行参数；校验不过的条目单独修补，与整批重试合计最多 3 次；截帧用无画面的 libmpv 实例（`vo=image`） | 详见 [architecture/](../../architecture/architecture.md)。FFmpeg 命令行的 LGPL 版会再增加上百 MB，SUB-01 只要求 mkv、mp4；读取器在真实样片上不可靠时再改回 |
