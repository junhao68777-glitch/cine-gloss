# T06 TMDB 条款与媒体库文件名识别
用途：确定用户自带 TMDB Key 的发布条件，并为 V1 媒体库选出可维护的识别和扫描方案。
更新：2026-11-27（UTC+8）

## 结论

- V1 媒体库可先按本地规则识别文件并保留原路径。推荐按文件名、季目录和剧集目录识别片名及季集，启动时遍历并与本地索引比较，运行时可加监听。[Jellyfin 剧集命名][jf-tv]、[Kodi 单集与多集命名][kodi-tv]、[Microsoft FileSystemWatcher][watcher]。
- TMDB 可作为自带 Key 的可选资料源候选。官方 FAQ 对有署名的非商业使用免费，正式条款仍限制缓存、许可转授、用途及标识。用户自行申领可避免分发或共享同一 Key（推断）。是否允许用户给本开源客户端自行申领，以及同一应用内的独立媒资展示是否落入 AI 条款，仍需 TMDB 书面确认。[API 条款 §1、§2、§3][terms]、[开发者 FAQ][faq]。
- TRN-18 的“TMDB 资料参与模型生成整剧背景或对照表”直接触及 §1.C 和 §2.A。在拿到书面许可前，建议不将 TMDB 返回的片名、简介、角色等数据传给模型，也不转成提示词、摘要或嵌入后再传。对独立媒体库接入一并确认范围。如果暂不能启用，沿用文件名和本地截帧，翻译仍可继续（推断）。[API 条款][terms]。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| 本地命名规则与截帧 | 离线可浏览和播放，原路径可追溯 | 命名含糊时需手选，只有本地资料 | 支持 LIB-01、LIB-03、LIB-04，并提供 LIB-02 回退（推断）。 |
| 有条件启用 TMDB，使用用户的 Read Access Token | 可补齐片名、简介、海报、评分和角色 | 依赖网络及条款许可，中文角色名覆盖有限 | 补充 LIB-02。若用于 TRN-18，须先取得相应用途许可（推断）。[API 条款][terms] |
| 启动枚举比对索引，辅以运行时监听 | 能发现关机期间的文件变化，平时可按事件更新 | 枚举有 I/O 开销，监听漏事件后需重扫 | 支持 LIB-01 的启动增量更新（推断）。[Microsoft FileSystemWatcher][watcher] |

### 凭据、限速与请求

- 后台提供 v3 API Key 和 **API Read Access Token**。v3 Key 作为 `api_key` 查询参数用于 v3。Read Access Token 作为 `Authorization: Bearer …` 请求头，可用于 v3、v4。应用级认证文档称两种方式对相关接口提供同等访问能力。V1 推荐只提示用户填 **API Read Access Token**，减少配置歧义，并避免把密钥放进常见会记录的 URL（推断）。密钥走系统安全存储，诊断日志遮蔽认证头。[应用级认证][auth]。
- 旧 `40 次/10 秒` 限速已于 2019-12-16 停用。官方说现有上限约为 `40 次/秒`，会变，收到 HTTP `429` 必须尊重。建议后台队列限制并发，对相同片名/季合并请求，遇 `429` 延迟（有 `Retry-After` 时按其等待）并做有上限重试。无 Key、无网、凭据失败或资料缺失时可立即显示本地结果（推断）。[限速说明][rate]、[开发者 FAQ][faq]。

