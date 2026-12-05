# 架构：媒体库

用途：媒体库的技术方案：数据模型、扫描与扫描进度、识别、截帧与技术信息、TMDB 资料、变化通知；总览见 [architecture.md](architecture.md)，播放见 [architecture-player.md](architecture-player.md)，剧集背景见 [architecture-translation.md](architecture-translation.md) 第 8 节。
更新：2026-12-05（电影文件名识别括号里的年份；加第 2.1 节扫描进度的目标规则；之前：换肤时补全 TMDB 资料：标语、标题 Logo、分级、导演编剧作曲、演员头像、集简介，以及资料版本和按 ID 重新获取）。

## 1. 数据模型（LIB-01、LIB-03）

- `library_root`：用户添加的文件夹（路径不区分大小写唯一、添加时间、上次扫描时间）。
- `library_title`（作品）：电影一条、剧一条。`group_key` 唯一，取文件名识别出的 `series_key`；识别失败时为 `file:<媒体 ID>`，类型记为电影，片名用文件名。作品上存 TMDB 绑定和资料：TMDB ID、资料状态（`pending` / `matched` / `unmatched` / `failed`）、是否手动改选、显示片名、原名、简介、评分、类型、日期、时长、季数、海报、背景图和标题 Logo 文件名、角色名、中英文标语、分级及其地区、评分人数、制片国家、导演、编剧、作曲、主创（剧）、演员表（JSON：人物 ID、姓名、角色、头像文件名），以及资料版本 `metadata_version`。列表字段都存 JSON（迁移 `0010_metadata_details`）。
- `library_episode_name`：作品 + 季 + 集 → TMDB 集名、集简介、单集时长。
- `media_item` 增加：`root_id`（为空表示单独打开的文件）、`title_id`、`is_missing`、截帧文件名、技术信息 JSON、探测版本。
- 海报墙只列出至少有一个“`root_id` 非空且未缺失”的文件的作品。单独打开的文件只出现在观看历史和“继续观看”；它所在的文件夹之后被添加时，扫描按路径接管这个条目。
- 作品的“添加时间”取其文件 `created_utc` 的最大值，查询时计算。
- 重新匹配、重新关联都不改媒体 ID，观看历史、字幕缓存、翻译缓存不受影响（LIB-03）。
- 移除文件夹只删 `library_root` 行，`media_item.root_id` 由外键置空；记录保留。

## 2. 扫描（LIB-01）

- 递归枚举 `.mkv`、`.mp4`（扩展名忽略大小写），跳过重解析点、隐藏和系统文件，忽略无权访问的子目录。
- **增量**：路径已在索引里、大小和修改时间（毫秒）相同、识别版本不低于识别链版本、未标记缺失的文件跳过；其余文件重新识别并写入。一次扫描的写入在一个事务里完成。
- **离线**：根目录不存在，或枚举时抛 I/O 或权限异常，本次视为离线，不改索引，不标记删除。根目录在线但文件没找到时标记缺失（从海报墙隐藏，记录保留）；文件重新出现时清除标记。
- **移动后重新关联**：索引里没有的文件，如果某个旧条目的文件名（不含目录，忽略大小写）、大小、修改时间都相同，而旧路径的文件已不存在，就把旧条目改到新路径和新根目录；多个候选取最早创建的。移动硬盘换盘符、改文件夹名后，历史和资料都跟着条目走。
- **时机**：添加文件夹后立即扫描；每次启动扫描全部根目录；“立即重新扫描”扫描全部。所有扫描串行，在后台执行，不阻塞界面；同一根目录排队中的请求合并。
- **监视**：每个根目录一个 `FileSystemWatcher`（含子目录，缓冲 64 KB），只关心目录和 `.mkv` / `.mp4` 文件的事件；事件去抖 2 秒后对整个根目录做一次增量扫描；`Error`（缓冲溢出）时立即重扫。根目录离线时不建监视器，靠下次启动的扫描补上。

### 2.1 扫描进度（UX-BRW-14、设置“媒体库”的文件夹行）

目标规则，尚未实现。

