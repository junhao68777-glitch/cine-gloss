# 当前状态

用途：项目此刻的唯一状态来源；其他文档不写“当前进度”。
更新：2026-12-25（安卓 1.0.0 已发布）。

## 阶段

| 阶段 | 状态 |
| --- | --- |
| 需求分析 | 完成：[requirements.md](requirements/requirements.md) v2.6 |
| 产品设计（长什么样、怎么用） | 完成：[product-design.md](product-design/product-design.md)、[product-design-visual.md](product-design/product-design-visual.md)、[product-design-settings.md](product-design/product-design-settings.md)、[product-design-player.md](product-design/product-design-player.md)、[product-design-player-translation.md](product-design/product-design-player-translation.md)、[product-design-player-translation-trace.md](product-design/product-design-player-translation-trace.md)、[product-design-keys.md](product-design/product-design-keys.md)、[product-design-sources.md](product-design/product-design-sources.md)、[product-design-android.md](product-design/product-design-android.md)、[product-design-android-player.md](product-design/product-design-android-player.md)、[prototypes/](product-design/prototypes/)。整体换肤（参考 Infuse）、翻译请求记录和自定义键位已定稿，外观原型为 [restyle.html](product-design/prototypes/restyle.html) |
| 技术选型 / 架构设计 | 完成：C# + WinUI 3 + libmpv，视频用 `gpu-next` + composition 模式；架构见 [architecture/](architecture/architecture.md)（总览、播放、输入、媒体库、查词、翻译、发布、安卓）；许可证见根目录 `LICENSE`（MIT）和 `THIRD-PARTY-NOTICES.md`；过程见 [记录](tasks/2026-11-27-tech-selection/record.md) |
| 开发 / 运维 | [路线图](roadmap/roadmap.md)（M0～M7，见 [roadmap-windows.md](roadmap/roadmap-windows.md)）。M0（骨架与 CI）[完成](tasks/2026-11-27-m0-skeleton-ci/acceptance.md)。M1（播放）[完成](tasks/2026-11-28-m1-playback/acceptance.md)，U06 功放直通缺设备未验证。M2（字幕）[完成](tasks/2026-11-28-m2-subtitles/acceptance.md)。M3（查词）[完成](tasks/2026-11-28-m3-lookup/acceptance.md)，用户检查 U01～U03 通过。M4（翻译）[完成](tasks/2026-11-28-m4-translation/acceptance.md)，用户检查 U01～U03 通过。M5（手柄）[完成](tasks/2026-11-29-m5-gamepad/acceptance.md)，用户检查 U01～U05 通过。M6（媒体库）[完成](tasks/2026-11-29-m6-library/acceptance.md)，用户检查 U01～U05 通过。M7（发布）[完成](tasks/2026-11-29-m7-release/acceptance.md)，[v1.0.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.0.0)。新安装程序（选择安装位置，NFR-08）[完成](tasks/2026-11-29-installer/record.md)，[v1.1.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.1.0)。字幕与查词打磨（控制栏唤出、换行合并、指向范围与不吸附、查词跟手、模糊遮挡译文、句子条）[完成](tasks/2026-11-30-subtitle-lookup-polish/acceptance.md)，用户检查 U01～U05 通过；翻译面板小改（标签页改名为“字幕”“翻译”、后台任务进度条不再跳动、面板里选模型和思考强度）与整体换肤（配色和 Inter、思源黑体随包，播放页和右侧面板、“翻译”页，浏览页，设置页和图标动效，补全 TMDB 资料）均已完成并合并，[v1.2.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.2.0)。翻译请求记录与“请求与回复”页（TRN-22）[完成](tasks/2026-12-01-translation-trace/acceptance.md)并合并，同步包含多说话人换行校验优化、暂停不唤出控制栏与手柄键位调整，[v1.3.0 已发布](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/v1.3.0)。 |
| 安卓版（S3） | A0 的应用骨架、技术试验和双设备检查已完成，HDR 主观差异未能判定。播放采用 Media3 加 LGPL FFmpeg 音频扩展。见 [A0 记录](tasks/2026-12-16-a0-foundation/record.md)与[安卓架构](architecture/architecture-android.md)（字幕专题见 [architecture-android-subtitles.md](architecture/architecture-android-subtitles.md)）。A1（连接服务器、媒体库浏览与播放）全部完成并合并（PR #84、#85）。A2a（看字幕）已合并（[PR #87](https://github.com/junhao68777-glitch/cine-gloss/pull/87)），见 [A2a 验收](tasks/2026-12-23-a2a-subtitles/acceptance.md)。A2b（查词）已完成并合并（[PR #88](https://github.com/junhao68777-glitch/cine-gloss/pull/88)），见 [A2b 验收](tasks/2026-12-23-a2b-lookup/acceptance.md)。A3a（翻译与断网等待）已完成并合并（[PR #89](https://github.com/junhao68777-glitch/cine-gloss/pull/89)），见 [A3a 验收](tasks/2026-12-24-a3a-translation/acceptance.md)。A3b（批次展开与重试、“请求与回复”、双语导出、进度/结果通知与 `dataSync` 时限、深链打开、浏览页翻译状态与任务浮层，含句间空白时段点开译文闪回修复）已完成并合并（[PR #90](https://github.com/junhao68777-glitch/cine-gloss/pull/90)），见 [A3b 验收](tasks/2026-12-24-a3b-translation-background/acceptance.md)与 [界面对照](tasks/2026-12-24-a3b-translation-background/ui-parity.md)。A4a（本机文件、文件夹、单独打开、打开方式、重新授权，及重新翻译继续与完成通知文案两项修复）已完成实现、真机检查和用户必查项（[PR #91](https://github.com/junhao68777-glitch/cine-gloss/pull/91)），见 [A4a 验收](tasks/2026-12-24-a4-local-files/a4a-acceptance.md)与 [A4a 界面对照](tasks/2026-12-24-a4-local-files/a4a-ui-parity.md)。A4b（截帧、规格标签、TMDB 资料设置、重新匹配、作品合并，及状态栏遮罩修复）已通过用户必查项并合并（[PR #92](https://github.com/junhao68777-glitch/cine-gloss/pull/92)），部分真机项未验证，见 [A4b 验收](tasks/2026-12-24-a4-local-files/a4b-acceptance.md)与 [A4b 界面对照](tasks/2026-12-24-a4-local-files/a4b-ui-parity.md)。A5（搜索、删除观看记录、详情页补全、保持位置、缓存管理、减少动画）已通过用户必查项并合并（[PR #94](https://github.com/junhao68777-glitch/cine-gloss/pull/94)），Emby 删除记录后手机同步不再出现（A6 补测），另一台是否保留进度未验证，见 [A5 验收](tasks/2026-12-25-a5-browse-settings/acceptance.md)与 [A5 界面对照](tasks/2026-12-25-a5-browse-settings/ui-parity.md)。A6（发布流程、开源许可页、应用内更新检查）已实现，两台设备、用户检查和实测发布升级通过，[安卓版 1.0.0](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/android-v1.0.0) 已发布；平板 4K AV1 软解丢帧，见 [A6 验收](tasks/2026-12-25-a6-release/acceptance.md)。 |

