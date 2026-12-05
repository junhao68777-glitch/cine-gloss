# 参考译文实施计划（TRN-24：用视频自带的中文字幕作翻译参考）

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 视频带中文字幕（内封，或同目录外挂的 srt、ass）时，翻译每一批都带上同一时段的官方中文句作参考，模型逐条决定沿用官方说法还是自己翻，并标记 `source`；“翻译”页在字幕轨下面加“参考译文”选择块（自动选、可改、按视频记住）；参考轨时间对不上时照常翻译不带参考并说明原因；参考算作翻译配置，换参考后已翻译的视频显示原译文（来自旧配置）；“请求与回复”页显示参考译文、每条对应的官方句和“沿用官方 / 自己翻 / 未标注”。不带参考时，请求、系统消息和缓存键与现在逐字节相同。

**架构：** Core 新增命名空间 `CineGloss.Core.Translation.Reference`（候选轨与分类、预处理、整体偏移、窗口、指纹，都是纯函数）；字幕加载器把中文轨和英文轨在同一次提取里读出；缓存键在带参考时加参考指纹，修订、字幕轨链接和逐条结果各加参考相关的列（迁移 `0013`、`0014`）；`BatchRunner` 按批取参考窗口、拼参考规则、解析 `source`，请求记录写入参考信息。Presentation 新增 `PlayerReference`（每个播放页一个）负责选轨、准备参考和选择块的文字；`PlayerTranslations` 按当前参考指纹解析缓存。App.Windows 在“翻译”页加参考选择块和说明行，“请求与回复”页加参考段、官方句和来源标记，全部按原型 `reference.html` 实现。

**技术栈：** .NET SDK 10.0.404；WinUI 3（`Microsoft.WindowsAppSDK.WinUI` 1.8.260803003）；`CommunityToolkit.Mvvm` 8.4.2；`Microsoft.Data.Sqlite`；测试 `xunit.v3` 4.0.3（版本见 `source/Directory.Packages.props`）。GB18030、Big5 解码用框架自带的 `System.Text.CodePagesEncodingProvider`（`SubtitleFileDecoder` 已在用它取 Windows-1252）。**不新增 NuGet 包。**

**规格：**

