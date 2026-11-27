# T15 英美音标数据调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

本任务由主对话直接完成，覆盖 [plan-validation/G06](../plan-validation/G06-phonetics.md) 的全部验收问题。数据和统计输出在项目 `tmp/research/T13/`（不入库），没有放在 G06 计划写的 `tmp/research/G06/`。ECDICT 本身已由用户确认可用。

## 结论

- **英音：先查 Britfone（MIT），查不到再用 ECDICT 自带的 `phonetic` 字段。**
  - Britfone 是现代英音（RP）标注，带主次重音，但只有约 1.5 万词。
  - ECDICT 的 `phonetic` 覆盖面广，但用的是旧式国内词典记号：`i`、`u`、`ɔ` 表示短元音，`ai`、`əu` 表示双元音，重音写成 `'`，长音写成 `:`，央元音是西里尔字母 `ә`。少数条目是美式读法，例如 vitamin 记为 `'vaitәmin`。
  - 构建时用规则把 ECDICT 的写法转成现代 IPA（见“选项与取舍”下的转换规则）。两者合并后的英音覆盖率：S1 基础词 99.6%、S2 六级 99.8%、S3 考研 100.0%、S4 高频 96.4%。
- **美音：用 CMUdict（BSD 式许可），构建时按下面的映射表把 ARPAbet 转成 IPA。**
  - 覆盖率：S1 99.1%、S2 99.1%、S3 99.6%、S4 98.0%。
  - 查不到时，先把英式拼写换成美式再查（analyse→analyze、flavour→flavor 等）。缺失的 87 个考试词里，13 条简单规则能找回 15 个。
- **英美两项都有的比例**：S1 98.8%、S2 98.9%、S3 99.5%、S4 94.6%。剩下的多是英式词和复合词，如 aeroplane、jewellery、headteacher、by-product。
- **卡片显示**：只有一种口音时，只显示有的那种，并标“英”或“美”（推断，交用户确认）；两种都没有时，不显示音标行。
- **多音词**：
  - 规模：CMUdict 里有 8,447 个词不止一个读音，涉及六级词 800 个、考研词 743 个；Britfone 涉及六级词 312 个、考研词 304 个。
  - CMUdict 列出读音的先后不代表常用程度，比如 read 的第一个读音是 `/red/`。
  - 建议：每种口音最多显示 2 个读音。美音读音按与英音第一个读音的相似度排序，让 read 显示为 `/riːd/、/red/`，record 显示为 `/ˈrekɔːd/、/rɪˈkɔːd/`。不按词性区分读音，因为三个来源都没有词性信息（推断）。
- **不采用**：
  - WikiPron 和 kaikki.org（wiktextract）：都来自维基词典，条款是 CC BY-SA；WikiPron 实测 21 万条读音都没有重音符号，英音文件里还混着方言变体。
  - ipa-dict 英音：派生自 GPL-3.0 的 ipacards。
  - ipa-dict 美音：派生自 CMUdict，又用了 `ɹ`、`ɫ` 等窄式符号。

## 选项与取舍

| 来源 | 口音 | 记音 | 覆盖率（S2 六级 / S3 考研） | 许可义务 | 文件大小 |
| --- | --- | --- | --- | --- | --- |
| ECDICT `phonetic`（基线） | 英式为主，少数美式 | 旧式国内词典记号 | 99.5% / 99.9% | 按 T05 附许可证和数据来源 | 随 ECDICT |
| **Britfone 3.0.1** | 英式（RP） | IPA，音素以空格分隔，重音标在元音前 | 83.8% / 88.8% | MIT：保留版权和许可声明 | 433 KB |
| **CMUdict** | 美式 | ARPAbet，重音写成数字 0/1/2 | 99.1% / 99.6% | BSD 式两条款：二进制分发时在文档里附版权声明和免责声明 | 3.6 MB |
| ipa-dict `en_US` | 美式 | IPA（窄式） | 99.1% / 99.6% | MIT，上游是 cmudict-ipa（MIT）和 CMUdict | 3.2 MB |
| ipa-dict `en_UK` | 英式 | IPA | 未下载 | 上游 ipacards 是 GPL-3.0，不适合随 MIT 项目分发 | 1.7 MB |
| WikiPron 英、美 broad | 英、美 | IPA，没有重音 | 英 94.6% / 95.6%；美 95.6% / 97.1% | CC BY-SA：改编数据按相同条款分发并署名 | 各 2.9 MB |
| kaikki.org（wiktextract） | 英、美 | IPA | 未实测（与 WikiPron 同一上游） | CC BY-SA 和 GFDL | 未查，英语全集远超 WikiPron（推断） |

推荐组合（英音 Britfone→ECDICT，美音 CMUdict）在 4 个词集上的覆盖率：

