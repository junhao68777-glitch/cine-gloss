# 架构：参考译文

用途：用视频自带的中文字幕作翻译参考（TRN-24）的技术方案：候选轨与分类、预处理、整体偏移、参考选择的保存、请求里的参考字段与规则、输出标记、准备与失败、请求记录、测试；缓存身份的变化写在 [architecture-translation-cache.md](architecture-translation-cache.md) 第 1 节，翻译总流程见 [architecture-translation.md](architecture-translation.md)，界面见 [product-design-player-translation.md](../product-design/product-design-player-translation.md) UX-TRN-06d。
更新：2026-12-05，v1.1（按小试验调整偏移门槛、`q_ref`、`source` 的位置和换行规则）。

目标规则，尚未实现（全文）。依赖按字幕轨分别翻译（TRN-23，[architecture-translation-cache.md](architecture-translation-cache.md) 第 3 节）先实现；迁移编号接在它的 `0012` 之后。

## 1. 总体做法

- 每批请求带上本批时间段里的官方中文句（`reference`），每条英文附上时间上重叠的官方句序号（`ref`），由模型逐条决定沿用官方说法还是自己翻，并在输出里标记 `source`。本地不做逐句对齐，只按时间取窗口和给提示，一句对多句、漏句、错开一两秒都交给模型判断。
- 分类（简体、繁体、中英双语）只用于自动选轨和标签，不进请求、不进缓存键；繁体或港台用词由系统消息里的固定规则统一改成简体和大陆用法。
- 不带参考（没有中文字幕、选了“不使用参考”、参考未使用）时，请求、系统消息和缓存键与没有本功能时逐字节相同。

代码放在 Core 的 `Translation.Reference` 命名空间，都是纯函数或无状态类；Infrastructure 只加选择记录的仓储和外挂字幕的编码识别；Presentation 的 `PlayerReference` 负责在播放页准备参考并给“翻译”页提供选择块数据。

## 2. 候选轨与分类

### 2.1 候选轨

`ReferenceTrackScorer.Candidates(IReadOnlyList<SubtitleTrack> tracks, string translationTrackId, IReadOnlyDictionary<string, CueContentStats>? stats) -> IReadOnlyList<ReferenceCandidate>`：

- 只看文字轨（`SubtitleFormat.Graphic` 除外），排除正在翻译的英文轨和 `SubtitleTrackScorer.LooksForced` 为真的轨。
- 语言为中文（`zh`、`chi`、`zho`、`zh-*`，或 `cmn`、`yue`）的轨直接入选；语言为英文的不入选；语言未标注（外挂文件都是未标注）的轨要等提取后按内容判断：汉字行占非空行的比例不低于 30% 才入选。
- `CueContentStats` 由提取后的条目算出：条目数、含汉字的行数、含 ASCII 字母的行数、同一条里既有汉字行又有字母行的条目数、繁简特征字计数（第 2.2 节）。提取前没有统计时先按语言标签和标题列出，提取完成后复核（同 SUB-08 英文轨的两步选轨）。
- 英文轨的自动选择同步调整：`SubtitleTrackScorer` 复核时排除按内容判定为中文的未标注轨，避免把外挂的中文 srt 当成英文轨。

### 2.2 分类

`ReferenceKind`：`Simplified`、`Traditional`、`Bilingual`。

1. **标题关键词**（不区分大小写）：含“双语”“中英”“简英”“繁英”“chs&eng”“cht&eng”“bilingual”为双语；含“繁”“cht”“traditional”“big5”“zh-hant”“zh-tw”“zh-hk”为繁体；含“简”“chs”“simplified”“gb”“zh-hans”“zh-cn”为简体。外挂文件用文件名去掉视频文件名后的部分判断（如 `.chs&eng.ass`）。
2. **标题看不出时按内容**：同时含汉字行和字母行的条目占 60% 以上为双语；否则统计一组繁简不同形的常用字（如 們/们、這/这、說/说、來/来、會/会、為/为、個/个、裡/里、麼/么、對/对，共 40 个左右，写死在代码里），繁体形计数大于简体形计数的 1.5 倍为繁体，其余为简体。