- **一轮扫描**：扫描队列从空变为非空时开始，到队列再次为空时结束。启动扫描、添加文件夹、立即重新扫描、监视器触发的重扫都会开始一轮；扫描进行中又来的请求并入当前这一轮。
- Core `LibraryScanStatus(bool IsScanning, IReadOnlyList<RootScanState> Roots, int Added, int Missing)`；`RootScanState(long RootId, string Path, RootScanPhase Phase, int CheckedFiles)`，`RootScanPhase` 为 `Waiting`、`Scanning`、`Done`、`Offline`。`Roots` 只列这一轮涉及的根目录，按入队顺序。`Added`、`Missing` 是这一轮在线根目录的 `ScanApplyResult.Added`、`Missing` 之和；`Updated`、`Relinked` 不计。一轮结束后保留最后一轮的状态（`IsScanning` 为假），直到下一轮开始。
- `ILibraryService` 加 `LibraryScanStatus ScanStatus { get; }` 和 `event EventHandler? ScanStatusChanged`（在后台线程发出）。阶段变化时立即发出；已检查文件数每 100 个发一次。不调用 `LibraryChanges.Notify()`，避免浏览页为了进度重读仓储。
- `LibraryScanner.ScanAsync(LibraryRoot root, IProgress<int>? checkedFiles, CancellationToken ct)`：枚举时每 100 个文件（含非视频文件）报告一次累计数，结束时报告总数。根目录离线时阶段记为 `Offline`。
- Presentation 的 `ScanIndicatorViewModel`（外壳）读 `ScanStatus`：扫描中显示“扫描媒体库”；一轮结束后显示结果 4 秒再隐藏：`Added`、`Missing` 都为 0 写“媒体库已是最新”，否则“新增 n 个视频”“移除 n 个视频”有几项写几项，用“ · ”连接；4 秒内又开始一轮时回到扫描中。浮层每个文件夹一行：`Scanning`“正在扫描 · 已检查 n 个文件”，`Waiting`“等待扫描”，`Done`“已完成”，`Offline`“无法访问，下次启动时再试”。计时用 `ITimerFactory`。播放页不显示。
- 设置“媒体库”的文件夹行读同一个状态：这一轮里 `Scanning`、`Waiting`、`Offline` 的文件夹分别写“正在扫描 · 已检查 n 个文件”“等待扫描”“无法访问”，其余写“上次扫描：…”；“立即重新扫描”在 `IsScanning` 时不可点。

## 3. 识别（LIB-01、LIB-05）

`FileNameIdentifier` 的规则（T06、D17）：
1. 文件名里的显式季集：先匹配 `S(\d{1,2})E(\d{1,3})`，再匹配 `(\d{1,2})x(\d{2,3})`，两侧必须是边界；标记前的文字作剧名，剧名末尾的年份留在剧名里。
2. 季目录 `Season 1` / `Season 01` 只能补季号，集号仍要来自文件名（此时文件名里的 `E(\d{1,3})` 也算集号）。季号冲突时识别失败。
3. 没有季集标记时按电影处理：从第一个已知标签（`1080p`、`2160p`、`WEB-DL`、`BluRay`、`x264`、`x265` 等）起截掉后面的内容，没有标签时去掉末尾的 `-发布组`；点号、下划线换成空格，再去掉末尾的空格、`-`、`(`、`[`。末尾的年份 `(19|20)\d{2}` 可以不带括号，也可以在圆括号或方括号里，如 `Title.2015`、`Title (2015)`、`Title [2015] 2160p`，三种写法得到同样的片名、年份和 `series_key`；年份前面必须是空格或分隔符，年份就是整个片名时不拆（`1917.2019` 的片名是 `1917`，`2012` 的片名是 `2012`、没有年份）。剧名不认括号里的年份。
4. 识别失败的文件仍可浏览和播放：作为电影作品，用文件名作片名，可以“手动匹配资料”（只搜电影）。V1 不提供季号手选。

**识别链**：扫描只调用 `IMediaIdentifier`。`MediaIdentifierChain` 依次调用各识别器，取第一个非空结果；链的版本是各识别器版本之和，版本变大时下次扫描重新识别。V1 只有 `FileNameMediaIdentifier`；以后的 AI 搜索刮削作为新的识别器排在它后面，不改扫描和展示代码。

**`series_key`**：作品绑定了 TMDB 时用 `tmdb:tv:<id>` 或 `tmdb:movie:<id>`；否则电视剧用 `tv:` 加规范化后的剧名（小写，标点和连续空格换成一个空格），季集标记之后的年份是播出年份，不进键；电影用 `movie:` 加规范化片名和年份（如有）。识别失败的文件没有 `series_key`。翻译的剧集背景和对照表按它共用（TRN-18）；查找已有背景时先查主键，没有再查文件名识别出的键（回退键），所以绑定 TMDB 前生成的对照表仍会被同剧其他集复用。

## 4. 截帧与技术信息（LIB-02）

- 对媒体库里或观看历史里、未缺失、还没有探测结果（或探测版本过旧）的视频，后台串行处理。每个文件用两个短命的 libmpv 句柄：
  - **探测**：`vo=null`、`ao=null`、`pause=yes`、`start=10%`；视频重新配置后读 `video-params`（宽、高、`gamma`）、`duration`、`track-list`；
  - **截帧**：`vo=image`、`ao=null`、`start=10%`、`frames=1`、`vo-image-format=jpg`、`vo-image-jpeg-quality=85`，输出到临时目录，再移到 `Cache\frames\<媒体 ID>.jpg`；SDR 与 HDR 源均使用 `vf=scale=640:-2`（M6 T02 对照实验确认 libmpv 0.42.0 `vo=image` 自带转换优于 `zscale+tonemap=hable` 滤镜串，后者明显偏暗）。
