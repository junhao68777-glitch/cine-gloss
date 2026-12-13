# 架构：媒体服务器

用途：接入 Jellyfin、Emby 媒体服务器（SRC-01）的技术方案：接口与版本、连接与凭据、数据模型和作品合并、播放、字幕读取、离线与出错、代码位置和测试；同步与进度规则见 [architecture-sources-sync.md](architecture-sources-sync.md)；界面见 [product-design-sources.md](../product-design/product-design-sources.md)，媒体库见 [architecture-library.md](architecture-library.md)，总览见 [architecture.md](architecture.md)。
更新：2026-12-13，v1.2（记录两款服务器的实际行为及远程跳转断线处理）。

## 1. 接口与版本

- **支持范围**：Jellyfin 10.9 及以后（10.9 起有不带 `userId` 路径的新路由，见下文）；Emby 4.8 及以后。低于这些版本时，连接对话框第 1 步提示“服务器版本过旧”。
- **不引入 SDK**：官方 Jellyfin SDK 只覆盖 Jellyfin，Emby 也没有维护中的 .NET 客户端；要用的接口约十几个，两家的数据结构同源（`BaseItemDto`、`MediaSourceInfo`、`MediaStream`、`UserItemDataDto`）。所以自写一个基于 `HttpClient` 和 `System.Text.Json` 源生成的客户端：DTO 和解析共用，路由和认证头按服务器类型分开（第 1.1 节）。
- **依据**：Jellyfin 的路由、认证、字幕直出行为核对了 `jellyfin/jellyfin` 源码中的 `PlaystateController`、`ItemsController`、`SubtitleController`、`SubtitleEncoder`、`AuthorizationContext` 和 `AutoDiscoveryHost`。Emby 的接口依据 [开发者文档](https://dev.emby.media/doc/restapi/User-Authentication.html)和[服务器发现说明](https://dev.emby.media/doc/restapi/Locating-the-Server.html)。实测版本为 Jellyfin 12.4.0 和 Emby 4.10.3.0。

### 1.1 两家的差异

| 项 | Jellyfin | Emby |
| --- | --- | --- |
| 局域网发现 | UDP 广播到 7359，内容 `who is JellyfinServer?` | UDP 广播到 7359，内容 `who is EmbyServer?` |
| 认证头 | `Authorization: MediaBrowser Client="CineGloss", Device="<计算机名>", DeviceId="<设备 ID>", Version="<版本>"`，登录后加 `Token="<令牌>"`。服务器默认关闭 `EnableLegacyAuthorization`，`X-Emby-Token` 和 `api_key` 不可用 | 登录用 `X-Emby-Authorization`（值同左）；之后带 `X-Emby-Token: <令牌>` |
| 路径前缀 | 无 | 应用使用 `/emby`。4.10.3.0 的公开信息路由带和不带前缀均返回 200。 |
| 媒体库 | `GET /UserViews?userId=` | `GET /Users/{userId}/Views` |
| 影片列表 | `GET /Items?userId=&parentId=…` | `GET /Users/{userId}/Items?ParentId=…` |
| 标为已看 | `POST /UserPlayedItems/{id}?userId=` | `POST /Users/{userId}/PlayedItems/{id}` |
| 读用户数据 | `GET /UserItems/{id}/UserData?userId=` | `GET /Users/{userId}/Items/{id}`（取 `UserData`） |

两家相同：`GET /System/Info/Public`、`POST /Users/AuthenticateByName`（正文 `{"Username","Pw"}`）、`POST /Sessions/Logout`、`POST /Sessions/Playing`、`/Sessions/Playing/Progress`、`/Sessions/Playing/Stopped`、`GET /Videos/{id}/stream?static=true&mediaSourceId=`、`GET /Videos/{id}/{mediaSourceId}/Subtitles/{index}/Stream.{格式}`、`GET /Items/{id}/Images/{类型}`。Jellyfin 的旧路由 `Users/{userId}/…` 仍在但已标 `Obsolete`，不用。

### 1.2 判断服务器类型

请求 `{地址}/System/Info/Public`：返回里 `ProductName` 含 `Jellyfin` 即为 Jellyfin；否则请求 `{地址}/emby/System/Info/Public`，返回含 `Id` 和 `Version` 即为 Emby；都不是时提示“这个地址上不是 Jellyfin 或 Emby 服务器”。连接失败、超时（10 秒）提示“连不上这个地址”。版本号低于第 1 节的下限时提示版本过旧。用户输入的地址去掉末尾的 `/`；只填主机时补 `http://` 和端口 8096。

Emby 4.10.3.0 的公开信息响应缺少 `ProductName`，应用通过带 `/emby` 前缀的请求识别类型。

## 2. 连接与凭据

- **发现**：连接对话框打开时，向 `255.255.255.255:7359` 和每个活动 IPv4 网卡的广播地址各发两条探测消息，收集 2 秒内的回复（JSON：`Address`、`Id`、`Name`），按 `Id` 去重；回复来自哪条探测决定类型。路由器不转发广播，跨网段、Docker 桥接时发现不到，只能手动输入。
- **设备 ID**：首次连接时生成一个随机 GUID 存进设置（不是秘密），之后所有服务器共用。服务器后台的“设备”列表因此只出现一台 CineGloss。
- **令牌**：登录返回的 `AccessToken` 用 `ISecretStore` 存为 `CineGloss/mediaserver/<服务器 Id>`，与其他 Key 一样不进设置文件、数据库和日志（第 5 节总览规则）。密码只在登录请求里出现一次，不保存。
- **断开**：先请求 `POST /Sessions/Logout` 让令牌失效（失败也继续），再删凭据，按第 3.4 节处理数据。
- **登录失效**：任何请求返回 401 时，把服务器状态记为 `expired`，停止这台服务器的同步和上报，界面按 UX-SRC-25 提示；重新登录成功后恢复。`MediaServerStates` 在启动时从数据库载入服务器名称、类型和状态，由同步及播放上报更新，状态变化时触发 `Changed`；界面和可用性判断读取这张内存表。

## 3. 数据模型

### 3.1 新表与新列（迁移 `0015_media_server`）

| 表 / 列 | 内容 |
| --- | --- |
| `media_server` | 自增 ID、类型（`jellyfin` / `emby`）、服务器 Id（`System/Info/Public` 的 `Id`，唯一）、名称、地址、用户 ID、用户名、添加时间、上次同步时间、上次状态（`online` / `offline` / `expired`）及其时间 |
| `media_server_library` | 服务器 ID + 媒体库 ID → 名称、类型（`movies` / `tvshows`）、是否选中 |
| `media_item.server_id` | 所属服务器，外键 `ON DELETE SET NULL`；本地文件为空 |
| `media_item.server_item_id`、`media_source_id`、`container` | 服务器上的条目 ID、媒体源 ID、容器格式（`mkv`、`mp4`） |
| `library_title.source` | `local`（默认）或 `server`：作品资料来自 TMDB 还是服务器 |
| `library_title.preferred_source` | 详情页上用户选中的来源（UX-SRC-15），为空时按默认规则，或为 `local`、服务器行 ID 的十进制字符串；剧集各集共用同一来源偏好 |
| `watch_history.from_other_device` | 这条记录最近一次是从服务器读来的、而不是本机播放写的，供“在其他设备上观看”（UX-SRC-17） |
| `watch_history.pushed_utc` | 最近一次把这条进度写到服务器的时间 |
| `server_pending_progress` | 媒体 ID → 位置、是否看完、本机记录时间；离线时待补写的进度（[architecture-sources-sync.md](architecture-sources-sync.md) 第 2.3 节） |

### 3.2 服务器条目是普通的媒体记录

- 服务器上的每个视频（电影或单集）对应一行 `media_item`，媒体 ID 照常由应用生成。`path` 写成 `cinegloss-server://<服务器 Id>/<条目 ID>`（唯一约束仍然成立），`size` 取媒体源的 `Size`，`last_write_utc` 取条目的 `DateCreated`（服务器 DTO 没有修改时间）。
- 剧集条目的 `series_key` 按 `FileNameIdentifier.SeriesKeyFor(MediaKind.Tv, 剧名, null)` 生成，与本地剧集使用同一规则。

- 因此观看历史、`subtitle_track_cache`、`media_subtitle_choice`、`media_reference_choice`、`media_translation` 都按媒体 ID 照常工作，不改它们的代码。
- `root_id` 为空；海报墙“只列有在库文件的作品”的条件改为“`root_id` 非空或 `server_id` 非空，且未缺失”。
- 翻译缓存按 `source_hash`（字幕文本）找（[architecture-translation-cache.md](architecture-translation-cache.md) 第 2 节）。服务器文件和本地文件用同一套读取器（第 6 节），字幕文本相同时 `source_hash` 相同，译文自然共用：在本地翻过的片子，换放服务器上的那份，打开就有译文。

### 3.3 作品合并（UX-SRC-11、UX-SRC-12）

- 同步到的电影或剧集带 `ProviderIds.Tmdb` 时，查有没有同类型、TMDB ID 相同的 `library_title`：有就把媒体记录挂到它下面；没有就新建 `source = server` 的作品，`group_key` 为 `tmdb:movie:<id>` 或 `tmdb:tv:<id>`。
- 没有 TMDB ID 时新建 `source = server` 的作品，`group_key` 为 `srv:<服务器 Id>:<电影或剧集条目 ID>`，不与任何作品合并。
- `source = server` 的作品，资料从服务器取（[architecture-sources-sync.md](architecture-sources-sync.md) 第 1.3 节），TMDB 队列跳过它们，详情页不给“重新匹配”（UX-SRC-16）。
- 本地作品之后匹配到 TMDB（自动或手动），而已有同 TMDB ID 的 `source = server` 作品时，在同一个事务里把后者的媒体记录挪到本地作品下、删掉后者。本地作品重新匹配到别的 TMDB ID 时，挂在它下面的服务器媒体记录在下次同步时按新的 ID 重新归位。
- 多台服务器的同一部作品按同样的规则合到一个作品下。
- 剧集的同一集有多份时，浏览页和剧集卡片取一份，查询层按（作品、季、集）去重。默认优先本地未缺失的副本，其次在线服务器的副本。详情页按 `library_title.preferred_source` 记住所选来源；剧集的所有集共用此偏好。所选副本不可用时播放可用的副本，并提示用户。

### 3.4 断开与重新连接

断开时删 `media_server` 行（`media_server_library` 级联删除），这台服务器的 `media_item` 因外键置空 `server_id`，同时标记为缺失并删掉它们的 `watch_history`。媒体记录、字幕缓存、翻译链接都保留。重新连接同一台服务器（服务器 Id 相同）时，同步按 `path` 找回这些记录，清除缺失标记，翻译状态随之恢复。`source = server` 且已经没有在库媒体记录的作品，和本地作品一样不在海报墙上出现。

## 4. 同步

完整规则见 [architecture-sources-sync.md](architecture-sources-sync.md) 第 1 节。

## 5. 播放

- `ServerVideoSource : IVideoSource`：`PlaybackUri` 为 `{地址}[/emby]/Videos/{条目 ID}/stream?static=true&mediaSourceId={媒体源 ID}`，服务器原样发送文件（`static=true`），不转码、不封装。`Identity` 用第 3.2 节的路径、大小和修改时间。另有只读属性 `Container`，供字幕读取选读取器。
- **令牌不进 URL**：`IVideoSource` 提供默认成员 `IReadOnlyList<KeyValuePair<string, string>> HttpHeaders => [];`。在 `loadfile` 前，`MpvPlaybackEngine` 先执行 `change-list http-header-fields clr ""`，再对每个请求头执行 `change-list http-header-fields append "<名称>: <值>"`。`append` 将整段值作为一项，因此 Jellyfin 的 `Authorization: MediaBrowser Client=…, Token=…` 中逗号不会被拆分；Emby 使用 `X-Emby-Token: <令牌>`。本地文件的空请求头会清除前一次服务器播放留下的值。mpv 和应用的日志都不写请求头。
- **断网**（UX-SRC-22）：mpv 因缓存暂停超过 5 秒、收到带错误的 `end-file`，或远程流提前到达 EOF 时，`PlayerViewModel` 进入 `Reconnecting`。远程跳转在 mpv 重启播放、脱离跳转与 EOF 状态、缓存数据覆盖新位置后更新进度。若跳转期间收到 EOF，缓存未到达片尾时沿用最后确认的位置并触发重连。重连每 3 秒试一次 `GET /System/Info/Public`；流已失败时从断开的位置重新 `loadfile`。15 秒仍不通时显示对话框，“重试”重复一轮，“退出播放”照常保存观看进度。
- Core 的 `IMediaAvailability.Check(string path)` 返回 `Available`、`MissingFile`、`ServerOffline` 或 `ServerExpired`，后两种包含服务器名。`PlaybackLauncher`、`HomeViewModel`、`RecentViewModel`、`TitleDetailViewModel` 共用此判断。`IVideoSourceFactory` 按 `media_item.server_id` 选择本地或服务器来源；不可用时界面按 UX-SRC-19、UX-SRC-25 提示，不进入播放页。

## 6. 字幕读取

- **内封字幕**：沿用现有的 MKV、MP4 读取器，读的流换成 `HttpRangeStream`。它是可定位的只读 `Stream`，长度取媒体源的 `Size`，每次读按 1 MiB 对齐发 `Range: bytes=a-b` 请求，最近用过的 16 块放内存。MKV 读取器有 `Cues` 时只读字幕所在的块，一条 600 句的轨大约读几十块；没有 `Cues` 时要顺序读完整个文件，读取进度照常显示，可以取消。
- **外挂字幕**：从 `MediaStreams` 里取 `Type = Subtitle`、`IsExternal`、文字格式（`srt`、`ass`、`ssa`）的条目，按原格式请求 `…/Subtitles/{index}/Stream.{原格式}`，下载到 `Cache\server-subtitles\<服务器行 ID>-<条目 ID>-<流序号>.<格式>`。`SubtitleTrack.ExternalPath` 指向缓存文件，读条目和 ASS 原样模式（`AddSubtitleFile`）都使用这个本地路径。Jellyfin 对同格式请求返回转为 UTF-8 的源字幕（见 `SubtitleEncoder.GetSubtitles`）。Emby 4.10.3.0 实测返回的 SRT 换行为 LF，统一换行后内容与源文件逐字节相同。轨道 ID 用 `file:<文件名>`（`Path` 可读时），否则 `ext:<index>`。
- **代码组织**：从 `LocalSubtitleSource` 拆出 `EmbeddedSubtitleReader`（给定流和容器格式，列轨、读条目）。`LocalSubtitleSource` 组合它和 `ExternalSubtitleFinder`；新的 `ServerSubtitleSource` 组合它和服务器外挂字幕。`ISubtitleSourceFactory` 按视频来源的类型选实现。两种来源读出的同一条轨，条目和 `source_hash` 必须一致（第 9 节用合成样片验证）。
- 服务器的字幕接口不用于内封字幕：它要先在服务器上用 ffmpeg 抽出整条轨（第一次要读完整个文件），并按自己的格式重新输出，文本可能与本地读出的不同，译文就不能共用。

## 7. 进度同步

详细规则见 [architecture-sources-sync.md](architecture-sources-sync.md) 第 2 节。

## 8. 代码位置

| 项目 | 内容 |
| --- | --- |
| Core `MediaServers` | `MediaServerInfo`、`ServerKind`、`ServerState`、`ServerSyncState`；`IMediaServerClient`（登录、媒体库、分页读条目、用户数据、播放上报、标为已看、注销、播放地址与请求头、外挂字幕下载）；`IMediaServerRepository`；纯逻辑 `TitleMergePlanner`（第 3.3 节）、`ProgressConflictResolver`（[architecture-sources-sync.md](architecture-sources-sync.md) 第 2.2、2.3 节）；`IPlaybackReporter`；`MediaServerStates`（内存服务器状态表，启动时从数据库载入，由同步和上报更新，变化时发 `Changed`）；`IMediaAvailability` 与 `MediaAvailability` |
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
| 真实服务器 | 使用 Jellyfin 12.4.0 和 Emby 4.10.3.0、合成样片与只读片源，验证登录、同步、原文件播放、字幕、译文缓存和进度。详见 [SRC-01 验收](../tasks/2026-12-13-media-server/acceptance.md)。 |
