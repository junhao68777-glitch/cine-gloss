# T07 搜索 API 与 DeepSeek 联网能力
用途：为 V1 的可选剧集背景检索推荐搜索服务，并澄清 DeepSeek 模型与搜索接口的关系。
更新：2026-11-27（UTC+8）

## 结论

- 建议 V1 优先接入 **DeepSeek 独立 Search API**，按剧集需要搜索可核对的中文译名和背景。用户配置搜索服务后才发起请求。独立接口直接返回标题、链接和片段，可以与用户在 TRN-01 配置的任何 OpenAI 格式翻译模型搭配。发布前需确认用户在公开桌面客户端运行时自带凭据的适用条款。[DeepSeek Search & Fetch][ds-search]、[DeepSeek 开放平台条款 §1.1、§2.2][ds-terms]。
- 第二候选是**博查 Web Search**。它提供中文搜索示例和结构化片段，本机这次两个博查域名均收到 HTTP 响应。建议在确认条款、验证认证调用，并用同一批剧集对比来源质量后，再决定是否纳入 V1（推断）。两个服务均失败或用户未启用时，沿用模型已有知识和本地信息继续翻译。[博查接口][bocha-api]、[博查条款][bocha-terms]。
- 接口草案为 `ISearchProvider.SearchAsync(string query, int maxResults, CancellationToken ct)`，用 `Task<IReadOnlyList<SearchHit>>` 异步返回结果，`SearchHit` 为 `(Title, Url, Snippet)`。适配器处理认证和字段映射，上层区分空结果与调用失败。翻译开始前先复用已有的整剧背景和对照表。首次准备时，若已配置并启用搜索，翻译等待该剧一次有时限的搜索和背景准备，成功后带上背景和对照表。未配置搜索仍可用已有资料和模型知识准备背景。缺少可用背景或准备失败时，照常翻译（推断）。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| DeepSeek 独立 Search API | 返回结构化结果，可搭配任意兼容翻译模型 | 需单独配置，按有效请求计费，接入条件待确认 | 保留 TRN-01 的模型配置，支持 TRN-18 可选搜索（推断）。[Search & Fetch][ds-search] |
| DeepSeek 模型触发搜索 | 模型可按需检索并给出引用 | 依赖厂商扩展，工具结果计入模型 token | 可作为 TRN-18 的厂商适配选项，通用模型配置仍遵循 TRN-01（推断）。[Web Tools][ds-web]、[定价][ds-price] |
| 博查独立 Web Search | 有中文接口示例和结构化片段 | 多维护一套适配，条款与影视搜索质量待验证 | 作为 TRN-18 的第二候选（推断）。[接口][bocha-api]、[条款][bocha-terms] |

### DeepSeek 的两种联网方式

| 方式 | 参数与结果 | 计费与适用情形 |
| --- | --- | --- |
| 客户端调用独立 Search API | `POST https://api.deepseek.com/v1/tools/search`，Bearer。JSON `query` 为 1–128 个 Unicode 字符，`count` 为 1–50（默认 10），`need_content` 默认 `false`。`results[]` 提供 `title`、`url`、`snippet`。支持 `lang:zh,en`、`site:` 等查询运算符。独立 `POST /v1/tools/fetch` 可读取指定网页。 | Search 和 Fetch 分别为 0.75 美元/千次成功请求。搜索仅 HTTP 200 且结果非空的请求收费。未查到常设免费额度。V1 只用 Search 的片段即可先试查，控制查询内容、结果数和预算。[接口说明][ds-search]、[官方定价][ds-price]。 |
| DeepSeek 模型触发服务端联网 | 用 `deepseek-flash`，在 Messages、Responses 或 Chat Completions 的 `tools` 里声明 `deepseek_web_search`。模型按需决定是否搜索，可输出引用。启用思考时可多步搜索并打开网页。`deepseek_read_url` 用于读取输入中的链接。普通 `function` 工具调用需由客户端执行相应函数。 | 2026-11-18 12:00（UTC+8）起，模型触发的内置搜索和网页读取免按次工具费，结果追加到模型上下文并计入 token。Chat Completions 的工具、检索过程和引用字段包含 DeepSeek 扩展。若选这条路线，需在 DeepSeek 适配器中显式集成。[Web Tools][ds-web]、[官方定价][ds-price]。 |