- 每个阶段限时 30 秒。打不开或超时也记下探测版本，不反复重试；文件大小或修改时间变化时清空重做。
- 技术信息：宽高、动态范围（视频轨带 `dolby-vision-profile` 为杜比视界，否则 `gamma` 为 `pq` 是 HDR10、`hlg` 是 HLG，其余 SDR）、第一条音轨的编码和声道数、英文字幕轨数量（按 `SubtitleLanguage` 判断英文）、时长。
- 作品没有海报时，用它最近添加的、有截帧的文件的截帧当海报。

## 5. TMDB 资料（LIB-02、LIB-03）

- **Key**：用户自己的 Key，存在凭据 `CineGloss/tmdb/default`。32 位十六进制按 v3 API Key 放查询参数 `api_key`，其他按 v4 读访问令牌放 `Authorization: Bearer`。日志不写请求 URL 和请求头。没有 Key 时不发任何 TMDB 请求，作品保持 `pending`，媒体库照常可用。
- **接口**：基址 `https://api.themoviedb.org/3/`，请求都带 `language=zh-CN`，单次超时 20 秒，走系统代理。电影：`search/movie?query=&year=`，有年份且没有结果时去掉年份再搜一次；`movie/{id}?append_to_response=credits,images,release_dates,translations`。剧：`search/tv?query=`；`tv/{id}?append_to_response=aggregate_credits,images,content_ratings,translations`；本地有的每一季 `tv/{id}/season/{n}` 取集名、集简介和单集时长。详情请求都带 `include_image_language=en,zh,null`，供挑选 Logo。“测试连接”请求 `authentication`。
- **匹配**：取搜索结果第一条；资料取片名、原名、简介、评分（`vote_average` 为 0 视为没有）和评分人数、类型名、日期、电影时长、季数、制片国家、演员表前 20 个不重复的角色名（给剧集背景）、集名。另取：
  - 标语：`tagline` 为中文标语；英文标语取 `translations` 里的英文条目，美国优先。
  - 标题 Logo：只取 PNG（SVG 不能当位图显示），依次找英文、中文、无语言的，同语言取评分最高的一张。
  - 分级：电影读 `release_dates`（院线上映优先），剧读 `content_ratings`；地区依次取 US、CN、GB，都没有时取第一个有分级的地区，地区代码一并保存。
  - 人员：导演（`Director`）、编剧（`Screenplay`、`Writer`，都没有时才取故事署名）、作曲（`Original Music Composer`、`Music`）各取前 3 个不重复的名字；剧另取 `created_by` 前 3 个作主创。演员取前 10 位（详情页 UX-BRW-12），剧的角色取第一个角色名。
- **图片**：海报 `w342`、背景图 `w1280`、Logo `original`，缓存为 `Cache\posters\tmdb-<movie|tv>-<id>-poster.jpg` / `-backdrop.jpg` / `-logo.png`。演员头像 `w185` 按人物缓存为 `tmdb-person-<人物 ID>.jpg`，多部作品共用一份，已存在就不再下载；头像下载失败只让该演员没有头像。任一图片 404 视为没有这张图，不算作品失败。下载先写到带随机后缀的临时文件再改名，两部作品同时取同一个人的头像也不会互相覆盖。
- **资料版本**：TMDB 取的字段变化时提高 `MetadataVersion.Current`（现为 2）。启动时，已匹配、有 TMDB ID 且 `metadata_version` 低于当前版本的作品按 ID 直接重新获取，不再搜索，手动改选标记保留；失败时保留原有资料和状态，下次启动再试。
- **队列**：后台最多 4 个请求同时进行，同一作品不重复排队。遇 429 按 `Retry-After`（秒，缺省 1 秒）等待，最多重试 3 次；其他错误不重试，作品标 `failed`；没有结果标 `unmatched`，不再自动处理。启动时处理 `pending` 和 `failed`，扫描出新作品后处理 `pending`，保存或更换 Key 后处理 `pending` 和 `failed`。
- **手动改选**（LIB-03）：详情页“重新匹配”按作品类型搜索 TMDB（结果缩略图 `w92`），选中后重新取资料并标记为手动；只改作品行，媒体 ID 不变。
- **剧集背景**：绑定 TMDB 的作品把显示片名、原名、简介、角色名作为 `tmdb` 字段交给剧集背景准备（architecture-translation 第 8 节）。
- 设置“媒体库”组底部注明“影视资料来自 TMDB；本产品与 TMDB 无隶属关系”；“关于”页另放一份（M7）。

## 6. 变化通知

扫描、截帧、TMDB 写入后调用 `LibraryChanges.Notify()`。浏览页在显示时订阅它和翻译队列的变化，用 1 秒的节流器合并后重新读取仓储；设置“媒体库”组同样订阅它来刷新文件夹列表和扫描状态。
