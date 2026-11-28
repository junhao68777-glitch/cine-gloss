# 架构：查词与词典数据

用途：查词的技术方案，包括分词、词形还原、短语匹配、基础词与考试词、卡片数据、`dict.db` 的生成与读取。查词界面见 [product-design-player.md](../product-design/product-design-player.md) 第 4 节；字幕排版和单词命中表见 [architecture-player.md](architecture-player.md) 3.5；总览见 [architecture.md](architecture.md)。
更新：2026-11-28，v1.0（写 M3 计划时从 architecture-player 第 4 节拆出，补卡片主体规则、连字符复合词、短语整段键、未收录词和生成流程）。

第 6 节第二条（翻译时生成未收录词的意思）是目标规则，M4 实现。其余已在 M3 实现。

依据：T05（ECDICT）、T15（音标）、决定 D05、D14；数据版本见 `scripts/deps.lock.json`。

## 1. 模块与接口

| 位置 | 内容 |
| --- | --- |
| Core `CineGloss.Core.Lexicon` | 纯逻辑：`StoreLexicon` 按第 2～5 节实现 `ILexicon`；`ExamRules` 判断下划线和卡片标签；`ILexiconStore` 读词典行；`MemoryLexiconStore` 是内存实现，供 DictBuilder 和测试使用 |
| Infrastructure `Lexicon/SqliteLexiconStore` | 只读打开 `dict.db`，实现 `ILexiconStore` |
| DictBuilder | 读 ECDICT、Britfone、CMUdict，生成 `dict.db`（第 7 节）。短语键用 Core 的 `StoreLexicon` 加 `MemoryLexiconStore` 计算，保证和运行时用的是同一套规则 |
| Presentation `Player/Lookup/` | `PlayerLookup`（悬停、卡片开关、自动暂停、每句的分析和标记缓存）、`LookupCardBuilder`（卡片内容） |
| App.Windows | 命中表、高亮和下划线画布、卡片控件 |

```csharp
public interface ILexiconStore {
    WordEntry? FindWord(string word);                 // word 已规范化（第 2 节）
    string? FindLemma(string form);                   // 反查表：没有自己词条的变形 → 原形
    IReadOnlyList<PhraseEntry> FindPhrases(string key);
}
public interface ILexicon {
    LookupResult? Lookup(string surfaceWord);          // null = 词典未收录
    SentenceAnalysis Analyze(IReadOnlyList<TextSegment> segments);  // 一句原文的单元和短语
    bool IsBasicWord(string lemma);
}
```

## 2. 分词

- 用 `CueText.Segment` 切分显示文本：片段为 `[A-Za-z0-9]+(?:['’][A-Za-z0-9]+)*`，其中含数字的片段不算单词（不能查、不画线）。
- 规范化：转小写（不依赖区域设置），`’` 换成 `'`。
- **连字符复合词**：两个单词之间只隔一个 `-` 时属于同一组。整组（用 `-` 连接）在词典里有词条时，整组是一个单元：指向任何一段都查整组，并整体高亮；否则每段各是一个单元。
- **单元的键**：查到词条时为主体词条的 `word`，查不到时为规范化后的原文。短语匹配用键序列。
- 相邻两个单元之间只有空白或换行时才能连成短语；中间有标点（逗号、句号、破折号等）就断开。

## 3. 查词与卡片主体（DIC-02）

`Lookup(w)`，`w` 为规范化后的原文：

1. `w` 有词条 `e`：`e` 的 `lemma`（ECDICT `exchange` 的 `0:` 项）存在、不等于 `w` 且有词条时，主体为原形词条，并记“`w` → 原形”；否则主体就是 `e`。
2. `w` 没有词条：反查表有原形且原形有词条时，主体为原形词条。
3. 仍没有：按规则还原，依次试 `-ies→-y`、`-ied→-y`、`-ing`、`-ed`（这两项依次试去掉后缀、去掉后补 `e`、去掉重复的末辅音）、`-es`、`-s`；结果必须有词条。
4. 仍没有：去掉结尾的 `'s`、`'re`、`'ll`、`'ve`、`'m`、`'d`、`n't`，对剩下的部分重做 1～3。
5. 都没有：词典未收录（第 6 节）。

**原词本身**：第 1 步主体换成原形时，原词词条里没有提到原形（不含“<原形>的”）、也不以 `[` 开头（`[计]` 之类的领域义）的释义，作为“原词本身”另列。例如 left 主体是 leave，另列“left 本身：a. 左边的…”；went、cities 只是变形说明，不另列。

## 4. 短语（DIC-04）