官方于 **2026-11-13** 宣布把 DeepSeek App 的搜索和深度思考搜索等体验开放给 API 用户。现行接口同时支持可独立调用的结构化搜索以及与 App 类似的模型触发搜索。[发布公告][ds-news]、[Web Tools][ds-web]、[Search & Fetch][ds-search]。

### 候选服务、报价与中文证据

价格为调研日可查的公开报价。表中中文能力记录来自接口说明、小样本或作者评价。尚缺用同一批影视查询、同一标注标准的跨服务公开对比。[中文技术查询对照][baidu-opinion]、[单机使用记录][china-opinion]、[Brave 等服务横评][brave-opinion]。

| 服务 | REST 与收费 | 中文能力的公开证据与取舍 |
| --- | --- | --- |
| DeepSeek | 独立 `POST /v1/tools/search`，Bearer，0.75 美元/千次成功请求。 | 官方支持 `lang:zh` 和中文域名查询。公开对比文章来自竞争供应商，称未找到独立 API 基准。中文剧名准确度待测。[接口][ds-search]、[定价][ds-price]、[第三方对比][parallel]。 |
| 博查（Bocha） | 现行官方 `POST https://api.bocha.cn/v1/web-search`，Bearer。`data.webPages.value[]` 给 `name`、`url`、`snippet`，`summary=true` 可增加摘要。按量 0.036 元/次。官网列出 1,000 次、有效期三个月的免费试用包，领取资格和可用性待确认。 | 官方有中文查询示例。公开使用记录认为博查中文优于其测试环境里的 Tavily，但未提供可复现的影视查询集，报价也以官方页为准。[接口][bocha-api]、[定价][bocha-price]、[公开使用记录][china-opinion]。 |
| Tavily | `POST https://api.tavily.com/search`，Bearer，`results[].content` 为片段。每月 1,000 免费积分，按量 0.008 美元/积分，`basic` 1 积分、`advanced` 2 积分。 | 支持 `language=zh-cn` 加权，另可启用严格语言过滤。百度开发者中心文章评价为“不错”，展示的主要是技术查询。可在正式样本中比较，当前优先级低于前两家（推断）。[接口][tavily-api]、[定价][tavily-price]、[公开评价][baidu-opinion]。 |
| Brave Search API | `GET https://api.search.brave.com/res/v1/web/search`，`X-Subscription-Token`，`web.results[].description` 为片段。Search 产品卡列 5 美元/千次及每月 5 美元额度。 | 官方有 `country`、`search_lang`、`ui_lang` 参数。公开横评给中文“良好”，未列原始中文查询或结果，且套餐数字与现行产品卡不同。本机根域名此次超时。[接口][brave-api]、[定价][brave-price]、[公开评价][brave-opinion]。 |
| Exa | `POST https://api.exa.ai/search`，`x-api-key` 或 Bearer，返回 `results[]` 并可请求 highlights。Starter 每月 10 美元积分，Lite 4 美元/千次，Auto 7 美元/千次，均含每次前 10 条。 | 百度开发者中心文章认为 Exa 的中文语义检索优于 Tavily，公开用例是技术内容，无法外推到官方中文译名或同名剧区分。[接口][exa-api]、[定价][exa-price]、[公开评价][baidu-opinion]。 |
| SerpApi | `GET https://serpapi.com/search.json`，用 `engine=google` 或 `engine=baidu`，`api_key` 查询参数，映射 `organic_results[].snippet`。免费 250 次/月，Starter 25 美元/月含 1,000 次。 | 百度引擎包装可补充中文索引（推断）。有公开文章列出中文索引用途并报告站点可达，未提供中文准确率。由于认证放在 URL 查询参数，适配器如引入须清理整条请求 URL 的日志。[接口][serp-api]、[百度引擎][serp-baidu]、[定价][serp-price]、[公开使用记录][china-opinion]。 |
| Perplexity Search API | `POST https://api.perplexity.ai/search`，Bearer。`results[]` 包含标题、网址、片段。标准 5 美元/千次，Fast Search 1 美元/千次。按成功 HTTP 请求计费，成功但无结果和批量查询均按请求计。未查到常设免费额度。 | 官方提供语言过滤和国家偏好。未找到适用于当前独立 Search API 的可核对中文影视质量评测。本机根域名此次超时。[接口][pplx-api]、[定价][pplx-price]。 |
| Microsoft Bing Web Search API | Microsoft 已在 **2025-08-11** 停用 Bing Search APIs，旧 REST、免费额度和价格均不适用于接入。微软指向 Azure AI Agents 的 Grounding with Bing Search。 | 不纳入 V1。传统端点根地址仍返回 HTTP 状态，不能证明已停用的业务可用。[微软退役公告][bing]。 |

