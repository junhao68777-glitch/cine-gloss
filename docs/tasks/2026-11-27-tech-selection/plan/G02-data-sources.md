# G02 数据来源调研执行计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度，完成一步即勾选；每个任务做完只填写其“结果”行。用户显式启用 `pi-plan-execution` 后，主计划“执行授权”节的操作视为已授权，从 T05 连续做到 T07，不中途询问。

**目标：** 写出 T05～T07 三份调研结论文件：词典与词表、TMDB 与文件名识别、搜索 API。

**架构：** 只做调研，不写产品代码。核心逻辑写成 .NET 库，数据随安装包分发，因此许可证必须允许随开源项目分发（C-04）。

**技术栈：** .NET 10；临时统计脚本可用 Python（`python -I`）或 PowerShell 7。

**规格：** `E:\watch\docs\requirements.md`（需求 ID 见各任务）；主计划“## 规格依据”：`E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`。

**计划形式：** 执行计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`

**计划组编号：** G02

**所含任务编号：** T05、T06、T07

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G02-data-sources.md`

**创建时间：** 2026-11-27 12:50（UTC+8）

**计划状态：** 待审核（r1）

## 全局约束

- 公共约束：遵守主计划的“## 全局约束”和“## 执行授权”。要点如下：
  - 中文写作，每份文件不超过 20480 字节；关键事实附出处，推理标“（推断）”；只给推荐，不替用户决定。
  - 不调用需要 Key 的接口；不向外部服务发送个人信息。
  - 规格文件按原项目绝对路径读取。
