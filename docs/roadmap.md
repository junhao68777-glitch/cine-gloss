# 开发路线图

用途：开发阶段怎么拆：里程碑、每个里程碑的任务、验收标准、先后依赖，以及每个任务的开发流程；不写需求理由（见 [requirements.md](requirements.md)）、界面（见 [product-design/](product-design/product-design.md)）和技术方案（见 [architecture/](architecture/architecture.md)），不记录进度（见 [status.md](status.md)）。
更新：2026-11-30，v1.13（INP-05、TRN-22 移出“不做”；v1.12 2.1、2.3 改为一份计划一个 PR、截图检查统一做一轮、只为规则逻辑写测试；v1.11 M5 输入规则的链接改指 architecture-input.md；v1.10 写 M7 计划时把 M7 改为 6 个任务；v1.9 为把 M6 拆成 6 个任务；更早的版本见 git 历史）。

## 1. 里程碑

按可用功能纵向切片：每个里程碑做完，软件都比上一个多一项能用、能演示的功能。风险最大的事放在里程碑开头：打包试跑在 M0，大文件字幕提取实测在 M2 开头。里程碑按编号顺序进行，后一个依赖前一个。

| 里程碑 | 目标 | 做完后能做什么 |
| --- | --- | --- |
| M0 骨架与 CI | 仓库、解决方案、CI、锁定的外部输入、测试样片、打包试跑 | CI 绿灯，能打出空壳安装包 |
| M1 播放 | libmpv 嵌入、HDR、控制栏、键盘、音频与直通、观看历史与断点续播 | 当普通播放器用 |
| M2 字幕 | 字幕提取、自动选轨、学习 / 原样模式、显示模式、逐句跳转、字幕列表 | 看英文字幕、逐句跳转 |
| M3 查词 | dict.db、分词与词形还原、短语、释义卡片、考试词标记 | 指向单词查释义 |
| M4 翻译 | 模型配置、批次、校验、重试、缓存、队列、剧集背景、翻译过程面板、双语显示、导出 | 代替旧的网页工作流（P1） |
| M5 手柄 | WGI、虚拟光标、焦点导航 | 只用手柄全程操作 |
| M6 媒体库 | 扫描、识别、TMDB、截帧、浏览页 | 海报墙 |
| M7 发布 | 余下设置、自动更新、发布流程、整体验收 | 发布 v1.0 |

查词排在翻译前面：翻译校验本句释义时要用 dict.db 的基础词表（[architecture-translation.md](architecture/architecture-translation.md) 第 6.2 节）。

## 2. 开发流程

### 2.1 任务、分支与 PR

- 一个改代码的任务是能单独验收的最小交付，在分支上单独提交一次。一份计划（或一组相关任务）对应一个分支和一个 PR：全部任务做完、统一检查后再开 PR，不按任务分别开 PR、等 CI。分支从最新的 `main` 拉出，命名 `m<N>/<简短英文名>`，例如 `m2/mkv-reader`。
- 提交信息用英文，带类型前缀：`feat:`、`fix:`、`test:`、`docs:`、`ci:`、`chore:`。
- PR 描述写：做了什么、对应的需求 ID、实际验证了什么、哪些未验证。开 PR 前开发者先自审 diff。
- 验收满足、CI 绿灯后，开发者自行合并（保留各任务的提交，用 merge 或 rebase，不 squash 成一个）；用户可以随时在 GitHub 上审阅，发现问题另开任务修复。
- 只改文档的提交（计划、验收登记、记录、status、里程碑收尾）不开分支和 PR，开发者自审 diff 后直接提交并推送到 `main`；CI 对这类提交本来就跳过。计划状态补 SHA、勾选复选框这类登记，并进下一个提交，不单独提交。
- 文档随代码在同一个 PR 里改：实现了哪一节，就删掉那一节开头的“目标规则，尚未实现”；方案需要调整时，直接改写 architecture 对应小节。

### 2.2 CI

GitHub Actions，`windows-latest`：

- 推送到 `main` 和每个 PR 的提交：构建全部项目，运行全部测试；只改文档的提交跳过；同一分支有新提交时取消旧的运行。没开 PR 的分支推送不触发。
- 手动触发的打包试跑（M0）；`v*` tag 触发发布流程（M7，见 [architecture-release.md](architecture/architecture-release.md)）。

### 2.3 测试与真机检查