| 数据 | 参考端点（前缀 `/3`） | 用法 |
| --- | --- | --- |
| 电影候选 | `GET /search/movie` | 传清洗后的 `query` 和 `language=zh-CN`。有可信年份时，用年份缩小或排序结果。比对 `title`、`original_title` 与上映年份。 [电影搜索][movie-search] |
| 剧集候选 | `GET /search/tv` | 传剧名 `query` 与 `language=zh-CN`，必要时用 `first_air_date_year`。同时比较 `name`、`original_name` 及首播年份。 [剧集搜索][tv-search] |
| 剧集、季与集 | `GET /tv/{series_id}`、`GET /tv/{series_id}/season/{season_number}`、`GET /tv/{series_id}/season/{season_number}/episode/{episode_number}` | 传 `language=zh-CN` 请求当地语言片名和简介，按数值季集号对照，季详情可一次返回该季的集列表。 [剧集详情][tv-details]、[季详情][season-details]、[集详情][ep-details] |
| 演员和角色 | `GET /movie/{movie_id}/credits`、`GET /tv/{series_id}/aggregate_credits`、`GET /tv/{series_id}/season/{season_number}/episode/{episode_number}/credits` | 电影和单集看 `cast[].character`，整剧看 `cast[].roles[].character`，按集补客串。官方语言文档明确指出人名和角色本地化有缺口，`zh-CN` 无法保证返回简体角色名。保留原文并允许空值，无中文时用可用的原始资料或请求 `en-US`（推断）。 [语言][lang]、[电影演职员][movie-credits]、[剧集汇总演职员][tv-credits]、[单集演职员][ep-credits] |
| 评分 | `GET /search/movie`、`GET /tv/{series_id}` | 电影候选的 `results[]` 和整剧详情的顶层对象均提供 `vote_average`（平均分）与 `vote_count`（投票数）。建议有投票时才显示平均分，缺字段或投票数为零时留空（推断）。[电影搜索][movie-search]、[剧集详情][tv-details] |
| 海报 | `GET /configuration` + 条目 `poster_path` | 使用官方图片基地址、合适尺寸与返回路径。无海报时用本地截帧。 [TMDB 图片指南][img] |

TMDB 资料可辅助媒资条目显示。“简体中文”是请求偏好，第三方社区译名及角色字段不保证为官方发布译名。对同名或季集矛盾的条目提供候选，缺少可靠结果时保留本地显示（推断）。[剧集搜索][tv-search]、[语言][lang]。

### 文件命名与候选规则

| 建议 V1 输入 | 懂得什么 / 如何避免错合并（推断） |
| --- | --- |
| `Series.Name.S01E02.1080p.WEB-DL.mkv`、`Series Name S1E2.mkv`、`Series Name 1x02.mkv` | 用带边界的显式季集标记提取 `季=1, 集=2`。`1x02` 排在 `SxxEyy` 后，避免把分辨率、编码、年份当季集。标记之前的文字可作剧名线索。 |
| `Series Name (2020)/Season 1/E02.mkv`、`Series Name/Season 01/S01E02.mkv` | 在具名剧集目录下采用 `Season 1` / `Season 01`，季文件夹只能补齐季号。显式集号仍需存在。文件和文件夹的季号冲突时保留本地候选、等待手选，不覆盖。 |
| `Name (2020).mkv`、`Name.2020.1080p.WEB-DL.mkv`、`Name (2020)/Name (2020).mp4` | 在无显式季集时识别电影候选和尾部年份，目录可辅助通用文件名。纯数字片名及无法确定的年份保留原词，避免把《1917》一类片名删空。 |
| `1080p` / `2160p`、`WEB-DL` / `WEBRip`、`BluRay`、`x264` / `x265` | 使用带边界的已知尾部标签名单，仅清洗搜索标题。保存原始文件名与路径。按需要归一化点号、下划线、空格，保留正常标题符号。 |

对照 [Jellyfin 剧集/季和电影命名][jf-tv]、[Jellyfin 电影命名][jf-movie]、[Kodi 季集及 `1x02`][kodi-tv]、[GuessIt 的标题、季集、来源及清晰度示例][guess]。建议独立实现小型规则集。先提取从文件名可确定的信息，再看季与剧集目录，使用库根、剧名、可用年份与可信目录整理本地分组。遇同名同年仍无从区分时保留两个本地项，用户选中 TMDB ID 后只改资料绑定。识别失败的文件也能继续浏览和播放。建议推迟无季号的绝对集数、日期集、多集合并/范围、跨季范围、未编号花絮、特别篇与替代集序、光盘分段和 NFO 等兼容性工作（推断）。[Jellyfin 剧集命名][jf-tv]、[Kodi 多集、特别篇、集序][kodi-tv]。

### 启动扫描与监听

