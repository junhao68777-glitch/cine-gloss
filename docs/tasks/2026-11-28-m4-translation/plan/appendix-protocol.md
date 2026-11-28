# M4 计划附录：接口协议与夹具

用途：手写传输层（T01）、搜索服务（T10）用到的请求格式、流解析规则、错误分类、失败文案和 SSE 夹具清单；由 [plan.md](E:\watch\docs\tasks\2026-11-28-m4-translation\plan\plan.md) 引用。
更新：2026-11-28。

依据（2026-11-28 规划时只读核实）：

- DeepSeek 官方文档：Models & Pricing、Thinking Mode、Chat Completions API、Search API、Error Codes（`https://api-docs.deepseek.com/`）。标为“官方”。
- pi-mono `packages/ai/src/api/openai-completions.ts`、`openai-completions-reasoning.ts`、`utils/provider-retry.ts`（MIT，只参考处理了哪些情形，不复制代码）。标为“pi”。
- 旧项目 `E:\电影翻译\src\deepseek.mjs`、`src\format.mjs`、`src\translation.mjs`（只读参考）。标为“旧项目”。

两边不一致时以官方为准。执行时发现与本附录不符的服务行为，按 plan.md“执行授权”处理并记进 record.md。

## 1. 聊天请求

### 1.1 地址与请求头

- 地址：`BaseUrl` 去掉末尾的 `/`；已经以 `/chat/completions` 结尾时原样使用，否则追加 `/chat/completions`。DeepSeek 预设得到 `https://api.deepseek.com/chat/completions`（官方）。
- 请求头：`Authorization: Bearer <Key>`、`Content-Type: application/json`、`Accept: text/event-stream`。不发 `User-Agent` 以外的自定义头；`User-Agent` 为 `CineGloss/<程序集版本>`。
- Key 在每次请求时由 `ISecretStore.Read("CineGloss/ai/default")` 读取，读不到时不发请求，抛 `MissingKey`。

### 1.2 请求体

字段按下表顺序写入，值为 null 的不写：

| 字段 | 值 | 依据 |
| --- | --- | --- |
| `model` | `ModelProfile.Model` | 官方 |
| `messages` | `[{"role":"system","content":…},{"role":"user","content":…}]`；所有服务都用 `system`，不用 `developer` | 官方、pi（只有 OpenAI 自家接口用 `developer`） |
| `stream` | `true` | 官方 |
| `stream_options` | `{"include_usage":true}` | 官方 |
| `max_tokens` | `ChatRequest.MaxTokens`，只在 `Provider = DeepSeek` 时写 | 官方（1～393,216）、pi（DeepSeek 用 `max_tokens`） |
| `max_completion_tokens` | `ChatRequest.MaxTokens`，只在 `Provider = OpenAiCompatible` 时写 | pi（OpenAI 兼容接口默认用它） |
| `reasoning_effort` | `ModelProfile.ReasoningEffort` 原样写入；null（跟随服务默认）时不写 | 官方：`none` 关思考，`low`/`high`/`max` 开思考，默认 `high` |
| `response_format` | `{"type":"json_object"}`，只在 `ChatRequest.JsonObject` 为真且 `Provider = DeepSeek` 时写 | 官方 |

不写 `temperature`、`top_p`、`thinking`、`tools`、`user_id`。

### 1.3 修补请求

和普通请求相同，只是用户消息的 `items` 只放要补的条目：

- `context_before`：从第一个要补的条目往前数 `ContextCues` 条起，到最后一个要补的条目为止，其中不需要补的条目按序号顺序放入；
- `context_after`：最后一个要补的条目之后的 `ContextCues` 条。

## 2. 流解析

### 2.1 SSE 行

| 情形 | 处理 | 依据 |
| --- | --- | --- |
| 行尾 `\r\n` 或 `\n` | 去掉行尾的 `\r` 后按行处理 | 旧项目 |
| 一行被拆到两个网络包里 | 按 UTF-8 增量解码，缓冲到出现 `\n` 再处理 | 旧项目 |
| 以 `:` 开头的行（如 `: keep-alive`） | 忽略，但算作“收到数据”，会重置空闲计时 | SSE 规范、旧项目 |
| `data:` 后有或没有一个空格 | 去掉 `data:` 和紧跟的一个空格 | 旧项目 |
| 一个事件有多行 `data:` | 用 `\n` 连接 | SSE 规范 |
| 空行 | 结束当前事件并处理 | SSE 规范 |
| `event:`、`id:`、`retry:` 行 | 忽略 | — |
| `data: [DONE]` | 结束流 | 官方 |
| 连接已结束但缓冲里还有一个没以空行结尾的事件 | 照常处理它 | 旧项目 |