### 2.3 自动选择

按以下顺序取第一条：简体 > 双语 > 繁体；同一类里，标题含“特效”“effect”“forced”“sign”“歌词”的排后面，其余按条目数和英文轨条目数之差的绝对值从小到大，再按原始顺序。自动选择的结果不写入选择记录（第 5 节）。

### 2.4 外挂中文字幕的编码

外挂 srt、ass 的解码顺序改为：BOM（UTF-8、UTF-16 LE/BE）→ 严格 UTF-8 → 严格 GB18030 → 严格 Big5 → Windows-1252。GB18030 和 Big5 两者都能严格解码时，取解码后汉字字符占比高的；占比都低于 30% 时视为非中文，回到 Windows-1252（英文 srt 里偶尔的重音字母不会被误判成中文）。用 .NET 自带的 `CodePagesEncodingProvider`，不加依赖。外挂字幕的提取器版本随之升为 `srt-2`、`ass-2`，`subtitle_track_cache` 里的旧条目自然失效重提。

## 3. 预处理

`ReferenceCuePreparer.Prepare(IReadOnlyList<Cue> cues, ReferenceKind kind) -> IReadOnlyList<ReferenceCue>`，`ReferenceCue(int Rid, TimeSpan Start, TimeSpan End, string Text)`，`Rid` 就是参考轨的 `Cue.Index`：

- 文本先按 `CueText.ForDisplay` 去掉样式标记，按行切开，去掉首尾空白和空行。
- 双语轨每条只保留含汉字的行；其他类别去掉只含拉丁字母、数字和标点的行（通常是招牌或片名的英文），其余保留。
- ASS 轨：带 `\pos`、`\move` 等定位或动画覆盖标签、且不含汉字的事件去掉；样式名含“OP”“ED”“歌词”“注释”“staff”的事件整条去掉。
- 处理后没有剩余文本的条目丢掉。多行用 `\n` 连接，作为 `Text`。

## 4. 整体偏移

`ReferenceOffsetEstimator.Estimate(IReadOnlyList<Cue> english, IReadOnlyList<ReferenceCue> reference) -> OffsetEstimate(TimeSpan Offset, double MatchRatio, bool Usable)`：

1. 英文条目只取会发给模型的（`TranslationItems.IsPassthrough` 为假）。对每条英文的开始时间，找参考轨里开始时间在 ±10 秒内的所有条目，把差值放进 100 毫秒一格的直方图。
2. 取计数最多的一格及左右两格，差值的中位数为候选偏移。
3. 匹配率：参考轨按某个偏移平移后，开始时间差不超过 300 毫秒、或时间区间重叠不少于两者中较短者一半的英文条目占比。分别算不平移和按候选偏移平移的匹配率；后者比前者高出至少 3 个百分点时 `Offset` 取候选偏移，否则取 0（不平移）。`MatchRatio` 是所取偏移下的匹配率。
4. `MatchRatio` ≥ 0.8 时 `Usable` 为真；否则这一集不带参考，原因为“时间对不上”。

阈值依据第 10.2 节小试验（《权力的游戏》S06E03）：
- 同一片源的英文轨和简体轨，匹配率在普通英文轨上为 99.8%（偏移 0），在 SDH 轨上不平移时为 90.4%；把参考轨时间倒过来当作内容无关的轨，匹配率仍有 49.8% 和 53.7%，所以门槛取 0.8，不用 0.5。
- SDH 轨的候选偏移是 −360 毫秒，匹配率只比不平移高 1.3 个百分点，平移后反而有更多英文条目找不到 200 毫秒重叠的参考句（39 → 43 条）：这是 SDH 轨各句时间自身的差异，不是整体错位，所以用“高出 3 个百分点”判断要不要平移，而不是按偏移大小。人为平移 +2.5 秒、−7 秒的参考轨都能准确找回偏移。

