# T09 分批、模型调用库与编排器结论

用途：为字幕翻译核心确定初始批次、截断处理、译文与本句释义的输出契约，并比较 .NET 模型调用库和编排方式。
更新：2026-11-27。

## 结论

推荐把翻译核心实现为 .NET 10/C# 无界面库。它自己负责批次规划、核心条目与上下文区分、队列、重试、取消、缓存和本地校验，模型调用层只负责把一次请求发送到用户配置的 OpenAI-compatible 地址并返回正文、finish reason、usage 和耗时。初始实现采用官方 `OpenAI` .NET SDK 作为协议适配器，保留一个可替换的 `IChatTransport` 边界；若兼容服务在 JSON、SSE 或 usage 上有差异，则在该边界按配置降级或失败。Semantic Kernel 和 LangChain 类编排框架不属于 V1 必需依赖。

### 批次与 token 估算

- **B01：核心条目从 24 条开始。** 每批另带前后各 4 条只读上下文，边界处按实际存在的条目减少。核心条目使用 L01、L03 的稳定 ID，模型输出只允许核心 ID。24 是保守的初始值，方便在常见字幕长度和本句释义同时返回时显示细粒度进度；它是可配置参数，不是供应商硬限制。
- **B02：批次预算按输出先行、上下文另算。** 合成样本 `E:\watch\tmp\research\G03\synthetic-80.json` 有 80 条、7350 个英文字符。按约 4 个英文字符 1 token，源文本约 `1837.5` tokens。假设每条中文译文平均 18 tokens，本句释义平均 3 个非基础词各占 1 token，80 条输出主体约 `80 × (18 + 3) = 1680` tokens。这个估算不含系统提示、字段名、JSON 标点、上下文、模型特殊 token 和服务协议开销。
- **B03：初始 `max_tokens` 用公式动态计算。** 对核心数 `n`，设 `t` 为单条译文估算 token，`m` 为单条释义估算 token，`j` 为 JSON 与固定输出余量，推荐 `outputReserve = ceil(1.5 × n × (t + m) + j)`，并向上取整到 128 的倍数。合成样本取 `n=24`、`t=18`、`m=3`、`j=256`，得到 `ceil(1.5 × 24 × 21 + 256) = 1012`，因此首批请求可取 `max_tokens=1024`。实际实现应以历史 usage 和批次文本重新估算，超出服务或用户预算时先缩小批次。
- **B04：80 条合成样本的初始计划是 4 个核心批次。** 每批 24、24、24、8 条，合计 80 条。相邻上下文只增加输入，不增加输出条目。若每条文本明显长于样本，按输入估算、输出预留和上下文总量共同降到 12 或 6 条。不能把官方 1M context 或 384K maximum output 当作第三方网关一定支持的额度。
- **B05：估算和真实 usage 分开显示。** 请求前记录估算输入、估算输出、预留和预算判断，响应后记录供应商返回的 prompt/completion/total usage、命中和未命中缓存 token（若有）以及耗时。供应商未返回 usage 时显示“未提供”，不能用估算冒充真实 usage。该规则承接 L12、L14，满足 TRN-09。

### 截断、校验与重试

- **B06：以下任一条件判定当前叶子批次未完成。** `finish_reason` 为 `length`，响应正文无法解析为完整 JSON，根对象或数组不完整，核心 ID 缺失或重复，出现非核心 ID，译文或释义类型错误，或本地样式／换行校验失败。已收到的流式片段只能用于进度展示，不能直接发布。
- **B07：截断先拆分，不拼接不安全残片。** 对 `finish_reason=length`、不完整 JSON 或因输出额度导致的缺失，父批次标记为“已拆分”，按核心 ID 顺序尽量对半拆成两个子批次。子批次各自重新发送完整规则、必要前后文和自己的核心 ID。每次拆分至少保留 1 个核心条目，不能无限拆分。该规则采用 L03、L05、L11，满足 TRN-04。
- **B08：重试计数按叶子请求计算。** 网络错误、429、5xx、可重试超时和服务暂时不可用，对同一个叶子批次自动重试，最多 3 次，符合 UX-TRN-12。截断导致的父批次拆分不额外重发父批次，两个子批次分别从第 1 次尝试计数。认证失败、参数错误、JSON 协议不支持、重复 ID 和本地格式错误不做无条件循环，最多记录一次失败原因并等待用户操作。
- **B09：最小批次仍失败就保留失败状态。** 单条核心批次仍然截断或三次重试仍失败时，批次进入 FAILED，保存脱敏的原因、最后的 finish reason、尝试次数和已收到条数。已成功批次继续可用，失败批次不覆盖旧译文和旧 ready revision。用户手动重试只重新排队失败批次，满足 TRN-05、TRN-08、TRN-14。
- **B10：只有完整通过本地校验的叶子批次才能合并。** 合并前按稳定 ID 排序，检查核心条目恰好覆盖一次，确认上下文条目没有被当作结果，执行 L06、L07 的样式和换行规则，再写入批次缓存。整轨 ready 需要所有要求的批次和释义状态合格，部分结果以可补缺状态保存，满足 TRN-06、TRN-07。