- 推荐后台首次扫描已选根目录，为路径、文件大小、UTC 修改时间建索引。后续启动重新枚举文件及属性，对比索引，仅对新增/变更项解析、抽帧或查资料。已删除项在确认所在根目录扫描成功后标记，离线盘或权限错误保留旧索引。全目录枚举的 I/O 随目录规模增加，但能发现程序未运行期间的改动。mtime 与长度只用于快速判断。保留人工重扫入口，遍历时避免重解析点循环，库加载不阻塞主界面（推断）。
- Windows `FileSystemWatcher` 适合作为运行时加速。对通知去抖，等文件写入稳定再处理；将溢出、网络盘重连等情况交给局部或全量重扫。微软文档说明常见操作会产生多事件、缓冲溢出会漏事件，单独使用监听无法恢复离线期间的变化。移动/改名可根据可信旧新路径和文件身份记录关联，无法确定时避免破坏播放历史（推断）。[Microsoft FileSystemWatcher][watcher]。

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| LIB-01 | 满足 | 方案包含已选目录首次扫描、启动后台对比索引和手动重扫。使用文件与目录信息识别电影、剧集、季、集，未匹配文件仍可播放。 |
| LIB-02 | 部分 | 接口覆盖海报、片名、简介、评分（`vote_average`、`vote_count`）和角色名。自带 Key 及 AI 播放器中独立展示的条款仍待确认。无 Key 时省略 TMDB 请求，缺资料或请求失败时用文件名、截帧回退。[电影搜索][movie-search]、[剧集详情][tv-details]、[API 条款][terms] |
| LIB-03 | 满足 | 用户可查看候选并改选，更新资料绑定和缓存。文件路径、文件内容、字幕和播放记录保持独立。 |
| LIB-04 | 满足 | 库外播放走相同的本地命名规则，历史按本地文件关联。未在已选库目录内的文件只登记历史。 |
| TRN-18 | 部分 | TMDB 内容用于模型生成背景和对照表前需书面许可。待澄清期间可使用本地信息、用户输入和已授权的背景来源，缺背景时照常翻译。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| TMDB API（非商业与凭据） | §1.A 授予可撤销、非独占、不可转让、不可转授的有限许可。§1.C 要求如实表明应用身份。FAQ 说明合规署名的非商业使用免费且无 SLA。 | 不随包分发凭据。逐用户申请凭据及本项目的公开桌面集成待书面确认。获准后按真实应用身份指导用户申领。收费或广告等商业化按 §2.A 先签书面协议（推断）。 | [API 条款][terms]、[FAQ][faq] |
| TMDB API（AI 用途） | §1.C 限制在机器学习或 AI 应用中使用 API 或内容，训练只是其中一例。§2.A 商业授权举例包含互动或会话问答及 LLM。 | 将内容交给模型及在同一 AI 播放器中独立展示均待书面澄清。用户自带凭据和非商业使用的适用范围一并确认（推断）。 | [API 条款][terms] |
| TMDB 资料与海报 | §1.C 规定从 TMDB 取得的信息缓存最长六个月。§1.D 要求授权终止时停用并立即清缓存。 | 获准使用后，建议记录 `fetched_at` 并设更短有效期。过期时重新获取或清除，离线用本地资料。播放历史独立存储，TMDB ID 的保留边界待确认（推断）。 | [API 条款][terms]、[缓存公开讨论][cache-forum] |
| TMDB 标识与署名 | §3 要求显著展示声明和许可标识。FAQ 建议放在 About/Credits。标识显著程度不得高于应用标识，须保持批准色、比例和方向。 | 若获准使用，建议在「关于」页采用下方的正式条款长版并可另附中文，补齐现有设计的简短声明（推断）。 | [API 条款 §3][terms]、[FAQ][faq]、[标识规范][logos] |
| Jellyfin Emby.Naming | Jellyfin 仓库许可证为 GPL-2.0 文本。 | V1 参考公开命名文档，独立写规则。源码与整套正则暂不随包分发（推断）。 | [命名源码][jf-code]、[Jellyfin LICENSE][jf-license] |
| Kodi | GPL-2.0-or-later。 | V1 参考公开命名文档，独立写规则。暂不随包分发 Kodi 代码（推断）。 | [Kodi LICENSE][kodi-license] |
| GuessIt | 开发分支许可证为 LGPL v3。 | 可参考公开输入与输出示例。引入需遵守 LGPL 并带来 Python 运行时与依赖负担，V1 暂不随包分发（推断）。 | [GuessIt LICENSE][guess-license] |

