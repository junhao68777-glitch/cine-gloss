# T09 分批、模型调用库与编排器结论

用途：为字幕翻译核心确定初始批次、截断处理、译文与本句释义的输出契约，并比较 .NET 模型调用库和编排方式。
更新：2026-11-27。

## 结论

推荐把翻译核心实现为 .NET 10/C# 无界面库。它自己负责批次规划、核心条目与上下文区分、队列、重试、取消、缓存和本地校验，模型调用层只负责把一次请求发送到用户配置的 OpenAI-compatible 地址并返回正文、finish reason、usage 和耗时。初始实现采用官方 `OpenAI` .NET SDK 作为协议适配器，保留一个可替换的 `IChatTransport` 边界；若兼容服务在 JSON、SSE 或 usage 上有差异，则在该边界按配置降级或失败。Semantic Kernel 和 LangChain 类编排框架不属于 V1 必需依赖。

### 批次与 token 估算

- **B01：核心条目从 24 条开始。** 每批另带前后各 4 条只读上下文，边界处按实际存在的条目减少。核心条目使用 L01、L03 的稳定 ID，模型输出只允许核心 ID。24 是保守的初始值，方便在常见字幕长度和本句释义同时返回时显示细粒度进度；它是可配置参数，不是供应商硬限制。
- **B02：输入和输出分别粗估。** 合成样本 `E:\watch\tmp\research\G03\synthetic-80.json` 有 80 条、7350 个英文字符。按英文约 4 字符/token、中文约 1 字/token，原文正文约 `7350 ÷ 4 ≈ 1838` tokens。每条译文假设约 18 个中文字。每条平均 3 项释义，每项假设英文 `term` 约 16 字符（4 tokens）、中文 `meaning` 约 8 字（8 tokens），再为该释义对象的字段名和标点留 8 tokens。每条另留 14 tokens 给 ID、译文字段、释义数组和条目边界。合计每条约 `18 + 3 × (4 + 8 + 8) + 14 = 92` tokens，80 条约 `7360` tokens，根对象及生成波动另留余量。这些数值是估算假设。
- **B03：非思考模式动态设置 `max_tokens`。** 以核心条数 `n` 和每条含 JSON 的估算 `q` 计算 `outputReserve = 128 × ceil((1.5 × n × q + 128) / 128)`。`n=24`、`q=92` 时由 `3440` 向上取整到 `3456` tokens，8 条尾批为 `1280`。该例仅适用非思考模式。DeepSeek 思考模式还生成 `reasoning_content`，需为这部分生成预留预算，另行按服务能力校准。DeepSeek 默认开启思考模式，应用需明确请求关闭并核对适配器支持。见 [Thinking Mode][thinking] 和 [Chat Completions API][chat]。
- **B04：80 条合成样本分为 24、24、24、8 条四批。** 满批加前后各 4 条时，按样本平均长度估算输入正文约 `32 × (7350 ÷ 80) ÷ 4 = 735` tokens。再分别加系统提示、背景和对照表、输入 JSON 与协议开销。逐批检查估算输入加输出预留是否落在服务实际上下文限制内，并核对输出及用户预算。较长字幕可先缩到 12 或 6 条，并据实际 usage 校准。
- **B05：估算和真实 usage 分开显示。** 请求前记录估算输入、估算输出、预留和预算判断，响应后记录供应商返回的 prompt/completion/total usage、命中和未命中缓存 token（若有）以及耗时。供应商未返回 usage 时显示“未提供”，不能用估算冒充真实 usage。该规则承接 L12、L14，满足 TRN-09。

### 截断、校验与重试

