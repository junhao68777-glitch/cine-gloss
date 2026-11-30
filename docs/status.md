# 当前状态

用途：项目此刻的唯一状态来源；其他文档不写“当前进度”。
更新：2026-11-30。

## 阶段

| 阶段 | 状态 |
| --- | --- |
| 需求分析 | 完成：[requirements.md](requirements.md) v1.8 |
| 产品设计（长什么样、怎么用） | 完成：[product-design.md](product-design/product-design.md)、[product-design-settings.md](product-design/product-design-settings.md)、[product-design-player.md](product-design/product-design-player.md)、[product-design-player-translation.md](product-design/product-design-player-translation.md)、[prototypes/](product-design/prototypes/) |
| 技术选型 / 架构设计 | 完成：C# + WinUI 3 + libmpv，视频用 `gpu-next` + composition 模式；架构见 [architecture/](architecture/architecture.md)（总览、播放、输入、媒体库、查词、翻译、发布）；许可证见根目录 `LICENSE`（MIT）和 `THIRD-PARTY-NOTICES.md`；过程见 [记录](tasks/2026-11-27-tech-selection/record.md) |
| 开发 / 运维 | [路线图](roadmap.md)（M0～M7）。M0（骨架与 CI）[完成](tasks/2026-11-27-m0-skeleton-ci/acceptance.md)。M1（播放）[完成](tasks/2026-11-28-m1-playback/acceptance.md)，U06 功放直通缺设备未验证。M2（字幕）[完成](tasks/2026-11-28-m2-subtitles/acceptance.md)。M3（查词）[完成](tasks/2026-11-28-m3-lookup/acceptance.md)，用户检查 U01～U03 通过。M4（翻译）[完成](tasks/2026-11-28-m4-translation/acceptance.md)，用户检查 U01～U03 通过。M5（手柄）[完成](tasks/2026-11-29-m5-gamepad/acceptance.md)，用户检查 U01～U05 通过。M6（媒体库）[完成](tasks/2026-11-29-m6-library/acceptance.md)，用户检查 U01～U05 通过。M7（发布）[完成](tasks/2026-11-29-m7-release/acceptance.md)，[v1.0.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.0.0)。新安装程序（选择安装位置，NFR-08）[完成](tasks/2026-11-29-installer/record.md)，[v1.1.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.1.0)。字幕与查词打磨（控制栏唤出、换行合并、指向范围与不吸附、查词跟手、模糊遮挡译文、句子条）[完成](tasks/2026-11-30-subtitle-lookup-polish/acceptance.md)，用户检查 U01～U05 通过。翻译面板小改（标签页改名为“字幕”“翻译”、后台任务进度条不再跳动、面板里选模型和思考强度）已完成。两项均尚未发布新版本。 |

## 未完成

- 功放直通（PLY-03，M1 验收 U06、M7 U03）缺设备未验证；有功放时补测。
- 播放控制栏淡出后隐藏指针（M1 T04 与 M7 T02 A06 均按预案保留可见，详见 [M7 记录](tasks/2026-11-29-m7-release/record.md)）。
- 全新干净 Windows 系统上的安装体验未验证（CI 仅在 `windows-latest` 上验证了静默安装、启动与卸载）；新安装程序的跨盘移动旧数据只在单元测试里验证过（本机测试都在同一个盘）。
- 翻译失败时翻译按钮的红点只有单元测试覆盖，出现失败批次时顺带确认（[字幕与查词打磨验收](tasks/2026-11-30-subtitle-lookup-polish/acceptance.md) A06）。
- README 截图和演示 GIF 待 UI 完善后补：素材用 CC 授权片源（如 Blender 开放电影），不用本机片源；届时一并上传仓库社交预览图。

## 进行中任务

无。

## 下一步

整体界面按 Infuse 风格重做（先出 HTML 原型给用户选，再写设计文档、分步改代码），同时做翻译过程透明化（批次时间轴、请求构成、原始请求和响应）的原型；安卓（S3）立项前另行规划。