## 未完成

- 功放直通（PLY-03，M1 验收 U06、M7 U03）缺设备未验证；有功放时补测。
- 播放控制栏淡出后隐藏指针（M1 T04 与 M7 T02 A06 均按预案保留可见，详见 [M7 记录](tasks/2026-11-29-m7-release/record.md)）。
- 全新干净 Windows 系统上的安装体验未验证（CI 仅在 `windows-latest` 上验证了静默安装、启动与卸载）；新安装程序的跨盘移动旧数据只在单元测试里验证过（本机测试都在同一个盘）。
- 换肤后的界面未用手柄实测（模拟手柄的按键在本机没有送达应用），只测了鼠标和键盘。
- 详情页“文件”三格只显示媒体库已有的数据（分辨率和 HDR、音频格式和声道、英文字幕条数）；编码、帧率、能否直通、音轨语言、字幕轨总数要在扫描时新增字段。
- 浏览页滚动后，正好停在静止鼠标下的卡片可能保持放大，直到鼠标再移动；只在脚本控制鼠标时见过，真实鼠标未确认。
- 断网后查看请求记录、手柄关闭详情页和界面观感只由用户检查（[TRN-22 验收](tasks/2026-12-01-translation-trace/acceptance.md)）。
- 仓库社交预览图（`docs/images/social-preview.jpg`）要在 GitHub 仓库的 Settings → General → Social preview 手动上传。
- 体验改进的横排卡片滚轮和触摸板横扫、下拉框动画、手柄操作、字幕轨圆点和任务行列宽、安装版真实自动下载留待用户检查。见[体验改进验收](tasks/2026-12-05-polish/acceptance.md)。
- 参考译文的手柄操作、外挂字幕时间对不上时的界面、原型观感和译文自然度留待用户检查。见[参考译文验收](tasks/2026-12-05-reference/acceptance.md#用户检查)。
- 中文字幕轨的手柄选择、中文字幕字号行距和位置的观感、其他中文命名剧集的识别留待用户检查。见[中文影视验收](tasks/2026-12-13-chinese-media/acceptance.md#用户检查)。
- 媒体服务器的异机发现和进度同步、手柄操作、离线提示观感、大库同步耗时和 HDR 输出留待用户检查。见 [SRC-01 验收](tasks/2026-12-13-media-server/acceptance.md#用户检查)。
- Windows 打开文件时用 libmpv 的默认音轨（标了“默认”的那条）。《疯狂的麦克斯：狂暴之路》REMUX 标为默认的是俄语配音，英语 TrueHD 原声没有标默认，所以会选中配音。安卓 A1b 按“先选英语音轨”实现共享规则后，再决定 Windows 是否改用同一规则。
- 查“number”时先显示“numb（词形还原）”，本身的释义排在后面，两端相同；修改要重新生成词典。
- 安卓本机文件在存储卡和 U 盘上的场景缺设备未验证。
- 安卓 A6 未验证：Emby 删除记录后另一台是否保留进度；HEVC 1080p 播放没有单独的记录；详情页“需要重新选择文件”只有单元测试。
- 安卓已知问题：浏览页和详情页内容滚到顶部导航下面时文字叠在一起；按需显示时译文出现后“译”按钮消失。见 [A6 验收](tasks/2026-12-25-a6-release/acceptance.md#5-发现没改的问题)。
- 安卓：平板 default 包压测的无调用栈 SIGSEGV 待查。DTS-HD MA 原始 `.m2ts` 样片报 `ERROR_CODE_PARSING_CONTAINER_UNSUPPORTED`。《疯狂的麦克斯：狂暴之路》REMUX 已验证自动选中 TrueHD 7.1（8 声道）且平板 2 分钟播放 `rebuffers=0 dropped=0 underruns=0`（`range=pq`），K70 音画同步与听感待用户合并后检查。ASS 原样模式下未嵌入的 `Arial` 回退字体空格偏窄。A2b 合并后检查（K70 锁屏解锁保留卡片且不播放、《疯狂的麦克斯》听感与面板缩放观感）待用户完成，见 [A2b 验收](tasks/2026-12-23-a2b-lookup/acceptance.md)。

## 进行中任务

- 安卓 A4 合并后检查（日常使用几天，观察有无认错、扫描漏掉或重复的影片），待用户完成，见 [A4b 验收](tasks/2026-12-24-a4-local-files/a4b-acceptance.md#3-用户检查t05-步骤-8由用户授权代查并确认通过)。
- 安卓 A5 合并后检查（日常使用几天，观察删掉的服务器影片有没有又出现），待用户完成，见 [A5 验收](tasks/2026-12-25-a5-browse-settings/acceptance.md#8-用户检查)。
- 安卓 A3b 合并后检查（日常后台耗电统计、“请求与回复”可读性观感）待用户完成，见 [A3b 验收](tasks/2026-12-24-a3b-translation-background/acceptance.md)。
- 体验改进（TRN-23、全屏返回、NFR-09、扫描标记、下拉框和横排翻页）全量测试和 S06E03 双轨实片验收通过。[PR #72](https://github.com/junhao68777-glitch/cine-gloss/pull/72) 的 Windows CI 已通过，等用户检查。见[计划](tasks/2026-12-05-polish/plan/plan.md)和[验收](tasks/2026-12-05-polish/acceptance.md)。
- 参考译文（TRN-24）本地自动测试和 S06E03 SDH 实片验收通过，整轨 613 / 613。重开和切换参考复用缓存，等用户检查。见[计划](tasks/2026-12-05-reference/plan/plan.md)和[验收](tasks/2026-12-05-reference/acceptance.md)。
- 媒体服务器（SRC-01）通过 Jellyfin 12.4.0 和 Emby 4.10.3.0 本机验收，等用户检查。见[计划](tasks/2026-12-13-media-server/plan/plan.md)和[验收](tasks/2026-12-13-media-server/acceptance.md)。
- 中文影视识别与中文字幕轨（LIB-01、SUB-01、PLY-05）通过全量测试、《今天是太阳雨》S01E01 和《权力的游戏》S06E03 实片验收，等用户检查。见[计划](tasks/2026-12-13-chinese-media/plan/plan.md)和[验收](tasks/2026-12-13-chinese-media/acceptance.md)。
- 显示设备类型（PLY-12：电视、投影按 BT.1886 原样输出，可选 BT.2020）通过定向测试和 Vidda M2 Pro 实机日志验收，等用户检查阶梯观感和 BT.2020 色彩。见[计划](tasks/2026-12-20-display-target/plan.md)和[验收](tasks/2026-12-20-display-target/acceptance.md)。

## 下一步

用户检查媒体服务器的异机、手柄和 HDR 场景。自定义键位（INP-05）作为单独任务，开始前先在 `architecture/` 补实现方案（键位的保存与生效）；键位组的改键随 INP-05 加。安装程序换肤另行安排。
