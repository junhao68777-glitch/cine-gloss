# G03 翻译流程调研执行计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度，完成一步即勾选；每个任务做完只填写其“结果”行。用户显式启用 `pi-plan-execution` 后，主计划“执行授权”节的操作视为已授权，从 T08 连续做到 T09，不中途询问。

**目标：** 写出 T08、T09 两份调研结论文件：旧项目翻译逻辑提炼；分批、截断检测、模型调用库和是否需要编排器。

**架构：** 只做调研，不写产品代码。翻译流程属于核心逻辑，写成不依赖界面的 .NET 库（NFR-01）。测试不调用真实 API（NFR-04）。

**技术栈：** .NET 10、C#。

**规格：** `E:\watch\docs\requirements.md` 4.3 节（TRN-01～TRN-19）和 NFR-04；`E:\watch\docs\product-design\product-design-player.md` 中“翻译过程”面板的小节（按标题查找）；主计划“## 规格依据”：`E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`。

**计划形式：** 执行计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`

**计划组编号：** G03

**所含任务编号：** T08、T09

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G03-translation.md`

**创建时间：** 2026-11-27 12:50（UTC+8）

**计划状态：** 已完成

## 全局约束

- 公共约束：遵守主计划的“## 全局约束”和“## 执行授权”。要点如下：
  - 中文写作，每份文件不超过 20480 字节；关键事实附出处，推理标“（推断）”；只给推荐，不替用户决定。
  - 不调用需要 Key 的接口。
  - 规格文件按原项目绝对路径读取。
- **旧项目 `E:\电影翻译` 的读取边界：**
  - 只读以下路径：`README.md`、`IMPLEMENTATION_PLAN.md`、`REMEDIATION_PLAN.md`、`VALIDATION.md`、`config.example.json`、`src/`、`shared/`、`tests/`、`research/adapter-evidence.md`。
  - 禁止打开 `private/`、`data/`、`node_modules/`、`dist/`。
  - 结论里用自己的话描述规则，可以引用文件路径和函数名，但不粘贴代码（C-05）。
  - 遇到形似密钥的字符串，一律不抄写。
