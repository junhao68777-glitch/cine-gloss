# 当前状态

用途：项目此刻的唯一状态来源；其他文档不写“当前进度”。
更新：2026-11-28。

## 阶段

| 阶段 | 状态 |
| --- | --- |
| 需求分析 | 完成：[requirements.md](requirements.md) v1.4 |
| 产品设计（长什么样、怎么用） | 完成：[product-design.md](product-design/product-design.md)、[product-design-player.md](product-design/product-design-player.md)、[prototypes/](product-design/prototypes/) |
| 技术选型 / 架构设计 | 完成：C# + WinUI 3 + libmpv，视频用 `gpu-next` + composition 模式；架构见 [architecture/](architecture/architecture.md)（总览、播放与查词、翻译）；许可证见根目录 `LICENSE`（MIT）和 `THIRD-PARTY-NOTICES.md`；过程见 [记录](tasks/2026-11-27-tech-selection/record.md) |
| 开发 / 运维 | [路线图](roadmap.md)（M0～M7）。M0（骨架与 CI）[完成](tasks/2026-11-27-m0-skeleton-ci/acceptance.md)。M1（播放）进行中。[实施计划](tasks/2026-11-28-m1-playback/plan/plan.md)已执行，真机验收发现关闭 Windows HDR 后画面过曝（U01、U02）。修复并复测后编写 M2（字幕）计划。 |

## 未完成

- `m1/fix-hdr-sdr-output`：修复 Windows HDR 关闭后重开 HDR10 或杜比视界 P5 片源过曝（U01、U02）。复测 HDR 开启、关闭及切换后重开。见 [修复计划](tasks/2026-11-28-m1-fix-hdr-sdr-output/plan/plan.md) 和 [M1 验收](tasks/2026-11-28-m1-playback/acceptance.md)。
- M1 真机验收待补 U05～U07：同一进程内切换直通后重开视频、功放直通和真实片源的 30 分钟续播。
- 播放控制栏淡出后隐藏指针（T04 按预案保留可见，详见 [M1 记录](tasks/2026-11-28-m1-playback/record.md#t04-指针隐藏偏差)）。
- 用户提供本机真实片源目录（写进 `CLAUDE.local.md`）：M1 末尾的真机检查和 M2 实测大 mkv 字幕提取都需要。
- 发布前：核准 Windows App SDK 再分发条款、准备 libmpv 对应源码；发布脚本把 `THIRD-PARTY-NOTICES.md` 引用的长许可文本放进发布目录的 `licenses/`，并按锁定的依赖版本核对组件清单。
- 发布前对新名称 CineGloss（仓库名 `cine-gloss`）做商标和应用商店检索；GitHub 仓库搜索已无同名。

## 进行中任务

- M1 播放：[计划](tasks/2026-11-28-m1-playback/plan/plan.md)、[验收](tasks/2026-11-28-m1-playback/acceptance.md)、[记录](tasks/2026-11-28-m1-playback/record.md)。
