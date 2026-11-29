# M4 翻译实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 在播放页手动开始翻译后，用用户配置的 AI 接口（默认 DeepSeek）把整条英文字幕轨分批翻成简体中文，并顺带生成本句释义；结果逐条校验后缓存，支持继续、停止、重试、重新翻译和后台排队；双语、只显示译文、单句译文和查词卡片的“本句中”接上真实译文；剧集背景与人名对照表整部剧共用；能导出双语 SRT、ASS。设置页加“AI 翻译”组，Key 存进 Windows 凭据管理器。

**架构：** Core 的 `CineGloss.Core.Translation` 是纯逻辑：批次规划、请求构造、响应校验与换行修复、释义过滤、缓存身份与显示规则、单批重试与拆分（`BatchRunner`）、全局队列（`TranslationQueue`），只依赖 `IChatTransport`、`ITranslationStore`、`ISecretStore`、`IDelay` 等接口。`CineGloss.Core.SeriesContext` 准备剧集背景，`CineGloss.Core.Library` 的 `FileNameIdentifier` 给出 `series_key`。Infrastructure 用手写的 `HttpClient` + SSE 解析实现 `HttpChatTransport` 和 `DeepSeekSearchProvider`，用 SQLite 实现翻译缓存和剧集背景存储。Presentation 的 `PlayerTranslations`、`TranslationPanelViewModel` 等只订阅队列事件、读快照。App.Windows 实现 `CredentialSecretStore`，加翻译面板、设置组、标题栏任务标记和导出对话框。

**技术栈：** .NET SDK 10.0.404；WinUI 3 `Microsoft.WindowsAppSDK` 1.8.260921001；`Microsoft.Data.Sqlite` 10.0.15；`CommunityToolkit.Mvvm` 8.4.2；`Microsoft.Extensions.DependencyInjection` 10.0.15；`Microsoft.Windows.CsWin32` 0.3.371（凭据 API）；HTTP 用 BCL 的 `HttpClient`/`SocketsHttpHandler`，JSON 用 `System.Text.Json`；测试 `xunit.v3` 4.0.3。**M4 不新增 NuGet 包。** 外部接口：DeepSeek Chat Completions 与 Search API（2026-11-28 核实，见协议附录）。

**规格：**

- 翻译规则：`E:\watch\docs\architecture\architecture-translation.md`（v1.3，本计划规划时改写，见“规划时改动的文档”）；
- 界面：`E:\watch\docs\product-design\product-design-player.md` 第 2.1、3、4、5 节，`E:\watch\docs\product-design\product-design.md` 第 3.4 节 UX-BRW-08、UX-BRW-09 和第 4 节“AI 翻译”“字幕”组；原型 `E:\watch\docs\product-design\prototypes\translate.html`；
- 需求：`E:\watch\docs\requirements.md` SUB-02、SUB-07、TRN-01～11、TRN-13、TRN-14、TRN-16～21、DIC-07；
- 识别规则：`E:\watch\docs\architecture\architecture-player.md` 6.2；
- 本计划“规格依据”节记录会话中定下、规格里没写的决定。

**计划形式：** 单文件计划，带两份附录（只放参考资料）：

- `E:\watch\docs\tasks\2026-11-28-m4-translation\plan\appendix-protocol.md`：请求格式、流解析、错误分类、失败文案、SSE 夹具；
- `E:\watch\docs\tasks\2026-11-28-m4-translation\plan\appendix-prompt.md`：提示词全文 v1。

**执行方式：** 当前会话串行执行（默认）。任务之间有先后依赖：后一个任务都用到前一个任务的接口，且多个任务改同一批公共文件（`AppServices.cs`、`AppSettings.cs`、迁移序号、`PlayerSubtitles.cs`、`PlayerPage`）；每个任务的 PR 合并后才开始下一个。T07 需要用户事先在设置里填好 DeepSeek Key；T12 需要用户的检查结果。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-28-m4-translation\plan\plan.md`

**创建时间：** 2026-11-28 22:10（UTC+08:00）

**计划状态：** 已完成（2026-11-29，最终 SHA 5516147）

## 规格依据

### 会话中定下的决定（2026-11-28）

1. **文件名识别提前到 M4**：`FileNameIdentifier` 的 4 条规则（architecture-player 6.2）和 `media_item` 的识别字段、`series_key` 放进 `m4/series-context`（T10）。M6 的 `m6/identify` 只剩 `IMediaIdentifier` 链和把识别结果接进媒体库，roadmap 已改。
2. **传输层手写**：用 `HttpClient` + 自写 SSE 解析实现 `IChatTransport`，不引入 OpenAI .NET SDK。架构第 1 节和 D10 的说法已改写。
3. **真实接口提前试验**：队列（T06）做完、界面（T08）开始前，用用户的 Key 在真实片源上试验（T07），据此定下 `q_out`、思考预留、释义上限和 DeepSeek 预设的默认思考强度。费用不是问题。M4 收尾（T12）再用界面完整翻译两集。
4. **提示词先审后实现**：提示词全文在 appendix-prompt.md，随计划交用户审阅；用户说“按计划执行”即认可这份 v1。T07 试验后可以修改，T08 开始前定稿为 `PromptVersion = 1`；之后再改就把版本号加 1。
5. **范围默认**：
   - 只做一套模型配置，数据带配置 ID `default`；
   - 首批条数、之后每批条数、上下文条数放在“AI 翻译”组的折叠“高级”区；
   - 服务类型是 DeepSeek 时，联网搜索复用同一个 DeepSeek Key，不单独填 Key，其他服务类型不提供搜索；
   - 翻译状态标签 M4 只做最近观看列表和标题栏任务标记，海报、继续观看、详情页随 M6；
   - 计划拆成 plan.md 加两份附录。
6. **默认模型 DeepSeek V4.1 Flash，API 模型名为 `deepseek-flash`**：用户要求“默认 deepseek-v4.1-flash”。官方定价页写明 `deepseek-flash` 对应 DeepSeek-V4.1-Flash-1017，旧名 `deepseek-v4-flash` 仍可用但由同一模型服务；Chat Completions 的 `model` 只接受 `deepseek-flash`、`deepseek-v4-pro`。所以预设填 `deepseek-flash`，界面在模型名旁注明“DeepSeek V4.1 Flash”。
7. **思考强度不做映射**：下拉框直接列服务接受的英文值，原样作为 `reasoning_effort` 发出；“跟随服务默认”时不带这个参数，不用 `thinking` 对象。DeepSeek：`none`、`low`、`high`、`max`；兼容 OpenAI 的接口：`none`、`low`、`medium`、`high`。
8. **参考开源实现**：传输层的边界情况参考 pi-mono 的 OpenAI 兼容层整理成夹具（协议附录第 7 节），不复制代码；与 DeepSeek 官方文档不一致时以官方为准。

### 规划时补定的细节（规格没写，按此执行）

| 项 | 决定 |
| --- | --- |
| 设置结构 | `settings.json` 加 `translation` 组（`TranslationSettings`，见“共享接口”），默认值：`provider=deepSeek`、`baseUrl=https://api.deepseek.com`、`model=deepseek-flash`、`contextTokens=1000000`、`maxOutputTokens=393216`、`reasoningEffort="low"`（T07 后可能改）、`firstBatchSize=40`、`batchSize=150`、`contextCues=10`、`webSearch=false`、`webSearchConsented=false`。`subtitle` 组加 `showTranslationOnManualPause=false`（UX-SUB-11） |
| 设置校正 | `JsonSettingsStore.Normalize`：`reasoningEffort` 不在该服务的取值表里时改为 null；`firstBatchSize` 限 10～150，`batchSize` 限 20～400，`contextCues` 限 0～30，`contextTokens` 至少 4096，`maxOutputTokens` 限 256～`contextTokens`，超出的取最近的边界；`baseUrl` 去掉首尾空白 |
| “已配置” | `ModelProfile.TryCreate(settings)` 非 null（`baseUrl` 是绝对 http/https 地址，`model` 非空白）且 `ISecretStore.Read("CineGloss/ai/default")` 非空。未配置时“开始翻译”置灰并显示 UX-TRN-05 的提示，不发请求（TRN-01） |
| Key | 只有一个凭据：`TargetName = CineGloss/ai/default`，`CRED_TYPE_GENERIC`、`CRED_PERSIST_LOCAL_MACHINE`，`UserName = CineGloss`，Key 以 UTF-8 字节存入 `CredentialBlob`。搜索复用它 |
| 设置页“AI 翻译”组 | 左栏在“查词”后加“AI 翻译”。组内从上到下：①`服务` ComboBox（`DeepSeek`、`兼容 OpenAI 的接口`），切到 DeepSeek 时把地址、模型名、上下文长度、最大输出、思考强度填成预设；切到兼容接口时只把思考强度改成“跟随服务默认”；②`接口地址` TextBox，失去焦点时保存，不是 http/https 地址时在下方显示 `请填写以 http:// 或 https:// 开头的完整地址` 且不保存；③`API Key` PasswordBox + `保存` 按钮 + 状态文字 `已配置` / `未配置` + `清除` 按钮，保存后清空输入框，不回显（UX-SET-01）；④`模型名` 可编辑 ComboBox，DeepSeek 时候选 `deepseek-flash`、`deepseek-v4-pro`，下方说明 `deepseek-flash 即 DeepSeek V4.1 Flash`；⑤`上下文长度（tokens）`、`最大输出（tokens）` 两个 NumberBox；⑥`思考强度` ComboBox：`跟随服务默认` 加该服务的英文取值，说明 `“跟随服务默认”不发送该参数；DeepSeek 默认按 high 思考`；⑦`测试连接` 按钮和结果文字；⑧`联网搜索剧集资料` ToggleSwitch，只在 DeepSeek 时可用，说明 `用 DeepSeek 搜索查官方中文译名，使用同一个 Key；首次搜索前会询问`（T10 加）；⑨`高级` Expander：`第一批条数`、`之后每批最多条数`、`每批前后各带上下文条数` 三个 NumberBox |
| 思考预留 | `none` 0；`low` 4,096；`medium`、`high` 16,384；`max` 32,768；跟随服务默认 16,384。初始值，T07 按实测调整 |
| `max_tokens` 字段 | DeepSeek 写 `max_tokens`，兼容接口写 `max_completion_tokens`；`response_format` 只对 DeepSeek 写（协议附录 1.2） |
| 无字母条目直通 | `Cue.Text` 去掉样式标记后不含 ASCII 字母的条目（空白、纯标点、音乐符号、纯数字）不发给模型，直接以原文作译文、释义为空写进结果，算作合格。规划批次时跳过它们 |
| 未收录词 | 对每条 `CueText.Segment(CueText.ForDisplay(text))` 调 `ILexicon.Analyze`，取 `Lookup == null` 的单元原文，按出现顺序去重（不区分大小写），最多 8 个，写进 `unlisted`。没有词典时不写 |
| 批次编号与行 | 计划时把整轨按条目序号分成连续的行：已有合格结果（含直通）的连续区段各成一行，状态“缓存”；缺失区段按规划规则切成批次。所有行按条目顺序从 1 编号，显示为 `#n`。拆分出的小批在原编号后加 `a`、`b`，再拆继续加（`20a` → `20aa`、`20ab`） |
| 规划起点 | 从播放位置所在条目（`CueTimeline.ReferenceIndex(position)`，没有时为 0）所在的缺失区段开始；该条目已合格时从它之后第一个缺失条目开始。首批是从这个起点开始的第一批，用首批上限 |
| q_in 与固定输入 | `q_in` = 条目英文字符数 ÷ 4（向上取整）+ 10；固定输入 = （系统消息 + 背景 + 对照表 JSON 的字符数）÷ 4 + 64；上下文条目输入 = 前后上下文条目 `q_in` 之和；上下文长度限制里的“最大输出预留”取按最大输出限制算出的 `max_tokens` |
| q_out 自适应 | 每个队列实例按 `cache` 指纹分别记录：拿到真实 usage 的批次，`(completion_tokens − reasoning_tokens) ÷ 本批核心条数` 的累计平均值 × 1.2 代替 `q_out`；没有 usage 或 reasoning 未提供时，按 `completion_tokens` 计。只影响之后规划的批次 |
| 配置错误 | 某批遇到配置错误（401、402、403、模型不存在、参数不支持、读不到 Key）时：这一批失败，任务立即停止（在途请求取消，未发出的不再发），状态为“已停止：配置错误”，面板顶部黄色横幅显示失败文案和“去设置”。其他失败按架构 7.1 只影响这一批 |
| 重试计数 | 每批首次请求之外最多 3 次：整批重试和修补请求合计。整批重试前等待 2、4、8 秒（第 1、2、3 次重试）乘以 `0.8 + 0.4 × random`；有 `Retry-After` 时按它等待，超过 60 秒则这一批失败。修补请求不等待。拆分出的小批重新计数 |
| 修补与截断 | 修补请求的响应同样校验；修补请求被截断时把要补的条目当作一个新批次对半拆分 |
| 事件与快照 | 队列在后台线程发出 `TranslationChanged` 事件（种类与批次编号）；界面收到后读取 `TranslationQueue.Snapshot(mediaId)` 这类不可变快照，不读数据库。架构第 9 节已改写为“事件 + 快照” |
| 视频与译文的关联 | 新表 `media_translation(media_id, track_id, source_hash)`：开始翻译时写入（覆盖）。最近观看等页面按它查翻译状态 |
| “翻译中…” | 该视频在队列里处于排队、准备背景或翻译中，且这一条还没有合格结果时显示“翻译中…”；否则显示“未翻译” |
| 单句译文 | UX-SUB-06～11：只在“只显示原文”模式下可用；T、控制栏外的“译”按钮触发；`LineTranslationReveal` 记下当前句序号，当前句变化时清除（暂停期间不变）；设置打开时，手动暂停（空格、播放按钮）后自动显示，查词引起的暂停不触发，恢复播放后保留到这一句结束。其他模式下触发提示 `当前模式已显示译文` |
| “本句中”匹配 | 一条释义的 `term` 用 `CueText.Segment` 分词并转小写。单词项匹配某单元：等于单元原文小写，或等于单元词条的原形，或二者经 `ILexicon.Lookup` 得到同一原形。多词项优先匹配短语框（词序与该短语在句中的原文词序相同，或与短语词条相同）；单元没有单词项时，句中连续出现且覆盖该单元的多词项也显示在“本句中”框，写成 `<term>：<meaning>` |
| 卡片“本句中”规则 | 句子未翻译：照旧显示“翻译这一句后生成”。已翻译：有匹配的释义时显示释义（蓝色框）；没有时，未收录词显示 `没有生成这个词的本句释义`（灰色框），其他非基础词不显示这个框；短语框已翻译但没有匹配时去掉“本句中：”一行。卡片有释义内容时自动暂停。T10 起：未收录词没有释义但在锁定的对照表里时，显示对照表译名 |
| 导出 | SRT：每条 `原文\n译文`，原文用 `Cue.Text`；没有译文的条目只写原文。ASS：生成固定的 `[Script Info]`（`PlayResX: 1920`、`PlayResY: 1080`）和 `[V4+ Styles]`（`Default`：Microsoft YaHei, 64；`CG-Translation`：Microsoft YaHei, 52），原轨是 ASS 时每条事件沿用 `RawAss` 的字段，在文本末尾追加 `\N{\rCG-Translation}<译文>`；原轨不是 ASS 时用 `Default` 样式和 `Cue.Text`（换行写成 `\N`）。译文里的 `{`、`}` 换成全角 `｛`、`｝`。文件 UTF-8 带 BOM。默认文件名 `<视频文件名去扩展名>.zh-en.srt` / `.zh-en.ass` |
| `series_key` | 电视剧：`tv:` + 规范化剧名；只有出现在季集标记之前的年份才算进剧名（`Show.2005.S01E01` → `tv:show 2005`），季集标记之后的年份是播出年份，不进键。电影：`movie:` + 规范化片名 + 空格 + 年份（有时）。规范化：小写，标点和多个空格换成一个空格，去首尾空白。识别失败的文件没有 `series_key`，不准备背景 |
| 搜索查询词 | 背景准备时发 2～3 个查询，每个最多 5 条结果：`<剧名> <年份> 中文译名`、`<剧名> 角色 中文名`；有季号时再加 `<剧名> 第<季号>季 中文`（没有年份时省略年份）。只发剧名、年份、季号（D13） |
| 首次搜索确认 | 点“开始 / 继续翻译”或“重新翻译”时，若会新建修订、该 `series_key` 还没有可用背景、DeepSeek 搜索已打开且尚未同意，先弹框：标题 `联网搜索剧集资料`，正文 `将向 DeepSeek 搜索服务发送：剧名“<剧名>”、年份“<年份或“无”>”、季号“<季号或“无”>”，用来查找官方中文译名。不会发送字幕内容和文件路径。`，按钮 `允许并记住`（写 `webSearchConsented=true` 后开始）、`这次不搜索`（本次不搜索，照常开始）。关闭对话框等于“这次不搜索” |
| 背景请求 | `JsonObject=true`；`max_tokens = min(最大输出, 8192 + 思考预留)`；60 秒限时含搜索。解析失败、超时、配置错误都记为“失败，已跳过”并写一行 `status=failed` 的 `series_context`。`background` 超过 600 字截断，`glossary` 最多保留 150 项，`source`、`target` 为空的项丢弃。背景请求的 usage 计入该任务的 token 合计 |
| 播放进度条着色 | 进度条下方 3 px 高的条带：已合格的条目区间绿色 `#B33CCF7F`，请求中或重试中的批次蓝色 `#4C7DFF`，失败批次红色 `#FF6B6B`，其余透明；只在该视频有翻译结果或任务时显示。按行的首条开始时间和末条结束时间换算位置 |
| 标题栏任务标记 | 外壳标题栏右侧（窗口按钮左边）有任务时显示 `● 翻译中 <n>`（n 为排队、准备和翻译中的任务数），没有时隐藏。点开 Flyout：每个任务一行“视频名、状态（`翻译中 第 <x> / <y> 批`、`正在准备剧集背景`、`排队中`）、进度条”；点一行用 `PlaybackLauncher.Prepare(媒体路径)` 打开该视频，播放页打开右侧面板的“翻译过程”页 |
| 关闭软件 | `TranslationQueue` 实现 `IDisposable`，随 `AppServices.Dispose` 取消全部请求，不保存队列（TRN-19） |
| 日志白名单（新增） | `translation.job media=<媒体ID> state=<状态> done=<n> total=<n>`；`translation.request batch=<编号> attempt=<n> kind=<full\|repair> cues=<n> est_in=<n> est_out=<n> max_tokens=<n> service=<deepseek\|openai-compatible>`；`translation.response batch=<编号> attempt=<n> status=<HTTP状态> finish=<结束原因> ms=<n> in=<n\|na> out=<n\|na> reasoning=<n\|na> cache_hit=<n\|na>`；`translation.failure batch=<编号> attempt=<n> kind=<分类> missing=<n> invalid=<n>`；`series.context key=<series_key 的 SHA-256 前 8 位> status=<ready\|failed\|reused> ms=<n> searches=<n> entries=<n>`；`search.request status=<HTTP状态\|error> ms=<n> results=<n>`。不写 Key、URL 路径以外的地址参数、请求和响应正文、字幕文字、剧名 |
| 试验与决策（T07） | 见 T07“目标与验收” |

### 规划时核实的事实（2026-11-28）

- **DeepSeek 官方文档**（协议附录列出出处）：
  - 模型：`deepseek-flash`（DeepSeek-V4.1-Flash-1017）、`deepseek-v4-pro`（DeepSeek-V4-Pro-0813）；上下文 1M，最大输出 384K（393,216）；都支持 JSON 输出；Flash 并发上限 2500，Pro 500。
  - 思考：默认开启，强度 `high`；`reasoning_effort` 取 `none`/`low`/`high`/`max`，兼容地接受 `minimal`（→ low）、`medium`/`xhigh`（→ high）；`thinking` 对象优先于 `reasoning_effort`。不设 `max_tokens` 时默认非思考 8K、思考 64K、`max` 128K。思考内容在 `reasoning_content`。
  - `finish_reason`：`stop`、`length`、`content_filter`、`tool_calls`、`insufficient_system_resource`、`aborted`。usage 随最后一个内容块到达，含 `prompt_cache_hit_tokens`、`prompt_cache_miss_tokens`、`completion_tokens_details.reasoning_tokens`。JSON 模式下无法识别为 JSON 的内容会被换成空格。
  - 错误码：400、401、402（余额不足）、422（参数无效）、429、500、503；搜索接口 `POST /v1/tools/search`，`query` 1～128 字符，`count` 1～50，结果含 `title`、`url`、`snippet`（100～200 字）、`summary`（600～800 字）。
  - 价格（每 1M tokens，闲时 / 忙时）：Flash 输入未命中 $0.15 / $0.3、命中 $0.003 / $0.006、输出 $0.6 / $1.2；Pro 输入未命中 $0.66 / $1.32、输出 $1.98 / $3.96；搜索 $0.75 / 千次。忙时为周一至周五 UTC 01:00–04:00、06:00–10:00。