- 结论文件格式和统一检查命令：见主计划“### 共享接口”。必须依次包含这些标题：`# T0x …`、`用途：`、`更新：`、`## 结论`、`## 选项与取舍`、`## 需求对照`、`## 许可证与条款`、`## 待用户决定`、`## 未核实`、`## 来源`。
- 本组允许写入：`docs/tasks/2026-11-27-tech-selection/research/T08-legacy-logic.md`、`T09-batching-llm-client.md`；`E:\watch\tmp\research\G03\`；本文件的复选框、“结果”行和“计划状态”。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T08 | 旧项目翻译逻辑提炼 | 无 | `research/T08-legacy-logic.md` |
| T09 | 分批、截断检测、模型调用库与编排器结论 | T08（同组，按顺序完成，引用 T08 文件里的规则） | `research/T09-batching-llm-client.md` |

## T08：旧项目翻译逻辑提炼

**目标与验收：** 把旧项目中经过使用检验的规则，整理成新项目可直接采用的行为规则清单：分批、上下文、输出格式、校验、换行修复、缓存、重试。每条注明来源文件，并标明是否适用于新需求。文件通过统一检查，`links` ≥ 0。本任务的出处主要是本机路径，不强制要求网页链接，但要满足 `missing=[]` 和 `secret=False`。

**依赖与已知事实：** 旧项目是 Node.js 写的本地桥，原先用 Language Reactor + 油猴脚本 + DeepSeek。README 显示默认模型为 `deepseek-v4.1-flash`。主要源码：
- `src/translation.mjs`、`src/format.mjs`、`src/deepseek.mjs`、`src/storage.mjs`、`src/jobs.mjs`、`src/budget.mjs`；
- `shared/contracts.mjs`；
- 测试在 `tests/`。

**阅读入口：** 上述旧项目文件，以及 `E:\watch\docs\requirements.md` 的 TRN-04～TRN-09、TRN-17。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T08-legacy-logic.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G03\`

**Interfaces：**
- Produces：`T08-legacy-logic.md` 中“## 结论”下的编号规则 `L01`、`L02`……，供 T09 引用。

**失败与回滚：** 只写本地文档；检查不通过就修改后重跑检查。

**结果：** round 1 已完成，送审成果提交 `818284c7361923fff0a3294a586476dd2417bee5`。

- 验证：T08 统一 PowerShell 7 检查通过，`size=14753 missing=[] links=0 secret=False`。
- 未验证／偏差：旧项目测试仅查阅断言，未运行测试或调用真实模型。

- [x] **步骤 1：读旧项目文档**：`README.md`、`IMPLEMENTATION_PLAN.md`、`REMEDIATION_PLAN.md`、`VALIDATION.md`，记下设计意图和后来修复过的问题。
- [x] **步骤 2：读源码和测试**，按主题提炼：
  - 每批条数和上下文条数的取值；
  - 请求的提示词结构（概括，不抄原文）；
  - 输出格式和解析方式；
  - 校验规则：ID 对应、条数、样式标签、换行；
  - 换行修复的具体规则；
  - 缓存键的组成和存储格式；
  - 重试、拆分和失败处理；
  - 并发和限速；
  - 预算或 token 统计。
  
  测试里的断言是规则的可靠证据，优先引用。
- [x] **步骤 3：按共享接口格式写 `T08-legacy-logic.md`**。
  - “结论”列出编号规则 `Lnn：<规则>（来源：<旧项目相对路径>:<函数名>；适用性：直接采用／需调整／不适用＋原因）`。
  - 旧项目没有、但新需求需要的能力单独列出：本句释义（TRN-17）、对照表（TRN-18）、整轨预翻译（TRN-04）、后台排队（TRN-19）。
  - “需求对照”覆盖 TRN-04～TRN-09。
  - “许可证与条款”写一行：“旧项目为用户自有代码，按 C-05 只参考逻辑”。
- [x] **步骤 4：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`secret=False`。
- [x] **步骤 5：勾选步骤，继续 T09。**

## T09：分批、截断检测、模型调用库与编排器

**目标与验收：** 给出以下几项推荐：
- 每批条数的初始值和计算依据；
- 截断检测与拆分重试规则（TRN-04、TRN-05）；
- 输出格式草案，需同时容纳译文和本句释义（TRN-06、TRN-17）；
- C# 的模型调用库；
- 是否需要编排框架（用户的问题：“AI 翻译是否需要编排器，选哪个”）。

文件通过统一检查，`links` ≥ 6。

**依赖与已知事实：**
- T08 的规则 `Lnn`。
- TRN-01：兼容 OpenAI 格式，接口地址、Key、模型名都由用户配置。
- TRN-09：要显示每批的状态、已收到的内容、token 用量和耗时。
- TRN-14：停止翻译时取消进行中的请求。
- UX-TRN-12：失败自动重试最多 3 次。

**阅读入口：**
- `E:\watch\docs\requirements.md` 的 TRN-01～TRN-19、NFR-04；
- `E:\watch\docs\tasks\2026-11-27-tech-selection\research\T08-legacy-logic.md`。若原目录里还没有，读本组 worktree 里同路径的文件；
- DeepSeek API 文档 https://api-docs.deepseek.com/ ：模型列表、上下文长度、最大输出 tokens、`finish_reason`、JSON 输出、流式 usage、上下文硬盘缓存。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T09-batching-llm-client.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G03\`

**Interfaces：**
- Consumes：T08 的规则 `Lnn`。
- Produces：不适用（由主对话汇总）。

**失败与回滚：** 同 T08。

**结果：** round 1 已完成，送审成果提交 `818284c7361923fff0a3294a586476dd2417bee5`。

- 验证：T09 统一 PowerShell 7 检查通过，`size=16717 missing=[] links=16 secret=False`。沿用既有合成样本和无凭据可达性记录 `401 0.248317`。
- 未验证／偏差：未调用真实模型。兼容网关能力、实际 tokenizer、思考模式预算、SDK 禁用重试效果及发布体积待核实。

- [x] **步骤 1：读需求和 T08 结论。**
- [x] **步骤 2：调研模型接口约束**
  - Q1：DeepSeek 当前模型的上下文长度、最大输出 tokens、`finish_reason` 取值（尤其是 `length`）、JSON 输出模式、流式返回里 usage 怎么拿、前缀缓存的计费规则。前缀缓存对每批重复发送的对照表和剧集背景有利，要写清楚。
  - Q2：其他 OpenAI 兼容服务在上面几点上常见的差异，例如不支持 JSON 模式、不返回 usage。
- [x] **步骤 3：估算每批条数**
  - 在 `E:\watch\tmp\research\G03\` 写一个合成样本，不使用真实字幕：80 条长度类似对白的英文短句。
  - 粗估输入和输出的 token 数：英文按约 4 字符 = 1 token，中文按约 1 字 = 1 token，并注明这是近似值；本句释义按每句平均 3 个非基础词计算。
  - 推导每批条数初始值和最大输出 tokens 的关系，给出公式和推荐值。
- [x] **步骤 4：设计截断检测与拆分规则**：判定条件，例如 `finish_reason == "length"`、JSON 不完整、ID 缺失；拆分方式，例如对半拆、最小 1 条；拆分与 3 次重试怎样计数；最小批仍然失败时的处理。写清每条规则对应的需求 ID。
- [x] **步骤 5：输出格式草案**：写一个 JSON 示例，包含条目 ID、译文、本句释义数组（词或短语、在本句中的意思），并说明怎样保证样式标签和换行可以校验（TRN-06）。
- [x] **步骤 6：比较调用库和编排器**，至少比较以下几种：
  - 官方 `OpenAI` .NET SDK（自定义 endpoint）；
  - `Microsoft.Extensions.AI`；
  - Semantic Kernel；
  - 直接用 `HttpClient`。
  
  逐项写清楚：许可证、对任意 OpenAI 兼容地址的支持、流式输出、取消、测试替身（例如替换 `HttpMessageHandler`，满足 NFR-04）、依赖体积。再判断编排框架（Semantic Kernel、LangChain 类）对“分批、排队、重试、取消”是否必要，并给出推荐。
- [x] **步骤 7：可达性测试**：运行 `curl -sS -o NUL -w "%{http_code} %{time_total}" --max-time 15 https://api.deepseek.com`，输出保存到 `E:\watch\tmp\research\G03\reach.txt`，结论里注明“只代表本机此刻”。
- [x] **步骤 8：按共享接口格式写 `T09-batching-llm-client.md`**。“需求对照”覆盖 TRN-01、TRN-04～TRN-09、TRN-13、TRN-14、TRN-17、TRN-19、NFR-04。
- [x] **步骤 9：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 6，`secret=False`。
- [x] **步骤 10：勾选步骤。整组完成后，按主计划“### 并行执行”的约定一次提交 2 份文件（只显式暂存这 2 个路径），再把短 SHA 和验证结论写进 T08、T09 的“结果”行，送审。**