### 2.2 事件 JSON

| 情形 | 处理 | 依据 |
| --- | --- | --- |
| JSON 解析失败 | 抛 `InvalidStream` | 旧项目 |
| 顶层有 `error` 对象 | 按第 3 节分类：`error.code` 或 `error.status` 是 400～599 的整数时按 HTTP 状态处理，否则为 `ServerError` | pi |
| `choices[0].delta.content` 是非空字符串 | 产出 `ChatStreamUpdate.Content` | 官方 |
| `choices[0].delta` 里的 `reasoning_content`、`reasoning`、`reasoning_text`，取第一个非空字符串 | 产出 `ChatStreamUpdate.Reasoning(字符数)`；不保存、不记录思考原文 | 官方、pi |
| `choices[0].finish_reason` 非空 | 记下，最后一次为准 | 官方 |
| 顶层 `usage` 非空；或者没有顶层 `usage` 但 `choices[0].usage` 非空 | 记下，最后一次为准 | 官方（统计随最后一个内容块到达）、pi（Moonshot 放在 `choices[0].usage`） |
| `choices` 为空数组或缺失 | 只处理 `usage`、`error` | pi |
| 其他字段（`server_tool_event`、`annotations`、`title`、`refusal` 等） | 忽略 | 官方 |

### 2.3 流结束

- 收到 `[DONE]`，或者连接正常结束：如果记到过 `finish_reason`，产出一次 `ChatStreamUpdate.Completed(结束原因, 原始字符串, usage)`；否则抛 `InvalidStream`（pi：没有 `finish_reason` 的流视为出错）。
- 没有 `[DONE]` 但已有 `finish_reason` 时照常完成（官方示例总以 `[DONE]` 结尾，但不依赖它）。

### 2.4 结束原因

| `finish_reason` | `ChatFinish` | 批次处理（plan.md“规格依据”的失败分类） |
| --- | --- | --- |
| `stop` | `Stop` | 正文是空白时整批重试（官方：JSON 模式下无法识别的内容会被换成空格），否则解析校验 |
| `length` | `Length` | 截断：对半拆分 |
| `content_filter` | `ContentFilter` | 这一批直接失败 |
| `tool_calls`、`function_call` | `ToolCalls` | 这一批直接失败 |
| `insufficient_system_resource` | `InsufficientResource` | 整批重试 |
| `aborted` | `Aborted` | 整批重试 |
| 其他 | `Unknown` | 这一批直接失败，记下原始字符串 |

### 2.5 usage 映射

| `ChatUsage` | 取值（按顺序取第一个存在的） | 依据 |
| --- | --- | --- |
| `PromptTokens` | `prompt_tokens` | 官方 |
| `CompletionTokens` | `completion_tokens`（已含思考） | 官方、pi |
| `ReasoningTokens` | `completion_tokens_details.reasoning_tokens`、`reasoning_tokens`；都没有时为 null（显示“未提供”） | 官方、pi |
| `CacheHitTokens` | `prompt_cache_hit_tokens`、`prompt_tokens_details.cached_tokens`、`cached_tokens`；都没有时为 null | 官方、pi |
| `CacheMissTokens` | `prompt_cache_miss_tokens`；没有时为 null | 官方 |

没有任何 `usage` 时 `Completed.Usage` 为 null（显示“未提供”）。

### 2.6 限制

- 连接超时 30 秒（`SocketsHttpHandler.ConnectTimeout`）；`HttpClient.Timeout` 设为无限。
- 空闲超时 90 秒：从发出请求起，任何 90 秒内没有收到响应头或任何字节时取消并抛 `Timeout`（旧项目：空闲超时）。
- 响应体上限 32 MiB（含思考内容），超过抛 `ResponseTooLarge`（旧项目：响应大小上限）。
- 非 2xx 响应只读前 4 KiB 用于分类，读后丢弃，不进日志、异常消息和界面。

## 3. 错误分类

`ChatTransportException.Kind` 由下表决定；`Retry-After` 只在 429 和 503 上读取。