## 5. 参考选择的保存

- 迁移 `0013_media_reference_choice`：表 `media_reference_choice`，主键 `media_id`，列 `mode`（`track` 或 `none`）、`track_id`（`mode = track` 时为轨道 ID，否则为空串）；外键 `media_id → media_item(id) ON DELETE CASCADE`。没有行表示自动选择。
- Core `ReferenceChoice(string MediaId, ReferenceChoiceMode Mode, string TrackId)`（`Abstractions`），接口 `IReferenceChoiceRepository`：`Find(string mediaId)`、`Save(ReferenceChoice choice)`；Infrastructure `SqliteReferenceChoiceRepository`。
- 记住的轨不存在了（外挂文件被删或改名）时按自动选择处理，不删记录。
- 同一视频的几条英文字幕轨共用一个选择。

## 6. 准备：从选择到 `PreparedReference`

Presentation `PlayerReference`（每个播放页一个）：

- 打开视频、英文轨确定后，按选择（或自动选择）在后台提取参考轨，复用 `ISubtitleSource` 和 `subtitle_track_cache`，可取消；英文轨切换后重新计算偏移，不重新提取。
- 准备结果是 Core `ReferenceState`：
  - `Unavailable(ReferenceSkipReason Reason)`：`NoChineseTrack`、`UserDisabled`、`ReadFailed`、`TimingMismatch`；
  - `Ready(PreparedReference Reference)`：`PreparedReference(string TrackId, string TrackLabel, IReadOnlyList<ReferenceCue> Cues, TimeSpan Offset, string Fingerprint)`，`Cues` 已按 `Offset` 平移并按开始时间排序。
- `Fingerprint` = SHA-256（`ReferencePromptVersion` + 每条 `Rid`、平移后的开始和结束毫秒、`Text`，用 `\n` 连接，UTF-8）。它只由参考内容决定，不含轨道 ID 和路径，所以同一份字幕换了文件位置不影响缓存。
- 点“开始 / 继续翻译”时参考还在提取：和英文轨一样等待，面板显示读取进度。提取失败或偏移不可用时这次不带参考，`TranslationJobRequest.Reference` 为空，按不带参考的缓存键翻译；面板显示原因（UX-TRN-06d）。
- `TranslationJobRequest` 加 `PreparedReference? Reference { get; init; }`；`BatchWork` 随之带上，批次拆分、修补请求、继续翻译都用同一个。
- “翻译”页的选择块数据：`PlayerReference.Items`（每条候选轨的标签、分类、是否自动选择，最后一项“不使用参考”）、`Selected`、`State`；改选时写选择记录、重新准备，发 `Changed`。这个视频有任务正在翻译或排队时 `CanChange` 为假。

## 7. 请求

### 7.1 用户消息

`TranslationRequestBuilder.BuildUserWithParts` 加参数 `ReferenceWindow? reference`。有参考时在 `glossary` 之后、`context_before` 之前写 `reference`，并在 `items` 的元素里写 `ref`；没有时这两个字段都不写：

```json
{
  "series_background": "…",
  "glossary": [ … ],
  "reference": [{"rid": 31, "text": "天黑前我们得赶到灯塔"}, {"rid": 32, "text": "小心礁石"}],
  "context_before": [ … ],
  "items": [{"id": 120, "text": "We have to get to", "ref": [31]},
            {"id": 121, "text": "the lighthouse before dark.", "ref": [31]}],
  "context_after": [ … ]
}
```

`ReferenceWindow.Select(PreparedReference reference, IReadOnlyList<Cue> items) -> ReferenceWindow`（`items` 是本次要翻的条目，修补请求时只是那几条）：

