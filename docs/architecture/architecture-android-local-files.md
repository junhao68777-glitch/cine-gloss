# 架构：安卓本机文件

用途：安卓版（S3）读取本机视频的技术方案：固定地址、本机文件接口、扫描与重新授权、单独打开文件、“打开方式”、截帧和 TMDB 接入；共用的媒体库规则见 [architecture-library.md](architecture-library.md)，总览见 [architecture-android.md](architecture-android.md)，界面见 [product-design-android.md](../product-design/product-design-android.md)。不记录进度（见 [status.md](../status.md)）。
更新：2026-12-24（第 1～6 节按 A4a 实现改写；第 7 节截帧与 TMDB 仍为目标规则；原第 8.1 节并入 [architecture-translation-cache.md](architecture-translation-cache.md)）。

## 1. 系统限制

- 安卓 11 起，系统的文件夹选择界面不允许授权内部存储根目录和 Download 目录本身，按钮是灰的（[官方说明](https://developer.android.com/about/versions/11/privacy/storage)）。
- 选中后得到 `content://` 地址，需申请长期授权（`TakePersistableUriPermission`），重启后才仍然有效。AOSP 13 与 16 的长期授权上限为每个应用 **512** 个，超出时系统自动删除最早的授权且不区分文件夹和文件。
- 授权的文件夹没有可靠的变化通知，不做实时监视。
- 同一个文件从媒体提供程序选出（编号如 `video:123`）和在文件夹里看到（如 `primary:Movies/x.mkv`）的编号不同，修改时间也可能只精确到秒。

## 2. 固定地址

已实现（A4a）。

- 文件夹里的视频：`cinegloss-local://<编号>/<文件夹名>/<相对路径>`；单独打开的视频：`cinegloss-local://<编号>/<文件名>`。由 `LocalFilePath` 统一生成、解析、规范化和显示；存进 `media_item.path`，文件夹本身的地址存进 `library_root.path`。
- 名称按原样保存，不做百分号编码；解析时只取前缀和正整数编号，其余部分原样当名称。
- 新表 `local_grant`（迁移 `0016_local_files.sql`）：`id`（`AUTOINCREMENT`，编号不复用）、`kind`（`folder` / `file`）、`system_uri`、`document_key`（`<authority>|<文件编号>`，“打开方式”给的不是文档地址时为空）、`display_name`、`added_utc`。Windows 不写这张表。
- `LocalFilePath.Normalize` 遇到 `cinegloss-local://` 时原样返回，其余走 `Path.GetFullPath`，用于数据库读写（`SqliteMediaItemRepository.GetOrAdd`、`SqliteLibraryRepository`）、添加文件夹（`LibraryService.AddFolder`）等处。
- `FileNameIdentifier` 先去掉前缀和编号再识别，免得把编号当成剧名；`FileNameIdentifier.Version` 保持 3。
- 界面只显示文件夹名和相对路径（`LocalFilePath.DisplayPath`）。日志不写固定地址、系统地址、视频名和文件夹名，只写媒体 ID、授权编号和错误类型。

## 3. 本机文件接口

已实现（A4a）。

- 共享项目定义 `ILocalFileAccess`：列出文件夹里的视频（名称、相对路径、大小、修改时间、`DocumentKey`）、判断是否存在、查找单个文件、打开为可跳转的只读流、列出同目录的 `.srt` / `.ass` 字幕。
- Windows 由 `SystemLocalFileAccess` 实现，包住原有的 `File` / `Directory` 调用（跳过隐藏、系统文件和重解析点，每 100 个文件报一次进度，读不到返回 `null`），数据库里仍存真实路径。
- 安卓由 `SafLocalFileAccess` 实现，用 `DocumentsContract.BuildChildDocumentsUriUsingTree` 逐层查询，不用 `DocumentFile`；跳过名称以 `.` 开头的项及另一有效授权已单独添加的子文件夹。任意一层抛 `SecurityException`、`FileNotFoundException` 或返回空游标时返回 `null`，不返回半份结果。
- 由固定地址求系统地址：文件夹按 `<文件夹的文件编号>/<相对路径>` 直接拼出；提供程序不是 `com.android.externalstorage.documents` 时逐层按名称查；单独打开的文件直接用授权里的地址。
- 播放由 `SafVideoSource` 将系统地址直接交给 Media3（`DefaultDataSource` 支持 `content://`）；字幕读取用 `OpenFileDescriptor(uri, "r")` 包成的可跳转流，容器类型按文件名扩展名判断。
- `PlayerHost.ReadOriginAsync` 对所有 `IVideoSource`（含本机文件）调用，读取首个簇的时间并调用 `SetTimeOrigin`。

## 4. 同一个文件只有一条记录与文件夹包含规则

已实现（A4a）。

- 比较两条本机地址记录的修改时间时精确到秒；Windows 路径仍精确到毫秒。
- **扫描归并**（`ApplyScan`）：扫描到没有记录的文件时依次找：① `document_key` 相同的单独打开记录；② 文件名、大小相同、修改时间同一秒，且是单独打开的或原位置已不存在的本机记录。找到就把原记录改到文件夹地址下，媒体 ID 不变。
- **单独打开找回**（`LocalFileOpener.Resolve`）：依次判断 ① 编号在能访问的文件夹授权里（返回文件夹地址，不新增授权）；② 编号等于某个单独打开授权（更新系统地址，返回原地址）；③ 文件名（忽略大小写）和大小相同、修改时间同一秒的本机记录（优先取能访问文件夹里的，其次最早的；未提供修改时间时仅当恰好一条才用）；④ 都没有时新增授权。若原记录在无法访问的文件夹里，则新增单独文件授权并用 `MoveTo` 迁到新地址，重新授权文件夹后扫描再归回去。
- **文件夹互相包含**（`LocalFolders`）：
  - 要添加的文件夹已在媒体库里或位于某个能访问的已添加文件夹内时，不新增，提示“这个文件夹已经在媒体库里”，并扫描已有文件夹。
  - 原来“无法访问”的同一文件夹再次添加时沿用原编号、更新授权；上级文件夹无法访问或已移除时，子文件夹正常添加。
  - 要添加的文件夹包含已添加的子文件夹时正常添加，扫描时跳过里面那个已单独添加的子文件夹，避免重复记录。

## 5. 扫描、授权上限与可用性

已实现（A4a）。

- **时机**：打开应用；回到前台且距上次超过 10 分钟；下拉刷新；添加或重新选择文件夹后。`SyncCoordinator` 改调 `RescanAll()`，与服务器同步共用一轮和同一个标记，没有服务器时也触发。
- **移除与释放**：移除文件夹时只清空 `local_grant.system_uri`，保留行以便再次添加时沿用编号，并释放系统长期授权。扫描结束后清理无记录指向的单独文件授权并释放系统授权。
- **长期授权上限**：上限为 512 个；达到 **480** 个时，每次再打开单个文件前按最久未看（无观看记录按添加时间）释放单个文件授权，不释放文件夹，直到低于 480。
- **重新选择**：文件夹重新选择只更新 `local_grant` 的系统地址和显示名，不改 `library_root.path` 和影片地址，随后扫描；找不到时标缺失、记录保留。
- **可用性缓存**（`LocalGrantStates`）：安卓在内存缓存每个授权和文件是否可用，界面只查内存；后台线程在打开应用、回到前台、扫描结束、授权变化时更新，未查过时按可用处理。点播放前先在后台 `VerifyAsync` 复核这一个文件。
  - 单独打开的文件授权失效：`NeedsRepick`（最近观看里照常显示，点开弹重新选择对话框）。
  - 所在文件夹无法访问或已移除：`FolderUnavailable`（点播放提示“文件夹无法访问”并提供“确定”“去设置”）。
  - 文件夹可读但文件缺失：`MissingFile`。“服务器离线”只用于服务器状态。

## 6. 单独打开、“打开方式”与手动添加字幕

已实现（A4a）。

- **打开文件**：`DocumentPicks` 封装 `ACTION_OPEN_DOCUMENT` / `ACTION_OPEN_DOCUMENT_TREE`（均带 `EXTRA_LOCAL_ONLY`）。视频仅接受 `.mkv`、`.mp4`，否则提示“只支持 mkv 和 mp4 文件”；申请长期授权后按第 4 节找回或新建记录。`MainActivity` 在 `OnSaveInstanceState` 保存等待中的选择状态以应对系统回收。
- **打开方式**（`OpenWithActivity`）：`Exported = true`、`TaskAffinity = ""`、`ExcludeFromRecents = true`、透明主题；接收 `ACTION_VIEW` + `content://`，支持 `video/mp4`、`video/x-matroska`、`video/matroska`、`application/x-matroska`。后台校验扩展名、大小（不给修改时间时用 `Os.Fstat` 补取）和 `Os.Lseek` 可跳转性，失败提示“这个文件打不开，请在应用里用‘打开文件’选择它”。启动 `PlayerActivity` 时带 `FLAG_GRANT_READ_URI_PERMISSION` 转交临时授权；已有视频在播时交给 `PlayerActivity.OnNewIntent` 先保存进度再切播；从“打开方式”退出时调用 `MoveTaskToBack(true)` 回到文件管理器。
- **重新选择文件**（`RepickPrompt`）：`NeedsRepick` 时弹出对话框（含文件名与“看到 <时间>”）。大小相同才算同一个文件（名称可不同），否则提示“选的不是同一个文件”且不改记录。
- **手动添加字幕**（`AddedSubtitles` + `media_subtitle_file` 表）：仅对单独打开的视频在字幕菜单和空字幕状态显示“添加字幕文件”。支持 `.srt`、`.ass`，复制到应用私有目录 `subtitles/<媒体 ID>/`；先解析出至少一句才入库，否则不保存并提示“这个字幕文件读不出来”。轨编号为 `file:<文件名>`（同外挂字幕，同编号以手动添加为准）；同名覆盖时替换文件并调用 `ISubtitleTrackCache.Delete` 清掉旧缓存，随后 `PlayerSubtitles.ReloadAndSelect` 立即选中并记住。

## 7. 截帧和 TMDB

已实现（A4b）。

- 沿用共享的 `MediaProbeWorker` 和 `MetadataService`。安卓用 `Media3MediaProber`（`Version = 1`）实现 `IMediaProber`，`ProbeSchedule` 监听 `PlayerHost.OpenChanged` 在播放页打开期间（含服务器影片）暂停队列、关闭后继续，监听 `LocalGrantStates.Changed` 清空本次运行跳过的项并重试。`MainActivity.OnStart` 在后台线程启动 `ProbeSchedule.Start()` 与 `MetadataService.Start()`。
- **打开与错误处理**：取片长的 10%（未知取 0），跳到最近关键帧，高度不超过 540（不放大），JPEG 质量 85，先写临时文件再改名，每阶段限时 30 秒。解析不到系统地址、打不开描述符或失败后复查文件已不存在时抛 `MediaUnavailableException`，不写探测版本、内存跳过并在授权变化或下次启动时重试；能打开但读不出轨道记失败，读出轨道但截不出图保存技术信息（`FrameWritten = false`），这两种都写探测版本不再重试。
- **轨道换算**：共享 `ContainerTracks.ToTechInfo` 将容器轨道映射为 `MediaTechInfo`：杜比视界看 `video/dolby-vision`，否则颜色传递 `6` 为 HDR10、`7` 为 HLG，其余 SDR；音频取第一条音轨，按 MIME 映射为 mpv 编码名（`ac3`、`eac3`、`truehd`、`dts`、`aac`、`mp3`、`pcm` 等）；英文字幕用 `SubtitleLanguage.IsEnglish` 判断。
- **依赖与许可证**：引入 `androidx.media3:media3-inspector:1.11.1` 与 `androidx.media3:media3-inspector-frame:1.11.1`（`Repository="Google"`、`Bind="false"`，均为 Apache-2.0），并显式引用 `Xamarin.AndroidX.Concurrent.Futures:1.3.0.4`；由 `Playback/Probe/ProbeBridge.java` 调用（做法同 `AssBridge`）。`FrameExtractor` 默认把 HDR 转成 SDR，不用系统 `MediaMetadataRetriever`（它把杜比视界 Profile 5 截成绿紫色，在 K70 上还会截错时间点，见[试验记录](../tasks/2026-12-24-a4-local-files/experiments.md)）。安卓第三方许可登记随 A6 发布一起完成。
- **TMDB 与重新匹配**：`TmdbSettingsViewModel` 从 `LibrarySettingsViewModel` 抽出供两端共用，`TmdbMetadataProvider.CreateHandler()` 统一创建 `SocketsHttpHandler`。`MetadataService.EnqueuePending` 与 `RematchAsync` 均通过 `Task.Run` 切到后台执行。安卓 `RematchPage` 与 `ConnectServerPage` 共用 `OverlayPanel`（`IOverlayPage`），打开后自动搜索一次；`RemoteThumbnails` 使用内存 `LruCache`（最多 4 并发、单张上限 1 MB、不落盘、不带 Key、不写日志）。本机影片和服务器影片按 TMDB ID 合并，没有 Key 时不发请求、不合并。
