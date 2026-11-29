# 当前状态

用途：项目此刻的唯一状态来源；其他文档不写“当前进度”。
更新：2026-11-29。

## 阶段

| 阶段 | 状态 |
| --- | --- |
| 需求分析 | 完成：[requirements.md](requirements.md) v1.6 |
| 产品设计（长什么样、怎么用） | 完成：[product-design.md](product-design/product-design.md)、[product-design-player.md](product-design/product-design-player.md)、[prototypes/](product-design/prototypes/) |
| 技术选型 / 架构设计 | 完成：C# + WinUI 3 + libmpv，视频用 `gpu-next` + composition 模式；架构见 [architecture/](architecture/architecture.md)（总览、播放、媒体库、查词、翻译、发布）；许可证见根目录 `LICENSE`（MIT）和 `THIRD-PARTY-NOTICES.md`；过程见 [记录](tasks/2026-11-27-tech-selection/record.md) |
| 开发 / 运维 | [路线图](roadmap.md)（M0～M7）。M0（骨架与 CI）[完成](tasks/2026-11-27-m0-skeleton-ci/acceptance.md)。M1（播放）[完成](tasks/2026-11-28-m1-playback/acceptance.md)，U06 功放直通缺设备未验证。M2（字幕）[完成](tasks/2026-11-28-m2-subtitles/acceptance.md)。M3（查词）[完成](tasks/2026-11-28-m3-lookup/acceptance.md)，用户检查 U01～U03 通过。M4（翻译）[完成](tasks/2026-11-28-m4-translation/acceptance.md)，用户检查 U01～U03 通过。M5（手柄）[完成](tasks/2026-11-29-m5-gamepad/acceptance.md)，用户检查 U01～U05 通过。M6（媒体库）[完成](tasks/2026-11-29-m6-library/acceptance.md)，用户检查 U01～U05 通过。M7（发布）进行中。 |

## 未完成

- 功放直通（PLY-03，M1 验收 U06）缺设备未验证；有功放时补测，否则写进发布说明。
- 播放控制栏淡出后隐藏指针（T04 按预案保留可见，详见 [M1 记录](tasks/2026-11-28-m1-playback/record.md#t04-指针隐藏偏差)）。
- 发布前：核准 Windows App SDK 再分发条款；libmpv 对应源码：官方构建现场拉取依赖、上游不单独提供源码，按 [architecture-release.md](architecture/architecture-release.md) 第 5 节归档（mpv 的 CI 日志约 2027-02 初过期，M7 第一个任务先做）；发布脚本放入 `licenses/` 并核对组件清单。
- 发布前对新名称 CineGloss（仓库名 `cine-gloss`）做商标和应用商店检索；GitHub 仓库搜索已无同名。

## 进行中任务

- [M7 发布](tasks/2026-11-29-m7-release/plan/plan.md)

## 下一步

按 M7 计划执行。