| 词集 | 英音 | 美音 | 两项都有 |
| --- | --- | --- | --- |
| S1 基础词（`zk`/`gk`，3,722 个） | 99.6% | 99.1% | 98.8% |
| S2 六级（`cet6`，5,406 个） | 99.8% | 99.1% | 98.9% |
| S3 考研（`ky`，4,801 个） | 100.0% | 99.6% | 99.5% |
| S4 高频（`frq` 排名前 20,000） | 96.4% | 98.0% | 94.6% |

**ARPAbet → IPA 映射表**（采用国内词典习惯：`r` 不写成 `ɹ`，`e` 不写成 `ɛ`，长音带 `ː`）：

| 元音 | IPA | 元音 | IPA | 辅音 | IPA |
| --- | --- | --- | --- | --- | --- |
| AA | ɑː | EY | eɪ | CH / JH | tʃ / dʒ |
| AE | æ | IH | ɪ | DH / TH | ð / θ |
| AH（重读）/ AH0 | ʌ / ə | IY（重读）/ IY0 | iː / i | SH / ZH | ʃ / ʒ |
| AO | ɔː | OW | oʊ | NG / HH | ŋ / h |
| AW / AY | aʊ / aɪ | OY | ɔɪ | Y / R / G | j / r / ɡ |
| EH | e | UH | ʊ | 其余（B D F K L M N P S T V W Z） | 同名小写 |
| ER（重读）/ ER0 | ɜːr / ər | UW（重读）/ UW0 | uː / u | | |

重音规则：重音数字 1、2 对应 `ˈ`、`ˌ`，标在这个音节的开头，而不是元音前。前一个元音和本元音之间的辅音，按最大合法首辅音丛（如 `pr`、`str`、`kw`）分到本音节，其余留在前一音节；单音节词不标重音。CMUdict 有一处特有写法：`ER0` 后面紧跟重读元音时（如 garage 的 `G ER0 AA1 ZH`），拆成 `ə` + `r` 作首辅音。

**ECDICT 旧记号转换规则**：
- 先统一符号：`ә`→`ə`，`:`→`ː`，`'`→`ˈ`，`,` 和不带空格的 `.`→`ˌ`，`g`→`ɡ`。
- 条目里已经有 `ɪ` 或 `ʊ` 的，说明已是现代写法，不再转换。
- 其余条目逐个替换：
  - 长元音和双元音：`ɒː`/`ɔː`→`ɔː`，`əː`→`ɜː`，`ai`→`aɪ`，`ei`→`eɪ`，`au`→`aʊ`，`əu`→`əʊ`，`ɔi`→`ɔɪ`，`iə`→`ɪə`，`uə`→`ʊə`；
  - 剩下的单个 `i`、`u`、`ɔ`→`ɪ`、`ʊ`、`ɒ`。
- 带“; ”“. ”或“(for …)”的多读音条目只取第一个读音。这类条目在 S2、S3 里只有 20、21 个。

**10 个检查词**（英音取 Britfone，没有就用转换后的 ECDICT；美音由 CMUdict 转换）：

| 词 | 英音 | 美音 | 核对 |
| --- | --- | --- | --- |
| water | /ˈwɔːtə/ | /ˈwɔːtər/ | 正确 |
| schedule | /ˈʃedʒuːl/、/ˈskedʒuːl/ | /ˈskedʒʊl/、/ˈskedʒul/ | 美音词典常写 /ˈskedʒuːl/，CMUdict 的弱读元音偏短（见“未核实”） |
| tomato | /təˈmɑːˌtəʊ/ | /təˈmeɪˌtoʊ/、/təˈmɑːˌtoʊ/ | 正确；词尾次重音多数词典不标，可去掉 |
| either | /ˈaɪðə/、/ˈiːðə/ | /ˈiːðər/、/ˈaɪðər/ | 正确 |
| data | /ˈdeɪtə/、/ˈdɑːtə/ | /ˈdeɪtə/、/ˈdætə/ | 正确 |
| route | /ruːt/ | /ruːt/、/raʊt/ | 正确 |
| garage | /ˈɡærɑːʒ/、/ˈɡærɪdʒ/ | /ɡəˈrɑːʒ/ | 正确 |
| privacy | /ˈpraɪvəsi/、/ˈprɪvəsi/ | /ˈpraɪvəsi/ | 正确 |
| vitamin | /ˈvɪtəmɪn/ | /ˈvaɪtəmən/ | 正确（ECDICT 给的是美式读法 /ˈvaɪtəmɪn/，Britfone 优先后得到英式读法） |
| advertisement | /ədˈvɜːtɪsmənt/、/ədˈvɜːtɪzmənt/ | /ædˈvɜːrtəzmənt/、/ˌædvərˈtaɪzmənt/ | 两种都是美式读法，显示顺序取决于排序规则 |