### 输出格式草案

模型要求只返回一个 JSON 对象。`translation` 是译文，`glosses` 是本句中出现且值得解释的词或短语，基础词可由本地词表过滤。释义只解释当前句中的含义，不承担全局词典功能。

```json
{
  "items": [
    {
      "id": 12,
      "translation": "火车到站后，记得给团队打电话。",
      "glosses": [
        {"term": "reach the station", "meaning": "到达车站"},
        {"term": "remember to", "meaning": "记得去做某事"}
      ]
    }
  ]
}
```

本地 schema 校验要求根对象只有约定字段，每个 `id` 是请求核心集合中的整数且只出现一次，`translation` 和 gloss 的 `term`、`meaning` 是字符串，`glosses` 不超过配置上限。翻译核心仍按 L04、L05 处理乱序、缺失、额外 ID 和空译。随后按 L06 比对源译文中的样式 token，按 L07 只对安全的普通 prose 换行做确定性修复。含样式标记、说话人、音乐、空行或无法安全切分的条目修复失败，不能让模型重复消耗请求。释义缺失是否使整批失败需要用户在 V1 决定，推荐在 TRN-17 中使该条目进入可重试状态，同时保留已经通过的译文草稿但不发布为完整 ready。

### DeepSeek 与兼容接口约束

- DeepSeek Chat Completions 文档说明输入与生成内容共同受上下文限制，`max_tokens` 可配置 1 到 384K。JSON mode 仍要求提示词明确要求 JSON，`finish_reason="length"` 代表达到输出或上下文限制，正文可能不完整。流式请求需要启用 `stream_options` 才能在末尾内容块取得 usage 和 finish reason。来源：<https://api-docs.deepseek.com/api/create-chat-completion/>。
- DeepSeek 价格与模型表将公开模型名写为 `deepseek-flash`，版本为 `DeepSeek-V4.1-Flash-1017`，表中 context length 为 1M、maximum output 为 384K，并列出 JSON、thinking、stream 等能力。用户配置的历史名称 `deepseek-v4.1-flash` 与该官方表述不能直接视为同一个可用模型名，应用应原样使用用户配置并把模型能力当作运行时配置。来源：<https://api-docs.deepseek.com/quick_start/pricing/>。
- DeepSeek 前缀缓存按完整 prefix unit 尽力命中，usage 可报告 `prompt_cache_hit_tokens` 与 `prompt_cache_miss_tokens`，缓存会在闲置数小时至数日后清理。固定 system prompt、背景、术语表和批次前缀有利于命中，但这不是 L08 的本地译文缓存，不能用它判断某批次是否已经完成。来源：<https://api-docs.deepseek.com/guides/kv_cache/>。
- OpenAI-compatible 只表示请求形状相近。不同网关可能不支持 `response_format` 的 JSON schema、thinking 参数或流式 usage，也可能使用不同模型名和 finish reason。应用启动时应做能力配置，收到不支持参数时按适配器策略重试一个更小的请求或明确失败，不能把兼容性假设写进翻译规则。结构化输出的官方接口说明可作协议对照，具体兼容性仍需逐服务验证。来源：<https://developers.openai.com/api/docs/guides/structured-outputs/>、<https://www.truefoundry.com/blog/what-is-openai-compatible-api>。

### C# 调用库和编排器选择

| 方案 | 许可证 | 任意兼容地址 | 流式与取消 | 测试替身 | 依赖体积与判断 |
| --- | --- | --- | --- | --- | --- |
| 官方 `OpenAI` .NET SDK | MIT | `OpenAIClientOptions.Endpoint` 可设自定义 endpoint | 提供同步／异步和流式调用，使用 `CancellationToken` 取消 | 官方仓库提供 mock client 入口，也可在外层替换传输边界 | 依赖比直接 HTTP 多，协议映射和 finish reason 类型减少自维护；**推荐作为默认适配器** |
| `Microsoft.Extensions.AI` | MIT | `IChatClient` 本身适合接入不同 provider，具体 endpoint 由底层实现 | 提供完整和流式 chat，便于组合 telemetry、缓存等横切能力 | 可注入测试 `IChatClient`，但具体兼容服务仍需自己的适配测试 | 抽象层较轻，仍需确认所选 provider 的 JSON、usage 和 SSE；适合在应用组合层使用，不独占底层协议 |
| Semantic Kernel | MIT | 支持 OpenAI、Azure 等连接器，可注入 HttpClient | chat completion 支持流式和取消，但框架对象模型更宽 | 可替换服务和 HttpClient，测试面也更大 | 依赖和概念最多，适合插件、函数调用和复杂 agent 流程；本需求的批次状态机不需要它 |
| 直接 `HttpClient` | .NET 运行时 MIT 许可范围内，无新增第三方库 | 对任意 HTTP OpenAI-compatible 地址最直接 | `HttpClient.SendAsync`、响应流和 `CancellationToken` 全部可控 | 用自定义 `HttpMessageHandler` 返回合成 JSON/SSE，最容易做 NFR-04 测试 | 依赖最少，但要自行处理 SSE、usage、finish reason、大小限制和错误分类；适合做底层 fallback 或极窄适配器 |

