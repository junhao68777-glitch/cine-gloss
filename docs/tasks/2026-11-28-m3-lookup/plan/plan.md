# M3 查词实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从 T01 连续做到 T04，T05 等用户的真机检查结果。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 学习模式下鼠标停在原文单词上 0.2 秒，弹出离线释义卡片：原形、英美音标、词形还原提示、考研 / 六级 / 超纲词标签、短语框、“本句中”占位、最多 3 条词典释义，原词有独立意思时另列“原词本身”；卡片打开时自动暂停（可关）。原文里非基础的考研词、六级词画下划线（可分别关）。词典未收录的词显示“词典未收录”卡片，意思留给 M4 随整句翻译生成。词典 `dict.db` 由 DictBuilder 从锁定的 ECDICT、Britfone、CMUdict 生成，CI 缓存，随应用分发。设置页加“查词”组。

**架构：** Core.Lexicon 是纯逻辑：`StoreLexicon` 做词形还原、复合词、短语整段键匹配，`ExamRules` 判断下划线和标签，经 `ILexiconStore` 读词典行。DictBuilder 用同一个 `StoreLexicon` 加 `MemoryLexiconStore` 算短语键，再写只读 SQLite。Infrastructure 的 `SqliteLexiconStore` 读 `dict.db`。Presentation 的 `PlayerLookup` 负责悬停计时、卡片开关、自动暂停和每句分析缓存，`LookupCardBuilder` 组装卡片内容。App.Windows 的 `SubtitleOverlay` 生成单词命中表、画高亮和下划线，`LookupCardView` 显示卡片。

**技术栈：** .NET SDK 10.0.404；WinUI 3 `Microsoft.WindowsAppSDK` 1.8.260921001；已有包 `Microsoft.Data.Sqlite` 10.0.15（DictBuilder 新增对它的 `PackageReference`，版本已在 `Directory.Packages.props`）、`CommunityToolkit.Mvvm` 8.4.2、`Microsoft.Extensions.DependencyInjection` 10.0.15；测试 `xunit.v3` 4.0.3（Microsoft Testing Platform）。**M3 不新增 NuGet 包。** 数据：`scripts/deps.lock.json` 里已锁定的 ECDICT（提交 `39cfb96…`）、Britfone 3.0.1、CMUdict（提交 `7479086…`）。

**规格：**

