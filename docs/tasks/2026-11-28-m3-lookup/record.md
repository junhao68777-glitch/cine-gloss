# M3 查词记录

用途：记录 M3 查词实施过程中的关键决定、实测数据与偏差。
更新：2026-11-28。

## 规划时的决定

详情见[计划的规格依据](plan/plan.md#规格依据)，要点如下：

- **卡片主体与原词本身**：变形词卡片主体为原形词条；原词释义中不含“<原形>的”且不以 `[` 开头的条目另列“<原词> 本身”。
- **基础词与考试标记**：基础词（带 `zk` 或 `gk`）不画下划线、卡片不显示考试标签，底部注记“基础词：不生成本句释义”；非基础词无 `cet4`/`cet6`/`ky` 时标“超纲词”。
- **未收录词与短语**：词典未收录词不发请求，显示占位且不自动暂停，留给 M4 随整句翻译生成；短语由运行时同一套 `StoreLexicon` 规则生成整段键。
- **词典生成与分发**：`dict.db` 由 `scripts/Build-Dict.ps1` 生成、CI 按输入哈希缓存、App 构建时存在即复制、发布脚本必带；缺词典时降级提示。
- **交互与拆分**：卡片打开时抑制控制栏淡出，区分查词暂停与手动暂停；按 `m3/lexicon` → `m3/dict-builder` → `m3/lookup-card` → `m3/exam-marks` → T05 收尾五阶段推进。

## T02 词典生成与实测

- **全量词典**：`dict.words=392,516`、`lemmas=130`、`phrases=328,649`，文件大小 `52,629,504` 字节（约 50.2 MB），本机首次生成耗时 11.85 秒，二次运行命中 `dict: cached`。
- **音标覆盖率**：
  - `basic`（n=3,725）：英 99.6%、美 99.2%、两项都有 98.9%；
  - `cet6`（n=5,407）：英 99.8%、美 99.3%、两项都有 99.1%（阈值 ≥ 99.0% / 99.0% / 98.5%）；
  - `ky`（n=4,801）：英 100.0%、美 99.8%、两项都有 99.7%（阈值 ≥ 99.0% / 99.0% / 99.0%）。
- **200 词音标抽查**：
  - 发现 1 项系统性问题（影响 12 个词：`electronics`、`impact`、`impatient`、`importance`、`impoverish`、`initiative`、`innate`、`insert`、`install`、`instruction`、`intend`、`invasion`）：CMUdict 给词首非重读 `in-/im-/e-` 前缀标 `IH2` 且紧跟另一重读音节，导致出现 `ˌɪnˈtend`、`ˌɪˌlekˈtrɑːnɪks`。已在 `ArpabetToIpa` 新增规则（词首元音为 `IH2` 且下一元音重读时降为无重音 `ɪ`）并补充测试，重编词典后全部消除。
  - 剩余个别问题（每类 ≤ 2 例，保留）：CMUdict 个别词含双主重音（`forthcoming`、`navigation`）、ECDICT 补缺词条偶见 `ɒi`→`ɒɪ`（`standpoint`）、Britfone `enthusiastic` 次重音落于 `j` 前；弱读元音 `ə`/`ɪ` 差异属美音常规记法。
- **完整词典验收与耗时**：DIC-02（running/went/cities）与 DIC-04（look up/give in）全部通过；2,000 次 `Lookup` 平均 `0.1369 ms`（< 1 ms），20 句 × 50 轮 `Analyze` 平均 `1.6644 ms`（< 10 ms）。
- **真实片源统计（S05E09，仅数字与词典短语）**：条目 415、单元 2,944、查到 2,898（98.44%）、未收录 46、短语匹配 301。命中最多的 30 个短语（其中约 13 个为常见功能词组合如 `want to`、`a good`、`i know`、`that is`、`the world`、`to be`、`for me`、`he is`、`to kill`、`all the`、`and how`、`and that`、`be in`，留待 T05 U03 决定是否加停用短语表）：
  `want to (8)`、`of course (5)`、`try to (5)`、`a good (4)`、`going to (4)`、`i know (4)`、`my lord (4)`、`out of (4)`、`return to (4)`、`talk about (4)`、`that is (4)`、`the world (4)`、`to be (4)`、`for me (3)`、`get out of (3)`、`he is (3)`、`let me see (3)`、`no one (3)`、`thank you (3)`、`to kill (3)`、`a few (2)`、`agree to (2)`、`all right (2)`、`all the (2)`、`and how (2)`、`and that (2)`、`as well (2)`、`at all (2)`、`back to (2)`、`be in (2)`。