正式署名文案为 `This application uses TMDB and the TMDB APIs but is not endorsed, certified, or otherwise approved by TMDB.` [API 条款 §3][terms]

## 待用户决定

1. 先将 TMDB 接入列为待确认，还是在发布前向 TMDB 申请书面澄清/授权？确认项包括开源桌面应用逐用户自带 Key、AI 播放器内的独立资料展示及模型背景用途。建议 TRN-18 先将 TMDB → 模型作为受许可约束的可选项。
2. 是否同意 V1 仅识别表内显式单集格式和基本电影名，暂缓绝对集数、日期集、范围、多集、特别篇与替代集序？如果用户实际资料库常用其中某种命名，优先拿自造同格式文件名补测试。

## 未核实

- 未获得 TMDB 对本项目使用方式的书面回复。公开条款、FAQ 和支持讨论可以界定问题，不能替代授权。正式发布前建议确认上述范围，也确认缓存清理和保留 TMDB ID 的边界。
- 未调用带凭据 API。本轮仅查阅公开接口定义。后续用获准的真实访问和小样本验证 `zh-CN` 的字段填充、角色及海报覆盖、评分缺失或零投票时的显示、限速回退和资料改选效果。
- 文件名识别与几十万文件的扫描耗时未实测。后续用代表性合成文件名及 Windows 本地盘、可拔盘和网络盘验证冲突、启动耗时和监听溢出回退。

## 来源

以下均访问于 2026-11-27。

[terms]: https://www.themoviedb.org/api-terms-of-use
[faq]: https://developer.themoviedb.org/docs/faq
[logos]: https://www.themoviedb.org/about/logos-attribution
[auth]: https://developer.themoviedb.org/docs/authentication-application
[rate]: https://developer.themoviedb.org/docs/rate-limiting
[lang]: https://developer.themoviedb.org/docs/languages
[img]: https://developer.themoviedb.org/docs/image-basics
[movie-search]: https://developer.themoviedb.org/reference/search-movie
[tv-search]: https://developer.themoviedb.org/reference/search-tv
[tv-details]: https://developer.themoviedb.org/reference/tv-series-details
[season-details]: https://developer.themoviedb.org/reference/tv-season-details
[ep-details]: https://developer.themoviedb.org/reference/tv-episode-details
[movie-credits]: https://developer.themoviedb.org/reference/movie-credits
[tv-credits]: https://developer.themoviedb.org/reference/tv-series-aggregate-credits
[ep-credits]: https://developer.themoviedb.org/reference/tv-episode-credits
[cache-forum]: https://www.themoviedb.org/talk/6ac663597ca2844b5f25e72b
[jf-tv]: https://jellyfin.org/docs/general/server/media/shows/
[jf-movie]: https://jellyfin.org/docs/general/server/media/movies/
[jf-code]: https://github.com/jellyfin/jellyfin/tree/master/Emby.Naming
[jf-license]: https://github.com/jellyfin/jellyfin/blob/master/LICENSE
[kodi-tv]: https://kodi.wiki/view/Naming_video_files/Episodes
[kodi-license]: https://github.com/xbmc/xbmc/blob/master/LICENSE.md
[guess]: https://github.com/guessit-io/guessit
[guess-license]: https://github.com/guessit-io/guessit/blob/develop/LICENSE
[watcher]: https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemwatcher?view=net-10.0

- [TMDB API 条款][terms]、[开发者 FAQ][faq]、[标识规则][logos]、[缓存公开讨论][cache-forum]。
- [TMDB 应用认证][auth]、[限速][rate]、[语言][lang]、[图片][img]。
- [电影搜索][movie-search]、[剧集搜索][tv-search]、[剧集详情][tv-details]、[季详情][season-details]、[集详情][ep-details]、[电影演职员][movie-credits]、[剧集汇总演职员][tv-credits]、[单集演职员][ep-credits]。
- [Jellyfin 剧集命名][jf-tv]、[电影命名][jf-movie]、[命名源码][jf-code]、[许可证][jf-license]。
- [Kodi 季集命名][kodi-tv]、[许可证][kodi-license]、[GuessIt 仓库][guess]、[许可证][guess-license]、[Microsoft FileSystemWatcher][watcher]。