| 情形 | `ChatErrorKind` | 批次处理 | 依据 |
| --- | --- | --- | --- |
| `HttpRequestException`、`IOException`、连接重置 | `Network` | 整批重试 | — |
| 空闲超时，HTTP 408 | `Timeout` | 整批重试 | 官方 408 |
| 429 | `RateLimited` | 整批重试；等待时间优先用 `Retry-After` | 官方 |
| 500、502、503、504 及其他 5xx | `ServerError` | 整批重试 | 官方 |
| 401 | `Unauthorized` | 配置错误 | 官方 |
| 403 | `Forbidden` | 配置错误 | — |
| 402 | `InsufficientBalance` | 配置错误（提示充值） | 官方 |
| 404；或 400、422 且错误信息含 `model` | `ModelNotFound` | 配置错误 | — |
| 400、422 且错误信息含 `reasoning_effort`、`max_completion_tokens`、`max_tokens`、`response_format`、`stream_options` 之一 | `UnsupportedParameter` | 配置错误，提示改回“跟随服务默认”或换服务类型 | 架构第 2 节 |
| 其他 400、422 | `BadRequest` | 这一批直接失败 | 官方 |
| 413、其他 4xx | `BadRequest` | 这一批直接失败 | — |
| 流格式错误、缺少 `finish_reason` | `InvalidStream` | 整批重试 | 旧项目、pi |
| 超过响应上限 | `ResponseTooLarge` | 这一批直接失败 | 旧项目 |
| 读不到 Key | `MissingKey` | 配置错误 | — |

错误信息匹配用不区分大小写的子串匹配；`model` 只在不匹配参数名时才判为 `ModelNotFound`。

**`Retry-After`**（pi）：先读 `retry-after-ms`（毫秒，小数），再读 `retry-after`（秒数或 HTTP 日期）。得到的等待时间超过 60 秒时，不再等待，这一批记为失败，原因写“服务要求等待 n 秒后再试”。

## 4. 测试连接

- 请求：附录 [appendix-prompt.md](E:\watch\docs\tasks\2026-11-28-m4-translation\plan\appendix-prompt.md) 第 4 节的消息，`JsonObject = false`，`MaxTokens = min(最大输出, 思考预留 + 64)`，思考强度用当前配置。
- 成功：流正常完成，结束原因为 `Stop` 或 `Length`。显示 `连接成功：<模型名>，<毫秒> ms`。
- 失败：显示 `连接失败：` 加第 5 节的文案。

## 5. 失败文案

界面（批次失败记录、测试连接、配置错误横幅）只显示下列文字和条目序号，不显示原文、响应正文和服务端错误信息。

| 情形 | 文案 |
| --- | --- |
| `Network` | `请求失败：网络错误` |
| `Timeout` | `请求失败：超过 90 秒没有收到数据` |
| `RateLimited` | `请求失败：HTTP 429 请求过多` |
| `ServerError` | `请求失败：HTTP <状态码> 服务端错误` |
| `Unauthorized` | `配置错误：API Key 无效（HTTP 401）` |
| `Forbidden` | `配置错误：没有访问权限（HTTP 403）` |
| `InsufficientBalance` | `配置错误：账户余额不足（HTTP 402）` |
| `ModelNotFound` | `配置错误：模型不存在，请检查模型名` |
| `UnsupportedParameter` | `配置错误：服务不支持当前的思考强度或参数，请把思考强度改回“跟随服务默认”` |
| `BadRequest` | `请求失败：HTTP <状态码> 请求被拒绝` |
| `InvalidStream` | `请求失败：响应格式不正确` |
| `ResponseTooLarge` | `请求失败：响应超过 32 MB` |
| `MissingKey` | `配置错误：还没有填写 API Key` |
| 截断 | `输出被截断，已拆成两小批重试` |
| 拆到 1 条仍截断 | `输出被截断：单条也超过了最大输出` |
| 无法解析 | `校验失败：响应不是有效的 JSON` |
| 正文为空 | `校验失败：响应为空` |
| 部分条目缺失或不合格 | `校验失败：应为 <n> 条，合格 <m> 条（第 <序号>、<序号> 条<原因>）`，原因取 `缺失`、`重复`、`译文为空`、`样式标记不一致`、`换行不一致`、`释义格式错误`，最多列 5 个序号，多出的写“等 <k> 条” |
| `ContentFilter` | `请求失败：内容被服务过滤` |
| `ToolCalls` | `请求失败：模型返回了工具调用` |
| `Unknown` | `请求失败：未知的结束原因 <原始字符串>`（原始字符串最长 40 字符，只保留 ASCII 字母、数字和 `_`） |
| `Retry-After` 过长 | `请求失败：服务要求等待 <n> 秒后再试` |