- Core、Infrastructure、Presentation、DictBuilder 中有规则或边界的逻辑在同一个任务里写测试，一条规则测一两个关键情况；接线、设置读写往返、单纯转发的属性和界面代码不写单元测试。测试不调用真实 API（NFR-04）。
- 每个任务本地只跑编译和受影响的测试；启动应用、截图检查和一条相关主流程在一份计划的全部任务做完后统一做一轮；CI 跑全部测试。
- 测试项目随它的第一批测试一起建立，不建空测试项目：测试平台（Microsoft Testing Platform）遇到零个测试时返回失败。
- 真机检查分两类：需要用户的眼睛或设备的（HDR 画面、手柄手感、功放直通），由开发者写清单、用户执行；其余由开发者启动应用并截图检查。

### 2.4 里程碑文档

每个里程碑开始时建 `docs/tasks/<开始日期>-m<N>-<名称>/`：

```text
plan/          用 portable-solution-planning 写的详细计划（串行执行为单个 plan.md，参考资料过长时另放 appendix-<主题>.md；只有标注并行执行时才拆成 master.md + G01-….md）
acceptance.md  自动测试与真机检查结果，每项标“通过 / 失败 / 未验证”和日期
record.md      过程中的决定和问题；里程碑完成后在开头写 3～5 行摘要，之后不再修改
```

里程碑开始和完成时更新 [status.md](status.md) 的“阶段”和“进行中任务”。

### 2.5 完成标准

- **任务**：验收标准满足；测试已加；CI 绿灯；文档已同步；PR 写明未验证项。
- **里程碑**：所有任务已合并；`acceptance.md` 走完一遍；`status.md` 已更新。

### 2.6 需要用户确认的操作

建 GitHub 仓库（私有）、用 winget 安装开发工具、改用 FFmpeg 命令行提取字幕、推测试 tag、仓库改为公开、发布 v1.0.0。写进里程碑计划“执行授权”节的，用户说“按计划执行”即视为确认；没写进计划的，执行前逐项询问。

## 3. 任务

“验收”是该任务合并前必须满足的条件。需求 ID 见 [requirements.md](requirements.md)，UX 编号见 [product-design/](product-design/product-design.md)。设置页每个里程碑只加自己那一组。