- **B06 确定截断触发拆分。** `finish_reason=length` 或适配器明确报告输出／上下文额度耗尽，即可判定截断。父批标记“已拆分”并停止请求，按顺序对半拆分。子批重新带齐规则、自己的核心 ID 和前后文。两个子批各自从首次请求起计数，最小批为 1 条。单条仍截断时直接标失败。残片只用于进度。依据 L03、L05、L11、TRN-04 和 UX-TRN-12。
- **B07 可恢复的失败只重试同一失败批。** 无截断信号的不完整 JSON、`stop` 但正文为空白、偶发重复／缺失／额外 ID、类型错误、样式错误或安全换行修复失败，按本地校验失败处理。暂时性网络错误、可重试超时、429、暂时性 5xx 或推理资源不足也走此路。每批首次请求 1 次，额外自动重试最多 3 次（合计最多 4 次），用完仍不合格即标失败，其他批照常。故障重试可退避并尊重 `Retry-After`。依据 L04～L07、TRN-05/06 和 UX-TRN-12。
- **B08 确定性配置错误直接失败。** 认证失败、错误模型或确认不支持的参数／JSON 模式，记录原因，修正配置或显式启用适配器的兼容模式后再由用户重试。已知过滤、意外工具调用或未知终止均禁止发布。官方 SDK 默认对 408、429、500、502、503、504 额外重试最多 3 次。推荐禁用 SDK 内层重试，传输层一次调用对应一次请求，所有自动重试由核心库按 B07 计数，避免两层叠加。见 [Automatically retrying errors][sdk-retry]。
- **B09 保留已完成结果和失败记录。** 保存脱敏原因、最后的 finish reason、尝试次数和已收到条数。手动重试只重新排队失败批。取消时保留已成功批，重译失败时沿用旧译文及旧 ready revision。依据 L09、L13、L15 和 TRN-05/08/14。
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

本地 schema 校验约定字段、核心整数 ID 的唯一性和覆盖范围、译文与 `term`、`meaning` 的字符串类型，以及 `glosses` 项数上限。按 L04、L05 处理乱序和空译，再按 L06 比对样式标记，按 L07 只修复安全的普通文本换行。遇到样式、说话人边界、音乐、空行或切分歧义，保留原输出供严格校验。结果仍不合格时按 B07 重试失败批，不为单条另发修补请求。应有释义却缺失的条目保持未完成、可重试状态，并保护旧 ready。通过校验的译文能否单独展示，留待用户决定。

### DeepSeek 与兼容接口约束

- 官方公开模型 ID 为 `deepseek-flash`（`DeepSeek-V4.1-Flash-1017`）和 `deepseek-v4-pro`（`DeepSeek-V4-Pro-0813`），两款均列 `1M` 上下文、`384K` 最大输出并支持 JSON 与思考模式。输入和生成共用上下文。Chat Completions 的 `max_tokens` 范围为 `1–393216`，非思考默认 `8K`，思考默认 `64K`，思考强度 `max` 时默认 `128K`。旧配置名 `deepseek-v4.1-flash` 的可用性需按配置地址核实。见 [Models & Pricing][pricing]、[Chat Completions API][chat]。
- 终止原因文档列出 `stop`（自然停止或命中停止序列）、`length`（输出或上下文上限）、`content_filter`（内容过滤）、`tool_calls`（工具调用）、`insufficient_system_resource`（推理资源不足导致中断）及 `aborted`（中止，具体触发与可重试性未核实）。最终 `stop` 后仍需校验。`response_format.type=json_object` 约束 JSON 语法，提示词也须要求 JSON。DeepSeek 可能把非 JSON 内容替换为空格，即使终止原因为 `stop`。字幕结构、ID 覆盖及释义仍由本地校验。见 [Chat Completions API][chat]。
- DeepSeek 使用 `stream: true` 和 `stream_options.include_usage: true` 时，中间块的 `usage` 为 `null`。`data: [DONE]` 前末块带整次请求的 `usage`，`choices` 只有一项，其 `finish_reason` 非空且无新增正文。文档说明省略该选项也会在末块附带 usage。兼容端可能另发空 `choices` 的 usage 块或省略 usage，适配器需分别收集终止原因与用量。见 [DeepSeek Chat Completions API][chat]、[OpenAI Chat Completions API][openai-chat]。
- DeepSeek 按前缀尽力命中缓存。`prompt_cache_hit_tokens` 与 `prompt_cache_miss_tokens` 分别按命中价和未命中价计输入费，输出另计。例如 Flash 高峰期每百万 tokens 分别为 `$0.006`、`$0.30`、`$1.20`。可把固定系统提示、剧集背景和对照表置于动态批次内容之前争取命中。批次完成仍由 L08、L09 的本地缓存和校验决定。见 [Context Caching][cache]、[Models & Pricing][pricing]。
- OpenAI-compatible 网关的 JSON 模式、结构化输出、thinking、usage 和终止值支持各异，由 transport 经已知能力配置选择请求形态。无 JSON 模式的已知兼容端可用纯文本协议配合同样的本地 JSON 校验。见 [OpenAI Structured Outputs][structured]。

