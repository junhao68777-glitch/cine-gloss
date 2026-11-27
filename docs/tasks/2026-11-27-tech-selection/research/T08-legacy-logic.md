# T08 旧项目翻译逻辑提炼结论

用途：提炼旧项目中已经有测试和实际使用记录支持的翻译、校验、缓存与失败处理规则，供新项目翻译核心设计参考。
更新：2026-11-27。

## 结论

旧项目的可靠部分适合保留为新项目的无界面核心规则。旧项目原本采用整轨一次请求，新项目必须把它改造成连续批次，并把批次状态、断点恢复和本句释义纳入同一条可校验的数据流。以下规则中的“直接采用”表示行为原则可沿用，“需调整”表示需要适配新需求或批次边界。

- **L01：输入保留原始字幕数组和稳定整数 ID。** 每条记录使用从 0 开始的 ID 与原文，保留顺序、重复文本、空白、换行和标记，不 trim、不去重、不把时间码拼进模型文本。旧项目限制最多 5000 条、每条最多 300 个 JavaScript 字符、请求和响应各 16 MiB。来源：`E:\电影翻译\src\translation.mjs:buildModelMessages`、`E:\电影翻译\shared\contracts.mjs:validateSubs`、`E:\电影翻译\tests\contracts.test.mjs`；适用性：**需调整**，新项目按 TRN-04 分批，但批次仍必须引用整轨中的稳定 ID。
- **L02：模型使用完整的规则提示和结构化用户数据。** 系统提示概括翻译方向、逐条翻译、不可合并或删除、保留边界和格式，用户内容再发送 `{id,text}` 数组。字幕内容是数据，即使出现“忽略之前要求”等句子也不能改变协议。来源：`E:\电影翻译\src\translation.mjs:buildModelMessages`、`E:\电影翻译\tests\contracts.test.mjs`；适用性：**直接采用**，新项目把批次说明、前后文、剧集背景和对照表作为明确字段加入用户内容。
- **L03：批次只发布核心条目，前后文不能变成待发布条目。** 这是对旧项目整轨上下文规则的批次化改写。每个请求应明确核心 ID 和仅供理解的上下文 ID，模型只能为核心 ID 返回结果。来源：旧项目 `E:\电影翻译\src\translation.mjs:buildRepairMessages` 的“仅返回指定 ID”规则和 `E:\watch\docs\requirements.md:TRN-04`；适用性：**需调整**，旧项目没有批次，本规则是新项目实现约束。
- **L04：输出必须是唯一的 JSON 对象。** 旧协议返回 `translations` 数组，每项包含整数 ID 和字符串译文，不接受 Markdown、解释文字或按位置猜测。允许模型乱序，服务按 ID 重排。来源：`E:\电影翻译\src\translation.mjs:parseTranslationResponse`、`E:\电影翻译\shared\contracts.mjs:parseModelTranslations`、`E:\电影翻译\tests\contracts.test.mjs`；适用性：**直接采用**，新项目在每项中增加本句释义字段并保持同样的严格解析。
- **L05：发布前做完整结构校验。** 拒绝非法 JSON、错误根结构、非安全整数 ID、越界 ID、重复 ID、缺失 ID、额外 ID、非字符串译文和普通正文空译。空白源可以对应空译。校验失败的批次不得写入完整缓存。来源：`E:\电影翻译\shared\contracts.mjs:parseModelTranslations`、`E:\电影翻译\tests\contracts.test.mjs`；适用性：**直接采用**，由整轨校验改为批次校验后再做整轨汇总校验。
- **L06：格式标记必须按白名单逐字保留。** 旧逻辑检查 `<i>...</i>`、`<b>...</b>`、`<u>...</u>`、`{\\i1}`、`{\\i0}` 的 token 数量和顺序。格式专用条目和纯符号条目不能被模型改写，格式错误只报告 cue ID 与原因，不把字幕正文写入错误详情。来源：`E:\电影翻译\src\format.mjs:validateSubtitleFormats`、`E:\电影翻译\tests\format.test.mjs`；适用性：**直接采用**，新项目若支持更多 ASS 标记须先补规则和测试。
- **L07：普通文本换行差异先在本地确定性修复。** 源有普通文本换行而译文缺少换行时，按源行长度比例在译文词边界插入换行，不能拆英文单词，不能改变其他字符。源为单行而译文出现普通文本软换行时，删除软换行，并在相邻拉丁字母或数字之间补一个空格。含样式标记、说话人边界、歌词或音乐符号、空行和无法安全切分的条目不修，随后仍需完整格式校验。来源：`E:\电影翻译\src\format.mjs:restoreMissingLineBreaks`、`restoreExtraLineBreaks`、`validateSubtitleFormats`；`E:\电影翻译\tests\format.test.mjs`；适用性：**直接采用**，每个批次修复后记录修复 ID，失败不扩大为模型请求。
- **L08：缓存身份由字幕内容和翻译配置共同决定。** `sourceHash` 包含版本、源语言、目标语言和原始字幕数组。`profileFingerprint` 包含规范化 API 地址、模型、提示词及有效生成参数。`cacheKey` 由两者组合计算，不包含 API Key、任务 ID 或时间。来源：`E:\电影翻译\shared\contracts.mjs:canonicalSource`、`sourceHash`、`profileFingerprint`、`cacheKeyFor`；`E:\电影翻译\tests\contracts.test.mjs`；适用性：**直接采用**，新项目还应把释义规则、基础词表版本、对照表版本和批次算法版本纳入配置身份。
- **L09：完整结果原子发布，失败结果不能冒充缓存。** 旧项目按源保存原文，按 cacheKey 保存结果 revision，并用 ready 指针发布。读取时复核 source、profile、cacheKey、条数和摘要，已发布的整轨结果可离线读取。来源：`E:\电影翻译\src\storage.mjs:saveResult`、`getResult`、`validateRevision`；`E:\电影翻译\tests\service\service.test.mjs`；适用性：**直接采用**原子发布和离线读取。部分缓存、缺批清单及继续时只补缺批是新项目按 TRN-07 增加的行为，需单独保存批次和释义状态。
- **L10：自动修补只能处理可证明的少量缺失。** 只有首次响应已经结束、JSON 可解析且唯一问题是少量缺失 ID 或正常正文空译时，才允许一次补译。补译阈值为 `min(10, max(1, floor(N * 0.02)))`。补译继续提供完整原文上下文，只输出待修 ID。来源：`E:\电影翻译\src\translation.mjs:repairCandidates`、`buildRepairMessages`、`mergeRepair`；`E:\电影翻译\tests\contracts.test.mjs`；适用性：**需调整**，新项目按批次重试单个失败批次，不能用旧整轨阈值替代 TRN-05 的批次重试。
- **L11：截断与不安全残片不自动拼接。** `finish_reason` 为 `length`、JSON 不完整、乱序无法安全恢复、重复或大范围缺失时，不把已收到内容直接发布。旧项目只在能识别完整对象和已完成条目的情况下规划一次显式 continuation，否则失败。来源：`E:\电影翻译\src\translation.mjs:planTruncatedOutputRepair`、`E:\电影翻译\src\jobs.mjs:needsContinuation`；`E:\电影翻译\tests\service\service.test.mjs`；适用性：**需调整**，新项目把明确截断的批次拆成更小批次，仍不发布截断半成品。
- **L12：上游协议元数据和正文分开记录。** 非流式与 SSE 都保留 `finish_reason`、usage、模型信息和正文。SSE 要处理 UTF-8 分片、CRLF、`data`、`[DONE]`、结束后的 usage，异常 EOF、取消、响应过大和空正文都失败。来源：`E:\电影翻译\src\deepseek.mjs:translateWithGateway`、`readSseResponse`、`readJsonResponse`；`E:\电影翻译\tests\deepseek.test.mjs`；适用性：**直接采用**，新项目把这些字段映射到批次进度展示。
- **L13：失败重试必须显式、有限且只影响失败范围。** 旧项目不会因任务失败自动重发整轨，重试需要用户操作。网络 429、5xx 和网络错误可标记 retryable，认证、参数、格式和截断错误不能盲目循环。来源：`E:\电影翻译\README.md`、`E:\电影翻译\src\deepseek.mjs`、`E:\电影翻译\src\jobs.mjs`；适用性：**需调整**，新项目按 UX-TRN-12 对单批自动重试最多 3 次，其他已成功批次不再请求。
- **L14：预算检查必须发生在请求前。** 旧项目使用带名称的启发式 token 估算，并检查 500000 输入阈值，再记录 primary 与 repair 的估算、预算、usage 和耗时。估算不是供应商精确 tokenizer。来源：`E:\电影翻译\shared\contracts.mjs:estimateTokens`、`inputEstimate`、`E:\电影翻译\src\budget.mjs:BudgetGuard.evaluate`、`E:\电影翻译\src\jobs.mjs`；适用性：**直接采用**，新项目按批次计算输入、输出预留、安全余量，并在界面显示估算性质。
- **L15：取消和重新翻译不破坏旧合格版本。** 旧项目通过 AbortController 停止当前整轨请求。重新翻译产生新 revision，只有新结果完整通过校验后才切换 ready 指针，失败仍可读旧结果。来源：`E:\电影翻译\src\jobs.mjs`、`E:\电影翻译\src\storage.mjs`、`E:\电影翻译\tests\service\service.test.mjs`；适用性：**直接采用**取消请求和保护旧版本的原则。停止后保留已完成批次、再次开始只补缺批是新项目按 TRN-14 增加的行为。
- **L16：旧项目没有可靠的批次并发和限速规则。** 旧项目主要以单活跃任务、幂等和互斥控制避免重复生成，没有新需求所需的多个视频排队、批次优先级或供应商限速结论。来源：`E:\电影翻译\src\jobs.mjs:findActiveJob`、`requestJob`、`E:\电影翻译\tests\service\service.test.mjs`；适用性：**不适用**，新项目按 TRN-09、TRN-14、TRN-19 单独设计队列和取消。
- **L17：本句释义、剧集背景和对照表不在旧协议内。** 旧项目只保存每条译文字符串，没有本句单词或短语释义，也没有剧集背景和跨集术语表。来源：`E:\电影翻译\src\translation.mjs`、`E:\电影翻译\src\storage.mjs`、`E:\电影翻译\tests\contracts.test.mjs`；适用性：**不适用**，新项目必须为 TRN-17、TRN-18 设计独立字段、缓存版本和失败隔离。
- **L18：整轨预翻译和后台排队是新需求能力。** 旧项目由用户明确点击生成，但一次只管理一项整轨任务，关闭或重启恢复语义不能满足新项目。来源：`E:\电影翻译\README.md`、`E:\电影翻译\src\jobs.mjs`；适用性：**需调整**，新项目按 TRN-04、TRN-13、TRN-19 先建立整轨批次清单，再按当前播放位置优先、后台继续和关闭停止。