### 本机匿名 HTTPS 实测

2026-11-27 13:21–13:25（UTC+8）逐个请求根地址，命令为 `curl -sS -o NUL -w "%{http_code} %{time_total}" --max-time 15 <URL>`。原始输出位于 `E:\watch\tmp\research\G02\reach.txt`。**只代表本机此刻的网络环境**。收到 HTTP 状态表示到相应根地址有 HTTP 响应。状态码 `000` 表示这次未收到 HTTP 响应。根路径、认证、业务可用性和搜索时延须分别判断。

| 根地址 | HTTP | 总耗时（秒） | curl 退出码 |
| --- | ---: | ---: | ---: |
| `https://api.deepseek.com` | 401 | 0.110815 | 0 |
| `https://api.tavily.com` | 200 | 1.331181 | 0 |
| `https://api.search.brave.com` | 000 | 15.001896 | 28（超时） |
| `https://api.exa.ai` | 404 | 1.454757 | 0 |
| `https://serpapi.com` | 200 | 1.077390 | 0 |
| `https://api.bocha.cn`（现行官方文档） | 404 | 0.216440 | 0 |
| `https://api.bochaai.com`（较早接入文档所列） | 404 | 0.220647 | 0 |
| `https://api.perplexity.ai` | 000 | 15.014623 | 28（超时） |
| `https://api.bing.microsoft.com`（旧域名） | 404 | 0.237156 | 0 |

### 在字幕流程中使用搜索的建议（推断）

- 只在用户配置并启用该搜索服务，且同一部剧尚无可用背景时查询。若引入多个服务，分别取得用户同意。用清理后的片名、年份和季号构造短查询。先查发行方、播出平台或版权方公告，标题归属不明时保留候选和来源。逐条字幕、文件路径、原始文件名、用户原始问题及 IP 不作为查询参数。DeepSeek 可选 `ori_question`、`localization` 均省略。仅配置翻译凭据时，搜索保持关闭。[DeepSeek 请求字段][ds-search]。
- 同一部剧的并发翻译请求共用一次背景准备。先复用已有对照表。首次准备时，翻译等待有时限的搜索和背景生成尝试，成功后各集共用该对照表。未配置搜索时可用已有资料准备背景，也可直接走无背景路径。搜索失败、没有结果或准备超时后，可走无背景路径继续翻译。
- 对外部片段按不可信输入处理，只读标题和片段，不开放其它工具。仅在条款允许的情况下持久化必要出处或从搜索结果导出的项目资料。没有可靠来源的译名标为待确认。后续可用同名剧、旧剧及只能找到非官方译名的剧集，比较前五条的官方来源命中、错误同名率、超时和单次费用。

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| TRN-01 | 满足 | 保留可自定义的 OpenAI 格式模型地址、凭据和模型名。选择 DeepSeek 独立搜索时仍可使用其他兼容模型翻译。若另做模型内置搜索，单独标注厂商扩展。[Web Tools][ds-web] |
| TRN-02 | 满足 | 方案把翻译和搜索凭据按配置分开保存在系统安全存储，单独启用搜索，并遮蔽日志中的认证头和带认证查询参数的 URL。 |
| TRN-18 | 部分 | 配置并启用搜索时，翻译前等待该剧一次有时限的搜索和背景准备，成功后整剧共用背景及对照表。未配置搜索时可用已有资料和模型知识准备背景。无可用背景时照常翻译，包括搜索无结果或失败、准备失败或超时等情况。优先查发行方或播出平台的译名。搜索结果提交给模型的条件和实际影视查询质量待核实。 |

