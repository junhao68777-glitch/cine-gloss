# 架构：安卓本机文件

用途：安卓版（S3）读取本机视频的技术方案：固定地址、本机文件接口、扫描与重新授权、单独打开文件、“打开方式”、截帧和 TMDB 接入；共用的媒体库规则见 [architecture-library.md](architecture-library.md)，总览见 [architecture-android.md](architecture-android.md)，界面见 [product-design-android.md](../product-design/product-design-android.md)。不记录进度（见 [status.md](../status.md)）。
更新：2026-12-24（首版；方案比较和取舍见 [A4 设计](../tasks/2026-12-24-a4-local-files/design.md)）。

目标规则，尚未实现。

## 1. 系统限制

- 安卓 11 起，系统的文件夹选择界面不允许授权内部存储根目录和 Download 目录本身，按钮是灰的（[官方说明](https://developer.android.com/about/versions/11/privacy/storage)）。
- 选中后得到 `content://` 地址，要申请长期授权（`TakePersistableUriPermission`），重启后才仍然有效。每个应用的长期授权数量有上限，具体数值实现时核实。
- 授权的文件夹没有可靠的变化通知，不做实时监视。

## 2. 固定地址

- 文件夹里的视频：`cinegloss-local://<编号>/<文件夹名>/<相对路径>`；单独打开的视频：`cinegloss-local://<编号>/<文件名>`。存进 `media_item.path`，文件夹本身的地址存进 `library_root.path`。
- 名称按原样保存，不做百分号编码；解析时只取前缀和编号，其余部分原样当名称。
- 新表 `local_grant`：编号、类型（文件夹 / 文件）、系统地址、系统的文件编号、显示名。Windows 不写这张表。
- `Path.GetFullPath` 会把这种地址改坏。入库（`SqliteMediaItemRepository.GetOrAdd`）、扫描写入（`ApplyScan`）、添加文件夹（`AddRoot`、`LibraryService.AddFolder`）、判断可用（`MediaAvailabilityService`）和创建视频来源（`MediaVideoSourceFactory`）遇到这种地址时跳过路径规范化。
- `FileNameIdentifier` 先去掉前缀和编号再识别，免得把编号当成剧名。
- 界面只显示文件夹名和相对路径。日志不写固定地址和系统地址，只写媒体 ID、编号和错误类型。

## 3. 本机文件接口

- 共享项目加一个与平台无关的接口：列出文件夹里的文件（名称、相对路径、大小、修改时间）、打开为可跳转的只读流、判断是否存在、列出同目录的字幕。
- Windows 的实现包住现有的 `File`、`Directory` 调用，数据库里仍存真实路径，行为不变。安卓的实现放在 App.Android，用 `DocumentsContract` 逐层查询，不用 `DocumentFile`。
- 播放把系统地址直接交给 Media3（现有的 `DefaultDataSource` 支持 `content://`）；字幕读取用打开的流，容器类型按文件名的扩展名判断。
- 本机视频和服务器影片一样，打开时读取首个簇的时间并调用 `SetTimeOrigin`。

## 4. 同一个文件只有一条记录

- 扫描到新文件时依次找：系统的文件编号相同的单独打开记录；文件名、大小、修改时间都相同，且是单独打开的或原位置已不存在的记录。找到就把原记录改到文件夹地址下，媒体 ID 不变。
- 单独打开的文件已在授权的文件夹里时，直接用文件夹里的记录。
- 再次添加同一个文件夹（系统的文件编号相同）时沿用原编号，记录随地址恢复。

## 5. 扫描和重新授权

- 时机：打开应用；回到前台且距上次超过 10 分钟；下拉刷新；添加或重新选择文件夹后。和服务器同步共用一轮、同一个标记（`SyncCoordinator`），没有服务器时也触发。
- 文件夹打不开时按离线处理，不改索引，不标记缺失。
- “重新选择”只更新 `local_grant` 的系统地址，影片地址不变，随后扫描；找不到的影片标记缺失，记录保留。
- 移除文件夹时释放系统授权。授权数接近上限时，释放最久没看的单个文件，不释放文件夹。

## 6. 单独打开和“打开方式”

- “打开文件”用系统的文件选择界面，只列本机文件，支持 `.mkv`、`.mp4`，打开后申请长期授权。
- “打开方式”接收 mkv 和 mp4 的 `ACTION_VIEW`，只接受 `content://`。对方给的内容不能跳转读取时提示改用“打开文件”。能申请到长期授权就申请，申请不到时授权随播放页所在的任务结束而失效。
- “打开方式”的视频按第 4 节找原记录；对方不提供修改时间时只比对文件名和大小，有多条符合时新建一条。
- 授权失效的视频从最近观看打开时，提示重新选择；选中同一个文件后更新 `local_grant`，沿用原记录。
- 手动添加的字幕（`.srt`、`.ass`）复制到应用私有目录，在新表里按媒体 ID 记录，由字幕来源和内封轨一起列出。同名再次添加时覆盖，并删掉这条轨的字幕缓存。解析不出句子的文件不保存。

## 7. 截帧和 TMDB

- 沿用共享的 `MediaProbeWorker`，安卓实现 `IMediaProber`。播放页打开时暂停，关闭后继续。
- 文件打不开时不写探测版本，恢复后再试；能打开但截不出时才写。
- HDR 截帧用什么接口，由 A4 开头的双设备试验决定：先试系统的 `MediaMetadataRetriever`，发灰或偏色时改试 Media3 的截帧。
- TMDB 直接用共享的 `MetadataService`，Key 存 `ISecretStore`。本机影片和服务器影片按 TMDB ID 合并，没有 Key 时不合并。
