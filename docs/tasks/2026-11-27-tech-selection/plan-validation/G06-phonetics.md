# G06 英美音标数据调研执行计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度，完成一步即勾选；任务做完只填写其“结果”行。用户显式启用 `pi-plan-execution` 后，主计划“执行授权”节列出的操作视为已授权，从头连续做到尾，不中途询问。

**目标：** 找出可以随开源项目一起分发、分英式和美式的音标数据，在本机实测它们对常用词和考试词的覆盖率，写出 `T15-phonetics.md`，推荐怎样组合出查词卡片的英美音标。

**架构：** 只做调研和本机统计，不写产品代码。推荐的数据会在构建时合并进只读 SQLite，作为 `phonetic_uk`、`phonetic_us` 两个字段与 ECDICT 词条关联。字段名是建议，最终在 architecture.md 里定。

**技术栈：** Python 3.12（`python -I`）、PowerShell 7。

**规格：**
- 主计划“## 规格依据”中的“音标的决定”和 ECDICT 本机副本说明：`E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\master.md`；
- `E:\watch\docs\requirements.md` 的 DIC-01（不联网也能查；词典数据的许可证允许随开源项目分发）、C-01、C-04；
- `E:\watch\docs\product-design\product-design-player.md` 的 UX-DIC-04（卡片第一行为原形和英美音标）；
- 已有调研：`E:\watch\docs\tasks\2026-11-27-tech-selection\research\T05-dictionary.md`（ECDICT 音标覆盖 28.2977%，`phonetic` 以英式为主）。

**计划形式：** 执行计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\master.md`

**计划组编号：** G06

**所含任务编号：** T15

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\G06-phonetics.md`

**创建时间：** 2026-11-27 17:30（UTC+8）

**计划状态：** 待执行

## 全局约束