## 许可证与条款

以下按公开桌面开源应用的「每位用户自行申请并在运行时配置凭据、客户端直连服务」场景审视。运行时安全存储可以避免把凭据随程序发布。发布许可仍以服务方条款和书面确认为准（推断）。

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| DeepSeek | §1.1 允许按约定面向终端集成。§2.2 禁止共享、公开 Key 或将其暴露在客户端代码中。 | 公开桌面运行时自带 Key 待确认。还需核实公开应用安全检查义务。 | [开放平台条款][ds-terms] |
| 博查 | §3 许可不可转让。§8.1 禁止共享、公开 Key 或将其暴露在客户端代码中。§4.2 要求对终端查询和结果履行内容治理义务。 | 自带 Key 的公开桌面集成待确认，需澄清客户端和各持证用户的责任。 | [服务协议][bocha-terms] |
| Tavily | §3.1–§3.2 允许符合条件的 Customer Applications 集成，包括受支持的第三方应用。许可限内部业务用途，且不可转让、转授。§3.4–§3.5 规定终端用户相关责任。 | 自带 Key 的公开桌面集成及内部业务用途条款的适用范围待确认。 | [平台条款][tavily-terms] |
| Brave | §3 允许按约定在 Customer Applications 中使用。仅可短期存储运行所需的结果，禁止结果转分发，限制创建、评估或改进 AI 模型或服务等用途。§4 规定 Key 分享、终端书面约定和隐私告知。 | 公开桌面自带 Key 和片段用作模型输入均待确认。搜索结果不可随包分发。 | [服务条款][brave-terms] |
| Exa | 通用条款限制未经同意转售、出租或转授服务。 | 公开桌面自带 Key 待确认，需核对选用套餐及 API 专用约定。 | [服务条款][exa-terms] |
| SerpApi | 通用条款 §2 限制未经书面同意复制、出售或转售服务。 | 公开桌面自带 Key 待确认，需核对各上游引擎结果的处理条件。 | [法律文件][serp-terms] |
| Perplexity | API 条款 §1–§2 将 Key 视为保密信息。Customer Applications 内使用受限于不可转让、不可转授的许可。Search Addendum 涵盖终端输入。 | 公开桌面自带 Key 待确认，需核对把结果交给其他厂商模型的条件。 | [API 条款][pplx-terms]、[Search Addendum][pplx-addendum] |

## 待用户决定

1. “‘先只支持 DeepSeek’是指 (a) 还是 (b)？” (a) V1 的搜索只对接 DeepSeek。官方已开放独立 Search API，也可让 DeepSeek 模型在生成时触发联网，推荐用独立接口并保留 TRN-01 的通用模型配置。(b) V1 的 AI 服务先只对接 DeepSeek。可将 DeepSeek 设为预设并保留 OpenAI 格式自定义入口。若要限制模型只能用 DeepSeek，需要明确修订 TRN-01。[发布公告][ds-news]、[Web Tools][ds-web]、[Search & Fetch][ds-search]。
2. 是否允许首版纳入第二家搜索服务。若确有需要，建议先审核博查条款并对比实际影视样本，再决定是否加适配器。
3. 是否在搜索确认和隐私说明中列出发送的字段，以及处理多个地区官方中文译名时优先采用哪个发行地区。

## 未核实

- 所有搜索服务的带凭据业务调用、实际费用结算、用户从中国大陆不同网络的稳定性均未验证。本组只获准匿名测域名根地址。后续由主对话另行授权，用各用户独立凭据、公开样本和明确预算验证接口。Brave 与 Perplexity 此次超时，需换时间和受支持网络对照。
- 缺少可复现的中文影视搜索横评。公开文章多为少量技术或新闻样本。BrowseComp-ZH 衡量整套代理的中文联网问答表现，也无法归因到单个独立搜索 API。接入前以同一批影视查询、地区和人工标注比较。[BrowseComp-ZH][browsecomp]。
- 未获供应商对本项目公开客户端的自带 Key、终端用户责任、片段进入外部模型和持久化条件的书面确认。明确场景后分别向所选服务核实。Brave 的实际账户套餐、博查试用包、DeepSeek 和 Perplexity 可能存在的活动资格均须以各自后台为准。