### C# 调用库和编排器选择

由核心库管理批次拆分、持久化队列、重试与限速、取消和缓存发布。通用编排框架会增加依赖和测试面，仍需业务代码实现 TRN-05 的失败批定位和 TRN-19 的关闭语义。V1 无需 Semantic Kernel、LangChain 类或 agent 编排框架。测试通过假 transport 或假 `HttpMessageHandler` 模拟请求结果。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| 24 条核心、前后各 4 条上下文，动态输出预算 | 进度粒度细，释义有余量，可对半拆 | 请求较多，需维护批次清单 | **推荐**作为 TRN-04/09/17 的起点 |
| 48 条核心、前后各 8 条上下文 | 请求少，参考范围更长 | 释义输出更大，网关额度紧时重做范围更大 | TRN-04/05/17 风险更高，暂不采用 |
| 整轨一次请求 | 完整上下文 | 输出预算和单次失败范围大 | 不满足 TRN-04 的分批要求 |
| 官方 `OpenAI` .NET SDK 加 `IChatTransport` | `OpenAIClientOptions.Endpoint` 支持自定义地址，提供流式、取消和 mock client | 比直接 HTTP 多一层依赖，兼容字段和重试仍需适配 | **推荐**作为 TRN-01/09、NFR-04 的默认适配器。[官方 SDK][sdk] |
| `Microsoft.Extensions.AI` | `IChatClient` 支持完整／流式 chat、取消、组合遥测与测试替身 | 增加抽象层，自定义地址和兼容字段依赖底层实现 | 可按需用于宿主，TRN-01/09 仍由 transport 负责。[Microsoft.Extensions.AI 文档][meai] |
| Semantic Kernel | 有 OpenAI、Azure 等连接器，支持流式、取消，可注入 HttpClient 或替换服务 | 框架依赖较多，需逐连接器核实自定义地址，仍须自写业务状态机 | TRN-05/14/19 无需外部编排器。[Chat completion 文档][sk-chat] |
| 直接 `HttpClient` | 无新增调用库，可控 endpoint、响应流与 `CancellationToken`，可用假 `HttpMessageHandler` | 自行处理 SSE、终止原因、usage、响应上限和错误分类 | 用作 TRN-01/09 的兼容回退，也可覆盖 NFR-04。[SendAsync 文档][http] |

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| TRN-01 | 部分 | transport 接受用户配置的地址、Key 和模型名，兼容差异需按服务探针确认。 |
| TRN-04 | 满足 | B01～B04、B06 规定整轨连续批次、只读上下文、核心 ID、动态预算和截断拆分。 |
| TRN-05 | 满足 | B07～B09 将自动和手动重试限制在失败批次。 |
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
| OpenAI .NET SDK | MIT | 可用，发布时保留许可声明 | [官方仓库][sdk] |
| Microsoft.Extensions.AI | MIT | 可用，核对实际 NuGet 包的许可文件 | [NuGet 包][meai-nuget] |
| Semantic Kernel | MIT | 可用，若引入需按版本核对依赖许可 | [官方仓库][sk] |
| .NET `HttpClient` | .NET 运行时 MIT | 随运行时按其许可发布 | [.NET 许可证说明][dotnet] |
| DeepSeek API | 服务条款 | 依服务条款使用，用户自行配置 Key | [DeepSeek Terms of Use][deepseek-terms] |