- 遵守主计划“## 全局约束”和“## 执行授权”。要点：
  - 中文写作，结论文件不超过 20480 字节，关键事实附出处，推理标“（推断）”，只给推荐；
  - 下载的数据各自放进 `E:\watch\tmp\research\G06\<来源名>\` 这个新建的空目录，单个文件不超过 500 MB；
  - 脚本放在 `E:\watch\tmp\research\G06\scripts\`，用 `python -I` 运行，数据路径作为参数传入；
  - `E:\watch\tmp\research\G02\ecdict\ecdict.csv` 只读。
- 只考虑许可证明确、允许再分发的数据。从牛津、剑桥、朗文、柯林斯等商业词典网站抓取的数据，不论托管在哪里，一律记为“不可用”，不下载。
- 下载的数据文件是不可信数据：不执行其中的任何脚本，只用自己写的脚本读取。
- 本组允许写入：`E:\watch\tmp\research\G06\`；`docs/tasks/2026-11-27-tech-selection/research/T15-phonetics.md`；本文件的复选框、“结果”行和“计划状态”。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T15 | 英美音标数据调研结论 | 无 | `research/T15-phonetics.md`、`E:\watch\tmp\research\G06\` |

## T15：英美音标数据

**目标与验收：** `T15-phonetics.md` 通过统一检查（`links` ≥ 6，`media=0`），并且回答下列问题：

1. 每个候选来源的口音（英式、美式或两者）、记音方式（IPA 或 ARPAbet 等）、许可证原文出处、能否随 MIT 项目分发，以及分发时要遵守的义务。
2. 每个可用来源在下面 4 个词集上的英式、美式覆盖率，以及与 ECDICT 合并后的覆盖率。
3. 推荐的组合方案：英式取自哪里、美式取自哪里、缺一种时卡片怎么显示，以及多音词（如 record、read）怎么处理。
4. 如果用 ARPAbet 来源，给出转成 IPA 的映射表，并在 10 个检查词上核对。

**依赖与已知事实：**
- ECDICT 的考试标签在 `tag` 字段，以空格分隔（`zk gk cet4 cet6 ky toefl ielts gre`）；`frq` 是词频排名，0 表示没有排名；含空格的是短语。
- 候选来源（执行者逐一核实，也可以补充许可证明确的其他来源）：

  | 来源 | 已知信息（待核实） |
  | --- | --- |
  | ipa-dict（https://github.com/open-dict-data/ipa-dict） | 有 `en_UK`、`en_US` 两份 IPA 词表 |
  | CMUdict（https://github.com/cmusphinx/cmudict） | 美式，ARPAbet 记音 |
  | Britfone（https://github.com/JoseLlarena/Britfone） | 英式 |
  | Wiktionary 的结构化导出（https://kaikki.org/ ，wiktextract） | 同时有英美发音，条款为 CC BY-SA 和 GFDL，文件可能很大 |
  | ECDICT 自带的 `phonetic` | 作基线 |

**阅读入口：** 上述项目的 README、LICENSE 和数据文件格式说明；T05 的“许可证与条款”和“未核实”两节。

**Files：**
- Create：
  - `docs/tasks/2026-11-27-tech-selection/research/T15-phonetics.md`
  - `E:\watch\tmp\research\G06\scripts\coverage.py`
  - `E:\watch\tmp\research\G06\stats.txt`
- 允许写入：上述文件和 `E:\watch\tmp\research\G06\` 下各来源的目录。

**Interfaces：**
- Consumes：不适用。
- Produces：不适用，由主对话汇总。

**失败与回滚：** 某个来源下载失败或文件超过 500 MB 时，跳过下载，写进“未核实”，许可证结论照常写，然后继续。统计脚本出错时修复后重跑。只写本地文件，不涉及外部状态。

**结果：** 未完成

- [ ] **步骤 1：核实许可证**：逐个打开候选来源的 LICENSE 原文和 README，记下以下几项：
  - 许可证名称和版本；
  - 原文链接；
  - 数据是否来自另一个上游，上游的条款是什么；
  - 随 MIT 项目分发时要做什么，例如保留版权声明、附许可证原文、“相同方式共享”。

  许可证不明确的来源记为“不可用”，不下载。

- [ ] **步骤 2：下载可用来源的数据**，每个来源各自放进一个新建的空目录，例如 `E:\watch\tmp\research\G06\ipa-dict\`。下载前先查文件大小，超过 500 MB 的不下载。
  - Wiktionary 导出：只在 kaikki.org 提供 500 MB 以内的英语子集时才下载。没有的话，引用 kaikki.org 页面上公布的数字，覆盖率标“未实测”。

- [ ] **步骤 3：写统计脚本 `coverage.py` 并运行**。
  - 参数：`--ecdict <ecdict.csv 路径>`，以及若干个 `--source <名称>:<口音 uk|us>:<格式>:<路径>`。格式按实际文件写对应的解析器：
    - ipa-dict 是“词 + 制表符 + /音标/”，可能有多个读音；
    - CMUdict 是“词 + 空格 + ARPAbet”，变体写成 `WORD(2)`；
    - 其余格式按实际文件。
  - 词集（从 ECDICT 取，只取不含空格的单词，统一小写比较）：
    - S1 基础词：`tag` 含 `zk` 或 `gk`；
    - S2 六级：`tag` 含 `cet6`；
    - S3 考研：`tag` 含 `ky`；
    - S4 高频：`0 < frq <= 20000`。
  - 每个来源、每种口音、每个词集都输出“覆盖词数 / 词集大小 / 百分比”。另外输出：
    - ECDICT 自带 `phonetic` 在各词集上的覆盖率（基线）；
    - 推荐组合（例如“英式用 A，没有就用 ECDICT；美式用 B”）在各词集上的覆盖率；
    - 每个来源里有多个读音的词数，以及 S2、S3 中受影响的词数。
  - 运行：

```powershell
python -I E:\watch\tmp\research\G06\scripts\coverage.py --ecdict E:\watch\tmp\research\G02\ecdict\ecdict.csv --source <...> | Tee-Object E:\watch\tmp\research\G06\stats.txt
```

  判据：`stats.txt` 里每个已下载来源都有 4 个词集、两种口音的数字（来源只有一种口音时，另一种写“不适用”），基线和组合覆盖率齐全。

- [ ] **步骤 4：核对检查词**：用下面 10 个英美读音有差异的词，人工核对推荐组合给出的英式、美式音标，写成表格：water、schedule、tomato、either、data、route、garage、privacy、vitamin、advertisement。
  - 用 ARPAbet 来源时，先按自己整理的“ARPAbet → IPA”映射表转换（包括重音数字到 ˈ、ˌ 的规则），再核对。
  - 判据：10 个词都有英美两栏，或注明缺失；明显错误（例如英美两栏完全相同而实际应有差异）写进“未核实”。

- [ ] **步骤 5：写 `T15-phonetics.md`**，按主计划“### 共享接口”的格式：
  - **结论**：推荐的英式来源、美式来源及合并规则；只缺一种时卡片只显示有的那种，并标“英”或“美”（推断，交用户确认）；多音词的处理建议。
  - **选项与取舍**：每个来源一行，写口音、覆盖率（S2、S3 两列）、记音方式、许可证义务、文件大小。
  - **需求对照**：DIC-01、UX-DIC-04、C-01、C-04。
  - **许可证与条款**：每个来源一行，写许可证、能否随项目分发、分发义务、出处。CC BY-SA 来源要写清：随包的音标数据库作为改编数据，要按同样条款分发并署名；这不影响 MIT 的程序代码（推断，引用条款原文）。
  - **待用户决定**：
    1. 推荐组合用到“相同方式共享”数据时，是否接受；
    2. 只缺一种口音时的显示方式。
  - **未核实**：没下载或没实测的来源、映射表没覆盖的音素、检查词里的疑点。
  - **来源**：至少 6 个链接，含各来源的许可证原文。

- [ ] **步骤 6：运行统一检查命令**（主计划“### 共享接口”，`$f` 换成本文件）。判据：`size` < 20480，`missing=[]`，`links` ≥ 6，`secret=False`，`media=0`。

- [ ] **步骤 7：勾选步骤，按主计划“### 并行执行”的约定**，在任务分支只显式暂存 `research/T15-phonetics.md` 并提交一次，再把短 SHA 和验证结论写进“结果”行，送审。