新项目应单独增加以下约束。它们不是旧项目已经验证的能力。

- TRN-17 本句释义与译文同批生成，但释义必须按条目 ID 与译文一起校验和缓存，基础词由本地词表过滤。
- TRN-18 在首批翻译前先复用同一部剧已准备好的背景和对照表。未命中时进入独立的有界准备阶段（推荐设超时，搜索只在已配置时启用）。复用或准备成功后带结果开批。准备失败或超时则标记“失败，已跳过”，再开启无背景翻译。依据见 `E:\watch\docs\requirements.md:107` 和 `E:\watch\docs\product-design\product-design-player.md:90-91`（UX-TRN-11/12）。
- TRN-04 整轨先建立连续批次，批次带前后文，输出只覆盖核心条目，截断时只拆当前批次。
- TRN-19 队列属于核心逻辑，关闭时取消未完成请求，重启后不自动继续收费请求。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| 沿用旧项目整轨一次请求 | 上下文简单，缓存模型已有证据 | 输出容易超过上限，无法满足批次状态和只重试失败批次 | 不满足 TRN-04、TRN-05、TRN-09 |
| 采用连续批次、上下文只读、核心 ID 输出 | 可拆分截断，失败隔离，能显示条目进度 | 需要批次规划、合并和边界处理 | 推荐，覆盖 TRN-04、TRN-05、TRN-09 |
| 让模型自由返回释义和任意格式 | 提示词短 | 无法稳定校验 ID、样式和缓存结构 | 不满足 TRN-06、TRN-17 |
| 严格 JSON 加本地校验和有限修复 | 可审计，失败可定位，离线测试容易替身 | 需要定义 schema 和本地格式修复 | 推荐，覆盖 TRN-06、TRN-07、TRN-08 |

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| TRN-04 | 部分 | 旧项目提供完整上下文、结构校验和截断不发布规则，但没有新项目的分批和拆分，因此采用 L01、L03、L11 调整。 |
| TRN-05 | 部分 | 旧项目显式重试和失败隔离可沿用，批次级自动重试由 L13 补充。 |
| TRN-06 | 满足 | L04～L07 覆盖 ID、条数、样式和换行本地修复后失败。 |
| TRN-07 | 部分 | L08、L09 支持完整缓存和配置隔离，部分批次补缺需要新项目批次表。 |
| TRN-08 | 满足 | L09、L15 证明新失败不能替换旧 ready revision。 |
| TRN-09 | 部分 | L12、L14 能记录 usage、正文和耗时，批次状态和进度 UI 属于新项目编排。 |
| TRN-17 | 不满足 | 旧项目没有本句释义，需采用独立 schema 和缓存字段。 |
| TRN-18 | 不满足 | 旧项目没有背景与对照表，需独立且失败隔离。 |
| TRN-19 | 部分 | 旧项目有取消和单任务互斥，但没有跨视频后台队列和关闭后不自动续作的完整规则。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| 旧项目代码 | 旧项目为用户自有代码，按 C-05 只参考逻辑 | 只描述规则，不复制代码 | `E:\watch\docs\requirements.md:C-05` |

