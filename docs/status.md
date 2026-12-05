# 当前状态

用途：项目此刻的唯一状态来源；其他文档不写“当前进度”。
更新：2026-12-05。

## 阶段

| 阶段 | 状态 |
| --- | --- |
| 需求分析 | 完成：[requirements.md](requirements.md) v2.1 |
| 产品设计（长什么样、怎么用） | 完成：[product-design.md](product-design/product-design.md)、[product-design-visual.md](product-design/product-design-visual.md)、[product-design-settings.md](product-design/product-design-settings.md)、[product-design-player.md](product-design/product-design-player.md)、[product-design-player-translation.md](product-design/product-design-player-translation.md)、[product-design-player-translation-trace.md](product-design/product-design-player-translation-trace.md)、[product-design-keys.md](product-design/product-design-keys.md)、[prototypes/](product-design/prototypes/)。整体换肤（参考 Infuse）、翻译请求记录和自定义键位已定稿，外观原型为 [restyle.html](product-design/prototypes/restyle.html) |
| 技术选型 / 架构设计 | 完成：C# + WinUI 3 + libmpv，视频用 `gpu-next` + composition 模式；架构见 [architecture/](architecture/architecture.md)（总览、播放、输入、媒体库、查词、翻译、发布）；许可证见根目录 `LICENSE`（MIT）和 `THIRD-PARTY-NOTICES.md`；过程见 [记录](tasks/2026-11-27-tech-selection/record.md) |
| 开发 / 运维 | [路线图](roadmap.md)（M0～M7）。M0（骨架与 CI）[完成](tasks/2026-11-27-m0-skeleton-ci/acceptance.md)。M1（播放）[完成](tasks/2026-11-28-m1-playback/acceptance.md)，U06 功放直通缺设备未验证。M2（字幕）[完成](tasks/2026-11-28-m2-subtitles/acceptance.md)。M3（查词）[完成](tasks/2026-11-28-m3-lookup/acceptance.md)，用户检查 U01～U03 通过。M4（翻译）[完成](tasks/2026-11-28-m4-translation/acceptance.md)，用户检查 U01～U03 通过。M5（手柄）[完成](tasks/2026-11-29-m5-gamepad/acceptance.md)，用户检查 U01～U05 通过。M6（媒体库）[完成](tasks/2026-11-29-m6-library/acceptance.md)，用户检查 U01～U05 通过。M7（发布）[完成](tasks/2026-11-29-m7-release/acceptance.md)，[v1.0.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.0.0)。新安装程序（选择安装位置，NFR-08）[完成](tasks/2026-11-29-installer/record.md)，[v1.1.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.1.0)。字幕与查词打磨（控制栏唤出、换行合并、指向范围与不吸附、查词跟手、模糊遮挡译文、句子条）[完成](tasks/2026-11-30-subtitle-lookup-polish/acceptance.md)，用户检查 U01～U05 通过；翻译面板小改（标签页改名为“字幕”“翻译”、后台任务进度条不再跳动、面板里选模型和思考强度）与整体换肤（配色和 Inter、思源黑体随包，播放页和右侧面板、“翻译”页，浏览页，设置页和图标动效，补全 TMDB 资料）均已完成并合并，[v1.2.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.2.0)。翻译请求记录与“请求与回复”页（TRN-22）[完成](tasks/2026-12-01-translation-trace/acceptance.md)并合并，同步包含多说话人换行校验优化、暂停不唤出控制栏与手柄键位调整，[v1.3.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.3.0)。 |

## 未完成

- 功放直通（PLY-03，M1 验收 U06、M7 U03）缺设备未验证；有功放时补测。
- 播放控制栏淡出后隐藏指针（M1 T04 与 M7 T02 A06 均按预案保留可见，详见 [M7 记录](tasks/2026-11-29-m7-release/record.md)）。
- 全新干净 Windows 系统上的安装体验未验证（CI 仅在 `windows-latest` 上验证了静默安装、启动与卸载）；新安装程序的跨盘移动旧数据只在单元测试里验证过（本机测试都在同一个盘）。
- 换肤后的界面未用手柄实测（模拟手柄的按键在本机没有送达应用），只测了鼠标和键盘。
- 详情页“文件”三格只显示媒体库已有的数据（分辨率和 HDR、音频格式和声道、英文字幕条数）；编码、帧率、能否直通、音轨语言、字幕轨总数要在扫描时新增字段。
- 浏览页滚动后，正好停在静止鼠标下的卡片可能保持放大，直到鼠标再移动；只在脚本控制鼠标时见过，真实鼠标未确认。
- 断网后查看请求记录、手柄关闭详情页和界面观感只由用户检查（[TRN-22 验收](tasks/2026-12-01-translation-trace/acceptance.md)）。
- 仓库社交预览图（`docs/images/social-preview.jpg`）要在 GitHub 仓库的 Settings → General → Social preview 手动上传。
- 体验改进的横排卡片滚轮手感和触摸板横扫、下拉框动画、手柄操作下拉框和退出全屏、字幕轨状态圆点及安装版真实自动下载留待用户检查。见[体验改进验收](tasks/2026-12-05-polish/acceptance.md)。

## 进行中任务

- 体验改进（TRN-23、全屏返回、NFR-09、扫描标记、下拉框和横排翻页）代码已在 `feat/polish` 提交，全量测试通过。S06E03 实片确认了切轨读取缓存、独立删除和翻译失败红点。首次切轨时普通英语轨已翻完，SDH 轨第 2 批校验失败。真实排队和第 2 批成功后手动停止待补验，PR 待开。见[计划](tasks/2026-12-05-polish/plan/plan.md)和[验收](tasks/2026-12-05-polish/acceptance.md)。

## 下一步

参考译文（TRN-24，用视频自带的中文字幕作翻译参考）的需求、产品设计（原型 [reference.html](product-design/prototypes/reference.html)）和实现方案（[architecture-translation-reference.md](architecture/architecture-translation-reference.md)）已定稿，为目标规则；它依赖体验改进里的按字幕轨分别翻译（TRN-23），排在体验改进之后。写计划前的[小试验](tasks/2026-12-05-reference-spike/record.md)已完成，结论已写回实现方案（时间对不上的门槛改为 0.8，`source` 放在 `id` 后面）；体验改进完成后写实施计划。自定义键位（INP-05）作为单独任务，开始前先在 `architecture/` 补实现方案（键位的保存与生效）；键位组的改键随 INP-05 加。安装程序换肤另行安排。安卓（S3）立项前另行规划。
