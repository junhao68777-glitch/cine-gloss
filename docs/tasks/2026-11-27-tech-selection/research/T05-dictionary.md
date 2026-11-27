# T05 词典、基础词表与考试词表调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

推荐以 ECDICT 仓库基础版 CSV 原型化本地查词、词形、考试标签和短语匹配。仓库 MIT 声明和数据上游授权需分别判断，发布前先核实拟分发字段的授权，再固定源版本、在构建时转成只读 SQLite 随包分发，并随包附许可证和数据来源。基础词推荐以归一化词元命中 `zk` 或 `gk` 的单词为初版，是否额外纳入前 N 个高频词由用户决定。音标覆盖约 28.3%，推荐对缺失项显示缺失状态，并评估来源明确的音标补充。见下表、本机实测和[上游许可](https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/LICENSE)。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| ECDICT CSV → 构建时生成 SQLite（推荐作为原型） | 可离线按词条查，单一来源提供 5 类标签及词形关联 | 全字段 SQLite 实测 74.26 MiB，音标缺口明显，数据权利待核实 | DIC-01～04 可在原型验证。按 C-04 确认授权后才随包分发 |
| 加载独立 `lemma.en.txt` | 五个指定样例均含目标原形，`better` 还能找到 `well` | 文件头只明示研究或教育用途，多个候选需消歧 | V1 推荐先用 CSV `exchange` 验证 DIC-02，独立文件仅作本次对照 |
| spaCy lookups 的英语规则、例外和词形表 | 有可单独评估的词形资源，方便补充例外 | 需核对下载版本和表的来源，移植与样例覆盖未实测 | DIC-02 的备用候选。见[表注册入口](https://raw.githubusercontent.com/explosion/spacy-lookups-data/master/spacy_lookups_data/__init__.py)和[MIT 原文](https://raw.githubusercontent.com/explosion/spacy-lookups-data/master/LICENSE) |
| CMUdict 补美式发音／Wiktionary 补释义与音标 | 可按来源单独注明，减少对单一数据集的依赖 | CMUdict 使用 ARPAbet，显示 IPA 需验证转换，英式音标另找来源。Wiktionary 需核对各条授权与中文覆盖 | DIC-01 的候选补充。见[CMUdict](https://github.com/cmusphinx/cmudict)和[Wiktionary 版权](https://en.wiktionary.org/wiki/Wiktionary:Copyrights) |
| 独立考试词表 | 可单独对照版本和标签口径 | KyleBing 的词表上游待核，exam-data 的数据有非商业与相同方式共享条件 | DIC-03 的对照来源。仅在授权和口径核实后考虑随包 |

**本机实测。** 使用 ECDICT 提交 `39cfb9672c0906b63569e0453c2e6abfb9ab182a` 的 `ecdict.csv`（66,009,548 字节）及 `lemma.en.txt`（2,318,694 字节）。README 称仓库 CSV 为约 76 万条的基础版，另有更大的压缩版。本次统计仅涵盖这两个固定文件，日志位于 `E:\watch\tmp\research\G02\stats.txt`。[固定版 README](https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/README.md)

| 项目 | 结果 |
| --- | --- |
| 总词条及字段覆盖 | 770,611 行（排除表头）。音标非空 218,065／28.2977%。`translation` 非空 770,238／99.9516%，含常用或扩展 A 区汉字 769,032／99.7951%。同时有音标和该口径中文释义 217,586／28.2355%。字段存在率未衡量释义准确度 |
| 标签词数 | `zk`（中考）1,603、`gk`（高考）3,677、`cet4`（四级）3,849、`cet6`（六级）5,407、`ky`（考研）4,801。CSV `tag` 以空白拆分，一行可同时计入多类。`ky ∩ cet6` 有 4,112 条，推荐可独立显示两个标签 |
| 基础词候选 | `zk ∪ gk` 有 3,726 条，排除所有含空白的词条后有 3,725 条。`the`、`go` 和 `be` 有中高考标签，`is` 自身无这些标签。按词元识别时可将 `is` 归到 `be` |
| 短语 | 字面含空格 366,599 条，其中 366,152 条的中文释义含汉字。`look up`、`give in`、`come up with`、`by the way` 均存在，均有中文释义、无音标。总数只统计空格，含术语等多词条目 |
| SQLite 主键查找 | 数据库 77,864,960 字节，保留 CSV 全字段，`word TEXT PRIMARY KEY COLLATE NOCASE`、`WITHOUT ROWID`。Python 3.12.9 / SQLite 3.45.3，同一连接先预热 1,000 次，再逐次读取固定种子抽取的 10,000 个主键及整行：10,000 命中，共 812.877 ms，平均 0.081288 ms/次。未测冷启动或 UI 时间 |

按 README，`exchange` 用 `/` 分隔 `类型:值`，`0:` 的值为 lemma。下列目标原形在 CSV 均存在。推荐先保留原词命中及其独立义项，再优先展示对应的词元，可在反向候选有歧义时按词性或当前句选择（推断）。`lemma.en.txt` 仅用于此次交叉核对。[格式说明](https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/README.md)

| 输入 | CSV 的 `exchange` 中 `0:` | 从 CSV 原形条目正向变形字段反查 | 独立 lemma 文件 |
| --- | --- | --- | --- |
| `running` | `run` | `run`、`running` | `run` |
| `went` | `go` | `go` | `go` |
| `cities` | `city` | `city` | `city` |
| `looked` | `look` | `look` | `look` |
| `better` | `good` | `good` | `good`、`well` |

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| DIC-01 | 部分 | 本机 SQLite 支持离线词条，释义近全覆盖，音标只覆盖约 28.3%。`phonetic` 以英式为主，当前 CSV 未提供独立英美音标字段，产品设计 UX-DIC-04 的双音标需补数据。拟分发数据的上游授权待核 |
| DIC-02 | 满足（样例与数据能力） | `running`、`went`、`cities`、`looked`、`better` 均可由 CSV `0:` 定位到存在的目标词元。真实字幕上的多义词还原准确率未测 |
| DIC-03 | 满足（样例与数据能力） | 当前 CSV 有 `ky` 与 `cet6` 词表，按词元查标签，UI 分别开启各类。完整性和对应官方大纲版本待核 |
| DIC-04 | 满足（指定词条覆盖） | 四个样例均可离线查得中文。推荐在同一字幕条目内按词边界匹配连续词序列、重叠时优先最长（推断）。不连续短语的识别效果待验证 |
| DIC-07 | 部分 | 词典提供通用释义。当前句义从 TRN-17 的翻译缓存按字幕条目和词／短语读取，未翻译则提示，查词操作只读本地。应用流程尚未实测 |
| TRN-17 | 部分 | 推荐用 3,725 条单词候选按词元判断，在非基础单词和已识别短语上保留本句义。已识别短语的本句义独立于组成单词的基础词标志。待用户确认阈值与实际学习体验 |
| NFR-03 | 部分 | 本机温态 SQLite 平均查询 0.081288 ms，低于 100 ms 目标。该目标按卡片显示验收，尚需实测含分词、候选匹配和 UI 的整条路径 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| ECDICT 仓库 | MIT，`Copyright (c) 2025 Linwei` | 对其有权许可的内容允许分发，保留版权和许可声明。README／Wiki 列出 EDictAZ、若干考试词表、网上采集音标、cdict、WordNet、Wiktionary、diaosi 等来源，未找到逐字段或词条的权利清单 | [MIT 原文](https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/LICENSE)、[双解释义来源](https://github.com/skywind3000/ECDICT/wiki/%E5%8F%8C%E8%A7%A3%E9%87%8A%E4%B9%89) |
| ECDICT `lemma.en.txt` | 文件头明确称 “free to use for any research and/or educational purposes”，并列出 BNC、NodeBox、Someya 词表 | 商用和一般再分发授权未核实。仓库 MIT 与单文件声明的适用关系需上游确认 | [固定版文件](https://github.com/skywind3000/ECDICT/blob/39cfb9672c0906b63569e0453c2e6abfb9ab182a/lemma.en.txt)、[BNC 许可](https://www.natcorp.ox.ac.uk/docs/licence.html) |
| WordNet / Wiktionary | WordNet 自有许可。英语 Wiktionary 原创条目为 CC BY-SA 4.0／GFDL 双许可 | 若直接选用 WordNet 数据，按其许可随分发保留声明。若选用 Wiktionary 派生数据，逐条核对授权，按所选许可署名并履行相同方式共享等义务 | [WordNet 原文](https://wordnet.princeton.edu/license-and-commercial-use)、[Wiktionary 原文](https://en.wiktionary.org/wiki/Wiktionary:Copyrights) |
| spaCy lookups / CMUdict | MIT／CMU 两条款许可，明确覆盖 CMUdict 数据文件 | 可作为补充候选，保留各自声明。spaCy 还需核对所取具体表有无额外数据来源条件 | [spaCy 原文](https://raw.githubusercontent.com/explosion/spacy-lookups-data/master/LICENSE)、[CMUdict 原文](https://raw.githubusercontent.com/cmusphinx/cmudict/master/LICENSE) |
| KyleBing 词表、exam-data CET/NETEM | KyleBing 仓库 BSD 3-Clause。exam-data 数据 CC BY-NC-SA 4.0，例句另循各自许可 | KyleBing 的 BSD 对有权授予的内容允许按条款分发，原始词书／释义出处未查清。exam-data 推荐只作口径对照 | [KyleBing 原文](https://github.com/KyleBing/english-vocabulary/raw/refs/heads/master/LICENSE)、[CET 许可与来源](https://github.com/exam-data/CETVocabulary#许可与参与)、[NETEM 许可与来源](https://github.com/exam-data/NETEMVocabulary#许可与参与) |
| SQLite | 核心源代码奉献到公有领域，生成的数据库不由 SQLite 许可赋权 | 引擎可分发。数据库中的词典数据仍遵循数据许可，实际选用的 .NET 驱动另看其许可 | [SQLite 版权说明](https://www.sqlite.org/copyright.html) |

## 待用户决定

1. 基础词首版是否采用 `zk ∪ gk`。推荐先用 3,725 条单词候选，之后将可能补入的少量高频词与片段查词体验一起评估，再确定高频排名来源和 N。
2. 音标准备覆盖到什么程度。推荐先确认是否允许缺项，以及 UX-DIC-04 是否坚持区分英美音标，再决定是否引入明确可分发的补充源。
3. 若发版前仍无法核实 ECDICT 关键数据的再分发权，推荐切换到可溯源的查词数据和考试标签，或由用户自行导入其有权使用的词库。后一选项仍需验证能否达到 V1 的离线查词和标记验收。

## 未核实

- ECDICT `translation`、`phonetic`、`tag`、`exchange` 各自的再分发权和第三方声明。仓库 MIT 允许分发其软件，README／Wiki 同时记载多来源内容，且 `lemma.en.txt` 的单文件声明只提研究和教育。发布前应让维护者确认具体数据快照和字段的授权范围，补齐原许可，并核对 BNC 衍生资料与考试词表的条件。对于 Wiki 称为“开源”的 [diaosi](https://github.com/fxsjy/diaosi)，公开文件列表未见许可原文，需向上游确认。
- 考试标签所依据的大纲版本、覆盖率和近年变化。待取得可合法对照的当期大纲后做差异检查；不能用不同项目的词数直接推出漏词率。
- 方言音标覆盖、实际字幕中的短语误报/漏报、形态消歧和从指向单词到卡片显示的 100 ms 指标。应在 V1 落地时用代表性字幕、冷/热启动实测，检查英美音标及不足项的显示。

## 来源

- [ECDICT 固定版 README、字段格式和数据来源](https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/README.md)（2026-11-27）
- [ECDICT 固定版 MIT LICENSE](https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/LICENSE)（2026-11-27）
- [ECDICT 固定版源码归档和本次 CSV、词形文件](https://codeload.github.com/skywind3000/ECDICT/zip/39cfb9672c0906b63569e0453c2e6abfb9ab182a)（2026-11-27）
- [ECDICT Wiki 的选词说明](https://github.com/skywind3000/ECDICT/wiki/%E9%80%89%E8%AF%8D)及[双解释义来源](https://github.com/skywind3000/ECDICT/wiki/%E5%8F%8C%E8%A7%A3%E9%87%8A%E4%B9%89)（2026-11-27）
- [独立词形文件](https://github.com/skywind3000/ECDICT/blob/39cfb9672c0906b63569e0453c2e6abfb9ab182a/lemma.en.txt)，其文件头可在本机 `E:\watch\tmp\research\G02\ecdict\lemma.en.txt` 查看（2026-11-27）。
- [CMUdict](https://github.com/cmusphinx/cmudict)、[spaCy lookups 数据注册入口](https://raw.githubusercontent.com/explosion/spacy-lookups-data/master/spacy_lookups_data/__init__.py)、[英语 Wiktionary 版权政策](https://en.wiktionary.org/wiki/Wiktionary:Copyrights)（2026-11-27）
- [KyleBing 考试词库](https://github.com/KyleBing/english-vocabulary)、[exam-data 六级词表](https://github.com/exam-data/CETVocabulary)、[exam-data 考研词表](https://github.com/exam-data/NETEMVocabulary)（2026-11-27）
- 本机统计：`E:\watch\tmp\research\G02\stats.py` 与 `E:\watch\tmp\research\G02\stats.txt`，执行 `python -I`；产品口径见 `E:\watch\docs\requirements.md` 和 `E:\watch\docs\product-design\product-design-player.md`。