- 结论文件格式和统一检查命令：见主计划“### 共享接口”。必须依次包含这些标题：`# T0x …`、`用途：`、`更新：`、`## 结论`、`## 选项与取舍`、`## 需求对照`、`## 许可证与条款`、`## 待用户决定`、`## 未核实`、`## 来源`。
- 本组允许写入：`docs/tasks/2026-11-27-tech-selection/research/T05-dictionary.md`、`T06-tmdb-library.md`、`T07-search-api.md`；`E:\watch\tmp\research\G02\`（下载的数据和一次性脚本放这里，不入库）；本文件的复选框、“结果”行和“计划状态”。
- 仓库里不得放入词典数据或影视字幕原文（C-02）；结论文件里只引用统计数字和极少量词条示例。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T05 | 词典、基础词表、考试词表结论 | 无 | `research/T05-dictionary.md`、`E:\watch\tmp\research\G02\ecdict\` |
| T06 | TMDB 条款与文件名识别结论 | 无 | `research/T06-tmdb-library.md` |
| T07 | 搜索 API 与 DeepSeek 联网能力结论 | 无 | `research/T07-search-api.md` |

## T05：词典、基础词表、考试词表

**目标与验收：** 确认 ECDICT 能否同时满足以下需求：释义和音标（DIC-01）、词形还原（DIC-02）、考研和六级标记（DIC-03）、短语（DIC-04），以及“基础词”的划定（TRN-17：初高中常用词，不生成本句释义）。所有结论都要有实测数字支撑。文件通过统一检查，`links` ≥ 4。

**依赖与已知事实：** ECDICT 仓库是 https://github.com/skywind3000/ECDICT 。根据其文档，`tag` 字段含 `zk`（中考）、`gk`（高考）、`cet4`、`cet6`、`ky`（考研）等标签；`exchange` 字段用 `类型:词` 记录词形变化，以 `/` 分隔；许可证可能是 MIT。这些都需要核实。

**阅读入口：** `E:\watch\docs\requirements.md` 的 DIC-01～DIC-07、TRN-17、C-04、NFR-03；ECDICT 的 README 和 LICENSE 文件。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T05-dictionary.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G02\`

**Interfaces：** 不适用。

**失败与回滚：**
- 如果数据文件下载失败：先改用 `gh api` 获取 release 资产，或用 `git clone --depth 1` 克隆到 `E:\watch\tmp\research\G02\ecdict\`。
- 如果仍然失败：把实测项写进“未核实”，继续 T06。

**结果：** 成果 `b981c05`（`b981c05adc31b3bea76ca3c9399357dc7a175962`）。
- 验证通过。运行 `python -I` 完成 770,611 条词条统计和 SQLite 10,000 次主键查询，日志 `E:\watch\tmp\research\G02\stats.txt`。PowerShell 7 统一检查 `size=12869 missing=[] links=32 secret=False`，日志 `E:\watch\tmp\research\G02\T05-check.txt`。
- 未验证／偏差：固定提交的源码归档下载成功。未确认上游数据随包授权，未测正式客户端端到端查词耗时。

- [x] **步骤 1：读需求条目，然后读 ECDICT 的 README 和 LICENSE 原文**，记下许可证名称、原文链接，以及 README 里对数据上游来源的说明。
- [x] **步骤 2：下载数据**：把 ECDICT 的完整词典 CSV（仓库内的 `ecdict.csv`，或 release 中的压缩包，以 README 说明为准）和词形文件（如 `lemma.en.txt`，若存在）下载到 `E:\watch\tmp\research\G02\ecdict\`，记下文件名和大小。
- [x] **步骤 3：写一次性统计脚本并运行**：脚本放在 `E:\watch\tmp\research\G02\stats.py`，用 `python -I` 运行，输出保存到 `E:\watch\tmp\research\G02\stats.txt`。统计以下内容：
  - 总词条数；有音标的比例；有中文释义的比例；
  - 各 tag（`zk`、`gk`、`cet4`、`cet6`、`ky`）的词数，以及 `zk ∪ gk` 的词数（基础词候选）；
  - `running`、`went`、`cities`、`looked`、`better` 能否通过 `exchange` 或词形文件还原到原形，逐个写出结果；
  - 短语 `look up`、`give in`、`come up with`、`by the way` 是否有词条；含空格的词条总数；
  - 把 CSV 导入 SQLite 后的数据库大小，以及按主键查询 1 万次的平均耗时（对照 NFR-03 的 100ms）。
- [x] **步骤 4：调研替代与补充来源**（只在 ECDICT 某项不满足时才需要做）：例如开源的考研、六级词表和词形还原库。写清每一项的许可证。
- [x] **步骤 5：按共享接口格式写 `T05-dictionary.md`**。
  - “结论”写清楚：推荐的数据源、基础词的划定规则（例如“`zk` 或 `gk` 标签，另加前 N 个高频词”，N 的取值作为“待用户决定”项）、随包分发的形式（构建时把 CSV 转成 SQLite）。
  - “需求对照”覆盖 DIC-01～DIC-04、DIC-07、TRN-17、NFR-03。
  - 统计数字注明来自 `E:\watch\tmp\research\G02\stats.txt`。
- [x] **步骤 6：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 4，`secret=False`。
- [x] **步骤 7：勾选步骤，继续 T06。**

## T06：TMDB 条款与媒体库文件名识别

**目标与验收：** 弄清 TMDB API 的使用条款和署名要求，以及用户自带 Key 的开源客户端是否合规（LIB-02）。推荐从文件名和文件夹识别电影、剧集、季、集的做法（LIB-01、LIB-03）。文件通过统一检查，`links` ≥ 5。

**依赖与已知事实：** Key 由用户自己申请，软件不内置（requirements 第 3 节的“不做”）；没有 Key 时用文件名当片名、视频截帧当海报。

**阅读入口：** `E:\watch\docs\requirements.md` 的 LIB-01～LIB-04、TRN-18；TMDB 的 API 使用条款、署名（attribution）说明和开发者文档。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T06-tmdb-library.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G02\`

**Interfaces：** 不适用。

**失败与回滚：** 只写本地文档；检查不通过就修改后重跑检查。

**结果：** 成果 `d017520`（`d017520e513c6f78274a367f6de0c32fc75d63a6`）。
- 验证通过。按共享接口整理表格，并核对 TMDB 官方评分字段 `vote_average`、`vote_count`。PowerShell 7 统一检查 `size=15914 missing=[] links=25 secret=False`，日志 `E:\watch\tmp\research\G02\T06-r1-check.txt`。
- 未验证／偏差：字段仅核对公开接口定义。未获 TMDB 对用户自带 Key 及 AI 关联用途的书面确认，未做带 Key 调用和媒体库实现验证。

- [x] **步骤 1：读需求条目。**
- [x] **步骤 2：调研 TMDB**
  - Q1：条款中对非商业开源应用的要求；用户自带 Key 是否允许；必须显示的署名文字和 logo 规则（写进“关于”页面）；能否在本地缓存海报和资料，可以缓存多久。
  - Q2：v3 API Key 和 v4 Read Access Token 的区别，推荐用户填哪一种；限速规则。
  - Q3：拿简体中文片名、简介、角色名需要的参数（如 `language=zh-CN`），以及用来对照剧集的接口：搜索、剧集详情、演职员。
- [x] **步骤 3：调研文件名识别**
  - Q4：可参考的实现及许可证。例如 Jellyfin 的命名解析（Emby.Naming）、Kodi 的识别规则、guessit、parse-torrent-title 等，自行核实。只能参考规则，不复制 GPL 代码；写清哪些可以参考、哪些不能。
  - Q5：V1 必须识别的命名形式清单，例如 `S01E02`、`1x02`、季文件夹 `Season 1`、带年份的电影名 `Name (2020)`、多余的标记（`1080p`、`WEB-DL` 等）。另列出建议 V1 不处理的形式，作为“待用户决定”项。
  - Q6：启动时发现新增文件的做法（全量扫描与比对修改时间，还是文件系统监听），并写出取舍。
- [x] **步骤 4：按共享接口格式写 `T06-tmdb-library.md`**。“需求对照”覆盖 LIB-01～LIB-04。
- [x] **步骤 5：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 5，`secret=False`。
- [x] **步骤 6：勾选步骤，继续 T07。**

## T07：搜索 API 与 DeepSeek 联网能力

**目标与验收：** 推荐 V1 支持的 1～2 家搜索 API（TRN-18：用于补充剧集背景和官方中文译名，可选配置）。另外核实 DeepSeek API 本身能否联网搜索，以澄清用户写的“先只支持 DeepSeek”。文件通过统一检查，`links` ≥ 6。

**依赖与已知事实：** 用户在思维导图“搜索 API 支持哪几家”下写了“先只支持 DeepSeek”。可能有两种意思：(a) 用 DeepSeek 自带的联网搜索；(b) V1 的 AI 服务先只对接 DeepSeek。TRN-01 要求兼容 OpenAI 格式的接口。用户在中国大陆。

**阅读入口：** `E:\watch\docs\requirements.md` 的 TRN-01、TRN-02、TRN-18；DeepSeek 官方 API 文档 https://api-docs.deepseek.com/ 。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T07-search-api.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G02\`

**Interfaces：** 不适用。

**失败与回滚：** 某个地址测不通时，记录状态码或超时，继续下一个。

**结果：** 成果 `d017520`（`d017520e513c6f78274a367f6de0c32fc75d63a6`）。
- 验证通过。按共享接口整理表格并明确 TRN-18 的有时限翻译前置流程。PowerShell 7 统一检查 `size=19452 missing=[] links=49 secret=False`，日志 `E:\watch\tmp\research\G02\T07-r1-check.txt`。匿名 HTTPS 实测沿用 `E:\watch\tmp\research\G02\reach.txt`。
- 未验证／偏差：未做带凭据的业务调用和中文影视样本对比，未获供应商对运行时自带 Key 与结果使用条件的书面确认。

- [x] **步骤 1：读需求条目和 DeepSeek API 文档。**
- [x] **步骤 2：核实 DeepSeek**
  - Q1：截至调研日，DeepSeek 开放平台的 API 是否提供联网搜索（参数、工具调用或单独的接口），收费方式如何；官网聊天里的联网功能是否对 API 开放。
- [x] **步骤 3：调研候选搜索 API**，至少覆盖 Tavily、Brave Search API、Exa、SerpAPI、博查（Bocha），另加你发现的其他主流服务；Bing Web Search API 是否已停用也要核实。逐家记录：
  - REST 接口形式；
  - 免费额度和价格；
  - 中文搜索质量的公开评价（推断时标注）；
  - 是否允许用户在开源客户端里用自己的 Key；
  - 条款链接。
- [x] **步骤 4：在本机做可达性测试**：对每家的 API 域名根地址，以及 `https://api.deepseek.com`，运行 `curl -sS -o NUL -w "%{http_code} %{time_total}" --max-time 15 <URL>`，输出保存到 `E:\watch\tmp\research\G02\reach.txt`。结论里注明“只代表本机此刻的网络环境”。
- [x] **步骤 5：按共享接口格式写 `T07-search-api.md`**。
  - “结论”给出推荐的 1～2 家，以及调用方式的接口草案：`ISearchProvider.SearchAsync(string query, int maxResults, CancellationToken ct)`，返回 `IReadOnlyList<SearchHit(Title, Url, Snippet)>`。
  - “待用户决定”第 1 项写成：“‘先只支持 DeepSeek’是指 (a) 还是 (b)？”附上 Q1 的结论。
  - “需求对照”覆盖 TRN-01、TRN-02、TRN-18。
- [x] **步骤 6：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 6，`secret=False`。
- [x] **步骤 7：勾选步骤。整组完成后，按主计划“### 并行执行”的约定一次提交 3 份文件（只显式暂存这 3 个路径），再把短 SHA 和验证结论写进 T05～T07 的“结果”行，送审。**