比较依据：官方 SDK 仓库标明 MIT、自定义 endpoint、同步／异步流式和 mock client，并以 `ChatFinishReason.Length` 表示不完整输出。来源：<https://github.com/openai/openai-dotnet>。`Microsoft.Extensions.AI` 提供 `IChatClient`、完整／流式 chat、缓存和 telemetry 组合能力，相关仓库为 MIT。来源：<https://learn.microsoft.com/en-us/dotnet/ai/microsoft-extensions-ai>、<https://github.com/dotnet/extensions>。Semantic Kernel 的 chat completion service 支持 HttpClient 注入，仓库为 MIT。来源：<https://learn.microsoft.com/en-us/semantic-kernel/concepts/ai-services/chat-completion/>、<https://github.com/microsoft/semantic-kernel>。NuGet 页面也列出 `Microsoft.Extensions.AI.Abstractions` 为 MIT。来源：<https://www.nuget.org/packages/Microsoft.Extensions.AI.Abstractions/>。

推荐组合是官方 SDK 加自有 `IChatTransport` 适配边界。批次状态机、重试、限速、后台队列、取消和缓存由核心库实现，避免把这些业务状态隐含在 Semantic Kernel pipeline 中。`HttpClient` 仍用于兼容性探针和必要的原始 SSE fallback。Microsoft.Extensions.AI 可在宿主应用需要统一 telemetry 或更换 provider 时再包在 transport 外层。每个测试使用假的 `HttpMessageHandler` 或假 transport，不访问真实 API，满足 NFR-04。

### 编排判断

V1 不需要 Semantic Kernel、LangChain 类或 agent 编排框架。批次拆分是确定性算法，队列是本地持久化状态，重试和取消是 `CancellationToken` 与有限状态转换，缓存和 ready 发布是本地事务。引入通用编排框架会增加依赖、抽象层和测试替身数量，难以直接表达“只重试失败批次”和“关闭后不自动续作”。如果以后加入工具调用、复杂多步背景研究或多模型路由，再单独评估 Semantic Kernel。当前只需一个 `TranslationOrchestrator` 之类的核心服务，名称不代表采用外部编排框架。

## 选项与取舍

| 选项 | 优点 | 缺点 | 推荐 |
| --- | --- | --- | --- |
| 24 条核心、前后各 4 条上下文，动态输出预算 | 进度细，释义输出有余量，截断可对半拆 | 请求次数较多，需要批次表和合并 | **推荐** |
| 48 条核心、前后各 8 条上下文 | 请求次数少，长上下文连贯 | 释义输出和兼容网关限制的风险更高，失败重做范围大 | 暂不采用 |
| 整轨一次请求 | 上下文最简单 | 无法稳定控制输出、拆分和失败范围 | 不采用 |
| Semantic Kernel 作为总编排器 | 未来插件和工具扩展方便 | V1 依赖大，状态机仍需自写，测试更重 | 不采用 |
| 官方 SDK 加自有 transport | 减少协议样板，同时可兼容差异和做替身 | 需要维护一个薄适配层 | **推荐** |
| 只用 HttpClient | 依赖最少，协议完全可控 | SSE、usage、finish reason 和错误分类全部自维护 | 作为 fallback |

## 需求对照

