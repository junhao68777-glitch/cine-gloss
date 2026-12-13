# 中文影视识别与中文字幕轨实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 媒体库能识别中文命名的剧集（`第N集`、`EP01`、`第N季`、发布站方括号，以及片名只写在文件夹上的 `今天是太阳雨\S01E01….mkv`），识别后照常去 TMDB 匹配；播放页的字幕菜单可以选视频自带的中文字幕轨，选中后只显示中文：不翻译、不查词、没有译文行，显示模式固定为“原文”；只有中文字幕的视频打开时自动选中中文轨。

**架构：** 识别只改 Core 的 `FileNameIdentifier`（识别版本 2 → 3，扫描按版本自动重新识别旧条目），新增纯函数 `ChineseNumber.Parse`；扫描、识别链、TMDB 请求都不改。字幕在 Core 的 `SubtitleTrackScorer` 加 `ChooseDisplayOnly`；Presentation 的 `PlayerSubtitles` 把轨分成“可翻译”和“只显示”两类，选中只显示轨时对 `PlayerTranslations`、`PlayerReference` 传空并强制有效显示模式为原文，`TranslationPanelViewModel` 显示“无需翻译”；App.Windows 的字幕菜单分两组，显示模式按钮和“翻译”页字幕轨选择块按新属性更新。

**技术栈：** .NET SDK 10.0.404；WinUI 3（`Microsoft.WindowsAppSDK.WinUI` 1.8.260803003）；`CommunityToolkit.Mvvm` 8.4.2；测试 `xunit.v3` 4.0.3（版本见 `source/Directory.Packages.props`）。**不新增 NuGet 包。**

**规格：** 本次在会话中定稿，见下方“规格依据”；T01 把它写进规格文档：