### M0 骨架与 CI

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m0/solution-skeleton | 建私有仓库 `cine-gloss`；按 [architecture.md](architecture/architecture.md) 第 2 节建 `CineGloss.slnx`、5 个项目和 `CineGloss.Core.Tests`；`Directory.Build.props`（可空引用、警告视为错误）、`Directory.Packages.props`、`.editorconfig`、`.gitignore`；空窗口；依赖方向测试 | 本地 `dotnet build`、`dotnet test` 通过；临时加一条反向引用时依赖方向测试失败 |
| m0/ci | 2.2 节的工作流 | PR 显示绿灯 |
| m0/pinned-deps | `scripts/deps.lock.json` 记录 libmpv、ECDICT、Britfone、CMUdict、ffmpeg、mkvtoolnix 的版本和 SHA-256；`scripts/Get-Deps.ps1` 下载到 `tmp/deps/` 并校验；构建时把 `libmpv-2.dll` 复制到 App.Windows 输出目录 | 改错一个哈希值，脚本中止并报错 |
| m0/test-samples | `scripts/New-TestSamples.ps1` 用自写台词在 `tmp/samples/` 生成 mkv（SRT、ASS、强制字幕、zlib 压缩各一轨，5.1 和 7.1 音轨，另有不带 `Cues` 的副本）、mp4（tx3g）、外挂 `.srt` 和 `.ass`；本机和 CI 都生成 | ffprobe 得到的轨道清单与 `scripts/samples/expected-tracks.json` 一致，跑两次结果相同 |
| m0/packaging-smoke | 自包含 win-x64 发布 → `vpk pack`（packId `CineGloss.App`，安装目录与数据目录 `%LOCALAPPDATA%\CineGloss\` 分开），由手动触发的工作流产出；CI 上启动 exe，10 秒内不退出 | 本机能安装、启动、卸载，卸载后数据目录仍在；干净系统记为未验证 |

### M1 播放

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m1/mpv-client | Infrastructure 里的 libmpv P/Invoke 绑定、事件线程、属性订阅、`MpvPlaybackEngine`（[architecture-player.md](architecture/architecture-player.md) 1.3） | 集成测试用合成样片、`vo=null`、`ao=null`：打开、时长、轨道列表、跳转、切音轨、倍速 |
| m1/storage-foundation | SQLite `user_version` 迁移框架、`media_item`（先只用单个文件需要的字段）、`settings.json`、媒体 ID、日志 | 临时库测试：迁移、重复升级、读写 |
| m1/video-surface | composition 交换链挂进 `SwapChainPanel`，尺寸和缩放比例变化时更新，读 DXGI 的 HDR 状态和峰值亮度，换显示器时重读（1.1、1.2）；命令行 `CineGloss.exe <视频路径>` 直接打开播放页 | 用户检查 HDR10 图样、杜比视界 P5、4K 真实片源（PLY-01、PLY-02、PLY-09）；记录开播耗时（NFR-02） |
| m1/player-page | 播放页布局、控制栏与 3 秒淡出、全屏（UX-PLY-01～04）；键盘转 `InputAction`；暂停、跳转、音量、倍速、音轨菜单；`PlayerViewModel` | Presentation 测试覆盖淡出和 Esc 返回顺序；PLY-05 截图检查 |
| m1/history-shell | 主窗口标题栏与左侧导航骨架；首页空状态、“打开文件”和 Ctrl+O；最近观看（删除单条、全部清空）；断点续播（看完阈值按设置，默认 3%）；“找不到源文件”弹窗；设置页骨架和“播放”组的看完阈值 | PLY-10、PLY-11、LIB-04 的验收步骤 |
| m1/audio | “播放”组加音频设备与直通设置，实际输出显示（第 2 节） | 用户用耳机播 7.1 样片（PLY-04）；PLY-08 切换不重启；PLY-03 无功放时记为未验证 |

### M2 字幕

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m2/mkv-reader | EBML 字幕读取器，先查 `Cues`、没有再顺序扫描（[architecture-player.md](architecture/architecture-player.md) 3.2）；在用户的大 remux 片源上实测提取耗时；header stripping 压缩用测试里构造的块覆盖（mkvmerge 不能为字幕轨生成） | 合成样片的条目和时间与 mkvtoolnix 导出一致，两种读取路径结果一致；记录真实片源耗时 |
| m2/mp4-external | MP4 tx3g 读取器；外挂 SRT、ASS 自写解析；组合成 `ISubtitleSource`；`subtitle_track_cache` 与 `source_hash`；打开视频即在后台提取；用 `sub-start` 核对时间 | SUB-01；时间偏差不超过 50 ms |
| m2/track-choice | 自动选轨评分（3.3）、字幕轨菜单、`media_subtitle_choice` | SUB-08 |
| m2/subtitle-view | 学习模式 XAML 排版（每个单词一个 `Run`）；二分查找当前条目并插值；三种显示模式并记住选择；控制栏淡出时字幕下移；设置页“字幕”组（字号、离底部的距离）；ASS 原样模式；翻译相关提示先统一为“未翻译” | SUB-03、SUB-04；显示模式规则有 Presentation 测试 |
| m2/cue-navigation | 上一句和下一句（控制栏按钮、A / D）；重播当前句（S）；单句循环（R，用 `ab-loop-a`、`ab-loop-b`） | PLY-06、PLY-07；跳转后位置等于条目开始时间的集成测试 |
| m2/subtitle-list | 右侧面板和两个标签页（“翻译过程”占位）；字幕列表（UX-SUB-12、UX-SUB-13） | SUB-09 |

### M3 查词

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m3/lexicon | Core `CineGloss.Core.Lexicon`：分词（含数字的不算单词）、连字符复合词、查词 5 步与“原词本身”、短语整段键匹配（最多 5 个单元）、基础词与考试词规则（[architecture-lexicon.md](architecture/architecture-lexicon.md) 第 2～5 节） | DIC-02、DIC-04 的用例与下划线、标签规则有 Core 测试 |
| m3/dict-builder | DictBuilder 生成 `word`、`lemma`、`phrase` 三张表，英美音标转 IPA、英式拼写转美式（第 7 节）；`scripts/Build-Dict.ps1`，CI 缓存并打印 `dict.db` 大小，打包带上它；Infrastructure `SqliteLexiconStore` 只读读取、启动时预热 | DictBuilder.Tests 覆盖音标和拼写规则；考研、六级词英美音标都有的比例与 T15 实测（约 99%）一致；完整词典上单次查词小于 1 ms（NFR-03） |
| m3/lookup-card | 命中表；悬停 0.2 秒弹出、移开 0.25 秒关闭；卡片按 UX-DIC-04、UX-DIC-05 组装（“本句中”先显示“翻译这一句后生成”，未收录的词注明“词典未收录”）；自动暂停；设置“查词”组的自动暂停 | 卡片组装、悬停和暂停规则有 Presentation 测试；DIC-01、DIC-05 截图检查 |
| m3/exam-marks | 考研、六级下划线（基础词不画）和设置里的两个开关 | 下划线规则有 Presentation 测试；DIC-03 截图检查 |

### M4 翻译

规则见 [architecture-translation.md](architecture/architecture-translation.md)。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m4/chat-transport | 手写 `HttpClient` + SSE 实现 `IChatTransport`：流式、`include_usage`、输出上限与思考参数按服务类型（第 3.1 节）、按第 7.1 节分类错误（含 `Retry-After`）、空闲超时与响应上限 | 假 `HttpMessageHandler` 回放 SSE 夹具：截断、429、401、402、参数不支持、usage 缺失、keep-alive、流中错误 |
| m4/model-config | 设置“AI 翻译”组：服务类型、接口地址、Key、模型名、上下文长度、最大输出、思考强度、DeepSeek 预设、“测试连接”、高级区的批次参数；Key 经 `ISecretStore` 存进 Credential Manager，密码样式输入 | TRN-01；自动测试写入 Key 后在 `settings.json`、数据库、日志目录里都搜不到（TRN-02） |
| m4/batch-core | 批次规划（第 4 节）、请求构造（第 3 节）、响应解析与逐条校验和换行修复、本句释义过滤（第 6 节） | 纯单元测试：TRN-06 的各情形各一个夹具；改小最大输出后每批条数减少（TRN-20） |
| m4/translation-cache | `translation_revision`、`cue_result`、`media_translation` 仓储；缓存身份、对照表按修订锁定、显示规则和旧配置回退、重新翻译不覆盖（第 5 节） | TRN-07、TRN-08 的存储部分；对照表中途变化后已翻条目仍显示；换配置后完整译文仍显示 |
| m4/retry-split | 截断对半拆、少数条目修补请求、整批重试退避加抖动，合计最多 3 次（第 7.1 节） | 假传输层：TRN-04 的 1500 条和截断、TRN-05 的缺 2 个 ID |
| m4/queue | 全局队列、同视频 2 批在途、跳转后重排、停止、配置错误停止任务、关闭软件时取消、事件与快照（第 7.2、9 节） | TRN-10、TRN-13、TRN-14、TRN-19，用假传输层和假延时 |
| m4/trial-tuning | 用用户的 Key 在真实片源上试 4 个模型与思考强度组合，据此定 `q_out`、思考预留、释义上限、预设的思考强度，定稿提示词 | 数据和决定写进记录，常量和文档同步 |
| m4/translation-display | 双语和只显示译文接入真实译文；单句译文（UX-SUB-06～11）；未翻译提示（UX-SUB-03、UX-SUB-04）；查词卡片接入本句释义；字幕列表随模式 | SUB-02、SUB-07、TRN-17、DIC-07 的 Presentation 测试 |
| m4/translate-panel | 翻译过程面板（UX-TRN-01～06、08～13）、进度条着色、标题栏任务标记（UX-BRW-08）、最近观看的翻译状态、重新翻译确认框、重试失败批次、未配置提示 | 主按钮状态有 Presentation 测试；TRN-09、TRN-13、TRN-16、TRN-19、SUB-02、SUB-07、DIC-07 截图检查 |
| m4/series-context | `FileNameIdentifier` 4 条规则、`series_key` 和 `media_item` 识别字段（[architecture-library.md](architecture/architecture-library.md) 第 3 节）；DeepSeek 搜索（复用同一个 Key）、首次搜索确认框、背景准备限时 60 秒、`series_context` 修订（第 8 节）、面板背景区（UX-TRN-07）；TMDB 资料到 M6 接入 | 文件名语料测试（S01E02、1x02、年份、标签清理、季号冲突）；不配置搜索时没有搜索请求；生成失败时照常翻译；同剧第二集复用对照表 |
| m4/export | 导出双语 SRT、ASS（第 10 节） | TRN-11：导出文件用 mpv 打开显示正常 |

M4 收尾时，用默认预设在应用里完整翻译真实剧集的两集，记录费用、耗时、校验失败率；用户检查译文与释义质量、两集人名是否一致。

### M5 手柄

规则见 [architecture-input.md](architecture/architecture-input.md)。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m5/gamepad | WGI 读取、按键边沿、上下文映射表；观看状态全部按键；开发用模拟管道 | 单元测试；模拟手柄逐键检查 |
| m5/focus-nav | 焦点驱动与描边（UX-VIS-03）；首页、最近观看、设置页的导航（UX-NAV-09、6.2，Y 和切季随 M6）；设置“手柄”组按键表 | 模拟手柄与键盘走通浏览页 |
| m5/player-menu | 菜单状态、弹出菜单、右侧面板（UX-SUB-14）、B 的顺序 | 状态机测试；模拟手柄走通 |
| m5/virtual-cursor | 光标算法、吸附与 A 查词、R3、速度设置 | 算法测试；用户检查 INP-02、INP-03 |

从 M6 起，每个新页面都要能用手柄操作才算验收通过。

### M6 媒体库

规则见 [architecture-library.md](architecture/architecture-library.md)。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m6/library-scan | 文件夹、作品分组、增量扫描、离线保留、移动后重新关联、`FileSystemWatcher` 去抖 2 秒；`IMediaIdentifier` 链；设置“媒体库”组；首页空状态 | 临时目录测试新增、修改、离线、缺失、重新关联；LIB-01、LIB-05 的结构 |
| m6/frames-probe | 无画面 libmpv 截帧与技术信息，HDR 色调映射先做对照实验 | SDR、HDR10 样片集成测试 |
| m6/tmdb | TMDB 资料、海报、集名、Key 设置与来源声明、改选的存储；剧集背景带 TMDB 资料、`series_key` 回退 | LIB-02（不填 Key 时没有 TMDB 请求）；假 HTTP 测试 429 与错误；对照表回退 |
| m6/poster-walls | 首页三行、电影和电视剧海报墙与排序、基本详情页、翻译状态标签（UX-BRW-01～06、UX-VIS-04～06） | LIB-01；手柄走通 |
| m6/detail-page | 模糊背景、技术信息、季与集（LB / RB）、多文件、重新匹配对话框（UX-BRW-05～07） | LIB-03；手柄走通 |
| m6/search | 标题栏搜索、Ctrl+F、手柄 Y、搜索浮层（UX-BRW-10） | 按片名和文件名命中 |

M6 收尾时，用户用真实片源、自己的 TMDB Key 和真手柄检查。

### M7 发布

规则见 [architecture-release.md](architecture/architecture-release.md)。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| m7/libmpv-source | 确定编进 `libmpv-2.dll` 的全部组件和版本，写锁定文件和下载脚本 | 编进的每个库都有源码；下载校验通过 |
| m7/appearance | 主题（浏览页改用主题画刷、标题栏按钮）、减少动画；试做隐藏指针 | UX-VIS-01、UX-VIS-11 截图；浏览页颜色测试 |
| m7/cache-about | 缓存管理（共用字幕、对照表、翻译中）、关于页 | TRN-15；关于页截图 |
| m7/release-pipeline | Windows App SDK 改用组件包、`licenses/`、组件清单核对、`v*` tag 发布、CI 安装检查 | 推 `v0.x` 测试 tag 生成预发布（NFR-05） |
| m7/auto-update | 启动检查、提示条、关于页、重启安装；便携版和开发构建不检查 | 本机两次升级；便携版不检查 |
| m7/v1-release | 发布前核查、逐条验收、用户检查、上传 libmpv 源码、仓库公开、GitHub 升级实测、v1.0.0 | 所有“必须”项有结果；公开和发布按 2.6 节确认 |

## 4. 需求覆盖

| 需求 | 里程碑 |
| --- | --- |
| PLY-01～05、PLY-08～11、LIB-04、NFR-02 | M1 |
| PLY-06、PLY-07、SUB-01、SUB-03、SUB-04、SUB-08、SUB-09 | M2 |
| DIC-01～05、NFR-03 | M3 |
| SUB-02、SUB-07、TRN-01～11、TRN-13、TRN-14、TRN-16～21、DIC-07 | M4 |
| INP-01～03 | M5（键盘部分从 M1 起逐步完成） |
| LIB-01～03、LIB-05 | M6 |
| TRN-15、NFR-05、NFR-06、C-01、C-02、C-04～C-06 | M7（NFR-06 每个界面任务都遵守） |
| NFR-01、NFR-04、NFR-07、SUB-05 | 全程：由第 2 节的项目结构、依赖方向测试和接口保证 |

不做：TRN-12、DIC-06、SUB-06、INP-04、SRC-01、SYN-01。INP-05、TRN-22 在换肤后单独做。

## 5. 主要风险与预案

| 风险 | 预案 |
| --- | --- |
| 大 mkv 提取整条字幕轨太慢（字幕分散在全文件） | 先查 `Cues` 直接定位；实测仍不可接受时，按 [architecture-player.md](architecture/architecture-player.md) 3.2 改为随包带 LGPL 版 FFmpeg 命令行，`ISubtitleSource` 不变（改前问用户） |
| 真实模型输出与估算偏差大（截断多、释义质量差） | M4 收尾的真实接口验收调整估算值和上限；截断有对半拆分兜底 |
| 缺设备无法验证（功放直通、干净系统安装） | 记为未验证，写进发布说明，不记为通过 |
| 第三方接口参数变化（DeepSeek 思考参数、TMDB） | 实现时按当时的官方文档核实，差异写进 architecture 对应小节 |
