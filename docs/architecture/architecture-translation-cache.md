# 架构：翻译缓存与字幕轨

用途：翻译缓存的技术方案：缓存身份、修订与显示规则、视频与字幕轨的链接、按字幕轨分别翻译的任务与状态、删除翻译缓存；翻译流程见 [architecture-translation.md](architecture-translation.md)，表结构总览见 [architecture.md](architecture.md) 第 4.1 节。
更新：2026-12-05，v1.0（从 architecture-translation.md 第 5 节和 architecture.md 第 4.1 节的“按视频删除翻译缓存”移出；加第 3 节按字幕轨分别翻译 TRN-23 的方案）。

## 1. 缓存身份（TRN-07）

已实现（M4～M7）。

- `source_hash`：见 [architecture-player.md](architecture-player.md) 第 3.2 节，只由字幕文本决定。
- `profile_fingerprint` = SHA-256（规范化的接口地址主机名 + 模型名 + `PromptVersion` + 输出格式版本 + 释义规则版本 + 基础词表版本）。
- `cache_key` = SHA-256（`source_hash` + `profile_fingerprint`）。不包含 Key、任务 ID、时间、文件路径（L08）。
- **不进入指纹的项**：批次大小、并发数、上下文条数、思考强度、最大输出。它们只影响请求怎么拆、模型想多久，不改变要求的输出内容；改动后已有缓存继续有效，同一修订里允许混合。
- **对照表也不进指纹，而是按修订锁定**：新建修订时，把当时可用的对照表（`series_key` + 修订号，或“无”）记在 `translation_revision` 上；“继续翻译”沿用它。对照表之后生成或更新，只影响以后新建的修订（其他集开始翻译、重新翻译）。这样背景首次生成失败、之后又成功时，已翻的条目不会失效，同一修订里的译名也保持一致。

## 2. 修订

已实现（M4～M7）。

- 每个 `cache_key` 最多一个 `ready` 修订和一个 `building` 修订。
- **显示规则**：按顺序取第一个可用的：
  1. 当前缓存键的 `ready` 修订；
  2. 同一 `source_hash` 下其他缓存键里最新的 `ready` 修订，即旧配置的译文（换了模型，或软件更新改了提示词、输出格式、释义规则、基础词表的版本）；翻译过程面板注明“来自旧配置”；
  3. 当前缓存键的 `building` 修订里已合格的条目（部分缓存）；
  4. 都没有时为未翻译。

  其他缓存键下未完成的 `building` 修订不显示，也不接着补。
- **重新翻译**（TRN-16、TRN-08）：
  - 按当前配置新建一个 `building` 修订，期间界面继续显示按上面规则选出的 `ready` 译文（包括旧配置的）；
  - 新修订全部合格后才切换，失败或停止时旧译文不受影响；
  - 未完成的重新翻译修订保留，下次“继续翻译”时接着补。
- **视频的翻译状态**（PLY-10、UX-TRN-13）：显示规则命中 1 或 2 时为已翻译；否则按当前缓存键 `building` 修订的合格条目数 ÷ 总条数计算：
  - 0 为未翻译；
  - 100% 为已翻译；
  - 其余为部分翻译。
- 只改了不进指纹的设置时，缓存键不变。改了进指纹的设置（如换模型）或软件更新改了版本号后，已有完整译文的视频按规则 2 继续显示旧译文，状态仍为已翻译，“开始翻译”不可点；只有点“重新翻译”才按新配置请求。只有其他配置部分缓存的视频显示为未翻译，开始翻译时按新配置从头翻。

## 3. 按字幕轨分别翻译（TRN-23、UX-TRN-06b、UX-TRN-06c）

目标规则，尚未实现。现在每个视频只记一条字幕轨，换一条轨开始翻译会覆盖上一条的链接。

### 3.1 视频与字幕轨的链接

- 迁移 `0012_media_translation_track`：`media_translation` 改为每个视频每条字幕轨一行，主键（`media_id`, `track_id`），列 `source_hash`、`track_label`（字幕轨简称，见第 3.4 节）、`linked_utc`（最近一次开始翻译这条轨的时间，Unix 毫秒）；外键 `media_id → media_item(id) ON DELETE CASCADE` 不变。SQLite 不能改主键，迁移建新表、复制旧行（`track_label` 为空串，`linked_utc` 取该 `source_hash` 最新修订的 `created_utc`，没有修订时为 0）、删旧表、改名。
- 轨道 ID 沿用字幕提取的 ID（内封 `mkv:<轨号>`，外挂 `file:<文件名>`），重启后不变。
- Core `TrackLink(string MediaId, string TrackId, string TrackLabel, string SourceHash, DateTimeOffset LinkedUtc)`（`Translation.Cache`）。`ITranslationStore.LinkMedia(TrackLink link)` 按（`media_id`, `track_id`）插入或更新；`LinkedTracks(string mediaId)` 按 `linked_utc` 倒序返回这个视频的全部链接；去掉 `LinkedSourceHash`。
- 外挂字幕换了内容时 `source_hash` 变化，下次开始翻译这条轨时覆盖这一行；旧 `source_hash` 的修订不再被指向，按第 4 节不列出、不计入。

### 3.2 任务键与队列