- 需求：`E:\watch\docs\requirements.md` 的 DIC-01～05、DIC-07（M3 只做“翻译后生成”的占位）、NFR-03、C-01、C-04。
- 界面：`E:\watch\docs\product-design\product-design-player.md` 第 4 节 UX-DIC-01、03～09（UX-DIC-02 手柄在 M5）、UX-SUB-05；`E:\watch\docs\product-design\product-design.md` 第 4 节设置“查词”组；原型 `E:\watch\docs\product-design\prototypes\player.html` 的 `.card`、`.w`、`.tg-*`、`.box` 样式数值。
- 技术方案：`E:\watch\docs\architecture\architecture-lexicon.md`（全文）；`E:\watch\docs\architecture\architecture-player.md` 3.5；`E:\watch\docs\architecture\architecture.md` 2.1、2.2、第 5 节日志、第 6 节构建、第 7 节测试。
- 任务与验收：`E:\watch\docs\roadmap.md` 第 2 节流程（v1.5 起只改文档的提交直接推到 `main`）、第 3 节 M3 表（本计划改写后的 v1.6）。
- 会话中定稿的内容和规划时核实的事实：本计划“规格依据”节。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。任务之间有先后依赖：T02 的短语键用 T01 的 `StoreLexicon`，T03、T04 都改 `SubtitleOverlay`、`PlayerPage`、`PlayerViewModel` 和设置页；每个任务的 PR 合并后才开始下一个。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-28-m3-lookup\plan\plan.md`

**创建时间：** 2026-11-28 17:55（UTC+08:00）

**计划状态：** 已完成（2026-11-28，最终 SHA `3adb73c`）

“计划状态”只取三种值：`待执行`、`执行中`、`已完成（<本地日期>，最终 SHA <短 SHA>）`。它是判断计划是否仍在进行的唯一标记，执行开始和整体交付时各更新一次。

## 规格依据

### 会话中定下的决定（2026-11-28）

1. **变形词的卡片主体是原形词条**（UX-DIC-04）：标题是原形，提示“tuned → tune（词形还原）”。原词自己的释义里，不提到原形（不含“<原形>的”）、也不以 `[` 开头的行，另列“<原词> 本身”。例如 left 主体为 leave，另列“left 本身：a. 左边的…”；went、cities 不另列。规则见 architecture-lexicon 第 3 节。
2. **考试标记按主体词条判断。**“超纲词”= 非基础词，且没有 `cet4`、`cet6`、`ky` 标签。
3. **基础词不画下划线，卡片上也不显示考试标签**，只在底部注明“基础词：不生成本句释义”。ECDICT 里考研词有 2,271 个、六级词有 2,115 个同时是基础词，如果照常标出，常见词会被大量划线。
4. **词典未收录的词交给整句翻译**：查词时不发请求。M3 的卡片显示原文、“词典未收录”、灰色“本句中：翻译这一句后生成”，这种卡片不自动暂停。M4 在翻译请求里点名要求解释这些词，规则已写进 architecture-translation 3.3、6.2，标为目标规则。
5. **数字不能查；连字符复合词**：整组在词典里时整组查、整组高亮，否则每段单独查。
6. **短语按整段键查询**：DictBuilder 用运行时同一套规则把短语还原成键，查词时从每个单元起试 5～2 个单元。“to be”“you know”这类常见短语先不过滤；T02 在真实片源上统计命中最多的 30 个短语，T05 交给用户决定要不要加停用短语表。
7. **`dict.db` 用脚本生成**：`scripts/Build-Dict.ps1`，CI 按输入哈希缓存；App 构建时有就复制，没有不报错；发布脚本必须带上。缺少词典时查词关闭并提示。
8. **交互默认**：卡片打开时控制栏不淡出；字幕移动后即使鼠标没动也重新判断指着哪个词；关掉自动暂停时换句就关卡片；卡片打开期间手动切换播放或暂停后，关闭卡片不再自动恢复；区分“查词暂停”和手动暂停（留给 M4 的 UX-SUB-11）；单词矩形按字幕层自己的坐标保存。
9. **音标抽查**：T15 留下的“抽查 200 个考试词”由开发者做并写进记录，发现系统性问题就加转换规则；用户只看 20 个词的样本（T05 U02）。
10. **任务拆分与顺序**：roadmap 的 `m3/lookup-ui` 拆成 `m3/lookup-card` 和 `m3/exam-marks`；`m3/lexicon` 调到 `m3/dict-builder` 前面，因为生成短语键要用 Core 的规则。M3 共 4 个代码任务加 1 个收尾任务。

### 规划时补定的细节（规格没写，按此执行）

| 项 | 决定 |
| --- | --- |
| 单词序号 | 一句的 `CueText.Segment` 结果里第几个 `Word` 段（从 0 起）。`SubtitleOverlay` 生成 `Run` 时按同样的顺序编号；命中表、高亮、下划线、分析结果都用这个序号 |
| `CueText.Segment` 修改 | 片段正则不变；含数字的片段归为 `Other`，并与相邻的 `Other` 合并成一段 |
| 悬停计时 | 指向的单元变化时：重启 200 ms 打开计时器（新目标非空且不是当前卡片的单元时）；新目标不是当前卡片的单元、且鼠标不在卡片上时，启动 250 ms 关闭计时器；回到卡片的单元或进入卡片时，停止关闭计时器。打开计时器到时，直接把卡片换成新目标的。复合词的几段属于同一单元，在段间移动不重新计时。`ManualTimer.Start` 在运行中不会重启，重启一律先 `Stop` 再 `Start` |
| 命中 | 单词矩形横向各放宽 1 px；空格、标点处不命中。鼠标离开播放页根元素时目标为空 |
| 卡片关闭 | 下列情况立即关闭：卡片所在条目不在当前行里，或当前行没有 `Words`（只显示译文且已有译文、原样 ASS 模式）；视频区尺寸变化（窗口缩放、全屏、右侧面板开关）；按 Esc。返回顺序沿用 product-design-player 6.1 的 B 键：查词卡片 → 菜单 → 右侧面板 → 退出播放页 |
| 自动暂停 | 打开的卡片 `PausesPlayback` 为真、设置“查词时自动暂停”打开、且当前在播放时：`SetPaused(true)`，记为查词暂停。关闭卡片时，若仍是查词暂停则 `SetPaused(false)`。卡片打开期间用户按空格或点播放按钮，取消“查词暂停”标记，之后关闭卡片不恢复。从一张卡片直接换到另一张时，标记保留。`PausesPlayback` = 有词典词条或有短语框 |
| 控制栏 | `ControlsAutoHide` 加一个抑制条件 `SetCardOpen(bool)`；卡片打开时不淡出 |
| 卡片位置 | 放在视频区上的 `Canvas` 里，宽 350。水平中心对准单元矩形中心，左右各留 8 px 不出视频区；底边在单元矩形上方 14 px，顶边至少 8 px。卡片不可获得焦点（`IsTabStop`、`AllowFocusOnInteraction` 为假），避免抢走播放页的键盘焦点 |
| 卡片样式 | 背景 #F71C1C20，1 px 边框 #1FFFFFFF，圆角 10，内边距 16,14，正文 13 px、行高 1.6、`Microsoft YaHei UI`。①标题 22 px 粗体（`Segoe UI`），音标 #B4B4BC，与标题间隔 8；②提示 12 px #B4B4BC；③标签 11 px、内边距 7,1、圆角 4、间隔 4：考研 底 #33FF9F43 字 #FFB672，六级 底 #334FB3FF 字 #8FD0FF，超纲词 底 #1AFFFFFF 字 #B4B4BC；④短语框 底 #1F3CCF7F、左边线 3 px #3CCF7F，标题“短语 <短语>” 12 px #8FE5B5，下一行释义，再下一行“本句中：”（#8FE5B5）+ 占位文字（#B4B4BC）；⑤“本句中”框：待生成时底 #0DFFFFFF、左边线 #7C7C86，标题“本句中” 12 px，正文 #B4B4BC；有内容时（M4）底 #294C7DFF、左边线 #4C7DFF、标题 #9DB8FF；框内边距 10,8、圆角 6、上间距 10；⑥释义编号列表“1. …”，#D6D6DC，上间距 10；⑦“<原词> 本身”12 px #B4B4BC 加其释义；注记 12 px #7C7C86、上间距 8。不加投影 |
| 卡片文字 | 音标 `英 /a/、/b/  美 /c/`（两种口音之间两个空格，只有一种时只显示那一种）；提示 `<原文小写> → <原形>（词形还原）`；注记 `基础词：不生成本句释义`、`词典未收录`；占位 `翻译这一句后生成`；短语框标题 `短语 <短语>`，释义取短语第一条 |
| 卡片内容顺序 | 标题与音标 → 提示 → 标签 → 短语框（所查单元属于某个短语时）→“本句中”框（非基础词和未收录词显示；基础词不显示）→ 释义 → 原词本身 → 注记 |
| 高亮 | 卡片打开时，在单元矩形（复合词为各段矩形的并集）下面画圆角 4、横向外扩 1 px 的矩形，颜色 #804C7DFF |
| 下划线 | 高 3 px，考研 #FF9F43、六级 #4FB3FF，宽度等于单词矩形；纵坐标初值为单词矩形 `Top + 原文字号 × 1.12`，T04 按截图微调这个系数（目标：下划线与字母底部间隔约 7 px，不碰到下一行），在 record 写明最终值。复合词各段画同样的线 |
| 设置 | `settings.json` 的 `lookup.markKaoyan`、`lookup.markCet6`、`lookup.autoPause`，默认都为 true。设置页左栏加“查词”，组内：`标出考研词汇（橙色下划线）`、`标出六级词汇（蓝色下划线）`、`查词时自动暂停`，都是 `ToggleSwitch`（关 / 开），改动立即生效 |
| 缺词典 | 播放页第一次出现带 `Words` 的行时，若查词不可用，提示一次 `没有找到词典文件，查词不可用` |
| 分析缓存 | `PlayerLookup.ForLine` 按条目序号缓存分析结果，最多 16 条，超出时清掉最早的 |
| 日志白名单（新增） | `lexicon.opened ms=<打开加预热耗时>`；`lexicon.missing reason=<file\|version\|error>`；`lookup.card ms=<打开计时器到时至卡片首次布局完成>`，每次打开播放页只记前 20 次。不写单词和字幕文字 |
| DictBuilder 命令行 | `CineGloss.DictBuilder --ecdict <csv> --britfone <csv> --cmudict <dict> --out <db> [--sample <n> --sample-out <txt>]`。参数错误退出码 2，其他失败 1。标准输出：`dict.words=<n> lemmas=<n> phrases=<n>`，以及每个词集一行 `dict.coverage set=<basic\|cet6\|ky> n=<n> uk=<百分比> us=<百分比> both=<百分比>`（百分比保留 1 位小数） |
| 覆盖率统计口径 | 词集取 `word` 表里分别带 zk 或 gk、cet6、ky 标签的条目；“有英音”=`phonetic_uk` 非空，“有美音”同理 |
| 抽查样本 | `--sample n`：从 cet6 ∪ ky 词集里英美音标都有的条目中，用固定种子 20261128 的 `Random` 抽 n 个，按词排序，每行 `<词>\t<英音>\t<美音>` |
| `Build-Dict.ps1` 输入哈希 | SHA-256，按仓库相对路径排序，依次拼接“路径 + 换行 + 文件内容”：`scripts/deps.lock.json`、`scripts/Build-Dict.ps1`、`source/CineGloss.DictBuilder/` 下的 `*.cs` 和 `*.csproj`（不含 `bin/`、`obj/`）、`source/CineGloss.Core/Lexicon/**/*.cs`、`source/CineGloss.Core/Subtitles/CueText.cs`。结果写进 `dict\.inputs`。CI 缓存键用同一组文件的 `hashFiles` |

### 规划时核实的事实（2026-11-28）

- **ECDICT**（`tmp/deps/ecdict/ecdict.csv`，临时脚本在本会话的 scratchpad，没有放进项目）：
  - 有汉字释义的不含空格条目 402,880 个；含空格的条目按单词数：2 个 261,886、3 个 74,643、4 个 21,533、5 个 6,833（2～5 个合计 364,895），6 个以上约 1,200 个。
  - `translation` 里用字面的 `\n` 分行。各词条示例：went `go的过去式`（`0:go/1:p`）；tuned `[计] 调谐的`；left 有 a.、adv.、n. 三行加 `leave的过去式和过去分词`，标签 `zk gk`；saw 有 n.、vt.、vi. 加 `see的过去式`，标签 `cet4 cet6 ky`；found 标签 `gk cet4 cet6 ky`；is `be的现在式第三人称` 加 `[计] …`；kings `n. 《列王纪》…`；cities `n. 城市（city的复数）`；looked 一行里同时有释义和 `look的过去式和过去分词`；people 没有 `0:` 项。
  - 标签：ky 4,801 个，其中基础词 2,271 个；cet6 5,407 个，其中基础词 2,115 个；基础词 3,725 个；非基础的 ky ∪ cet6 共 3,652 个。tune 是 `gk cet4 cet6 ky`（基础词），throne 是 `cet4 cet6 ky`，king 是 `zk gk cet4 ky`。
  - 短语：有 `look up`、`give in`、`turn on`、`find out`、`by the way`、`come on`、`what if`、`you know`、`i mean`、`to be`、`new york`；没有 `it is`、`of the`、`in the`、`i am`。`well-known` 是不含空格的条目，标签 `cet4 cet6`。
- **Britfone 3.0.1**：每行 `WORD(n), 音素 音素 …`，大写，多读音写成 `(1)`、`(2)`。用 `ɹ`、`ɛ`、`ɐ`、`g`、`ɛə`；重音符直接写在元音前（如 `w ˈɔː t ə`、`t ə m ˈɑː t ˌəʊ`、`ʃ ˈɛ dʒ uː l`）。
- **CMUdict**：每行 `word ARPA …`，小写，多读音写成 `word(2)`，行尾可能有 `# 注释`；共 135,166 行。read 的第一个读音是 `R EH1 D`。
- **T15 的 13 条英式拼写规则没有留下原文**（`tmp/research/T13/stats.txt` 只有找回的 15 个例词），本计划在 architecture-lexicon 7.4 重新定了 13 条，覆盖这些例词。
- **现有代码**：
  - `CueText.Segment` 的正则 `[A-Za-z0-9]+(?:['’][A-Za-z0-9]+)*` 会把数字切成 `Word` 段。
  - `SubtitleOverlay` 根元素 `IsHitTestVisible="False"`；控制栏显示时用 `TranslateTransform` 把字幕上移 72 px（200 ms 动画），这种位移不触发 `LayoutUpdated`。
  - `ControlsAutoHide` 的抑制条件有暂停、菜单打开、鼠标在控制栏上；暂停时不淡出。
  - `PlayerSubtitles` 已有 501 行，`PlayerPage.xaml.cs` 574 行，查词状态单独放进 `PlayerLookup`，不再堆进这两个文件。`PlayerPage.StartIfReady` 手动构造 `PlayerSubtitles` 和 `PlayerViewModel`。
  - `PlayerViewModel` 的构造参数末尾是可选的 `tracker`、`subtitles`；`Back()` 顺序为菜单 → 面板 → 退出。
  - `DictBuilder/Program.cs` 只输出“not implemented”并返回 1；`ProjectDependencyTests` 允许 DictBuilder 引用 Core，只限制 Core、Presentation 的包。
  - App 的 csproj 用 `None` 项复制 `$(DepsDir)libmpv\extracted\libmpv-2.dll`，缺失时由 `CheckLibmpv` 报错。`Build-Package.ps1` 发布后检查 `CineGloss.exe`、`libmpv-2.dll` 是否存在。
  - `ci.yml` 构建前下载 runtime 和 devtool 依赖、生成样片；`package-smoke.yml` 在 PR 改到 `scripts/Build-Package.ps1` 时也会运行。
  - `tmp/deps/` 下 ecdict、britfone、cmudict 已下载并通过锁定哈希。
  - 测试假对象：`FakePlaybackEngine.Calls` 记录 `SetPaused`；`MemorySettings` 实现 `ISettingsStore`；`ManualTimerFactory.Advance` 推进时间。`tests/Shared/` 下的文件编译进所有测试项目。
  - `JsonSettingsStore.Normalize` 对缺失的组补默认值。
  - 工作区里有一处用户未提交的修改：`docs/roadmap.md` 升到 v1.5（只改文档的提交直接推到 `main`，不开 PR）。本计划在它之上改成 v1.6，保留这处修改。
- **合成样片台词**（`scripts/samples/dialogue.txt`，第 i 条开始于 2.0 + 2.5i 秒、长 2 秒）：第 0 条 `I'm heading down to the bike room.`；第 3 条含数字 `8`；第 4 条 `Please don't give up on that old bike yet.`（短语 give up）；第 5 条含 `won't`、`It's`、`favorite`；第 8 条含 `dark-blue`；第 11 条 `I'll look into getting a second set made.`（短语 look into）；第 17 条含 `quieter`。

### 规划时改动的文档

- 新建 `docs/architecture/architecture-lexicon.md`（从 architecture-player 第 4 节拆出并补全）；`AGENTS.md` 阅读表加一行指向它。
- `docs/architecture/architecture-player.md`：第 4 节只留指向新文档的一句；3.5 改为按字幕层坐标保存命中表。
- `docs/architecture/architecture.md`：2.2 的 `ILexicon` 改为引用新文档；第 4 节、第 6 节、第 7 节补 `dict.db` 的生成与读取。
- `docs/architecture/architecture-translation.md`：3.3、6.2 加未收录词的规则（M4 实现）。
- `docs/requirements.md` 升到 v1.6：DIC-01、TRN-17 的未收录词。
- `docs/product-design/product-design-player.md` 升到 v1.3：UX-DIC-04～07 改写，新增 UX-DIC-09。
- `docs/roadmap.md` 升到 v1.6：M3 表改写。
- `docs/status.md`：M3 进行中，“进行中任务”列出本任务目录。
- 本计划集文件夹。

以上都是文档改动，按 roadmap 2.1（v1.5）由开发者自审后直接提交并推送到 `main`；执行开始时若还没提交，T01 步骤 1 先这样提交。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文。
- 构建环境：每个 shell 先 `source tmp/m1-env.sh`（Git Bash）或设置同样的环境变量（NuGet 缓存、`TEMP` 在 E 盘，代理 `127.0.0.1:10808`）。解决方案路径是 `source/CineGloss.slnx`。
- 流程（roadmap 2.1，v1.5）：
  - 改代码的任务（T01～T04）一个分支 `m3/<名称>` 和一个 PR，分支从最新的 `main` 拉出；
  - 提交信息带类型前缀和任务编号（如 `feat: add word lookup rules (T01)`），末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`。描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前先自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 合并条件：本任务验收满足，且 PR **最新提交**的检查全部结束并为 `pass`（含 T02 触发的 `package-smoke`）。等 CI 结束用所在环境的 PR 状态工具；没有这类工具时运行一次 `gh pr checks <号> --watch`。有 `pending` 时不合并；
  - 合并用 `gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；
  - 只改文档的提交（规划文档、T05 收尾、计划登记）不开分支和 PR，自审 diff 后直接提交到 `main` 并推送；计划复选框和结果行的登记并进下一个提交，不单独提交；
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 仓库里不放密钥、个人数据、影视字幕原文（C-02）。真实片源路径只在 `CLAUDE.local.md`；需要它的检查通过环境变量 `CINEGLOSS_REAL_MKV` 传入，路径和字幕文字不写进计划、验收、记录、日志、测试输出和 PR。真实片源统计只记数字和词典里的短语，不记人名等字幕内容。
- **数据目录**：开发启动一律用 `scripts/Start-App.ps1`。需要从空设置开始的检查把 `CINEGLOSS_DATA_DIR` 设为 `tmp/appdata-m3-<任务>` 这样的新目录，不删除 `tmp/appdata`。测试临时目录用 `TestPaths.NewTempDirectory()`，删除前 `SqliteConnection.ClearAllPools()`。
- **应用进程**：`Start-App.ps1` 和截图检查放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`；鼠标定位用 `-Action MoveCursor`，坐标从上一张截图读出。
- **日志白名单**：已有事件不变，M3 只新增“规划时补定的细节”表里的三个事件。
- C# 代码：可空引用开启，警告视为错误；不写占位类型；接口只加本计划用到的成员。App.Windows 里引用 `Windows.*` 命名空间时用文件顶部 `using` 或 `global::Windows.`。
- 依赖方向（architecture 第 2 节，由 `ProjectDependencyTests` 检查）：Core 不加包；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；Infrastructure 不用 Windows 专用 API；DictBuilder 只引用 Core。测试项目可以引用 DictBuilder（用它的 `DictWriter` 生成夹具库）。
- 已有测试不删除、不放宽；改动接口时同步更新受影响的假对象。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/`（新增 `Build-Dict.ps1`，修改 `Build-Package.ps1`）、`.github/workflows/ci.yml`（只限 T02 的数据依赖、词典缓存和生成步骤）、本计划集文件夹 `docs/tasks/2026-11-28-m3-lookup/`、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture-lexicon.md`、`docs/architecture/architecture-player.md`（只限 3.5 和第 3 节开头的实现标注）、`docs/architecture/architecture.md`（只限实现标注和本计划改动过的小节），以及 `E:\watch\tmp\` 下的临时目录。
- 禁止：读取或复制 `E:\电影翻译` 的 `private/`、`data/`；改 `package-smoke.yml` 和其他工作流；新增 NuGet 包；在 C 盘写测试或开发数据；复制真实片源或其字幕内容进项目；把 `dict.db` 或词典源文件提交进仓库。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条主流程；CI 跑全部测试。界面检查用截图并读图，判据写在各步骤里。需要用户眼睛的项记为“未验证（T05 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 每个代码任务推送 `m3/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支；
  - 只改文档的提交直接推送到 `main`（规划文档、T05 收尾、计划登记）；
  - T02 修改 `.github/workflows/ci.yml`（加数据依赖缓存、词典缓存和生成步骤）；
  - 运行 `scripts/Get-Deps.ps1 -Purpose data`：按锁定文件从 GitHub 下载 ECDICT、Britfone、CMUdict 到 `tmp/deps/`（本机已有时只校验）；
  - 在本机启动、关闭 CineGloss 开发构建；为检查“缺词典”临时删掉 Debug 输出目录里复制过去的 `dict.db`（重新构建即恢复）；只读打开真实片源。
- 不做：安装软件、推 tag、改仓库设置或系统设置（HDR、显示缩放不动）。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围（例如必须新增 NuGet 包、必须改 `package-smoke.yml`、要换词典数据源）；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 生成短语键的规则与运行时不一致（规则改了但词典没重建） | 同一个 `StoreLexicon` 同时用于生成和运行；输入哈希和 CI 缓存键都包含 `Core/Lexicon` 与 `CueText.cs`，规则一改就重建 | T02 `DictBuildTests.Phrase_keys_use_runtime_rules`、步骤 9 的完整词典验收用例 |
| 字幕移动、窗口缩放、右侧面板开关后命中表错位 | 命中表按字幕层坐标保存，查询时换算；视频区尺寸变化时关卡片；位移动画结束后重新判断 | T03 步骤 8 截图检查“字幕上移后悬停”“缩放后悬停” |
| 自动暂停把视频停住不恢复，或违背用户的手动操作恢复播放 | 只恢复“查词暂停”；手动切换后不再恢复 | T03 `PlayerLookupTests.Close_resumes_only_after_lookup_pause`、`Manual_toggle_cancels_resume` |
| 开发构建或安装目录里没有 `dict.db` | 应用照常播放；查词关闭，提示一次；日志 `lexicon.missing reason=file` | T02 `SqliteLexiconStoreTests.Missing_file_returns_null_and_logs`；T03 `PlayerViewModelLookupTests.Missing_dictionary_toast_once`、步骤 8 |
| 全量词典生成拖慢 CI 或超出 30 分钟限制 | 第一次生成后命中缓存；记录首次生成耗时 | T02 步骤 12：PR 的 CI 日志里生成耗时和第二次运行的 `dict: cached` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Subtitles/CueText.cs` | 含数字的片段归为 `Other` 并合并 | T01 |
| `source/CineGloss.Core/Lexicon/LexiconTypes.cs` | `LexiconSchema`、`ExamTags`、`WordEntry`、`PhraseEntry`、`LookupResult`、`LexicalUnit`、`PhraseMatch`、`SentenceAnalysis`、`ExamMark`、`ExamLabel` | T01 |
| `source/CineGloss.Core/Lexicon/ILexiconStore.cs`、`ILexicon.cs`、`MemoryLexiconStore.cs` | 词典行读取接口、查词接口、内存实现 | T01 |
| `source/CineGloss.Core/Lexicon/WordNormalizer.cs` | 小写、`’→'` | T01 |
| `source/CineGloss.Core/Lexicon/StoreLexicon.cs`、`InflectionRules.cs`、`SenseRules.cs` | 查词步骤、规则还原候选、“原词本身”过滤、复合词、短语匹配、`PhraseKeyOf` | T01 |
| `source/CineGloss.Core/Lexicon/ExamRules.cs` | 下划线类别、卡片标签 | T01 |
| `source/CineGloss.DictBuilder/CineGloss.DictBuilder.csproj` | 引用 Core 和 `Microsoft.Data.Sqlite`；`InternalsVisibleTo` 两个测试项目 | T02 |
| `source/CineGloss.DictBuilder/Program.cs` | 命令行、摘要输出 | T02 |
| `source/CineGloss.DictBuilder/Sources/CsvReader.cs`、`EcdictReader.cs`、`BritfoneReader.cs`、`CmudictReader.cs` | 读三份源数据 | T02 |
| `source/CineGloss.DictBuilder/Phonetics/Phone.cs`、`Syllabifier.cs`、`ArpabetToIpa.cs`、`BritfoneToIpa.cs`、`EcdictPhonetic.cs`、`UsSpelling.cs`、`ReadingOrder.cs` | 音标转换、重音位置、拼写规则、读音排序 | T02 |
| `source/CineGloss.DictBuilder/Build/DictData.cs`、`DictBuild.cs`、`DictWriter.cs`、`CoverageStats.cs`、`PhoneticSample.cs` | 合并、写库、覆盖率、抽查样本 | T02 |
| `source/CineGloss.Infrastructure/Lexicon/SqliteLexiconStore.cs` | 只读读取 `dict.db`、预热、日志 | T02 |
| `source/CineGloss.App.Windows/LexiconHandle.cs`、`AppServices.cs` | 启动时打开词典并注册 | T02 |
| `source/CineGloss.App.Windows/CineGloss.App.Windows.csproj` | 有 `dict.db` 时复制到输出和发布目录 | T02 |
| `scripts/Build-Dict.ps1`、`scripts/Build-Package.ps1`、`.github/workflows/ci.yml` | 生成与缓存词典；打包带上词典 | T02 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | `LookupSettings`、`AppSettings.Lookup` | T03 |
| `source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | `Lookup` 缺失时补默认 | T03 |
| `source/CineGloss.Presentation/Player/Lookup/LookupCard.cs`、`LookupCardBuilder.cs` | 卡片数据与组装 | T03 |
| `source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs` | 悬停、开关、自动暂停、分析缓存（T03）；下划线类别与 `MarksChanged`（T04） | T03、T04 |
| `source/CineGloss.Presentation/Player/ControlsAutoHide.cs` | `SetCardOpen` | T03 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | 接入 `PlayerLookup`：返回顺序、手动播放、状态、缺词典提示、控制栏 | T03 |
| `source/CineGloss.Presentation/Settings/SettingsViewModel.cs` | `LookupAutoPause`（T03）、`MarkKaoyan`、`MarkCet6`（T04） | T03、T04 |
| `source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml(.cs)` | 单词矩形、命中、高亮（T03）；下划线（T04） | T03、T04 |
| `source/CineGloss.App.Windows/Controls/LookupCardView.xaml(.cs)` | 卡片控件 | T03 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)` | 指针、卡片层、位置、尺寸变化、日志 | T03、T04 |
| `source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)` | “查词”组 | T03、T04 |
| `source/CineGloss.slnx` | 加 `tests/CineGloss.DictBuilder.Tests` | T02 |
| `source/tests/Shared/LexiconFixture.cs` | 各测试项目共用的小词典 | T01 |
| `source/tests/CineGloss.Core.Tests/Lexicon/*.cs`、`Subtitles/CueTextTests.cs` | Core 规则测试 | T01 |
| `source/tests/CineGloss.DictBuilder.Tests/**` | 构建器测试 | T02 |
| `source/tests/CineGloss.Infrastructure.Tests/Lexicon/*.cs` | 读取、性能（显式）、真实片源统计（显式）、样片台词导出（显式） | T02 |
| `source/tests/CineGloss.Presentation.Tests/Player/Lookup*Tests.cs`、`Player/PlayerLookup*Tests.cs`、`Player/PlayerViewModelLookupTests.cs`、`Settings/SettingsViewModelTests.cs` | 卡片、悬停、暂停、标记、设置 | T03、T04 |
| `docs/tasks/2026-11-28-m3-lookup/acceptance.md`、`record.md` | 验收结果；过程决定 | T01 建，各任务登记，T05 收尾 |
| `docs/architecture/architecture-lexicon.md`、`architecture-player.md`、`architecture.md` | 实现标注、实测后的数值 | T02～T04 按步骤 |

### 共享接口

命名空间为 `CineGloss.<项目>.<文件夹>`。以下名称和签名在各任务中保持一致。

**Core.Lexicon（T01）**

```csharp
public static class LexiconSchema { public const int Version = 1; }

[Flags] public enum ExamTags { None = 0, Zk = 1, Gk = 2, Cet4 = 4, Cet6 = 8, Ky = 16 }

public sealed record WordEntry(
    string Word,                        // 规范化小写，主键
    string Headword,                    // 词条原拼写
    IReadOnlyList<string> PhoneticsUk,  // 0～2 个 IPA，不带斜杠
    IReadOnlyList<string> PhoneticsUs,
    IReadOnlyList<string> Senses,       // 0～3 条
    ExamTags Tags,
    string? Lemma)                      // exchange 的 0: 项，没有或等于 Word 时为 null
{
    public bool IsBasic => (Tags & (ExamTags.Zk | ExamTags.Gk)) != 0;
}

public sealed record PhraseEntry(string Phrase, IReadOnlyList<string> Senses);

public sealed record LookupResult(
    WordEntry Entry,                    // 卡片主体
    string Surface,                     // 规范化后的原文
    string? InflectedFrom,              // 主体不是原文时为 Surface
    IReadOnlyList<string> OwnSenses);   // “原词本身”，没有为空

public sealed record LexicalUnit(int FirstWord, int LastWord, string Text, string Key, LookupResult? Lookup);
// Text：原文（复合词含连字符）；Key：Lookup?.Entry.Word ?? WordNormalizer.Normalize(Text)

public sealed record PhraseMatch(int FirstUnit, int LastUnit, PhraseEntry Phrase);

public sealed record SentenceAnalysis(IReadOnlyList<LexicalUnit> Units, IReadOnlyList<PhraseMatch> Phrases)
{
    public static SentenceAnalysis Empty { get; } = new([], []);
    public int? UnitIndexOfWord(int wordIndex);
    public PhraseMatch? PhraseOf(int unitIndex);   // 覆盖该单元的最长匹配，同长取开始早的
}

public enum ExamMark { None, Cet6, Kaoyan }
public enum ExamLabel { Kaoyan, Cet6, Beyond }

public interface ILexiconStore {
    WordEntry? FindWord(string word);
    string? FindLemma(string form);
    IReadOnlyList<PhraseEntry> FindPhrases(string key);   // 按 Phrase 序数排序（两种实现一致）
}

public interface ILexicon {
    LookupResult? Lookup(string surfaceWord);
    SentenceAnalysis Analyze(IReadOnlyList<TextSegment> segments);
    bool IsBasicWord(string lemma);
}

public sealed class MemoryLexiconStore : ILexiconStore {
    public void AddWord(WordEntry entry);
    public void AddLemma(string form, string lemma);
    public void AddPhrase(string key, PhraseEntry phrase);   // 同一键可加多条
}

public static class WordNormalizer { public static string Normalize(string surface); }

public sealed class StoreLexicon(ILexiconStore store) : ILexicon {
    public string? PhraseKeyOf(string phraseText);   // 单元数不在 2～5，或含字母、空格、'、-、’ 以外的字符时为 null
}

public static class ExamRules {
    public static ExamMark MarkOf(LookupResult? lookup, bool markKaoyan, bool markCet6);
    public static IReadOnlyList<ExamLabel> LabelsOf(WordEntry entry);   // 顺序：Kaoyan、Cet6；或只有 Beyond；基础词为空
}
```

**DictBuilder（T02，`internal`，`InternalsVisibleTo` 给 `CineGloss.DictBuilder.Tests`、`CineGloss.Infrastructure.Tests`）**

```csharp
internal sealed record EcdictRow(string Word, string Phonetic, string Translation, string Tag, string Exchange, int Frq);
internal sealed record DictData(
    IReadOnlyList<WordEntry> Words,
    IReadOnlyDictionary<string, string> Lemmas,              // 反查表
    IReadOnlyList<(string Key, PhraseEntry Phrase)> Phrases);
internal static class EcdictReader { public static IEnumerable<EcdictRow> Read(TextReader reader); }
internal static class BritfoneReader { public static IReadOnlyDictionary<string, IReadOnlyList<string>> Read(TextReader reader); }  // 小写词 → 已转换的 IPA，按文件顺序
internal static class CmudictReader { public static IReadOnlyDictionary<string, IReadOnlyList<string>> Read(TextReader reader); }   // 小写词 → 已转换的 IPA
internal static class DictBuild {
    public static DictData Build(IEnumerable<EcdictRow> ecdict,
        IReadOnlyDictionary<string, IReadOnlyList<string>> britfone,
        IReadOnlyDictionary<string, IReadOnlyList<string>> cmudict);
}
internal static class DictWriter { public static void Write(string path, DictData data); }
internal sealed record CoverageLine(string Set, int Count, double Uk, double Us, double Both);
internal static class CoverageStats { public static IReadOnlyList<CoverageLine> Compute(IReadOnlyList<WordEntry> words); }  // 顺序 basic、cet6、ky
internal readonly record struct Phone(string Symbol, bool IsVowel, int Stress);  // Stress：0 无，1 主，2 次
internal static class Syllabifier { public static string Render(IReadOnlyList<Phone> phones); }
internal static class ArpabetToIpa { public static string Convert(string arpabet); }
internal static class BritfoneToIpa { public static string Convert(string phonemes); }
internal static class EcdictPhonetic { public static string? Convert(string phonetic); }
internal static class UsSpelling { public static IEnumerable<string> Candidates(string word); }
internal static class ReadingOrder { public static IReadOnlyList<string> SortUs(IReadOnlyList<string> us, string? ukFirst); }  // 最多 2 个
```

**Infrastructure（T02）**

```csharp
public sealed class SqliteLexiconStore : ILexiconStore, IDisposable {
    public static SqliteLexiconStore? TryOpen(string path, IAppLog log);   // 打开、校验版本、预热、写日志
}
```

**App.Windows（T02）**

```csharp
internal sealed class LexiconHandle(ILexicon? lexicon, IDisposable? store) : IDisposable {
    public ILexicon? Lexicon { get; }
}
```

**Presentation.Player.Lookup（T03；T04 加 `MarksChanged` 并填 `Marks`）**

```csharp
public readonly record struct WordRef(int CueIndex, int WordIndex);
public sealed record WordSpan(int CueIndex, int FirstWord, int LastWord);
public sealed record LineLookup(SentenceAnalysis Analysis, IReadOnlyList<ExamMark> Marks);   // Marks 按单词序号，长度 = 单词数；T03 全为 None
public sealed record PhraseBox(string Phrase, string Meaning, string ContextText);
public sealed record ContextBox(string Text, bool IsPending);
public sealed record OwnSensesBox(string Word, IReadOnlyList<string> Senses);
public sealed record LookupCard(
    WordSpan Span, string Headword, string? Phonetics, string? InflectionHint,
    IReadOnlyList<ExamLabel> Tags, PhraseBox? Phrase, ContextBox? Context,
    IReadOnlyList<string> Senses, OwnSensesBox? Own, string? Note, bool PausesPlayback);

public static class LookupCardBuilder {
    public static LookupCard Build(int cueIndex, SentenceAnalysis analysis, int unitIndex);
}

public sealed partial class PlayerLookup : ObservableObject, IDisposable {   // Dispose：停计时器、退订设置
    public PlayerLookup(ILexicon? lexicon, ISettingsStore settings, IPlaybackEngine engine, ITimerFactory timers);
    public bool IsAvailable { get; }
    [ObservableProperty] public partial LookupCard? Card { get; private set; }   // 高亮 = Card?.Span
    public bool IsPausedByLookup { get; }
    public LineLookup? ForLine(SubtitleLine line);    // 不可用或 line.Words 为 null 时返回 null
    public event EventHandler? MarksChanged;          // T04 新增（T03 不声明，避免未使用事件的编译警告）
    public void PointerAt(WordRef? word);
    public void PointerOverCard(bool over);
    public void OnLinesChanged(IReadOnlyList<SubtitleLine> lines);
    public void OnPausedChanged(bool paused);
    public void NotifyManualPlayToggle();
    public bool CloseCard();                          // 有卡片时关闭并返回 true
}
```

**Core.Abstractions（T03）**

```csharp
public sealed record LookupSettings {
    public bool MarkKaoyan { get; init; } = true;
    public bool MarkCet6 { get; init; } = true;
    public bool AutoPause { get; init; } = true;
}
// AppSettings 新增：public LookupSettings Lookup { get; init; } = new();
// ControlsAutoHide 新增：public void SetCardOpen(bool value);
// PlayerViewModel 构造函数末尾新增可选参数：PlayerLookup? lookup = null；新增属性 public PlayerLookup? Lookup { get; }
```

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 `m3/lexicon` | Core 查词规则与测试；`CueText.Segment` 修正 | 无 | Core `Lexicon/`、`Subtitles/CueText.cs`；Core.Tests；`tests/Shared/LexiconFixture.cs`；本计划集的 acceptance、record |
| T02 `m3/dict-builder` | DictBuilder、`dict.db` 生成与缓存、打包、`SqliteLexiconStore`、启动时打开 | T01 已合并 | DictBuilder 与其测试；Infrastructure `Lexicon/`；App 的 csproj、`AppServices`、`LexiconHandle`；`scripts/Build-Dict.ps1`、`Build-Package.ps1`；`ci.yml`；slnx |
| T03 `m3/lookup-card` | 悬停查词卡片、自动暂停、“查词”设置组（自动暂停一项） | T02 已合并 | 设置模型；Presentation `Player/Lookup/`、`ControlsAutoHide`、`PlayerViewModel`、`SettingsViewModel`；App 的字幕层、卡片控件、播放页、设置页 |
| T04 `m3/exam-marks` | 考研、六级下划线与两个开关 | T03 已合并 | `PlayerLookup`、`SettingsViewModel`；字幕层、播放页、设置页；architecture 实现标注 |
| T05 收尾 | 用户真机检查、验收、记录摘要、status | T04 已合并、用户给出 U01～U03 结果 | 只改文档，直接提交到 `main` |

## T01：Core 查词规则

**目标与验收：** 实现 architecture-lexicon 第 2～5 节的纯逻辑（roadmap `m3/lexicon`，DIC-02、DIC-03、DIC-04 的规则部分）。验收：
- DIC-02 用例：running、went、cities 的主体为 run、go、city；
- DIC-04 用例：“looked up” 匹配短语 look up，“give in” 匹配 give in；
- “原词本身”、复合词、标点断开短语、考试标签和下划线规则都有 Core 测试；
- 合成台词里的数字不再是单词。

**依赖与已知事实：** main 已含 M2 全部代码。`TextSegment`、`TextSegmentKind`、`CueText.Segment` 在 `Core/Subtitles/CueText.cs`。`CueTextTests.Segment_splits_words_and_line_breaks` 已有，保持通过。

**阅读入口：** architecture-lexicon 第 2～5 节；本计划“共享接口”的 Core.Lexicon；`CueText.cs`；ECDICT 示例见“规划时核实的事实”。

**Files：**

- Create：Core `Lexicon/LexiconTypes.cs`、`ILexiconStore.cs`、`ILexicon.cs`、`MemoryLexiconStore.cs`、`WordNormalizer.cs`、`StoreLexicon.cs`、`InflectionRules.cs`（`internal`）、`SenseRules.cs`（`internal`）、`ExamRules.cs`；`source/tests/Shared/LexiconFixture.cs`；Core.Tests `Lexicon/StoreLexiconLookupTests.cs`、`Lexicon/SentenceAnalysisTests.cs`、`Lexicon/ExamRulesTests.cs`；`docs/tasks/2026-11-28-m3-lookup/acceptance.md`、`record.md`。
- Modify：Core `Subtitles/CueText.cs`；Core.Tests `Subtitles/CueTextTests.cs`（加用例）。`InflectionRules`、`SenseRules` 只经 `StoreLexicon.Lookup` 测试，不加 `InternalsVisibleTo`。
- 允许写入：上述文件；本计划结果行。
- 禁止写入：Infrastructure、Presentation、App、DictBuilder。

**Interfaces：**

- Consumes：`TextSegment`、`TextSegmentKind`、`CueText.Segment`。
- Produces：“共享接口”中 Core.Lexicon 的全部类型。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（PR #28，SHA `ae8f96f`；Core 127 项、Presentation 107 项通过，CI 通过）

### 实施步骤

- [x] **步骤 1：提交规划文档（如未提交）、建分支、建验收与记录文件**

```bash
git switch main && git pull --ff-only
git status --short
```

规划时改动的文档（见“规格依据”）若还在工作区，先自审 diff，显式暂存这些路径，提交 `docs: plan M3 word lookup` 并推送到 `main`。然后 `git switch -c m3/lexicon`。

`acceptance.md`：开头两行（用途：记录 M3 的自动检查、开发者检查与用户真机检查结果，检查步骤见[实施计划](plan/plan.md)；更新日期），一张“自动检查与开发者检查”表（编号、检查、来源、结果、日期、依据），一节“用户真机检查（T05）”。`record.md`：开头两行，一节“规划时的决定”（4～6 条要点，引用[计划的规格依据](plan/plan.md#规格依据)）。

- [x] **步骤 2：写 `LexiconFixture` 和 Core 测试**

`LexiconFixture` 是 `internal static class`，公开三个只读成员 `IReadOnlyList<WordEntry> Words`、`IReadOnlyDictionary<string, string> Lemmas`、`IReadOnlyList<(string Key, PhraseEntry Phrase)> Phrases`，以及 `MemoryLexiconStore Create()`（每次新建，装入这三项）。它不引用 DictBuilder 的类型，所以能编译进所有测试项目。内容（音标不带斜杠；`Tags` 用 `ExamTags` 组合）：

| 词 | 字段 |
| --- | --- |
| run | 英 `rʌn`，美 `rʌn`，`["v. 跑, 奔跑"]`，Zk\|Gk |
| running | `["n. 赛跑, 流出, 运转", "a. 流动的, 跑着的"]`，Gk，lemma run |
| go | `["v. 去, 走"]`，Zk\|Gk |
| went | `["go的过去式"]`，lemma go |
| city | `["n. 城市"]`，Zk\|Gk |
| cities | `["n. 城市（city的复数）"]`，lemma city |
| leave | `["v. 离开"]`，Zk\|Gk |
| left | `["a. 左边的", "leave的过去式和过去分词"]`，Zk\|Gk，lemma leave |
| tune | `["n. 曲调"]`，Gk\|Cet4\|Cet6\|Ky |
| tuned | `["[计] 调谐的"]`，lemma tune |
| look | 英 `lʊk`，`["v. 看"]`，Zk\|Gk |
| looked | `["v. 看, 瞧( look的过去式和过去分词 ); 注意"]`，lemma look |
| be、he、the、way、by、give、in、up、on、come、with、she、word | 各一条释义，Zk\|Gk |
| is | `["be的现在式第三人称", "[计] 加下标次序"]`，lemma be |
| throne | 英 `θrəʊn`，美 `θroʊn`，`["n. 王位"]`，Cet4\|Cet6\|Ky |
| frequency | `["n. 频率"]`，Cet6\|Ky |
| valve | `["n. 阀门"]`，Cet6 |
| transmitter | 美 `trænzˈmɪtər`，`["n. 发射机"]`，None |
| flashlight | `["n. 手电筒"]`，Cet4 |
| read | 英 `riːd`、`red`，`["v. 读"]`，Zk\|Gk |
| well-known | `["a. 众所周知的"]`，Cet4\|Cet6 |
| dragon、carry、stop、hope、box、baby、heading | dragon `["n. 龙"]` Cet4\|Cet6\|Ky；carry、stop、hope、box、baby 各一条 Zk\|Gk；heading `["n. 标题"]`，lemma head；head `["n. 头"]` Zk\|Gk |
| foo | `["n. 测试"]`，lemma bar（没有 bar 词条） |

反查表：ran → run。短语：键 `look up` → (`look up`, `["查阅, 查找"]`)；`give in` → (`give in`, `["屈服"]`)；`give up` → (`give up`, `["放弃"]`)；`come up` → (`come up`, `["出现"]`)；`come up with` → (`come up with`, `["想出"]`)；`by the way` → (`by the way`, `["顺便说"]`)；`leave behind` → 两条 (`leave behind`, `["留下"]`)、(`left behind`, `["落后的"]`)。

`StoreLexiconLookupTests`（`lexicon = new StoreLexicon(LexiconFixture.Create())`）：

| 测试 | 断言 |
| --- | --- |
| `Running_shows_run_with_own_senses` | `Entry.Word == "run"`，`InflectedFrom == "running"`，`OwnSenses` 等于 running 的两条 |
| `Went_and_cities_have_no_own_senses` | went → go、cities → city，`OwnSenses` 为空 |
| `Left_keeps_only_independent_sense` | `OwnSenses == ["a. 左边的"]` |
| `Domain_only_senses_are_not_own` | tuned → tune、is → be，`OwnSenses` 都为空 |
| `Looked_sense_mentioning_lemma_is_dropped` | looked → look，`OwnSenses` 为空 |
| `Reverse_table_resolves_ran` | ran → run，`InflectedFrom == "ran"` |
| `Rules_restore_regular_forms`（Theory） | dragons→dragon、carried→carry、stopping→stop、hoped→hope、boxes→box、babies→baby，`InflectedFrom` 为原文 |
| `Rule_result_must_exist` | `Lookup("xyzzies")` 为 null |
| `Contractions_are_stripped` | `he'll` → he，`InflectedFrom == "he'll"`；`Jon's` 为 null |
| `Case_and_curly_apostrophe_are_normalized` | `He’ll` → he，`Surface == "he'll"` |
| `Missing_lemma_entry_keeps_word` | foo → `Entry.Word == "foo"`，`InflectedFrom` 为 null |
| `Basic_word_check_uses_tags` | `IsBasicWord("tune")` 为真，`IsBasicWord("throne")` 为假，`IsBasicWord("nope")` 为假 |

`SentenceAnalysisTests`（输入用 `CueText.Segment(text)`）：

| 测试 | 断言 |
| --- | --- |
| `Units_follow_word_order` | `"Look up, he said."` → 4 个单元，`said` 的 `Lookup` 为 null、`Key == "said"` |
| `Inflected_phrase_matches` | `"She looked up the word"` → 一个匹配，单元 1～2，`Phrase.Phrase == "look up"` |
| `Longest_phrase_wins` | `"come up with it"` → 匹配单元 0～2，`come up with` |
| `Punctuation_breaks_phrase` | `"Look. Up there"` → 无匹配 |
| `Line_break_keeps_phrase` | `"look\nup"` → 匹配 look up |
| `Exact_text_preferred_for_shared_key` | `"left behind"` → `left behind`；`"leave behind"` → `leave behind` |
| `Dictionary_compound_is_one_unit` | `"a well-known man"` → 单元 1 的 `FirstWord == 1`、`LastWord == 2`；`UnitIndexOfWord(1) == UnitIndexOfWord(2)` |
| `Unknown_compound_splits` | `"run-tune"` → 2 个单元 |
| `PhraseOf_prefers_longest_then_earliest` | `"come up with"` 中单元 1 的 `PhraseOf` 是 `come up with` |
| `PhraseKeyOf_uses_runtime_rules` | `PhraseKeyOf("looked up") == "look up"`；`PhraseKeyOf("left behind") == "leave behind"`；`PhraseKeyOf("look") == null`；`PhraseKeyOf("a b c d e f") == null`；`PhraseKeyOf("x 2 y") == null`；`PhraseKeyOf("A.D. 2000") == null` |

`ExamRulesTests`（`Lookup` 结果作输入）：

| 测试 | 断言 |
| --- | --- |
| `Basic_word_has_no_mark_or_label` | tune → `MarkOf == None`，`LabelsOf` 为空 |
| `Kaoyan_wins_over_cet6` | frequency、throne → `Kaoyan`；标签 `[Kaoyan, Cet6]` |
| `Falls_back_to_cet6_when_kaoyan_off` | throne、`markKaoyan: false` → `Cet6` |
| `Both_off_gives_none` | throne → `None` |
| `Cet6_only_word` | valve → `Cet6`，标签 `[Cet6]` |
| `Beyond_when_no_exam_tag` | transmitter → 标签 `[Beyond]`；flashlight（只有 cet4）→ 标签为空、`MarkOf == None` |
| `Unrecorded_has_no_mark` | `MarkOf(null, true, true) == None` |

`CueTextTests.Segment_treats_digit_chunks_as_other`：`"Room 101 at 4th"` → `Word "Room"`、`Other " 101 "`、`Word "at"`、`Other " 4th"`。

- [x] **步骤 3：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet build source/tests/CineGloss.Core.Tests -c Debug
```

预期：编译失败，缺少 `CineGloss.Core.Lexicon` 的类型；`CueText` 新用例尚未运行。

- [x] **步骤 4：实现 Core.Lexicon 与 `CueText` 修改**

- `StoreLexicon.Lookup` 按 architecture-lexicon 第 3 节的 5 步；第 1 步的“原词本身”由 `SenseRules.Own(WordEntry surface, string lemma)` 过滤（去掉含 `<lemma>的` 的行和以 `[` 开头的行，比较不区分大小写）。
- `InflectionRules.Candidates(string w)` 按第 3 节第 3 步的顺序产生候选；“去掉重复的末辅音”只在去掉后缀后的最后两个字母是同一辅音时生效。
- `Analyze`：先按第 2 节组复合词（两个 `Word` 段之间正好是一个内容为 `-` 的 `Other` 段），整组用 `-` 连接后 `Lookup` 有结果就合成一个单元；再按第 4 节匹配短语，相邻单元之间的段只含空白或换行时才可相连。
- `PhraseKeyOf`：先查字符（只允许字母、空格、`'`、`’`、`-`），再 `Analyze(CueText.Segment(text))`，单元数为 2～5 时用空格连接各单元 `Key`。
- `CueText.Segment`：含数字的匹配归为 `Other`，与前后相邻的 `Other` 合并。

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
```

预期：全部通过（Presentation 用到 `CueText.Segment`，确认 M2 测试不受影响）。

- [x] **步骤 5：登记、自审、开 PR、合并**

acceptance 登记 A01：T01 Core 测试通过（数量和 CI 链接）。提交 `feat: add word lookup rules (T01)`，PR 同名，按合并条件合并。

- [x] **步骤 6：填写结果并继续 T02**

## T02：词典生成、分发与读取

**目标与验收：** DictBuilder 生成 `dict.db`（architecture-lexicon 第 7 节）；脚本、CI 缓存和打包都带上它；`SqliteLexiconStore` 读取；应用启动时打开并记日志（roadmap `m3/dict-builder`，DIC-01 的离线和许可部分、NFR-03 的查询部分、C-04）。验收：
- DictBuilder.Tests 覆盖音标、重音位置、拼写规则、读取、合并、写库；
- 全量统计：cet6 和 ky 词集的英音、美音各 ≥ 99.0%，两项都有 cet6 ≥ 98.5%、ky ≥ 99.0%（T15 实测 98.9%、99.5%）；
- 200 词音标抽查结论写进记录；
- 完整词典上：DIC-02、DIC-04 用例通过，单次 `Lookup` 平均 < 1 ms，一句 `Analyze` 平均 < 10 ms；
- 真实片源统计写进记录；
- CI 日志有 `dict.db` 大小，第二次运行命中缓存；`package-smoke` 通过。

**依赖与已知事实：** T01 已合并。`tmp/deps/` 已有三份数据。ECDICT、Britfone、CMUdict 的格式见“规划时核实的事实”。`THIRD-PARTY-NOTICES.md` 已列出三份数据，本任务不改。

**阅读入口：** architecture-lexicon 第 7 节（表结构、选取规则、音标、拼写、生成与读取）；architecture.md 第 6 节；`scripts/Get-Deps.ps1`、`scripts/Build-Package.ps1`、`.github/workflows/ci.yml`；App csproj 的 libmpv 复制项；`Infrastructure/Storage/SqliteDatabase.cs`（连接写法）；T15 研究 `E:\watch\docs\tasks\2026-11-27-tech-selection\research\T15-phonetics.md` 的“10 个检查词”表。

**Files：**

- Create：
  - DictBuilder：`Sources/CsvReader.cs`、`Sources/EcdictReader.cs`、`Sources/BritfoneReader.cs`、`Sources/CmudictReader.cs`、`Phonetics/Phone.cs`、`Phonetics/Syllabifier.cs`、`Phonetics/ArpabetToIpa.cs`、`Phonetics/BritfoneToIpa.cs`、`Phonetics/EcdictPhonetic.cs`、`Phonetics/UsSpelling.cs`、`Phonetics/ReadingOrder.cs`、`Build/DictData.cs`、`Build/DictBuild.cs`、`Build/DictWriter.cs`、`Build/CoverageStats.cs`、`Build/PhoneticSample.cs`；
  - 测试项目 `source/tests/CineGloss.DictBuilder.Tests/`（csproj 引用 xunit.v3 和 DictBuilder），测试 `Phonetics/ArpabetToIpaTests.cs`、`Phonetics/BritfoneToIpaTests.cs`、`Phonetics/EcdictPhoneticTests.cs`、`Phonetics/UsSpellingTests.cs`、`Phonetics/ReadingOrderTests.cs`、`Sources/EcdictReaderTests.cs`、`Sources/PronunciationReaderTests.cs`、`Build/DictBuildTests.cs`、`Build/DictWriterTests.cs`、`Build/CoverageStatsTests.cs`；
  - Infrastructure：`Lexicon/SqliteLexiconStore.cs`；测试 `Lexicon/SqliteLexiconStoreTests.cs`、`Lexicon/FullDictionaryTests.cs`（显式）；
  - App：`LexiconHandle.cs`；
  - `scripts/Build-Dict.ps1`。
- Modify：DictBuilder `Program.cs`、csproj；Infrastructure.Tests csproj（引用 DictBuilder）；App csproj（复制 `dict.db`）、`AppServices.cs`；`source/CineGloss.slnx`；`scripts/Build-Package.ps1`；`.github/workflows/ci.yml`；architecture.md 第 6 节、architecture-lexicon 7.5（实测后的数值）。
- 允许写入：上述文件；acceptance、record、本计划结果行；`tmp/m3-t02/`。
- 禁止写入：Presentation 和 App 的界面；`package-smoke.yml`；仓库里的任何 `dict.db`。

**Interfaces：**

- Consumes：T01 的 Core.Lexicon。
- Produces：DictBuilder 的 `DictWriter`、`DictData`（测试夹具用）；`SqliteLexiconStore.TryOpen`；`LexiconHandle`（DI 单例）。

**失败与回滚：**
- 本地代码问题修复后重跑本任务检查。
- 测试项目引用 DictBuilder（可执行项目）编译报错时，在两个测试 csproj 的 `ProjectReference` 上加 `ReferenceOutputAssembly="true"`；仍不行时把 `DictWriter`、`DictData` 移到 DictBuilder 内独立的 `Build/` 命名空间并保持 `internal`，测试改为通过进程调用 DictBuilder 生成夹具库，在 record 写明。
- 覆盖率低于验收阈值：先查抽查样本找原因并修规则；修完仍差不到 0.5 个百分点的，照实记“失败”和数值，继续后续任务，T05 交用户决定。
- CI 首次生成超过 20 分钟：在 record 记录耗时，照常合并（缓存命中后不再生成）；超过 30 分钟导致超时，改为在 CI 里给生成步骤单独设 `timeout-minutes: 40` 并把作业超时调到 60。

**结果：** 已完成（PR #29，SHA `a2c89e4`；DictBuilder 69 项、Infrastructure 104 项及 4 项全量显式测试通过，CI 首次生成 37 秒、二次命中 `dict: cached`，`package-smoke` 通过）

### 实施步骤

- [x] **步骤 1：建分支 `m3/dict-builder`，建测试项目并写音标测试**

测试项目随第一批测试建立，加入 slnx 的 `/tests/` 文件夹。

`ArpabetToIpaTests.Converts_check_words`（Theory，输入 → 期望）：
- `W AO1 T ER0` → `ˈwɔːtər`；
- `G ER0 AA1 ZH` → `ɡəˈrɑːʒ`；
- `T AH0 M EY1 T OW2` → `təˈmeɪtoʊ`（末音节次重音去掉）；
- `V AY1 T AH0 M AH0 N` → `ˈvaɪtəmən`；
- `R UW1 T` → `ruːt`（单音节不标重音）；
- `IY1 DH ER0` → `ˈiːðər`；
- `P R AY1 V AH0 S IY0` → `ˈpraɪvəsi`；
- `D EY1 T AH0` → `ˈdeɪtə`；
- `AE0 D V ER1 T AH0 Z M AH0 N T` → `ædˈvɜːrtəzmənt`；
- `S K EH1 JH UW0 L` → `ˈskedʒul`；
- `K AH0 M P Y UW1 T ER0` → `kəmˈpjuːtər`。

`BritfoneToIpaTests.Converts_britfone`：
- `w ˈɔː t ə` → `ˈwɔːtə`；
- `ʃ ˈɛ dʒ uː l` → `ˈʃedʒuːl`；
- `s k ˈɛ dʒ uː l` → `ˈskedʒuːl`；
- `t ə m ˈɑː t ˌəʊ` → `təˈmɑːtəʊ`；
- `g ˈæ ɹ ɑː ʒ` → `ˈɡærɑːʒ`；
- `ɹ ˈiː d` → `riːd`；
- `b ˈɐ t ə` → `ˈbʌtə`；
- `h ˈɛə` → `heə`；
- `w ˈɔː t ə m ˌɛ l ə n` → `ˈwɔːtəˌmelən`。

`EcdictPhoneticTests.Converts_old_notation`：
- `'vaitәmin` → `ˈvaɪtəmɪn`；
- `'wɔ:tə` → `ˈwɔːtə`；
- `hʊd` → `hʊd`（已是现代写法）；
- `kəu; kə` → `kəʊ`；
- `,skrɑ:vən'hɑ:ɡə` → `ˌskrɑːvənˈhɑːɡə`；
- `'leibə` → `ˈleɪbə`；
- 空串 → null。

`UsSpellingTests.Candidates_include_us_spelling`（Theory，原词 → 候选中应包含）：
- flavour → flavor；labourer → laborer；favourable → favorable；
- organise → organize；organisation → organization；analyse → analyze；
- litre → liter；offence → offense；catalogue → catalog；
- travelled → traveled；appal → appall；anaemia → anemia；foetus → fetus；
- programme → program；mould → mold；
- gaol → jail；grey → gray；tyre → tire。

`UsSpellingTests.Plain_word_has_no_candidates`：`water` 没有候选。

`ReadingOrderTests`：
- `Sorts_by_similarity_to_uk`：`SortUs(["red", "riːd"], "riːd")` → `["riːd", "red"]`；
- `Keeps_order_without_uk`；
- `Keeps_order_on_tie`；
- `Takes_at_most_two`：三个读音只留两个。

- [x] **步骤 2：实现音标与拼写，运行测试通过**

- `Syllabifier.Render` 按 architecture-lexicon 7.3 的“重音位置”：遍历元音，给有重音的元音找首辅音丛，在其前插入 `ˈ`/`ˌ`；只有一个元音时不插；最后一个元音带次重音时不插。
- `ArpabetToIpa`：先把 ARPAbet 映射成 `Phone` 序列，再交给 `Syllabifier`。`ER0` 后紧跟重读元音时拆成 `ə` 加辅音 `r`。
- `BritfoneToIpa`：以空格分隔音素，重音符从音素开头剥离成 `Stress`，按 7.3 换符号后交给 `Syllabifier`。
- `EcdictPhonetic`：按 7.3“英音补缺”的顺序做字符串替换，不重新划分音节。
- `UsSpelling.Candidates`：按 7.4 的顺序逐条产生候选，不与原词相同、不重复。

```bash
dotnet build source/tests/CineGloss.DictBuilder.Tests -c Debug
dotnet test --project source/tests/CineGloss.DictBuilder.Tests -c Debug --no-build
```

预期：先编译失败（缺少类型），实现后全部通过。

- [x] **步骤 3：写读取、合并、写库测试**

`EcdictReaderTests`（字符串输入）：
- `Reads_quoted_fields`：带逗号、引号转义的 `translation` 读成一整段；
- `Reads_frq_and_exchange`。

`PronunciationReaderTests`：
- Britfone：`WATER, w ˈɔː t ə`、`READ(1), ɹ ˈiː d`、`READ(2), ɹ ˈɛ d` → `water: [ˈwɔːtə]`，`read: [riːd, red]`；
- CMUdict：`read R EH1 D`、`read(2) R IY1 D`、`aalborg AO1 L B AO0 R G # place, danish` → `read: [red, riːd]`，`aalborg` 读音里没有 `#`。

`DictBuildTests`（小输入）：

| 测试 | 断言 |
| --- | --- |
| `Senses_skip_network_lines_and_keep_three` | `translation` 为 `n. 甲\n[网络] 乙\nv. 丙\na. 丁\nad. 戊`（字面 `\n`）→ `["n. 甲", "v. 丙", "a. 丁"]` |
| `Entries_without_chinese_are_dropped` | 只有英文的条目不出现 |
| `Lowercase_entry_wins_case_duplicates` | `May`、`may` 两行 → 一条 `word == "may"`、`Headword == "may"`；只有 `London` → `word == "london"`、`Headword == "London"` |
| `Tags_and_lemma_are_parsed` | `tag = "zk gk cet4 cet6 ky toefl"` → 五个位；`exchange = "0:go/1:p"` → `Lemma == "go"`；`0:` 等于本词时为 null |
| `Reverse_lemmas_only_for_forms_without_entry` | run 的 `exchange` 有 `p:ran/i:running`，running 有自己的词条 → 反查表只有 ran → run |
| `Reverse_lemma_conflict_prefers_frequent_lemma` | 两个原形都列出同一变形 → 取 `frq` 较小且非 0 的 |
| `Phrases_need_two_to_five_plain_words` | `look up`、`come up with` 收；`a b c d e f`、`A.D. 2000`、只有英文释义的短语不收 |
| `Phrase_keys_use_runtime_rules` | 词条有 left（`0:leave`）和 leave，短语 `left behind` → 键 `leave behind`；与 `new StoreLexicon(由同一批词条建的 MemoryLexiconStore).PhraseKeyOf("left behind")` 相同 |
| `Uk_prefers_britfone_then_ecdict` | water 在 Britfone 里 → 用 Britfone；只有 ECDICT `'vaitәmin` → `ˈvaɪtəmɪn` |
| `Us_falls_back_to_us_spelling` | CMUdict 只有 flavor → flavour 的美音为 flavor 的读音 |
| `Us_readings_sorted_and_capped` | read 的英音 `riːd`，CMUdict 三个读音 → 美音 2 个，第一个 `riːd` |

`DictWriterTests.Writes_schema_and_rows`：写到临时目录，用 `SqliteConnection` 读回：`PRAGMA user_version == 1`；三张表存在；`phonetic_uk` 为 `riːd|red`；`senses` 用换行分隔；`tags` 为整数位。

`CoverageStatsTests.Counts_sets`：3 个词条（basic 有英美、cet6 只有英、ky 都没有）→ 各行的 `Count`、`Uk`、`Us`、`Both`。

- [x] **步骤 4：实现读取、合并、写库，运行测试通过**

- `CsvReader`：按 RFC 4180 读（逗号分隔，双引号包字段，`""` 转义），字段内的换行照常处理；第一行为表头，按列名取 `word`、`phonetic`、`translation`、`tag`、`exchange`、`frq`。
- `DictBuild.Build` 的顺序：
  1. 过滤与分流（7.2）；
  2. 建 `word` 条目（不含音标）和反查表；
  3. 用这些条目和反查表建 `MemoryLexiconStore`，用 `StoreLexicon.PhraseKeyOf` 算短语键；
  4. 填音标（7.3）。
- `DictWriter.Write`：写到 `<path>`（已存在先删），一个事务批量插入，建表后设 `PRAGMA user_version = LexiconSchema.Version`，最后 `VACUUM`。
- `Program.cs`：解析参数、读三份文件（UTF-8）、`Build`、`Write`、输出摘要，指定 `--sample` 时写抽查样本（`PhoneticSample`）。

```bash
dotnet test --project source/tests/CineGloss.DictBuilder.Tests -c Debug
```

预期：全部通过。

- [x] **步骤 5：写 `Build-Dict.ps1`，生成全量词典**

`Build-Dict.ps1` 的参数为 `[string] $DepsDir = $env:CINEGLOSS_DEPS_DIR`（空时用 `<仓库>/tmp/deps`）和 `[switch] $Force`。流程：
1. 运行 `Get-Deps.ps1 -Purpose data -OutDir $DepsDir`；
2. 按“规划时补定的细节”计算输入哈希，与 `<DepsDir>/dict/.inputs` 相同且 `dict.db` 存在、没有 `-Force` 时输出 `dict: cached`；
3. 否则运行 `dotnet run --project source/CineGloss.DictBuilder -c Release -- …`，输出到 `dict.db.part`，成功后改名为 `dict.db` 并写 `.inputs`；失败时删除 `.part` 并以非 0 退出；
4. 最后输出 `dict.db bytes=<n>`。

```bash
mkdir -p tmp/m3-t02
pwsh -NoProfile -File scripts/Build-Dict.ps1 2>&1 | tee tmp/m3-t02/build-dict.log
pwsh -NoProfile -File scripts/Build-Dict.ps1 2>&1 | tail -2
```

预期：第一次有 `dict.words=`、三行 `dict.coverage`、`dict.db bytes=`；第二次输出 `dict: cached`。把覆盖率和文件大小、生成耗时写进 record。

- [x] **步骤 6：音标抽查**

```bash
dotnet run --project source/CineGloss.DictBuilder -c Release -- --ecdict tmp/deps/ecdict/ecdict.csv --britfone tmp/deps/britfone/britfone.main.3.0.1.csv --cmudict tmp/deps/cmudict/cmudict.dict --out tmp/m3-t02/sample.db --sample 200 --sample-out tmp/m3-t02/phonetics-sample.txt
```

逐行对照常见词典的记音，按类别记下问题（重音位置、弱读元音、旧式记号残留、英美混用）。有系统性问题的（同一原因影响 5 个以上），在 `Phonetics/` 里加规则和对应测试，重跑步骤 2、5；个别问题只记录。record 写：抽查结论、改了哪些规则、剩下的个别问题。另从样本里取前 20 行写进 `tmp/m3-t02/phonetics-sample-20.txt`，供 T05 U02。

- [x] **步骤 7：写 Infrastructure 测试**

`SqliteLexiconStoreTests`（用 `DictWriter.Write(path, new DictData(LexiconFixture.Words, LexiconFixture.Lemmas, LexiconFixture.Phrases))` 把夹具内容写成临时库）：

| 测试 | 断言 |
| --- | --- |
| `Reads_words_lemmas_and_phrases` | `FindWord("read")` 的两个英音、`Tags`、`Lemma`；`FindLemma("ran") == "run"`；`FindPhrases("leave behind")` 两条，依次为 `leave behind`、`left behind` |
| `Lookup_works_over_sqlite` | `new StoreLexicon(store).Lookup("running").Entry.Word == "run"` |
| `Missing_file_returns_null_and_logs` | 不存在的路径 → null；日志 `lexicon.missing reason=file` |
| `Version_mismatch_returns_null` | 把 `user_version` 改成 2 → null；`reason=version` |
| `Opened_event_is_logged` | 正常打开 → 日志 `lexicon.opened ms=` |

`FullDictionaryTests`（显式，`[Fact(Explicit = true)]`，库路径为 `<依赖目录>/dict/dict.db`）：
- `Acceptance_words_resolve`：running、went、cities → run、go、city；`Analyze("I want to look up a word")` 有短语 look up；`Analyze("Don't give in now")` 有 give in；
- `Lookup_and_analyze_are_fast`：预热后对一组固定的 2,000 个词（库里 `word` 按主键排序取 `OFFSET 50000` 起的 1,000 个，加 1,000 个由它们加 `s`、`ed`、`ing` 得到的形式）各 `Lookup` 一次，平均 < 1 ms；对 `scripts/samples/dialogue.txt` 的 20 行（去掉行首 `!`，`|` 换成换行，与样片生成脚本一致）各 `Analyze` 50 次，平均 < 10 ms。把两个平均值输出到测试日志；
- `Sample_dialogue_dump`：对 20 行台词逐句 `Analyze`，每个单元输出一行 `<条目>\t<单元原文>\t<主体词>\t<提示>\t<标签>\t<下划线类别>\t<所属短语>` 到 `tmp/m3-t02/sample-lookup.txt`（T03、T04 截图检查对照用）；
- `Real_subtitle_stats`：需要 `CINEGLOSS_REAL_MKV`。用 `LocalSubtitleSourceFactory` 和 `SubtitleTrackScorer` 选出的英文轨读条目，逐句 `Analyze`，输出到 `tmp/m3-t02/real-stats.txt`：条目数、单词数、查到的比例、未收录单元数、短语匹配数、命中最多的 30 个短语及次数。只输出数字和词典里的短语文字。

- [x] **步骤 8：实现 `SqliteLexiconStore`，运行测试通过**

- 连接串 `Data Source=<path>;Mode=ReadOnly;Pooling=False`；打开后读 `PRAGMA user_version`，与 `LexiconSchema.Version` 不同就关闭并返回 null。
- 三条查询各预编译一个 `SqliteCommand` 加参数，重复使用；短语查询带 `ORDER BY phrase`。`phonetic_*` 按 `|` 拆分（空字段为空列表），`senses` 按换行拆分。
- 预热：查 `the`、`be`、`you`、`look`、`running` 等 50 个固定常用词和 `FindPhrases("look up")`。打开加预热的耗时写进 `lexicon.opened ms=`。
- 文件不存在为 `reason=file`，版本不符为 `reason=version`，`SqliteException` 为 `reason=error`。

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
source/tests/CineGloss.Infrastructure.Tests/bin/Debug/net10.0/CineGloss.Infrastructure.Tests.exe --explicit only --filter-class "*FullDictionaryTests"
```

预期：非显式测试全部通过；显式测试 4 项在本机通过（`Real_subtitle_stats` 需先设 `CINEGLOSS_REAL_MKV`）。M2 用同样的写法跑过显式测试；若 `--explicit`、`--filter-class` 不被接受，先运行同一 exe 的 `--help`，按 xunit v3 列出的选项改写后照跑。

- [x] **步骤 9：记录完整词典的实测**

record 写：两个平均耗时；验收用例结果；真实片源统计的数字和前 30 个短语（标出“to be”“you know”这类常见短语有几个）。acceptance 登记：A02 DictBuilder 测试、A03 覆盖率、A04 音标抽查、A05 完整词典验收用例与耗时、A06 真实片源统计。

- [x] **步骤 10：接入应用和打包**

- App csproj：`<None Include="$(DepsDir)dict\dict.db" Link="dict.db" CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" Visible="false" Condition="Exists('$(DepsDir)dict\dict.db')" />`。
- `LexiconHandle`：持有 `StoreLexicon`（store 为 null 时 `Lexicon` 为 null）和 store；`Dispose` 释放 store。
- `AppServices`：注册单例 `LexiconHandle`，工厂里调用 `SqliteLexiconStore.TryOpen(Path.Combine(AppContext.BaseDirectory, "dict.db"), log)`。在 `App` 启动时解析一次这个单例，让打开和预热发生在启动阶段。
- `Build-Package.ps1`：在 `dotnet publish` 前运行 `Build-Dict.ps1 -DepsDir $depsDir`；发布后检查的文件加 `dict.db`。
- `ci.yml`：在“Generate test samples”之后、“Build”之前加三步：缓存 `tmp/deps/ecdict`、`tmp/deps/britfone`、`tmp/deps/cmudict`（键 `deps-data-${{ hashFiles('scripts/deps.lock.json') }}`）；缓存 `tmp/deps/dict`（键 `dict-` 加“规划时补定的细节”里那组文件的 `hashFiles`）；运行 `./scripts/Build-Dict.ps1`（`shell: pwsh`）。

```bash
dotnet build source/CineGloss.slnx -c Debug
ls source/CineGloss.App.Windows/bin/Debug/net10.0-windows10.0.19041.0/win-x64/dict.db
```

预期：构建通过，输出目录有 `dict.db`。

- [x] **步骤 11：应用启动检查**

1. `CINEGLOSS_DATA_DIR=tmp/appdata-m3-t02`，用 `Start-App.ps1`（后台）启动，等 5 秒后结束进程；当天日志里有 `lexicon.opened ms=<n>`。
2. 删掉 Debug 输出目录里的 `dict.db`，再启动一次：日志里有 `lexicon.missing reason=file`，应用照常进入首页；用 `Start-App.ps1 -File tmp/samples/sample.mkv` 打开样片，5 秒内能播放。
3. 重新 `dotnet build` 恢复 `dict.db`。

acceptance 登记 A07：启动日志与缺词典时照常播放。

- [x] **步骤 12：文档、自审、开 PR、合并**

- architecture.md 第 6 节“词典数据”一项删掉括号里的“目标规则，M3 实现”；architecture-lexicon 7.5 写入实测的文件大小和 CI 首次生成耗时。
- 提交 `feat: build and ship the offline dictionary (T02)`，开 PR。
- 等 `ci` 和 `package-smoke` 都通过。CI 日志里要有 `dict.db bytes=`；对同一 PR 再推一次只改 record 的提交（或在 Actions 里重跑），确认生成步骤输出 `dict: cached`，把首次耗时写进 record。
- acceptance 登记 A08：CI 词典大小、缓存命中、`package-smoke` 通过。按合并条件合并。

- [x] **步骤 13：填写结果并继续 T03**

## T03：查词卡片

**目标与验收：** 鼠标查词（roadmap `m3/lookup-card`，DIC-01、DIC-02、DIC-04、DIC-05，UX-DIC-01、03～05、07～09，NFR-03）。验收：
- 悬停计时、卡片内容、自动暂停、关闭条件、返回顺序有 Presentation 测试；
- 合成样片和真实片源截图检查通过；
- `lookup.card ms` 都不超过 100；
- 设置“查词时自动暂停”可以关掉。

**依赖与已知事实：** T02 已合并，`LexiconHandle` 已注册。`tmp/m3-t02/sample-lookup.txt` 是合成台词每个单元的期望结果（不存在时先跑 T02 的 `Sample_dialogue_dump`）。M3 还没有译文，“本句中”一律是待生成。

**阅读入口：** product-design-player 第 4 节；本计划“规格依据”里的悬停计时、命中、卡片关闭、自动暂停、控制栏、卡片位置、卡片样式、卡片文字、卡片内容顺序、高亮、缺词典、分析缓存；architecture-player 3.5；`SubtitleOverlay.xaml(.cs)`、`PlayerPage.xaml(.cs)`（`StartIfReady`、`OnPointerActivity`、`UpdateVisibility`、`Back`）、`PlayerViewModel`、`ControlsAutoHide`、`SettingsPage`。

**Files：**

- Create：Presentation `Player/Lookup/LookupCard.cs`（`WordRef`、`WordSpan`、`LineLookup`、`PhraseBox`、`ContextBox`、`OwnSensesBox`、`LookupCard`）、`Player/Lookup/LookupCardBuilder.cs`、`Player/Lookup/PlayerLookup.cs`；App `Controls/LookupCardView.xaml(.cs)`；测试 Presentation `Player/LookupCardBuilderTests.cs`、`Player/PlayerLookupTests.cs`、`Player/PlayerViewModelLookupTests.cs`。
- Modify：Core `Abstractions/AppSettings.cs`；Infrastructure `Storage/JsonSettingsStore.cs`；Presentation `Player/ControlsAutoHide.cs`、`Player/PlayerViewModel.cs`、`Settings/SettingsViewModel.cs`；App `Controls/SubtitleOverlay.xaml(.cs)`、`Pages/PlayerPage.xaml(.cs)`、`Pages/SettingsPage.xaml(.cs)`；测试 Infrastructure `Storage/JsonSettingsStoreTests.cs`、Presentation `Settings/SettingsViewModelTests.cs`、`Player/ControlsAutoHideTests.cs`（如已有则加用例）；architecture-player 第 3 节开头标注（3.5 已实现，下划线除外）。
- 允许写入：上述文件；acceptance、record、本计划结果行；`tmp/m3-t03/`、`tmp/appdata-m3-t03*`。
- 禁止写入：下划线和两个考试开关（T04）；手柄光标（M5）；Core.Lexicon 的规则（发现问题时在 record 记下，另开修复任务）。

**Interfaces：**

- Consumes：T01 的 `ILexicon`、`SentenceAnalysis`、`ExamRules.LabelsOf`；T02 的 `LexiconHandle`；M2 的 `SubtitleLine`、`PlayerSubtitles.CurrentLines`。
- Produces：“共享接口”中 Presentation.Player.Lookup 和 Core.Abstractions 的成员（`MarksChanged` 除外；`Marks` 全为 `None`）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。`TextPointer.GetCharacterRect` 在 `ContentEnd` 取不到右边缘（宽度为 0 且等于左边缘）时，改为对每个单词单独测量：在同样字体的离屏 `TextBlock` 里量出单词宽度，从左边缘加宽度，在 record 写明。

**结果：** 已完成（[PR #30](https://github.com/junhao68777-glitch/cine-gloss/pull/30)，SHA `c71fecf`）。自动测试、样片和真实片源验收及 CI 通过。5 次开卡耗时最大 27 ms，中位数 9 ms。

### 实施步骤

- [x] **步骤 1：建分支 `m3/lookup-card`，写卡片组装测试**

`LookupCardBuilderTests`（`StoreLexicon(LexiconFixture.Create())` 分析句子，再 `Build`）：

| 测试 | 句子 / 单元 | 期望 |
| --- | --- | --- |
| `Inflected_basic_word` | `"She is running"` / running | `Headword == "run"`；`Phonetics == "英 /rʌn/  美 /rʌn/"`；`InflectionHint == "running → run（词形还原）"`；`Tags` 为空；`Context` 为 null；`Note == "基础词：不生成本句释义"`；`Own.Word == "running"` 且两条；`PausesPlayback` 为真 |
| `Exam_word` | `"The throne"` / throne | `Tags == [Kaoyan, Cet6]`；`Context == new ContextBox("翻译这一句后生成", true)`；`Note` 为 null；`Phonetics == "英 /θrəʊn/  美 /θroʊn/"` |
| `Beyond_word_with_us_only` | `"A transmitter"` / transmitter | `Tags == [Beyond]`；`Phonetics == "美 /trænzˈmɪtər/"` |
| `Two_uk_readings` | `"Read it"` / read | `Phonetics == "英 /riːd/、/red/"` |
| `No_phonetics` | `"A valve"` / valve | `Phonetics` 为 null |
| `Phrase_member` | `"She looked up the word"` / looked | `Phrase == new PhraseBox("look up", "查阅, 查找", "翻译这一句后生成")`；`Headword == "look"`；`Note` 为基础词注记 |
| `Unrecorded_word` | `"Winterfell is cold"` / Winterfell | `Headword == "Winterfell"`；`Note == "词典未收录"`；`Context` 待生成；`Senses`、`Tags` 为空；`Phonetics`、`InflectionHint`、`Own` 为 null；`PausesPlayback` 为假 |
| `Compound_card` | `"a well-known man"` / 单元 1 | `Headword == "well-known"`；`Span == new WordSpan(cue, 1, 2)`；`Tags == [Cet6]` |

- [x] **步骤 2：写 `PlayerLookup` 测试**

用 `ManualTimerFactory`、`FakePlaybackEngine`、`MemorySettings`、`StoreLexicon(LexiconFixture.Create())`；行由 `SubtitleLinePresenter.Present` 生成：条目 0 `"She looked up the word"`，条目 1 `"The throne"`，条目 2 `"a well-known man"`，条目 3 `"Winterfell is cold"`。每个测试先 `OnLinesChanged([条目 0 的行])`、`OnPausedChanged(false)`。

| 测试 | 断言 |
| --- | --- |
| `Opens_after_200ms` | `PointerAt((0,1))`，推进 199 ms → `Card` 为 null；再推进 1 ms → `Card.Headword == "look"`、`Span == (0,1,1)` |
| `Gap_closes_after_250ms` | 打开后 `PointerAt(null)`，249 ms 仍开着，250 ms 关闭 |
| `Returning_cancels_close` | 打开后 `PointerAt(null)`，100 ms 时回到 `(0,1)`，再推进 1 s 仍开着 |
| `Pointer_over_card_keeps_open` | 打开后 `PointerAt(null)`、`PointerOverCard(true)`，推进 1 s 仍开着；`PointerOverCard(false)` 后 250 ms 关闭 |
| `Moving_to_other_word_replaces_card` | 打开后 `PointerAt((0,4))`（word），200 ms 时 `Card.Headword == "word"` |
| `Compound_parts_do_not_restart` | 条目 2：`PointerAt((2,1))` 推进 150 ms，`PointerAt((2,2))` 再推进 50 ms → 卡片打开、`Span == (2,1,2)` |
| `Auto_pause_and_resume` | 打开 → `Calls` 末尾 `(SetPaused, true)`，`IsPausedByLookup` 为真；关闭 → `(SetPaused, false)` |
| `Already_paused_stays_paused` | `OnPausedChanged(true)` 后打开、关闭 → 没有 `SetPaused` 调用 |
| `Manual_toggle_cancels_resume` | 打开后 `NotifyManualPlayToggle()`，关闭 → 没有 `(SetPaused, false)` |
| `Close_resumes_only_after_lookup_pause` | 打开（查词暂停）后换到另一张卡片再关闭 → 只有一次 `(SetPaused, false)` |
| `Auto_pause_setting_off` | 设置 `AutoPause = false` → 打开、关闭都没有 `SetPaused` |
| `Unrecorded_card_does_not_pause` | 条目 3 的 Winterfell → 卡片打开，没有 `SetPaused` |
| `Line_change_closes_and_resumes` | 打开（查词暂停）后 `OnLinesChanged([条目 1 的行])` → 立即关闭，并 `(SetPaused, false)` |
| `Lines_without_words_close` | 打开后换成 `Words` 为 null 的行 → 关闭 |
| `Close_card_reports_result` | 打开后 `CloseCard()` 为真并关闭；再调用为假 |
| `Unavailable_lexicon_ignores_pointer` | `lexicon` 为 null → `IsAvailable` 为假，`PointerAt` 后推进 1 s，`Card` 为 null，`ForLine` 为 null |
| `Analysis_is_cached_per_cue` | 用计数的 `ILexicon` 包装：同一行 `ForLine` 两次只 `Analyze` 一次；加入 17 个不同条目后，第一个条目再取会重新分析 |

`PlayerViewModelLookupTests`：

| 测试 | 断言 |
| --- | --- |
| `Back_closes_card_first` | 面板打开、菜单打开、卡片打开 → `Back()` 关卡片、返回 `None`；再 `Back()` 返回 `CloseMenu`；菜单关后再 `Back()` 关面板 |
| `Space_with_card_is_manual_toggle` | 卡片打开（查词暂停）时按空格 → `IsPausedByLookup` 为假 |
| `Card_open_keeps_controls_visible` | 设置 `AutoPause = false`，播放中打开卡片，推进 4 s → `AreControlsVisible` 为真；关闭后推进 3 s → 为假 |
| `Missing_dictionary_toast_once` | `lexicon` 为 null，字幕出现带 `Words` 的行 → `Toast == "没有找到词典文件，查词不可用"`；之后再出现新行不再提示 |
| `Lines_change_reaches_lookup` | `PlayerSubtitles.CurrentLines` 换句后卡片关闭 |

设置：`JsonSettingsStoreTests.Lookup_settings_default_when_missing`（旧文件没有 `lookup` → 三项都为 true）、`Lookup_settings_round_trip`（`"autoPause": false` 存取）；`SettingsViewModelTests.Lookup_auto_pause_updates_settings`。

- [x] **步骤 3：实现 Presentation 与设置，运行测试通过**

- `LookupCardBuilder.Build`：按“卡片内容顺序”和“卡片文字”组装；`Tags` 用 `ExamRules.LabelsOf`；短语框释义取短语第一条，没有释义时为空串；`PausesPlayback` = 有 `Lookup` 或有短语框。
- `PlayerLookup`：
  - 持有当前行；`PointerAt` 把 `WordRef` 换成 `(CueIndex, UnitIndex)`，单词不在当前行或不属于任何单元时按 null 处理；
  - 两个计时器（200 ms、250 ms，都不重复）按“悬停计时”；
  - 自动暂停按“自动暂停”；
  - `OnLinesChanged` 按“卡片关闭”；
  - 设置变化时读新的 `AutoPause`，下一张卡片生效。
- `ControlsAutoHide.SetCardOpen`：沿用 `SetInhibitor`。
- `PlayerViewModel`：
  - 构造函数末尾加 `PlayerLookup? lookup = null`；
  - 订阅 `lookup.PropertyChanged`（`Card`）调用 `controls.SetCardOpen`；
  - `TogglePlay` 先 `lookup?.NotifyManualPlayToggle()`；
  - `ApplyState` 调 `lookup?.OnPausedChanged(state.IsPaused)`；
  - 订阅 `subtitles.PropertyChanged`（`CurrentLines`）调 `lookup?.OnLinesChanged`，并在第一次出现带 `Words` 的行且 `lookup` 不可用时提示；
  - `Back()` 最先 `lookup?.CloseCard()`，关了就返回 `None`；然后才是菜单、面板、退出；
  - `DisposeAsync` 里 `lookup?.Dispose()`。
- `AppSettings.Lookup`、`JsonSettingsStore.Normalize`（`Lookup` 为 null 时补默认）、`SettingsViewModel.LookupAutoPause`。

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Debug --no-build
dotnet test --project source/tests/CineGloss.Core.Tests -c Debug --no-build
```

预期：全部通过。

- [x] **步骤 4：字幕层的单词矩形、命中与高亮**

`SubtitleOverlay`：
- 根 `Grid` 里在 `LinesHost` 之前加 `Canvas x:Name="WordLayer"`（在文字下层），对外暴露 `UIElement WordRoot => Root`；
- `Rebuild` 时为每条带 `Words` 的行记下 `TextBlock` 和按单词序号排列的 `Run`，置“矩形待算”；
- `LayoutUpdated` 时若待算：对每个 `Run`，左边缘取 `ContentStart.GetCharacterRect(LogicalDirection.Forward)`，右边缘取 `ContentEnd.GetCharacterRect(LogicalDirection.Backward)`，高度取前者；经 `TextBlock.TransformToVisual(Root)` 换算，存成 `IReadOnlyList<(WordRef Word, Rect Bounds)>`，然后触发 `WordBoxesChanged`；
- `SizeChanged` 也置待算；
- `WordRef? HitTest(Point inRoot)`：横向放宽 1 px；
- `Rect? BoundsOf(WordSpan span)`：返回各段矩形的并集；
- `SetHighlight(WordSpan? span)`：在 `WordLayer` 画“高亮”矩形，矩形重算后重画；
- 位移动画 `Completed` 时触发 `Shifted`。

- [x] **步骤 5：卡片控件**

`LookupCardView`：根 `Border`（宽 350，样式见“卡片样式”），`Show(LookupCard card)` 按顺序用代码生成子元素（`TextBlock`、`Border`、`StackPanel`），`Hide()` 收起。控件和子元素都不可获得焦点；`PointerEntered`、`PointerExited` 事件转给页面。

- [x] **步骤 6：播放页接入**

`PlayerPage`：
- `StartIfReady` 在建 `PlayerSubtitles` 之后建 `PlayerLookup(services.GetRequiredService<LexiconHandle>().Lexicon, settingsStore, active, timers)`，传给 `PlayerViewModel`；
- `VideoStage` 里 `Controls` 之后加 `Canvas x:Name="CardLayer"`，内含 `LookupCardView x:Name="CardView"`（默认收起）；
- 指针：
  - `OnPointerActivity` 记下 `e.GetCurrentPoint(PlayerRoot).Position`，置“指针在内”，然后 `UpdateHover()`；
  - `PlayerRoot.PointerExited` 置“指针在外”并 `PointerAt(null)`；
  - `UpdateHover()`：指针在外时为 null，否则 `PlayerRoot.TransformToVisual(SubtitlesView.WordRoot)` 换算后 `HitTest`，交给 `lookup.PointerAt`；
  - 字幕层的 `WordBoxesChanged`、`Shifted` 也调用 `UpdateHover()`；
- 卡片：`lookup.Card` 变化时 `SubtitlesView.SetHighlight(card?.Span)`，`CardView.Show` 或 `Hide`；卡片 `SizeChanged` 后按“卡片位置”放置（单元矩形经 `SubtitlesView.WordRoot.TransformToVisual(VideoStage)` 换算）；
- 卡片的 `PointerEntered`、`PointerExited` → `lookup.PointerOverCard`；
- `VideoStage.SizeChanged` → `lookup.CloseCard()`；
- 计时：打开计时器到时记 `Stopwatch` 时间戳（`PlayerLookup` 在 `Card` 由 null 变为非 null 或换卡时触发，页面在 `CardView` 首次 `LayoutUpdated` 时计算差值），每次打开播放页只记前 20 次 `lookup.card ms=`；
- `SettingsPage`：左栏加“查词”按钮，右侧加“查词”组，T03 只放“查词时自动暂停”一项。

```bash
dotnet build source/CineGloss.slnx -c Debug
```

预期：构建通过。

- [x] **步骤 7：合成样片截图检查**

`CINEGLOSS_DATA_DIR=tmp/appdata-m3-t03`，`Start-App.ps1 -File tmp/samples/sample.mkv`（后台），`Activate`。单词位置从截图读出后用 `MoveCursor`；期望内容对照 `tmp/m3-t02/sample-lookup.txt`。截图存到 `tmp/m3-t03/`。

| 检查 | 操作 | 判据 |
| --- | --- | --- |
| 悬停与自动暂停 | 播放到第 4 条（12～14 秒）出现时，把鼠标移到 `give` 上，0.5 秒后截图 `card-give.png`；1 秒后再截一张 | 卡片在单词正上方，宽约 350，`give` 有蓝色高亮；有绿色短语框“短语 give up”；两张图时间标签相同（已暂停） |
| 移开关闭并恢复 | 鼠标移到画面上方空白处，1 秒后截图两张，间隔 1 秒 | 卡片消失；时间标签前进 |
| 词形还原和原词本身 | 回到第 0 条，暂停后指向 `heading`，截图 `card-heading.png` | 与 `sample-lookup.txt` 一致：标题为原形，有“heading → …（词形还原）”；若该行显示有原词本身，卡片里有“heading 本身” |
| 数字不能查 | 第 3 条指向 `8` | 没有卡片、没有高亮 |
| 复合词 | 第 8 条指向 `dark` 再移到 `blue` | 按 `sample-lookup.txt`：整组在词典里时两段一起高亮、卡片不闪；否则两张卡片分别打开 |
| 鼠标进卡片 | 打开卡片后把鼠标移进卡片，停 1 秒截图 | 卡片仍在 |
| Esc | 卡片打开时按 Esc，截图 | 卡片关闭，仍在播放页；再按 Esc 才返回 |
| 控制栏不淡出 | 设置里关掉“查词时自动暂停”；回到样片播放，指向一个词让卡片打开，不动鼠标 4 秒截图 | 卡片打开期间控制栏一直显示、视频在播放；换句后卡片自动关闭 |
| 字幕上移后悬停 | 控制栏淡出后，把鼠标从画面上方直接移到字幕的某个词上（控制栏随之出现、字幕上移 72 px），停 1 秒截图 | 卡片对应的是鼠标此刻指着的词，高亮与单词重合 |
| 缩放后悬停 | 卡片打开时把窗口缩小（`Invoke-AppWindow.ps1 -Action Resize`），截图；再指向一个词 | 缩放时卡片关闭；缩放后的悬停高亮与单词重合 |
| 原样 ASS 模式 | 字幕选 `Styled`，打开原样模式，指向字幕文字 | 没有卡片 |

检查完把“查词时自动暂停”恢复为开。

- [x] **步骤 8：真实片源与缺词典检查**

1. 打开 S05E09（`CINEGLOSS_REAL_MKV`），在约 30% 处开始，每 2 秒截图一张直到出现带人名或地名的句子（读图判断），指向这个名字，截图 `real-unrecorded.png`：卡片显示原文和“词典未收录”、“本句中”框为“翻译这一句后生成”，视频继续播放。
2. 再指向同一屏里的一个普通单词，截图 `real-card.png`：卡片在 4K 画面上清晰、不出画面。
3. 删掉 Debug 输出目录的 `dict.db`，打开样片：第一句字幕出现时顶部提示“没有找到词典文件，查词不可用”，指向单词没有卡片。重新构建恢复。
4. 读当天日志里的 `lookup.card ms=`，全部 ≤ 100；最大值和中位数写进 record。

- [x] **步骤 9：登记、自审、开 PR、合并**

- architecture-player 第 3 节开头改为“3.1～3.5 已实现（3.5 的考研、六级下划线除外，M3 T04）”。
- acceptance 登记：A09 T03 测试；A10 DIC-01、DIC-02、DIC-04 截图（合成样片）；A11 DIC-05 自动暂停与设置；A12 真实片源卡片与未收录词；A13 缺词典；A14 NFR-03 `lookup.card` 耗时。卡片观感记为“未验证（T05 U01）”。
- 提交 `feat: add the word lookup card (T03)`，PR 同名，按合并条件合并。

- [x] **步骤 10：填写结果**

按用户要求，完成 T03 后暂停。

## T04：考研、六级下划线

**目标与验收：** 原文里非基础的考研词、六级词画下划线，两类可分别关闭（roadmap `m3/exam-marks`，DIC-03，UX-DIC-06）。验收：
- 下划线规则和设置变化有 Presentation 测试；
- 截图上画线的词、颜色与 `sample-lookup.txt` 一致；
- 开关立即生效；
- 下划线不压字母。

**依赖与已知事实：** T03 已合并；`PlayerLookup.ForLine` 已缓存分析，`Marks` 目前全为 `None`。`ExamRules.MarkOf` 已在 T01 实现。

**阅读入口：** architecture-lexicon 第 5 节；product-design-player UX-DIC-06；本计划“规格依据”的下划线、设置两行；`SubtitleOverlay` 的 `WordLayer` 和矩形计算。

**Files：**

- Modify：Presentation `Player/Lookup/PlayerLookup.cs`（`Marks`、`MarksChanged`）、`Settings/SettingsViewModel.cs`（`MarkKaoyan`、`MarkCet6`）；App `Controls/SubtitleOverlay.xaml.cs`（`SetMarkProvider`、下划线绘制）、`Pages/PlayerPage.xaml.cs`、`Pages/SettingsPage.xaml(.cs)`；测试 Presentation `Player/PlayerLookupTests.cs`、`Settings/SettingsViewModelTests.cs`；architecture-player 第 3 节开头标注；architecture-lexicon 开头标注。
- 允许写入：上述文件；acceptance、record、本计划结果行；`tmp/m3-t04/`、`tmp/appdata-m3-t04`。
- 禁止写入：Core.Lexicon 规则、卡片内容。

**Interfaces：**

- Consumes：T01 `ExamRules.MarkOf`；T03 `PlayerLookup.ForLine`、`LineLookup`。
- Produces：`PlayerLookup.MarksChanged`；`LineLookup.Marks` 有实际值；`SubtitleOverlay.SetMarkProvider(Func<SubtitleLine, IReadOnlyList<ExamMark>?> provider)`、`SubtitleOverlay.RefreshMarks()`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已完成（[PR #31](https://github.com/junhao68777-glitch/cine-gloss/pull/31)，SHA `3adb73c`）。Debug 构建、Presentation 145 项测试、合成样片与真实 4K 抽查均通过。[CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46148527426/job/140989756433)

### 实施步骤

- [x] **步骤 1：建分支 `m3/exam-marks`，写测试**

`PlayerLookupTests` 新增（行 `"The throne and frequency and valve and tune and transmitter"`，单词序号 0～9）：

| 测试 | 断言 |
| --- | --- |
| `Marks_follow_rules` | `Marks` 依次为 None、Kaoyan、None、Kaoyan、None、Cet6、None、None（tune 是基础词）、None、None |
| `Kaoyan_off_falls_back_to_cet6` | `MarkKaoyan = false` → throne、frequency 为 Cet6 |
| `Settings_change_raises_marks_changed` | 改 `MarkCet6` → `MarksChanged` 触发一次，之后 `ForLine` 的 valve 为 None；只改 `AutoPause` 不触发 |
| `Compound_parts_share_mark` | `"a well-known man"` → 单词 1、2 都为 Cet6 |

`SettingsViewModelTests.Exam_mark_options_update_settings`。

- [x] **步骤 2：实现，运行测试通过**

`ForLine` 按单元的 `Lookup` 和当前开关用 `ExamRules.MarkOf` 算出每个单词的类别，与分析结果一起缓存；`MarkKaoyan` 或 `MarkCet6` 变化时清掉类别缓存（分析结果保留）并触发 `MarksChanged`。

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Debug --no-build
```

预期：全部通过。

- [x] **步骤 3：画下划线、接入设置页**

- `SubtitleOverlay`：矩形重算或 `RefreshMarks()` 时，在 `WordLayer` 上按 provider 给出的类别画 3 px 矩形（颜色、位置见“下划线”）。高亮矩形和下划线分开管理，互不清除。
- `PlayerPage`：`SetMarkProvider(line => lookup.ForLine(line)?.Marks)`；`MarksChanged` 时 `RefreshMarks()`。
- `SettingsPage`：“查词”组在“查词时自动暂停”之前加两个开关。

- [x] **步骤 4：截图检查**

用 `tmp/m3-t04/` 存图，期望对照 `tmp/m3-t02/sample-lookup.txt` 的“下划线类别”列。

| 检查 | 操作 | 判据 |
| --- | --- | --- |
| 画线的词 | 样片逐条暂停（→ 键跳到各条），截 6 条有标记的句子 | 画线的词和颜色与对照表一致；基础词、数字不画线 |
| 位置 | 放大其中一张 | 线在字母下方，与字母底部间隔约 7 px，不压字母，不碰下一行；不合适时调“下划线”系数后重截，最终值写进 record |
| 字号变化 | 设置里原文字号改“特大”，重开截同一句 | 线随文字移动，仍在字母下方；检查后恢复“中” |
| 开关 | 关掉“考研”，播放页上立即截图 | 原来的橙线变成蓝线（同时是六级的）或消失；再关“六级”全部消失；都打开后恢复 |
| 卡片与下划线 | 指向一个有下划线的词 | 高亮和下划线同时可见 |
| 真实片源 | 打开 S05E09，在约 50% 处截 3 张有字幕的图 | 4K 画面上下划线清楚；画线的词不多于每句 3 个（多于时只记录，T05 由用户判断） |

- [x] **步骤 5：登记、自审、开 PR、合并**

- architecture-player 第 3 节开头改为“3.1～3.5 已实现”；architecture-lexicon 开头的“目标规则，尚未实现”改为“第 6 节第二条（翻译时生成未收录词的意思）是目标规则，M4 实现；其余已实现（M3）”。
- acceptance 登记：A15 T04 测试；A16 DIC-03 截图与开关；A17 下划线位置（最终系数）。真实片源观感记为“未验证（T05 U01）”。
- 提交 `feat: underline exam words in subtitles (T04)`，PR 同名，按合并条件合并。

- [x] **步骤 6：填写结果，交给用户做 T05 检查**

## T05：用户真机检查与 M3 收尾

**目标与验收：** 用户完成需要眼睛判断的检查；验收表走完一遍；M3 记录写摘要；`status.md` 标 M3 完成；计划状态标已完成。只改文档，直接提交到 `main`。

**依赖与已知事实：** T04 已合并，用户已给出 U01～U03 的结果。

**阅读入口：** `acceptance.md`、`record.md`；`docs/status.md`；roadmap 2.5。

**Files：**

- Modify：`docs/tasks/2026-11-28-m3-lookup/acceptance.md`（U01～U03 结果；A 项补 CI 链接）、`record.md`（开头 3～5 行摘要）、`docs/status.md`（M3 完成、下一步编写 M4 计划；“进行中任务”改为“无。”；遗留问题写进“未完成”）、本计划（T04、T05 结果，“计划状态”改为已完成）。
- 允许写入：上述文件。
- 禁止写入：代码。检查不通过的项另开修复任务（`m3/fix-<名称>`），不在 T05 改代码。

**Interfaces：** 不适用。

**失败与回滚：** 只改文档。某项不通过时照实记“失败”，在 `status.md`“未完成”写一条，并向用户提出修复任务；M3 只有在失败项修复并复测通过后才标完成，否则 `status.md` 写“M3 进行中：等待 <修复任务>”。

**结果：** 已完成。2026-11-28 用户确认 U01～U03 全部通过，M3 收尾结果已登记。

### 实施步骤

- [x] **步骤 1：向用户给出检查清单**

| 编号 | 检查 | 怎么做 | 通过标准 |
| --- | --- | --- | --- |
| U01 | 真实片源的查词体验 | 打开真实片源，看几分钟，随手指向生词、短语、人名；开关自动暂停各试一次 | 卡片弹出和关闭的时机自然；内容易读、不遮挡要看的字幕；下划线数量不打扰观看；人名显示“词典未收录”可以接受 |
| U02 | 音标 | 看 `tmp/m3-t02/phonetics-sample-20.txt` 的 20 个词（由开发者贴进对话） | 英美音标与常用词典的写法一致，或差异可以接受 |
| U03 | 短语噪声 | 看 record 里真实片源命中最多的 30 个短语 | 决定是否需要停用短语表（需要时另开任务） |

- [x] **步骤 2：登记用户结果**

按用户的回答把 U01～U03 写成“通过 / 失败 / 未验证”，依据写用户原话要点和日期。U03 的决定写进 record；需要停用短语表时在 `status.md`“未完成”加一条。

- [x] **步骤 3：收尾文档并提交**

- `record.md` 开头写 3～5 行摘要：任务和 PR、词典大小与覆盖率、`lookup.card` 耗时、偏差；
- `status.md` 按 Files 更新；
- 本计划 T04、T05 结果行；“计划状态”为 `已完成（<日期>，最终 SHA <T04 squash 提交>）`。

自审 diff 后显式暂存上述文档，提交 `docs: record M3 acceptance results (T05)`，推送到 `main`。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T04 步骤 6；任务之间不询问是否继续，不在中途结束回复。T05 在用户给出检查结果后执行。
- 必须停下的情况：只限“执行授权”节列出的三类。停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；
  - T04 的结果和 T05 的收尾随 T05 的提交；
  - 不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场（`git status`、`git branch -a`、`gh pr list --state all`），已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。每个代码任务在自己的 `m3/*` 分支上提交，PR 合并后回到 `main`。
  - 只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 规划时改动的文档若执行开始时还没提交，按 T01 步骤 1 直接提交到 `main`。
  - 未列入“执行授权”的 push、发布或部署不执行。
