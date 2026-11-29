# CineGloss

本地视频播放器：带海报墙媒体库；对每个视频手动开始翻译后，用 AI 把英文字幕翻译成中文并缓存，可按句查看译文或双语显示，指向单词即可查释义、音标和考研/六级标记；不降低画质，电脑接 HDMI 时支持多声道音频直通，可全程用手柄操作。首版只做 Windows，之后扩展到安卓平板和手机。以开源形式发布到 GitHub。技术栈：C# / .NET 10 + WinUI 3 + libmpv（见 [docs/architecture/architecture.md](docs/architecture/architecture.md)）。项目同时用于练习完整的开发流程。

## 阅读顺序

1. 本文件。
2. [docs/status.md](docs/status.md)：当前阶段、待确认事项、未完成事项。
3. 按问题打开一份文档。先读开头两行（用途、更新日期），再读相关章节；不必通读。

| 问题 | 文档 |
| --- | --- |
| 应该做成什么样、不做什么 | [docs/requirements.md](docs/requirements.md) |
| 长什么样、怎么用：整体结构、视觉规范、浏览页、设置 | [docs/product-design/product-design.md](docs/product-design/product-design.md) |
| 长什么样、怎么用：播放页、字幕、查词、翻译过程、按键表 | [docs/product-design/product-design-player.md](docs/product-design/product-design-player.md) |
| 界面原型（浏览器打开，示意数据） | [docs/product-design/prototypes/](docs/product-design/prototypes/) |
| 技术选型、代码怎么组织、存储、测试 | [docs/architecture/architecture.md](docs/architecture/architecture.md) |
| 播放、HDR、音频、字幕提取与显示、输入的实现 | [docs/architecture/architecture-player.md](docs/architecture/architecture-player.md) |
| 媒体库：扫描、识别、截帧、TMDB 资料、作品分组 | [docs/architecture/architecture-library.md](docs/architecture/architecture-library.md) |
| 查词：分词、词形还原、短语、考试词、词典数据 `dict.db` 的生成与读取 | [docs/architecture/architecture-lexicon.md](docs/architecture/architecture-lexicon.md) |
| 翻译流程：批次、校验、重试、缓存、队列、剧集背景 | [docs/architecture/architecture-translation.md](docs/architecture/architecture-translation.md) |
| 构建与发布：CI、锁定依赖、打包、`v*` tag 发布、随包许可文件、libmpv 对应源码、自动更新、第三方组件 | [docs/architecture/architecture-release.md](docs/architecture/architecture-release.md) |
| 开发分几个里程碑、每个任务做什么和怎么验收、分支和 PR 流程 | [docs/roadmap.md](docs/roadmap.md) |

`docs/tasks/<日期>-<名称>/`（计划、验收、记录）默认不读，只在被引用或需要追溯时打开。历史记录不代表当前状态。

## 目录

| 目录 | 内容 |
| --- | --- |
| `source/` | App 全部源码及其测试，项目划分见 [architecture.md](docs/architecture/architecture.md) 第 2 节 |
| `scripts/` | 可重复使用的开发脚本，例如生成测试素材、打包 |
| `docs/` | 需求、设计、架构、路线图、状态和任务记录 |
| `tmp/` | 测试和临时文件，不入库 |

开发开始前没有可运行的代码；本机运行方式届时补充到本节之前。

## 项目规则

- 默认由当前会话完成开发、研究、审查和验证。只有用户明确授权本任务使用子 Agent 或多 Agent，才能在授权范围内委派；技能、文档、Hook、工具可用都不等于授权，也不得借新会话、后台代理或模型 API 绕过。
- Superpowers 只在用户明确要求使用该体系、其中某项技能或对应工作流时启用。
- 以用户最近的明确决定为准。协作使用中文，结合实际代码讲解关键数据流、取舍和验证证据，不逐行讲解语法。
- 文档使用中文；代码标识符和提交信息使用英文。
- 区分源码实现、替身结果、历史验证和当前真实结果。结果未知就如实说明。
- 测试只运行受改动影响的构建、定向测试和一条相关主流程；只改文档时只检查改动内容和链接。不删除已有测试，不把未测记为通过。
- 测试和临时文件一律放在项目 `tmp/`；能重复使用的脚本放进 `scripts/`。
- 软件、SDK、工具、缓存和测试数据等默认不安装或存放到 C 盘；确需安装或放到 C 盘时，先向用户确认。
- 保留用户已有的修改。
- 完成改动时，报告实际验证了什么、哪些未验证、还剩什么问题。
- 代码高内聚,低耦合

## 文档维护

- 状态只写在 `docs/status.md`：进入新阶段、完成里程碑或发现新的阻塞时更新它，其他文档不写“当前进度”。
- 现状文档（`status`、`requirements`、`product-design`、`architecture`、`roadmap`）直接改写成最新事实，不追加“某日补充”这类章节；单份不超过 20KB，超过时按主题拆分。每份开头保留用途和更新日期两行。
- 开发里程碑怎么拆写在 `roadmap.md`，不在其中打勾或写完成情况；每个里程碑的详细计划（用 portable-solution-planning 写）、验收、记录放在 `docs/tasks/<开始日期>-m<N>-<名称>/`，结构见 roadmap 第 2.4 节。
- 新任务的计划、验收、记录放在 `docs/tasks/<日期>-<名称>/`；验收和记录单份同样不超过 20KB，计划按执行边界组织，不受此限。任务完成后在主文件开头写 3–5 行摘要，之后不再修改。不要链接到 `tmp/`，因为它不入库。
- 需求变化时直接改写 `requirements.md` 对应条目；界面与交互写进 `docs/product-design/`（文件名以 `product-design` 开头，原型放 `prototypes/`）；技术选型、算法与实现细节写进 `docs/architecture/`（文件名以 `architecture` 开头），不写进 `requirements.md`。
- `requirements.md` 的“不做”只记录用户决定不做的功能及原因，不记录实现取舍，也不重复正文。
- 已定稿但未实现的规则，在所在小节开头标注“目标规则，尚未实现”；实现后删除该标注。待办写进 `status.md` 的“未完成”。“进行中任务”只列有 `docs/tasks/` 目录的任务。
