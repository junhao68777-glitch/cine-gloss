# 架构：媒体服务器

用途：接入 Jellyfin、Emby 媒体服务器（SRC-01）的技术方案：接口与版本、连接与凭据、数据模型和作品合并、同步、播放、字幕读取、进度同步、离线与出错、代码位置和测试；界面见 [product-design-sources.md](../product-design/product-design-sources.md)，媒体库见 [architecture-library.md](architecture-library.md)，总览见 [architecture.md](architecture.md)。
更新：2026-12-13，v1.0（首版：手写客户端兼容两家、并入现有媒体库表、自写读取器通过 HTTP 分段读内封字幕、按播放上报双向同步进度）。

全文为目标规则，尚未实现。

## 1. 接口与版本

- **支持范围**：Jellyfin 10.9 及以后（10.9 起有不带 `userId` 路径的新路由，见下文；截至 2026-12 GitHub 上的最新发布为 v12.4）；Emby 4.8 及以后。低于这些版本时，连接对话框第 1 步提示“服务器版本过旧”。
- **不引入 SDK**：官方 Jellyfin SDK 只覆盖 Jellyfin，Emby 也没有维护中的 .NET 客户端；要用的接口约十几个，两家的数据结构同源（`BaseItemDto`、`MediaSourceInfo`、`MediaStream`、`UserItemDataDto`）。所以自写一个基于 `HttpClient` 和 `System.Text.Json` 源生成的客户端：DTO 和解析共用，路由和认证头按服务器类型分开（第 1.1 节）。
- **依据**：Jellyfin 的路由、认证、字幕直出行为核对了 GitHub 上 `jellyfin/jellyfin` 主分支源码（`PlaystateController`、`ItemsController`、`SubtitleController`、`SubtitleEncoder`、`AuthorizationContext`、`AutoDiscoveryHost`，2026-12-13）。Emby 服务端闭源，依据是 [Emby 开发者文档](https://dev.emby.media/doc/restapi/User-Authentication.html)、[服务器发现说明](https://dev.emby.media/doc/restapi/Locating-the-Server.html)和社区帖；标“待实测”的项开发时先在真实 Emby 服务器上确认。

### 1.1 两家的差异

| 项 | Jellyfin | Emby |
| --- | --- | --- |
| 局域网发现 | UDP 广播到 7359，内容 `who is JellyfinServer?` | UDP 广播到 7359，内容 `who is EmbyServer?` |
| 认证头 | `Authorization: MediaBrowser Client="CineGloss", Device="<计算机名>", DeviceId="<设备 ID>", Version="<版本>"`，登录后加 `Token="<令牌>"`。服务器默认关闭 `EnableLegacyAuthorization`，`X-Emby-Token` 和 `api_key` 不可用 | 登录用 `X-Emby-Authorization`（值同左）；之后带 `X-Emby-Token: <令牌>` |
| 路径前缀 | 无 | `/emby`（待实测：不带前缀是否也可用） |
| 媒体库 | `GET /UserViews?userId=` | `GET /Users/{userId}/Views` |
| 影片列表 | `GET /Items?userId=&parentId=…` | `GET /Users/{userId}/Items?ParentId=…` |
| 标为已看 | `POST /UserPlayedItems/{id}?userId=` | `POST /Users/{userId}/PlayedItems/{id}` |
| 读用户数据 | `GET /UserItems/{id}/UserData?userId=` | `GET /Users/{userId}/Items/{id}`（取 `UserData`） |

两家相同：`GET /System/Info/Public`、`POST /Users/AuthenticateByName`（正文 `{"Username","Pw"}`）、`POST /Sessions/Logout`、`POST /Sessions/Playing`、`/Sessions/Playing/Progress`、`/Sessions/Playing/Stopped`、`GET /Videos/{id}/stream?static=true&mediaSourceId=`、`GET /Videos/{id}/{mediaSourceId}/Subtitles/{index}/Stream.{格式}`、`GET /Items/{id}/Images/{类型}`。Jellyfin 的旧路由 `Users/{userId}/…` 仍在但已标 `Obsolete`，不用。

### 1.2 判断服务器类型

请求 `{地址}/System/Info/Public`：返回里 `ProductName` 含 `Jellyfin` 即为 Jellyfin；否则请求 `{地址}/emby/System/Info/Public`，返回含 `Id` 和 `Version` 即为 Emby；都不是时提示“这个地址上不是 Jellyfin 或 Emby 服务器”。连接失败、超时（10 秒）提示“连不上这个地址”。版本号低于第 1 节的下限时提示版本过旧。用户输入的地址去掉末尾的 `/`；只填主机时补 `http://` 和端口 8096。

## 2. 连接与凭据

- **发现**：连接对话框打开时，向 `255.255.255.255:7359` 和每个活动 IPv4 网卡的广播地址各发两条探测消息，收集 2 秒内的回复（JSON：`Address`、`Id`、`Name`），按 `Id` 去重；回复来自哪条探测决定类型。路由器不转发广播，跨网段、Docker 桥接时发现不到，只能手动输入。
- **设备 ID**：首次连接时生成一个随机 GUID 存进设置（不是秘密），之后所有服务器共用。服务器后台的“设备”列表因此只出现一台 CineGloss。
- **令牌**：登录返回的 `AccessToken` 用 `ISecretStore` 存为 `CineGloss/mediaserver/<服务器 Id>`，与其他 Key 一样不进设置文件、数据库和日志（第 5 节总览规则）。密码只在登录请求里出现一次，不保存。
- **断开**：先请求 `POST /Sessions/Logout` 让令牌失效（失败也继续），再删凭据，按第 3.4 节处理数据。
- **登录失效**：任何请求返回 401 时，把服务器状态记为 `expired`，停止这台服务器的同步和上报，界面按 UX-SRC-25 提示；重新登录成功后恢复。

## 3. 数据模型

### 3.1 新表与新列（迁移 `0015_media_server`）

| 表 / 列 | 内容 |
| --- | --- |
| `media_server` | 自增 ID、类型（`jellyfin` / `emby`）、服务器 Id（`System/Info/Public` 的 `Id`，唯一）、名称、地址、用户 ID、用户名、添加时间、上次同步时间、上次状态（`online` / `offline` / `expired`）及其时间 |
| `media_server_library` | 服务器 ID + 媒体库 ID → 名称、类型（`movies` / `tvshows`）、是否选中 |
| `media_item.server_id` | 所属服务器，外键 `ON DELETE SET NULL`；本地文件为空 |
| `media_item.server_item_id`、`media_source_id`、`container` | 服务器上的条目 ID、媒体源 ID、容器格式（`mkv`、`mp4`） |
| `library_title.source` | `local`（默认）或 `server`：作品资料来自 TMDB 还是服务器 |
| `library_title.preferred_media_id` | 详情页上用户选中要播放的那一份（UX-SRC-15），为空时按默认规则 |
| `watch_history.from_other_device` | 这条记录最近一次是从服务器读来的、而不是本机播放写的，供“在其他设备上观看”（UX-SRC-17） |
| `watch_history.pushed_utc` | 最近一次把这条进度写到服务器的时间 |
| `server_pending_progress` | 媒体 ID → 位置、是否看完、本机记录时间；离线时待补写的进度（第 7 节） |

### 3.2 服务器条目是普通的媒体记录

- 服务器上的每个视频（电影或单集）对应一行 `media_item`，媒体 ID 照常由应用生成。`path` 写成 `cinegloss-server://<服务器 Id>/<条目 ID>`（唯一约束仍然成立），`size` 取媒体源的 `Size`，`last_write_utc` 取 `DateModified`。
- 因此观看历史、`subtitle_track_cache`、`media_subtitle_choice`、`media_reference_choice`、`media_translation` 都按媒体 ID 照常工作，不改它们的代码。
- `root_id` 为空；海报墙“只列有在库文件的作品”的条件改为“`root_id` 非空或 `server_id` 非空，且未缺失”。
- 翻译缓存按 `source_hash`（字幕文本）找（[architecture-translation-cache.md](architecture-translation-cache.md) 第 2 节）。服务器文件和本地文件用同一套读取器（第 6 节），字幕文本相同时 `source_hash` 相同，译文自然共用：在本地翻过的片子，换放服务器上的那份，打开就有译文。

### 3.3 作品合并（UX-SRC-11、UX-SRC-12）

- 同步到的电影或剧集带 `ProviderIds.Tmdb` 时，查有没有同类型、TMDB ID 相同的 `library_title`：有就把媒体记录挂到它下面；没有就新建 `source = server` 的作品，`group_key` 为 `tmdb:movie:<id>` 或 `tmdb:tv:<id>`。
- 没有 TMDB ID 时新建 `source = server` 的作品，`group_key` 为 `srv:<服务器 Id>:<电影或剧集条目 ID>`，不与任何作品合并。
- `source = server` 的作品，资料从服务器取（第 4.3 节），TMDB 队列跳过它们，详情页不给“重新匹配”（UX-SRC-16）。
- 本地作品之后匹配到 TMDB（自动或手动），而已有同 TMDB ID 的 `source = server` 作品时，在同一个事务里把后者的媒体记录挪到本地作品下、删掉后者。本地作品重新匹配到别的 TMDB ID 时，挂在它下面的服务器媒体记录在下次同步时按新的 ID 重新归位。
- 多台服务器的同一部作品按同样的规则合到一个作品下。
- 剧集的同一集有多份时，浏览页和剧集卡片取一份：本地未缺失的优先，其次在线服务器的；查询层按（作品、季、集）去重。

### 3.4 断开与重新连接

断开时删 `media_server` 行（`media_server_library` 级联删除），这台服务器的 `media_item` 因外键置空 `server_id`，同时标记为缺失并删掉它们的 `watch_history`。媒体记录、字幕缓存、翻译链接都保留。重新连接同一台服务器（服务器 Id 相同）时，同步按 `path` 找回这些记录，清除缺失标记，翻译状态随之恢复。`source = server` 且已经没有在库媒体记录的作品，和本地作品一样不在海报墙上出现。

## 4. 同步

### 4.1 时机与进度

启动时、连接或改了媒体库后、点“立即重新扫描”时同步全部服务器。同步和文件夹扫描排在同一个串行队列里，共用扫描进度（[architecture-library.md](architecture-library.md) 第 2.1 节）：`LibraryScanStatus` 增加服务器项 `ServerSyncState(long ServerId, string Name, ServerKind Kind, SyncPhase Phase, int ReadItems)`，阶段为 `Waiting`、`Syncing`、`Done`、`Offline`、`Expired`；`Added`、`Missing` 把服务器的新增、移除一并计入。

### 4.2 读取

- 每个选中的媒体库分页读取（每页 500 条）：电影库读 `Movie`，剧集库读 `Series` 和 `Episode`，都带 `Recursive=true`。`Fields` 取 `ProviderIds,Overview,Genres,DateCreated,MediaSources,Taglines,People`，带用户数据。全量读取，不做增量：一次同步就能得到删除和移动，几千个条目也只是十来个请求。
- 每个条目写入时比对：新的插入，变了的更新，这一轮没读到的标记缺失。只取第一个媒体源（多版本的条目以后再说）。
- 技术信息（分辨率、动态范围、音轨格式和声道、英文字幕轨数、时长）直接从 `MediaStreams` 算出，写进 `media_item` 的技术信息列，规则同 [architecture-library.md](architecture-library.md) 第 4 节；服务器条目不做本地探测和截帧。

### 4.3 资料与图片

- `source = server` 的作品：片名、原名、简介、评分、类型、年份、时长、标语、演员（前 10 位）取自条目；剧集的集名、集简介写进 `library_episode_name`。
- 图片：`Primary` 作海报、`Backdrop` 作背景、`Logo` 作片名 Logo，按条目的 `ImageTags` 下载，`maxWidth` 分别为 342、1280、800，缓存为 `Cache\posters\srv-<服务器 Id>-<条目 ID>-<poster|backdrop|logo>-<tag>.jpg`。标签变了才重新下载，离线时继续用缓存的图片。下载队列沿用 TMDB 图片的做法（最多 4 个同时进行，先写临时文件再改名）。

### 4.4 读入进度

读到的 `UserData`（`PlaybackPositionTicks`、`Played`、`LastPlayedDate`）与本机 `watch_history` 比较，规则见第 7.2 节。

## 5. 播放

- `ServerVideoSource : IVideoSource`：`PlaybackUri` 为 `{地址}[/emby]/Videos/{条目 ID}/stream?static=true&mediaSourceId={媒体源 ID}`，服务器原样发送文件（`static=true`），不转码、不封装。`Identity` 用第 3.2 节的路径、大小和修改时间。另有只读属性 `Container`，供字幕读取选读取器。
- **令牌不进 URL**：打开前给 mpv 设文件级选项 `http-header-fields`：Jellyfin 为 `Authorization: MediaBrowser Token="<令牌>"`，Emby 为 `X-Emby-Token: <令牌>`；值里没有逗号，不需要 mpv 的列表转义。播放本地文件时清空这个选项。`IPlaybackEngine.OpenAsync` 增加可选参数 `IReadOnlyList<string> httpHeaders`。mpv 和应用的日志都不写请求头。
- **断网**（UX-SRC-22）：mpv 的 `paused-for-cache` 变为真且缓存耗尽，或者 `end-file` 带网络错误时，`PlayerViewModel` 进入 `Reconnecting`：显示提示，每 3 秒试一次 `GET /System/Info/Public`；能连上时从断开的位置重新 `loadfile`；15 秒仍不通时进入 `ConnectionLost`，弹对话框。“重试”重复一轮，“退出播放”照常保存观看进度。
- `IVideoSourceFactory` 按 `media_item.server_id` 判断：为空时建 `LocalFileVideoSource`，否则建 `ServerVideoSource`；服务器离线或登录失效时返回失败原因，界面按 UX-SRC-19、UX-SRC-25 提示，不进入播放页。

## 6. 字幕读取

- **内封字幕**：沿用现有的 MKV、MP4 读取器，读的流换成 `HttpRangeStream`。它是可定位的只读 `Stream`，长度取媒体源的 `Size`，每次读按 1 MiB 对齐发 `Range: bytes=a-b` 请求，最近用过的 16 块放内存。MKV 读取器有 `Cues` 时只读字幕所在的块，一条 600 句的轨大约读几十块；没有 `Cues` 时要顺序读完整个文件，读取进度照常显示，可以取消。
- **外挂字幕**：从 `MediaStreams` 里取 `Type = Subtitle`、`IsExternal`、文字格式（`srt`、`ass`、`ssa`）的条目，按原格式请求 `…/Subtitles/{index}/Stream.{原格式}`。Jellyfin 对“请求格式与原格式相同”的外挂字幕直接返回原文件（只转成 UTF-8，见 `SubtitleEncoder.GetSubtitles`）；Emby 待实测。轨道 ID 用 `file:<文件名>`（`Path` 可读时），否则 `ext:<index>`。
- **代码组织**：从 `LocalSubtitleSource` 拆出 `EmbeddedSubtitleReader`（给定流和容器格式，列轨、读条目）。`LocalSubtitleSource` 组合它和 `ExternalSubtitleFinder`；新的 `ServerSubtitleSource` 组合它和服务器外挂字幕。`ISubtitleSourceFactory` 按视频来源的类型选实现。两种来源读出的同一条轨，条目和 `source_hash` 必须一致（第 9 节用合成样片验证）。
- 服务器的字幕接口不用于内封字幕：它要先在服务器上用 ffmpeg 抽出整条轨（第一次要读完整个文件），并按自己的格式重新输出，文本可能与本地读出的不同，译文就不能共用。

## 7. 进度同步

### 7.1 写到服务器

- Core 新增 `IPlaybackReporter`：`Started(string mediaId, TimeSpan position)`、`Progress(mediaId, position, bool paused)`、`Stopped(mediaId, position, bool completed)`。`WatchProgressTracker` 在开始播放、暂停、结束、退出和每 30 秒时调用它；本地文件用空实现。
- 服务器实现 `ServerPlaybackReporter` 把调用排进这台服务器的发送队列（串行，不阻塞界面），分别发 `Sessions/Playing`、`Sessions/Playing/Progress`、`Sessions/Playing/Stopped`，正文带 `ItemId`、`MediaSourceId`、`PositionTicks`、`IsPaused`、`PlayMethod = DirectPlay`、`PlaySessionId`（每次播放一个新 GUID）。`completed` 为真时另发“标为已看”。成功后写 `watch_history.pushed_utc`。
- 服务器自己也会在停止时按它的阈值（默认播到 90% 后）标为已看；与本机的阈值不同时以先到的为准，不再纠正。

### 7.2 读回与冲突

- 同步读到服务器的 `LastPlayedDate` 晚于本机 `last_watched_utc`，并且不是本机写上去的（`LastPlayedDate` 比 `pushed_utc` 晚 1 分钟以上）时，用服务器的位置和已看状态覆盖本机记录，`last_watched_utc` 取 `LastPlayedDate`，`from_other_device` 置真。否则保留本机记录。本机再播放时 `from_other_device` 清除。
- 服务器上没有播放记录（`LastPlayedDate` 为空）而本机有时，不动本机记录，也不主动写回。

### 7.3 离线补写

发送失败（连接错误、超时）时，把这条进度写进 `server_pending_progress`（每个媒体一行，后来的覆盖先前的），播放页提示一次（UX-SRC-24）。下次同步连上后，对每一行先读服务器的用户数据：服务器的 `LastPlayedDate` 晚于本机记录时间，说明期间在别处看过，丢弃这一行；否则补发一次 `Sessions/Playing` 加 `Sessions/Playing/Stopped`（带记录的位置），`completed` 时再标为已看，然后删掉这一行。不用两家的“更新用户数据”接口：Emby 社区报告它在不同版本上行为不一致。

## 8. 代码位置

| 项目 | 内容 |
| --- | --- |
| Core `MediaServers` | `MediaServerInfo`、`ServerKind`、`ServerState`、`ServerSyncState`；`IMediaServerClient`（登录、媒体库、分页读条目、用户数据、播放上报、标为已看、注销、播放地址与请求头、外挂字幕下载）；`IMediaServerRepository`；纯逻辑 `TitleMergePlanner`（第 3.3 节）、`ProgressConflictResolver`（第 7.2、7.3 节）；`IPlaybackReporter` |
| Infrastructure `MediaServers` | `MediaBrowserClient` 基类（DTO、分页、错误分类、401 处理）和 `JellyfinClient`、`EmbyClient`（路由表与认证头）；`ServerTypeProbe`（第 1.2 节）；`UdpServerDiscovery`；`HttpRangeStream`；`ServerVideoSource`、`ServerSubtitleSource`；`SqliteMediaServerRepository`；`MediaServerSyncService`；`ServerPlaybackReporter` |
| Infrastructure `Subtitles` | 拆出的 `EmbeddedSubtitleReader` |
| Presentation | 设置“媒体库”的服务器列表 ViewModel；连接对话框状态机（找服务器 → 登录 → 选媒体库 → 结果，含返回键）；浏览页的离线标记和来源选择；播放页的重连状态 |
| App.Windows | 连接对话框和服务器行的 XAML；依赖注入组装 |

依赖方向不变：Core 不引用网络库；Infrastructure 里的 UDP 和 HTTP 都不是 Windows 专用 API，以后安卓宿主可以复用。日志只写服务器类型、接口名（如 `items`、`stream`、`playing.stopped`）、状态码、耗时和错误分类，不写地址、条目 ID 之外的 URL 内容、请求头和正文。

## 9. 测试

| 层 | 做法 |
| --- | --- |
| Core | `TitleMergePlanner`：有无 TMDB ID、本地后匹配合并、重新匹配后归位、多台服务器；`ProgressConflictResolver`：服务器更新、本机更新、本机写上去的、离线补写时被别处覆盖 |
| Infrastructure | 两家客户端用假 `HttpMessageHandler` 和自写的 JSON 夹具（虚构片名），检查路由、认证头、分页、401、类型判断；`HttpRangeStream` 用内存里的假服务器检查分段、缓存和越界；用 `scripts/` 生成的合成 MKV、MP4 样片，分别经本地文件流和 `HttpRangeStream` 读取，条目和 `source_hash` 必须相同；发现报文的解析；迁移 `0015` |
| Presentation | 连接对话框状态机、设置服务器行的各种状态、离线时的卡片和播放按钮、重连状态的计时（假时钟） |
| 真实服务器 | 手动验收：本机或 NAS 上各装一台 Jellyfin 和 Emby（版本记进验收），按 SRC-01 的验收标准走一遍，并确认本文标“待实测”的 Emby 行为。测试服务器只放 `scripts/` 生成的样片或用户自己的片源，不进仓库 |
