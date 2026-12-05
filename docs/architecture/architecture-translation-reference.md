# 架构：参考译文

用途：用视频自带的中文字幕作翻译参考（TRN-24）的技术方案：候选轨、预处理、偏移、保存与准备、测试；请求、缓存和记录见 [architecture-translation-reference-request.md](architecture-translation-reference-request.md)；缓存身份的变化写在 [architecture-translation-cache.md](architecture-translation-cache.md) 第 1 节，翻译总流程见 [architecture-translation.md](architecture-translation.md)，界面见 [product-design-player-translation.md](../product-design/product-design-player-translation.md) UX-TRN-06d。
更新：2026-12-05，v1.2（按实现更新选轨、编码与准备，将第 7～9 节独立成文；v1.1 按小试验调整偏移门槛、`q_ref`、`source` 的位置和换行规则）。

## 1. 总体做法

请求与输出、缓存和请求记录见 [architecture-translation-reference-request.md](architecture-translation-reference-request.md) 第 7～9 节。

- 每批请求带上本批时间段里的官方中文句（`reference`），每条英文附上时间上重叠的官方句序号（`ref`），由模型逐条决定沿用官方说法还是自己翻，并在输出里标记 `source`。本地不做逐句对齐，只按时间取窗口和给提示，一句对多句、漏句、错开一两秒都交给模型判断。
- 分类（简体、繁体、中英双语）只用于自动选轨和标签，不进请求、不进缓存键；繁体或港台用词由系统消息里的固定规则统一改成简体和大陆用法。
- 不带参考（没有中文字幕、选了“不使用参考”、参考未使用）时，请求、系统消息和缓存键与没有本功能时逐字节相同。

代码放在 Core 的 `Translation.Reference` 命名空间，都是纯函数或无状态类；Infrastructure 只加选择记录的仓储和外挂字幕的编码识别；Presentation 的 `PlayerReference` 负责在播放页准备参考并给“翻译”页提供选择块数据。

## 2. 候选轨与分类

### 2.1 候选轨

`ReferenceTrackScorer.Candidates(IReadOnlyList<SubtitleTrack> tracks, string translationTrackId, IReadOnlyDictionary<string, CueContentStats>? stats) -> IReadOnlyList<ReferenceCandidate>`：

- 只看文字轨（`SubtitleFormat.Graphic` 除外），排除正在翻译的英文轨和 `SubtitleTrackScorer.LooksForced` 为真的轨。
- 语言为中文（`zh`、`chi`、`zho`、`zh-*`，或 `cmn`、`yue`）的轨直接入选；语言为英文的不入选；语言未标注（外挂文件都是未标注）的轨要等提取后按内容判断：汉字行占非空行的比例不低于 30% 才入选。
- `CueContentStats` 由提取后的条目算出，包括条目数、含汉字的行数、含 ASCII 字母的行数、同一条里既有汉字行又有字母行的条目数和繁简特征字计数（第 2.2 节）。没有内容统计时，只有语言标注为中文的文字轨能入选，按标题分类。
- 英文轨的自动选择同步调整：`SubtitleTrackScorer` 复核时排除按内容判定为中文的未标注轨，避免把外挂的中文 srt 当成英文轨。

### 2.2 分类

`ReferenceKind`：`Simplified`、`Traditional`、`Bilingual`。

1. **标题关键词**（不区分大小写）：含“双语”“中英”“简英”“繁英”“chs&eng”“cht&eng”“bilingual”为双语；含“繁”“cht”“traditional”“big5”“zh-hant”“zh-tw”“zh-hk”为繁体；含“简”“chs”“simplified”“gb”“zh-hans”“zh-cn”为简体。`ExternalSubtitleFinder` 把外挂文件名去掉视频文件名后的部分记为 `ExternalSuffix`（如 `.chs&eng.ass`），分类时用它判断。内封轨按 `Title` 判断。
2. **标题看不出时按内容**：同时含汉字行和字母行的条目占 60% 以上为双语；否则统计一组繁简不同形的常用字（如 們/们、這/这、說/说、來/来、會/会、為/为、個/个、裡/里、麼/么、對/对，共 40 个左右，写死在代码里），繁体形计数大于简体形计数的 1.5 倍为繁体，其余为简体。

### 2.3 自动选择

在读取成功的候选中按简体 > 双语 > 繁体的顺序取第一条。同一类里，分类用的标题或外挂文件名后缀含“特效”“effect”“forced”“sign”“歌词”“歌詞”的排后面，再按条目数和英文轨条目数之差的绝对值从小到大排序，最后保留原始顺序。候选全部读取失败时取原始列表第一条，并提示“参考未使用：读取失败”。自动选择的结果不写入选择记录（第 5 节）。

### 2.4 外挂中文字幕的编码

外挂 srt、ass 的解码顺序改为：BOM（UTF-8、UTF-16 LE/BE）→ 严格 UTF-8 → 严格 GB18030 → 严格 Big5 → Windows-1252。GB18030 和 Big5 两者都能严格解码时，取解码后汉字字符占比高的，占比相同时取 GB18030。占比的分子为 CJK 统一表意文字（U+3400–U+4DBF、U+4E00–U+9FFF）数，分母为非 ASCII 且非空白字符数（分母为零时占比为零）。占比都低于 30% 时视为非中文，回到 Windows-1252（英文 srt 里偶尔的重音字母不会被误判成中文）。用 .NET 自带的 `CodePagesEncodingProvider`，不加依赖。外挂字幕的提取器版本随之升为 `srt-2`、`ass-2`，`subtitle_track_cache` 里的旧条目自然失效重提。

## 3. 预处理