- **窗口**：从本次第一条的开始时间前 5 秒，到最后一条的结束时间后 5 秒，取时间上与窗口有重叠的参考条目，按 `Rid` 排序。
- **对应提示**：每条英文的 `ref` 是与它时间重叠不少于 200 毫秒的参考条目的 `Rid`，按 `Rid` 排序；没有时不写。上下文条目不写 `ref`。
- **数量上限**：参考条目最多为本次条目数的 3 倍（至少 10 条）。超出时先保留被某个 `ref` 引用的，其余按到窗口中心的时间距离从近到远保留。
- 窗口里一条参考都没有时，`ReferenceWindow` 为空，这一次请求按不带参考处理（不写字段，也不加参考规则）。

### 7.2 系统消息

`TranslationPrompt` 加 `ReferenceRules`（英文写，带版本号 `ReferencePromptVersion = 1`）。只在本次请求带了参考时接在原系统消息后面，内容：

1. `reference` 是同一段视频的官方中文字幕，时间上大致对应，但不保证逐句对应；`ref` 是按时间算出的提示，可以不按它来。
2. 参考句和这条英文意思一致时，沿用参考的说法；一句参考对应多条英文时，按英文拆开；一条英文对应多句参考时，合起来用。换行跟英文条目走，不照搬参考句的换行。
3. 参考缺失或明显不是这条英文的意思时，自己翻；不能把属于别的英文条目的内容放进这一条。
4. 参考可能是繁体，或含港台用词；输出一律用简体中文和大陆用法。
5. 人名、地名在参考和 `glossary` 里写法不同时，以参考为准。
6. 本句释义和这一条的译文一致：词或短语在译文里有对应说法时，释义用这个说法；没有时，给出它在这一句里的意思。
7. 每个输出元素紧跟在 `"id"` 后面加 `"source"`：沿用或改写了参考句时为 `"official"`，自己翻的为 `"own"`。示例写成 `{"id":120,"source":"official","translation":"……","glosses":[]}`。

`source` 的位置是小试验定下的：放在 `glosses` 后面时，带参考的回复 3 次里 3 次在输出到九成左右时 JSON 结构出错（`glosses` 数组提前闭合或释义重复一遍），整批无法解析；放在 `id` 后面后 3 次都完整通过校验。

### 7.3 输出与校验

- 输出格式在 [architecture-translation.md](architecture-translation.md) 第 3.2 节的基础上，每个元素可在 `id` 后带 `"source": "official" | "own"`；解析不依赖字段顺序。
- 第 6.2 节的逐条校验不变。`source` 缺失、不是这两个值时，这一条照常判定，`source` 记为未标注；不重试、不修补。
- `cue_result` 加列 `source`（`official`、`own` 或空串），与译文一起写入。不带参考的条目为空串。显示译文不读它；请求记录和以后的统计用。

### 7.4 批次大小

[architecture-translation.md](architecture-translation.md) 第 4.1 节“上下文长度能容纳的条数”的输入估算里，每条加 `q_ref` = 本集平均每条英文对应的参考字符数 × 0.7 + 16（汉字按约 0.7 token 每字估算，16 是 `rid`、`ref` 和参考条目 JSON 结构的开销；小试验里 100 条英文带 125 句参考，输入多了约 2,800 tokens，扣掉参考规则约 330 tokens 后每条约 24 tokens，其中参考字符约 12.5 字）；平均数在准备参考时用窗口规则对全轨算一次。输出侧每条多几个 token，由第 4.2 节按实际 `usage` 修正的 `q_out` 吸收，不另设。

## 8. 缓存

- 带参考时缓存键加上参考指纹：`cache_key` = SHA-256（`source_hash` + `profile_fingerprint` + `reference.Fingerprint`）；不带参考时公式不变。细则和显示规则见 [architecture-translation-cache.md](architecture-translation-cache.md) 第 1 节。
- `translation_revision` 加列 `reference_fingerprint`（不带参考为空串）和 `reference_track_label`（开始时参考轨的标签，供“来自旧配置”的说明和请求记录用）。
- `media_translation` 加列 `reference_fingerprint`：这条字幕轨最近一次开始翻译时用的参考指纹。海报等处计算部分缓存的状态时用它拼出缓存键，不用为了显示状态去提取参考轨（[architecture-translation-cache.md](architecture-translation-cache.md) 第 3.3 节）。
- 迁移 `0014_translation_reference` 加以上各列和第 7.3 节的 `cue_result.source`，默认空串，已有数据都算不带参考。