## 需求对照

| 需求 | 结论 |
| --- | --- |
| DIC-01 | 三份数据在构建时合并进本地只读 SQLite（建议字段 `phonetic_uk`、`phonetic_us`，最终在 architecture.md 定），不联网也能查；三份的许可都允许随项目分发 |
| UX-DIC-04 | 卡片第一行显示“原形 + 英 /…/ 美 /…/”。考试词两项都有的比例约 99%；只有一种时标明口音；每种口音最多 2 个读音 |
| C-01 | 数据不影响程序代码采用 MIT。三份数据都是宽松许可，没有“相同方式共享”的要求 |
| C-04 | Britfone 的 MIT 声明、CMUdict 的版权和免责声明、ECDICT 的许可证写进第三方许可说明 |

## 许可证与条款

| 来源 | 许可证 | 能否随项目分发 | 分发义务 | 出处 |
| --- | --- | --- | --- | --- |
| Britfone | MIT（2017，Jose Llarena） | 能 | 保留版权声明和许可全文 | 仓库 `LICENSE.txt` |
| CMUdict | BSD 式两条款（卡内基梅隆大学 1993–2015） | 能 | 二进制分发时在文档或随附材料里附版权声明、两项条件和免责声明；原文声明“文件内容视为源代码” | 仓库 `LICENSE` |
| ECDICT | 用户已确认可用 | 能 | 按 T05 附许可证和数据来源 | T05 |
| ipa-dict | 仓库是 MIT，第三方数据保留原许可；英音上游 ipacards 是 GPL-3.0 | 美音能；英音不采用 | 美音还需附 cmudict-ipa 和 CMUdict 的声明 | README 的 Credits、License 两节 |
| WikiPron、kaikki.org | 代码 Apache-2.0；数据按维基词典条款（CC BY-SA，部分 GFDL） | 能，但改编后的音标数据库须按相同条款分发并署名，不影响 MIT 的程序代码（推断） | 署名并按相同条款共享 | WikiPron README 的 License 节、Wiktionary:Copyrights |

推荐组合不含“相同方式共享”的数据，所以 G06 计划里的待决定第 1 项（是否接受相同方式共享）不需要回答。

## 待用户决定

1. **只有一种口音时的显示**：只显示有的那种并标“英”或“美”（推荐），还是这一行都不显示。
2. **美音的记音风格**：按上表的国内词典习惯（推荐，与英音写法统一），还是严格 IPA（`ɹ`、`ɝ`、`ɚ`）。

## 未核实

- kaikki.org 的英语导出没有下载，文件大小也没有查；它和 WikiPron 同源，许可结论相同，所以没有另做实测。
- ARPAbet 转换只核对了上面 10 个词和 record、read。CMUdict 的弱读元音（UW0、IH0）比词典写法短，如 schedule 的 /ˈskedʒʊl/；需要在构建脚本里抽查 200 个考试词后再定是否特殊处理。
- 多音词按相似度排序只是设计，没有实现和实测。
- ECDICT 旧记号的转换规则只在检查词上验证过，个别条目（如 privacy 末尾的 `sɪ`）会转成偏旧的写法。英音优先用 Britfone 能减少这类情况，ECDICT 补缺的条目需要抽查。
- 英式拼写转美式只用了 13 条估算规则；完整的拼写对照表（如 VarCon）的许可没有核实。
- Britfone 2017 年以后没有更新。

## 来源

- [Britfone 仓库与 README](https://github.com/JoseLlarena/Britfone)、[Britfone LICENSE.txt](https://github.com/JoseLlarena/Britfone/blob/master/LICENSE.txt)
- [CMUdict 仓库](https://github.com/cmusphinx/cmudict)、[CMUdict LICENSE](https://github.com/cmusphinx/cmudict/blob/master/LICENSE)
- [ipa-dict README（Credits、License 节）](https://github.com/open-dict-data/ipa-dict)、[cmudict-ipa](https://github.com/lingz/cmudict-ipa)、[ipacards](https://github.com/leoboiko/ipacards)
- [WikiPron README（License 节）](https://github.com/CUNY-CL/wikipron)、[Wiktionary:Copyrights](https://en.wiktionary.org/wiki/Wiktionary:Copyrights)、[kaikki.org](https://kaikki.org/)
- [ECDICT 仓库](https://github.com/skywind3000/ECDICT)；本机 `ecdict.csv`（T05 下载的固定版本）
- 本机统计：上述 5 份候选数据下载自各仓库 2026-11-27 的 master 分支；覆盖率、检查词和多音词统计在项目 `tmp/research/T13/stats.txt`、`extra.txt`（不入库）