- **pi-mono**：DeepSeek 走 OpenAI 兼容层，用 `max_tokens`；其他兼容接口用 `max_completion_tokens`；思考字段依次查 `reasoning_content`、`reasoning`、`reasoning_text`；usage 可能在 `choices[0].usage`；缓存命中依次查 `prompt_tokens_details.cached_tokens`、`prompt_cache_hit_tokens`、`cached_tokens`；没有 `finish_reason` 的流视为出错；`Retry-After` 先读 `retry-after-ms` 再读 `retry-after`（秒数或日期）。
- **旧项目**（`E:\电影翻译`，未读 `private/`、`data/`）：英文系统提示词；SSE 读取按 `\n` 切行、去 `\r`、`data:` 后去空白、缺 `[DONE]` 报错；空闲超时与响应上限；换行修复：多出的换行在两侧都是拉丁字母或数字时换成空格，缺少的换行按原文各行长度比例在词边界处插入，含样式标记、说话人破折号、音乐符号的不修。
- **现有代码**（main `67ae850`，工作区干净）：
  - 迁移脚本 `0001`～`0004`，`SqliteMigrator` 要求版本号连续；`SqliteDatabase.OpenConnection` 打开外键。
  - `AppSettings` 有 `Playback`、`Subtitle`、`Lookup` 三组；`JsonSettingsStore.Normalize` 对缺失的组补默认值。`SettingsViewModel` 128 行，设置页左栏 3 个按钮，每组一个 `StackPanel`。
  - `Cue(Index, Start, End, Text, RawAss)`；ASS 的 `Text` 由 `AssText.ToPlainText` 去掉全部 `{…}` 覆盖标签，所以 ASS 条目不含 `{\i1}`；SRT 条目可能含 `<i>`。`CueText.ForDisplay` 去掉 `<…>` 和 `{…}`。
  - `SubtitleLinePresenter.Present(cue, mode, translation, isTranslating)` 已有双语、只显示译文、未翻译提示的分支，目前调用处一律传 `null, false`。`SubtitleLine` 有 `Translation`、`TranslationUsesOriginalSize`、`StatusText`、`ShowFallbackTag`。
  - `PlayerSubtitles` 501 行、`PlayerPage.xaml.cs` 720 行；翻译相关状态放进新类，不堆进这两个文件。
  - `LookupCardBuilder.Build(cueIndex, analysis, unitIndex)` 的“本句中”一律是待生成；`PhraseBox.ContextText` 是非空字符串；`PausesPlayback` = 有词条或有短语。
  - `SubtitleListPanel.xaml` 已有“字幕列表”“翻译过程”两个标签页，翻译页是占位 `TranslationPlaceholder`（“尚未接入翻译”）。
  - `InputAction.ShowLineTranslation` 已绑定键盘 T，`PlayerViewModel.Handle` 还没有处理它。
  - `PlayerSession(MediaId, Title, Source, StartAt)`；`PageNavigator.Play(session)`；`PlaybackLauncher.Prepare(path)`。
  - `LexiconHandle` 持有可空的 `ILexicon`；没有 `dict.db` 时为 null。
  - `NativeMethods.txt` 只有 DXGI 和窗口子类化的 API。
  - 测试：`tests/Shared/` 下的文件编译进所有测试项目（`LexiconFixture`、`TestPaths`）；Infrastructure.Tests 引用 Infrastructure 和 DictBuilder；显式测试用 `[Fact(Explicit = true)]`，真实片源用环境变量 `CINEGLOSS_REAL_MKV`，依赖目录用 `CINEGLOSS_DEPS_DIR`；`dict.db` 生成在 `tmp/deps/dict/dict.db`。
  - 开发启动用 `scripts/Start-App.ps1`，窗口操作用 `scripts/Invoke-AppWindow.ps1`；构建环境变量在 `tmp/m1-env.sh`。

### 规划时改动的文档

- `docs/roadmap.md` v1.7：M4 任务表按本计划改写（T01～T11 的顺序和内容，加试验任务），M6 的 `m6/identify` 去掉文件名规则和 `series_key`。
- `docs/architecture/architecture.md` v1.12：第 1 节“模型调用”改为手写 `HttpClient`；第 3 节去掉“不注册搜索实现”的说法，改为准备背景时按设置判断；第 4.1 节加 `media_translation`；第 5 节注明搜索复用 DeepSeek Key。该文件已接近 20KB，`media_item` 识别字段在 T10 实现时只改该行已有的“尚未实现”说明。
- `docs/architecture/architecture-translation.md` v1.3：第 2 节预设模型名与思考强度取值；3.1 请求参数；4.2 思考预留；6.2 无字母条目直通；7.1 失败分类补 402、422、`insufficient_system_resource`、`aborted`、`Retry-After` 上限、配置错误停止任务；第 8 节搜索接口与确认；第 9 节事件加快照。
- `docs/architecture/architecture-player.md` v1.16：6.2 注明识别规则在 M4 实现，补季目录下的集号、剧名末尾年份和 `series_key` 的年份规则。
- `docs/product-design/product-design.md` v1.2：第 4 节“AI 翻译”组加服务类型、思考强度英文取值、联网搜索复用 Key、高级区。
- `docs/status.md`：M4 进行中，“进行中任务”列出本任务目录。
- 本任务目录：`plan/`（本计划和两份附录）、`acceptance.md`、`record.md`。

以上都是文档改动，按 roadmap 2.1 由开发者自审后直接提交并推送到 `main`；执行开始时若还没提交，T01 步骤 1 先这样提交。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文；提示词按附录用英文。
- 构建环境：每个 shell 先 `source tmp/m1-env.sh`（Git Bash）或设置同样的环境变量（NuGet 缓存、`TEMP` 在 E 盘，代理 `127.0.0.1:10808`）。解决方案路径 `source/CineGloss.slnx`。
- 流程（roadmap 2.1）：
  - 改代码的任务（T01～T11）一个分支 `m4/<名称>` 和一个 PR，分支从最新的 `main` 拉出；名称见“任务与依赖”；
  - 提交信息带类型前缀和任务编号（如 `feat: add the streaming chat transport (T01)`），末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`；描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 合并条件：本任务验收满足，且 PR 最新提交的检查全部结束并为 `pass`。等 CI 用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`；有 `pending` 时不合并；
  - 合并用 `gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；
  - 只改文档的提交（规划文档、T12 收尾、计划登记）不开分支和 PR，自审后直接提交到 `main` 并推送；计划复选框和结果行的登记并进下一个提交；
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- **密钥**（TRN-02）：Key 只经 `ISecretStore` 读写，只在发请求前读取；不进 `settings.json`、数据库、日志、异常消息、测试输出、PR 和文档。开发者不读取、不打印、不复制用户的 Key；T07 的试验测试只在进程内读凭据交给传输层。
- **内容**：仓库里不放密钥、个人数据、影视字幕原文（C-02）。真实片源路径只在 `CLAUDE.local.md`，经环境变量 `CINEGLOSS_REAL_MKV` 传入；路径、剧名和字幕文字不写进计划、验收、记录、日志、测试的控制台输出和 PR。T07 的译文样本只写进 `tmp/m4-trial/`，不输出到控制台。
- **网络**：自动测试不访问网络（NFR-04）：传输层测试用假 `HttpMessageHandler`，其余用假传输层。只有 T07 的显式试验测试和 T12 的应用内翻译访问 DeepSeek。
- **数据目录**：开发启动一律用 `scripts/Start-App.ps1`。需要从空数据开始的检查把 `CINEGLOSS_DATA_DIR` 设为 `tmp/appdata-m4-<任务>` 这样的新目录；T07 之后需要用户 Key 的检查用默认数据目录或 `tmp/appdata`（凭据在系统里，与数据目录无关）。测试临时目录用 `TestPaths.NewTempDirectory()`，删除前 `SqliteConnection.ClearAllPools()`。
- **应用进程**：`Start-App.ps1` 和截图检查放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`；鼠标定位用 `-Action MoveCursor`。
- **日志**：已有事件不变，只新增“规划时补定的细节”里的事件。
- C# 代码：可空引用开启，警告视为错误；不写占位类型；接口只加本计划用到的成员。App.Windows 里引用 `Windows.*` 命名空间时用文件顶部 `using` 或 `global::Windows.`。
- 依赖方向（architecture 第 2 节，`ProjectDependencyTests` 检查）：Core 不加包、不引用网络和平台库（`System.Net.Http` 只在 Infrastructure 用）；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；Infrastructure 不用 Windows 专用 API（凭据在 App.Windows）。
- 已有测试不删除、不放宽；改动接口时同步更新受影响的假对象。
- 允许写入：`E:\watch` 下的 `source/`、本计划集文件夹 `docs/tasks/2026-11-28-m4-translation/`、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/`（只限实现标注和本计划改动过的小节）、`docs/product-design/product-design.md`（只限第 4 节 AI 翻译组）、`E:\watch\tmp\` 下的临时目录。
- 禁止：读取或复制 `E:\电影翻译` 的 `private/`、`data/`；改 `.github/workflows/`；新增 NuGet 包；在 C 盘写测试或开发数据；复制真实片源或其字幕内容进项目；提交 `dict.db`。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条主流程；CI 跑全部测试。界面检查用截图并读图，判据写在各步骤里。需要用户眼睛的项记为“未验证（T12 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 每个代码任务推送 `m4/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支；
  - 只改文档的提交直接推送到 `main`；
  - T02 起在本机 Windows 凭据管理器里读写、删除 `CineGloss/ai/default` 以外的**测试凭据** `CineGloss/test/<GUID>/ai/default`（由环境变量 `CINEGLOSS_CREDENTIAL_SCOPE=<GUID>` 产生，检查结束即删除）；不修改、不删除用户的 `CineGloss/ai/default`；
  - T07 运行显式试验测试，用用户已填的 Key 调用 DeepSeek Chat 接口：4 个组合各约 340 条（共约 1,400 条），按需重跑一次；T10 的手动检查和 T12 在应用内用用户的 Key 翻译真实片源的两集、调用 DeepSeek 搜索接口（最多 3 次/剧）；
  - 在本机启动、关闭 CineGloss 开发构建；只读打开真实片源；用 `cmdkey /list:CineGloss*` 查看凭据是否存在（不显示内容）。