`ReferenceCuePreparer.Prepare(IReadOnlyList<Cue> cues, ReferenceKind kind) -> IReadOnlyList<ReferenceCue>`，`ReferenceCue(int Rid, TimeSpan Start, TimeSpan End, string Text)`，`Rid` 就是参考轨的 `Cue.Index`：

- 文本先按 `CueText.ForDisplay` 去掉样式标记，按行切开，去掉首尾空白和空行。
- 双语轨每条只保留含汉字的行；其他类别去掉只含拉丁字母、数字和标点的行（通常是招牌或片名的英文），其余保留。
- ASS 轨从 `Cue.RawAss` 第九个逗号后的文本字段匹配 `\pos(`、`\move(`、`\org(`、`\fad(` 或 `\t(`，带这些标签且无汉字的事件去掉。样式名含“歌词”“注释”或 `staff`（不区分大小写），或匹配独立的大写 `OP`、`ED`（如 `OP2`）时整条去掉。
- 处理后没有剩余文本的条目丢掉。多行用 `\n` 连接，作为 `Text`。

## 4. 整体偏移

`ReferenceOffsetEstimator.Estimate(IReadOnlyList<Cue> english, IReadOnlyList<ReferenceCue> reference) -> OffsetEstimate(TimeSpan Offset, double MatchRatio, bool Usable)`：

1. 英文条目只取会发给模型的（`TranslationItems.IsPassthrough` 为假）。对每条英文的开始时间，找参考轨里开始时间在 ±10 秒内的所有条目，把差值放进 100 毫秒一格的直方图。
2. 取计数最多的一格及左右两格，差值的中位数为候选偏移。
3. 匹配率：参考轨按某个偏移平移后，开始时间差不超过 300 毫秒、或时间区间重叠不少于两者中较短者一半的英文条目占比。分别算不平移和按候选偏移平移的匹配率；后者比前者高出至少 3 个百分点时 `Offset` 取候选偏移，否则取 0（不平移）。`MatchRatio` 是所取偏移下的匹配率。
4. `Offset` 加在参考时间上。参考轨晚 3 秒时，用约 −3 秒校正。`MatchRatio` ≥ 0.8 时 `Usable` 为真；否则这一集不带参考，原因为“时间对不上”。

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

- `SubtitleLoader` 同一次通过 `ISubtitleSource.ReadCuesAsync` 读取英文、中文和未标注语言的文字轨，复用 `subtitle_track_cache`，读取可取消。条目就绪后 `PlayerReference` 在界面线程计算预处理、偏移和指纹。切换英文轨时用已有条目重新准备参考。
- 准备结果是 Core `ReferenceState`：
  - `Unavailable(ReferenceSkipReason Reason)`：`NoChineseTrack`、`UserDisabled`、`ReadFailed`、`TimingMismatch`；
  - `Ready(PreparedReference Reference)`：`PreparedReference(string TrackId, string TrackLabel, IReadOnlyList<ReferenceCue> Cues, TimeSpan Offset, string Fingerprint)`，`Cues` 已按 `Offset` 平移并按开始时间排序，另有 `CharsPerCue` 供批次估算。
- `Fingerprint` = SHA-256（`ReferencePromptVersion` + 每条 `Rid`、平移后的开始和结束毫秒、`Text`，用 `\n` 连接，UTF-8）。它只由参考内容决定，不含轨道 ID 和路径，所以同一份字幕换了文件位置不影响缓存。
- 点“开始 / 继续翻译”时英文和参考字幕一起等待读取，面板显示读取进度。准备好前用 `media_translation.reference_fingerprint` 拼缓存键，准备好后按实际指纹重新解析。提取失败或偏移不可用时这次不带参考，`TranslationJobRequest.Reference` 为空，按不带参考的缓存键翻译；面板显示原因（UX-TRN-06d）。
- `TranslationJobRequest` 加 `PreparedReference? Reference { get; init; }`；`BatchWork` 随之带上，批次拆分、修补请求、继续翻译都用同一个。
- 轨名用 `Title`（外挂为文件名），无标题时按分类写“简体中文”“繁体中文”或“中英双语”。`TrackLabel` 在名称后加“ · 内封”或“ · 外挂”，保存到修订并用于请求详情。菜单在标签后加“ · n 条”（无千位分隔符）或将条数写成“读取失败”。读取失败的候选保留在列表，当前项为自动选中的轨时，选择块再加“ · 自动选择”。
- “翻译”页的选择块数据：`PlayerReference.Items`（每条候选轨的标签、分类、是否自动选择，最后一项“不使用参考”）、`Selected`、`State`；改选时写选择记录、重新准备，发 `Changed`。这个视频有任务正在翻译或排队时 `CanChange` 为假。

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

### 10.2 已完成的小试验

已用本机一集真实片源完成小试验。脚本保存在 `scripts/`，结论见[小试验记录](../tasks/2026-12-05-reference-spike/record.md)：

1. `scripts/Measure-ReferenceAlignment.cs`：用项目自己的读取器提取英文轨和中文轨，统计偏移、匹配率、每条英文按 200 毫秒重叠对应 0 / 1 / 2 条以上参考的比例、窗口大小，以及人为平移和时间倒置的对照。
2. `scripts/Compare-ReferenceTranslation.cs`：取同一段 100 条，不带参考和带参考各请求若干次，用 App 的 `BatchResponseValidator` 判定，比较 `source` 为 `official` 的比例、输入和输出 tokens 的增加量、两种请求各自前后两次的差异，列出译文不同的句子给用户看。
3. 按结果调整第 4 节和[请求规则](architecture-translation-reference-request.md)第 7.1 节的阈值。

主流程验收见 [TRN-24 验收](../tasks/2026-12-05-reference/acceptance.md)。