## 9. 请求记录

- `TracePartName` 加 `Reference`，`BuildUserWithParts` 记下 `reference` 字段的起止位置和条数；“请求组成”色带多一段参考译文（[architecture-translation-trace.md](architecture-translation-trace.md) 第 2 节）。
- 每次尝试的记录加：参考轨标签、偏移、本次窗口的参考条目；逐条结果加 `ref` 和 `source`。详情页的显示见 [product-design-player-translation-trace.md](../product-design/product-design-player-translation-trace.md) UX-TRN-18a。
- 参考句是字幕文本，和英文原文一样保存在本机记录里，随这一集的译文一起删除。

## 10. 测试

### 10.1 自动测试

- **Core**：
  - 候选与分类：按语言标签、标题关键词、外挂文件名、内容统计分别得到简体、繁体、双语；强制字幕和英文轨不入选；未标注且汉字行不足 30% 的轨不入选；自动选择的顺序和“特效”轨排后。
  - 英文轨选择排除按内容判定为中文的未标注轨。
  - 预处理：双语轨只留汉字行，ASS 定位行和 OP/ED 样式被去掉，空条目丢弃。
  - 偏移：合成英文轨和平移 0、+2.5、−7 秒的参考轨都能找回偏移（误差 ≤ 100 毫秒）且 `Usable`；每句时间各自抖动几百毫秒、整体不错位的参考轨取偏移 0；时间倒过来的同一条参考轨（匹配率约 50%）`Usable` 为假。
  - 窗口：5 秒边界、200 毫秒重叠阈值、3 倍上限的保留顺序、修补请求只按那几条取窗口、窗口为空时不写字段。
  - 请求与缓存键：不带参考时 `BuildUserWithParts` 的输出、系统消息、`cache_key` 与改动前逐字节一致（用改动前生成的夹具对比）；参考文本、时间或 `ReferencePromptVersion` 任一变化时指纹变化；分类结果不影响请求和缓存键。
  - 校验：缺少 `source` 或取值非法时这一条仍合格，记为未标注。
- **Infrastructure**：GB18030、Big5 编码的外挂中文 srt 解码正确，带重音字母的英文 srt 仍按 Windows-1252；迁移 `0013`、`0014` 在已有数据上升级后旧缓存照常显示；选择记录的读写。
- **请求记录**：组成色带各段（含参考段）的起止位置拼回去等于用户消息。
- **Presentation**：参考选择块在自动选择、改选、不使用参考、没有中文轨、翻译中锁定、时间对不上、读取失败几种状态下的文字和可点状态。

### 10.2 小试验（写实施计划前）

用本机一集真实片源（只读），脚本放在 `scripts/`，输出在 `tmp/`，结论写进[小试验记录](../tasks/2026-12-05-reference-spike/record.md)：

1. `scripts/Measure-ReferenceAlignment.cs`：用项目自己的读取器提取英文轨和中文轨，统计偏移、匹配率、每条英文按 200 毫秒重叠对应 0 / 1 / 2 条以上参考的比例、窗口大小，以及人为平移和时间倒置的对照。
2. `scripts/Compare-ReferenceTranslation.cs`：取同一段 100 条，不带参考和带参考各请求若干次，用 App 的 `BatchResponseValidator` 判定，比较 `source` 为 `official` 的比例、输入和输出 tokens 的增加量、两种请求各自前后两次的差异，列出译文不同的句子给用户看。
3. 按结果调整第 4 节和第 7.1 节的阈值。

主流程验证：同一集点“开始翻译”带参考翻完，断网后重新打开仍显示译文；换“不使用参考”后显示为“来自旧配置”、不发请求。