- `phrase` 表的键是短语各单元的键用一个空格连接，由 DictBuilder 用第 2、3 节的规则算出。例如 “look up” 和字幕里的 “looked up” 都得到键 `look up`。
- 匹配：从每个单元起，依次试 5、4、3、2 个单元的键，取第一个命中的（最长）；同一个键有多条短语时，优先选与原文（小写）完全相同的，否则取按字母序的第一条。
- 一个单元属于多个匹配时，取最长的；一样长时取开始得早的。
- 本句释义里模型给出的短语（[architecture-translation.md](architecture-translation.md) 第 3 节）优先于词典匹配。

## 5. 基础词与考试词（DIC-03、TRN-17）

- **基础词**：主体词条带 `zk` 或 `gk` 标签（约 3,725 个，D14）。基础词不生成、不显示本句释义，不画下划线，卡片上不显示考试标签。
- **下划线**（UX-DIC-06）：只给非基础词画。带 `ky` 且“考研”开关打开时为考研色；否则带 `cet6` 且“六级”开关打开时为六级色；否则不画。
- **卡片标签**：非基础词带 `ky` 显示“考研”，带 `cet6` 显示“六级”；两者都没有、也没有 `cet4` 时显示“超纲词”。标签不受下划线开关影响。
- 考试标签都按主体词条判断，所以 saw（see 的过去式）按 see 判断。

## 6. 词典未收录的词

- 卡片标题为原文，注明“词典未收录”，“本句中”框显示“翻译这一句后生成”；没有其他内容时不自动暂停。
- 意思由翻译时一起生成，查词时不发请求（DIC-07）：翻译请求点名要求解释这一句里未收录的词，规则见 [architecture-translation.md](architecture-translation.md) 3.3；剧集对照表里有的词直接显示对照表译名。

## 7. 词典数据 `dict.db`

### 7.1 表

`PRAGMA user_version` 为 Core 常量 `LexiconSchema.Version`（目前为 1），读取时不一致就当作没有词典。

| 表 | 字段 |
| --- | --- |
| `word` | `word`（主键，规范化小写）、`headword`（词条原拼写）、`phonetic_uk`、`phonetic_us`（各最多 2 个读音，用 `\|` 分隔，不带斜杠）、`senses`（最多 3 条“词性. 释义”，用换行分隔）、`tags`（整数位：zk 1、gk 2、cet4 4、cet6 8、ky 16）、`lemma`（`0:` 项，可空） |
| `lemma` | `form`（主键）→ `lemma`：只收没有自己词条的变形，从各词条 `exchange` 的 `p`、`d`、`i`、`3`、`s`、`r`、`t` 项展开；同一变形对应多个原形时，取 ECDICT `frq` 排名靠前的（0 视为最后），再按字母序 |
| `phrase` | `key`、`phrase`、`senses`，主键（`key`、`phrase`） |

三张表都是 `WITHOUT ROWID`。

### 7.2 选取规则

- 只收 ECDICT 中至少有一条含汉字的释义的条目。`translation` 按字面的 `\n` 分行，去掉 `[网络]` 开头的行，取前 3 行。
- 不含空格的条目进 `word`。只有大小写不同的重复条目，取全小写的那条；没有全小写的，取文件里先出现的。
- 含空格、由 2～5 个单词组成、只含字母、空格、`'`、`-` 的条目进 `phrase`；其余多词条目不收。
- 不带英文释义、柯林斯星级、牛津标记等用不到的字段。

### 7.3 音标（T15、D05）