## 待用户决定

1. 释义缺失时，是否单独展示已通过校验的译文。无论选择哪种展示方式，该条目保持未完成，旧 ready 继续有效。
2. 宿主是否需要 `Microsoft.Extensions.AI` 的统一遥测和多供应商抽象。推荐等需求明确后再接入。
3. 本地基础词表的版本、每句释义上限，以及背景和对照表的默认配置。
4. 界面是否提供 `deepseek-flash` 等模型候选，或仅保留用户自行配置。

## 未核实

- `https://api.deepseek.com` 在首次调研时的本机无凭据实测为 `401 0.248317`（HTTP 401，耗时 0.248317 秒），证据仅覆盖当时的本机可达性。鉴权、模型可用性、兼容网关字段及 `aborted` 的触发条件需在获准后用合成内容和选定端点验证。
- 样本按字符近似估算。后续应使用供应商 tokenizer、合成响应及获准的 usage 校准实际预算，包括思考模式开销。
- 各 .NET 包的传递依赖、发布体积和锁定的 SDK 版本禁用重试的效果待验证。选定版本后用发布构建测体积，用假传输验证单次调用只发送一次。

## 来源

- [DeepSeek Chat Completions API][chat]（2026-11-27）
- [DeepSeek 模型与价格][pricing]（2026-11-27）
- [DeepSeek 思考模式][thinking]（2026-11-27）
- [DeepSeek 上下文缓存][cache]（2026-11-27）
- [DeepSeek Terms of Use][deepseek-terms]（2026-11-27）
- [OpenAI Create chat completion][openai-chat]（2026-11-27）
- [OpenAI Structured Outputs][structured]（2026-11-27）
- [OpenAI .NET SDK README][sdk]（2026-11-27）
- [OpenAI .NET SDK 自动重试说明][sdk-retry]（2026-11-27）
- [Microsoft.Extensions.AI 文档][meai]（2026-11-27）
- [Microsoft.Extensions.AI.Abstractions NuGet 包][meai-nuget]（2026-11-27）
- [Semantic Kernel 仓库][sk]（2026-11-27）
- [Semantic Kernel Chat completion 文档][sk-chat]（2026-11-27）
- [.NET 许可证说明][dotnet]、[HttpClient.SendAsync 文档][http]（2026-11-27）
- `E:\watch\tmp\research\G03\synthetic-80.json`、`E:\watch\tmp\research\G03\reach.txt`（本组历史证据）
- [T08 旧项目翻译逻辑](T08-legacy-logic.md) 的 L01～L18。

[chat]: https://api-docs.deepseek.com/zh-cn/api/create-chat-completion
[pricing]: https://api-docs.deepseek.com/quick_start/pricing/
[thinking]: https://api-docs.deepseek.com/guides/thinking_mode/
[cache]: https://api-docs.deepseek.com/guides/kv_cache/
[deepseek-terms]: https://cdn.deepseek.com/policies/en-US/deepseek-terms-of-use.html
[openai-chat]: https://developers.openai.com/api/reference/resources/chat/subresources/completions/methods/create
[structured]: https://developers.openai.com/api/docs/guides/structured-outputs/
[sdk]: https://github.com/openai/openai-dotnet
[sdk-retry]: https://github.com/openai/openai-dotnet#automatically-retrying-errors
[meai]: https://learn.microsoft.com/en-us/dotnet/ai/microsoft-extensions-ai
[meai-nuget]: https://www.nuget.org/packages/Microsoft.Extensions.AI.Abstractions/
[sk]: https://github.com/microsoft/semantic-kernel
[sk-chat]: https://learn.microsoft.com/en-us/semantic-kernel/concepts/ai-services/chat-completion/
[dotnet]: https://dotnet.microsoft.com/platform/free
[http]: https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.sendasync