- 需求：`E:\watch\docs\requirements.md` LIB-01、SUB-01、PLY-05。
- 界面：`E:\watch\docs\product-design\product-design-player.md` UX-PLY-04（字幕菜单）。
- 技术方案：`E:\watch\docs\architecture\architecture-library.md` 第 3 节（识别）；`E:\watch\docs\architecture\architecture-player.md` 第 3.3 节（自动选轨）。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。T01～T05 依次进行：T03 的 `IsDisplayOnly`、`SubtitleTrackItem.IsDisplayOnly` 被 T04 使用；T02 与 T03 写入边界不重叠，但各自只有半天左右的工作量，并行的冷启动开销压过收益。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-12-13-chinese-media\plan\plan.md`

**创建时间：** 2026-12-13 15:50（UTC+08:00）

**计划状态：** 已完成（2026-12-13，最终任务提交 `ed871f5`）

## 规格依据

### A. 中文命名识别（LIB-01）

已核实的事实：

- 失败案例 `D:\迅雷云盘\今天是太阳雨\` 下是 24 个文件，形如 `S01E01.1080p.HD国语内封中字无水印[最新电影www.dyg7.com].mkv`～`S01E24…`。`S01E01` 前没有文字，现有规则得到空片名、`Identify` 返回 null，于是每集都成了“识别失败”的电影。
- TMDB 网站搜剧集“今天是太阳雨”（`language=zh-CN`）只有一条结果：TMDB ID 307853，2026-11-06 首播，第 1 季共 24 集，和文件一致。App 走的是 API `search/tv`，用 Key 实测放在 T05。
- 现有边界写法 `(?<![\p{L}\p{N}])` 把汉字也当作字母，所以 `狂飙S01E01` 认不出。
- 现有的 `series_key` 规范化（`NonAlphanumeric` 用 `\p{L}`）保留汉字，不用改。

识别规则（版本 3）。按顺序执行，前一条命中后不再看后面：

1. **去方括号段**：把文件名主干和用作片名的文件夹名里的 `【…】`、`[…]` 整段换成一个空格；括号内只有年份 `(19|20)\d{2}` 时保留（电影 `Title [2015]` 要用）。圆括号不动。
2. **边界**：`S..E..`、`..x..`、`E..`、`EP..`、单独的 `S..` 和发布标签，两侧的边界改为“不是英文字母或数字”：`(?<![A-Za-z0-9])`、`(?![A-Za-z0-9])`。
3. **季集标记**，依次查找（结果都带“标记在文件名里的起点”）：
   1. `S(\d{1,2})E(\d{1,3})`（不区分大小写）；
   2. `(\d{1,2})x(\d{2,3})`；
   3. 中文集号 `第\s*(数字)\s*[集话話]`。同一文件名里在它之前有中文季号 `第\s*(数字)\s*季` 时用那个季号，起点取季号的起点；否则用季文件夹的季号；都没有时为第 1 季；
   4. `EP(\d{1,3})`（不区分大小写）。季号来源同上一条；
   5. `E(\d{1,3})`：只在有季文件夹时算集号（和现在一样）。

   “数字”是 1～3 位阿拉伯数字，或中文数字（见第 6 条）。文件名里明确写了季号（第 1、2 条，以及第 3、4 条里的 `第N季`），而季文件夹的季号和它不同时，识别失败（返回 null，和现在一样）。
4. **季文件夹**：上一级文件夹名去掉首尾空白后，整个名字是 `Season\s*(\d{1,2})`、`S(\d{1,2})` 或 `第\s*(数字)\s*季` 之一（不区分大小写）。
5. **剧名**：
   1. 先取标记起点之前的文字，经 `CleanTitle` 处理。再去掉末尾的中文季号 `第N季` 和单独的 `S\d{1,2}`，然后去掉末尾的空格和 `-([`。
   2. 结果为空时取“片名文件夹”：上一级是季文件夹时取上上级，否则取上一级。跳过以 `:` 结尾的路径段（盘符）。没有这样的文件夹时识别失败。
   3. 文件夹名的处理：先去方括号段，再从下列第一个出现的位置截断：`S..E..`、单独的 `S\d{1,2}`、`第N季`、`第N集`、`全\d+集`、发布标签；然后经 `CleanTitle` 处理，去掉末尾的空格和 `-([`。末尾是年份（裸写、圆括号或方括号）且前面还有文字时，把年份拆到 `Year`，片名里不留。处理后为空则识别失败。
   4. 剧名直接来自文件名时，年份处理保持现状（`Show.2005.S01E01` 的键是 `tv:show 2005`）。
6. **中文数字** `ChineseNumber.Parse`：字符集 `零〇一二两三四五六七八九十`，范围 1～99。规则：`十`=10；`十X`=10+X；`X十`=10X；`X十Y`=10X+Y；单个 `X`=X（X、Y 为一～九，`两`=2）。含 `零` 或 `〇` 的写法和其他写法都返回 null，这时这处标记不算命中。
7. **电影**：文件名主干先按第 1 条去方括号段，之后沿用现有电影规则（截发布标签或 `-发布组`、拆末尾年份）。片名为空时仍返回 null。
8. **不处理纯数字文件名**（`第2季\03.mkv`）：仍按电影处理，不在本次范围内，避免误判 `1917.mkv` 这类片名。
9. 发布标签表不变。

### B. 中文字幕轨只显示（SUB-01、PLY-05、SUB-08）

1. **只显示轨**的判断：文字轨（不是 `Graphic`），且语言是中文（`SubtitleLanguage.IsChinese`），或语言未知（`IsUnknown`）而内容像中文（`CueContentStats.LooksChinese`）。现有的“可翻译轨”判断（`IsTranslationTrack`）不变；两类互斥，同一条轨只属于其中一类。
2. **字幕菜单**（播放页“音轨和字幕轨”浮层）：先列“英文字幕轨（用来翻译和查词）”一组，和现在一样；再加一条分隔线和标题“中文字幕轨（只显示）”，列出只显示轨，写法同英文轨（`SubtitleTrackLabel.Format`），右侧不写翻译状态。没有只显示轨时整组不出现。只有中文组时，英文标题下写“没有英文文字字幕”（和现在一样）；两组都没有时整个字幕部分只写一行“没有文字字幕”。
3. **选中只显示轨时**：
   - 屏幕显示这条轨的文字。显示模式固定为“原文”，分段按钮不可点，选中“原文”。用户保存的显示模式不改，换回可翻译轨时恢复。
   - 切换显示模式（按键或手柄）时不切换，提示“中文字幕只显示原文”。
   - 看译文的按键（SUB-07，A 键）不出现译文行，提示“中文字幕没有译文”；模糊遮挡也不出现。
   - 不查词：查词收到的当前行为空。
   - 翻译按钮文字为“无需翻译”，不带圆点。“翻译”页主按钮为“无需翻译”且不可点；标题“无需翻译”，说明“当前是中文字幕。要翻译，请在字幕菜单里换成英文字幕轨”。“重新翻译”“导出”不可用；参考译文按“没有英文字幕轨”处理（`PlayerReference.SetSource(result, null)`）。
   - 字幕列表、句子条、上一句 / 下一句、循环、ASS 原样模式都照常工作，作用于这条中文轨。
   - 选择按视频保存（`SubtitleChoice`），下次打开时恢复。
4. **“翻译”页的字幕轨选择块**只列可翻译轨（和现在一样）。当前选中只显示轨时，选择块没有选中项，占位文字为“当前显示中文字幕”。
5. **自动选择**：先按现有的 `SubtitleTrackScorer.Choose` 选可翻译轨。没有结果时用 `ChooseDisplayOnly`：在有条目的只显示轨中排除强制轨（`LooksForced`），取条目最多的一条，条数相同时取轨道顺序靠前的。`AutoTrackId` 只记可翻译轨的自动结果（“自动选择”标记只出现在英文组）。
6. **加载状态**：选中了任意一条轨（包括只显示轨）时为 `Ready`；两类都没有可用轨时，按现有规则为 `NoCandidates` 或 `Failed`。
7. **中文轨名称**：轨道有标题时用标题；没有标题且语言是中文时写“中文”（现在会直接显示 `chi` 之类的语言码）。

## 全局约束

- 分支：`codex/chinese-media`，以 `24a7fbd` 为基线。执行期间经用户确认，从原 `feat/chinese-media` 分支移入 T01～T03 的本任务改动。恢复执行时如果不在交付分支上，先 `git switch codex/chinese-media`。第一个提交带上本计划文件，之后每个任务提交一次；T05 通过后开一个 PR。提交信息英文、带类型前缀和任务编号（如 `feat(library): T02 identify Chinese episode names`），不加 `Co-Authored-By` 或“Generated with”之类的署名行；PR 描述写做了什么、需求 ID、实际验证了什么、哪些未验证，也不署名。暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 执行前工作区已有的、与本计划无关的改动不提交、不 stash、不还原。
- 文档用中文，代码标识符英文；现状文档每份开头保留用途和更新日期两行，单份不超过 20KB，超过时按主题拆分，不删减仍有效的内容。
- 写入范围：`source/` 下本计划“文件职责”表列出的文件，`docs/` 下本计划列出的文档，`tmp/`（测试数据和截图）。片源目录 `D:\迅雷云盘\…` 只读。
- 不包含：纯数字集号文件名；详情页“文件”格里的“中文字幕 N 条”；中文轨作为双语下面一行显示（用户选了“只显示中文”）；TMDB 请求、扫描流程、识别链的改动。
- `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 验证强度：单人桌面应用，本地改动可随时用 git 撤回。各任务只跑编译和受影响的定向测试；全量测试、启动应用、截图集中在 T05，只跑一轮。手柄操作和观感写进用户检查清单。验证只使用各任务列出的命令与判据；计划外的发现记为建议交给用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 在 `codex/chinese-media` 上提交；`git push -u origin codex/chinese-media`；用 `gh pr create` 对 `main` 开一个 PR；读取 CI 日志并把修复推送到同一分支。
  - 复制 `tmp/appdata-reference` 到 `tmp/appdata-chinese` 作测试数据目录；用 `scripts/Start-App.ps1` 启动本地构建的应用（带 `-Library` 或 `-File`）；用 `scripts/Invoke-AppWindow.ps1` 截图和点击本次启动的窗口；按进程 ID 结束本次启动的应用。
  - 应用用测试数据目录里已保存的 TMDB Key 调用 TMDB API 扫描 `D:\迅雷云盘\今天是太阳雨`（只读片源）。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权（例如合并 PR、发布版本）；
  3. 现场状态与计划前提不符，且对应任务没有预案（例如 `codex/chinese-media` 上已有别人的提交，或本计划要写的文件开始时有别人未提交的改动）。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 版本升到 3 后，已入库的英文剧集被重新识别时改了键（海报、观看历史、翻译背景跟着键走） | 原有英文命名的识别结果与现在逐字相同 | T02：`FileNameIdentifierTests` 原有全部用例不改、照样通过；T05 步骤 3 检查旧媒体库里权力的游戏仍是一部剧、资料还在 |
| 去方括号段误删电影年份 | `The Martian [2015]`、`[某组] 流浪地球2 [2023]` 都拆出年份 | T02：`Identifies_movies` 原有用例和新增的 `Identifies_chinese_movies` |
| 文件夹名本身是发布站长名（例如 `【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季[…]`） | 切出 `权力的游戏`、第 5 季 | T02：`Uses_folder_title` 的权力的游戏用例 |
| 双语轨（英文和中文都有）被归为只显示轨，查词就用不了 | 语言标英文的轨仍是可翻译轨；只有语言是中文或“未知且像中文”的才只显示 | T03：`Display_only_track_classification` |
| 只显示轨上按 A 键或切换显示模式，出现“未翻译”占位或模式被保存 | 提示“中文字幕没有译文”“中文字幕只显示原文”，保存的模式不变 | T03：`Display_only_track_forces_original_mode` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `docs/requirements.md` | LIB-01、SUB-01 条目 | T01 |
| `docs/product-design/product-design-player.md` | UX-PLY-04 字幕菜单两组、只显示轨的控件状态 | T01 |
| `docs/architecture/architecture-library.md` | 第 3 节识别规则（版本 3） | T01 |
| `docs/architecture/architecture-player.md` | 第 3.3 节可翻译轨与只显示轨、自动选择 | T01 |
| `docs/status.md` | 进行中任务、未完成 | T01、T05 |
| `docs/tasks/2026-12-13-chinese-media/acceptance.md`、`record.md` | 验收与记录 | T01、T05 |
| `source/CineGloss.Core/Library/MediaIdentification.cs` | `FileNameIdentifier` 版本 3 规则 | T02 |
| `source/CineGloss.Core/Library/ChineseNumber.cs`（新建） | 中文数字解析 | T02 |
| `source/tests/CineGloss.Core.Tests/Library/FileNameIdentifierTests.cs` | 识别用例 | T02 |
| `source/tests/CineGloss.Core.Tests/Library/ChineseNumberTests.cs`（新建） | 中文数字用例 | T02 |
| `source/CineGloss.Core/Subtitles/SubtitleTrackScorer.cs` | `ChooseDisplayOnly`、`IsDisplayOnlyCandidate` | T03 |
| `source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs` | 两类轨的选择、有效显示模式、提示 | T03 |
| `source/CineGloss.Presentation/Player/Subtitles/SubtitleTrackItem.cs` | 加 `IsDisplayOnly` | T03 |
| `source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs` | 加 `IsDisplayOnly` | T03 |
| `source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs` | “无需翻译”状态 | T03 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | 只显示轨时查词收空行 | T03 |
| `source/CineGloss.Presentation/Text/SubtitleTrackLabel.cs` | 中文轨名称“中文” | T03 |
| `source/tests/CineGloss.Core.Tests/Subtitles/SubtitleTrackScorerTests.cs` | 只显示轨选择用例 | T03 |
| `source/tests/CineGloss.Presentation.Tests/Player/PlayerSubtitlesTrackChoiceTests.cs` | 两类轨的选择与恢复 | T03 |
| `source/tests/CineGloss.Presentation.Tests/Player/TranslationPanelViewModelTests.cs` | “无需翻译”状态 | T03 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs` | 字幕菜单两组、显示模式按钮 | T04 |
| `source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs` | 字幕轨选择块过滤和占位文字 | T04 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 规格文档写入本次定稿（标“目标规则，尚未实现”），任务目录骨架，状态登记 | 无 | `docs/` 下上表 T01 行 |
| T02 | 中文命名识别（版本 3）及测试 | 无 | `source/CineGloss.Core/Library/`、对应测试 |
| T03 | 只显示轨的 Core 与 Presentation 逻辑及测试 | 无（T01 只是文档） | 上表 T03 行 |
| T04 | 播放页字幕菜单、显示模式按钮、“翻译”页选择块 | T03 的 `IsDisplayOnly` 两个属性 | 上表 T04 行 |
| T05 | 全量测试、实片集成检查、文档登记、PR | T01～T04 | `docs/`、`tmp/` |

## T01：规格文档

**目标与验收：** 规格文档写入“规格依据”A、B 两节的规则，未实现的段落开头标“目标规则，尚未实现”；任务目录有 `acceptance.md`、`record.md` 骨架；`status.md` 登记进行中任务。改动的文档开头的更新日期改为 2026-12-13，单份不超过 20KB，链接有效。

**阅读入口：** `E:\watch\AGENTS.md` “文档维护”节；`docs/architecture/architecture-library.md` 第 3 节；`docs/architecture/architecture-player.md` 第 3.3 节；`docs/product-design/product-design-player.md` UX-PLY-04；`docs/requirements.md` LIB-01、SUB-01、PLY-05；`docs/roadmap.md` 第 2.4 节（任务目录结构）。

**Files：**

- Modify：`docs/requirements.md`、`docs/product-design/product-design-player.md`、`docs/architecture/architecture-library.md`、`docs/architecture/architecture-player.md`、`docs/status.md`
- Create：`docs/tasks/2026-12-13-chinese-media/acceptance.md`、`docs/tasks/2026-12-13-chinese-media/record.md`
- 禁止写入：其他规格文档；`source/`。

**Interfaces：** 不适用。

**失败与回滚：** 纯文档改动，修正后重跑本任务检查。

**结果：** 通过，规格和验收骨架已登记，文档大小与相对链接检查通过（60555ef）。

### 实施步骤

- [x] **步骤 1：改需求**：
  - LIB-01 的内容列加“文件名或文件夹为中文命名（`第N集`、`EP01`、`第N季`，或片名只写在文件夹上）的剧集也能识别”；验收列加“`今天是太阳雨\S01E01….mkv` 这类 24 集归为一部剧、第 1 季”。
  - SUB-01 的内容列加“视频自带的中文字幕轨可以选来直接显示，选中时不翻译、不查词”。
  - `requirements.md` 现在约 17.0KB，加完后用 `(Get-Item docs/requirements.md).Length` 核对不超过 20480；超过时先按主题拆分（规则见 AGENTS.md），再改。
  - 更新行写版本 v2.2 和本次改动。
- [x] **步骤 2：改产品设计**：在 UX-PLY-04 写进规格依据 B 第 2～4 条（两组菜单、只显示轨选中时各控件的状态和精确文案）。新增内容开头标“目标规则，尚未实现”。文件约 16.6KB，加完核对不超过 20480，超过时先拆分。
- [x] **步骤 3：改架构**：
  - `architecture-library.md` 第 3 节第 1、2 条按规格依据 A 第 1～8 条改写，写明识别版本为 3。
  - `architecture-player.md` 第 3.3 节写进规格依据 B 第 1、5、6 条，并写明只显示轨对 `PlayerTranslations`、`PlayerReference` 传空的做法。
  - 两处新增内容开头标“目标规则，尚未实现”。`architecture-player.md` 约 17.5KB，加完核对，超过时先拆分。
- [x] **步骤 4：任务目录与状态**：
  - 建 `acceptance.md`：开头两行写用途和日期；验收项为本计划 T05 的判据，每项“未验证”。
  - 建 `record.md`：开头两行；记下“失败案例与 TMDB 网站核实结果”（规格依据 A 的事实部分）和用户的两个决定（只显示中文；纯数字文件名不做）。
  - `status.md` “进行中任务”加一行，链接计划和验收；更新行写日期。
- [x] **步骤 5：检查**：逐份核对改动内容、开头两行和字节数；用 `Select-String -Path docs/**/*.md -Pattern '\]\((?!http)[^)]+\)'` 列出本次改动文件里的相对链接，逐个确认目标存在。随第一个提交带上本计划文件。

## T02：中文命名识别

**目标与验收：** `FileNameIdentifier.Version == 3`，识别行为符合规格依据 A；原有用例全部不改、照样通过；新用例通过。

**依赖与已知事实：** `FileNameIdentifier.Identify(string path)` 收到的是完整路径（扫描传 `MediaFileInfo.Path`）。识别链版本是各识别器版本之和（`MediaIdentifierChain`），扫描时条目的识别版本低于链版本就重新识别（`architecture-library.md` 第 2 节“增量”），所以不需要迁移。

**阅读入口：** `source/CineGloss.Core/Library/MediaIdentification.cs` 全文；`source/tests/CineGloss.Core.Tests/Library/FileNameIdentifierTests.cs` 全文。

**Files：**

- Create：`source/CineGloss.Core/Library/ChineseNumber.cs`、`source/tests/CineGloss.Core.Tests/Library/ChineseNumberTests.cs`
- Modify：`source/CineGloss.Core/Library/MediaIdentification.cs`（`FileNameIdentifier` 及其正则）
- Test：`source/tests/CineGloss.Core.Tests/Library/FileNameIdentifierTests.cs`
- 禁止写入：`MediaIdentifiers.cs`、扫描和存储代码。

**Interfaces：**

- Produces：`public static class ChineseNumber { public static int? Parse(string text); }`（只供 `FileNameIdentifier` 使用）；`FileNameIdentifier.Version` 为 3。签名 `Identify(string path)` 不变。

**失败与回滚：** 纯本地代码，修复后重跑本任务检查。

**结果：** 通过，版本 3 已实现，Debug 构建 0 警告、0 错误，53 项定向测试通过（d0b38fc）。

### 实施步骤

- [x] **步骤 1：写 `ChineseNumberTests`**：`[Theory]` `Parses`：`("一",1)`、`("两",2)`、`("十",10)`、`("十二",12)`、`("二十",20)`、`("二十三",23)`、`("九十九",99)`、`("12",12)`；`[Theory]` `Rejects` 返回 null：`""`、`"零"`、`"十十"`、`"一百"`、`"二三"`。阿拉伯数字也由 `Parse` 处理（`int.TryParse` 用 `NumberStyles.None` 和不变区域）。
- [x] **步骤 2：在 `FileNameIdentifierTests` 加用例**（原有用例一字不改）：

```csharp
[Theory]
[InlineData(@"D:\迅雷云盘\今天是太阳雨\S01E01.1080p.HD国语内封中字无水印[最新电影www.dyg7.com].mkv", "今天是太阳雨", "tv:今天是太阳雨", 1, 1)]
[InlineData(@"D:\剧\狂飙\第01集.mkv", "狂飙", "tv:狂飙", 1, 1)]
[InlineData(@"D:\剧\狂飙.EP01.mkv", "狂飙", "tv:狂飙", 1, 1)]
[InlineData(@"D:\剧\狂飙S01E02.mkv", "狂飙", "tv:狂飙", 1, 2)]
[InlineData(@"D:\剧\狂飙 第一季 第十二集.mkv", "狂飙", "tv:狂飙", 1, 12)]
[InlineData(@"D:\剧\某剧 第2季 第3集.mkv", "某剧", "tv:某剧", 2, 3)]
[InlineData(@"D:\剧\【高清剧集网】狂飙.S01E03.2160p.WEB-DL.mkv", "狂飙", "tv:狂飙", 1, 3)]
[InlineData(@"D:\剧\某剧\第二季\EP05.mkv", "某剧", "tv:某剧", 2, 5)]
[InlineData(@"D:\剧\某剧\S02\S02E05.mkv", "某剧", "tv:某剧", 2, 5)]
[InlineData(@"D:\剧\某剧 (2023)\第05集.mkv", "某剧", "tv:某剧", 1, 5)]
public void Identifies_chinese_episodes(string path, string title, string key, int season, int episode)
```

  断言 `Kind == Tv`、`Title`、`SeriesKey`、`Season`、`Episode`。另加：
  - `Uses_folder_title`：`@"D:\x\【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季[全10集][简繁英字幕].Game.of.Thrones.S05.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV\S05E02.mkv"` → `Title == "权力的游戏"`、`SeriesKey == "tv:权力的游戏"`、`Season == 5`、`Episode == 2`；`@"D:\某剧 (2023)\第05集.mkv"` → `Year == 2023`。
  - `Keeps_english_title_from_file_name`：同一个权力的游戏文件夹下的 `Game.of.Thrones.S05E02.2015.2160p.mkv` → `SeriesKey == "tv:game of thrones"`（文件名里有剧名时不用文件夹）。
  - `Identifies_chinese_movies`：`"流浪地球2 (2023).mkv"` → `流浪地球2`、`movie:流浪地球2 2023`、2023；`"[某组] 流浪地球2 [2023].mkv"` → 同上；`"流浪地球2.2023.1080p.HD国语中字.mkv"` → 同上。
  - `Rejects_mismatched_chinese_season`：`@"D:\剧\某剧\第二季\某剧.S01E05.mkv"` → null；`@"D:\剧\某剧\S03\第一季 第5集.mkv"` → null。
  - `Rejects_episode_without_any_title`：`@"D:\S01E01.mkv"` → null（只有盘符，没有片名文件夹）。
  - `Version_is_3`：`Assert.Equal(3, FileNameIdentifier.Version)`。
- [x] **步骤 3：实现 `ChineseNumber.Parse`**，按规格依据 A 第 6 条。
- [x] **步骤 4：改 `FileNameIdentifier`**，按规格依据 A 第 1～8 条：
  - 正则边界改为 `(?<![A-Za-z0-9])` / `(?![A-Za-z0-9])`（`SeasonEpisode`、`AlternateSeasonEpisode`、`EpisodeOnly`、`ReleaseTag`）。
  - `SeasonDirectory` 扩成三种写法。
  - 新增 `[GeneratedRegex]`：`BracketSegment`（`【[^【】]*】|\[[^\[\]]*\]`）、`ChineseEpisode`（`第\s*([0-9]{1,3}|[零〇一二两三四五六七八九十]{1,3})\s*[集话話]`）、`ChineseSeason`（`第\s*([0-9]{1,2}|[零〇一二两三四五六七八九十]{1,3})\s*季`）、`EpisodeTag`（`EP([0-9]{1,3})`，不区分大小写）、`StandaloneSeason`（`S([0-9]{1,2})`，带边界，不区分大小写）、`TotalEpisodes`（`全\s*[0-9]+\s*集`）。
  - 私有辅助方法：`StripBrackets(string)`、`FolderTitle(string[] parts, bool parentIsSeason, out int? year)`、`TrimSeasonSuffix(string)`。
  - `Tv(...)` 增加“剧名为空时取文件夹名”的分支和文件夹年份；键的规则不变（`tv:` + `Normalize(title)`）。
  - `Version = 3`。
- [x] **步骤 5：编译和定向测试**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~FileNameIdentifierTests|FullyQualifiedName~ChineseNumberTests|FullyQualifiedName~MediaIdentifierChainTests"
```

  判据：构建 0 警告 0 错误，测试全部通过。通过后提交（`feat(library): T02 identify Chinese episode names`），填“结果”行，开始 T03。

## T03：只显示轨的逻辑

**目标与验收：** 符合规格依据 B 第 1、3、5、6、7 条中不涉及界面绘制的部分：Presentation 层能列出、选中、恢复只显示轨；选中时翻译、参考、查词、显示模式、提示都按规格表现；新增测试通过，已有字幕和翻译测试不受影响。

**依赖与已知事实：**

- `SubtitleLoader` 已经同时提取英文、未知语言和中文的文字轨（`SubtitleLoader.cs` 第 29～31 行），不用改。
- `PlayerSubtitles.IsTranslationTrack` 是唯一的“可翻译”判断，被 `SelectTrack`、`ApplyLoaded`、`RebuildTrackItems` 使用。
- `PlayerTranslations.SetTrack(null)` 和 `PlayerReference.SetSource(result, null)` 已有“没有轨”的处理。
- `CueText.Segment` 只把英文字母和数字切成 `Word`，纯中文行本来就查不到词；规格要求只显示轨一律不查词，所以 `PlayerViewModel` 仍然传空行。
- `CueText.JoinDisplayLines` 已经对汉字之间不加空格。

**阅读入口：** `source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`：`SelectTrack`、`CycleMode`、`SetMode`、`ToggleLineTranslation`、`OnManualPause`、`ApplyLoaded`、`SetSelectedTrack`、`RefreshCurrentLines`、`PresentCue`、`RebuildTrackItems`、`IsTranslationTrack`；`source/CineGloss.Core/Subtitles/SubtitleTrackScorer.cs`；`source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs` `Refresh`；`source/CineGloss.Presentation/Player/PlayerViewModel.cs` `OnSubtitlesChanged`；测试写法照 `PlayerSubtitlesTrackChoiceTests.SampleSource` 和 `TranslationPanelViewModelTests`。

**Files：**

- Modify：`SubtitleTrackScorer.cs`、`PlayerSubtitles.cs`、`SubtitleTrackItem.cs`、`PlayerTranslations.cs`、`TranslationPanelViewModel.cs`、`PlayerViewModel.cs`、`SubtitleTrackLabel.cs`（路径见“文件职责”）
- Test：`SubtitleTrackScorerTests.cs`、`PlayerSubtitlesTrackChoiceTests.cs`、`TranslationPanelViewModelTests.cs`
- 禁止写入：`SubtitleLoader.cs`、`PlayerReference.cs`、翻译队列和缓存代码、`App.Windows`。

**Interfaces：**

- Produces（T04 使用）：
  - `SubtitleTrackItem` 加末尾参数 `bool IsDisplayOnly = false`。
  - `PlayerSubtitles` 加 `[ObservableProperty, NotifyPropertyChangedFor(nameof(EffectiveMode))] public partial bool IsDisplayOnly { get; private set; }`（选中的是只显示轨时为 true），以及 `public SubtitleDisplayMode EffectiveMode => IsDisplayOnly ? SubtitleDisplayMode.Original : Mode;`；现有的 `Mode` 属性也加 `NotifyPropertyChangedFor(nameof(EffectiveMode))`。
  - `PlayerTranslations.SetTrack(LoadedSubtitleTrack? track, bool isDisplayOnly = false)` 和 `public bool IsDisplayOnly { get; private set; }`。
  - Core：`SubtitleTrackScorer.IsDisplayOnlyCandidate(SubtitleTrack track, CueContentStats? stats) : bool`；`SubtitleTrackScorer.ChooseDisplayOnly(IReadOnlyList<SubtitleTrack> tracks, IReadOnlyDictionary<string, int> cueCounts, IReadOnlyDictionary<string, CueContentStats>? stats) : string?`。

**失败与回滚：** 纯本地代码，修复后重跑本任务检查。

**结果：** 通过，只显示轨和翻译状态已实现，Debug 构建 0 警告、0 错误，121 项定向测试通过（17f8361）。

### 实施步骤

- [x] **步骤 1：Core 测试**（`SubtitleTrackScorerTests`）：
  - `Display_only_track_classification`：`zh`、`chi`、`zh-Hans` 的 Srt 轨 → true；`und` 且 `LooksChinese` → true；`und` 不像中文 → false；`en` → false；`zh` 的 `Graphic` → false。
  - `ChooseDisplayOnly_picks_most_cues_skipping_forced`：三条中文轨，条数 300（标题含 Forced）、280、280 → 选第二条（条数相同取靠前的）；全部条数为 0 → null；没有中文轨 → null。
- [x] **步骤 2：Presentation 测试**（`PlayerSubtitlesTrackChoiceTests`，用 `FakeSubtitleSource`，写法照 `SampleSource`）：
  - `Auto_selects_chinese_track_when_no_english`：只有 `mkv:3`（`chi`，20 条）→ `Status == Ready`、`SelectedTrack.Track.Id == "mkv:3"`、`IsDisplayOnly`、`AutoTrackId == null`。
  - `Lists_display_only_tracks_after_translation_tracks`：`en` 轨 + `chi` 轨 → `TrackItems` 先英文（`IsDisplayOnly == false`）后中文（`IsDisplayOnly == true`），中文项 `Badge == null`。
  - `Selecting_chinese_track_disables_translation`：带 `PlayerTranslations` 构造（写法照 `PlayerSubtitlesTranslationTests`），`SelectTrack("mkv:3")` → 返回提示以“字幕：”开头；`translations.Track == null`、`translations.IsDisplayOnly`；`EffectiveMode == Original`；`CurrentLines` 的 `Translation` 和 `StatusText` 都是 null。再 `SelectTrack` 回英文轨 → `IsDisplayOnly == false`，`translations.Track` 是英文轨。
  - `Display_only_track_forces_original_mode`：设置里保存的模式为 `Bilingual`，选中中文轨 → `EffectiveMode == Original`；`CycleMode()` 返回 `"中文字幕只显示原文"`，且 `settings.Current.Subtitle.DisplayMode` 仍是 `Bilingual`；`ToggleLineTranslation()` 返回 `"中文字幕没有译文"`。
  - `Restores_saved_chinese_track`：`choices` 里存 `mkv:3` → 打开后选中 `mkv:3`。
- [x] **步骤 3：`TranslationPanelViewModelTests` 加 `Display_only_track_shows_no_translation_needed`**：`translations.SetTrack(null, isDisplayOnly: true)` 后 `Refresh()` → `MainButtonText == "无需翻译"`、`IsMainEnabled == false`、`ControlButtonText == "无需翻译"`、`Dot == ControlDot.None`、`Title == "无需翻译"`、`Description == "当前是中文字幕。要翻译，请在字幕菜单里换成英文字幕轨"`、`CanRetranslate == false`、`CanExport == false`。
- [x] **步骤 4：实现 Core**：`IsDisplayOnlyCandidate` 按规格依据 B 第 1 条；`ChooseDisplayOnly` 按第 5 条。`Choose` 不改。
- [x] **步骤 5：实现 `PlayerSubtitles`**：
  - `IsDisplayOnlyTrack(SubtitleTrack)` 调用 `SubtitleTrackScorer.IsDisplayOnlyCandidate(track, trackStatistics?.GetValueOrDefault(track.Id))`；加 `IsSelectableTrack = IsTranslationTrack || IsDisplayOnlyTrack`。`SelectTrack`、`ApplyLoaded` 里恢复保存的选择、兜底遍历、`failed` 计算都改用 `IsSelectableTrack`。
  - `ApplyLoaded`：`AutoTrackId` 仍取 `Choose` 的结果；`chosen` 为空时用 `ChooseDisplayOnly` 的结果，再为空才走兜底遍历。
  - `SetSelectedTrack`：设 `IsDisplayOnly`；只显示轨时 `translations?.SetTrack(null, isDisplayOnly: true)`、`reference?.SetSource(Result, null)`，否则照旧。
  - `RefreshCurrentLines`、`PresentCue`、`reveal` 的调用一律用 `EffectiveMode`；`lastLinesMode` 记 `EffectiveMode`。只显示轨的 `PresentCue` 传 `translation: null, isTranslating: false, revealed: false`。
  - `CycleMode`、`SetMode`：`IsDisplayOnly` 时直接返回 `"中文字幕只显示原文"`，不改 `Mode` 和设置。`SetMode` 的返回类型仍是 `string`。
  - `ToggleLineTranslation`：`IsDisplayOnly` 时返回 `"中文字幕没有译文"`；`OnManualPause` 在 `IsDisplayOnly` 时直接返回。
  - `RebuildTrackItems`：先按轨道顺序放可翻译轨，再放只显示轨（`IsDisplayOnly: true`，`Badge` 为 null，`BadgeKind.None`）。
- [x] **步骤 6：实现其余文件**：
  - `PlayerTranslations.SetTrack`：加 `isDisplayOnly` 参数并保存到属性。
  - `TranslationPanelViewModel.Refresh`：现有计算照旧（`track == null` 的路径），在方法末尾判断 `translations.IsDisplayOnly`，为 true 时用步骤 3 的值覆盖 `MainAction`（`MainActionKind.Translated`）、`MainButtonText`、`IsMainEnabled`、`ControlButtonText`、`Dot`、`Title`、`Description`、`CanRetranslate`、`CanExport`；覆盖时先设 `MainButtonText`、`IsMainEnabled`，再设 `MainAction`（和现有顺序一致）。
  - `PlayerViewModel.OnSubtitlesChanged`：`lookup?.OnLinesChanged(subtitles.IsDisplayOnly ? [] : lines, …)`；缺词典提示的判断仍用原 `lines`。
  - `SubtitleTrackLabel.Name`：没有标题且 `IsChinese(language)` 时返回 `"中文"`。
- [x] **步骤 7：编译和定向测试**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~SubtitleTrackScorerTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerSubtitles|FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~PlayerTranslationsTests|FullyQualifiedName~PlayerViewModelLookupTests|FullyQualifiedName~PlayerReferenceTests|FullyQualifiedName~LineTranslationRevealTests"
```

  判据：构建 0 警告 0 错误，测试全部通过。通过后提交（`feat(subtitles): T03 display-only Chinese tracks`），填“结果”行，开始 T04。

## T04：播放页与“翻译”页界面

**目标与验收：** 字幕菜单按规格依据 B 第 2 条分两组；显示模式分段按钮在只显示轨时不可点、选中“原文”；“翻译”页字幕轨选择块按第 4 条过滤并显示占位文字；翻译按钮显示“无需翻译”（来自 T03 的 `ControlButtonText`，不另写）。编译通过；界面在 T05 截图检查。

**阅读入口：** `source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs`：音轨和字幕轨浮层的填充代码（`AddAudioMenuText("英文字幕轨（用来翻译和查词）")` 一段）、同步 `ModeSwitch.IsEnabled` / `SelectedIndex` 的一段；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs` 中 `TrackPicker` 的填充（`TrackItems.Where(track => track.IsEnabled)` 一段）。

**Files：**

- Modify：`PlayerPage.xaml.cs`、`TranslationPanel.xaml.cs`（路径见“文件职责”）
- 禁止写入：XAML 样式和资源、Presentation 层。

**Interfaces：** Consumes T03 的 `SubtitleTrackItem.IsDisplayOnly`、`PlayerSubtitles.IsDisplayOnly`、`PlayerSubtitles.EffectiveMode`。Produces：不适用。

**失败与回滚：** 纯本地代码，修复后重跑本任务检查。

**结果：** 通过，字幕菜单和两个面板控件已实现，Debug 构建 0 警告、0 错误（d6a732f）。

### 实施步骤

- [x] **步骤 1：字幕菜单**：
  - 英文组只遍历 `!IsDisplayOnly` 的项。英文组为空、中文组不为空时，英文标题下写“没有英文文字字幕”；两组都为空时，整个字幕部分只写一行“没有文字字幕”。
  - 有 `IsDisplayOnly` 项时，先 `AddAudioMenuDivider()`，再 `AddAudioMenuText("中文字幕轨（只显示）")`，逐项 `AddAudioMenuChoice(new DropdownItem(track.Label), track.IsSelected, () => vm.SelectSubtitleTrack(track.Id))`；读取失败（`!IsEnabled`）的项用 `AddAudioMenuText(track.Label)`。
  - “原样显示 ASS 样式”一项放在两组之后，条件不变。
- [x] **步骤 2：显示模式按钮**：`ModeSwitch.IsEnabled = vm.Subtitles is { IsOriginalAssStyle: false, IsDisplayOnly: false }`；`SelectedIndex` 按 `subs.EffectiveMode` 计算。`OnModeSwitchChanged` 不用改（只显示轨时按钮不可点）。
- [x] **步骤 3：“翻译”页选择块**：`tracks` 过滤为 `track.IsEnabled && !track.IsDisplayOnly`；`PlaceholderText` 依次取：读取中 → “正在读取字幕…”；`subtitles.IsDisplayOnly` → “当前显示中文字幕”；否则 → “没有可用的英文字幕轨”。刷新条件加上 `nameof(PlayerSubtitles.IsDisplayOnly)`。
- [x] **步骤 4：编译**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug`。判据：0 警告 0 错误。通过后提交（`feat(player): T04 Chinese subtitle group in the track menu`），填“结果”行，开始 T05。

## T05：集成检查、文档登记与 PR

**目标与验收：** 全量测试通过；真实片源上：中文剧集识别并匹配 TMDB，权力的游戏的已有资料不受影响，中文字幕轨能选、只显示中文、各控件按规格；规格去掉“尚未实现”；登记验收和状态；开一个 PR，把用户检查清单交给用户。

**结果：** Debug 构建零警告、零错误，全量测试 1,308 项通过、8 项显式跳过。《今天是太阳雨》S01E01 和《权力的游戏》S06E03 通过实片检查，PR #75 的 Windows CI 通过（ed871f5）。

### 实施步骤

- [x] **步骤 1：全量构建和测试**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug` 0 警告；`dotnet test source/CineGloss.slnx` 全部通过（显式测试除外）。失败时回到对应任务修复，只重跑失败项。
- [x] **步骤 2：准备数据**：`Remove-Item -Recurse -Force tmp/appdata-chinese -ErrorAction SilentlyContinue; Copy-Item -Recurse tmp/appdata-reference tmp/appdata-chinese`；`$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-chinese'`；新建 `tmp/chinese-shots/`。截图用 `scripts/Invoke-AppWindow.ps1 -Action Screenshot`，存到 `tmp/chinese-shots/<名字>.png`。
- [x] **步骤 3：媒体库**：`scripts/Start-App.ps1 -Library 'D:\迅雷云盘\今天是太阳雨'`（后台），等扫描结束。判据：
  - 浏览页出现一部剧“今天是太阳雨”，不是 24 部电影；详情页第 1 季 24 集，有海报、简介和集名（截图 `library-sunny`）。说明 App 用 API `search/tv` 实际匹配到了 TMDB 307853。
  - 测试数据里原有的权力的游戏仍是一部剧，资料和观看进度还在（截图 `library-got`、`library-got-detail`）。
  - 预案：资料状态显示未配置 TMDB Key 时，识别部分（一部剧、24 集）照常判定；TMDB 匹配记为“未验证”，写进验收和用户检查清单，继续下一步。
- [x] **步骤 4：中文字幕轨**：在这部剧里打开 S01E01。判据：
  - 打开就显示中文字幕；翻译按钮写“无需翻译”；显示模式按钮不可点、停在“原文”（截图 `zh-auto`）。
  - 字幕菜单只有中文组，标题“中文字幕轨（只显示）”（截图 `zh-menu`）。
  - 按切换显示模式的键，提示“中文字幕只显示原文”；按看译文的键，提示“中文字幕没有译文”。
  - 打开“翻译”页：主按钮“无需翻译”不可点，说明文字和规格一致；字幕轨选择块占位文字“当前显示中文字幕”（截图 `zh-panel`）。
  - 结束应用，按进程 ID 结束本次启动的进程。
- [x] **步骤 5：英文与中文来回切换**：原定《权力的游戏》S05E02 文件缺失，经用户确认，以现有的 S06E03 执行。用 `Get-ChildItem` 取得本地片源的完整路径，以 `scripts/Start-App.ps1 -File <S06E03 完整路径>` 启动。判据：
  - 字幕菜单先列英文组，再列中文组（截图 `got-menu`）。
  - 选一条简体中文轨：1 秒内换成中文，进度不变，翻译按钮“无需翻译”，显示模式按钮不可点。
  - 选回英文轨：显示模式恢复为切换前保存的模式；指向英文单词能查词；翻译按钮恢复原来的状态（截图 `got-back`）。
  - 选中文轨后关闭应用再打开同一集：仍选中那条中文轨。之后把它换回英文轨，免得影响以后的测试。
  - 结束应用，按进程 ID 结束本次启动的进程。
- [x] **步骤 6：文档登记**：
  - 删去 T01 加的“目标规则，尚未实现”标注，按实现改写为现状。
  - `acceptance.md` 逐项写“通过 / 失败 / 未验证”和日期，截图写文件名（不链接 `tmp/`）。
  - `record.md` 写过程中的决定和问题，开头写 3～5 行摘要。
  - `status.md`：“进行中任务”保留这一行并写“等用户检查”；“未完成”加用户检查项；更新行写日期。
  - 本计划“计划状态”改为“已完成（日期，最终 SHA）”。
- [x] **步骤 7：交付**：提交文档（`docs(chinese-media): T05 record acceptance`），`git push -u origin codex/chinese-media`，`gh pr create --base main`，PR 描述写需求 ID（LIB-01、SUB-01、PLY-05）、实际验证项和未验证项，不署名。Windows CI 通过。把用户检查清单交给用户：
  - 手柄在字幕菜单的中文组里移动和选择；
  - 中文字幕的字号、行距、位置观感（沿用英文字幕的样式）；
  - 自己媒体库里其他中文命名的剧集能否识别（用户提供更多真实文件名时补成测试用例）。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态，确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 的 `codex/chinese-media` 分支上实施全部任务，每完成一个任务提交一次；全部任务和集成检查完成后开一个 PR，不按任务分别开 PR。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 本计划文件和 T01 的状态文档改动随 T01 一起提交。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次，使工作区不留本计划的未提交改动。
  - 未列入执行授权的合并、发布或部署不执行。