- **英音**：先取 Britfone（最多 2 个读音，按文件顺序）。记号转成国内词典习惯：`ɹ→r`、`ɛə→eə`、`ɛ→e`、`ɐ→ʌ`、`g→ɡ`；重音符从元音前移到音节开头。
- **英音补缺**：Britfone 没有时取 ECDICT `phonetic` 的第一个读音（遇到“; ”“. ”或“(for”截断），按 T15 规则转换：先统一 `ә→ə`、`:→ː`、`'→ˈ`、`,` 和不带空格的 `.`→`ˌ`、`g→ɡ`；已含 `ɪ` 或 `ʊ` 的不再转元音；其余依次替换 `ɒː`/`ɔː→ɔː`、`əː→ɜː`、`ai→aɪ`、`ei→eɪ`、`au→aʊ`、`əu→əʊ`、`ɔi→ɔɪ`、`iə→ɪə`、`uə→ʊə`，最后剩下的单个 `i`、`u`、`ɔ` 换成 `ɪ`、`ʊ`、`ɒ`。
- **美音**：取 CMUdict，ARPAbet 按下表转换；查不到时先用第 7.4 节的拼写规则生成美式拼写再查。

| 元音 | IPA | 元音 | IPA | 辅音 | IPA |
| --- | --- | --- | --- | --- | --- |
| AA | ɑː | EY | eɪ | CH / JH | tʃ / dʒ |
| AE | æ | IH | ɪ | DH / TH | ð / θ |
| AH1、AH2 / AH0 | ʌ / ə | IY1、IY2 / IY0 | iː / i | SH / ZH | ʃ / ʒ |
| AO | ɔː | OW | oʊ | NG / HH | ŋ / h |
| AW / AY | aʊ / aɪ | OY | ɔɪ | Y / R / G | j / r / ɡ |
| EH | e | UH | ʊ | 其余（B D F K L M N P S T V W Z） | 同名小写 |
| ER1、ER2 / ER0 | ɜːr / ər | UW1、UW2 / UW0 | uː / u | | |

- **重音位置**（两种来源共用）：重音 1、2 对应 `ˈ`、`ˌ`，标在该音节开头。与前一个元音之间的辅音，取能作首辅音丛的最长后缀分给本音节，其余留在前一音节。首辅音丛：除 `ŋ` 外的单个辅音；`pl pr bl br tr dr kl kr ɡl ɡr fl fr θr ʃr sp st sk sm sn sl sw tw dw kw ɡw θw pj bj tj dj kj ɡj mj nj fj vj hj lj sj`；`spl spr str skr skw spj stj skj`。`ER0` 后面紧跟重读元音时（如 garage 的 `G ER0 AA1 ZH`）拆成 `ə` 加首辅音 `r`。单音节词不标重音；最后一个音节上的次重音去掉（tomato 记为 /təˈmeɪtoʊ/）。
- **读音数和顺序**：每种口音最多 2 个。美音按与英音第一个读音的相似度排序：去掉 `ˈ`、`ˌ`、`ː` 和 `r` 后按字符编辑距离从小到大，距离相同保持 CMUdict 顺序；没有英音时保持 CMUdict 顺序。所以 read 显示为 /riːd/、/red/。

### 7.4 英式拼写转美式

只用于查 CMUdict。每条规则生成一个候选，按顺序试，取第一个在 CMUdict 里存在的：

1. 词尾 `our`，或 `our` 后接 `s`、`ed`、`ing`、`er`、`ers`、`able`、`ite`、`ful`、`less` 结尾：`our→or`（flavour、labourer、favourable）；
2. 词尾 `ise`、`ised`、`ises`、`ising`、`isation`：`is→iz`（organise）；
3. 词尾 `yse`、`ysed`、`yses`、`ysing`：`ys→yz`（analyse）；
4. 词尾 `tre`、`tres`：`tre→ter`（litre）；
5. 词尾 `ence`：`ence→ense`（offence）；
6. 词尾 `ogue`：`ogue→og`（catalogue）；
7. 词尾 `elled`、`elling`、`eller`：`ll→l`（travelled）；
8. 元音后的词尾单个 `l`：`l→ll`（appal、enrol）；
9. `ae→e`（anaemia）；
10. `oe→e`（foetus）；
11. 词尾 `mme→m`（programme）；
12. `ou→o` 只用于 `mould`、`smoulder`；
13. 单词表：gaol→jail、grey→gray、plough→plow、tyre→tire、cheque→check、aeroplane→airplane、aluminium→aluminum、kerb→curb、pyjamas→pajamas、draught→draft、storey→story。

### 7.5 生成、分发与读取

- `scripts/Build-Dict.ps1` 先运行 `Get-Deps.ps1 -Purpose data`，再运行 DictBuilder，生成 `<依赖目录>\dict\dict.db`（实测 52,629,504 字节，约 50.2 MB；本机生成约 12 秒，CI 首次生成约 37 秒）。输入哈希（锁定文件，加上 DictBuilder、`Core/Lexicon`、`Core/Subtitles/CueText.cs` 的源码）没变时跳过生成。生成后打印文件大小和覆盖率统计。
- CI 按同一组文件的哈希缓存 `dict\`，构建前运行这个脚本，所以 CI 日志里有文件大小。
- App.Windows 构建时，`dict.db` 存在就复制到输出目录，不存在也不报错；发布脚本先生成 `dict.db`，并检查发布目录里有它。
- 程序从自己的目录只读打开 `dict.db`：`Mode=ReadOnly`，不用连接池，3 条查询预编译后重复使用。启动时打开并预热（查 50 个常用词和一个短语），只在界面线程上使用。文件不存在或版本不符时查词关闭；播放页第一次出现字幕时提示“没有找到词典文件，查词不可用”。
- **查询性能**（NFR-03）：主键查找实测约 0.08 ms（T05）。单次 `Lookup` 平均不超过 1 ms；一句话的 `Analyze` 每句只算一次，结果按条目缓存。
