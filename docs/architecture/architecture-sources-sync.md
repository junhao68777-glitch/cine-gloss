# 架构：媒体服务器同步与进度

用途：定义 Jellyfin、Emby 媒体条目的同步、资料与图片缓存、观看进度上报、冲突处理和离线补写；服务器接入总方案见 [architecture-sources.md](architecture-sources.md)。
更新：2026-12-25，v1.3（第 2.4 节已实现，补判断顺序；v1.2 加第 2.4 节删除观看记录；v1.1 补充续播阈值实测）。

## 1. 同步

### 1.1 时机与进度

启动时、连接或改了媒体库后、点“立即重新扫描”时同步全部服务器。同步和文件夹扫描排在同一个串行队列里，共用扫描进度（[architecture-library.md](architecture-library.md) 第 2.1 节）：`LibraryScanStatus` 增加服务器项 `ServerSyncState(long ServerId, string Name, ServerKind Kind, SyncPhase Phase, int ReadItems)`，阶段为 `Waiting`、`Syncing`、`Done`、`Offline`、`Expired`；`Added`、`Missing` 把服务器的新增、移除一并计入。

### 1.2 读取

- 每个选中的媒体库分页读取（每页 500 条）：电影库读 `Movie`，剧集库读 `Series` 和 `Episode`，都带 `Recursive=true`。`Fields` 取 `ProviderIds,Overview,Genres,DateCreated,MediaSources,Taglines,People`，带用户数据。全量读取，不做增量：一次同步就能得到删除和移动，几千个条目也只是十来个请求。
- 每个条目写入时比对：新的插入，变了的更新，这一轮没读到的标记缺失。只取第一个媒体源（多版本的条目以后再说）。
- 技术信息（分辨率、动态范围、音轨格式和声道、英文字幕轨数、时长）直接从 `MediaStreams` 算出，写进 `media_item` 的技术信息列，规则同 [architecture-library.md](architecture-library.md) 第 4 节；服务器条目使用接口提供的技术信息。

### 1.3 资料与图片

- `source = server` 的作品：片名、原名、简介、评分、类型、年份、时长、标语、演员（前 10 位）取自条目；剧集的集名、集简介写进 `library_episode_name`。
- 图片：`Primary` 作海报、`Backdrop` 作背景、`Logo` 作片名 Logo，按条目的 `ImageTags` 下载，`maxWidth` 分别为 342、1280、800，缓存为 `Cache\posters\srv-<服务器 Id>-<条目 ID>-<poster|backdrop|logo>-<tag>.jpg`。标签变了才重新下载，离线时继续用缓存的图片。下载队列沿用 TMDB 图片的做法（最多 4 个同时进行，先写临时文件再改名）。

- 服务器影片的截帧：剧集用分集的 `Primary`，电影优先用 `Thumb`，其次取第一张 `Backdrop`。下载宽度上限为 480，文件名为 `Cache\frames\srv-<服务器 Id>-<条目 ID>-frame-<tag>.jpg`，各段沿用 `ServerImageCache.SafeSegment`。文件名写进 `media_item.frame_file`。与作品图片共用每台服务器最多 4 个并发下载、先写临时文件再改名的流程。预期文件名与已保存的文件名不同时重新下载，离线时继续用缓存。无可用图片时保持空值，浏览页显示占位。

### 1.4 读入进度

读到的 `UserData`（`PlaybackPositionTicks`、`Played`、`LastPlayedDate`）与本机 `watch_history` 比较，规则见第 2.2 节。

## 2. 进度同步

### 2.1 写到服务器

- Core 新增 `IPlaybackReporter`：`Started(string mediaId, TimeSpan position)`、`Progress(mediaId, position, bool paused)`、`Stopped(mediaId, position, bool completed)`。`WatchProgressTracker` 在开始播放、暂停、结束、退出和每 30 秒时调用它；本地文件用空实现。
- 服务器实现 `ServerPlaybackReporter` 把调用排进这台服务器的发送队列（串行，不阻塞界面），分别发 `Sessions/Playing`、`Sessions/Playing/Progress`、`Sessions/Playing/Stopped`，正文带 `ItemId`、`MediaSourceId`、`PositionTicks`、`IsPaused`、`PlayMethod = DirectPlay`、`PlaySessionId`（每次播放一个新 GUID）。`completed` 为真时另发“标为已看”。成功后写 `watch_history.pushed_utc`。
- 服务器停止播放时按媒体库自己的阈值保存续播位置或标为已看。Jellyfin 12.4.0 的测试库默认清除了约 1 分钟的续播位置，7 分 58 秒可以保留。Emby 4.10.3.0 的测试剧集库将最短续播时长设为 0 后，Sessions 上报的 5 秒位置可在 `UserData` 读回。

### 2.2 读回与冲突

- 同步读到服务器的 `LastPlayedDate` 晚于本机 `last_watched_utc`，并且不是本机写上去的（`LastPlayedDate` 比 `pushed_utc` 晚 1 分钟以上）时，用服务器的位置和已看状态覆盖本机记录，`last_watched_utc` 取 `LastPlayedDate`，`from_other_device` 置真。否则保留本机记录。本机再播放时 `from_other_device` 清除。
- 服务器上没有播放记录（`LastPlayedDate` 为空）而本机有时，不动本机记录，也不主动写回。

### 2.3 离线补写

发送失败（连接错误、超时）时，把这条进度写进 `server_pending_progress`（每个媒体一行，后来的覆盖先前的），播放页提示一次（UX-SRC-24）。下次同步连上后，对每一行先读服务器的用户数据：服务器的 `LastPlayedDate` 晚于本机记录时间，说明期间在别处看过，丢弃这一行；否则补发一次 `Sessions/Playing` 加 `Sessions/Playing/Stopped`（带记录的位置），`completed` 时再标为已看，然后删掉这一行。不用两家的“更新用户数据”接口：Emby 社区报告它在不同版本上行为不一致。

### 2.4 删除观看记录

两端共用。

- 只删本机记录，不改服务器上的进度。
- 删除单条或全部清空时，在同一个事务里做三件事：删除 `watch_history` 的行；删除这些媒体在 `server_pending_progress` 的行，否则联网补发会让服务器的 `LastPlayedDate` 变新，记录又会回来；为服务器影片记下删除时间。本机文件不参与同步，不记删除时间。
- 本机没有记录时，服务器的 `LastPlayedDate` 不晚于“删除时间加 1 分钟”就不采用。1 分钟与第 2.2 节判断自己上报的时间窗相同，用来容忍时钟偏差和还在路上的上报。
- 判断顺序：先看删除时间，再照第 2.2 节的规则。待补发的进度，记录时间不晚于删除时间的不写入；逐条补发前确认那一行还在。删除时间只记给当时有观看记录或待补发进度的服务器影片，断开服务器时随影片一起删除。
- 更晚的观看时间照第 2.2 节采用，记录重新出现。本机再次播放时照常写新记录。