- 任务身份是 Core `TranslationJobKey(string MediaId, string TrackId)`（`Translation.Queue`，`readonly record struct`）。`TranslationQueue` 的任务表和 `Snapshot`、`Stop`、`StopAndWaitAsync`、`Forget`、`RetryFailed`、`RetryBatch`、`UpdatePosition` 都按键查；`TranslationJobRequest` 加 `TrackLabel` 和 `Key`，`JobSnapshot` 加 `TrackId`、`TrackLabel` 和 `Key`，`TranslationChanged` 加 `TrackId`。
- 同一个键已有进行中的任务时，“开始”不重复入队；同一视频另一条字幕轨开始时排到队尾。队列仍是同一时间一个任务、最多 2 批在途（[architecture-translation.md](architecture-translation.md) 第 7.2 节）。
- “前面还有 n 个翻译任务”：活动顺序里排在这个键之前、仍在进行中的任务数。
- 播放页切换字幕轨不停止任何任务：`PlayerTranslations.SetTrack` 只换显示的轨，按新轨的 `source_hash` 解析译文；队列变化事件只在键等于当前轨、或任务快照的 `source_hash` 等于当前轨时刷新译文；同一视频其他轨的变化只刷新字幕轨状态。

### 3.3 状态

- **单条字幕轨**：`TranslationQueue.TrackStatus(TranslationJobKey key, string sourceHash)`。有这个键的进行中任务时取任务快照；否则按第 2 节的显示规则和“视频的翻译状态”计算。`VideoTranslationStatus` 加 `IsQueued`（任务状态为排队），区分“排队中”和“翻译中”。
- **字幕菜单（UX-PLY-04）和“字幕轨”选择块（UX-TRN-06b）**：`SubtitleTrackItem` 加 `Badge`（文字）和 `BadgeKind`（`None`、`Done`、`Partial`、`Running`、`Queued`，决定颜色），由 Presentation `TrackStatusText.Badge(VideoTranslationStatus)` 生成：已翻译“已翻译”，部分翻译“45%”，翻译中“翻译中 45%”，排队中“排队中”，未翻译为空。百分比 = 已合格条数 ÷ 总条数，向下取整；总条数为 0 时按 0。`PlayerSubtitles` 在加载完成、切换字幕轨和 `PlayerTranslations.Changed` 时重建列表；“翻译”页的选择块读同一个列表，选择时调用 `PlayerSubtitles.SelectTrack`。
- **视频（海报、观看历史，UX-TRN-13）**：`TranslationQueue.StatusOf(string mediaId, string? preferredTrackId)`：
  1. 这个视频有进行中的任务时显示该任务（正在翻译的优先，其次最早排队的）；
  2. 否则取 `preferredTrackId` 的链接，调用方传 `media_subtitle_choice` 记住的轨；没有记住的轨或它没有链接时，取 `linked_utc` 最新的链接；
  3. 用这条链接的 `source_hash` 按第 2 节计算；没有链接为未翻译。

  自动选择的轨不写 `media_subtitle_choice`，所以第 2 步退回最近开始翻译的那条，通常就是自动选择的轨。

### 3.4 字幕轨简称

Presentation `SubtitleTrackLabel.Short(SubtitleTrack track)`：内封轨为“名称 · 格式”（名称同 `SubtitleTrackLabel.Name`，格式为 SRT、ASS、SSA、MP4 文字，如“SDH · SRT”）；外挂轨为“外挂 ”加小写格式名（如“外挂 srt”）。用于后台翻译任务（UX-TRN-10、UX-BRW-08）、缓存列表和删除确认框（UX-SET-04、UX-SET-05）；开始翻译时写进 `TrackLink.TrackLabel`。迁移来的空简称显示为“英语字幕”。

### 3.5 按字幕轨删除缓存

- `CachedVideo` 加 `TrackId`、`TrackLabel` 和 `Key`；`ListVideos` 每个（`media_id`, `track_id`）一行，按这条轨 `source_hash` 最近修订的创建时间倒序；`Plan(TranslationJobKey key)`、`Delete(TranslationJobKey key, bool deleteUnusedGlossaries)`。`Totals` 的视频数仍按不同的 `media_id` 计。
- 删除仍按 `source_hash`：删掉这条轨 `source_hash` 的全部修订，以及所有指向它的链接行；同一视频其他字幕轨的链接和修订不动。“共用同一份字幕”列出其他指向同一 `source_hash` 的链接（同一视频另一条内容相同的轨也算）。
- 要删的链接里有进行中的任务时，按键调用 `StopAndWaitAsync`，任何一个 10 秒内没停下就不删除。
- 实现后第 4 节按本节改写。

## 4. 按视频删除翻译缓存（TRN-15）

已实现（M7 T03）。

- 缓存按字幕内容（`source_hash`）共享，视频的翻译状态由 `media_translation.source_hash` 查出。删除某个视频的缓存时，删掉该 `source_hash` 的全部修订（任何状态，`cue_result` 随外键级联删除），以及所有指向这个 `source_hash` 的 `media_translation`；共用同一份字幕的其他视频一起变为“未翻译”，确认框里列出它们。只删修订不删链接，或只删链接不删修订，都会让重新打开的视频仍显示旧译文，所以不做。
- 对照表：这些修订锁定的 `glossary_series_key` 中，没有被其他 `source_hash` 的修订锁定的，才允许“同时删除”（删掉该键下全部 `series_context` 修订），默认不删；仍被其他集使用的保留。
- 视频正在翻译时，先停止翻译并等它结束（最多 10 秒），再删除；超时则不删除。
- 缓存管理列出有修订的 `media_translation`，按最近一次修订的创建时间倒序；占用空间为这些修订的 `cue_result` 里译文和释义的 UTF-8 字节数之和。换过翻译轨后不再被任何视频指向的旧修订不列出、不计入，也不清理。
- 接口：Core `ITranslationCacheMaintenance`，Infrastructure `SqliteTranslationCacheMaintenance`；停止并等待用 `TranslationQueue.StopAndWaitAsync`。
