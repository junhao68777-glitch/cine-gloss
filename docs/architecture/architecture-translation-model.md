# 架构：AI 翻译的模型配置

用途：模型配置（服务、地址、Key、模型名、思考强度）、从服务读取模型列表、翻译面板上的模型与思考强度选择；翻译流程其余部分见 [architecture-translation.md](architecture-translation.md)。
更新：2026-11-30，v1.0（从 architecture-translation.md v1.5 第 2 节移出，补模型列表和翻译面板的选择）。

## 1. 模型配置（TRN-01、TRN-20、TRN-21）

已实现（M4～M7）。

V1 只有一个模型配置（配置 ID `default`）。它包含：服务类型（`deepseek` 或 `openai-compatible`）、接口地址、Key（存在 `ISecretStore`，名称 `CineGloss/ai/default`，配置里不存）、模型名、上下文长度、最大输出 tokens、思考强度，以及首批条数、之后每批条数、前后上下文条数（[architecture-translation.md](architecture-translation.md) 第 4.1 节）。接口地址不是 http/https 绝对地址、模型名为空或读不到 Key 时视为未配置，“开始翻译”置灰，不发任何请求。

**DeepSeek 预设**（D11，2026-11-28 按官方文档核实）：

| 项 | 值 |
| --- | --- |
| 接口地址 | `https://api.deepseek.com` |
| 模型名 | `deepseek-flash`（官方说明即 DeepSeek V4.1 Flash；旧名 `deepseek-v4-flash` 由同一模型服务），可改成 `deepseek-v4-pro` 或任意自填名称 |
| 上下文长度 / 最大输出 | 1,000,000 / 393,216 tokens |
| 思考强度 | `none`（M4 T07 真实接口试验定稿） |

其他服务的思考强度默认是“跟随服务默认”。

**思考强度**：下拉框列出“跟随服务默认”和该服务接受的英文取值，选中的值原样作为 `reasoning_effort` 发送，不做映射：

- `deepseek`：`none`（关闭思考）、`low`、`high`、`max`；DeepSeek 不带该参数时默认开启思考，强度为 `high`；
- `openai-compatible`：`none`、`low`、`medium`、`high`；
- 选“跟随服务默认”时请求里不带 `reasoning_effort`；不使用 DeepSeek 的 `thinking` 对象。
- 服务返回“参数不支持”（HTTP 400 或 422，且错误信息提到该参数）时记为配置错误（[architecture-translation.md](architecture-translation.md) 第 7.1 节），界面提示改回“跟随服务默认”。

模型名建议和思考强度选项由 Presentation 的 `TranslationModelOptions` 统一提供，设置页和翻译面板共用。

## 2. 模型列表

- Core 定义 `IModelCatalog.ListModelsAsync(ModelProfile, CancellationToken) -> IReadOnlyList<string>`；Infrastructure 由 `HttpChatTransport` 实现，复用同一个 `HttpClient` 和 Key。
- 请求：`GET <接口地址>/models`（地址以 `/chat/completions` 结尾时先去掉这一段），`Authorization: Bearer <Key>`，15 秒超时。返回体取 `data[].id` 中非空的字符串，去重后按序号排序。
- 没有 Key 时不发请求，抛 `MissingKey`；网络、超时、HTTP 错误按翻译请求同样的分类抛 `ChatTransportException`；返回体不是 JSON 时记为 `InvalidStream`。
- 只在用户打开翻译面板的模型下拉框时请求；同一服务类型和接口地址只成功读取一次，失败时下次打开再试。读取失败不影响手动填写模型名。

## 3. 翻译面板的模型选择

- 翻译面板汇总卡片里有“模型”（可输入的下拉框）和“思考强度”两项，由 `TranslationModelChoice` 提供数据。它直接读写与设置页同一份 `TranslationSettings`，没有按视频的单独配置。
- 模型选项依次为：当前模型名、该服务的预设建议、从服务读到的列表，去重。输入空白的模型名不保存。
- 有任一翻译任务进行或排队时（`TranslationQueue.ActiveJobs` 非空）两项都锁定，提示“翻译进行中，停止后才能更换”；队列里的任务在开始时已固定自己的 `ModelProfile`，锁定是为了避免一集的译文来自两套配置，也避免界面上的缓存状态在翻译途中切换。
- 模型或思考强度变化后，播放页调用 `PlayerTranslations.Reload()` 重新解析缓存：缓存身份包含接口主机名和模型名、不含思考强度（[architecture-translation-cache.md](architecture-translation-cache.md) 第 1 节），所以换模型后已有译文立即显示为“来自旧配置”，只改思考强度不改变缓存状态。
- 播放页的键盘快捷键在焦点位于文本框时不处理，输入模型名的字母不会触发播放操作。