| 需求 ID | 满足／部分／不满足 | 依据 |
| --- | --- | --- |
| TRN-01 | 部分 | transport 接受用户配置的地址、Key 和模型名，兼容差异需按服务探针确认。 |
| TRN-04 | 满足 | B01～B07 规定整轨连续批次、上下文只读、核心 ID、动态预算和截断拆分。 |
| TRN-05 | 满足 | B08～B10 只重试或重排失败叶子批次，不重做成功批次。 |
| TRN-06 | 满足 | 输出 schema、本地 ID／类型／样式／换行校验和安全修复承接 L04～L07。 |
| TRN-07 | 满足 | L08、L09 加批次和释义版本后支持完整缓存、部分补缺和离线读取。 |
| TRN-08 | 满足 | B09、B10 保留旧 ready revision，失败结果不能覆盖。 |
| TRN-09 | 满足 | B02、B05 记录状态所需的收到内容、usage、估算、重试、耗时和原因。 |
| TRN-13 | 满足 | 编排器可建立整轨批次清单并由手动开始进入队列。 |
| TRN-14 | 满足 | B09 与自有状态机用 CancellationToken 取消进行中请求并保留完成批次。 |
| TRN-17 | 部分 | schema 同时容纳译文和 glosses，词表过滤与释义失败发布策略仍需用户决定。 |
| TRN-19 | 满足 | 本地队列持久化状态，关闭取消未完成请求，重启不自动继续收费请求。 |
| NFR-04 | 满足 | 自有 transport、假 HttpMessageHandler 和 mock client 可在无真实 API 下覆盖 JSON、SSE、截断、取消和重试。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| OpenAI .NET SDK | MIT | 可作为依赖使用，仍需随发布物保留其许可声明 | <https://github.com/openai/openai-dotnet> |
| Microsoft.Extensions.AI | MIT | 可作为依赖使用，核对实际 NuGet 包的许可证文件 | <https://www.nuget.org/packages/Microsoft.Extensions.AI.Abstractions/> |
| Semantic Kernel | MIT | 可作为依赖使用，若未来引入需按版本核对依赖许可 | <https://github.com/microsoft/semantic-kernel> |
| .NET `HttpClient` | .NET 运行时组件条款 | 不新增第三方调用库，发布时遵守 .NET 运行时许可说明 | <https://dotnet.microsoft.com/platform/free> |
| DeepSeek API | 供应商服务条款和模型使用政策 | 需要用户自行配置 Key 并遵守服务条款，本文未调用鉴权接口 | <https://api-docs.deepseek.com/> |

## 待用户决定

1. 是否接受初始 24 条核心、前后各 4 条上下文，以及释义缺失时保留译文草稿但不发布完整 ready 的策略。
2. V1 是否直接引入 `Microsoft.Extensions.AI` 作为宿主抽象，还是只用官方 SDK 加自有 transport。
3. 本地词表版本、每句 gloss 上限、背景和对照表是否在第一版启用。
4. 用户配置的 `deepseek-v4.1-flash` 是否继续作为默认模型名，还是在界面提供官方文档中的 `deepseek-flash` 等候选。

## 未核实

- `https://api.deepseek.com` 的无凭据可达性测试输出为 `401 0.248317`，只表示本机此刻收到 HTTP 401 并记录了约 0.248317 秒耗时，不表示鉴权成功、模型可用或 JSON／SSE 能力已验证。
- 官方文档的模型表和限制不代表所有 OpenAI-compatible 网关、代理或未来版本。`response_format`、thinking、usage、SSE 尾块和 finish reason 需要对用户选择的实际地址做无真实字幕的协议探针。
- 合成样本使用字符/token 近似值，没有运行供应商 tokenizer。真实字幕长度、中文译文长度、释义数量和系统提示开销可能改变 24 条的预算，需用 mock usage 和用户选定服务的非业务探针校准。
- 各 .NET 包的传递依赖数量和最终发布体积随版本变化，本文比较的是依赖层级和维护范围，没有做 NuGet restore 或发布包测量。

## 来源

- <https://api-docs.deepseek.com/api/create-chat-completion/>
- <https://api-docs.deepseek.com/quick_start/pricing/>
- <https://api-docs.deepseek.com/guides/kv_cache/>
- <https://api-docs.deepseek.com/>
- <https://developers.openai.com/api/docs/guides/structured-outputs/>
- <https://github.com/openai/openai-dotnet>
- <https://learn.microsoft.com/en-us/dotnet/ai/microsoft-extensions-ai>
- <https://github.com/dotnet/extensions>
- <https://learn.microsoft.com/en-us/semantic-kernel/concepts/ai-services/chat-completion/>
- <https://github.com/microsoft/semantic-kernel>
- <https://www.nuget.org/packages/Microsoft.Extensions.AI.Abstractions/>
- <https://www.truefoundry.com/blog/what-is-openai-compatible-api>
- <https://dotnet.microsoft.com/platform/free>
- `E:\watch\tmp\research\G03\synthetic-80.json`
- `E:\watch\tmp\research\G03\reach.txt`
- `E:\watch\tmp\tech-selection-2026-11-27\worktrees\G03\docs\tasks\2026-11-27-tech-selection\research\T08-legacy-logic.md`，规则 L01～L18
