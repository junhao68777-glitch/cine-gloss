# 当前状态

用途：项目此刻的唯一状态来源；其他文档不写“当前进度”。
更新：2026-11-29。

## 阶段

| 阶段 | 状态 |
| --- | --- |
| 需求分析 | 完成：[requirements.md](requirements.md) v1.6 |
| 产品设计（长什么样、怎么用） | 完成：[product-design.md](product-design/product-design.md)、[product-design-player.md](product-design/product-design-player.md)、[prototypes/](product-design/prototypes/) |
| 技术选型 / 架构设计 | 完成：C# + WinUI 3 + libmpv，视频用 `gpu-next` + composition 模式；架构见 [architecture/](architecture/architecture.md)（总览、播放、查词、翻译）；许可证见根目录 `LICENSE`（MIT）和 `THIRD-PARTY-NOTICES.md`；过程见 [记录](tasks/2026-11-27-tech-selection/record.md) |
| 开发 / 运维 | [路线图](roadmap.md)（M0～M7）。M0（骨架与 CI）[完成](tasks/2026-11-27-m0-skeleton-ci/acceptance.md)。M1（播放）[完成](tasks/2026-11-28-m1-playback/acceptance.md)，U06 功放直通缺设备未验证。M2（字幕）[完成](tasks/2026-11-28-m2-subtitles/acceptance.md)。M3（查词）[完成](tasks/2026-11-28-m3-lookup/acceptance.md)，用户检查 U01～U03 通过。M4（翻译）[完成](tasks/2026-11-28-m4-translation/acceptance.md)，用户检查 U01～U03 通过。M5（手柄）[完成](tasks/2026-11-29-m5-gamepad/acceptance.md)，用户检查 U01～U05 通过。M6（媒体库）进行中，[计划](tasks/2026-11-29-m6-library/plan/plan.md)。 |

## 未完成

- 功放直通（PLY-03，M1 验收 U06）缺设备未验证；有功放时补测，否则写进发布说明。
- 播放控制栏淡出后隐藏指针（T04 按预案保留可见，详见 [M1 记录](tasks/2026-11-28-m1-playback/record.md#t04-指针隐藏偏差)）。
- 发布前：核准 Windows App SDK 再分发条款、准备 libmpv 对应源码；发布脚本把 `THIRD-PARTY-NOTICES.md` 引用的长许可文本放进发布目录的 `licenses/`，并按锁定的依赖版本核对组件清单。
- 发布前对新名称 CineGloss（仓库名 `cine-gloss`）做商标和应用商店检索；GitHub 仓库搜索已无同名。

## 进行中任务

- [M6 媒体库](tasks/2026-11-29-m6-library/plan/plan.md)：计划已写好，待执行。

## 下一步

按 [M6 计划](tasks/2026-11-29-m6-library/plan/plan.md)执行，从 T01 开始。