- 不做：安装软件、推 tag、改仓库设置或系统设置。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围（例如必须新增 NuGet 包、必须改工作流、要换模型服务）；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。包括：T07 开始时 `cmdkey /list:CineGloss/ai/default` 显示没有这个凭据（请用户在设置里填 Key 后继续）；T07 的 4 个组合都不满足决策规则。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 真实服务的流与夹具不一致（例如思考阶段长时间只发 keep-alive、usage 位置不同） | 空闲超时只看字节；usage 按协议附录 2.5 依次查找；不一致处记进 record 并补夹具 | T01 夹具 `keepalive-crlf.sse`、`choice-usage.sse`；T07 步骤 3 真实运行后核对 `translation.response` 日志里 usage 是否都有值 |
| 模型漏条、改样式标记、换行不一致 | 合格条目照常写入；不合格条目组成修补请求；换行先本地修复；修不了的算不合格，不显示 | T03 `BatchResponseValidatorTests`、`LineBreakRepairTests`；T05 `BatchRunnerTests.Missing_two_ids_sends_one_repair_for_them` |
| 翻译中途停止、关闭软件或配置错误 | 已合格条目已写入；未发出的批次不发；重新开始只补缺失条目；配置错误停止任务并提示 | T06 `TranslationQueueTests.Stop_keeps_results_and_continue_requests_only_missing`、`Config_error_stops_job`、`Dispose_cancels_in_flight` |
| 换配置或软件更新后已有译文消失、重新翻译失败覆盖旧译文 | 显示规则按架构 5.2 回退到旧配置的 ready 修订；重新翻译全部合格才切换 | T04 `TranslationCacheTests.Old_config_ready_is_shown_with_flag`、T06 `Retranslate_failure_keeps_previous_ready` |
| 没有 `dict.db` 时开始翻译 | 照常翻译：不写 `unlisted`，释义只按“词出现在句中”过滤，不做基础词过滤 | T03 `GlossFilterTests.Without_lexicon_keeps_terms_found_in_sentence`、`TranslationItemsTests.No_lexicon_has_no_unlisted` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Abstractions/ISecretStore.cs` | 秘密存取接口 | T01 |
| `source/CineGloss.Core/Abstractions/IDelay.cs` | 可替换的延时，重试退避和背景限时用 | T05 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | 加 `TranslationSettings`、`SubtitleSettings.ShowTranslationOnManualPause` | T01、T08 |
| `source/CineGloss.Core/Translation/ModelProfile.cs` | `ChatProvider`、`ModelProfile`、`ReasoningEfforts`、`TranslationSecrets` | T01 |
| `source/CineGloss.Core/Translation/Chat/ChatTypes.cs` | `IChatTransport` 及请求、流更新、usage、错误类型 | T01 |
| `source/CineGloss.Core/Translation/Chat/ConnectionTester.cs` | 测试连接 | T02 |
| `source/CineGloss.Core/Translation/TranslationTypes.cs` | `CueResult`、`Gloss`、`GlossaryEntry`、`SeriesGlossary`、`TranslationItem` | T03 |
| `source/CineGloss.Core/Translation/Requests/TranslationPrompt.cs` | 系统消息全文与版本号 | T03 |
| `source/CineGloss.Core/Translation/Requests/TranslationItems.cs` | 直通判断、未收录词 | T03 |
| `source/CineGloss.Core/Translation/Requests/TranslationRequestBuilder.cs` | 用户消息 JSON | T03 |
| `source/CineGloss.Core/Translation/Batching/TokenEstimator.cs` | `q_in`、思考预留、`max_tokens`、`OutputEstimator` | T03 |
| `source/CineGloss.Core/Translation/Batching/BatchPlanner.cs` | 分行、规划批次、优先顺序 | T03 |
| `source/CineGloss.Core/Translation/Validation/MarkupTokens.cs` | 样式标记提取 | T03 |
| `source/CineGloss.Core/Translation/Validation/LineBreakRepair.cs` | 换行确定性修复 | T03 |
| `source/CineGloss.Core/Translation/Validation/GlossFilter.cs` | 释义过滤与上限 | T03 |
| `source/CineGloss.Core/Translation/Validation/BatchResponseValidator.cs` | 解析与逐条校验 | T03 |
| `source/CineGloss.Core/Translation/Cache/CacheIdentity.cs` | 指纹和缓存键 | T04 |
| `source/CineGloss.Core/Translation/Cache/ITranslationStore.cs` | 修订、结果、视频关联的存储接口和类型 | T04 |
| `source/CineGloss.Core/Translation/Cache/TranslationCache.cs` | 显示规则和视频翻译状态 | T04 |
| `source/CineGloss.Core/Translation/Running/BatchRunner.cs` | 单批请求、校验、修补、重试、截断 | T05 |
| `source/CineGloss.Core/Translation/Running/BatchWork.cs` | 单批输入、输出与失败记录类型 | T05 |
| `source/CineGloss.Core/Translation/Queue/TranslationQueue.cs` | 全局队列、调度、停止、重试、事件 | T06 |
| `source/CineGloss.Core/Translation/Queue/TranslationJob.cs` | 单个视频的任务状态机 | T06 |
| `source/CineGloss.Core/Translation/Queue/TranslationSnapshots.cs` | 任务、批次快照和事件类型 | T06 |
| `source/CineGloss.Core/Translation/GlossMatcher.cs` | 释义与查词单元、短语的匹配 | T08 |
| `source/CineGloss.Core/Translation/Export/BilingualExporter.cs` | 双语 SRT、ASS | T11 |
| `source/CineGloss.Core/Library/MediaIdentification.cs` | 识别结果类型、`FileNameIdentifier`、`SeriesKey` | T10 |
| `source/CineGloss.Core/SeriesContext/*.cs` | `ISearchProvider`、`ISeriesContextStore`、背景提示词、`SeriesContextPreparer` | T10 |
| `source/CineGloss.Infrastructure/Translation/HttpChatTransport.cs` | 请求构造、发送、错误分类 | T01 |
| `source/CineGloss.Infrastructure/Translation/SseReader.cs` | SSE 行与事件解析 | T01 |
| `source/CineGloss.Infrastructure/Translation/DeepSeekSearchProvider.cs` | 搜索接口 | T10 |
| `source/CineGloss.Infrastructure/Threading/TaskDelay.cs` | `IDelay` 的 `Task.Delay` 实现 | T05 |
| `source/CineGloss.Infrastructure/Storage/Migrations/0005_translation.sql` | `translation_revision`、`cue_result`、`media_translation` | T04 |
| `source/CineGloss.Infrastructure/Storage/SqliteTranslationStore.cs` | `ITranslationStore` 实现 | T04 |
| `source/CineGloss.Infrastructure/Storage/Migrations/0006_media_identity.sql` | `media_item` 识别字段、`series_context` | T10 |
| `source/CineGloss.Infrastructure/Storage/SqliteSeriesContextStore.cs` | `ISeriesContextStore` 实现 | T10 |
| `source/CineGloss.Infrastructure/Storage/SqliteMediaItemRepository.cs` | 写入和补全识别字段 | T10 |
| `source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | 新设置的校正 | T01、T08 |
| `source/CineGloss.Presentation/Settings/TranslationSettingsViewModel.cs` | “AI 翻译”组 | T02、T10 |
| `source/CineGloss.Presentation/Text/TranslationText.cs` | 失败文案、按钮和状态文字 | T02、T09 |
| `source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs` | 播放页的译文来源、开始翻译请求、进度条带 | T08、T09 |
| `source/CineGloss.Presentation/Player/Translation/LineTranslationReveal.cs` | 单句译文显示状态 | T08 |
| `source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs` | 翻译过程面板 | T09、T10、T11 |
| `source/CineGloss.Presentation/Shell/TranslationTasksViewModel.cs` | 标题栏任务标记 | T09 |
| `source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`、`SubtitleLinePresenter.cs` | 行和列表接入译文与单句译文 | T08 |
| `source/CineGloss.Presentation/Player/Lookup/LookupCardBuilder.cs`、`LookupCard.cs`、`PlayerLookup.cs` | “本句中”接入释义 | T08、T10 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | T 键、手动暂停、面板页切换 | T08、T09 |
| `source/CineGloss.Presentation/Recent/*.cs` | 最近观看的翻译状态文字 | T09 |
| `source/CineGloss.Presentation/Playback/PlayerSession.cs` | `OpenTranslationPanel` 选项 | T09 |
| `source/CineGloss.App.Windows/Security/CredentialSecretStore.cs` | 凭据管理器实现 | T02 |
| `source/CineGloss.App.Windows/NativeMethods.txt` | 加 `CredWriteW`、`CredReadW`、`CredDeleteW`、`CredFree` | T02 |
| `source/CineGloss.App.Windows/AppServices.cs` | 注册新服务 | T01～T11 |
| `source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)` | AI 翻译组、字幕组新开关 | T02、T08、T10 |
| `source/CineGloss.App.Windows/Controls/TranslationPanel.xaml(.cs)` | 翻译过程页 | T09～T11 |
| `source/CineGloss.App.Windows/Controls/SubtitleListPanel.xaml(.cs)` | 承载翻译过程页、按需切换标签 | T09 |
| `source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml(.cs)` | “译”按钮 | T08 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)` | 翻译按钮、进度条带、构造翻译相关对象 | T08、T09 |
| `source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)` | 标题栏任务标记 | T09 |
| `source/CineGloss.App.Windows/Pages/RecentPage.xaml(.cs)` | 翻译状态文字 | T09 |
| `source/CineGloss.App.Windows/Files/SubtitleExportPicker.cs` | 保存对话框 | T11 |
| `source/tests/Shared/TranslationFakes.cs` | `FakeChatTransport`、`MemorySecretStore`、`ManualDelay`、`MemoryTranslationStore` | T01、T04、T05 |
| `source/tests/CineGloss.Core.Tests/Translation/*.cs` | Core 翻译测试 | T03～T06、T08、T11 |
| `source/tests/CineGloss.Core.Tests/Library/FileNameIdentifierTests.cs`、`SeriesContext/*.cs` | 识别和背景测试 | T10 |
| `source/tests/CineGloss.Infrastructure.Tests/Translation/*.cs` 与 `Fixtures/*.sse` | 传输层、搜索、导出播放、试验 | T01、T07、T10、T11 |
| `source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteTranslationStoreTests.cs`、`SqliteSeriesContextStoreTests.cs`、`SecretLeakTests.cs` | 存储与 Key 不外泄 | T02、T04、T10 |
| `source/tests/CineGloss.Presentation.Tests/**` | ViewModel 测试 | T02、T08～T11 |
| `docs/tasks/2026-11-28-m4-translation/acceptance.md`、`record.md` | 验收与记录 | 各任务、T12 |

### 共享接口

以下名称在各任务间保持一致；签名由首次出现的任务定义，后续任务只扩展标明的成员。

**Core.Abstractions（T01、T05）**

```csharp
public interface ISecretStore { string? Read(string key); void Write(string key, string secret); void Delete(string key); }
public interface IDelay { Task DelayAsync(TimeSpan delay, CancellationToken ct); }   // T05

public sealed record AppSettings { …; public TranslationSettings Translation { get; init; } = new(); }
public sealed record TranslationSettings
{
    public ChatProvider Provider { get; init; } = ChatProvider.DeepSeek;
    public string BaseUrl { get; init; } = "https://api.deepseek.com";
    public string Model { get; init; } = "deepseek-flash";
    public int ContextTokens { get; init; } = 1_000_000;
    public int MaxOutputTokens { get; init; } = 393_216;
    public string? ReasoningEffort { get; init; } = "low";   // null = 跟随服务默认
    public int FirstBatchSize { get; init; } = 40;
    public int BatchSize { get; init; } = 150;
    public int ContextCues { get; init; } = 10;
    public bool WebSearch { get; init; }                      // T10 使用
    public bool WebSearchConsented { get; init; }             // T10 使用
}
// SubtitleSettings 加：public bool ShowTranslationOnManualPause { get; init; }   // T08
```

**Core.Translation（T01）**

```csharp
public enum ChatProvider { DeepSeek, OpenAiCompatible }
public static class TranslationSecrets { public const string ApiKey = "CineGloss/ai/default"; }
public sealed record ModelProfile(ChatProvider Provider, Uri BaseUrl, string Model, int ContextTokens, int MaxOutputTokens, string? ReasoningEffort)
{
    public static ModelProfile? TryCreate(TranslationSettings settings);
    public static TranslationSettings DeepSeekPreset(TranslationSettings current);   // 地址、模型、上下文、输出、思考强度
}
public static class ReasoningEfforts
{
    public static IReadOnlyList<string> For(ChatProvider provider);   // DeepSeek: none low high max；兼容: none low medium high
    public static int ReserveTokens(string? effort);                   // 见“规划时补定的细节”
}

public interface IChatTransport { IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, CancellationToken ct); }
public sealed record ChatRequest(ModelProfile Profile, string SystemPrompt, string UserContent, int MaxTokens, bool JsonObject);
public abstract record ChatStreamUpdate
{
    public sealed record Content(string Text) : ChatStreamUpdate;
    public sealed record Reasoning(int Characters) : ChatStreamUpdate;
    public sealed record Completed(ChatFinish Finish, string? RawFinishReason, ChatUsage? Usage) : ChatStreamUpdate;
}
public enum ChatFinish { Stop, Length, ContentFilter, ToolCalls, InsufficientResource, Aborted, Unknown }
public sealed record ChatUsage(int PromptTokens, int CompletionTokens, int? ReasoningTokens, int? CacheHitTokens, int? CacheMissTokens);
public enum ChatErrorKind { Network, Timeout, RateLimited, ServerError, Unauthorized, Forbidden, InsufficientBalance, ModelNotFound, UnsupportedParameter, BadRequest, InvalidStream, ResponseTooLarge, MissingKey }
public sealed class ChatTransportException(ChatErrorKind kind, int? statusCode, TimeSpan? retryAfter)
    : Exception($"chat transport failed: {kind} {statusCode}")
{
    public ChatErrorKind Kind { get; } = kind; public int? StatusCode { get; } = statusCode; public TimeSpan? RetryAfter { get; } = retryAfter;
    public bool IsConfigurationError => Kind is ChatErrorKind.Unauthorized or ChatErrorKind.Forbidden or ChatErrorKind.InsufficientBalance
        or ChatErrorKind.ModelNotFound or ChatErrorKind.UnsupportedParameter or ChatErrorKind.MissingKey;
    public bool IsRetryable => Kind is ChatErrorKind.Network or ChatErrorKind.Timeout or ChatErrorKind.RateLimited
        or ChatErrorKind.ServerError or ChatErrorKind.InvalidStream;
}
```

**Core.Translation（T02）**

```csharp
public sealed record ConnectionTestResult(bool Success, string Model, TimeSpan Elapsed, ChatErrorKind? Error, int? StatusCode);
public sealed class ConnectionTester(IChatTransport transport, Func<long> timestamp)
{
    public Task<ConnectionTestResult> TestAsync(ModelProfile profile, CancellationToken ct);
}
```

**Core.Translation（T03）**

```csharp
public sealed record Gloss(string Term, string Meaning);
public sealed record CueResult(int CueIndex, string Translation, IReadOnlyList<Gloss> Glosses);
public sealed record GlossaryEntry(string Source, string Target, string? Note);
public sealed record SeriesGlossary(string Background, IReadOnlyList<GlossaryEntry> Entries);
public sealed record TranslationItem(int Id, string Text, IReadOnlyList<string> Unlisted);

public static class TranslationPrompt
{
    public const int PromptVersion = 1, OutputFormatVersion = 1, GlossRuleVersion = 1;
    public static string System { get; }                                  // appendix-prompt 第 1 节
}
public static class TranslationItems
{
    public static bool IsPassthrough(string cueText);                     // 去标记后不含 ASCII 字母
    public static TranslationItem Create(Cue cue, ILexicon? lexicon);     // 含 unlisted
}
public static class TranslationRequestBuilder
{
    public static string BuildUser(SeriesGlossary? glossary, IReadOnlyList<Cue> before, IReadOnlyList<TranslationItem> items, IReadOnlyList<Cue> after);
}

public sealed record BatchLimits(int FirstBatchSize, int BatchSize, int ContextCues, int ContextTokens, int MaxOutputTokens, int ThinkingReserve, double OutputPerCue);
public static class TokenEstimator
{
    public const double InitialOutputPerCue = 92;                         // T07 可能调整
    public static int InputTokens(string text);                           // 字符数 ÷ 4 向上取整 + 10
    public static int MaxTokens(int cueCount, BatchLimits limits);        // 128 向上取整(1.5·n·q_out + 256 + 预留)，≤ 最大输出
}
public sealed class OutputEstimator                                       // 线程安全
{
    public double PerCue(string profileFingerprint);                       // 无样本时 InitialOutputPerCue
    public void Record(string profileFingerprint, int cueCount, ChatUsage usage);
}
public enum TranslationRowKind { Cached, Batch }
public sealed record TranslationRow(string Label, int FirstCue, int LastCue, TranslationRowKind Kind, IReadOnlyList<int> CueIds);
public static class BatchPlanner
{
    public static IReadOnlyList<TranslationRow> Plan(IReadOnlyList<Cue> cues, IReadOnlySet<int> done, int startCue,
        BatchLimits limits, int fixedInputTokens);                        // 行按条目顺序，Label 为 "1"、"2"…
    public static IReadOnlyList<TranslationRow> PriorityOrder(IReadOnlyList<TranslationRow> rows, int positionCue); // 只含 Batch 行
    public static (TranslationRow A, TranslationRow B) Split(TranslationRow row);  // 对半，Label 加 "a"/"b"
}

public enum CueFailureReason { Missing, Duplicate, EmptyTranslation, MarkupMismatch, LineBreakMismatch, InvalidGlosses }
public sealed record CueFailure(int CueIndex, CueFailureReason Reason);
public sealed record BatchValidation(bool Parsed, IReadOnlyList<CueResult> Accepted, IReadOnlyList<CueFailure> Failed, int ExtraIds, int GlossCapHits);
public static class MarkupTokens { public static IReadOnlyList<string> Of(string text); }   // <i></i><b></b><u></u>{\i1}{\i0}…白名单
public static class LineBreakRepair { public static string Repair(string source, string translation); }
public sealed class GlossFilter(ILexicon? lexicon)
{
    public const int MaxPerCue = 8;                                       // T07 可能调整
    public (IReadOnlyList<Gloss> Kept, bool CapHit) Filter(string cueText, IReadOnlyList<Gloss> glosses, IReadOnlyList<string> unlisted);
}
public sealed class BatchResponseValidator(GlossFilter filter)
{
    public BatchValidation Validate(string content, IReadOnlyList<TranslationItem> items);
}
```

**Core.Translation（T04）**

```csharp
public enum RevisionState { Building, Ready, Superseded }
public sealed record GlossaryLock(string SeriesKey, int Revision);
public sealed record TranslationRevision(long Id, string SourceHash, string ProfileFingerprint, string CacheKey,
    GlossaryLock? Glossary, RevisionState State, int CueCount, DateTimeOffset CreatedUtc);
public static class CacheIdentity
{
    public static string Fingerprint(ModelProfile profile, int basicWordListVersion);   // 架构 5.1
    public static string CacheKey(string sourceHash, string fingerprint);
}
public interface ITranslationStore
{
    TranslationRevision? Find(string cacheKey, RevisionState state);
    TranslationRevision? LatestReadyForSource(string sourceHash, string excludeCacheKey);
    TranslationRevision CreateBuilding(string sourceHash, string fingerprint, string cacheKey, GlossaryLock? glossary, int cueCount, DateTimeOffset now);
    void SaveResults(long revisionId, IReadOnlyList<CueResult> results);          // 同一条目再写入时覆盖
    IReadOnlyDictionary<int, CueResult> LoadResults(long revisionId);
    int CountResults(long revisionId);
    void Promote(long revisionId);                                                 // 一个事务：旧 ready → superseded，本修订 → ready
    void LinkMedia(string mediaId, string trackId, string sourceHash);
    string? LinkedSourceHash(string mediaId);
}
public enum DisplaySource { CurrentReady, OldConfig, Partial, None }
public sealed record TranslationDisplay(DisplaySource Source, TranslationRevision? Revision, IReadOnlyDictionary<int, CueResult> Results);
public enum VideoTranslationState { NotTranslated, Partial, Translated }
public sealed class TranslationCache(ITranslationStore store)
{
    public TranslationDisplay Resolve(string sourceHash, string cacheKey);
    public (VideoTranslationState State, int Done, int Total) StatusOf(string sourceHash, string cacheKey, int cueCount);
}
```

**Core.Translation（T05）**

```csharp
public sealed record BatchWork(TranslationRow Row, IReadOnlyList<Cue> Cues, IReadOnlyList<TranslationItem> Items,
    SeriesGlossary? Glossary, ModelProfile Profile, BatchLimits Limits, string ProfileFingerprint);
public enum BatchFailureKind { Transport, Truncated, TruncatedSingle, Unparsable, Empty, Validation, ContentFilter, ToolCalls, UnknownFinish, RetryAfterTooLong }
public sealed record BatchAttemptFailure(int Attempt, BatchFailureKind Kind, ChatErrorKind? Transport, int? StatusCode,
    IReadOnlyList<CueFailure> Cues, int Expected, int Accepted, string? RawFinishReason, int? WaitSeconds);
public sealed record BatchAttemptUsage(int Attempt, bool IsRepair, int EstimatedInput, int EstimatedOutput, ChatUsage? Usage, TimeSpan Elapsed);
public abstract record BatchOutcome
{
    public sealed record Succeeded : BatchOutcome;
    public sealed record Failed(bool IsConfigurationError) : BatchOutcome;
    public sealed record Split(TranslationRow A, TranslationRow B) : BatchOutcome;
}
public interface IBatchObserver
{
    void Attempting(int attempt, bool isRetry);
    void Received(int itemCount, string? previewLine);   // 流式数 "id": 的次数；previewLine 为前 3 条合格译文
    void Accepted(IReadOnlyList<CueResult> results);      // 调用方负责写入存储
    void Usage(BatchAttemptUsage usage);
    void AttemptFailed(BatchAttemptFailure failure);
}
public sealed class BatchRunner(IChatTransport transport, BatchResponseValidator validator, OutputEstimator estimator,
    IDelay delay, Func<double> random, IAppLog log)
{
    public const int MaxRetries = 3;
    public Task<BatchOutcome> RunAsync(BatchWork work, IBatchObserver observer, CancellationToken ct);
}
```

**Core.Translation（T06）**

```csharp
public sealed record SeriesRequest(string SeriesKey, string Title, int? Year, int? Season);   // T06 定义（TranslationSnapshots.cs），T10 起使用
public sealed record TranslationJobRequest(string MediaId, string Title, string TrackId, IReadOnlyList<Cue> Cues,
    string SourceHash, int StartCueIndex, bool Retranslate)
{
    public SeriesRequest? Series { get; init; }   // T10 起填写
    public bool AllowSearch { get; init; }         // T10 起使用
}
public enum JobState { Queued, PreparingContext, Running, Stopped, Completed, CompletedWithFailures, ConfigurationError }
public enum BatchState { Waiting, Requesting, Retrying, Succeeded, Cached, Failed, Split, Cancelled }
public sealed record BatchSnapshot(string Label, int FirstCue, int LastCue, TranslationRowKind Kind, BatchState State,
    int Attempt, int Received, int Total, IReadOnlyList<BatchAttemptUsage> Usage, TimeSpan Elapsed,
    IReadOnlyList<BatchAttemptFailure> Failures, IReadOnlyList<string> Preview, int GlossCapHits);
public enum ContextState { NotNeeded, NotGenerated, Generating, Ready, FailedSkipped }   // T10 填充
public sealed record JobSnapshot(string MediaId, string Title, string SourceHash, JobState State, int DoneCues, int TotalCues,
    IReadOnlyList<BatchSnapshot> Rows, TimeSpan Elapsed, int InputTokens, int OutputTokens, int? ReasoningTokens,
    ChatErrorKind? ConfigurationError, int? ConfigurationStatus, ContextState Context)
{
    public SeriesContextRecord? ContextRecord { get; init; }                // T10 才加这个属性
}
public enum TranslationChangeKind { JobAdded, JobState, Batch, Results, JobRemoved }
public sealed record TranslationChanged(string MediaId, TranslationChangeKind Kind, string? BatchLabel, IReadOnlyList<int>? CueIndices);
public sealed class TranslationQueue : IDisposable
{
    public TranslationQueue(IChatTransport transport, ITranslationStore store, Func<ILexicon?> lexicon, ISettingsStore settings,
        ISecretStore secrets, IDelay delay, IClock clock, IAppLog log, Func<double> random);
    public bool IsConfigured { get; }
    public string? CurrentCacheKey(string sourceHash);                     // 当前设置下的缓存键；未配置时 null
    public TranslationDisplay Display(string sourceHash);
    public JobSnapshot? Snapshot(string mediaId);
    public IReadOnlyList<JobSnapshot> ActiveJobs { get; }                  // 排队、准备、翻译中，按开始先后
    public void Start(TranslationJobRequest request);                      // 同一视频已在排队或进行中时忽略
    public void Stop(string mediaId);
    public void RetryFailed(string mediaId);
    public void RetryBatch(string mediaId, string label);
    public void UpdatePosition(string mediaId, int cueIndex);
    public event EventHandler<TranslationChanged>? Changed;               // 后台线程触发
    public void Dispose();
}
```

**Core（T08、T10、T11）**

```csharp
public static class GlossMatcher                                         // T08
{
    public static Gloss? ForUnit(SentenceAnalysis analysis, int unitIndex, IReadOnlyList<TextSegment> segments, IReadOnlyList<Gloss> glosses, ILexicon? lexicon);
    public static Gloss? ForPhrase(SentenceAnalysis analysis, PhraseMatch phrase, IReadOnlyList<TextSegment> segments, IReadOnlyList<Gloss> glosses);
}
public enum MediaKind { Movie, Episode }                                 // T10，Core.Library
public sealed record MediaIdentification(MediaKind Kind, string Title, int? Year, int? Season, int? Episode, string SeriesKey);
public static class FileNameIdentifier { public static MediaIdentification? Identify(string path); }
public static class BilingualExporter                                    // T11
{
    public static string ToSrt(IReadOnlyList<Cue> cues, IReadOnlyDictionary<int, CueResult> results);
    public static string ToAss(IReadOnlyList<Cue> cues, IReadOnlyDictionary<int, CueResult> results, bool sourceIsAss);
}
```

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 分支 / 写入边界 |
| --- | --- | --- | --- |
| T01 | 流式聊天传输层 | 无 | `m4/chat-transport`：Core `Translation/ModelProfile.cs`、`Translation/Chat/`、`Abstractions/ISecretStore.cs`、`AppSettings.cs`；Infrastructure `Translation/`、`JsonSettingsStore.cs`；测试 |
| T02 | 模型配置与凭据 | T01 | `m4/model-config`：Presentation 设置、App.Windows 凭据与设置页、`ConnectionTester` |
| T03 | 批次规划、请求与校验 | T01 | `m4/batch-core`：Core `Translation/` 下 Requests、Batching、Validation、`TranslationTypes.cs` |
| T04 | 翻译缓存 | T03 | `m4/translation-cache`：Core `Translation/Cache/`、Infrastructure 迁移 0005 与存储 |
| T05 | 单批重试、修补与拆分 | T04 | `m4/retry-split`：Core `Translation/Running/`、`IDelay`、Infrastructure `TaskDelay` |
| T06 | 全局翻译队列 | T05 | `m4/queue`：Core `Translation/Queue/`、`AppServices.cs` |
| T07 | 真实接口试验与参数调整 | T06，用户已填 Key | `m4/trial-tuning`：显式试验测试、`TokenEstimator`、`GlossFilter`、`ReasoningEfforts`、预设默认值、提示词、相关文档 |
| T08 | 译文显示与本句释义 | T07 | `m4/translation-display`：Presentation 播放页字幕与查词、App.Windows 字幕层与设置 |
| T09 | 翻译过程面板与任务标记 | T08 | `m4/translate-panel`：面板、控制栏按钮、进度条带、标题栏、最近观看 |
| T10 | 文件名识别与剧集背景 | T09 | `m4/series-context`：Core Library、SeriesContext、Infrastructure 迁移 0006、搜索、面板背景区 |
| T11 | 导出双语字幕 | T10 | `m4/export`：Core Export、面板“更多”、保存对话框 |
| T12 | 用户检查与 M4 收尾 | T11，用户检查结果 | 只改文档，直接提交到 `main` |

## T01：流式聊天传输层

**目标与验收：** 手写 `HttpChatTransport`，按协议附录发请求、读 SSE、分类错误（roadmap `m4/chat-transport`，TRN-01 的调用部分、TRN-21 的参数与思考用量、D10 的“一次调用就是一次 HTTP 请求”）。加 `TranslationSettings` 和 `ModelProfile`。验收：

- 协议附录第 7 节的每个 SSE 夹具和非 SSE 情形都有一个测试，结果与表中“期望”一致；
- DeepSeek 请求体含 `max_tokens`、`response_format`，兼容接口请求体含 `max_completion_tokens`、不含 `response_format`；思考强度为 null 时请求体没有 `reasoning_effort`；
- 读不到 Key 时不发请求，抛 `MissingKey`；
- 设置校正规则有测试；已有测试全部通过。

**依赖与已知事实：** main 已含 M3。`IAppLog`、`JsonSettingsStore` 见“规划时核实的事实”。Infrastructure.Tests 可加 `None` 项复制夹具。

**阅读入口：** 协议附录第 1～3、7 节；本计划“共享接口”的 Core.Abstractions、Core.Translation（T01）；“规划时补定的细节”的设置结构、设置校正、Key、`max_tokens` 字段；`JsonSettingsStore.cs`、`JsonSettingsStoreTests.cs`。

**Files：**

- Create：`source/CineGloss.Core/Abstractions/ISecretStore.cs`；`source/CineGloss.Core/Translation/ModelProfile.cs`（`ChatProvider`、`TranslationSecrets`、`ModelProfile`、`ReasoningEfforts`）；`source/CineGloss.Core/Translation/Chat/ChatTypes.cs`；`source/CineGloss.Infrastructure/Translation/HttpChatTransport.cs`（含 `HttpChatTransportOptions`）、`SseReader.cs`、`ChatErrorClassifier.cs`；`source/tests/Shared/TranslationFakes.cs`（先放 `MemorySecretStore`、`FakeChatTransport`）
- Modify：`source/CineGloss.Core/Abstractions/AppSettings.cs`（`Translation` 组）；`source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs`（`Normalize`）；`source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj`（夹具 `None` 项）
- Test：`source/tests/CineGloss.Core.Tests/Translation/ModelProfileTests.cs`；`source/tests/CineGloss.Infrastructure.Tests/Translation/HttpChatTransportTests.cs` 与 `Translation/Fixtures/*.sse`（15 个）；`source/tests/CineGloss.Infrastructure.Tests/Storage/JsonSettingsStoreTests.cs`（加用例）
- 允许写入：上述文件。
- 禁止写入：App.Windows（T02 才注册）、Presentation。

**Interfaces：**

- Consumes：不适用。
- Produces：“共享接口”的 `ISecretStore`、`TranslationSettings`、`ChatProvider`、`TranslationSecrets`、`ModelProfile`、`ReasoningEfforts`、`IChatTransport`、`ChatRequest`、`ChatStreamUpdate`、`ChatFinish`、`ChatUsage`、`ChatErrorKind`、`ChatTransportException`。Infrastructure：
  - `public sealed class HttpChatTransport(HttpMessageHandler handler, ISecretStore secrets, HttpChatTransportOptions options) : IChatTransport, IDisposable`；
  - `public sealed record HttpChatTransportOptions(TimeSpan IdleTimeout, long MaxResponseBytes, string UserAgent) { public static HttpChatTransportOptions Default { get; } }`（90 秒、32 MiB、`CineGloss/<程序集版本>`）；
  - `public static HttpMessageHandler HttpChatTransport.CreateHandler()`（`SocketsHttpHandler`，`ConnectTimeout` 30 秒，`AutomaticDecompression = All`）。
- 测试替身 `FakeChatTransport`：`Requests`（记下每个 `ChatRequest`）、`Enqueue(Func<ChatRequest, IEnumerable<ChatStreamUpdate>> responder)`、`EnqueueContent(string content, ChatFinish finish = ChatFinish.Stop, ChatUsage? usage = null)`、`EnqueueError(ChatErrorKind kind, int? status = null, TimeSpan? retryAfter = null)`、`EnqueueHang()`（直到 `ct` 取消才结束）、`Fallback`（队列为空时的应答函数）；每产出一项前检查 `ct`。`MemorySecretStore : ISecretStore`（字典）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #32，6a3a367）

### 实施步骤

- [x] **步骤 1：提交规划文档并建分支**

若 `git log --oneline -1 -- docs/tasks/2026-11-28-m4-translation/plan/plan.md` 为空：按“规划时改动的文档”逐个 `git add` 这些路径，提交 `docs: plan M4 translation`（带 Co-Authored-By），推送 `main`。然后 `git switch -c m4/chat-transport`。

- [x] **步骤 2：写 Core 和设置测试**

`ModelProfileTests`：

```csharp
[Fact] public void TryCreate_rejects_relative_url_and_blank_model()
{
    Assert.Null(ModelProfile.TryCreate(new TranslationSettings { BaseUrl = "api.deepseek.com" }));
    Assert.Null(ModelProfile.TryCreate(new TranslationSettings { Model = " " }));
    Assert.Equal("https://api.deepseek.com/", ModelProfile.TryCreate(new TranslationSettings())!.BaseUrl.ToString());
}
[Fact] public void Efforts_are_service_specific() =>
    Assert.Equal(["none", "low", "high", "max"], ReasoningEfforts.For(ChatProvider.DeepSeek));
[Theory, InlineData(null, 16384), InlineData("none", 0), InlineData("low", 4096), InlineData("medium", 16384), InlineData("high", 16384), InlineData("max", 32768)]
public void Reserve_tokens(string? effort, int expected) => Assert.Equal(expected, ReasoningEfforts.ReserveTokens(effort));
[Fact] public void DeepSeek_preset_fills_service_fields()
{
    var preset = ModelProfile.DeepSeekPreset(new TranslationSettings { Provider = ChatProvider.OpenAiCompatible, BaseUrl = "http://x", Model = "m", ReasoningEffort = null, BatchSize = 99 });
    Assert.Equal((ChatProvider.DeepSeek, "https://api.deepseek.com", "deepseek-flash", 1_000_000, 393_216, "low", 99),
        (preset.Provider, preset.BaseUrl, preset.Model, preset.ContextTokens, preset.MaxOutputTokens, preset.ReasoningEffort, preset.BatchSize));
}
```

`JsonSettingsStoreTests` 加：`Translation_defaults_when_missing`（旧设置文件没有 `translation` 组时得到默认值）、`Translation_effort_not_offered_by_provider_becomes_null`（兼容接口配 `max` → null；DeepSeek 配 `medium` → null）、`Translation_ranges_are_clamped`（`firstBatchSize=5` → 10，`batchSize=999` → 400，`contextCues=-1` → 0，`maxOutputTokens=1` → 256）。

- [x] **步骤 3：写夹具和传输层测试**

按协议附录第 7 节手写 15 个 `.sse` 文件；csproj 加 `<None Include="Translation/Fixtures/*.sse" CopyToOutputDirectory="PreserveNewest" />`。`HttpChatTransportTests` 用测试内的 `ReplayHandler : HttpMessageHandler`（记下请求；返回给定状态、头和内容流；内容流可设为每次只读 1 字节）。每个夹具一个同名测试（`Basic`、`Reasoning`、`KeepaliveCrlf`、`SplitUtf8`、`Length`、`NoFinish`、`NoDone`、`NoUsage`、`ChoiceUsage`、`CacheDetails`、`MidstreamError`、`BadJson`、`ContentFilter`、`UnknownFinish`、`EmptyChoices`），再加：

- `DeepSeek_request_body`：`Provider=DeepSeek`、`ReasoningEffort="low"`、`MaxTokens=1000`、`JsonObject=true`。断言地址 `https://api.deepseek.com/chat/completions`、`Authorization` 为 `Bearer test-key`、请求体属性名序列为 `model, messages, stream, stream_options, max_tokens, reasoning_effort, response_format`（用 `JsonDocument` 取顶层属性名比较），没有 `temperature`；
- `Compatible_request_body`：`Provider=OpenAiCompatible`、`BaseUrl=http://localhost:8080/v1/`、`ReasoningEffort=null`。断言地址 `http://localhost:8080/v1/chat/completions`；有 `max_completion_tokens`；没有 `reasoning_effort`、`response_format`、`max_tokens`；
- `Full_endpoint_url_is_kept`：`BaseUrl` 以 `/chat/completions` 结尾时不再追加；
- `Missing_key_sends_nothing`：`MemorySecretStore` 为空时抛 `MissingKey`，`ReplayHandler` 没有收到请求；
- 协议附录第 7 节末尾的非 SSE 情形各一个：`Status_401_is_unauthorized`、`Status_402_is_insufficient_balance`、`Status_403_is_forbidden`、`Status_404_is_model_not_found`、`Status_400_reasoning_is_unsupported_parameter`、`Status_400_model_is_model_not_found`、`Status_422_other_is_bad_request`、`Retry_after_seconds`（7 秒）、`Retry_after_ms`（1.5 秒）、`Retry_after_long_is_reported`（120 秒原样给出，由 T05 判断）、`Status_503_is_server_error`、`Connection_failure_is_network`、`Idle_timeout`（选项 1 秒）、`Response_limit`（选项 1 KiB）。

每个错误测试的响应正文都含 `secret-body-text`，并断言 `exception.Message` 不含它。

- [x] **步骤 4：运行测试，确认因目标类型尚未实现而失败**

运行目录 `E:\watch`：

```bash
source tmp/m1-env.sh
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~ModelProfileTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~HttpChatTransportTests|FullyQualifiedName~JsonSettingsStoreTests"
```

预期：编译失败（缺少 `ModelProfile`、`HttpChatTransport` 等）。

- [x] **步骤 5：实现 Core 类型和设置校正**

按“共享接口”写 `ISecretStore`、`ModelProfile.cs`、`ChatTypes.cs`、`AppSettings` 的 `Translation` 组。`ModelProfile.TryCreate` 只接受 `http`、`https` 的绝对地址，`Model` 去首尾空白后非空。`JsonSettingsStore.Normalize` 按“设置校正”实现。

- [x] **步骤 6：实现传输层**

- `SseReader`：`internal static IAsyncEnumerable<string> ReadEventsAsync(Stream stream, Action<int> onBytes, CancellationToken ct)`，按协议附录 2.1 产出每个事件的 `data`（多行已用 `\n` 连接），遇 `[DONE]` 结束；每读到一段字节调用 `onBytes(字节数)`，用来重置空闲计时和累计大小。
- `HttpChatTransport.StreamAsync`：读 Key → 用 `Utf8JsonWriter` 按顺序写请求体 → `SendAsync(..., HttpCompletionOption.ResponseHeadersRead)`。空闲计时用链接的 `CancellationTokenSource.CancelAfter(IdleTimeout)`，每次收到字节后重新 `CancelAfter`；因空闲计时取消时抛 `Timeout`，因调用方 `ct` 取消时抛 `OperationCanceledException`。非 2xx 交给 `ChatErrorClassifier.FromResponse(status, headers, bodyPrefix)`；事件 JSON 按协议附录 2.2～2.5 处理。
- `ChatErrorClassifier`：协议附录第 3 节的表和 `Retry-After` 读取规则；只返回 `ChatTransportException`。
- 传输层不写日志（日志由 T05 的 `BatchRunner` 按白名单写）。

- [x] **步骤 7：重跑步骤 4 的命令，确认通过**

预期：新测试全部通过，0 失败；然后 `dotnet build source/CineGloss.slnx -c Debug` 无警告。

- [x] **步骤 8：自审、开 PR、合并**

按“全局约束”的流程开 PR（TRN-01、TRN-21、D10），CI 通过后合并。

- [x] **步骤 9：填写结果并继续下一个任务**

## T02：模型配置与凭据

**目标与验收：** 设置页“AI 翻译”组（roadmap `m4/model-config`，TRN-01、TRN-02、TRN-20、TRN-21 的设置部分，UX-SET-01）。验收：

- 设置页按“规划时补定的细节”的“设置页 AI 翻译组”显示 ①～⑦、⑨（⑧ 在 T10 加）；改动立即保存；切到 DeepSeek 时填好预设；
- Key 写进凭据管理器，界面只显示“已配置 / 未配置”；`SecretLeakTests` 证明写入 Key 并完成一次测试连接后，数据目录下 `settings.json`、`cinegloss.db`（含 `-wal`）和日志里都搜不到 Key（TRN-02）；
- “测试连接”显示成功文案或协议附录第 5 节的失败文案；
- `TranslationSettingsViewModelTests` 覆盖预设切换、地址校验、Key 状态、思考强度选项随服务变化、测试连接文案；
- 用测试凭据前缀手动走一遍：保存 Key 后 `cmdkey` 能看到，清除后看不到。

**依赖与已知事实：** T01 已合并。`SettingsViewModel` 用 `ISettingsStore.Update`；设置页每组一个 `StackPanel`，行样式为 `Grid Background="#F0F3F8" CornerRadius="8" Padding="16,12"`。CsWin32 已在 App.Windows 使用。

**阅读入口：** product-design 第 4 节“AI 翻译”、UX-SET-01；本计划“规划时补定的细节”的设置页、已配置、Key 三行；协议附录第 4、5 节；`SettingsViewModel.cs`、`SettingsPage.xaml(.cs)`、`AppServices.cs`。

**Files：**

- Create：`source/CineGloss.Core/Translation/Chat/ConnectionTester.cs`；`source/CineGloss.Presentation/Settings/TranslationSettingsViewModel.cs`；`source/CineGloss.Presentation/Text/TranslationText.cs`（先放 `Failure(ChatErrorKind kind, int? status)` 和 `ConnectionResult(ConnectionTestResult result)`）；`source/CineGloss.App.Windows/Security/CredentialSecretStore.cs`
- Modify：`source/CineGloss.App.Windows/NativeMethods.txt`（`CredWriteW`、`CredReadW`、`CredDeleteW`、`CredFree`、`CRED_TYPE_GENERIC`、`CRED_PERSIST_LOCAL_MACHINE`）；`source/CineGloss.App.Windows/AppServices.cs`；`source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)`
- Test：`source/tests/CineGloss.Core.Tests/Translation/ConnectionTesterTests.cs`；`source/tests/CineGloss.Presentation.Tests/Settings/TranslationSettingsViewModelTests.cs`；`source/tests/CineGloss.Infrastructure.Tests/Storage/SecretLeakTests.cs`
- 允许写入：上述文件。
- 禁止写入：`SettingsViewModel.cs`（AI 组单独一个 ViewModel）。

**Interfaces：**

- Consumes：T01 的全部 Core 类型和 `HttpChatTransport`。
- Produces：`ConnectionTester`、`ConnectionTestResult`（见“共享接口”）；Presentation：

```csharp
public sealed partial class TranslationSettingsViewModel(ISettingsStore settings, ISecretStore secrets, ConnectionTester tester) : ObservableObject
{
    public IReadOnlyList<SettingOption<ChatProvider>> ProviderOptions { get; }      // DeepSeek / 兼容 OpenAI 的接口
    public ChatProvider Provider { get; set; }                                      // 切到 DeepSeek 时套用预设
    public string BaseUrl { get; }  public string? BaseUrlError { get; }
    public void CommitBaseUrl(string text);                                         // 校验失败时只设 BaseUrlError
    public string Model { get; set; }  public IReadOnlyList<string> ModelSuggestions { get; }
    public int ContextTokens { get; set; }  public int MaxOutputTokens { get; set; }
    public IReadOnlyList<SettingOption<string?>> EffortOptions { get; }            // 首项 (null, "跟随服务默认")
    public string? ReasoningEffort { get; set; }
    public bool HasKey { get; }  public string KeyStatusText { get; }               // 已配置 / 未配置
    public void SaveKey(string key);  public void ClearKey();                       // 空白不保存
    public int FirstBatchSize { get; set; }  public int BatchSize { get; set; }  public int ContextCues { get; set; }
    public bool IsTesting { get; }  public string? ConnectionResultText { get; }
    public Task TestConnectionAsync(CancellationToken ct);
}
```

App.Windows：`internal sealed class CredentialSecretStore(string? scope) : ISecretStore`；`scope` 来自环境变量 `CINEGLOSS_CREDENTIAL_SCOPE`，非空时把 `CineGloss/<其余>` 映射为 `CineGloss/test/<scope>/<其余>`。

**失败与回滚：** 手动检查只用 `CINEGLOSS_CREDENTIAL_SCOPE=<新 GUID>` 下的测试凭据，结束前在设置页点“清除”删除；清除失败时运行 `cmdkey /delete:CineGloss/test/<GUID>/ai/default`。不碰 `CineGloss/ai/default`。

**结果：** 完成（PR #33，b9248bc）

### 实施步骤

- [x] **步骤 1：建分支 `m4/model-config`，写测试**

- `ConnectionTesterTests.Success_reports_model_and_time`：`FakeChatTransport.EnqueueContent("OK")`，假时间戳从 0 到 120 ms；断言 `Success`、`Elapsed = 120 ms`，请求的 `MaxTokens = min(最大输出, 预留 + 64)`、`JsonObject = false`、系统消息为 appendix-prompt 第 4 节原文。`Failure_reports_kind_and_status`：`EnqueueError(Unauthorized, 401)` → `Success=false`、`Error=Unauthorized`、`StatusCode=401`。
- `TranslationSettingsViewModelTests`：`Switching_to_deepseek_applies_preset`；`Switching_to_compatible_resets_effort_to_default`；`Effort_options_follow_provider`（兼容接口：`跟随服务默认, none, low, medium, high`）；`Invalid_base_url_is_not_saved`（`CommitBaseUrl("api.x.com")` 后 `BaseUrlError` 为规定文案，设置不变）；`Save_key_writes_secret_only`（`MemorySecretStore` 里有值，`JsonSerializer.Serialize(settings.Current)` 不含该值，`KeyStatusText == "已配置"`）；`Clear_key_deletes_secret`；`Test_connection_shows_failure_text`（`EnqueueError(InsufficientBalance, 402)` → `连接失败：配置错误：账户余额不足（HTTP 402）`）。
- `SecretLeakTests.Key_is_not_written_to_settings_database_or_logs`：在临时数据目录建 `JsonSettingsStore`、`SqliteDatabase`、`FileAppLog`；Key 取 `"sk-leak-" + Guid.NewGuid()` 写进 `MemorySecretStore`；用 `HttpChatTransport`（假处理器返回 401，正文里回显这个 Key）跑一次 `ConnectionTester.TestAsync`，再保存一次设置、写一条日志；`SqliteConnection.ClearAllPools()` 后逐个读数据目录下所有文件的字节，断言都不含 Key 的 UTF-8 和 UTF-16 编码。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~ConnectionTesterTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~TranslationSettingsViewModelTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SecretLeakTests"
```

预期：编译失败。

- [x] **步骤 3：实现 `ConnectionTester`、`TranslationText`、`TranslationSettingsViewModel`**

`TranslationText.Failure` 逐字用协议附录第 5 节的文案；`ConnectionResult` 按协议附录第 4 节。数值设置写入前做与 `JsonSettingsStore.Normalize` 相同的范围校正。

- [x] **步骤 4：实现 `CredentialSecretStore` 并接入设置页**

- CsWin32 调用：`Write` 用 `CredWriteW`（`CRED_TYPE_GENERIC`、`CRED_PERSIST_LOCAL_MACHINE`、`UserName = "CineGloss"`、UTF-8 字节）；`Read` 用 `CredReadW`，`ERROR_NOT_FOUND` 返回 null，读出后 `CredFree`；`Delete` 用 `CredDeleteW`，不存在时忽略。
- 设置页左栏加 `AI 翻译` 按钮，组内控件与文案按“设置页 AI 翻译组”；`PasswordBox` 的 `AutomationProperties.Name` 为 `API Key`；测试连接进行中按钮置灰。
- `AppServices` 注册：`ISecretStore` → `new CredentialSecretStore(Environment.GetEnvironmentVariable("CINEGLOSS_CREDENTIAL_SCOPE"))`；`HttpChatTransport` 单例（`CreateHandler()`、`Default` 选项），同时注册为 `IChatTransport`；`ConnectionTester`（时间戳用 `Stopwatch.GetTimestamp` 换算毫秒）；`TranslationSettingsViewModel` 瞬态。

- [x] **步骤 5：重跑步骤 2 的命令，确认通过；构建解决方案无警告**

- [x] **步骤 6：手动检查设置页和凭据**

Git Bash 里设 `CINEGLOSS_DATA_DIR=tmp/appdata-m4-t02`、`CINEGLOSS_CREDENTIAL_SCOPE=<新 GUID>`，后台运行 `pwsh scripts/Start-App.ps1`；激活窗口，打开设置 → AI 翻译，截图核对 ①～⑦、⑨ 的控件和文案。

1. 点 API Key 输入框，`Invoke-AppWindow.ps1 -Action Type -Text sk-dummy-not-real`，点“保存”：截图显示“已配置”、输入框为空；`cmdkey /list:CineGloss/test/<GUID>*` 列出一项；在 `tmp/appdata-m4-t02` 下 `grep -r sk-dummy-not-real` 无结果。
2. 点“测试连接”：显示 `连接失败：配置错误：API Key 无效（HTTP 401）`。这会向 DeepSeek 发一次被拒的请求；网络不通时显示 `连接失败：请求失败：网络错误`，两者都算通过。
3. 点“清除”：`cmdkey` 列表为空。
4. 切换服务为“兼容 OpenAI 的接口”再切回 DeepSeek，截图核对预设回填。

结束本次进程。

- [x] **步骤 7：自审、开 PR、合并（TRN-01、TRN-02、TRN-20、TRN-21）**

- [x] **步骤 8：填写结果并继续下一个任务**

## T03：批次规划、请求与校验

**目标与验收：** 纯逻辑：直通与未收录词、用户消息、token 估算、分行与批次规划、样式标记与换行修复、释义过滤、响应校验（roadmap `m4/batch-core`，TRN-06、TRN-17、TRN-20 的规则部分）。验收：

- TRN-06 的各情形各有一个测试：ID 缺失、重复、多出的 ID（含上下文 ID）、乱序、译文为空、样式标记被改（种类、数量、顺序各一）、原文两行译文一行（修复成功）、原文一行译文两行（修复成功，拉丁字母间补空格）、含说话人破折号的两行（不修，判不合格）、`glosses` 不是数组、`glosses` 项缺 `meaning`；
- 外面包着 Markdown 代码块的响应算无法解析（`Parsed=false`）；
- 改小最大输出后，同一轨规划出的每批条数减少，且每批算出的 `max_tokens` 不超过最大输出（TRN-20）；
- 规划顺序先从起点向后，再从开头到起点之前（UX-TRN-11）；已合格条目和直通条目不进批次；
- 释义过滤：不在句中的词丢弃、基础词丢弃、超过 8 项时先保留 `unlisted` 再按顺序截断；没有词典时只做“在句中”过滤。

**依赖与已知事实：** T01 已合并。`ILexicon.Analyze(segments)`、`LexicalUnit.Lookup`（null = 未收录）、`WordEntry.IsBasic`；`LexiconFixture` 和 `new StoreLexicon(new MemoryLexiconStore(...))` 的用法见 `source/tests/CineGloss.Core.Tests/Lexicon/SentenceAnalysisTests.cs`。

**阅读入口：** architecture-translation 第 3、4、6 节；appendix-prompt 第 1、2 节；本计划“规划时补定的细节”的无字母条目直通、未收录词、批次编号与行、规划起点、q_in 与固定输入；“共享接口”的 Core.Translation（T03）。

**Files：**

- Create（均在 `source/CineGloss.Core/Translation/` 下）：`TranslationTypes.cs`；`Requests/TranslationPrompt.cs`、`Requests/TranslationItems.cs`、`Requests/TranslationRequestBuilder.cs`；`Batching/TokenEstimator.cs`（含 `OutputEstimator`）、`Batching/BatchPlanner.cs`；`Validation/MarkupTokens.cs`、`Validation/LineBreakRepair.cs`、`Validation/GlossFilter.cs`、`Validation/BatchResponseValidator.cs`
- Test（均在 `source/tests/CineGloss.Core.Tests/Translation/` 下）：`TranslationItemsTests.cs`、`TranslationRequestBuilderTests.cs`、`TokenEstimatorTests.cs`、`BatchPlannerTests.cs`、`LineBreakRepairTests.cs`、`GlossFilterTests.cs`、`BatchResponseValidatorTests.cs`
- 允许写入：上述文件。
- 禁止写入：Infrastructure、Presentation、App.Windows。

**Interfaces：**

- Consumes：T01 的 `ModelProfile`、`ReasoningEfforts`；M3 的 `ILexicon`、`CueText`、`Cue`。
- Produces：“共享接口”的 Core.Translation（T03）全部成员。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #34，69f83d9）

### 实施步骤

- [x] **步骤 1：建分支 `m4/batch-core`，写测试**

关键断言：

```csharp
// TranslationItemsTests
[Theory, InlineData("♪ ♪"), InlineData("  "), InlineData("<i>...</i>"), InlineData("1984")]
public void No_letters_is_passthrough(string text) => Assert.True(TranslationItems.IsPassthrough(text));
[Fact] public void Unlisted_words_are_units_without_entries() =>       // lexicon 由 LexiconFixture 构造
    Assert.Equal(["Winterfell"], TranslationItems.Create(new Cue(3, default, default, "The dragon went to Winterfell, winterfell!", null), lexicon).Unlisted);
[Fact] public void No_lexicon_has_no_unlisted() => Assert.Empty(TranslationItems.Create(cue, null).Unlisted);

// TranslationRequestBuilderTests
[Fact] public void User_json_has_fixed_field_order_and_no_empty_unlisted() =>
    Assert.Equal("""{"series_background":"","glossary":[],"context_before":[{"id":0,"text":"a"}],"items":[{"id":1,"text":"<i>b</i>"}],"context_after":[{"id":2,"text":"c"}]}""",
        TranslationRequestBuilder.BuildUser(null, [Cue(0, "a")], [new(1, "<i>b</i>", [])], [Cue(2, "c")]));

// TokenEstimatorTests
[Fact] public void Max_tokens_rounds_up_to_128_and_is_capped()
{
    var limits = new BatchLimits(40, 150, 10, 1_000_000, 393_216, 4096, 92);
    Assert.Equal(128 * (int)Math.Ceiling((1.5 * 40 * 92 + 256 + 4096) / 128), TokenEstimator.MaxTokens(40, limits));
    Assert.Equal(2000, TokenEstimator.MaxTokens(150, limits with { MaxOutputTokens = 2000 }));
}

// BatchPlannerTests
[Fact] public void Smaller_max_output_means_smaller_batches()   // TRN-20
{
    var big = Batches(BatchPlanner.Plan(cues1500, Empty, 0, limits, 500));
    var smallLimits = limits with { MaxOutputTokens = 8192 };
    var small = Batches(BatchPlanner.Plan(cues1500, Empty, 0, smallLimits, 500));
    Assert.True(small.Max(r => r.CueIds.Count) < big.Max(r => r.CueIds.Count));
    Assert.All(small, r => Assert.True(TokenEstimator.MaxTokens(r.CueIds.Count, smallLimits) <= 8192));
}
```

另有：`BatchPlannerTests.Priority_starts_at_position_then_wraps`（起点 405：先发 405 所在批次及以后，再从开头）、`Done_and_passthrough_cues_form_cached_rows`（`done = {0..79}` → 第 1 行 Cached `"1"`，之后为 Batch）、`First_batch_after_start_uses_first_limit`（从起点开始的第一批 ≤ 40 条，之后 ≤ 150 条）、`Split_halves_and_appends_letters`（`"20"` 10 条 → `"20a"`、`"20b"` 各 5 条）。

`LineBreakRepairTests`：`Adds_missing_break_at_punctuation`（原文 `"I know.\nBut not now."`、译文 `"我知道。但不是现在。"` → `"我知道。\n但不是现在。"`）、`Adds_missing_break_between_han_when_no_punctuation`、`Removes_extra_break_and_keeps_latin_space`（原文一行，译文 `"用 iPhone\n拍的"` → `"用 iPhone 拍的"`）、`Leaves_dash_lines_unchanged`、`Leaves_markup_unchanged`、`Leaves_music_symbols_unchanged`。

`GlossFilterTests`：`Drops_terms_not_in_sentence`、`Drops_basic_words`（`run` 是基础词）、`Keeps_inflected_term_by_lemma`（句中 `went`，term `goes` → 保留，因为两者原形都是 `go`）、`Cap_keeps_unlisted_first`（10 项、唯一的 unlisted 在最后 → 保留它和前 7 项，`CapHit=true`）、`Without_lexicon_keeps_terms_found_in_sentence`。

`BatchResponseValidatorTests`：本任务“目标与验收”列出的每个情形一个测试，另加 `Out_of_order_items_are_accepted`、`Extra_context_id_is_ignored_and_counted`（`ExtraIds=1`）、`Markdown_wrapper_is_unparsable`、`Empty_translation_of_nonblank_is_failure`。断言 `Accepted` 的 `CueIndex` 集合和 `Failed` 的 `(CueIndex, Reason)` 列表。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CineGloss.Core.Tests.Translation"
```

- [x] **步骤 3：实现**

- `TranslationPrompt.System` 逐字取 appendix-prompt 第 1 节（C# 原始字符串）。`TranslationRequestBuilder` 按 appendix-prompt 第 2 节序列化。
- `BatchPlanner.Plan`：先按“批次编号与行”把整轨切成 Cached 行和缺失区段；从“规划起点”所在的缺失区段起向后切批，再从开头切到起点之前；每批条数 n = min(首批或常规上限, 最大输出能容纳的条数, 上下文长度能容纳的条数)，至少 1；最后按 `FirstCue` 排序编号。`PriorityOrder` 只返回 Batch 行：包含 `positionCue` 的那一批和之后的按序号，再接之前的；`positionCue` 落在缓存行里时从它之后的第一批开始。
- `MarkupTokens.Of`：正则 `<\/?(?:i|b|u)>|\{\\[ib][01]\}`（与旧项目相同的白名单）。
- `LineBreakRepair.Repair`：按架构 6.2 第 4 条和“规划时核实的事实”里旧项目的规则。缺少换行时的候选断点依次是：中文标点（`，。！？；：、…`）之后、空格处，不够时任意两个汉字之间；按原文各行字符数比例选最近的断点。
- `GlossFilter`：句中单词集合（`CueText.Segment` 的 `Word` 段小写）和它们经 `ILexicon.Lookup` 得到的原形集合；term 的每个词或其原形落在任一集合里就算“出现在句中”。基础词：单词 term 经 `Lookup` 得到的词条 `IsBasic`。
- `BatchResponseValidator`：`JsonDocument.Parse` 失败，或根不是含 `items` 数组的对象 → `Parsed=false`；逐条按架构 6.2；译文先经 `LineBreakRepair` 再比对换行数；核心 ID 以外的 ID 计入 `ExtraIds`。

- [x] **步骤 4：重跑步骤 2 的命令，确认通过**

- [x] **步骤 5：自审、开 PR、合并（TRN-06、TRN-17、TRN-20）**

- [x] **步骤 6：填写结果并继续下一个任务**

## T04：翻译缓存

**目标与验收：** 缓存身份、修订、结果和视频关联的存储与显示规则（roadmap `m4/translation-cache`，TRN-07、TRN-08 的存储部分，架构第 5 节）。验收：

- 迁移 0005 建 `translation_revision`、`cue_result`、`media_translation`；同一 `cache_key` 最多一个 `ready`、一个 `building`（部分唯一索引）；重复打开不出错；
- `TranslationCacheTests` 覆盖架构 5.2 显示规则的四种情况、“对照表中途变化后已翻条目仍显示”、“换配置后完整译文仍显示”（`OldConfig`）和视频翻译状态的三种值；
- `CacheIdentityTests`：只改批次大小、思考强度、最大输出、上下文长度时缓存键不变；改模型名、接口主机名或任一版本号时改变；主机名大小写不影响；Key 不参与。

**依赖与已知事实：** T03 已合并。迁移按 `0005_` 命名，`SqliteMigratorTests` 已覆盖连续版本号。`media_item(id)` 是外键目标。

**阅读入口：** architecture-translation 第 5 节；architecture.md 4.1；本计划“规划时补定的细节”的视频与译文的关联；`SqliteSubtitleTrackCache.cs`（写法参考）、`SqliteMigratorTests.cs`。

**Files：**

- Create：`source/CineGloss.Core/Translation/Cache/CacheIdentity.cs`、`ITranslationStore.cs`（含修订类型）、`TranslationCache.cs`；`source/CineGloss.Infrastructure/Storage/Migrations/0005_translation.sql`；`source/CineGloss.Infrastructure/Storage/SqliteTranslationStore.cs`
- Modify：`source/tests/Shared/TranslationFakes.cs`（加 `MemoryTranslationStore`）；`source/CineGloss.App.Windows/AppServices.cs`（注册 `ITranslationStore`）
- Test：`source/tests/CineGloss.Core.Tests/Translation/CacheIdentityTests.cs`、`TranslationCacheTests.cs`；`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteTranslationStoreTests.cs`
- 允许写入：上述文件。

**Interfaces：**

- Consumes：T01 的 `ModelProfile`；T03 的 `CueResult`、`Gloss` 和 `TranslationPrompt` 的版本号；`LexiconSchema.Version` 作基础词表版本。
- Produces：“共享接口”的 Core.Translation（T04）全部成员；`MemoryTranslationStore : ITranslationStore`（测试替身，行为与 SQLite 实现一致）。

表结构：

```sql
CREATE TABLE translation_revision (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  source_hash TEXT NOT NULL,
  profile_fingerprint TEXT NOT NULL,
  cache_key TEXT NOT NULL,
  glossary_series_key TEXT,
  glossary_revision INTEGER,
  state TEXT NOT NULL CHECK (state IN ('building','ready','superseded')),
  cue_count INTEGER NOT NULL,
  created_utc INTEGER NOT NULL,
  completed_utc INTEGER
);
CREATE UNIQUE INDEX ux_translation_revision_ready ON translation_revision(cache_key) WHERE state = 'ready';
CREATE UNIQUE INDEX ux_translation_revision_building ON translation_revision(cache_key) WHERE state = 'building';
CREATE INDEX ix_translation_revision_source ON translation_revision(source_hash, state, completed_utc DESC);
CREATE TABLE cue_result (
  revision_id INTEGER NOT NULL REFERENCES translation_revision(id) ON DELETE CASCADE,
  cue_index INTEGER NOT NULL,
  translation TEXT NOT NULL,
  glosses TEXT NOT NULL,          -- JSON 数组 [{"t":"…","m":"…"}]
  PRIMARY KEY (revision_id, cue_index)
);
CREATE TABLE media_translation (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  source_hash TEXT NOT NULL
);
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #35，1519de2）

### 实施步骤

- [x] **步骤 1：建分支 `m4/translation-cache`，写测试**

- `CacheIdentityTests`：`Non_fingerprint_settings_keep_key`、`Model_host_and_versions_change_key`、`Host_case_is_ignored`。
- `TranslationCacheTests`（用 `MemoryTranslationStore`）：`Current_ready_wins`；`Old_config_ready_is_shown_with_flag`（只有另一个指纹的 ready → `OldConfig`）；`Partial_building_is_shown`（当前键的 building 有 3 条结果 → `Partial`，`Results.Count == 3`）；`Other_key_building_is_not_shown`（只有另一个键的 building → `None`）；`Glossary_change_does_not_hide_results`（修订锁定的对照表修订号为 1，存在修订号 2 时结果照常返回）；`Status_values`（无结果 → `NotTranslated`；当前键 building 50/100 → `Partial` 且 `Done=50`；`OldConfig` → `Translated`）。
- `SqliteTranslationStoreTests`（临时库）：`Second_ready_for_same_key_is_rejected`（直接插第二个 ready 违反唯一索引）、`Promote_supersedes_previous_ready`、`Save_results_overwrites_same_cue`、`Results_round_trip_with_glosses`（中文、引号、换行原样）、`Link_media_overwrites`、`Latest_ready_for_source_excludes_key`（两个旧 ready 时取 `completed_utc` 最新的）、`Migration_is_idempotent`（同一文件打开两次）。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CacheIdentityTests|FullyQualifiedName~TranslationCacheTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteTranslationStoreTests|FullyQualifiedName~SqliteMigratorTests"
```

- [x] **步骤 3：实现**

- `CacheIdentity.Fingerprint`：对 `<小写主机名>\n<模型名>\n<PromptVersion>\n<OutputFormatVersion>\n<GlossRuleVersion>\n<基础词表版本>` 的 UTF-8 字节取 SHA-256，小写十六进制；`CacheKey` 对 `<source_hash>\n<fingerprint>` 取 SHA-256。
- `TranslationCache.Resolve` 按架构 5.2 的顺序；`StatusOf` 按架构 5.2“视频的翻译状态”。
- `SqliteTranslationStore`：每个方法一个连接；`SaveResults` 在一个事务里 `INSERT … ON CONFLICT(revision_id, cue_index) DO UPDATE`；`Promote` 在一个事务里先把同键的 ready 改为 superseded，再把本修订改为 ready 并写 `completed_utc`。

- [x] **步骤 4：重跑步骤 2 的命令，确认通过**

- [x] **步骤 5：自审、开 PR、合并（TRN-07、TRN-08）**

- [x] **步骤 6：填写结果并继续下一个任务**

## T05：单批重试、修补与拆分

**目标与验收：** `BatchRunner` 执行一批：请求、流式计数、校验、合格条目立即交给调用方、修补请求、整批重试与退避、截断拆分、配置错误与直接失败（roadmap `m4/retry-split`，TRN-04、TRN-05，架构 7.1）。验收：

- 截断（`Length`）时不发布任何结果，返回 `Split`；拆到 1 条仍截断时返回 `Failed`，失败种类 `TruncatedSingle`；
- 一批 40 条里缺 2 个 ID：38 条立即交出，随后只发一个修补请求，`items` 只有这 2 个 ID，上下文按协议附录 1.3（TRN-05）；
- 整批重试前按 2、4、8 秒乘抖动等待；有 `Retry-After` 时按它等；超过 60 秒直接失败；
- 首次之外最多 3 次（整批重试和修补合计）；用完仍有不合格条目时返回 `Failed`，已交出的合格条目保留；
- 配置错误不重试，返回 `Failed(IsConfigurationError: true)`；`content_filter`、工具调用、未知结束原因直接失败；`stop` 但正文空白、无法解析、`InsufficientResource`、`Aborted` 整批重试；
- 调用方取消时立刻抛 `OperationCanceledException`，不再重试；
- 日志只写白名单字段，每行不含字幕文字和译文。
- 1500 条的轨（其中一批首次截断）最终每条都恰好交出一次（TRN-04）。

**依赖与已知事实：** T04 已合并。Presentation.Tests 的 `RecordingLog` 可照着在 `tests/Shared/TranslationFakes.cs` 写一个 `MemoryLog` 供各测试项目使用。

**阅读入口：** architecture-translation 7.1；协议附录 1.3、2.4、第 3 节、第 5 节；本计划“规划时补定的细节”的重试计数、修补与截断、日志白名单、q_out 自适应；“共享接口”的 Core.Translation（T05）。

**Files：**

- Create：`source/CineGloss.Core/Abstractions/IDelay.cs`；`source/CineGloss.Core/Translation/Running/BatchWork.cs`（`BatchWork`、`BatchFailureKind`、`BatchAttemptFailure`、`BatchAttemptUsage`、`BatchOutcome`、`IBatchObserver`）、`BatchRunner.cs`；`source/CineGloss.Infrastructure/Threading/TaskDelay.cs`
- Modify：`source/tests/Shared/TranslationFakes.cs`（加 `ManualDelay`：记录每次的时长，默认立即完成，可设为挂起到手动释放；`MemoryLog`；`RecordingBatchObserver`）
- Test：`source/tests/CineGloss.Core.Tests/Translation/BatchRunnerTests.cs`
- 允许写入：上述文件。

**Interfaces：**

- Consumes：T01 的传输层类型；T03 的 `TranslationRequestBuilder`、`TranslationPrompt`、`BatchResponseValidator`、`TokenEstimator`、`OutputEstimator`、`BatchPlanner.Split`、`TranslationRow`。
- Produces：“共享接口”的 Core.Translation（T05）全部成员；`IDelay`；`TaskDelay : IDelay`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #36，17d1a14）

### 实施步骤

- [x] **步骤 1：建分支 `m4/retry-split`，写测试**

`BatchRunnerTests`（`FakeChatTransport` 的应答函数按请求里的 `items` 生成合法 JSON，用 `Answer(req, skip: …)` 之类的测试内辅助函数构造缺条、全对等情形）：

```csharp
[Fact] public async Task Missing_two_ids_sends_one_repair_for_them()
{
    transport.Enqueue(req => Answer(req, skip: [541, 560]));
    transport.Enqueue(req => Answer(req));
    var outcome = await runner.RunAsync(Work(first: 521, count: 40), observer, ct);
    Assert.IsType<BatchOutcome.Succeeded>(outcome);
    Assert.Equal(38, observer.Accepted[0].Count);
    Assert.Equal([541, 560], ItemIds(transport.Requests[1]));
    Assert.Empty(delay.Waits);                                               // 修补不等待
}
```

另有：`Truncation_publishes_nothing_and_splits`、`Single_cue_truncation_fails`、`Retries_whole_batch_with_backoff`（3 次 503 后成功，`random` 固定为 0.5 → 等待正好 2、4、8 秒）、`Retry_after_is_honoured`（429 带 7 秒 → 等 7 秒）、`Retry_after_over_60_seconds_fails`（120 秒 → `Failed`，失败种类 `RetryAfterTooLong`、`WaitSeconds=120`）、`Gives_up_after_three_retries_and_keeps_accepted`（首次缺 2 条，3 次修补都还缺 1 条 → `Failed(false)`，共交出 39 条）、`Configuration_error_is_not_retried`（401 → `Failed(true)`，只有 1 次请求）、`Content_filter_fails_without_retry`、`Blank_stop_and_unparsable_are_retried`、`Cancellation_stops_immediately`、`Reports_received_count_from_stream`（分 3 段送出共含 5 个 `"id":` 的内容 → `Received` 依次 2、4、5）、`Usage_is_recorded_for_estimates`（`OutputEstimator.PerCue` 由 92 变为样本平均 × 1.2）、`Log_lines_are_whitelisted`（每行以 `translation.request`、`translation.response`、`translation.failure` 开头，不含条目文字）、`TRN04_1500_cues_with_one_truncation_complete`（用 `BatchPlanner.Plan` 规划 1500 条，逐批调用 `RunAsync`，第 3 批首次应答 `Length`；遇到 `Split` 依次执行两小批；最终每个条目都恰好被 `Accepted` 一次）。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~BatchRunnerTests"
```

- [x] **步骤 3：实现 `BatchRunner`**

流程：`attempt = 1`，待译条目为本批全部 → 构造请求（修补时按协议附录 1.3）→ 读流：`Content` 累加，数 `"id":` 次数调用 `Received`；`Completed` 按协议附录 2.4 分流 → 校验 → 合格条目调用 `Accepted`，前 3 条合格译文作 `previewLine`（`<序号+1>｜<译文首行>`）→ 有不合格条目时 `attempt + 1` 发修补请求；整批重试同样 `attempt + 1`，先等待；`attempt − 1 > MaxRetries` 时返回 `Failed`。传输层异常：配置错误立即 `Failed(true)`；可重试的整批重试；`BadRequest`、`ResponseTooLarge` 直接 `Failed(false)`。每次请求结束调用 `Usage`（估算输入 = 固定输入 + 条目输入，估算输出 = 1.5 × n × q_out）；有 usage 时 `estimator.Record`。日志按白名单写三种事件。

- [x] **步骤 4：重跑步骤 2 的命令，确认通过**

- [x] **步骤 5：自审、开 PR、合并（TRN-04、TRN-05）**

- [x] **步骤 6：填写结果并继续下一个任务**

## T06：全局翻译队列

**目标与验收：** `TranslationQueue` 和 `TranslationJob`：修订选择、分行规划、直通条目写入、同视频 2 批在途、跳转后重排、停止、重试失败批次、全部合格后切换修订、配置错误停止、关闭时取消、事件与快照（roadmap `m4/queue`，TRN-07、TRN-08、TRN-10、TRN-13、TRN-14、TRN-16、TRN-19，架构第 1、7.2、9 节）。验收（全部用假传输层、假延时、`MemoryTranslationStore`）：

- 开始后（假传输层挂起首个请求）第一批在 1 秒内已是“请求中”，快照可读（TRN-13）；
- 同一时间只翻一个视频，最多 2 批在途；第二个视频排队，前一个结束后开始（TRN-19）；
- 跳转进度后，未发出的批次按新位置重排，已在途的不取消（TRN-10）；
- 停止：在途请求被取消，未发出的不发，已合格条目在存储里；再次开始只请求缺失条目（TRN-14、TRN-07）；
- 已有当前键 ready 时 `Start`（非重新翻译）不发请求，任务直接完成；
- 重新翻译：新建 building 修订，期间 `Display` 仍是旧 ready；失败或停止时旧 ready 不变；全部合格后新修订为 ready，旧的为 superseded（TRN-08、TRN-16）；
- 配置错误：任务状态 `ConfigurationError`，其余批次不再发送；
- `Dispose` 取消全部在途请求，之后调用 `Start` 抛 `ObjectDisposedException`；
- `Results` 事件在结果写入存储之后触发，带条目序号。

**依赖与已知事实：** T05 已合并。`ISettingsStore.Current.Translation` 给出模型配置和批次设置；任务开始时读一次，之后的设置改动只影响下一个任务。

**阅读入口：** architecture-translation 第 1、5.2、7.2、9 节；本计划“规划时补定的细节”的配置错误、事件与快照、关闭软件；“共享接口”的 Core.Translation（T06）。

**Files：**

- Create：`source/CineGloss.Core/Translation/Queue/TranslationQueue.cs`、`TranslationJob.cs`、`TranslationSnapshots.cs`
- Modify：`source/CineGloss.App.Windows/AppServices.cs`（注册 `IDelay` → `TaskDelay`；`TranslationQueue` 单例：词典取 `LexiconHandle.Lexicon`，`random` 用 `Random.Shared.NextDouble`）
- Test：`source/tests/CineGloss.Core.Tests/Translation/TranslationQueueTests.cs`
- 允许写入：上述文件。

**Interfaces：**

- Consumes：T03～T05 的全部成员。
- Produces：“共享接口”的 Core.Translation（T06）全部成员。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #37，8979f6d）

### 实施步骤

- [x] **步骤 1：建分支 `m4/queue`，写测试**

`TranslationQueueTests`：`First_batch_is_requesting_within_one_second`、`Two_batches_in_flight_per_video`、`Second_video_waits_for_first`、`Seek_reorders_pending_batches_only`（`UpdatePosition` 后下一个发出的是新位置所在批次）、`Stop_keeps_results_and_continue_requests_only_missing`（3 批：第 1 批完成后 `Stop`；再次 `Start` → 请求的 `items` 只含第 2、3 批的条目）、`Ready_cache_sends_nothing`、`Passthrough_cues_are_saved_without_requests`、`Retranslate_keeps_previous_until_complete`、`Retranslate_failure_keeps_previous_ready`、`Config_error_stops_job`、`Retry_failed_batches_resets_attempts`、`Dispose_cancels_in_flight`、`Results_event_follows_store_write`（事件处理函数里 `LoadResults` 已含这些条目）、`Snapshot_counts_tokens_and_progress`（`InputTokens`、`OutputTokens` 为各次请求 usage 之和；`DoneCues` 含缓存行）。测试用 `TaskCompletionSource` 等事件，不用 `Thread.Sleep`。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TranslationQueueTests"
```

- [x] **步骤 3：实现**

- `TranslationQueue`：用一个锁保护任务表和先后队列；一个后台循环 `Task` 依次取出排队任务执行；每个任务一个 `CancellationTokenSource`，链接到队列的总取消。`Start` 时调用 `store.LinkMedia(...)`。
- `TranslationJob.RunAsync`：
  1. `ModelProfile.TryCreate` 和 Key 检查，不满足 → `ConfigurationError`（`MissingKey`）；
  2. 算指纹和缓存键；非重新翻译且有当前键 ready → `Completed`；有当前键 building → 继续它；否则新建 building（T10 起在这里准备背景）；
  3. 读已有结果 → 写入直通条目 → `BatchPlanner.Plan`；
  4. 调度：按 `PriorityOrder` 取最多 2 批交给 `BatchRunner`；`Accepted` 回调里先 `SaveResults` 再发 `Results` 事件；`Split` 把两小批插回待发列表，原批次状态为 `Split`；
  5. 全部 Batch 行成功 → `Promote` → `Completed`；有失败 → `CompletedWithFailures`；配置错误 → 取消其余批次，`ConfigurationError`；停止 → `Stopped`，在途批次 `Cancelled`。
- 终止状态（停止、完成、有失败、配置错误）的任务留在任务表里，供面板显示失败记录和“重试失败的批次”；同一视频再次 `Start` 时替换它。`ActiveJobs` 只列排队、准备和翻译中的任务。
- 快照在每次状态变化时重建为不可变对象；`Changed` 在锁外触发。
- `translation.job` 日志在任务状态变化时写一行。

- [x] **步骤 4：重跑步骤 2 的命令，确认通过；构建解决方案无警告**

- [x] **步骤 5：自审、开 PR、合并（TRN-07、TRN-08、TRN-10、TRN-13、TRN-14、TRN-16、TRN-19）**

- [x] **步骤 6：填写结果并继续下一个任务**

## T07：真实接口试验与参数调整

**目标与验收：** 用用户的 DeepSeek Key 在真实片源上跑完整的翻译流程（传输层、规划、校验、修补、队列、SQLite 缓存），比较 4 个组合，据此定下初始参数，并在 T08 之前定稿提示词（roadmap `m4/trial-tuning`）。验收：

- 4 个组合各翻译真实片源第 2 集英文字幕轨的前 340 条（一批 40 条加两批 150 条），每个组合的统计写进 `tmp/m4-trial/<组合>.json`，30 条抽样写进 `tmp/m4-trial/<组合>-samples.tsv`：
  - `flash-low`：`deepseek-flash`，`low`；
  - `flash-none`：`deepseek-flash`，`none`；
  - `flash-high`：`deepseek-flash`，`high`；
  - `pro-low`：`deepseek-v4-pro`，`low`；
- 统计项：条数、批次数、请求数、截断次数、修补请求数、整批重试数、最终失败条数、首次校验不合格条数、输入 / 输出 / 思考 / 缓存命中 tokens 合计、每次请求的思考 tokens 最大值、总耗时、每条平均非思考输出 tokens、每条平均保留释义数、触到释义上限的条数、`unlisted` 词数和其中有释义的个数；
- 按下面的决策规则改好常量、默认值和文档，PR 合并；`record.md` 写入各组合的数字和决定（不写字幕内容）；
- 真实服务的 usage 字段都有值（`translation.response` 日志里 `in`、`out`、`reasoning`、`cache_hit` 不是 `na`），否则补夹具和处理并记录。

**决策规则：**

1. 每个组合按 30 条抽样评分：译文准确、通顺记 1 分，否则 0 分；该条的释义全部正确、且所有 `unlisted` 词都有释义记 1 分，否则 0 分；两项都得分的条目算“合格样本”。
2. 组合“达标”：没有最终失败的条目；首次校验不合格条数 ≤ 5%；合格样本 ≥ 27/30。
3. **默认思考强度**：在达标的 `flash-*` 组合里，按闲时价格算出的费用最低者为默认；费用差不超过 10% 时优先 `low`。改 `TranslationSettings.ReasoningEffort` 默认值、`ModelProfile.DeepSeekPreset`、架构第 2 节和 product-design 第 4 节。
4. 没有达标的 `flash-*` 组合但 `pro-low` 达标：停下，请用户决定是否把默认模型改为 `deepseek-v4-pro`。4 个组合都不达标：停下，报告数字。
5. **q_out**：`TokenEstimator.InitialOutputPerCue` 改为默认组合实测“每条平均非思考输出 tokens”向上取整。
6. **思考预留**：`low`、`high` 的预留改为该强度实测“每次请求思考 tokens 最大值 × 1.5”向上取整到 1024 的倍数（实测为 0 时保持原值）；`medium` 与 `high` 相同；`max` 为 `high` 的 2 倍；“跟随服务默认”与 `high` 相同；`none` 为 0。
7. **释义上限**：默认组合里触到上限的条数超过 10% 时 `GlossFilter.MaxPerCue` 改为 10，否则保持 8。
8. **提示词**：默认组合的 30 条抽样里，同一类问题（例如给基础词出释义、漏掉 `unlisted`、释义复述整句、改了标记）出现 ≥ 3 次时，修改 appendix-prompt 和 `TranslationPrompt.System` 的对应规则，然后只对默认组合重跑一次并重新评分；`PromptVersion` 保持 1（尚未有用户缓存）。改动写进 record.md。

**依赖与已知事实：** T06 已合并。用户已在设置里保存 DeepSeek Key（`CineGloss/ai/default`）。`tmp/deps/dict/dict.db` 由 M3 的 `scripts/Build-Dict.ps1` 生成；真实片源第 2 集路径在 `CLAUDE.local.md`。价格见“规划时核实的事实”。

**阅读入口：** 本节决策规则；“规划时核实的事实”的 DeepSeek 价格；`RealSourceExtractionTests.cs`（读真实片源的写法）；`FullDictionaryTests.cs`（`CINEGLOSS_DEPS_DIR` 的用法）；`SubtitleTrackScorer.Choose`。

**Files：**

- Create：`source/tests/CineGloss.Infrastructure.Tests/Translation/RealTranslationTrial.cs`（显式测试和只读凭据读取 `UserCredentialReader`，测试内 P/Invoke `advapi32!CredReadW`/`CredFree`）
- Modify（按决策结果）：`source/CineGloss.Core/Translation/Batching/TokenEstimator.cs`、`source/CineGloss.Core/Translation/ModelProfile.cs`、`source/CineGloss.Core/Translation/Validation/GlossFilter.cs`、`source/CineGloss.Core/Abstractions/AppSettings.cs`、`source/CineGloss.Core/Translation/Requests/TranslationPrompt.cs` 和受影响的测试期望值；`docs/architecture/architecture-translation.md`（第 2 节、3.3、4.2 的数值）；`docs/product-design/product-design.md`（预设思考强度）；`docs/tasks/2026-11-28-m4-translation/plan/appendix-prompt.md`；`docs/tasks/2026-11-28-m4-translation/record.md`
- 允许写入：上述文件，`E:\watch\tmp\m4-trial\`。
- 禁止写入：其他产品代码。

**Interfaces：**

- Consumes：T01～T06 的全部成员；`LocalSubtitleSource`、`SqliteLexiconStore`、`SqliteDatabase`、`SqliteTranslationStore`。
- Produces：不适用（只改常量和默认值）。

**失败与回滚：** 开始前若 `cmdkey /list:CineGloss/ai/default` 没有列出凭据，停下请用户在设置里保存 Key（“执行授权”第 3 类）。某个组合因网络或 5xx 中途失败时重跑该组合一次；仍失败则在 record 写明并按已有数据决策（缺数据的组合视为不达标）。试验只写 `tmp/m4-trial/` 和临时数据目录，不需要回滚。

**结果：** 完成（PR #38，6ea3a94）

### 实施步骤

- [x] **步骤 1：确认前提，建分支 `m4/trial-tuning`**

`cmdkey /list:CineGloss/ai/default` 列出一项；`tmp/deps/dict/dict.db` 存在；从 `CLAUDE.local.md` 读出第 2 集的路径，只放进当前 shell 的 `CINEGLOSS_REAL_MKV`。

- [x] **步骤 2：写显式试验测试**

`RealTranslationTrial.Run_variants`（`[Fact(Explicit = true)]`）：`CINEGLOSS_REAL_MKV` 或 `CINEGLOSS_DEPS_DIR` 未设置时 `Assert.Skip`；用 `LocalSubtitleSource` 读轨，`SubtitleTrackScorer.Choose` 选英文轨，取前 340 条，按这 340 条算 `SourceHash`。环境变量 `CINEGLOSS_TRIAL_VARIANTS`（逗号分隔，默认 4 个都跑）。每个组合：新临时数据目录 → `SqliteDatabase`、`SqliteTranslationStore`、`SqliteLexiconStore.TryOpen(dict.db)`、临时数据目录里的 `JsonSettingsStore`（模型名、思考强度按组合，其余默认）、`UserCredentialReader` 包成只读 `ISecretStore`（`Write`、`Delete` 抛 `NotSupportedException`）、`HttpChatTransport`（默认选项）、`TaskDelay`、`FileAppLog`（写到 `tmp/m4-trial/logs/<组合>/`）→ `TranslationQueue.Start`（起点 0）→ 等任务到终止状态（最长 20 分钟）→ 从快照和存储算出“统计项”写 JSON；抽样取序号 `5 + 11k`（k = 0..29）的条目，TSV 每行 `序号\t原文\t译文\t释义（term=meaning;…）\tunlisted`。控制台只输出 `trial variant=<组合> cues=<n> failed=<n> seconds=<n>`。

- [x] **步骤 3：运行试验**

```bash
source tmp/m1-env.sh
export CINEGLOSS_DEPS_DIR="$PWD/tmp/deps"   # CINEGLOSS_REAL_MKV 已在步骤 1 设置
dotnet build source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj -c Debug
source/tests/CineGloss.Infrastructure.Tests/bin/Debug/net10.0/CineGloss.Infrastructure.Tests.exe --explicit only --filter-class "*RealTranslationTrial"
```

（与 M3 跑显式测试的写法相同；选项不被接受时先运行同一 exe 的 `--help`，按 xunit v3 列出的选项改写后照跑。）

预期：4 行 `trial variant=…`，`failed=0` 为佳；`tmp/m4-trial/` 下有 4 个 JSON、4 个 TSV。核对日志里的 usage 字段。

- [x] **步骤 4：评分并按决策规则决定**

逐个读 TSV 按规则 1 评分（分数写进 record，不写原文）；按闲时价格算每个组合的费用；按规则 2～8 得出决定。触发规则 4 时停下。

- [x] **步骤 5：修改常量、默认值、提示词和文档**

按决定修改“Files”里列出的文件，同步更新 `ModelProfileTests`、`TokenEstimatorTests`、`GlossFilterTests`、`JsonSettingsStoreTests` 等受影响的期望值。规则 8 触发时重跑步骤 3（只跑默认组合，`CINEGLOSS_TRIAL_VARIANTS=<组合>`）并重新评分。

- [x] **步骤 6：运行受影响的测试**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CineGloss.Core.Tests.Translation"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~JsonSettingsStoreTests|FullyQualifiedName~HttpChatTransportTests"
```

- [x] **步骤 7：写 record，自审、开 PR、合并**

record.md 的“T07 真实接口试验”节：每个组合一行数字（条数、请求数、截断、修补、失败、首次不合格率、各类 tokens、耗时、费用、合格样本数）和决定。PR 描述只写数字和决定。

- [x] **步骤 8：填写结果并继续下一个任务**

## T08：译文显示与本句释义

**目标与验收：** 播放页接上真实译文：双语、只显示译文、未翻译 / 翻译中提示、单句译文（T 键、“译”按钮、手动暂停自动显示）、字幕列表随模式、查词卡片的“本句中”（roadmap `m4/translation-display`，SUB-02、SUB-07、TRN-17 的显示部分、DIC-07，UX-SUB-03～11、UX-SUB-13、UX-DIC-05）。验收：

- Presentation 测试覆盖：三种模式下行的组成；“翻译中…”与“未翻译”；单句译文的显示、再按隐藏、换句隐藏、暂停期间不隐藏、其他模式下的提示；手动暂停自动显示（设置开时）与查词暂停不触发；新结果到达时当前行和列表刷新；卡片“本句中”的各情况（未翻译、已翻译有释义、已翻译无释义的未收录词、已翻译无释义的普通词、短语框）；
- 设置页“字幕”组加 `手动暂停时自动显示译文` 开关；
- 构建通过，应用能打开合成样片，原文模式和查词与 M3 相同（截图）。真实译文的界面截图在 T09 一并检查。

**依赖与已知事实：** T07 已合并，提示词已定稿。`SubtitleLinePresenter.Present` 已有模式分支；`PlayerSubtitles` 的 `RebuildListItems`、`RefreshCurrentLines(force)` 负责刷新；`PlayerLookup.ForLine` 缓存每句分析；`PlayerViewModel.Handle` 处理键盘动作。

**阅读入口：** product-design-player 2.1、UX-SUB-03、UX-SUB-04、UX-SUB-13、UX-DIC-05；本计划“规划时补定的细节”的“翻译中…”、单句译文、“本句中”匹配、卡片“本句中”规则；`PlayerSubtitles.cs`、`SubtitleLinePresenter.cs`、`LookupCardBuilder.cs`、`LookupCard.cs`、`PlayerLookup.cs`、`PlayerViewModel.cs`、`SubtitleOverlay.xaml.cs`、`PlayerPage.xaml.cs`（`StartIfReady` 构造 `PlayerSubtitles` 等）。

**Files：**

- Create：`source/CineGloss.Core/Translation/GlossMatcher.cs`；`source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs`、`LineTranslationReveal.cs`
- Modify：`source/CineGloss.Core/Abstractions/AppSettings.cs`（`ShowTranslationOnManualPause`）；`source/CineGloss.Presentation/Player/Subtitles/PlayerSubtitles.cs`、`SubtitleLinePresenter.cs`；`source/CineGloss.Presentation/Player/Lookup/LookupCardBuilder.cs`、`LookupCard.cs`（`PhraseBox.ContextText` 改为可空）、`PlayerLookup.cs`；`source/CineGloss.Presentation/Player/PlayerViewModel.cs`；`source/CineGloss.Presentation/Settings/SettingsViewModel.cs`（`ShowTranslationOnManualPause`）；`source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)`、`Controls/SubtitleOverlay.xaml(.cs)`、`Controls/LookupCardView.xaml.cs`（框的两种样式已在 M3 定义）、`Pages/SettingsPage.xaml(.cs)`
- Test：`source/tests/CineGloss.Core.Tests/Translation/GlossMatcherTests.cs`；`source/tests/CineGloss.Presentation.Tests/Player/` 下 `PlayerTranslationsTests.cs`、`LineTranslationRevealTests.cs`、`PlayerSubtitlesTranslationTests.cs`，修改 `LookupCardBuilderTests.cs`、`SubtitleLinePresenterTests.cs`、`PlayerViewModelTests.cs`
- 允许写入：上述文件。
- 禁止写入：Core 翻译流程（T03～T06 的文件）。

**Interfaces：**

- Consumes：T06 的 `TranslationQueue`、`TranslationDisplay`、`JobSnapshot`、`TranslationChanged`；T03 的 `CueResult`、`Gloss`。
- Produces：

```csharp
public sealed class PlayerTranslations : IDisposable                    // Presentation.Player.Translation
{
    public PlayerTranslations(string mediaId, TranslationQueue queue, IUiDispatcher dispatcher);
    public void SetTrack(LoadedSubtitleTrack? track);                    // 换轨时重算显示
    public LoadedSubtitleTrack? Track { get; }
    public TranslationDisplay Display { get; }
    public CueResult? ResultFor(int cueIndex);
    public bool IsTranslating(int cueIndex);
    public event EventHandler? Changed;                                  // 已切回界面线程
}
public sealed class LineTranslationReveal(ISettingsStore settings)
{
    public int? RevealedCue { get; }
    public string? Toggle(SubtitleDisplayMode mode, int? currentCue);     // 返回提示文字或 null
    public void OnManualPause(SubtitleDisplayMode mode, int? currentCue);
    public void OnCurrentCueChanged(int? currentCue, bool isPaused);
}
// SubtitleLinePresenter：Present(Cue cue, SubtitleDisplayMode mode, string? translation, bool isTranslating, bool revealed = false)
// LookupCardBuilder：Build(int cueIndex, SentenceAnalysis analysis, int unitIndex, CueGlossContext? context = null)
public sealed record CueGlossContext(IReadOnlyList<Gloss> Glosses, IReadOnlyList<TextSegment> Segments, ILexicon? Lexicon)
{
    public IReadOnlyList<GlossaryEntry> Glossary { get; init; } = [];   // T10 填充
}
```

`PlayerSubtitles` 构造函数末尾加可选参数 `PlayerTranslations? translations = null, LineTranslationReveal? reveal = null`，加 `public string? ToggleLineTranslation()`、`public void OnManualPause()`。`PlayerLookup` 构造函数加可选参数 `Func<int, CueResult?>? resultFor = null`，加 `public void OnTranslationsChanged()`（重建已打开的卡片）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #39，9fb4d21）

### 实施步骤

- [x] **步骤 1：建分支 `m4/translation-display`，写测试**

- `GlossMatcherTests`：`Matches_surface_word`、`Matches_by_lemma`（单元 `went`，释义 `go`）、`Phrase_gloss_goes_to_phrase_box`（句中短语 `give up on`，释义 term `gave up on` 不匹配原文时仍按短语词条匹配）、`Multiword_gloss_covering_unit_is_used_when_no_single`、`Case_is_ignored`。
- `SubtitleLinePresenterTests` 加 `Original_with_reveal_shows_translation_below`、`Original_with_reveal_untranslated_shows_status`。
- `LineTranslationRevealTests`：`Toggle_shows_then_hides`、`Cue_change_hides_unless_paused`、`Other_modes_return_hint`（`当前模式已显示译文`）、`Manual_pause_reveals_when_enabled`、`Manual_pause_does_nothing_when_disabled`、`Reveal_from_pause_lasts_until_cue_ends`。
- `PlayerTranslationsTests`（假传输层 + `MemoryTranslationStore` + 真 `TranslationQueue`）：`Results_event_updates_result_for`、`Is_translating_only_while_job_active_and_cue_missing`、`Old_config_ready_is_used`。
- `PlayerSubtitlesTranslationTests`：`Bilingual_line_has_translation_text_without_markup`（译文 `<i>你好</i>` 显示为 `你好`）、`Translation_mode_falls_back_to_original_with_tag`、`List_follows_mode`（原文模式只列原文；双语列两者；只显示译文时未翻译的列原文并带标记）、`New_results_refresh_current_line_and_list`。
- `LookupCardBuilderTests` 加：`Translated_with_gloss_shows_context`、`Translated_unlisted_without_gloss_shows_missing_note`（`没有生成这个词的本句释义`）、`Translated_listed_without_gloss_hides_context`、`Phrase_context_line_from_gloss_or_removed`、`Card_with_gloss_pauses`。
- `PlayerViewModelTests` 加：`T_key_toggles_line_translation`、`Manual_pause_reveals_when_setting_on`、`Lookup_pause_does_not_reveal`。

- [x] **步骤 2：运行测试，确认因目标行为尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~GlossMatcherTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~CineGloss.Presentation.Tests.Player"
```

- [x] **步骤 3：实现 Core 与 Presentation**

- `GlossMatcher` 按“本句中”匹配。
- `PlayerTranslations`：`SetTrack` 时 `Display = queue.Display(track.SourceHash)`；订阅 `queue.Changed`，只处理本 `mediaId` 或本 `SourceHash` 的事件，经 `dispatcher.Post` 重算 `Display` 后触发 `Changed`；`IsTranslating` 用 `queue.Snapshot(mediaId)` 的状态（排队、准备、翻译中）且 `ResultFor == null`。
- `PlayerSubtitles`：`SetSelectedTrack` 时调 `translations.SetTrack`；`translations.Changed` → `RebuildListItems()`、`RefreshCurrentLines(force: true)`；行和列表按 `SubtitleLinePresenter.Present(cue, Mode, CueText.ForDisplay(result.Translation), isTranslating, revealed)` 生成（列表不传 `revealed`）；当前条目变化时调 `reveal.OnCurrentCueChanged`。
- `LookupCardBuilder`：按“卡片‘本句中’规则”；`PausesPlayback` = 有词条 或 有短语框 或 “本句中”框有释义内容。`PlayerLookup` 在 `ForLine` 时把该条 `CueResult` 和分段交给 `Build`。
- `PlayerViewModel.Handle`：`ShowLineTranslation` → `subtitles.ToggleLineTranslation()` 的提示显示为 toast；`TogglePlay` 且当前在播放（将要暂停）时，在 `SetPaused(true)` 后调 `subtitles.OnManualPause()`。
- `SettingsViewModel` 加 `ShowTranslationOnManualPause`。

- [x] **步骤 4：实现 App.Windows 部分**

- `PlayerPage.StartIfReady`：从服务取 `TranslationQueue`，构造 `PlayerTranslations`、`LineTranslationReveal`，传给 `PlayerSubtitles`、`PlayerLookup`（`resultFor` = `translations.ResultFor`），页面卸载时 `Dispose`。
- “译”按钮：放在 `CardLayer`，文字 `译`，13 px，内边距 6,2，底 `#33FFFFFF`；只在“只显示原文”模式、鼠标位于当前原文行矩形（横向外扩 48 px）内时显示在行右侧 8 px、垂直居中；字幕位移、换句、模式切换时更新或隐藏；点击调用 `ToggleLineTranslation`。
- `LookupCardView`：“本句中”框按 `ContextBox.IsPending` 选两种样式（M3 已定义）；短语框 `ContextText` 为 null 时不显示“本句中：”一行。
- 设置页“字幕”组加 `手动暂停时自动显示译文` `ToggleSwitch`（关 / 开）。

- [x] **步骤 5：重跑步骤 2 的命令，确认通过；构建解决方案无警告**

- [x] **步骤 6：截图检查（不需要译文）**

`CINEGLOSS_DATA_DIR=tmp/appdata-m4-t08`，用合成样片启动：原文模式字幕和下划线与 M3 一致；鼠标移到原文上出现“译”按钮，按 T 显示灰色小字 `未翻译`；切到双语显示 `未翻译`；设置页“字幕”组有新开关。结束本次进程。

- [x] **步骤 7：自审、开 PR、合并（SUB-02、SUB-07、TRN-17、DIC-07）**

- [x] **步骤 8：填写结果并继续下一个任务**

## T09：翻译过程面板与任务标记

**目标与验收：** 右侧面板“翻译过程”页、控制栏翻译按钮、进度条着色、重新翻译确认、重试失败批次 / 此批、未配置与配置错误提示、标题栏后台任务标记、最近观看的翻译状态（roadmap `m4/translate-panel`，TRN-09、TRN-13、TRN-14、TRN-16、TRN-19、TRN-21 的显示部分，UX-TRN-01～06、08～13，UX-BRW-08、UX-BRW-09 的翻译状态）。验收：

- `TranslationPanelViewModelTests` 覆盖主按钮的 5 种状态和未配置、配置错误；标题和说明文字；批次筛选；“重试过”标记；思考 tokens“未提供”；控制栏按钮文字和圆点；
- `TranslationTasksViewModelTests`：有任务时显示 `● 翻译中 <n>`，没有时隐藏；行状态文字；
- 真实接口截图检查（合成样片，用户的 Key）：开始翻译后 1 秒内出现第一批“请求中”（以日志时间戳为准，TRN-13）；面板四块内容；完成后“已翻译”；双语与只显示译文、单句译文、查词卡片“本句中”（SUB-02、SUB-07、DIC-07）；停止与继续只补缺失（TRN-14）；重新翻译确认框文字（TRN-16）；错误模型名时批次显示失败原因和配置错误横幅（TRN-09）；离开播放页后翻译继续完成，标题栏标记出现与消失，最近观看显示翻译状态（TRN-19、UX-BRW-08）；重启软件后日志里没有新的 `translation.request`（TRN-19）。

**依赖与已知事实：** T08 已合并。`SubtitleListPanel.xaml` 有两个标签页，翻译页是占位。`PlayerViewModel.ToggleSidePanel` 打开面板；`ShellPage` 标题栏第 3 列宽 145（窗口按钮）。

**阅读入口：** product-design-player 第 5 节；原型 `translate.html`（颜色、布局、文案）；product-design UX-BRW-08、UX-BRW-09；本计划“规划时补定的细节”的批次编号与行、播放进度条着色、标题栏任务标记、配置错误；协议附录第 5 节（失败文案）。

**Files：**

- Create：`source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs`（含 `BatchRowItem`、`QueueRowItem`、`ProgressSegment`、`MainActionKind`、`BatchFilter`）；`source/CineGloss.Presentation/Shell/TranslationTasksViewModel.cs`；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml(.cs)`
- Modify：`source/CineGloss.Core/Translation/Queue/TranslationQueue.cs`（加 `StatusOf`、`PlanFullTrackBatchCount`）；`source/CineGloss.Presentation/Text/TranslationText.cs`（批次失败、状态文字）；`source/CineGloss.Presentation/Playback/PlayerSession.cs`（`OpenTranslationPanel`）；`source/CineGloss.Presentation/Player/PlayerViewModel.cs`（面板页、停止提示）；`source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs`（`CreateRequest`、进度条带）；`source/CineGloss.Presentation/Recent/RecentItem.cs`、`RecentViewModel.cs`；`source/CineGloss.App.Windows/Controls/SubtitleListPanel.xaml(.cs)`、`Pages/PlayerPage.xaml(.cs)`、`Pages/ShellPage.xaml(.cs)`、`Pages/RecentPage.xaml(.cs)`、`App.xaml.cs`（`OpenPathAsync` 带面板选项）、`AppServices.cs`
- Test：`source/tests/CineGloss.Presentation.Tests/Player/TranslationPanelViewModelTests.cs`；`source/tests/CineGloss.Presentation.Tests/Shell/TranslationTasksViewModelTests.cs`；修改 `Recent/RecentViewModelTests.cs`；`source/tests/CineGloss.Core.Tests/Translation/TranslationQueueTests.cs`（加 `Status_of_media`）
- 允许写入：上述文件。

**Interfaces：**

- Consumes：T06、T08 的成员。
- Produces：

```csharp
// TranslationQueue 加：
public sealed record VideoTranslationStatus(VideoTranslationState State, int Done, int Total, bool IsActive);
public VideoTranslationStatus StatusOf(string mediaId);              // 经 LinkedSourceHash 与 TranslationCache
public int PlanFullTrackBatchCount(IReadOnlyList<Cue> cues);         // 重新翻译确认框里的 n
// PlayerTranslations 加：
public TranslationJobRequest? CreateRequest(string title, int startCue, bool retranslate);
public IReadOnlyList<ProgressSegment> Segments { get; }               // 进度条带
public enum MainActionKind { Start, Continue, Stop, RetryFailed, Translated }
public enum BatchFilter { All, Active, Failed, Done }
public enum SegmentKind { Done, Active, Failed }
public sealed record ProgressSegment(double Start, double Width, SegmentKind Kind);   // 0～1 的比例
public sealed record BatchRowItem(string Label, string StateText, string StateStyle, string RangeText, string MetaText,
    bool IsCurrent, string DetailText, IReadOnlyList<string> Preview, IReadOnlyList<string> FailureLines, bool CanRetry);
public sealed record QueueRowItem(string MediaId, string Title, string StatusText, double Progress, bool IsCurrentVideo);
public sealed partial class TranslationPanelViewModel : ObservableObject, IDisposable
{
    public TranslationPanelViewModel(string mediaId, TranslationQueue queue, PlayerTranslations translations,
        Func<bool, TranslationJobRequest?> createRequest, IUiDispatcher dispatcher);
    public MainActionKind MainAction { get; }  public string MainButtonText { get; }  public bool IsMainEnabled { get; }
    public bool ShowNotConfigured { get; }  public string? ConfigurationErrorText { get; }
    public string Title { get; }  public string Description { get; }  public string ProgressText { get; }
    public IReadOnlyList<string> Stats { get; }  public IReadOnlyList<ProgressSegment> Segments { get; }
    public BatchFilter Filter { get; set; }  public IReadOnlyList<BatchRowItem> Rows { get; }
    public IReadOnlyList<QueueRowItem> Queue { get; }
    public string ControlButtonText { get; }  public ControlDot Dot { get; }          // enum ControlDot { None, Running, Done }
    public string? ExecuteMain();                                                     // 返回提示（如 “已停止”）
    public bool CanRetranslate { get; }  public string RetranslateConfirmText { get; }
    public void Retranslate();  public void RetryBatch(string label);
}
public sealed partial class TranslationTasksViewModel(TranslationQueue queue, IUiDispatcher dispatcher) : ObservableObject, IDisposable
{
    public bool IsVisible { get; }  public string BadgeText { get; }  public IReadOnlyList<QueueRowItem> Items { get; }
}
// PlayerSession 加：public bool OpenTranslationPanel { get; init; }
// RecentItem 加：string TranslationText
```

**文字（逐字使用）：**

| 位置 | 文字 |
| --- | --- |
| 主按钮 | `开始翻译`；`继续翻译（已完成 <p>%）`；`停止翻译`；`重试失败的批次（<n>）`；`已翻译` |
| 标题 | `未翻译`；`部分翻译（来自缓存）`；`正在准备剧集背景…`；`翻译中`；`排队中`；`已停止`；`已停止：有批次失败`；`已停止：配置错误`；`已翻译`；`已翻译（来自旧配置：换了模型或软件更新，点“重新翻译”可按当前配置重翻）` |
| 说明 | 未翻译 `点“开始翻译”后，从当前播放位置开始翻译`；部分 `已有 <x> 条以前翻译过；点“继续翻译”只补齐缺少的条目`；翻译中 `<n> 批请求中 · 播放位置附近优先`；排队中 `前面还有 <n> 个视频`；已停止 `未发出的批次不再发送，已完成的已存入缓存`；已翻译 `全部完成，已存入缓存，断网也能看` |
| 进度 | `<done> / <total> 条 · <p>%` |
| 统计 | `批次 <a> / <b> 完成`（有失败时加 ` · <c> 失败`）；`用时 <m:ss>`；`本次 token 输入 <x.x>k`；`输出 <y.y>k（含本句释义和背景）`；`思考 <z.z>k` 或 `思考 未提供`；`缓存命中 <h.h>k` 或 `缓存命中 未提供` |
| 未配置横幅 | `还没有配置 AI 接口，无法翻译` + 按钮 `去设置` |
| 批次状态 | `等待`、`请求中`、`重试中 <n>/3`、`成功`、`缓存`、`失败`、`已拆分`、`已取消` |
| 批次行 | 范围 `条目 <a>–<b>`；耗时 `<s.s> 秒`，重试成功的前加 `重试过 · `；缓存行详情 `以前翻译过，直接使用缓存，不发请求。`；详情 `已收到 <r> / <t> 条 · token 输入 <i> / 输出 <o> · 思考 <z|未提供> · 耗时 <s.s> 秒`；当前位置标 `当前播放位置`；按钮 `重试此批` |
| 筛选 | `全部`、`进行中`、`失败`、`已完成` |
| 队列 | 标题 `后台翻译任务`；行状态 `进行中`、`排队中`、`已完成`、`未进行`；本集行名后加 `（本集）`；注明 `退出播放页后继续翻译；关闭软件时停止，下次启动不自动继续。` |
| 控制栏按钮 | `翻译 · <p>%`；`翻译中 <p>%`（蓝点闪烁）；`已翻译`（绿点） |
| 更多菜单 | `重新翻译整集`（小字 `独立操作，会重新产生费用`） |
| 重新翻译确认 | 标题 `重新翻译整集？`；正文 `会重新请求全部 <n> 批，产生费用。新译文全部成功之前，继续显示现有译文；重新翻译失败时，也不会覆盖现有译文。`；按钮 `取消`、`重新翻译` |
| 停止提示 | toast `已停止` |
| 最近观看 | `翻译中 <p>%`、`已翻译`、`部分翻译`、`未翻译` |

**失败与回滚：** 截图检查用 `CINEGLOSS_DATA_DIR=tmp/appdata-m4-t09` 和用户的 Key；检查错误模型名时只在该数据目录的设置里改，检查完改回（凭据不动）。

**结果：** 完成（PR #40，831f9bd）

### 实施步骤

- [x] **步骤 1：建分支 `m4/translate-panel`，写测试**

- `TranslationPanelViewModelTests`（真 `TranslationQueue` + 假传输层）：`Never_translated_shows_start`、`Partial_shows_continue_with_percent`、`Running_shows_stop`、`Failures_show_retry_count`、`Ready_shows_translated_disabled`、`Old_config_title`、`Not_configured_disables_and_warns`、`Config_error_banner_text`、`Stop_returns_toast`、`Filter_failed_only`、`Retried_success_meta`、`Reasoning_not_provided_text`、`Current_position_row_marked`、`Retranslate_confirm_counts_full_track_batches`、`Control_button_text_and_dot`。
- `TranslationTasksViewModelTests`：`Hidden_without_jobs`、`Badge_counts_active_jobs`、`Row_status_texts`（`翻译中 第 2 / 5 批`、`正在准备剧集背景`、`排队中`）。
- `RecentViewModelTests` 加 `Translation_text_per_status`。
- `TranslationQueueTests.Status_of_media`。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~TranslationTasksViewModelTests|FullyQualifiedName~RecentViewModelTests"
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TranslationQueueTests"
```

- [x] **步骤 3：实现 Presentation 与 Core 扩展**

主按钮规则（UX-TRN-02）：未配置 → 置灰；任务排队 / 准备 / 翻译中 → `Stop`；显示来源为 `CurrentReady` 或 `OldConfig` → `Translated`（置灰）；任务结束且有失败批次 → `RetryFailed`；有部分结果（`Partial`）或任务已停止 → `Continue`；否则 `Start`。`ExecuteMain`：`Start`/`Continue` → `queue.Start(createRequest(false))`；`Stop` → `queue.Stop`，返回 `已停止`；`RetryFailed` → `queue.RetryFailed`。`CreateRequest` 的起点为当前播放位置的 `ReferenceIndex`。播放位置变化（跳转超过一条）时调用 `queue.UpdatePosition`。

- [x] **步骤 4：实现 App.Windows 部分**

- `TranslationPanel` 按原型布局：顶部横幅 → 汇总卡片（标题、说明、按批次着色的进度条、进度、统计两列、主按钮、`更多 ▾`）→ 批次卡片（筛选、列表，点行展开）→ 后台翻译任务卡片。颜色取原型 `:root` 变量（`--ok #3ccf7f`、`--accent #4c7dff`、`--bad #ff6b6b`、`--warn #f2b040`）和 `.c-*` 标签样式；背景区（UX-TRN-07）留到 T10。
- `SubtitleListPanel` 去掉占位，承载 `TranslationPanel`；加 `ShowTranslationTab()`。
- `PlayerPage`：控制栏“面板”按钮左边加翻译按钮（圆点 8 px + 文字），点击打开面板并切到翻译页；进度条下方加 3 px 条带按 `Segments` 画矩形；`PlayerSession.OpenTranslationPanel` 为真时页面加载后打开翻译页；`去设置` 按钮导航到设置页的 AI 翻译组；重新翻译用 `ContentDialog`。
- `ShellPage` 标题栏右侧（第 3 列左边）加任务标记按钮和 Flyout；点任务行调用 `App.OpenPathAsync(path, root, openTranslationPanel: true)`。
- `RecentPage` 行的说明加 ` · <翻译状态>`。
- `AppServices` 注册 `TranslationTasksViewModel` 单例；`RecentViewModel` 的工厂传入 `queue.StatusOf` 的文字转换。

- [x] **步骤 5：重跑步骤 2 的命令，确认通过；构建解决方案无警告**

- [x] **步骤 6：真实接口截图检查**

前提：用户的 Key 已保存（T07 已确认）。`CINEGLOSS_DATA_DIR=tmp/appdata-m4-t09`，用合成样片（`tmp/samples/` 下 `New-TestSamples.ps1` 生成的 mkv，不存在时先运行该脚本）启动。依次：

1. 打开面板翻译页：标题 `未翻译`、主按钮 `开始翻译`；截图。
2. 点 `开始翻译`：日志里该任务 `translation.job … state=queued` 与第一条 `translation.request` 的时间差 ≤ 1 秒（TRN-13）；截图批次列表有“请求中”。
3. 等完成：标题 `已翻译`、控制栏 `已翻译` 绿点、进度条带全绿；截图。
4. 切双语、只显示译文各截图一次（SUB-02）；回到原文模式按 T 显示当前句译文，换句后消失（SUB-07）；指向一个非基础词，卡片显示蓝色“本句中”（DIC-07）；截图。
5. 打开 `更多 ▾ → 重新翻译整集`：确认框文字逐字核对后点 `取消`（TRN-16）。
6. 在设置里把模型名改为 `deepseek-nonexistent`，对样片点 `重新翻译整集` → 确认：批次显示 `失败`，展开看到 `配置错误：模型不存在，请检查模型名`，顶部出现配置错误横幅；截图（TRN-09）。模型名改回 `deepseek-flash`。界面仍显示原有译文（TRN-08）。
7. 停止与继续用第二个合成样片 `tmp/samples/sample.mp4`（20 条）：先在设置的“高级”里把第一批条数设为 10、之后每批设为 20，使它分成 2 批；开始翻译后立刻点 `停止翻译`，toast `已停止`，记下面板上的已完成条数 d；再点 `继续翻译`：日志里停止之后新的 `translation.request` 的 `cues` 之和等于 20 − d（TRN-14）。检查完把两项改回 40、150。
8. 对 mp4 再点 `重新翻译整集` 后立刻点“返回”离开播放页：外壳标题栏显示 `● 翻译中 1`，Flyout 有一行；等完成后标记消失；最近观看里显示 `已翻译`（TRN-19、UX-BRW-08、UX-BRW-09）。
9. 关闭软件再启动，等 10 秒：日志里重启后没有新的 `translation.request`（TRN-19）。

每张截图读图核对上述文字；结束本次进程。

- [x] **步骤 7：自审、开 PR、合并（TRN-09、TRN-13、TRN-14、TRN-16、TRN-19、TRN-21）**

- [x] **步骤 8：填写结果并继续下一个任务**

## T10：文件名识别与剧集背景

**目标与验收：** `FileNameIdentifier`、`series_key` 和 `media_item` 识别字段；剧集背景与对照表的准备、存储、锁定、注入请求；DeepSeek 搜索与首次确认；面板背景区；查词卡片的对照表回退（roadmap `m4/series-context`，TRN-18，LIB-05 的识别部分，UX-TRN-07）。验收：

- `FileNameIdentifierTests` 覆盖“规划时补定的细节”的 `series_key` 规则和 architecture-player 6.2 的 4 条规则：`Show.Name.S01E02.1080p.WEB-DL.x264.mkv`（剧集，`tv:show name`，季 1 集 2）、`show_name.1x02.mkv`、`Show.2005.S01E01.mkv`（`tv:show 2005`）、`Show.Name.S05E02.2015.2160p.WEB-DL.x265.mkv`（年份不进键，`Year=null`）、`Season 02\Show.Name.E05.mkv`（季 2 集 5）、`Season 03\Show.Name.S02E05.mkv`（季号冲突 → 识别失败）、`Movie.Name.2019.1080p.BluRay.x264-GRP.mkv`（电影，`movie:movie name 2019`）、`1917.2019.2160p.mkv`（片名 `1917`）、`2012.mkv`（片名 `2012`，无年份）、`random clip.mkv`（电影，`movie:random clip`）；
- 迁移 0006 后，已有的 `media_item` 在下次 `GetOrAdd` 或 `Find` 时补全识别字段；
- `SeriesContextPreparerTests`：已有可用背景时直接复用、不发请求；没有时生成并保存修订 1；不允许搜索或服务不是 DeepSeek 时没有搜索请求（TRN-18）；搜索失败时照常生成；60 秒限时到时记为“失败，已跳过”并返回 null；解析失败同样；超长背景和超量对照表被截断；
- `TranslationQueueTests` 加：同一 `series_key` 的第二集开始翻译时不再生成背景（`series.context status=reused`），两集的请求里 `glossary` 相同（TRN-18）；背景失败时照常翻译，修订锁定为“无”；继续翻译同一修订时不重试背景；
- 面板背景区（UX-TRN-07）和首次搜索确认框按“规划时补定的细节”；设置页 ⑧ 开关；
- 真实检查：真实片源第 2 集开始翻译（打开搜索并允许）→ 背景区 `已生成`，对照表有条目，`series.context` 日志 `searches` ≥ 2；第一批完成后停止。

**依赖与已知事实：** T09 已合并。`SqliteMediaItemRepository.GetOrAdd(identity)` 由 `PlaybackLauncher.Prepare` 调用；`MediaItem(Id, Path, Size, LastWriteTimeUtc, Title)`。

**阅读入口：** architecture-translation 第 8 节；architecture-player 6.2；appendix-prompt 第 3 节；协议附录第 6 节；本计划“规划时补定的细节”的 `series_key`、搜索查询词、首次搜索确认、背景请求；原型 `translate.html` 的 `#bgCard`。

**Files：**

- Create：`source/CineGloss.Core/Library/MediaIdentification.cs`（`MediaKind`、`MediaIdentification`、`FileNameIdentifier`）；`source/CineGloss.Core/SeriesContext/ISearchProvider.cs`、`ISeriesContextStore.cs`、`SeriesContextPrompt.cs`、`SeriesContextPreparer.cs`；`source/CineGloss.Infrastructure/Translation/DeepSeekSearchProvider.cs`；`source/CineGloss.Infrastructure/Storage/Migrations/0006_media_identity.sql`；`source/CineGloss.Infrastructure/Storage/SqliteSeriesContextStore.cs`
- Modify：`source/CineGloss.Core/Library/MediaItem.cs`（加 `MediaIdentification? Identification`）；`source/CineGloss.Infrastructure/Storage/SqliteMediaItemRepository.cs`；`source/CineGloss.Core/Translation/Queue/TranslationQueue.cs`、`TranslationJob.cs`、`TranslationSnapshots.cs`（背景阶段、`Context` 状态、`JobSnapshot.ContextRecord`）；`source/CineGloss.Presentation/Player/Translation/PlayerTranslations.cs`（构造函数加可选参数 `IMediaItemRepository? media = null`；`CreateRequest(string title, int startCue, bool retranslate, bool allowSearch = false)` 带 `SeriesRequest`；暴露锁定的对照表 `IReadOnlyList<GlossaryEntry> Glossary`）、`TranslationPanelViewModel.cs`（背景区）；`source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs`（对照表回退）；`source/CineGloss.Presentation/Settings/TranslationSettingsViewModel.cs`（`WebSearch`）；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml(.cs)`（背景区、确认框）、`Pages/SettingsPage.xaml(.cs)`、`AppServices.cs`
- Test：`source/tests/CineGloss.Core.Tests/Library/FileNameIdentifierTests.cs`；`source/tests/CineGloss.Core.Tests/SeriesContext/SeriesContextPreparerTests.cs`；`TranslationQueueTests.cs`（加用例）；`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteSeriesContextStoreTests.cs`、`SqliteMediaItemRepositoryTests.cs`（加用例）；`source/tests/CineGloss.Infrastructure.Tests/Translation/DeepSeekSearchProviderTests.cs`；`source/tests/CineGloss.Presentation.Tests/Player/TranslationPanelViewModelTests.cs`（背景区用例）、`LookupCardBuilderTests.cs`（`Glossary_fallback_for_unlisted`）
- 允许写入：上述文件。

**Interfaces：**

- Consumes：T01～T09 的成员。
- Produces：

```csharp
public sealed record SearchHit(string Title, string Url, string Snippet);                 // Core.SeriesContext
public interface ISearchProvider { Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct); }
public sealed record SeriesContextSources(bool UsedSearch, int SearchResults);
public sealed record SeriesContextRecord(string SeriesKey, int Revision, bool IsReady, string Background,
    IReadOnlyList<GlossaryEntry> Glossary, SeriesContextSources Sources, DateTimeOffset CreatedUtc);
public interface ISeriesContextStore
{
    SeriesContextRecord? LatestReady(string seriesKey);
    SeriesContextRecord? Latest(string seriesKey);
    SeriesContextRecord? Find(string seriesKey, int revision);
    SeriesContextRecord Save(string seriesKey, bool isReady, string background, IReadOnlyList<GlossaryEntry> glossary, SeriesContextSources sources, DateTimeOffset now);
}
public sealed class SeriesContextPreparer(IChatTransport transport, ISearchProvider search, ISeriesContextStore store,
    ISettingsStore settings, IDelay delay, IClock clock, IAppLog log)
{
    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);
    public Task<SeriesContextRecord?> PrepareAsync(SeriesRequest request, ModelProfile profile, bool allowSearch, CancellationToken ct);
}
public sealed class DeepSeekSearchProvider(HttpMessageHandler handler, ISecretStore secrets, HttpChatTransportOptions options) : ISearchProvider, IDisposable;
// TranslationQueue 构造函数末尾加：SeriesContextPreparer? preparer = null, ISeriesContextStore? contexts = null
```

迁移 0006：

```sql
ALTER TABLE media_item ADD COLUMN kind TEXT;
ALTER TABLE media_item ADD COLUMN identified_title TEXT;
ALTER TABLE media_item ADD COLUMN year INTEGER;
ALTER TABLE media_item ADD COLUMN season INTEGER;
ALTER TABLE media_item ADD COLUMN episode INTEGER;
ALTER TABLE media_item ADD COLUMN series_key TEXT;
ALTER TABLE media_item ADD COLUMN identify_version INTEGER;
CREATE TABLE series_context (
  series_key TEXT NOT NULL,
  revision INTEGER NOT NULL,
  status TEXT NOT NULL CHECK (status IN ('ready','failed')),
  background TEXT NOT NULL,
  glossary TEXT NOT NULL,         -- JSON [{"s":…,"t":…,"n":…}]
  sources TEXT NOT NULL,          -- JSON {"search":true,"results":7}
  created_utc INTEGER NOT NULL,
  PRIMARY KEY (series_key, revision)
);
```

`identify_version` 为 null 或小于 `FileNameIdentifier.Version`（1）时重新识别并写回；识别失败写 `kind = NULL`、`identify_version = 1`。

**失败与回滚：** 真实检查用 `CINEGLOSS_DATA_DIR=tmp/appdata-m4-t12`（T12 接着用），只翻第一批后停止。搜索接口或背景请求失败时界面应显示“失败，已跳过”，这本身是被检查的行为，记录后继续。

**结果：** 完成（PR #41，f202f46）。真实搜索成功 3 次，背景就绪，首批 40 条已缓存。

### 实施步骤

- [x] **步骤 1：建分支 `m4/series-context`，写测试**

本任务“目标与验收”列出的测试，另加：`SqliteSeriesContextStoreTests.Revisions_increment_and_latest_ready_skips_failed`、`Glossary_round_trip`；`SqliteMediaItemRepositoryTests.Identification_is_written_on_add`、`Existing_rows_are_backfilled`；`DeepSeekSearchProviderTests.Request_body_and_mapping`（地址 `https://api.deepseek.com/v1/tools/search`，请求体 `query`、`count`、`need_content:false`，`Snippet` 取 `summary`）、`Long_query_is_truncated_to_128`、`Errors_are_classified`；`TranslationPanelViewModelTests.Context_section_states`、`Context_sources_text`；`SeriesContextPreparerTests.Search_queries_contain_only_title_year_season`（断言查询串只由剧名、年份、季号和固定词组成）。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~FileNameIdentifierTests|FullyQualifiedName~SeriesContextPreparerTests|FullyQualifiedName~TranslationQueueTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteSeriesContextStoreTests|FullyQualifiedName~SqliteMediaItemRepositoryTests|FullyQualifiedName~DeepSeekSearchProviderTests|FullyQualifiedName~SqliteMigratorTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~LookupCardBuilderTests"
```

- [x] **步骤 3：实现识别与存储**

- `FileNameIdentifier.Identify(path)`：按 architecture-player 6.2 和“`series_key`”规则。季集标记：文件名里先 `S(\d{1,2})E(\d{1,3})`，再 `(\d{1,2})x(\d{2,3})`，两侧为边界（非字母数字或开头结尾）；父目录名匹配 `^Season\s*(\d{1,2})$`（不区分大小写）时只补季号，此时文件名里的 `E(\d{1,3})` 也算集号；两处季号不同 → 返回 null。剧名 = 标记前的文字，点号和下划线换成空格；剧名末尾的年份 `(19|20)\d{2}` 留在剧名里并作 `Year`。电影：去掉已知标签（`480p`、`720p`、`1080p`、`2160p`、`4K`、`WEB-DL`、`WEBRip`、`BluRay`、`BDRip`、`HDTV`、`REMUX`、`x264`、`x265`、`H.264`、`H.265`、`HEVC`、`AVC`、`HDR`、`HDR10`、`DV`、`DDP5.1`、`DD5.1`、`AAC`、`Atmos`，不区分大小写）和末尾 `-组名`，取第一个标签之前的文字；末尾年份作 `Year`，去掉年份后片名为空时片名保留原样、`Year` 为 null。`FileNameIdentifier.Version = 1`。
- `SqliteMediaItemRepository`：新增行时写识别字段；读到 `identify_version` 为 null 或过期的行时重新识别并写回。
- `SqliteSeriesContextStore`：`Save` 的修订号为该键已有最大值 + 1。

- [x] **步骤 4：实现背景准备并接进队列**

- `SeriesContextPreparer.PrepareAsync`：有 `LatestReady` → 写 `series.context status=reused` 返回它；否则在 60 秒限时内（`Task.WhenAny(工作, delay.DelayAsync(TimeLimit))`，到时取消工作）：`allowSearch` 且设置 `WebSearch` 打开且 `profile.Provider == DeepSeek` 时按“搜索查询词”依次搜索（单次失败记日志后继续）；再按 appendix-prompt 第 3 节发一次请求，按“背景请求”解析和截断；成功保存 `isReady=true` 并返回；任何失败保存 `isReady=false` 并返回 null。
- `TranslationJob`：新建修订且 `request.Series` 不为 null 时，状态 `PreparingContext`、`Context=Generating` → 准备 → 锁定 `GlossaryLock(seriesKey, revision)` 或 null；继续已有修订时按它锁定的修订从 `contexts.Find` 取对照表。`BatchWork.Glossary` 由锁定的记录生成。背景请求的 usage 计入任务 token 合计。
- `PlayerTranslations.CreateRequest`：从 `IMediaItemRepository.Find(mediaId)` 的识别结果生成 `SeriesRequest`（识别失败时为 null）；`AllowSearch` 由调用方传入。

- [x] **步骤 5：实现界面**

- 面板背景区（UX-TRN-07）：标题 `剧集背景与人名术语对照表`，状态标签 `未生成` / `生成中` / `已生成` / `失败，已跳过`；默认折叠；展开后来源行 `整部剧共用，每部剧只生成一次。来源：模型知识` + （用过搜索时）`、DeepSeek 搜索（<n> 条结果）`；对照表三列（原文、译名、备注）；剧情背景框 `剧情背景（可能剧透，点击显示）`，默认模糊（`Opacity` 0.15 的文字上叠半透明遮罩），点击切换。
- 首次搜索确认框：按“首次搜索确认”在调用 `queue.Start` 之前弹出。
- 设置页 ⑧ 开关，服务不是 DeepSeek 时置灰。
- `PlayerLookup`：未收录词没有释义时，若锁定的对照表里有 `Source` 与单元原文（不区分大小写）相同的项，“本句中”显示 `<Target>（对照表）`。

- [x] **步骤 6：重跑步骤 2 的命令，确认通过；构建解决方案无警告**

- [x] **步骤 7：真实检查**

`CINEGLOSS_DATA_DIR=tmp/appdata-m4-t12`；设置里打开“联网搜索剧集资料”。用 `Start-App.ps1 -File <第 2 集路径>` 打开真实片源第 2 集（路径只在命令行里，从 `CLAUDE.local.md` 读出）→ 翻译过程 → `开始翻译` → 确认框文字核对后点 `允许并记住` → 背景区先 `生成中` 后 `已生成`，展开有对照表；日志 `series.context … status=ready … searches=3`（或 2）；第一批成功后点 `停止翻译`。截图只在本地读图，不提交。结束本次进程。

- [x] **步骤 8：自审、开 PR、合并（TRN-18、LIB-05 的识别部分）**

- [x] **步骤 9：填写结果并继续下一个任务**

## T11：导出双语字幕

**目标与验收：** 面板 `更多 ▾ → 导出双语字幕`，导出 SRT 或 ASS（roadmap `m4/export`，TRN-11，架构第 10 节）。验收：

- `BilingualExporterTests`：SRT 的序号、时间格式 `00:00:02,000 --> 00:00:04,000`、`原文\n译文`、没有译文只写原文、原文多行保持；ASS 的固定头部、`Default` 与 `CG-Translation` 样式、原轨是 ASS 时沿用 `RawAss` 字段并追加 `\N{\rCG-Translation}<译文>`、非 ASS 原轨用 `Default` 和 `\N`、译文里的花括号换成全角；
- `ExportPlaybackTests`（libmpv 集成测试，`vo=null`、`ao=null`）：在合成样片上加载导出的 SRT 和 ASS，跳到第 2 条开始时间后 0.5 秒，引擎字幕文本同时含原文和译文（TRN-11）；
- 截图：菜单项、保存对话框、导出后的 toast `已导出：<文件名>`；没有任何译文时菜单项置灰。

**依赖与已知事实：** T10 已合并。`MpvPlaybackEngineTests` 已在 CI 用合成样片和 libmpv 运行；`PlaybackState.EngineSubtitle` 给出引擎字幕的开始时间和文本；`IPlaybackEngine.AddSubtitleFile`。`Microsoft.Windows.Storage.Pickers.FileOpenPicker(windowId)` 已在 `VideoFilePicker` 使用，同一命名空间有 `FileSavePicker`。

**阅读入口：** architecture-translation 第 10 节；本计划“规划时补定的细节”的导出；`MpvPlaybackEngineTests.cs`、`EngineTestExtensions.cs`；`VideoFilePicker.cs`。

**Files：**

- Create：`source/CineGloss.Core/Translation/Export/BilingualExporter.cs`；`source/CineGloss.App.Windows/Files/SubtitleExportPicker.cs`
- Modify：`source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs`（`CanExport`、`Export(string format)` 返回文件内容和建议文件名）；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml(.cs)`
- Test：`source/tests/CineGloss.Core.Tests/Translation/BilingualExporterTests.cs`；`source/tests/CineGloss.Infrastructure.Tests/Translation/ExportPlaybackTests.cs`；`TranslationPanelViewModelTests.cs`（`Export_disabled_without_results`、`Export_file_name`）
- 允许写入：上述文件。

**Interfaces：**

- Consumes：T06 的 `TranslationDisplay`；T08 的 `PlayerTranslations`。
- Produces：`BilingualExporter`（见“共享接口”）；`public sealed record ExportFile(string SuggestedName, string Extension, string Content)`；`TranslationPanelViewModel.CanExport`、`ExportFile? Export(string extension)`（`"srt"` 或 `"ass"`）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。导出文件写到 `tmp/m4-t11/`。

**结果：** 完成（PR #42，5516147）。两种导出格式均通过 libmpv 回读和 WinUI 保存检查。

### 实施步骤

- [x] **步骤 1：建分支 `m4/export`，写测试**

```csharp
[Fact] public void Srt_has_original_then_translation()
{
    var srt = BilingualExporter.ToSrt([new Cue(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Hello.\nThere.", null)],
        new Dictionary<int, CueResult> { [0] = new(0, "你好。\n那边。", []) });
    Assert.Equal("1\r\n00:00:02,000 --> 00:00:04,000\r\nHello.\r\nThere.\r\n你好。\r\n那边。\r\n\r\n", srt);
}
```

（SRT 行尾用 `\r\n`。）另加本任务“目标与验收”列出的 ASS 用例和 `ExportPlaybackTests.Srt_shows_both_lines`、`Ass_shows_both_lines`。

- [x] **步骤 2：运行测试，确认因目标类型尚未实现而失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~BilingualExporterTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~ExportPlaybackTests"
```

- [x] **步骤 3：实现导出和界面**

`更多 ▾` 菜单加 `导出双语字幕` 子菜单 `SRT`、`ASS`（小字 `srt 或 ass`）；`SubtitleExportPicker` 用 `FileSavePicker(windowId)`，`SuggestedFileName` 为建议名，类型选项 `SRT 字幕 (*.srt)` 或 `ASS 字幕 (*.ass)`；写入 UTF-8 带 BOM；成功后 toast `已导出：<文件名>`，失败 toast `导出失败`。

- [x] **步骤 4：重跑步骤 2 的命令，确认通过；构建解决方案无警告**

- [x] **步骤 5：截图检查**

`CINEGLOSS_DATA_DIR=tmp/appdata-m4-t09`（T09 已翻译合成样片），打开样片 → 翻译过程 → `更多 ▾ → 导出双语字幕 → SRT`，保存到 `tmp/m4-t11/`：截图菜单、对话框、toast；用 `head` 看文件开头的序号、时间、两行。再导出 ASS 一次。用一个未翻译的样片确认菜单项置灰。

- [x] **步骤 6：自审、开 PR、合并（TRN-11）**

- [x] **步骤 7：填写结果并继续下一个任务**

## T12：用户检查与 M4 收尾

**目标与验收：** 用默认预设在应用里完整翻译真实片源两集并记录数据；用户完成需要眼睛判断的检查；验收表走完一遍；记录写摘要；`status.md` 标 M4 完成；计划状态标已完成。只改文档，直接提交到 `main`。

**依赖与已知事实：** T11 已合并。`tmp/appdata-m4-t12` 里已有第 2 集的背景和第一批译文（T10）。

**阅读入口：** `acceptance.md`、`record.md`；`docs/status.md`；roadmap 2.5 和 M4 收尾段落。

**Files：**

- Modify：`docs/tasks/2026-11-28-m4-translation/acceptance.md`、`record.md`、`plan/plan.md`（结果行、计划状态）；`docs/status.md`
- Interfaces：不适用。

**失败与回滚：** 只改文档。某项不通过时照实记“失败”，在 `status.md`“未完成”写一条并向用户提出修复任务；M4 只在失败项修复并复测通过后才标完成，否则 `status.md` 写“M4 进行中：等待 <修复任务>”。

**结果：** 完成。真实片源两集全部翻译，最终失败批次均为 0，用户检查 U01–U03 通过。[验收表](../acceptance.md)

### 实施步骤

- [x] **步骤 1：完整翻译两集并记录**

`CINEGLOSS_DATA_DIR=tmp/appdata-m4-t12`。打开第 2 集 → `继续翻译`，等到 `已翻译`；记下面板统计（用时、各类 tokens）、失败批次数、`translation.failure` 日志条数。再打开第 3 集 → `开始翻译`：日志 `series.context … status=reused`；等到 `已翻译`，同样记录。按闲时 / 忙时价格估算费用。数字写进 record.md“T12 整集翻译”节（不写字幕内容）。

- [x] **步骤 2：交给用户检查**

在回复里给出启动命令（PowerShell，`$env:CINEGLOSS_DATA_DIR='E:\watch\tmp\appdata-m4-t12'` 后运行 `scripts/Start-App.ps1`）和检查单，等用户给出结果：

- **U01 译文与释义质量**：第 2 集任选约 5 分钟，用双语模式看；查 10 个非基础词或短语看“本句中”。判断：译文是否准确通顺、释义是否贴合本句、人名地名是否像官方译名。
- **U02 人名一致**：第 2、3 集各看几处主要人名、地名，译法是否一致；翻译过程页的对照表是否合理（剧情背景默认模糊）。
- **U03 交互与观感**：控制栏翻译按钮、翻译过程页、单句译文（T 键和“译”按钮）、手动暂停自动显示译文（设置里打开后）、标题栏任务标记、导出的双语字幕在其他播放器里能否正常显示。

- [x] **步骤 3：登记验收、记录和状态**

`acceptance.md` 每项写“通过 / 失败 / 未验证”和日期；`record.md` 开头写 3～5 行摘要；`status.md`：阶段表写 M4 完成及链接，“进行中任务”改为“无”，下一步写 M5 手柄计划；计划状态改为 `已完成（<日期>，最终 SHA <T11 的 SHA>）`。

- [x] **步骤 4：自审并提交推送到 `main`**

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T12 步骤 1，再在步骤 2 等用户的检查结果；任务之间不询问是否继续，不在中途结束回复。
- 必须停下的情况：只限“执行授权”节列出的三类。停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；
  - T11 的结果和 T12 的收尾随 T12 的提交；
  - 不另写执行日志。
- 中断恢复：以复选框和“结果”行为断点，先只读核对现场（`git status`、`git branch -a`、`gh pr list --state all`、`cmdkey /list:CineGloss*`），已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。每个代码任务在自己的 `m4/*` 分支上提交，PR 合并后回到 `main`。
  - 只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 规划时改动的文档若执行开始时还没提交，按 T01 步骤 1 直接提交到 `main`。
  - 未列入“执行授权”的 push、发布或部署不执行。