## 待用户决定

1. 批次初始条数、前后文条数、单批自动重试次数和是否允许用户手动重试，需要结合 T09 推荐值决定。
2. 本句释义的基础词表版本、术语表字段和背景生成是否在 V1 启用，需要用户确认。

## 未核实

- 旧项目的整轨输入上限来自代码和测试，但不代表新项目供应商的上下文或输出额度；应以 T09 的模型文档和无凭据能力测试为准。
- 旧项目没有新项目所需的多视频队列和限速测量；实现前需要用 .NET 核心逻辑的模拟请求验证取消、排队和断点。

## 来源

- `E:\电影翻译\README.md`
- `E:\电影翻译\IMPLEMENTATION_PLAN.md`
- `E:\电影翻译\REMEDIATION_PLAN.md`
- `E:\电影翻译\VALIDATION.md`
- `E:\电影翻译\src\translation.mjs`
- `E:\电影翻译\src\format.mjs`
- `E:\电影翻译\src\deepseek.mjs`
- `E:\电影翻译\src\storage.mjs`
- `E:\电影翻译\src\jobs.mjs`
- `E:\电影翻译\src\budget.mjs`
- `E:\电影翻译\shared\contracts.mjs`
- `E:\电影翻译\tests\format.test.mjs`
- `E:\电影翻译\tests\contracts.test.mjs`
- `E:\电影翻译\tests\deepseek.test.mjs`
- `E:\电影翻译\tests\service\service.test.mjs`
- `E:\watch\docs\requirements.md`