## 来源

以下来源访问日期均为 2026-11-27。

- [DeepSeek 开放 App 联网体验的公告][ds-news]、[Search & Fetch][ds-search]、[Search 接口参考][ds-reference]、[Web Tools][ds-web]、[官方定价][ds-price]、[开放平台条款][ds-terms]。
- [博查接口][bocha-api]、[官方定价][bocha-price]、[服务协议][bocha-terms]、[较早的第三方接入文档][bocha-previous]。
- [Tavily 接口][tavily-api]、[积分说明][tavily-price]、[平台条款][tavily-terms]。
- [Brave 接口][brave-api]、[价格页][brave-price]、[服务条款][brave-terms]。
- [Exa 接口][exa-api]、[价格页][exa-price]、[服务条款][exa-terms]。
- [SerpApi 接口][serp-api]、[百度引擎接口][serp-baidu]、[价格页][serp-price]、[法律文件][serp-terms]。
- [Perplexity Search 接口][pplx-api]、[价格页][pplx-price]、[API 条款][pplx-terms]、[Search Addendum][pplx-addendum]。
- [Microsoft Bing Search APIs 退役公告][bing]。
- [百度开发者中心技术查询对照][baidu-opinion]、[iTech 国内服务器使用记录][china-opinion]、[Brave 等服务的公开横评][brave-opinion]、[Parallel 的对比文章][parallel]、[BrowseComp-ZH 论文][browsecomp]。

[ds-news]: https://api-docs.deepseek.com/news/news261113/
[ds-search]: https://api-docs.deepseek.com/guides/search/
[ds-reference]: https://api-docs.deepseek.com/api/search/
[ds-web]: https://api-docs.deepseek.com/guides/web_tools/
[ds-price]: https://api-docs.deepseek.com/quick_start/pricing/
[ds-terms]: https://cdn.deepseek.com/policies/en-US/deepseek-open-platform-terms-of-service.html
[bocha-api]: https://docs.bocha.cn/api/web-search
[bocha-price]: https://docs.bocha.cn/pricing
[bocha-terms]: https://open.bochaai.com/terms-of-service
[bocha-previous]: https://github.com/voidmuse-dev/voidmuse/blob/main/doc/zh/bochaSearchConfig.md
[tavily-api]: https://docs.tavily.com/documentation/api-reference/endpoint/search
[tavily-price]: https://docs.tavily.com/documentation/api-credits
[tavily-terms]: https://www.tavily.com/terms
[brave-api]: https://api-dashboard.search.brave.com/documentation/services/web-search
[brave-price]: https://brave.com/search/api/
[brave-terms]: https://api-dashboard.search.brave.com/documentation/resources/terms-of-service
[exa-api]: https://exa.ai/docs/reference/search
[exa-price]: https://exa.ai/docs/admin/pricing
[exa-terms]: https://exa.ai/terms
[serp-api]: https://serpapi.com/search-api
[serp-baidu]: https://serpapi.com/baidu-search-api
[serp-price]: https://serpapi.com/pricing
[serp-terms]: https://serpapi.com/legal#terms-of-service
[pplx-api]: https://docs.perplexity.ai/docs/search/quickstart
[pplx-price]: https://docs.perplexity.ai/docs/getting-started/pricing
[pplx-terms]: https://www.perplexity.ai/hub/legal/perplexity-api-terms-of-service
[pplx-addendum]: https://www.perplexity.ai/hub/legal/perplexity-api-terms-of-service-search
[bing]: https://learn.microsoft.com/en-us/lifecycle/announcements/bing-search-api-retirement
[baidu-opinion]: https://developer.baidu.com/article/details/9973699
[china-opinion]: https://www.cnblogs.com/itech/p/19918043
[brave-opinion]: https://www.vpnt.top/ai-search-api-comparison/
[parallel]: https://parallel.ai/articles/deepseek-search-api-vs-parallel
[browsecomp]: https://arxiv.org/html/2504.19314v1