条目序号对用户显示为 `Cue.Index + 1`。

## 6. 搜索接口（T10）

- `POST https://api.deepseek.com/v1/tools/search`，认证同第 1.1 节，用同一个 Key（官方）。
- 请求体：`{"query": <1～128 字符>, "count": <maxResults>, "need_content": false}`。查询超过 128 字符时截断到 128。
- 响应：`results[]` 的 `title`、`url`、`summary` 映射为 `SearchHit(Title, Url, Snippet = summary)`；`results` 为空时返回空列表。
- 错误按第 3 节分类；剧集背景准备把任何搜索失败都当作“没有搜索结果”继续生成，并记日志。
- 空闲超时、响应上限同第 2.6 节；响应体上限改为 1 MiB。

## 7. SSE 夹具

放在 `source/tests/CineGloss.Infrastructure.Tests/Translation/Fixtures/`，作为测试项目的 `None` 项复制到输出目录。夹具都是手写的合成数据，不含真实字幕。每个夹具一个 `.sse` 文件（原样字节，行尾 `\n`），由 `HttpChatTransportTests` 的同名测试回放。

| 夹具 | 内容 | 期望 |
| --- | --- | --- |
| `basic.sse` | 官方示例形状：角色块、3 个内容块、最后一块带 `finish_reason: stop` 和 `usage`、`[DONE]` | 3 个 `Content` 拼成完整 JSON，`Completed(Stop)`，usage 五项都有 |
| `reasoning.sse` | 先 4 个 `reasoning_content` 块，再内容块；usage 含 `completion_tokens_details.reasoning_tokens` | `Reasoning` 字符数之和正确，`ReasoningTokens` 有值，`Content` 不含思考文字 |
| `keepalive-crlf.sse` | `: keep-alive` 注释行、`\r\n` 行尾、`data:` 后没有空格 | 结果与 `basic.sse` 相同 |
| `split-utf8.sse` | 内容含中文；测试用每次只返回 1 字节的流读取 | 中文完整，没有替换字符 |
| `length.sse` | `finish_reason: length` | `Completed(Length)` |
| `no-finish.sse` | 内容块后直接 `[DONE]`，没有 `finish_reason` | 抛 `InvalidStream` |
| `no-done.sse` | 有 `finish_reason` 但没有 `[DONE]` 就结束 | `Completed(Stop)` |
| `no-usage.sse` | 没有任何 `usage` | `Completed.Usage` 为 null |
| `choice-usage.sse` | 没有顶层 `usage`，`choices[0].usage` 有值 | usage 取自 `choices[0]` |
| `cache-details.sse` | 没有 `prompt_cache_hit_tokens`，有 `prompt_tokens_details.cached_tokens` | `CacheHitTokens` 取 `cached_tokens`，`CacheMissTokens` 为 null |
| `midstream-error.sse` | 一个内容块后来一个 `{"error":{"code":503,"message":"overloaded"}}` | 抛 `ServerError`，状态码 503 |
| `bad-json.sse` | 一个事件的 `data` 不是 JSON | 抛 `InvalidStream` |
| `content-filter.sse` | `finish_reason: content_filter` | `Completed(ContentFilter)` |
| `unknown-finish.sse` | `finish_reason: weird_reason` | `Completed(Unknown, "weird_reason")` |
| `empty-choices.sse` | 先一个 `choices: []` 只带 usage 的块，再正常内容 | 不报错，结果正常 |

非 SSE 情形用假 `HttpMessageHandler` 直接构造响应：HTTP 401、402、403、404、400（含 `reasoning_effort`）、400（含 `model`）、422（其他）、429（`Retry-After: 7`）、429（`retry-after-ms: 1500`）、429（`Retry-After: 120`）、503、连接异常、空闲超时（假处理器在 `ct` 取消前不返回字节，测试用 1 秒的空闲超时构造传输层）、超过上限的响应（测试用 1 KiB 上限构造）。