- 需求：`E:\watch\docs\requirements-translation.md` TRN-24（验收列是本计划的最终判据）。
- 界面：`E:\watch\docs\product-design\product-design-player-translation.md` UX-TRN-06、UX-TRN-06d；`E:\watch\docs\product-design\product-design-player-translation-trace.md` UX-TRN-17、UX-TRN-18、UX-TRN-18a；下拉菜单 `product-design-visual.md` UX-VIS-24。
- 技术方案（都标了“目标规则，尚未实现”）：`E:\watch\docs\architecture\architecture-translation-reference.md` 第 1～10 节（主规格）；`architecture-translation-cache.md` 第 1 节、第 3.1 节、第 3.3 节的 TRN-24 段；`architecture-translation.md` 第 1 节第 1 步、第 3 节的 TRN-24 段；`architecture-translation-trace.md` 第 2 节“请求组成”“参考译文”两行；`architecture.md` 第 4.1 节表格的 `media_reference_choice`、`media_translation`、`translation_revision`、`cue_result` 四行。
- 原型：`E:\watch\docs\product-design\prototypes\reference.html`（场景 1“翻译页：参考译文”，案例切换：多条中文轨 / 只有繁体 / 没有中文字幕 / 外挂时间对不上 / 翻译中 / 已翻译后换参考；场景 2“请求与回复”）。用浏览器打开即可对照。
- 小试验结论：`E:\watch\docs\tasks\2026-12-05-reference-spike\record.md`；参考规则原文已在其脚本 `E:\watch\scripts\Compare-ReferenceTranslation.cs` 第 230～242 行验证过。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。T01～T09 依次进行：T02 用 T01 的 `CueContentStats`；T03 的存储接口被 T04、T05 使用；T06 用 T01～T05 的全部 Core 接口；T07 用 T06；T08 用 T04 写入的请求记录字段。各任务共用 `TranslationFakes.cs`、`AppServices.cs` 等文件，不并行。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-12-05-reference\plan\plan.md`

**创建时间：** 2026-12-05 21:09（UTC+08:00）

**计划状态：** 已完成（2026-12-06，`451de41`）。详见[验收](../acceptance.md)。

## 规格依据

规则以上列规格文件为准，本节不重复。规划时对照代码定下的、规格里没写细或需要取舍的几点：

1. **中文轨和英文轨同一次提取。** `SubtitleLoader` 现在只提取英文和未标注语言的文字轨；改为同时提取语言为中文的文字轨（同一次 `ReadCuesAsync`，同一个 `subtitle_track_cache`）。这样菜单能显示每条中文轨的条数，分类能用内容统计，“点开始翻译时参考还在提取就等待”自然成立（英文轨和参考轨同时就绪）。`PlayerReference` 不再单独提取，只做 CPU 计算（预处理、偏移、指纹），在 UI 线程同步完成。
2. **外挂文件的“文件名去掉视频文件名后的部分”**：`ExternalSubtitleFinder` 给外挂轨加 `ExternalSuffix`（如视频 `a.mkv`、字幕 `a.chs&eng.ass` → `.chs&eng.ass`）。分类的关键词判断对外挂轨用 `ExternalSuffix`，对内封轨用 `Title`。外挂轨的语言仍不按文件名标注（第 2.1 节：外挂都是未标注，按内容判断）。
3. **解码时的“汉字字符占比”** = 解码结果里 CJK 统一表意文字（U+3400–U+4DBF、U+4E00–U+9FFF）的个数 ÷ 非 ASCII 且非空白字符的个数（分母为 0 时占比为 0）。不用全部字符作分母，因为 srt 的时间码会把真实中文字幕的占比压到 30% 以下。GB18030 和 Big5 都严格解码成功且占比相同时取 GB18030。
4. **ASS 样式名的“OP”“ED”** 按独立的大写词匹配（正则 `(?<![A-Za-z])(OP|ED)(?![A-Za-z])`，区分大小写，后面可接数字），避免 `Top`、`Default` 之类被误删；“歌词”“注释”按子串，“staff”按不区分大小写的子串。定位或动画覆盖标签指 `\pos(`、`\move(`、`\org(`、`\fad(`、`\t(`，从 `Cue.RawAss` 的文本字段（第 9 个逗号之后）里找。
5. **偏移的方向**：`OffsetEstimate.Offset` 是加到参考时间上的量，对齐后的参考时间 = 原参考时间 + `Offset`。参考轨整体比英文晚 3 秒时 `Offset` ≈ −3 秒。
6. **`q_ref` 的“本集平均每条英文对应的参考字符数”** = 平移后的参考条目中，与“第一条会发送的英文开始前 5 秒到最后一条会发送的英文结束后 5 秒”有时间重叠的条目的 `Text` 字符总数（不含 `\n`）÷ 会发送的英文条数（`TranslationItems.IsPassthrough` 为假）。在准备参考时算一次，存在 `PreparedReference.CharsPerCue`（不进指纹）。
7. **繁简特征字**（第 2.2 节“40 个左右，写死在代码里”）用下表 40 对，左繁右简：們们 這这 說说 來来 會会 為为 個个 裡里 麼么 對对 時时 從从 還还 沒没 點点 嗎吗 讓让 過过 頭头 後后 開开 關关 現现 樣样 聽听 話话 見见 覺觉 給给 經经 種种 間间 愛爱 謝谢 東东 長长 門门 問问 發发 無无。
8. **读取失败的中文轨**仍列在菜单里，条数位置写“读取失败”；自动选择只在读取成功的中文轨里按第 2.3 节排序，都失败时取第一条候选（结果为“参考未使用：读取失败”）。
9. **参考轨的名称和标签**：名称 = 轨道 `Title`（外挂轨的 `Title` 就是文件名）；没有标题时按分类写“简体中文”“繁体中文”“中英双语”。参考轨标签 `TrackLabel` = “名称 · 内封”或“名称 · 外挂”，写进 `PreparedReference.TrackLabel`、`translation_revision.reference_track_label`、请求记录和详情页头部。菜单行 = 标签 + “ · n 条”；选择块里的文字 = 菜单行，自动选中的那条再加“ · 自动选择”。条数不加千位分隔符，与上方“字幕轨”选择块（`SubtitleTrackLabel.Format`）一致；原型里的“1,203”是演示数据的格式。
10. **文案取舍**：
    - 规格表格里嵌套的‘’在界面上一律写成“”（与现有“已翻译（来自旧配置：…点“重新翻译”…）”一致）。
    - 翻译中时说明行与“模型”下方的提示共用 `TranslationModelChoice.LockedHint`（“翻译进行中，停止后才能更换”，不带句号）。
    - “参考未使用：读取失败”与时间对不上一样用琥珀色圆点和琥珀色文字。
    - 已翻译（当前显示的是已翻译的译文）时改选参考的提示用原型里的写法：“换了参考译文：点“重新翻译”才会按新参考翻译”“已改为不使用参考：点“重新翻译”才会按新设置翻译”；未翻译时用 UX-TRN-06d 的“参考译文：<名称>，下次开始翻译时生效”“不使用参考，下次开始翻译时生效”。
    - 说明行的优先顺序（与原型一致）：没有中文字幕或选了“不使用参考” → 参考未使用（时间对不上 / 读取失败）→ 翻译中 → 正常。
11. **锁定的样子**：原型里翻译中时参考、模型、思考强度三个选择块都变暗（不透明度 0.45）。现在模型和思考强度用 `IsEnabled = false`，而 `CgButtonStyle` 没有 Disabled 视觉状态，看不出变暗；本计划给 `DropdownBox` 加 `IsLocked`，三块统一用它。
12. **“请求组成”色带的颜色**：参考译文段用紫色 `#C38BFF`（规格指定）。现有的剧集背景段用 `CgTraceC2Brush`（`#C08BFF`），两段几乎同色、无法分辨，所以剧集背景段改用原型 `reference.html` 里的石板蓝 `#6E7F99`；其他段颜色不变。原型里图例和请求部分卡片上的“新”字只是原型标注，不实现；参考段的图例行底色和“官方参考译文”卡片的紫色描边要实现。
13. **请求记录里“窗口里没有参考句”**：`ReferenceSkipReason` 加 `EmptyWindow`，只用于请求记录，不出现在播放页状态里。
14. **用户消息里 `ref` 的位置**：在条目的 `text` 之后、`unlisted` 之前（与第 7.1 节示例的字段顺序一致）。
15. **参考准备好之前**（打开视频、字幕还在读取）`PlayerTranslations` 用这条轨 `media_translation.reference_fingerprint`（上次开始翻译时的参考指纹）拼缓存键，准备好后按实际指纹重新解析（`architecture-translation-cache.md` 第 3.3 节）。

## 全局约束

- 分支：执行开始时检查 `git merge-base --is-ancestor feat/polish origin/main`（先 `git fetch origin`）。已合并：从 `origin/main` 新建 `feat/reference`。未合并：从 `feat/polish` 当前提交新建 `feat/reference`，T09 开 PR 前再检查一次：那时已合并就 `git rebase --onto origin/main <feat/polish 的提交> feat/reference` 后对 `main` 开 PR，仍未合并就以 `feat/polish` 为 base 开 PR 并在正文注明依赖。第一个提交是本计划文件，之后每个任务提交一次；全部完成并通过 T09 后开一个 PR。提交信息英文、带类型前缀和任务编号（如 `feat(reference): T01 candidate tracks, offset and window`），不加 `Co-Authored-By` 或“Generated with”之类的署名行；PR 描述写做了什么、需求 ID、实际验证了什么、哪些未验证，也不署名。暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 执行前工作区已有的、与本计划无关的改动不提交、不 stash、不还原。若 `source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs` 或本计划要写的其他文件在开始时有别人未提交的改动，按“执行授权”第 3 条停下。
- `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- C# 代码：可空引用开启，警告视为错误；接口只加本计划用到的成员；不留兼容旧签名的转发方法（新增的可选参数不算）。依赖方向（`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`）：Core 不加包、不引用 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；WinUI 只在 App.Windows。新代码按职责放进本计划“文件职责”列出的文件，高内聚、低耦合：Core 的参考算法不依赖 Presentation 的文字，界面文字只在 `ReferenceText` 和视图模型里。
- 已有测试不删除、不放宽。因接口改签名而要改的测试原地改成新签名，断言的行为不变；按规格改变行为的测试原地改写，并在 PR 描述里列出（本计划已知：`ExternalSubtitleFinderTests` 里断言 `srt-1`、`ass-1` 的改为 `srt-2`、`ass-2`）。
- 文案按规格原文和本计划“规格依据”第 10 条，不自行改写。
- **前端照原型实现。** T07、T08 的界面以 `reference.html` 为准，尺寸、颜色、间距、文字、状态按各任务“界面规格”表逐项落实，不自行设计新样式、不增减元素；表里没写到的细节沿用同一面板里现有元素（如“字幕轨”选择块、现有的请求部分卡片）的样式，不另起一套。规格文档的文字与原型不同时以规格文档为准（本计划已把差异逐条写进规格依据第 10 条）。做完在 T09 截图，与原型同一案例并排对照。
- 开发启动一律用 `scripts/Start-App.ps1`，启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`，截图 `-Action Screenshot -Out tmp/reference-shots/<名称>.png`，鼠标 `-Action Click -X -Y`、按键 `-Action Key -Keys <键>`（坐标取自刚截的图）。桌面锁屏截不到图时，该项记“未验证（用户检查）”，不阻塞。模拟手柄在本机送不到应用（`docs/status.md`“未完成”），手柄项只写进用户检查清单。
- 允许写入：`E:\watch` 下的 `source/`、本计划集文件夹 `docs/tasks/2026-12-05-reference/`、`docs/status.md`、“规格”所列文档中与本任务对应的小节、`E:\watch\AGENTS.md` 文档索引表里参考译文那一格（本机文件，不入库）、`E:\watch\tmp\` 下的临时目录。改文档后每份仍不超过 20 KB。
- 禁止：新增 NuGet 包；改 `.github/workflows/`；安装软件；在 C 盘写测试或开发数据（测试临时目录一律用 `TestPaths.NewTempDirectory()`，它在 `tmp/test-runs/`）；复制真实片源进项目；把真实字幕写进会入库的路径（只允许写在 `tmp/` 下并在任务结束时删除）；读 `E:\电影翻译\private\`、`E:\电影翻译\data\`；修改 `tmp/appdata-m4-t12` 本身；打印或保存 API Key。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。T01～T08 只跑各自列出的构建和定向测试；全量测试、真实片源试验、启动应用、真实翻译、截图集中在 T09 跑一轮。界面观感、手柄操作、时间对不上的外挂字幕在应用里的样子记为“未验证（用户检查）”，不记为通过。验证只用本计划列出的命令与判据，不另加检查；计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 新建 `feat/reference` 分支并在上面提交；按“全局约束”第 1 条在需要时 rebase 到 `origin/main`；T09 推送该分支、开一个 PR、等 CI；
  - 在本机启动、关闭 CineGloss 开发构建，用 `scripts/Invoke-AppWindow.ps1` 操作它；在 `tmp/` 下复制、删除本计划用的数据目录和临时文件；
  - 只读打开 `D:\迅雷云盘\【高清剧集网发布 www.BTHDTV.com】权力的游戏.第六季[HDR+杜比视界双版本][全10集][国英多音轨+简繁英字幕].2160p.Max.WEB-DL.DDP.5.1.Atmos.DoVi.HDR.H.265-BlackTV\Game.of.Thrones.S06E03.Oathbreaker.2160p.Max.WEB-DL.DDP.5.1.Atmos.DoVi.HDR.H.265-BlackTV.mkv`（下称 S06E03）；在 T09 的显式测试里把它的简体轨平移后写成临时 srt 放在 `tmp/test-runs/` 下，测试结束删除；
  - T09 用应用里已配置的 DeepSeek Key 对 S06E03 当前自动选中的英文轨带参考翻译一整轨（遇到“已翻译（来自旧配置…）”时用“重新翻译这条字幕轨”），模型和思考强度沿用数据目录里的设置；同一轨另外最多补跑一次。
- 不做：合并 PR、推 tag、发布、改仓库设置或系统设置、在设置里改模型或打开联网搜索、对其他集或其他英文轨发起翻译、往片源目录写任何文件。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。包括：开始时本计划要写的文件有别人未提交的改动；T09 时数据目录里没有可用的 Key（应用提示未配置）；S06E03 不在上述路径。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 外挂中文 srt 是 GBK / GB18030 或 Big5 编码；英文 srt 带重音字母 | 中文按对应编码正确解码并被识别为中文候选；英文仍按 Windows-1252 | T02 `SubtitleFileDecoderTests` 三个用例 |
| 外挂中文字幕整体错开 3 秒；或时间完全对不上 | 3 秒时找回偏移照常带参考；对不上时 `TimingMismatch`，照常翻译不带参考并提示原因 | T01 `ReferenceOffsetEstimatorTests`；T06 `PlayerReferenceTests.Timing_mismatch_shows_warning`；T09 步骤 2 真实片源显式测试 |
| 老用户升级：已有缓存、链接、逐条结果 | 迁移后旧缓存照常显示，都算不带参考；没有中文字幕的视频缓存键不变 | T03 `SqliteTranslationStoreTests.Migration_0014_keeps_existing_cache`、`CacheIdentityTests.Cache_key_without_reference_matches_fixture`；T09 步骤 3 用旧数据目录启动 |
| 模型回复缺 `source`、取值非法，或 `source` 放在别的位置 | 这一条照常判定合格，记为未标注，不重试 | T04 `BatchResponseValidatorTests.Source_is_optional_and_any_order` |
| 中文轨也被提取后，英文轨的自动选择或回退选到中文轨 | 英文轨只在英文和未标注语言里选，且排除按内容是中文的未标注轨；没有英文轨时不回退到中文轨 | T01 `SubtitleTrackScorerTests.Choose_skips_unlabeled_track_that_is_chinese_by_content`；T02 `PlayerSubtitlesTrackChoiceTests.Fallback_never_picks_chinese_track` |

## 文件职责

| 文件 | 职责 | 任务 |
| --- | --- | --- |
| Core `Subtitles/SubtitleLanguage.cs`（加 `IsChinese`）、`Subtitles/CueContentStats.cs`（新）、`Subtitles/SubtitleTrackScorer.cs`、`Subtitles/SubtitleTrack.cs`（加 `init` 属性 `ExternalSuffix`，默认 `""`） | 中文语言标签、条目内容统计、英文轨排除中文、外挂后缀字段 | T01 |
| Core `Translation/Reference/`（新）：`ReferenceKind.cs`、`ReferenceTrackScorer.cs`、`ReferenceCuePreparer.cs`、`ReferenceOffsetEstimator.cs`、`ReferenceWindow.cs`、`ReferenceFingerprint.cs`、`PreparedReference.cs`、`ReferencePreparation.cs` | 候选与分类、预处理、偏移、窗口、指纹、准备结果 | T01 |
| Core `Translation/Requests/TranslationPrompt.cs` | `ReferencePromptVersion`（T01）、`ReferenceRules`、`SystemFor`（T04） | T01、T04 |
| Core `Subtitles/SubtitleLoader.cs`；Infrastructure `Subtitles/Text/SubtitleFileDecoder.cs`、`Subtitles/ExternalSubtitleFinder.cs`；Presentation `Player/Subtitles/PlayerSubtitles.cs`（回退和内容统计） | 中文轨一起提取、外挂编码与后缀 | T02 |
| Infrastructure `Storage/Migrations/0013_media_reference_choice.sql`、`0014_translation_reference.sql`（新）、`Storage/SqliteReferenceChoiceRepository.cs`（新）、`Storage/SqliteTranslationStore.cs`；Core `Abstractions/IReferenceChoiceRepository.cs`（新）、`Translation/TranslationTypes.cs`、`Translation/Cache/ITranslationStore.cs`、`Cache/TrackLink.cs`、`Cache/CacheIdentity.cs`；`tests/Shared/TranslationFakes.cs` | 参考选择、参考列、逐条来源、缓存键 | T03 |
| Core `Translation/Requests/TranslationRequestBuilder.cs`、`Validation/BatchResponseValidator.cs`、`Running/BatchRunner.cs`、`Running/BatchWork.cs`、`Tracing/TraceRecord.cs` | 请求里的参考、`source` 解析、按批窗口、请求记录 | T04 |
| Core `Translation/Batching/TokenEstimator.cs`、`Batching/BatchPlanner.cs`、`Queue/TranslationJob.cs`、`Queue/TranslationQueue.cs`、`Queue/TranslationSnapshots.cs` | `q_ref`、带参考的缓存键、链接指纹、按指纹显示 | T05 |
| Presentation `Text/ReferenceText.cs`（新）、`Player/Translation/PlayerReference.cs`（新）、`Player/Translation/PlayerTranslations.cs`、`Player/Translation/TranslationPanelViewModel.cs`、`Player/Subtitles/PlayerSubtitles.cs`（接线） | 选择块数据和文字、按参考解析缓存、状态行 | T06 |
| App.Windows `Themes/Theme.xaml`（加画刷）、`Controls/DropdownBox.xaml(.cs)`、`Controls/TranslationPanel.xaml(.cs)`、`Pages/PlayerPage.xaml.cs`、`AppServices.cs` | 参考选择块和说明行 | T07 |
| Presentation `Player/Translation/Trace/TraceViewTypes.cs`、`CompositionBand.cs`、`TraceRequestParts.cs`、`CueComparison.cs`、`RequestTraceViewModel.cs`；App.Windows `Controls/RequestTraceOverlay.xaml(.cs)` | 请求与回复页的参考译文 | T08 |
| `source/tests/CineGloss.Infrastructure.Tests/Translation/RealReferenceTrial.cs`（新，显式测试）；文档 | 真实片源检查、文档登记 | T09 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 参考轨候选、分类、预处理、偏移、窗口、指纹（Core 纯函数）；英文轨排除中文 | 无 | 上表 T01 行及对应测试 |
| T02 | 中文轨随英文轨提取；外挂编码、后缀和提取器版本 | T01 | 上表 T02 行及对应测试 |
| T03 | 迁移、参考选择仓储、参考列、逐条来源、缓存键 | 无 | 上表 T03 行；`ITranslationStore` 的调用方只改签名 |
| T04 | 参考规则、用户消息、`source` 解析、按批窗口、请求记录 | T01、T03 | 上表 T04 行及对应测试 |
| T05 | `q_ref`、任务与队列按参考指纹工作 | T03、T04 | 上表 T05 行；调用方 `PlayerTranslations`、`TranslationTasksViewModel` 等只改签名 |
| T06 | `PlayerReference`、按参考解析缓存、状态行和开始提示 | T01～T05 | 上表 T06 行及对应测试 |
| T07 | “翻译”页参考选择块（照原型） | T06 | 上表 T07 行 |
| T08 | “请求与回复”页参考显示（照原型） | T04 | 上表 T08 行及对应测试 |
| T09 | 全量测试、真实片源与真实翻译、截图对照、文档登记、PR | T01～T08 | 文档、显式测试、`tmp/` |

## T01：参考轨候选、分类、预处理、偏移、窗口与指纹

**目标与验收：** 第 2.1～2.3、3、4、6（指纹）、7.1（窗口）节的规则都由 Core 纯函数实现并有测试；英文轨自动选择排除按内容是中文的未标注轨。

**结果：** 296f7e5；Debug 构建 0 警告，48 项定向测试通过。

**阅读入口：** `architecture-translation-reference.md` 第 2～4 节、第 6 节、第 7.1 节、第 10.1 节 Core 部分；本计划规格依据第 3～9 条；`source/CineGloss.Core/Subtitles/SubtitleTrackScorer.cs`、`CueText.cs`、`Cue.cs`、`AssText.cs`；`source/CineGloss.Core/Translation/Requests/TranslationItems.cs`（`IsPassthrough`）。

**接口（Core）：**

```csharp
// Subtitles/SubtitleLanguage.cs
public static bool IsChinese(string? language); // 去空白、不区分大小写：zh、chi、zho、cmn、yue，或以 "zh-" 开头

// Subtitles/CueContentStats.cs
public sealed record CueContentStats(int CueCount, int NonEmptyLines, int CjkLines, int LatinLines,
    int MixedCues, int TraditionalChars, int SimplifiedChars)
{
    public bool LooksChinese { get; }              // NonEmptyLines > 0 && CjkLines >= 0.3 * NonEmptyLines
    public static CueContentStats From(IReadOnlyList<Cue> cues);
    public static bool HasCjk(string text);        // U+3400–U+4DBF 或 U+4E00–U+9FFF
}

// Subtitles/SubtitleTrackScorer.cs（加第三个可选参数）
public static string? Choose(IReadOnlyList<SubtitleTrack> tracks, IReadOnlyDictionary<string, int>? cueCounts,
    IReadOnlyDictionary<string, CueContentStats>? stats = null);

// Translation/Requests/TranslationPrompt.cs
public const int ReferencePromptVersion = 1;

// Translation/Reference/（命名空间 CineGloss.Core.Translation.Reference）
public enum ReferenceKind { Simplified, Traditional, Bilingual }
public sealed record ReferenceCandidate(SubtitleTrack Track, ReferenceKind Kind, int? CueCount); // CueCount 为空 = 没读出来
public static class ReferenceTrackScorer
{
    public static IReadOnlyList<ReferenceCandidate> Candidates(IReadOnlyList<SubtitleTrack> tracks,
        string translationTrackId, IReadOnlyDictionary<string, CueContentStats>? stats); // 按原始轨道顺序
    public static ReferenceKind Classify(SubtitleTrack track, CueContentStats? stats);
    public static ReferenceCandidate? AutoSelect(IReadOnlyList<ReferenceCandidate> candidates, int englishCueCount);
}
public sealed record ReferenceCue(int Rid, TimeSpan Start, TimeSpan End, string Text);
public static class ReferenceCuePreparer
{
    public static IReadOnlyList<ReferenceCue> Prepare(IReadOnlyList<Cue> cues, ReferenceKind kind);
}
public sealed record OffsetEstimate(TimeSpan Offset, double MatchRatio, bool Usable);
public static class ReferenceOffsetEstimator
{
    public static OffsetEstimate Estimate(IReadOnlyList<Cue> english, IReadOnlyList<ReferenceCue> reference);
}
public sealed record PreparedReference(string TrackId, string TrackLabel, IReadOnlyList<ReferenceCue> Cues,
    TimeSpan Offset, string Fingerprint)
{
    public double CharsPerCue { get; init; }       // 规格依据第 6 条
}
public enum ReferenceSkipReason { NoChineseTrack, UserDisabled, ReadFailed, TimingMismatch, EmptyWindow }
public abstract record ReferenceState
{
    public sealed record Unavailable(ReferenceSkipReason Reason) : ReferenceState;
    public sealed record Ready(PreparedReference Reference) : ReferenceState;
}
public static class ReferenceFingerprint
{
    public static string Compute(IReadOnlyList<ReferenceCue> shiftedCues); // = Compute(cues, TranslationPrompt.ReferencePromptVersion)
    public static string Compute(IReadOnlyList<ReferenceCue> shiftedCues, int promptVersion);
}
public static class ReferencePreparation
{
    public static ReferenceState Prepare(ReferenceCandidate candidate, string trackLabel,
        IReadOnlyList<Cue> referenceCues, IReadOnlyList<Cue> englishCues);
}
public sealed class ReferenceWindow
{
    public static ReferenceWindow Empty { get; }
    public IReadOnlyList<ReferenceCue> Cues { get; }                        // 按 Rid 升序
    public IReadOnlyDictionary<int, IReadOnlyList<int>> RefsByCue { get; } // 英文 Cue.Index → Rid 升序；没有 ref 的条目不出现
    public bool IsEmpty => Cues.Count == 0;
    public static ReferenceWindow Select(PreparedReference reference, IReadOnlyList<Cue> items);
}
```

**规则要点（实现时对照）：**

- `CueContentStats.From`：每条先 `CueText.ForDisplay`，按 `\n` 切行、去首尾空白、丢空行；有非空行的条目才计入 `CueCount`。“汉字行”= 含 CJK；“字母行”= 含 ASCII 字母且不含 CJK；`MixedCues` = 同时有汉字行和字母行的条目数；繁简特征字按规格依据第 7 条逐字计数。
- `Candidates`：排除 `Format == Graphic`、`Id == translationTrackId`、`SubtitleTrackScorer.LooksForced` 为真的轨；`IsChinese(Language)` 直接入选；`IsEnglish` 不入选；`IsUnknown` 且 `stats` 里有它并 `LooksChinese` 才入选；其他语言不入选。`CueCount` 取 `stats[id].CueCount`，没有统计为空。
- `Classify`：关键词文本 = `track.IsExternal ? track.ExternalSuffix : track.Title`（`ExternalSuffix` 在 T02 加；T01 先在 `SubtitleTrack` 上加这个 `init` 属性，T02 由 `ExternalSubtitleFinder` 赋值）。关键词按第 2.2 节第 1 条的顺序（双语 → 繁体 → 简体）不区分大小写匹配；看不出时：`MixedCues > 0.6 × CueCount` 为双语，否则 `TraditionalChars > 1.5 × SimplifiedChars` 为繁体，否则简体；没有统计时为简体。
- `AutoSelect`：只在 `CueCount` 不为空的候选里排序（规格依据第 8 条）：分类（简体 0、双语 1、繁体 2）→ 关键词文本含“特效”“effect”“forced”“sign”“歌词”（不区分大小写）的排后 → `|CueCount − englishCueCount|` 升序 → 原始顺序。没有读出的候选时返回 `candidates.FirstOrDefault()`。
- `ReferenceCuePreparer.Prepare`：按第 3 节；“只含拉丁字母、数字和标点的行” = 行里每个字符都是 ASCII，或 `char.IsPunctuation` / `char.IsSymbol` / 空白；ASS 规则按规格依据第 4 条（`RawAss` 为空的条目不做 ASS 规则）。`Rid = Cue.Index`，输出按 `Start` 升序。
- `Estimate`：第 4 节。英文只取 `!TranslationItems.IsPassthrough(cue.Text)`；参考按开始时间排序后用二分查找取 ±10 秒内的条目；直方图格 = `Math.Floor(差值毫秒 / 100)`，差值 = 参考开始 − 英文开始；计数最多的格（并列取 |格| 小的）及左右两格里差值的中位数为 `d`，候选偏移 = −`d`；匹配率按规格依据第 5 条的方向平移后计算；候选比 0 高出至少 0.03 才取候选。英文或参考为空时返回 `(0, 0, false)`。
- `ReferenceFingerprint.Compute`：要哈希的字符串 = `promptVersion`，再依次接每条的 `Rid`、`(long)Math.Round(Start.TotalMilliseconds)`、`(long)Math.Round(End.TotalMilliseconds)`、`Text`，各项之间用 `\n` 连接（`InvariantCulture`）；UTF-8 后 SHA-256，小写十六进制（同 `CacheIdentity` 的 `Convert.ToHexStringLower`）。
- `ReferencePreparation.Prepare`：`ReferenceCuePreparer.Prepare(referenceCues, candidate.Kind)` → `Estimate(englishCues, prepared)`；不可用返回 `Unavailable(TimingMismatch)`；可用时把每条加 `Offset` 后按 `Start` 排序，算指纹和 `CharsPerCue`，返回 `Ready(new PreparedReference(candidate.Track.Id, trackLabel, shifted, offset, fingerprint) { CharsPerCue = … })`。
- `ReferenceWindow.Select`：第 7.1 节。窗口 = [`items` 最早开始 − 5 秒, 最晚结束 + 5 秒]；参考条目 `End > 窗口开始 && Start < 窗口结束` 即入窗口；`ref` 要求重叠 ≥ 200 毫秒（`Min(End) − Max(Start) >= 200ms`）；上限 `Math.Max(10, 3 × items.Count)`，超出时先留被引用的（全部保留，即使超过上限），其余按 `|(Start+End)/2 − 窗口中心|` 从近到远补满；最后按 `Rid` 升序。`items` 为空或窗口里没有参考时返回 `Empty`；被裁掉的参考条目不出现在任何 `ref` 里。

**测试（`source/tests/CineGloss.Core.Tests/`）：**

- `Subtitles/CueContentStatsTests.cs`：`Counts_lines_and_mixed_cues`（条目 `"天黑前\nBefore dark"`、`"<i>LIGHTHOUSE</i>"`、`"們說"`、`""` → `CueCount == 3`、`CjkLines == 2`、`LatinLines == 2`、`MixedCues == 1`、`TraditionalChars == 2`、`SimplifiedChars == 0`）。
- `Subtitles/SubtitleTrackScorerTests.cs` 加 `Choose_skips_unlabeled_track_that_is_chinese_by_content`：`eng` 的 `"1"`（100 条）和未标注的 `"2"`（150 条，统计 `LooksChinese`）→ 返回 `"1"`；不传统计时返回原结果。
- `Translation/Reference/ReferenceTrackScorerTests.cs`：
  - `Candidates_take_chinese_labels_and_chinese_content`：`mkv:2`（eng，翻译轨）、`mkv:3`（chi，“Simplified”）、`mkv:4`（chi，“Forced”）、`mkv:5`（chi，Graphic）、`file:a.zh.srt`（未标注，`LooksChinese`）、`file:a.srt`（未标注，纯英文）→ `["mkv:3", "file:a.zh.srt"]`。
  - `Unlabeled_track_needs_thirty_percent_chinese_lines`：`CjkLines` 29/100 不入选，30/100 入选。
  - `Classify_uses_title_then_content`：标题“中英双语”→ Bilingual；“繁體中文 CHT”→ Traditional；“chs”→ Simplified；外挂后缀 `.chs&eng.ass` → Bilingual；无标题时 `MixedCues` 61/100 → Bilingual，`Traditional 31 / Simplified 20` → Traditional，`30 / 20` → Simplified。
  - `AutoSelect_prefers_simplified_then_bilingual_then_traditional`、`AutoSelect_puts_effect_tracks_last_and_prefers_close_count`（英文 810 条：“简体中文 特效”805 条与“简体中文”1402 条 → 后者；两条普通简体 790 与 1400 → 790）、`AutoSelect_skips_unread_tracks`（简体未读出、繁体读出 → 繁体；全部未读出 → 第一条）。
- `Translation/Reference/ReferenceCuePreparerTests.cs`：`Bilingual_keeps_only_chinese_lines`（`"天黑前\nBefore dark"` → `"天黑前"`）；`Drops_latin_only_lines_and_empty_cues`（简体 `"LIGHTHOUSE\n灯塔"` → `"灯塔"`，`"LIGHTHOUSE"` 整条丢弃，`Rid` 等于原 `Cue.Index`）；`Ass_drops_signs_and_op_ed_styles`（带 `{\pos(10,10)}` 且文本为假名“ドア”的事件丢弃、不带定位的“ドア”保留；样式 `OP`、`ED2`、`Staff`、`歌词` 的事件即使含汉字也丢弃；样式 `Top`、`Default` 保留）。
- `Translation/Reference/ReferenceOffsetEstimatorTests.cs`（合成英文轨：300 条，第 i 条间隔 `1.6 + ((i*7) % 11) * 0.37` 秒，时长 `1.2 + ((i*5) % 7) * 0.25` 秒，文本 `"Line {i}."`；参考轨同样的时间加平移，文本“第 i 句”）：`Finds_global_shift`（`[Theory]` 平移 0、+2500、−7000、+3000 毫秒 → `Math.Abs(Offset + 平移) <= 100ms`，`Usable`）；`Jitter_without_shift_keeps_zero`（每条按 +250、−250、+150、−150、+300、−300 毫秒循环抖动 → `Offset == 0`、`Usable`）；`Unrelated_timing_is_not_usable`（参考时间镜像：`T − End`、`T − Start`，`T` 为最后一条结束 → `Usable` 为假）；`Empty_reference_is_not_usable`。
- `Translation/Reference/ReferenceWindowTests.cs`：`Window_spans_five_seconds_around_items`（结束正好等于窗口开始的参考不入窗口，开始比窗口结束早 1 毫秒的入窗口）；`Ref_hints_need_200ms_overlap`（重叠 200 毫秒有 `ref`，199 毫秒没有）；`Cap_keeps_referenced_then_nearest`（2 条英文、窗口里 14 句参考、其中 3 句被引用 → 结果 10 句，含那 3 句和离中心最近的 7 句，按 `Rid` 升序）；`Empty_when_no_reference_in_window`；`Repair_uses_only_given_items`（只传第 12 条时窗口按它自己的时间取）。
- `Translation/Reference/ReferencePreparationTests.cs`：`Prepare_shifts_and_fingerprints`（参考整体晚 3 秒 → `Ready`，`Offset` ≈ −3 秒，`Cues` 已平移且按开始排序，`CharsPerCue > 0`，`TrackId`、`TrackLabel` 原样）；`Prepare_reports_timing_mismatch`；`Fingerprint_changes_with_text_time_or_version`（改一个字、平移 1 毫秒、`Compute(cues, 2)` 都与基准不同；`Compute(cues) == Compute(cues, 1)`；64 位小写十六进制）；`Kind_does_not_change_fingerprint`（同一份纯简体文本按 Simplified 与 Traditional 准备，指纹相同）。

### 实施步骤

- [x] **步骤 1：开分支并提交计划**（目录 `E:\watch`）：按“全局约束”第 1 条确定起点，`git switch -c feat/reference <起点>`；暂存 `docs/tasks/2026-12-05-reference/plan/plan.md`，提交 `docs(reference): add TRN-24 implementation plan`。
- [x] **步骤 2：写测试**：新建上列测试文件，按测试名写关键断言。
- [x] **步骤 3：实现**：按“接口”和“规则要点”新建和修改 Core 文件。
- [x] **步骤 4：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CineGloss.Core.Tests.Translation.Reference|FullyQualifiedName~CueContentStatsTests|FullyQualifiedName~SubtitleTrackScorerTests|FullyQualifiedName~ProjectDependencyTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

**失败与回滚：** `Finds_global_shift` 误差超过 100 毫秒时检查直方图差值方向和中位数取法，不放宽误差；`Unrelated_timing_is_not_usable` 仍可用时检查合成数据的间隔是否真的不规则，不改 0.8 门槛。

## T02：中文轨随英文轨提取；外挂编码、后缀和提取器版本

**目标与验收：** 中文字幕轨在打开视频时和英文轨同一次提取并缓存；外挂 GB18030、Big5 中文字幕正确解码；英文轨的自动选择和回退不会选到中文轨。

**结果：** b56f830；Debug 构建 0 警告，60 项定向测试通过。

**阅读入口：** `architecture-translation-reference.md` 第 2.1、2.4 节；本计划规格依据第 1～3 条；`source/CineGloss.Core/Subtitles/SubtitleLoader.cs`、`source/CineGloss.Infrastructure/Subtitles/Text/SubtitleFileDecoder.cs`、`source/CineGloss.Infrastructure/Subtitles/ExternalSubtitleFinder.cs`、`source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`（`ApplyLoaded`）。

**改动：**

- `SubtitleLoader.LoadAsync`：候选改为 `Format != Graphic && (SubtitleLanguage.IsEnglishOrUnknown(Language) || SubtitleLanguage.IsChinese(Language))`，其余不变（同一次 `ReadCuesAsync`、同一份缓存）。
- `SubtitleFileDecoder.Decode`：BOM → 严格 UTF-8 → 严格 GB18030（代码页 54936）→ 严格 Big5（代码页 950）→ Windows-1252。严格解码用 `CodePagesEncodingProvider.Instance.GetEncoding(cp, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)`，失败抛 `DecoderFallbackException`。GB18030、Big5 的结果按规格依据第 3 条算占比：两者都成功取占比高的（相同取 GB18030），只有一个成功取它；取到的占比低于 0.3 时用 Windows-1252。
- `ExternalSubtitleFinder`：提取器版本改为 `srt-2`、`ass-2`；每条外挂轨设 `ExternalSuffix = fileName[stem.Length..]`（如 `.chs&eng.ass`、`.srt`）。
- `PlayerSubtitles.ApplyLoaded`：算 `stats = result.Loaded` 每条的 `CueContentStats.From(cues)`，传给 `SubtitleTrackScorer.Choose(result.Tracks, cueCounts, stats)`；最后的回退循环只考虑 `SubtitleLanguage.IsEnglishOrUnknown(track.Language)` 的轨。

**测试：**

- `source/tests/CineGloss.Infrastructure.Tests/Subtitles/SubtitleFileDecoderTests.cs`：`Decodes_gb18030_chinese_srt`（一段含“人”“前”的简体 srt 用 GB18030 编码 → 原文）；`Decodes_big5_chinese_srt`（一段繁体 srt 用 Big5 编码 → 原文）；`Accented_english_stays_windows_1252`（`"1\r\n00:00:01,000 --> 00:00:02,000\r\nCaf\u00e9 au lait\r\n"` 用 1252 编码 → 原文）。
- `ExternalSubtitleFinderTests.cs` 加 `Records_suffix_and_new_versions`（视频 `a.mkv`，文件 `a.chs&eng.ass`、`a.srt` → 后缀 `.chs&eng.ass`、`.srt`，版本 `ass-2`、`srt-2`）；原有断言 `srt-1`、`ass-1` 的改成新版本。
- `source/tests/CineGloss.Core.Tests/Subtitles/SubtitleLoaderTests.cs` 加 `Loads_chinese_tracks_in_same_read`（轨道 eng、chi、fre、chi 图形 → `ReadCuesAsync` 只调用一次，参数为 eng 和 chi 两条）。
- `source/tests/CineGloss.Presentation.Tests/Player/PlayerSubtitlesTrackChoiceTests.cs` 加 `Fallback_never_picks_chinese_track`（只读出 chi 轨 → `SelectedTrack` 为空、`Status == NoCandidates`）和 `Auto_choice_skips_unlabeled_chinese_srt`（eng 轨 100 条、未标注外挂中文 150 条 → `AutoTrackId` 是 eng 轨）。

### 实施步骤

- [x] **步骤 1：写测试**，按上列测试名写关键断言。
- [x] **步骤 2：实现**上列改动。
- [x] **步骤 3：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SubtitleFileDecoderTests|FullyQualifiedName~ExternalSubtitleFinderTests|FullyQualifiedName~LocalSubtitleSourceTests|FullyQualifiedName~SrtParserTests"
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~SubtitleLoaderTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerSubtitles"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

**失败与回滚：** `Decodes_big5_chinese_srt` 被判成 GB18030 时，打印两者的占比核对规格依据第 3 条的分母；仍分不开时换一段更长、更常见的繁体句子，不改解码顺序。

## T03：迁移、参考选择仓储、参考列、逐条来源与缓存键

**目标与验收：** 参考选择按视频保存；修订、链接、逐条结果带上参考列，旧数据升级后照常显示；不带参考时缓存键与现在逐字节相同。

**结果：** d9cfa14。Debug 构建 0 警告，62 项定向测试通过。

**阅读入口：** `architecture-translation-reference.md` 第 5、8 节和第 7.3 节第 3 条；`architecture-translation-cache.md` 第 1 节；`source/CineGloss.Infrastructure/Storage/SqliteSubtitleChoiceRepository.cs`（照它写选择仓储）、`SqliteTranslationStore.cs`；`source/CineGloss.Core/Translation/Cache/`；`source/tests/Shared/TranslationFakes.cs` 的 `MemoryTranslationStore`；`SqliteTranslationStoreTests.Migration_0012_keeps_existing_links`（迁移测试的写法）。

**接口：**

```csharp
// Core/Abstractions/IReferenceChoiceRepository.cs
public enum ReferenceChoiceMode { Track, None }
public sealed record ReferenceChoice(string MediaId, ReferenceChoiceMode Mode, string TrackId); // None 时 TrackId 为 ""
public interface IReferenceChoiceRepository
{
    ReferenceChoice? Find(string mediaId);
    void Save(ReferenceChoice choice);
}

// Core/Translation/TranslationTypes.cs
public enum CueSource { Unmarked, Official, Own }
public sealed record CueResult(int CueIndex, string Translation, IReadOnlyList<Gloss> Glosses)
{
    public CueSource Source { get; init; }
}

// Core/Translation/Cache/ITranslationStore.cs
public sealed record RevisionReference(string Fingerprint, string TrackLabel);
// TranslationRevision 加：public RevisionReference? Reference { get; init; }  // 列为空串时为 null
// CreateBuilding 末尾加参数：RevisionReference? reference

// Core/Translation/Cache/TrackLink.cs
// TrackLink 加：public string ReferenceFingerprint { get; init; } = "";

// Core/Translation/Cache/CacheIdentity.cs（改签名）
public static string CacheKey(string sourceHash, string fingerprint, string referenceFingerprint);
// referenceFingerprint 为空：Sha256Hex($"{sourceHash}\n{fingerprint}")（与现在相同）
// 否则：Sha256Hex($"{sourceHash}\n{fingerprint}\n{referenceFingerprint}")
```

- 迁移 `0013_media_reference_choice.sql`：

```sql
CREATE TABLE media_reference_choice (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  mode TEXT NOT NULL CHECK (mode IN ('track','none')),
  track_id TEXT NOT NULL DEFAULT ''
);
```

- 迁移 `0014_translation_reference.sql`：

```sql
ALTER TABLE translation_revision ADD COLUMN reference_fingerprint TEXT NOT NULL DEFAULT '';
ALTER TABLE translation_revision ADD COLUMN reference_track_label TEXT NOT NULL DEFAULT '';
ALTER TABLE media_translation ADD COLUMN reference_fingerprint TEXT NOT NULL DEFAULT '';
ALTER TABLE cue_result ADD COLUMN source TEXT NOT NULL DEFAULT '';
```

- `SqliteReferenceChoiceRepository(SqliteDatabase database)`：写法照 `SqliteSubtitleChoiceRepository`（`INSERT … ON CONFLICT(media_id) DO UPDATE`），`mode` 存 `track` / `none`。
- `SqliteTranslationStore`：`Find`、`LatestReadyForSource` 读两列参考（空串 → `Reference = null`）；`CreateBuilding` 写入；`SaveResults` 写 `source`（`Official` → `official`，`Own` → `own`，`Unmarked` → 空串），`LoadResults` 读回；`LinkMedia` 的插入和 `DO UPDATE SET` 都带 `reference_fingerprint`；`LinkedTracks` 读出。
- 调用方改签名：`CacheIdentity.CacheKey` 现有调用（`TranslationJob`、`TranslationQueue`）先传 `""`，T05 再接参考指纹；`CreateBuilding` 现有调用先传 `null`；`MemoryTranslationStore` 跟着存取这些字段。

**测试：**

- `source/tests/CineGloss.Core.Tests/Translation/CacheIdentityTests.cs` 加：`Cache_key_without_reference_matches_fixture`（`CacheKey("abc", "def", "") == "d53d6b91af7caf8fe3d8021f116270137c0079d579a1e16965da80c2ed138ffb"`，即改动前公式的输出）；`Reference_fingerprint_changes_cache_key`（`"r1"`、`"r2"` 各不相同，且都不等于上面的夹具）。
- `source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteTranslationStoreTests.cs` 加：`Migration_0014_keeps_existing_cache`（照 `Migration_0012_keeps_existing_links`：迁到 12，插入 ready 修订、一条 `cue_result`、一条链接，再迁到最新 → `Find` 的 `Reference` 为空，`LoadResults` 的 `Source == Unmarked`，`LinkedTracks` 的 `ReferenceFingerprint == ""`）；`Saves_reference_columns`（`CreateBuilding(…, new RevisionReference("fp", "简体中文 · 内封"))` 读回相同；三种 `Source` 往返；`LinkMedia` 带 `"fp"` 后再带 `"fp2"`，`LinkedTracks` 读到 `"fp2"`）。
- `source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteReferenceChoiceRepositoryTests.cs`（新）：`Saves_and_finds_choice`（先存 Track `mkv:4`，再存 None，`Find` 读到 None、`TrackId == ""`；没存过的视频返回 null）。

### 实施步骤

- [x] **步骤 1：写测试**（先写 `Cache_key_without_reference_matches_fixture`，用当前未改动的两参数版本运行一次确认夹具正确；若不相等，把夹具换成当前代码的实际输出并在“结果”行注明）。
- [x] **步骤 2：实现**迁移、仓储、类型和存储改动，调用方改签名。
- [x] **步骤 3：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CacheIdentityTests|FullyQualifiedName~TranslationCacheTests|FullyQualifiedName~TranslationQueueTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteTranslationStoreTests|FullyQualifiedName~SqliteReferenceChoiceRepositoryTests|FullyQualifiedName~SqliteMigratorTests|FullyQualifiedName~SqliteTranslationCacheMaintenanceTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T04：参考规则、用户消息、`source` 解析、按批窗口与请求记录

**目标与验收：** 带参考的批次在系统消息后接参考规则、用户消息里有 `reference` 和 `ref`；回复的 `source` 被解析并写进逐条结果和请求记录；不带参考或窗口为空时请求与现在逐字节相同。

**结果：** bc50479。Debug 构建 0 警告，83 项定向测试通过，无参考的系统消息与用户消息均通过原实现夹具。

**阅读入口：** `architecture-translation-reference.md` 第 7.1～7.3 节、第 9 节；`architecture-translation-trace.md` 第 2 节；本计划规格依据第 13、14 条；`source/CineGloss.Core/Translation/Requests/TranslationRequestBuilder.cs`、`Validation/BatchResponseValidator.cs`、`Running/BatchRunner.cs`（`RunAsync` 第 40～60 行、`SaveTrace`）、`Tracing/TraceRecord.cs`；测试替身 `tests/Shared/TranslationFakes.cs` 的 `FakeChatTransport`。

**接口与规则：**

- `TranslationPrompt`：
  - `public static string ReferenceRules { get; }`：逐字取 `E:\watch\scripts\Compare-ReferenceTranslation.cs` 第 230～242 行的 `ReferenceRules` 原始字符串（以空行开头，即值以 `"\nReference subtitles:\n12. "` 开头，以 `{"id":120,"source":"official","translation":"……","glosses":[]}.` 结尾），加 `.ReplaceLineEndings("\n")`。
  - `public static string SystemFor(bool withReference) => withReference ? System + ReferenceRules : System;`
- `TranslationRequestBuilder.BuildUserWithParts(…, IReadOnlyList<Cue> after, ReferenceWindow? reference = null)`（`BuildUser` 同样加参数并转交）：`reference` 为空或 `IsEmpty` 时输出与现在完全相同（5 个部分）。否则在 `glossary` 之后、`context_before` 之前写 `"reference":[{"rid":…,"text":…}]`（记部分 `TracePartName.Reference`，`Count` = 条数，部分数组按写入顺序共 6 个），`items` 的元素在 `text` 之后写 `"ref":[…]`（`RefsByCue` 里有这个 `Id` 才写）。
- `TracePartName` 加 `Reference`（放在枚举末尾，避免改变已存记录里的数值含义；记录用字符串枚举存，名字不能改）。
- `BatchResponseValidator`：每个元素可选读 `source`（字符串 `"official"` → `Official`，`"own"` → `Own`，其他或缺失 → `Unmarked`），赋给 `CueResult.Source` 和对应 `TraceCue.Source`；判定逻辑不变。
- `TraceRecord.cs` 加：

```csharp
public sealed record TraceReferenceLine(int Rid, string Text);
public sealed record TraceReference(string TrackLabel, long OffsetMs, string Fingerprint, IReadOnlyList<TraceReferenceLine> Lines);
// TraceRecord：public TraceReference? Reference { get; init; }  public ReferenceSkipReason? ReferenceSkipped { get; init; }
// TraceCue：public IReadOnlyList<int> Refs { get; init; } = [];  public CueSource Source { get; init; }
// TraceConfig：public int? ReferencePromptVersion { get; init; }
```

- `BatchWork` 加 `public PreparedReference? Reference { get; init; }`、`public ReferenceSkipReason? ReferenceSkip { get; init; }`。
- `BatchRunner.RunAsync` 每次尝试：用本次要发送的条目（`pending` 对应的 `Cue`）算 `window = work.Reference is { } r ? ReferenceWindow.Select(r, pendingCues) : ReferenceWindow.Empty`；`system = TranslationPrompt.SystemFor(!window.IsEmpty)`；`BuildUserWithParts(…, window.IsEmpty ? null : window)`；估算输入和 `ChatRequest` 都用这个 `system`。请求记录：窗口非空时 `Reference = new TraceReference(r.TrackLabel, (long)Math.Round(r.Offset.TotalMilliseconds), r.Fingerprint, 窗口条目)`、`Config.ReferencePromptVersion = TranslationPrompt.ReferencePromptVersion`、`Composition.SystemChars = system.Length`，每个 `TraceCue` 的 `Refs` 取 `window.RefsByCue`；窗口为空时 `ReferenceSkipped = work.Reference is null ? work.ReferenceSkip : ReferenceSkipReason.EmptyWindow`。

**测试：**

- `source/tests/CineGloss.Core.Tests/Translation/TranslationRequestBuilderTests.cs` 加：
  - `System_prompt_matches_fixture`：`TranslationPrompt.System.Length == 2523`，其 UTF-8 的 SHA-256 小写十六进制为 `f706e72ae45ff53e0641f9df0b455730c3c9cbeebbe6fee75a09a014f5322d03`；`ReferenceEquals(TranslationPrompt.SystemFor(false), TranslationPrompt.System)`；`SystemFor(true) == System + ReferenceRules`；`ReferenceRules` 以 `"\nReference subtitles:\n12. "` 开头且含 `{"id":120,"source":"official","translation":"……","glosses":[]}`。
  - `Without_reference_output_is_unchanged`：输入 `new SeriesGlossary("bg", [new GlossaryEntry("Hale", "黑尔", null)])`、前文 `Cue(0, 0s, 1s, "Hi.", null)`、条目 `TranslationItem(1, "Go now.", ["go"])`、后文 `Cue(2, 3s, 4s, "Bye.", null)`；`reference` 为 null 和为 `ReferenceWindow.Empty` 时 JSON 都等于 `{"series_background":"bg","glossary":[{"source":"Hale","target":"黑尔"}],"context_before":[{"id":0,"text":"Hi."}],"items":[{"id":1,"text":"Go now.","unlisted":["go"]}],"context_after":[{"id":2,"text":"Bye."}]}`，部分数为 5。
  - `With_reference_writes_reference_and_ref`：`reference` 在 `glossary` 与 `context_before` 之间；有 `ref` 的条目为 `{"id":1,"text":"Go now.","ref":[31],"unlisted":["go"]}`；没有 `ref` 的条目不写该字段；部分数为 6，参考部分 `Count == 2`。
  - `Parts_cover_field_values`：带参考时每个部分 `json.Substring(Start, Length)` 都能单独解析为 JSON，数组部分的元素数等于 `Count`。
- `BatchResponseValidatorTests.cs` 加 `Source_is_optional_and_any_order`：四个元素分别为 `source` 在 `id` 后的 `"official"`、在 `glosses` 后的 `"own"`、没有 `source`、`"source":"maybe"` → 四条都合格，`Source` 依次为 Official、Own、Unmarked、Unmarked，`Reports` 里相同。
- `BatchRunnerTests.cs` 加：`Without_reference_sends_unchanged_prompt`（`FakeChatTransport` 收到的 `System == TranslationPrompt.System`，用户消息不含 `"reference"`、`"ref"`）；`With_reference_sends_window_and_rules`（参考覆盖本批 → `System == SystemFor(true)`，用户消息含 `"reference"`，保存的 `TraceRecord.Reference.Lines` 非空、`TraceCue.Refs` 非空，回复带 `source` 时 `CueResult.Source` 为对应值）；`Empty_window_sends_without_reference`（参考都在 1 小时之后 → `System == TranslationPrompt.System`，`ReferenceSkipped == EmptyWindow`）。

### 实施步骤

- [x] **步骤 1：写测试**。先写 `System_prompt_matches_fixture` 的前两条断言和 `Without_reference_output_is_unchanged`，在未改动的代码上运行一次确认夹具正确；不相等时以当前代码的实际输出为准替换夹具，并在“结果”行注明。
- [x] **步骤 2：实现**上列改动。
- [x] **步骤 3：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TranslationRequestBuilderTests|FullyQualifiedName~BatchResponseValidatorTests|FullyQualifiedName~BatchRunnerTests|FullyQualifiedName~TraceRecorderTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteRequestTraceStoreTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~CineGloss.Presentation.Tests.Player.Trace"
```

预期：构建 0 警告；测试全部通过（请求记录的已有测试不受新字段影响）。提交，填“结果”行。

## T05：`q_ref`、任务与队列按参考指纹工作

**目标与验收：** 带参考的任务用含参考指纹的缓存键建修订、写链接、按 `q_ref` 分批；显示和状态按当前参考指纹（或链接记下的指纹）解析。

**结果：** 6f1b935；Debug 构建 0 警告，102 项定向测试通过。

**阅读入口：** `architecture-translation-reference.md` 第 6、7.4、8 节；`architecture-translation-cache.md` 第 3.3 节；本计划规格依据第 6、15 条；`source/CineGloss.Core/Translation/Queue/TranslationJob.cs`（`InitializeFirstRunAsync`、第 536 行 `new BatchWork`）、`TranslationQueue.cs`（`CurrentCacheKey`、`Display`、`CanSearchFor`、`Start`、`TrackStatus`、`StatusOf`、`CachedStatus`）；`Batching/BatchPlanner.cs`（`ComputeBatchCount`）、`TokenEstimator.cs`。

**接口与规则：**

- `TranslationJobRequest` 加 `public PreparedReference? Reference { get; init; }`、`public ReferenceSkipReason? ReferenceSkip { get; init; }`。
- `BatchLimits` 加 `public double ReferencePerCue { get; init; }`；`TokenEstimator.ReferencePerCue(double charsPerCue) => charsPerCue * 0.7 + 16`；`BatchPlanner.ComputeBatchCount` 每加一条：`batchInputTokens += TokenEstimator.InputTokens(text) + (int)Math.Ceiling(limits.ReferencePerCue)`。
- `TranslationJob.InitializeFirstRunAsync`：`referenceFingerprint = request.Reference?.Fingerprint ?? ""`；`cacheKey = CacheIdentity.CacheKey(request.SourceHash, fingerprint, referenceFingerprint)`；`CreateBuilding(…, request.Reference is { } r ? new RevisionReference(r.Fingerprint, r.TrackLabel) : null)`；`limits` 加 `ReferencePerCue = request.Reference is { } r ? TokenEstimator.ReferencePerCue(r.CharsPerCue) : 0`；`fixedInputTokens = (TranslationPrompt.SystemFor(request.Reference is not null).Length + 3) / 4 + 64`；创建 `BatchWork` 时带上 `Reference = request.Reference`、`ReferenceSkip = request.ReferenceSkip`（拆分、修补、继续都沿用）。
- `TranslationQueue`：
  - `public string? CurrentCacheKey(string sourceHash, string referenceFingerprint)`；`public TranslationDisplay Display(string sourceHash, string referenceFingerprint)`；
  - `public VideoTranslationStatus TrackStatus(TranslationJobKey key, string sourceHash, string? referenceFingerprint)`：为 null 时用 `LinkedReferenceFingerprint(key.MediaId, key.TrackId)`；
  - `public string LinkedReferenceFingerprint(string mediaId, string trackId)`：链接里的指纹，没有链接为 `""`；
  - `StatusOf` 的缓存状态用所选链接的 `ReferenceFingerprint`；`CanSearchFor` 用 `request.Reference?.Fingerprint ?? ""`；`Start` 写链接时带 `ReferenceFingerprint = request.Reference?.Fingerprint ?? ""`。
- 调用方改签名（只改签名，行为不变）：`PlayerTranslations.RefreshDisplay` 先传 `""`、`StatusFor` 先传 `null`（T06 再接实际指纹），以及 `TrackStatus`、`Display` 的其他调用处（`git grep -n "\.TrackStatus(\|\.Display(\|CurrentCacheKey(" -- source` 逐个改）。

**测试：**

- `TokenEstimatorTests.cs` 加 `Reference_per_cue_formula`（`ReferencePerCue(12.5) == 24.75`）。
- `BatchPlannerTests.cs` 加 `Reference_cost_shrinks_batches`（同样的 60 条、`ContextTokens` 较小，`ReferencePerCue` 为 0 与 40 → 后者的批次数更多）。
- `TranslationQueueTests.cs` 加 `Reference_changes_cache_key_and_display`（带 `Reference`（指纹 `"r1"`）的请求翻完 → 修订 `Reference.Fingerprint == "r1"`、`TrackLabel` 原样，`LinkedReferenceFingerprint == "r1"`，`Display(hash, "r1").Source == CurrentReady`，`Display(hash, "").Source == OldConfig`，`StatusOf(media, track).State == Translated`）；`Retranslate_without_reference_keeps_reference_cache`（再以不带参考的请求翻完 → `Display(hash, "")` 为 `CurrentReady`，`Display(hash, "r1")` 仍为 `CurrentReady`）。

### 实施步骤

- [x] **步骤 1：写测试**。
- [x] **步骤 2：实现**上列改动并改调用方签名。
- [x] **步骤 3：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TokenEstimatorTests|FullyQualifiedName~BatchPlannerTests|FullyQualifiedName~TranslationQueueTests|FullyQualifiedName~BatchRunnerTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerTranslationsTests|FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~TranslationTasksViewModelTests"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T06：`PlayerReference`、按参考解析缓存、状态行和开始提示

**目标与验收：** 播放页按选择或自动选择准备参考；选择块的条目、框内文字、能否点开、是否锁定、说明行在第 10.1 节 Presentation 列出的七种状态下都对；换参考后已翻译的轨显示“来自旧配置”的对应写法；时间对不上时开始翻译返回提示。

**结果：** 6b8f651；Debug 构建 0 警告，86 项定向测试通过。

**阅读入口：** `product-design-player-translation.md` UX-TRN-06、UX-TRN-06d；`architecture-translation-reference.md` 第 5、6 节；本计划规格依据第 8～10、15 条；`source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs`、`TranslationPanelViewModel.cs`（`Refresh` 的标题段、`Start`）、`TranslationModelChoice.cs`（`LockedHint`、锁定的判断方式）、`source/CineGloss.Presentation/Text/SubtitleTrackLabel.cs`；`PlayerSubtitles.cs`（`SetSelectedTrack`、`ApplyLoaded`、`ApplyFailed`）；测试写法参考 `PlayerTranslationsTests.cs`、`TranslationModelChoiceTests.cs`。

**接口：**

```csharp
// Presentation/Text/ReferenceText.cs —— 选择块和提示的全部文字只在这里
public static class ReferenceText
{
    public const string NoChinese = "没有中文字幕，不使用参考";
    public const string Disable = "不使用参考";
    public const string DisableAside = "按原来的方式翻译";
    public const string NoteOff = "按原来的方式翻译";
    public const string NoteNormal = "沿用官方说法，只在对不上英文时自己翻";
    public const string NoteTraditionalSuffix = "；繁体参考会改成简体和大陆用法";
    public const string NoteTimingMismatch = "参考未使用：时间对不上（外挂字幕和视频错开太多）。可以换一条轨，或选“不使用参考”。";
    public const string NoteReadFailed = "参考未使用：读取失败";
    public const string StartTimingMismatchToast = "参考未使用：时间对不上，这次按原来的方式翻译";
    public const string TitleChangedReference = "已翻译（来自旧配置：换了参考译文，点“重新翻译”才按新参考翻译）";
    public const string TitleTranslatedWithoutReference = "已翻译（来自旧配置：翻译时未带参考，想要带参考的版本，点“重新翻译”）";
    public static string Name(SubtitleTrack track, ReferenceKind kind);   // 规格依据第 9 条
    public static string TrackLabel(SubtitleTrack track, ReferenceKind kind); // "名称 · 内封" / "名称 · 外挂"
    public static string MenuLabel(ReferenceCandidate candidate);         // TrackLabel + " · n 条" 或 " · 读取失败"
    public static string Aside(ReferenceKind kind, bool isAuto);          // "简体" / "繁体" / "中英双语"，自动选择加 " · 自动选择"
    public static string SelectToast(string? name, bool alreadyTranslated);
    // name 为 null（不使用参考）：未翻译 "不使用参考，下次开始翻译时生效"；已翻译 "已改为不使用参考：点“重新翻译”才会按新设置翻译"
    // 否则：未翻译 $"参考译文：{name}，下次开始翻译时生效"；已翻译 "换了参考译文：点“重新翻译”才会按新参考翻译"
}

// Presentation/Player/Translation/PlayerReference.cs
public sealed record ReferenceItem(string? TrackId, string Label, string Aside, bool SeparatorBefore);
public sealed partial class PlayerReference : ObservableObject, IDisposable
{
    public PlayerReference(string mediaId, IReferenceChoiceRepository choices, TranslationQueue queue,
        PlayerTranslations translations, IUiDispatcher dispatcher);
    [ObservableProperty] public partial bool IsLoading { get; private set; } = true;   // 还没收到第一次 SetSource
    [ObservableProperty] public partial bool IsAvailable { get; private set; }         // 有英文轨（收到非空的英文轨）
    [ObservableProperty] public partial IReadOnlyList<ReferenceItem> Items { get; private set; } = [];
    [ObservableProperty] public partial int SelectedIndex { get; private set; } = -1;
    [ObservableProperty] public partial string BoxText { get; private set; } = "";    // 框内文字
    [ObservableProperty] public partial bool CanOpen { get; private set; }             // 没有中文轨时为假（不显示箭头）
    [ObservableProperty] public partial bool IsLocked { get; private set; }            // 这个视频有任务排队或进行中
    [ObservableProperty] public partial string NoteText { get; private set; } = "";
    [ObservableProperty] public partial bool NoteIsWarning { get; private set; }
    [ObservableProperty] public partial ReferenceState? State { get; private set; }
    public event EventHandler? Changed;
    public void SetSource(SubtitleLoadResult? result, LoadedSubtitleTrack? english);
    public string? Select(string? trackId); // null = 不使用参考；返回要显示的提示，锁定或没变化时返回 null
}
```

**规则：**

- `SetSource`：`result` 或 `english` 为空 → `IsLoading = false`、`IsAvailable = false`、`State = null`。否则：`stats` = `result.Loaded` 每条的 `CueContentStats.From`；`candidates = ReferenceTrackScorer.Candidates(result.Tracks, english.Track.Id, stats)`（`result.Failed` 里的轨 `CueCount` 为空）；`auto = AutoSelect(candidates, english.Cues.Count)`；`saved = choices.Find(mediaId)`：`None` → 不使用参考；`Track` 且该 `TrackId` 在候选里 → 它；否则 → `auto`（不删记录）。
- 没有候选：`Items = [new(null, NoChinese, "", false)]`、`SelectedIndex = 0`、`BoxText = NoChinese`、`CanOpen = false`、`State = Unavailable(NoChineseTrack)`。
- 有候选：`Items` = 每条候选 `new(id, MenuLabel, Aside(kind, id == auto.Id), false)`，最后加 `new(null, Disable, DisableAside, SeparatorBefore: true)`；`CanOpen = true`；`BoxText` = 选中候选的 `MenuLabel`（是自动选中的那条时加“ · 自动选择”），不使用参考时为 `Disable`。选中的候选在 `result.Loaded` 里 → `ReferencePreparation.Prepare(candidate, TrackLabel, loaded.Cues, english.Cues)`；不在 → `Unavailable(ReadFailed)`；不使用参考 → `Unavailable(UserDisabled)`。
- 说明行按规格依据第 10 条的顺序：`NoChineseTrack`、`UserDisabled` → `NoteOff`；`TimingMismatch` → `NoteTimingMismatch`（`NoteIsWarning`）；`ReadFailed` → `NoteReadFailed`（`NoteIsWarning`）；`IsLocked` → `TranslationModelChoice.LockedHint`；其余 → `NoteNormal`，选中候选是繁体再加 `NoteTraditionalSuffix`。
- `IsLocked` = `queue.ActiveJobs` 里有 `MediaId == mediaId` 的任务（排队、准备背景、进行中）；订阅 `queue.Changed`，经 `dispatcher.Post` 刷新；`Dispose` 退订。
- 每次 `State` 变化调用 `translations.SetReference(State)`，并触发 `Changed`。
- `Select`：`IsLocked` 或与当前相同 → null。先记 `alreadyTranslated = translations.Display.Source is CurrentReady or OldConfig`，再存选择（`ReferenceChoice(mediaId, Track, id)` 或 `(mediaId, None, "")`）、重新准备，返回 `ReferenceText.SelectToast(选中候选的 Name 或 null, alreadyTranslated)`。
- `PlayerTranslations`：加 `public ReferenceState? Reference { get; private set; }`、`public string ReferenceFingerprint { get; private set; } = ""`、`public void SetReference(ReferenceState? state)`。`ReferenceFingerprint`：`Ready` → 其指纹；`Unavailable` → `""`；`null`（还在读取）→ `queue.LinkedReferenceFingerprint(mediaId, 当前轨)`，`SetTrack` 时按同样规则重算。`RefreshDisplay` 用 `queue.Display(hash, ReferenceFingerprint)`；`StatusFor(trackId, hash)` 对当前轨传 `ReferenceFingerprint`，对其他轨传 `null`；`CreateRequest` 设 `Reference = (Reference as ReferenceState.Ready)?.Reference`、`ReferenceSkip = (Reference as ReferenceState.Unavailable)?.Reason`。`SetReference` 后 `RefreshDisplay` 并触发 `Changed`。
- `PlayerSubtitles`：构造函数末尾加可选参数 `PlayerReference? reference = null`；`SetSelectedTrack` 里在 `translations?.SetTrack(track)` 之后调用 `reference?.SetSource(Result, track)`；`ApplyFailed` 里调用 `reference?.SetSource(null, null)`。
- `TranslationPanelViewModel.Refresh` 的“来自旧配置”分支：`old = display.Revision?.Reference?.Fingerprint ?? ""`，`current = translations.ReferenceFingerprint`；`old == current` → 现有文字；`old == "" && current != ""` → `TitleTranslatedWithoutReference`；否则 → `TitleChangedReference`。描述行不变。
- `TranslationPanelViewModel.Start(TranslationJobRequest request, bool? searchDecision = null)` 改为返回 `string?`：请求的 `ReferenceSkip == TimingMismatch` 时返回 `ReferenceText.StartTimingMismatchToast`，否则 null；`ExecuteMain` 的开始 / 继续分支返回它。

**测试（`source/tests/CineGloss.Presentation.Tests/Player/`）：**

- `PlayerReferenceTests.cs`（新；英文轨和参考轨用 20 条同时间的合成条目，保证偏移可用）：
  - `Auto_selects_simplified_and_lists_menu`：`mkv:2` eng、`mkv:3` chi“简体中文”、`mkv:4` chi“繁體中文”→ `Items` 的 `Label` 为 `["简体中文 · 内封 · 20 条", "繁體中文 · 内封 · 20 条", "不使用参考"]`，`Aside` 为 `["简体 · 自动选择", "繁体", "按原来的方式翻译"]`，最后一项 `SeparatorBefore`；`BoxText == "简体中文 · 内封 · 20 条 · 自动选择"`；`NoteText == NoteNormal`；`State` 为 `Ready`，`TrackLabel == "简体中文 · 内封"`。
  - `Select_saves_choice_and_returns_toast`：`Select("mkv:4")` → 返回“参考译文：繁體中文，下次开始翻译时生效”，`choices.Find` 为 `(Track, "mkv:4")`，`NoteText == NoteNormal + NoteTraditionalSuffix`；`Select(null)` → “不使用参考，下次开始翻译时生效”，`State` 为 `Unavailable(UserDisabled)`，`NoteText == NoteOff`，`BoxText == "不使用参考"`。
  - `Translated_track_toast_mentions_retranslate`：当前轨已有 ready 修订（`MemoryTranslationStore` 预置）→ 改选返回“换了参考译文：点“重新翻译”才会按新参考翻译”，改为不使用返回“已改为不使用参考：点“重新翻译”才会按新设置翻译”。
  - `No_chinese_track_cannot_open`：`CanOpen` 为假，`BoxText == NoChinese`，`NoteText == NoteOff`，`State` 为 `Unavailable(NoChineseTrack)`。
  - `Locked_while_media_has_active_job`：同一视频另一条轨有挂起的任务（`FakeChatTransport.EnqueueHang`）→ `IsLocked`，`Select` 返回 null 且不写选择，`NoteText == TranslationModelChoice.LockedHint`；其他视频的任务不锁定。
  - `Timing_mismatch_shows_warning`：参考轨时间与英文无关 → `State` 为 `Unavailable(TimingMismatch)`，`NoteIsWarning`，`NoteText == NoteTimingMismatch`。
  - `Read_failure_shows_warning`：中文轨在 `Failed` 里 → 菜单行“简体中文 · 内封 · 读取失败”，`NoteText == NoteReadFailed`，`NoteIsWarning`。
  - `Remembered_missing_track_falls_back_to_auto`：记住的是 `file:gone.srt` → 选中自动那条，记录不被删除。
- `PlayerTranslationsTests.cs` 加 `Request_carries_reference`（`Ready` → `Reference` 非空、`ReferenceSkip` 为空；`Unavailable(TimingMismatch)` → 相反）。
- `TranslationPanelViewModelTests.cs` 加 `Old_config_title_explains_reference_change`（旧修订带参考指纹、当前为 `""` → `TitleChangedReference`；旧修订不带、当前带 → `TitleTranslatedWithoutReference`）和 `Start_with_timing_mismatch_returns_toast`。

### 实施步骤

- [x] **步骤 1：写测试**。
- [x] **步骤 2：实现**上列类型和改动。
- [x] **步骤 3：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerReferenceTests|FullyQualifiedName~PlayerTranslationsTests|FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~PlayerSubtitles"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。

## T07：“翻译”页参考选择块（照原型）

**目标与验收：** “翻译”页汇总卡片在“字幕轨”下面显示参考选择块和说明行，样子和行为与原型 `reference.html` 场景 1 各案例一致；改选弹出提示；翻译中三个选择块一起变暗不可点。界面不写单元测试，T09 截图对照。

**结果：** 8b36477；Debug 构建 0 警告，桌面场景验证放在 T09。

**阅读入口：** 用浏览器打开 `E:\watch\docs\product-design\prototypes\reference.html`，在场景 1 逐个切换案例对照；其 CSS 第 55～74 行（`.dd`、`.dd-box`、`.dd-menu`、`.dd-item`、`.dd-sep`）、第 96～99 行（`.blocks`、`.refnote`）、脚本 `refItems()`、`render()`、`onRefChanged()`。现有代码：`source/CineGloss.App.Windows/Controls/DropdownBox.xaml(.cs)`、`TranslationPanel.xaml` 第 32～80 行、`TranslationPanel.xaml.cs` 的 `BindSubtitles`、`BindModelChoice`、`OnTrackSelectionChanged`、`StartWithSearchConsentAsync`；`Pages/PlayerPage.xaml.cs` 第 197～240 行；`AppServices.cs` 里 `ISubtitleChoiceRepository` 的注册。

**界面规格（照原型逐项实现）：**

| 元素 | 原型 | WinUI 实现 |
| --- | --- | --- |
| 位置与顺序 | `#topBlocks`：字幕轨块 → 参考块 → 说明行，间距 8px；其后是状态行（`margin-top:14px`） | 在 `TranslationPanel.xaml` 的 `TrackPicker` 后面插入 `ReferencePicker` 和 `ReferenceNote`。`TrackPicker.Margin` 改为 `0,0,0,8`；`ReferencePicker.Margin="0,0,0,6"`；`ReferenceNote.Margin="2,0,2,14"`。参考块不显示（`IsAvailable` 与 `IsLoading` 都为假）时两者折叠，`TrackPicker.Margin` 恢复 `0,0,0,14` |
| 参考块外观 | `.dd-box.block`：与字幕轨块同一种块；小字标题“参考译文” | 用同一个 `DropdownBox`：`Header="参考译文"`，宽度、高度、圆角、底色、字号全部沿用 `TrackPicker` 当前的样子，不单独设样式 |
| 框内文字 | `box`：如“简体中文 · 内封 · 812 条 · 自动选择” | `PlayerReference.BoxText`。`DropdownItem` 加可选参数 `string? TriggerLabel = null`，`UpdateTrigger` 用 `SelectedItem?.TriggerLabel ?? SelectedItem?.Label`；选中项的 `TriggerLabel = BoxText` |
| 读取中 | （无原型）沿用字幕轨块读取中的写法 | `IsLoading` 时 `PlaceholderText = "正在读取字幕…"`、`CanOpen = false`，说明行折叠 |
| 菜单行 | `.dd-item`：左边轨名 · 来源 · 条数，右边 `.aside` 小字（12px、500 字重、faint） | `DropdownItem(Label, Aside)`，沿用 `DropdownBox.CreateRow` 现有的行和 aside 样式，不改行高（36px） |
| 分隔线 | `.dd-sep`：高 1px，`var(--line)`，外边距上下 6px、左右 4px，在“不使用参考”上方 | `DropdownItem` 加可选参数 `bool SeparatorBefore = false`；`RenderRows` 遇到它先往 `Rows.Items` 加 `new Border { Height = 1, Background = CgLineBrush, Margin = new Thickness(4, 6, 4, 6), IsHitTestVisible = false }`。分隔线不进 `rowButtons`，方向键和手柄跳过它；`OnTriggerClick` 的期望高度每条分隔线加 13 |
| 没有中文字幕 | 框内“没有中文字幕，不使用参考”，`disabled`，无箭头 | `CanOpen = false`（现有逻辑已隐藏箭头、不可点） |
| 翻译中锁定 | `.dd.locked .dd-box{opacity:.45}`，参考、模型、思考强度三块一起 | `DropdownBox` 加 `bool IsLocked`：为真时 `Trigger.Opacity = 0.45`、`Trigger.IsHitTestVisible = false`、`Trigger.IsTabStop = false`，箭头照常显示；打开中被锁定时关闭菜单。参考块用 `PlayerReference.IsLocked`；`ModelPicker`、`EffortPicker` 由现在的 `IsEnabled = !choice.IsLocked` 改为 `IsLocked = choice.IsLocked`（规格依据第 11 条） |
| 说明行 | `.refnote`：12px，faint，行高 1.55，左右各缩进 2px | `ReferenceNote` 为两列 `Grid`（`Auto`、`*`）：第 0 列 `Ellipse x:Name="ReferenceNoteDot"`（7×7，`CgWarningBrush`，`VerticalAlignment="Top"`，`Margin="0,6,6,0"`，默认折叠）；第 1 列 `TextBlock x:Name="ReferenceNoteText"`（`FontSize="12"`、`LineHeight="18.6"`、`Foreground=CgFaintBrush`、`TextWrapping="Wrap"`；不设 `MaxWidth`，由 Grid 宽度换行） |
| 警告说明 | `.refnote.warn`：文字 `var(--warn)`，前面琥珀圆点 | `NoteIsWarning` 时显示圆点，文字改为 `CgWarningBrush`；否则圆点折叠、文字 `CgFaintBrush` |
| 改选提示 | 屏幕上方提示条（`toast`） | `Select` 返回的文字经现有 `ToastRequested` 显示，与字幕轨改选同一个提示条 |
| 时间对不上时开始 | 提示“参考未使用：时间对不上，这次按原来的方式翻译” | `StartWithSearchConsentAsync` 里 `vm.Start(…)` 返回非空时 `ToastRequested?.Invoke(它)`（重新翻译也走这里） |

**接线：**

- `TranslationPanel.xaml.cs`：加 `public void BindReference(PlayerReference? reference)`（订阅 `PropertyChanged`，渲染上表各项；`syncing` 标志避免回写时触发选择事件，写法同 `BindModelChoice`）；`OnReferenceSelectionChanged` 取 `ReferencePicker.SelectedIndex` 对应的 `ReferenceItem.TrackId` 调 `reference.Select(id)`，返回非空时触发 `ToastRequested`。
- `PlayerPage.xaml.cs`：在建 `PlayerTranslations` 之后建 `PlayerReference(opening.MediaId, services.GetRequiredService<IReferenceChoiceRepository>(), translationQueue, translations, uiDispatcher)`，作为最后一个参数传给 `PlayerSubtitles`，`SidePanel.TranslationPanel.BindReference(reference)`；页面卸载时与 `playerTranslations` 一起 `Dispose`，并 `BindReference(null)`。
- `AppServices.cs`：`IReferenceChoiceRepository` 注册为 `SqliteReferenceChoiceRepository` 单例，写法同 `ISubtitleChoiceRepository`。

### 实施步骤

- [x] **步骤 1：实现** `DropdownBox` 的三个扩展（`TriggerLabel`、`SeparatorBefore`、`IsLocked`），模型和思考强度改用 `IsLocked`。
- [x] **步骤 2：实现**参考块、说明行、接线和注册，逐行对照上表。
- [x] **步骤 3：运行**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug`，0 警告。提交，填“结果”行。界面在 T09 检查。

## T08：“请求与回复”页参考显示（照原型）

**目标与验收：** 带参考的批次在“请求与回复”页显示紫色参考段、“官方参考译文”部分、每条对应的官方句、来源标记和三个新筛选，头部第二行加“参考：…”；不带参考的批次与现在完全相同。

**结果：** c18d881；Debug 构建 0 警告，21 项请求详情定向测试通过。

**阅读入口：** `product-design-player-translation-trace.md` UX-TRN-17、UX-TRN-18、UX-TRN-18a；原型 `reference.html` 场景 2（CSS 第 117～158 行的 `.lg`、`.part`、`.part-body`、`.offl`、`.src`，脚本 `PARTS`、`PART_BTNS`、`renderRows()`）；本计划规格依据第 9、12 条；`source/CineGloss.Presentation/Player/Translation/Trace/` 下 `TraceViewTypes.cs`、`CompositionBand.cs`、`TraceRequestParts.cs`、`CueComparison.cs`、`RequestTraceViewModel.cs`（`BuildHeader`、筛选）；`source/CineGloss.App.Windows/Controls/RequestTraceOverlay.xaml.cs` 的 `RenderCompareTab`、`RenderRequestParts`、`RenderOpenPartBody`、`BuildCueRowElement`、`SliceBrush`、`OnCueFilterChanged`，以及图例的渲染处；测试样本 `source/tests/CineGloss.Presentation.Tests/Player/Trace/TraceSamples.cs`。

**Presentation 接口与规则：**

- `TracePartKey` 加 `Reference`；`CueFilter` 加 `Official`、`Own`、`Unmarked`。
- `CompositionBand.For`：`TracePartName.Reference` → `(TracePartKey.Reference, "参考译文", $"本批时间段里的 {Count} 句官方中文", 8)`；`SeriesBackground` 的颜色序号由 2 改为 9；有 `Config.ReferencePromptVersion` 时系统规则的说明为 `$"提示词 v{PromptVersion} + 参考规则 v{ReferencePromptVersion}"`。
- `RequestTraceViewModel`：
  - `public bool HasReference`（`record.Reference` 非空）；
  - `public IReadOnlyList<(string Rid, string Text)> ReferenceLines`（`Rid` 写成 `"rid 31"`）；
  - `public const string ReferencePartNote = "按本批第一条开始前 5 秒到最后一条结束后 5 秒取出，时间已按整体偏移校正；参考可能是繁体或含港台用词，输出一律用简体和大陆用法。"`；
  - `public const string ReferenceTableNote = "对应的官方句是本地按时间重叠算出的提示，模型可以不按它来。"`；
  - `OfficialLabel`、`OwnLabel`、`UnmarkedLabel`（“沿用官方 n”“自己翻 n”“未标注 n”，按本批条目的 `Source` 计数）；
  - `Filter` 为三个新值时分别只留对应来源的条目。
  - 头部第二行：有参考时在发出时间前插入 `$"参考：{record.Reference.TrackLabel}"`。
- `TraceRequestParts.For`：有参考时在“请求参数”之前插入 `RequestPart(TracePartKey.Reference, "官方参考译文", $"{Lines.Count} 句 · {TrackLabel}", true)`。
- `CueRow` 加 `public IReadOnlyList<(string Rid, string Text)> ReferenceLines { get; init; } = []`、`public bool ShowNoReference { get; init; }`、`public string? SourceTag { get; init; }`、`public string SourceStyle { get; init; } = ""`。`CueComparison.Build`：本批有参考时，每个本批条目的 `ReferenceLines` 由 `TraceCue.Refs` 对照 `record.Reference.Lines` 取得，为空时 `ShowNoReference = true`；`SourceTag` 为“沿用官方”“自己翻”“未标注”，`SourceStyle` 为 `official`、`own`、`unk`。没有参考的记录这四项都保持默认。前文、后文行不加。

**界面规格（照原型逐项实现）：**

| 元素 | 原型 | WinUI 实现 |
| --- | --- | --- |
| 颜色 | `--ref:#c38bff`；`.src.official` 底 `rgba(195,139,255,.13)`；`.lg.new` 底 `rgba(195,139,255,.1)`；剧集背景 `#6e7f99` | `Themes/Theme.xaml` 加 `CgRefBrush` `#C38BFF`、`CgRefSoftBrush` `#21C38BFF`、`CgRefTintBrush` `#1AC38BFF`、`CgTraceBgBrush` `#6E7F99`；`SliceBrush`：8 → `CgRefBrush`，9 → `CgTraceBgBrush` |
| 色带 | 参考段排在对照表之后、前文之前，紫色 | 段的顺序由 `CompositionBand` 按部分顺序给出，颜色按上行 |
| 图例行 | `.lg.new`：参考那一行底色淡紫，圆角 10，内边距 6/8；不写“新”字 | 参考图例行的容器 `Background = CgRefTintBrush`、`CornerRadius = 10`、`Padding = 8,6`；其他行不变 |
| 请求部分卡片 | `.part.new`：1.5px 紫色内描边；标题“官方参考译文”，小字“24 句 · 简体中文 · 内封” | 沿用现有部分卡片，参考那一张加 `BorderBrush = CgRefBrush`、`BorderThickness = 1.5`；标题和说明来自 `RequestPart` |
| 部分展开内容 | `.part-body`：每行 `code`（等宽、紫色、右边距 6）+ 官方句；下面一行 faint 说明，上边距 6 | 沿用现有展开区的容器和字号；每行一个水平 `StackPanel`：`TextBlock`（`CgMonoFontFamily`、11px、SemiBold、`CgRefBrush`、右边距 6）+ `TextBlock`（`CgSubBrush`，自动换行）；最后 `ReferencePartNote`（`CgFaintBrush`、12px、上边距 6、自动换行） |
| 原文下的官方句 | `.offl`：上边距 6，12px，`var(--sub)`；序号 `em` 为等宽 600 字重 11px 紫色，间距 6；没有时 `.offl.none` faint“没有时间上对应的官方句” | `BuildCueRowElement` 的原文列在原文下面逐行加：水平 `StackPanel`（`Margin="0,6,0,0"`、`Spacing="6"`）= 序号 `TextBlock`（`CgMonoFontFamily`、11px、SemiBold、`CgRefBrush`）+ 官方句 `TextBlock`（12px、`CgSubBrush`、自动换行）；`ShowNoReference` 时一行 12px `CgFaintBrush`“没有时间上对应的官方句” |
| 来源标记 | `.src`：在“合格”等结果下面，上边距 6，11.5px，700 字重，内边距 2/8，胶囊圆角；沿用官方 紫字淡紫底、自己翻 琥珀字淡琥珀底、未标注 faint 字 fill 底 | 结果列在现有结果标签下加 `Border`（`Margin="0,6,0,0"`、`Padding="8,2"`、`CornerRadius="10"`、`HorizontalAlignment="Left"`）+ `TextBlock`（11.5px、Bold）：`official` → 字 `CgRefBrush`、底 `CgRefSoftBrush`；`own` → 字 `CgWarningBrush`、底 `CgWarningSoftBrush`；`unk` → 字 `CgFaintBrush`、底 `CgFill1Brush` |
| 筛选 | `全部 n / 沿用官方 n / 自己翻 n / 未标注 n` 接在原有三项后 | `RenderCompareTab`：有参考时 `CueFilterSwitch.Items = ["全部", AttentionLabel, "有本句释义", OfficialLabel, OwnLabel, UnmarkedLabel]`，没有参考时保持三项；`OnCueFilterChanged` 3/4/5 对应 `Official`/`Own`/`Unmarked`，`SelectedIndex` 的反向映射同理 |
| 表格下方说明 | `.note`：表格下方一段 faint 说明 | 有参考时在逐条对照表下方加 `ReferenceTableNote`（12px、`CgFaintBrush`、上边距 8、自动换行） |
| 头部 | 第二行“… · 参考：简体中文 · 内封 · 发出时间” | 来自 `HeaderLine`，界面不改 |

**测试（`source/tests/CineGloss.Presentation.Tests/Player/Trace/`，在 `TraceSamples.cs` 加一个带参考的样本：参考轨“简体中文 · 内封”、两句参考、三条条目分别为 `official`（`Refs` [31]）、`own`（无 `Refs`）、未标注）：**

- `CompositionBandTests` 加 `Reference_slice_is_named_and_colored`（有参考段：名称“参考译文”、说明“本批时间段里的 2 句官方中文”、颜色序号 8；剧集背景颜色序号 9；系统规则说明“提示词 v1 + 参考规则 v1”）。
- `CueComparisonTests` 加 `Rows_list_reference_lines_and_source`（第一条 `ReferenceLines == [("rid 31", …)]`、`SourceTag == "沿用官方"`、`SourceStyle == "official"`；第二条 `ShowNoReference`、`"自己翻"`；第三条 `"未标注"`、`"unk"`；不带参考的旧样本四项都为默认）。
- `RequestTraceViewModelTests` 加 `Source_filters_and_header`（标签“沿用官方 1”“自己翻 1”“未标注 1”；`Filter = Official` 后只剩一行；`HeaderLine` 含“参考：简体中文 · 内封”；旧样本 `HasReference` 为假）。

### 实施步骤

- [x] **步骤 1：写测试**。
- [x] **步骤 2：实现** Presentation 部分，再按“界面规格”表逐行实现 `RequestTraceOverlay` 和 `Theme.xaml`。
- [x] **步骤 3：运行**（目录 `E:\watch`）：

```powershell
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~CineGloss.Presentation.Tests.Player.Trace"
```

预期：构建 0 警告；测试全部通过。提交，填“结果”行。界面在 T09 检查。

## T09：集成检查、文档登记与 PR

**目标与验收：** 全量测试通过；真实片源上带参考翻完一整轨，参考选择块、换参考、重新打开和请求记录都按规格表现，截图与原型对照无明显差异；外挂字幕整体错开 3 秒的情形在真实字幕上找回偏移；规格去掉“尚未实现”并改写为现状；登记验收、开 PR，把用户检查清单交给用户。

**结果：** 本地构建、1,260 项自动测试和实片偏移测试通过。换行修复后定向测试 65 项通过，S06E03 SDH 轨达到 613 / 613，重开和切换参考全程复用缓存，请求记录保持 25 条。[PR #73](https://github.com/junhao68777-glitch/cine-gloss/pull/73) 以 `feat/polish` 为目标分支，[Windows CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/47540941041) 通过。见[验收](../acceptance.md)和[记录](../record.md)。

### 实施步骤

- [x] **步骤 1：全量构建和测试**（目录 `E:\watch`）：`dotnet build source/CineGloss.slnx -c Debug` 0 警告；`dotnet test source/CineGloss.slnx` 全部通过（显式测试除外）。失败时回到对应任务修复，只重跑失败项。
- [x] **步骤 2：真实片源显式测试**：新建 `source/tests/CineGloss.Infrastructure.Tests/Translation/RealReferenceTrial.cs`，`[Fact(Explicit = true)]`，片源路径读环境变量 `CINEGLOSS_REAL_MKV`（写法照同目录 `RealTranslationTrial.cs`）。用 `LocalSubtitleSource` 读 S06E03 的 `mkv:13`（英文）和 `mkv:4`（简体）：
  1. 直接 `ReferencePreparation.Prepare` → `Ready`，`Offset == 0`；
  2. 把 `mkv:4` 每条加 3 秒写成 SRT 文本、用 GB18030 编码存到 `TestPaths.NewTempDirectory()` 下，再经 `SubtitleFileDecoder.Decode` 和 `SrtParser` 读回 → `Ready`，`|Offset + 3 秒| <= 100 毫秒`；
  3. 时间镜像后的同一条 → `Unavailable(TimingMismatch)`；
  4. 测试结束删除临时目录。

  运行：`$env:CINEGLOSS_REAL_MKV = '<S06E03 完整路径>'; dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~RealReferenceTrial" -- --explicit only`（参数写法以 `RealTranslationTrial` 现有的运行方式为准）。判据：三项断言通过。
- [x] **步骤 3：用旧数据启动**：`Remove-Item -Recurse -Force tmp/appdata-reference -ErrorAction SilentlyContinue; Copy-Item -Recurse tmp/appdata-m4-t12 tmp/appdata-reference`；`$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-reference'`；新建 `tmp/reference-shots/`。`scripts/Start-App.ps1 -File "<S06E03 完整路径>"`（后台），打开“翻译”页。判据：
  - 启动不报错；
  - 参考块显示 `mkv:4` 的名称“Simplified, Singapore · 内封 · n 条 · 自动选择”，说明行“沿用官方说法，只在对不上英文时自己翻”（截图 `ref-auto`）；
  - 点开菜单：三条中文轨，右侧小字“简体 · 自动选择”“繁体”“繁体”，分隔线下“不使用参考 / 按原来的方式翻译”（截图 `ref-menu`）；
  - 与原型场景 1“多条中文轨”并排对照：块的位置、字号、颜色、说明行一致。
  - 如果这一轨在旧数据里已有不带参考的译文：状态行为“已翻译（来自旧配置：翻译时未带参考，想要带参考的版本，点“重新翻译”）”（截图 `ref-old-noref`），下一步用“更多 → 重新翻译这条字幕轨”代替“开始翻译”。
- [x] **步骤 4：带参考翻译一整轨**：
  - 点“开始翻译”（或按上一步用重新翻译）；翻译中截图 `ref-locked`，判据：参考、模型、思考强度三块变暗不可点，说明行“翻译进行中，停止后才能更换”，与原型“翻译中”案例一致。
  - 等翻完，状态“已翻译”。打开任一批的“请求与回复”，判据：
    - 色带有紫色参考段，图例行淡紫底，剧集背景段为石板蓝（截图 `trace-band`）；
    - “官方参考译文”卡片紫色描边，写“n 句 · Simplified, Singapore · 内封”，展开后逐行“rid n 官方句”和说明（截图 `trace-ref-part`）；
    - 逐条对照每条原文下有紫色序号的官方句，结果下有“沿用官方”等标记，筛选有“沿用官方 n / 自己翻 n / 未标注 n”，头部第二行有“参考：Simplified, Singapore · 内封”（截图 `trace-rows`）；
    - 与原型场景 2 对照一致。
  - 记下“沿用官方”的比例写进记录。
  - 抽查 00:19～00:21 的多斯拉克语场景几条：没有把不属于这条英文的官方句并进来（结论写进记录）。
- [x] **步骤 5：重新打开与换参考**：
  - 结束应用，记下请求记录数（设置 → 缓存里这一集的请求记录大小或 `tmp/appdata-reference` 里请求记录表行数）；重新启动打开同一集，判据：直接显示译文、状态“已翻译”，请求记录数不变（即不发请求，等同断网可看）。
  - 在参考块选“不使用参考”：提示“已改为不使用参考：点“重新翻译”才会按新设置翻译”；状态行为“已翻译（来自旧配置：换了参考译文，点“重新翻译”才按新参考翻译）”，若旧数据里本来就有不带参考的译文则为“已翻译”；说明行“按原来的方式翻译”（截图 `ref-off`）；请求记录数不变。
  - 选 `mkv:5`（繁体）：说明行末尾多“；繁体参考会改成简体和大陆用法”（截图 `ref-trad`）。
  - 选回自动那条：状态“已翻译”，不发请求。
- [x] **步骤 6：结束应用**，按进程 ID 结束本次启动的 CineGloss 进程。
- [x] **步骤 7：文档登记**：
  - `architecture-translation-reference.md` 现为约 18.6 KB，先按主题拆分再改：第 7～9 节（请求、缓存、请求记录）移到新文件 `architecture-translation-reference-request.md`（开头两行写用途和更新日期），原文件保留第 1～6、10 节并在第 1 节和用途行链接新文件；所有指向原第 7～9 节的链接（`architecture-translation.md`、`architecture-translation-cache.md`、`architecture-translation-trace.md`、`product-design-*` 和本计划集以外的文档）改到新文件。
  - 删去两份文件和其他规格文档里本计划已实现的“目标规则，尚未实现”（`architecture-translation-cache.md` 第 1、3.1、3.3 节的 TRN-24 段，`architecture-translation.md` 第 1、3 节的 TRN-24 段，`architecture-translation-trace.md` 第 2 节“参考译文”一行，`architecture.md` 第 4.1 节四行的“目标规则”，`product-design-player-translation.md` 开头的标注行，`product-design-player-translation-trace.md` 开头的标注行），按实现改写为现状：规格依据第 1～6、8、9、12～15 条写进对应小节（第 1 条改写第 6 节“后台提取参考轨”一句；第 2、3 条写进第 2.2、2.4 节；第 4 条写进第 3 节；第 5、6 条写进第 4 节、第 7.4 节；第 12 条写进 `product-design-player-translation-trace.md` UX-TRN-17；第 10 条的文案取舍写进 UX-TRN-06d）。`architecture-translation-reference.md` 第 10.2 节改写为小试验已完成并链接记录。
  - `E:\watch\AGENTS.md` 文档索引表参考译文那一格加新文件的链接（本机文件，不提交）。
  - 每份改过的文档更新日期和版本，写一句改了什么，仍不超过 20 KB。
  - 新建 `docs/tasks/2026-12-05-reference/acceptance.md`（用途、日期两行；表格 A01～A08 对应 T01～T08 的自动检查，A09 为本任务步骤 1～5，每项“通过 / 失败 / 未验证”、日期、依据；“用户检查”一节列出步骤 9 的清单）和 `record.md`（问题和偏差，开头写 3～5 行摘要；含“沿用官方”比例和多斯拉克语场景抽查结论）。
  - `docs/status.md`：“进行中任务”加本任务一行并注明“等用户检查”；“下一步”删去参考译文那一段；“未完成”加“参考译文的手柄操作、外挂字幕时间对不上时的界面只由用户检查”。
  - 本计划：勾选、各任务“结果”行、计划状态。
- [x] **步骤 8：提交并开 PR**：只暂存本任务改动的路径，提交；按“全局约束”第 1 条确定 base；`git push -u origin feat/reference`；`gh pr create --base <main 或 feat/polish> --title "feat: use the video's Chinese subtitles as translation reference (TRN-24)"`，正文写做了什么、需求 ID（TRN-24）、实际验证了什么（引用 acceptance.md 的编号）、哪些未验证、改写了哪些测试，不署名。等 CI：失败按全局约束修复后推送。CI 绿灯后结束，不合并。
- [x] **步骤 9：交给用户检查**：在回复里列出：
  1. “翻译”页参考块和说明行的观感，与原型 `reference.html` 场景 1 各案例对照；菜单的分隔线、右侧小字。
  2. 手柄：A 打开参考菜单、方向键跳过分隔线、A 选中、B 关闭；翻译中参考块不能被选中。
  3. 外挂中文字幕：在任意自有视频旁放一份整体错开几秒的 `.zh.srt`，参考块显示外挂轨并正常带参考；放一份完全不对应的，说明行出现琥珀色“参考未使用：时间对不上…”，点“开始翻译”出现提示“参考未使用：时间对不上，这次按原来的方式翻译”。
  4. “请求与回复”页参考段、官方句、来源标记的颜色和排版，与原型场景 2 对照。
  5. 带参考的译文读起来是否自然；有没有照搬官方句里本身不顺的说法。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（`git log`、`git status`、测试），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 的 `feat/reference` 分支上实施全部任务，每完成一个任务提交一次；全部任务完成后在 T09 开一个 PR，不按任务分别开 PR。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`；执行前已有的、与本计划无关的改动不提交，也不 stash 或还原。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次并推送到同一分支，使工作区不留本计划的未提交改动。
  - 未列入执行授权的合并、发布或部署不执行。
