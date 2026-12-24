# 架构：翻译缓存与字幕轨

用途：翻译缓存的技术方案：缓存身份、修订与显示规则、视频与字幕轨的链接、按字幕轨分别翻译的任务与状态、删除翻译缓存；翻译流程见 [architecture-translation.md](architecture-translation.md)，表结构总览见 [architecture.md](architecture.md) 第 4.1 节。
更新：2026-12-05，v1.3（记录已实现的参考指纹与缓存读取；v1.2 第 3 节按实现记录字幕轨链接、队列和状态，第 4 节改为按字幕轨删除缓存；v1.1 第 1 节加参考译文指纹（TRN-24，目标规则）；第 3.1、3.3 节随之加 `reference_fingerprint`；v1.0 从 architecture-translation.md 第 5 节和 architecture.md 第 4.1 节的“按视频删除翻译缓存”移出；加第 3 节按字幕轨分别翻译 TRN-23 的方案）。

## 1. 缓存身份（TRN-07）

已实现（M4～M7）。

- `source_hash`：见 [architecture-player.md](architecture-player.md) 第 3.2 节，只由字幕文本决定。
- `profile_fingerprint` = SHA-256（规范化的接口地址主机名 + 模型名 + `PromptVersion` + 输出格式版本 + 释义规则版本 + 基础词表版本）。
- `cache_key` = SHA-256（`source_hash` + `profile_fingerprint`）。不包含 Key、任务 ID、时间、文件路径（L08）。
- **参考译文**（TRN-24）：这次翻译带了参考时，`cache_key` = SHA-256（`source_hash` + `profile_fingerprint` + 参考指纹）；参考指纹只由参考内容和参考规则版本决定，算法见 [architecture-translation-reference.md](architecture-translation-reference.md) 第 6 节。不带参考时公式不变，参考规则也不进 `PromptVersion`，所以没有中文字幕的视频和已有缓存都不受影响。参考轨的分类（简体、繁体、双语）不进指纹。换参考轨、改为“不使用参考”都相当于换了进指纹的配置，按第 2 节显示旧译文；改回原来的选择时原缓存直接命中。
- **不进入指纹的项**：批次大小、并发数、上下文条数、思考强度、最大输出。它们只影响请求怎么拆、模型想多久，不改变要求的输出内容；改动后已有缓存继续有效，同一修订里允许混合。
- **对照表也不进指纹，而是按修订锁定**：新建修订时，把当时可用的对照表（`series_key` + 修订号，或“无”）记在 `translation_revision` 上；“继续翻译”沿用它。对照表之后生成或更新，只影响以后新建的修订（其他集开始翻译、重新翻译）。这样背景首次生成失败、之后又成功时，已翻的条目不会失效，同一修订里的译名也保持一致。

## 2. 修订

已实现（M4～M7）。

- 每个 `cache_key` 最多一个 `ready` 修订和一个 `building` 修订。
- **显示规则**：按顺序取第一个可用的：
  1. 当前缓存键的 `ready` 修订；
  2. 同一 `source_hash` 下其他缓存键里最新的 `ready` 修订，即旧配置的译文（换了模型或参考译文，或软件更新改了提示词、输出格式、释义规则、基础词表、参考规则的版本）；翻译过程面板注明“来自旧配置”；
  3. 当前缓存键的 `building` 修订里已合格的条目（部分缓存）；
  4. 都没有时为未翻译。

  其他缓存键下未完成的 `building` 修订不显示，也不接着补。
- **重新翻译**（TRN-16、TRN-08）：
  - 按当前配置新建一个 `building` 修订，期间界面继续显示按上面规则选出的 `ready` 译文（包括旧配置的）；
  - 新修订全部合格后才切换，失败或停止时旧译文不受影响；
  - 未完成的重新翻译修订保留，下次“继续重新翻译”时接着补。
  - **停下后的主按钮**（两端共用 `TranslationPanelViewModel`）：任务不在进行时，主按钮按以下顺序决定：① 本次有失败批次 → “重试失败的批次（n）”；② 有完整译文且当前缓存键下有 `Building` 修订（`TranslationQueue.HasUnfinishedRevision`，查数据库而非内存，重启后同样生效）→ `MainActionKind.ContinueRetranslate`（“继续重新翻译”，强调按钮，可点，无 AI 接口时置灰）；③ 有完整译文 → “已翻译”（不可点）；④ 其余不变。点击“继续重新翻译”时请求带 `Retranslate = true`，不弹确认框，已完成批次不重新请求；全部翻完前继续显示现有译文，控制栏按钮和浏览页仍写“已翻译”。
- **视频的翻译状态**（PLY-10、UX-TRN-13）：显示规则命中 1 或 2 时为已翻译；否则按当前缓存键 `building` 修订的合格条目数 ÷ 总条数计算：
  - 0 为未翻译；
  - 100% 为已翻译；
  - 其余为部分翻译。
- 只改了不进指纹的设置时，缓存键不变。改了进指纹的设置（如换模型）或软件更新改了版本号后，已有完整译文的视频按规则 2 继续显示旧译文，状态仍为已翻译，“开始翻译”不可点；只有点“重新翻译”才按新配置请求。只有其他配置部分缓存的视频显示为未翻译，开始翻译时按新配置从头翻。

## 3. 按字幕轨分别翻译（TRN-23、UX-TRN-06b、UX-TRN-06c）

### 3.1 视频与字幕轨的链接

- 迁移 `0012_media_translation_track`：`media_translation` 改为每个视频每条字幕轨一行，主键（`media_id`, `track_id`），列 `source_hash`、`track_label`（字幕轨简称，见第 3.4 节）、`linked_utc`（最近一次开始翻译这条轨的时间，Unix 毫秒）；外键 `media_id → media_item(id) ON DELETE CASCADE` 不变。SQLite 不能改主键，迁移建新表、复制旧行（`track_label` 为空串，`linked_utc` 取该 `source_hash` 最新修订的 `created_utc`，没有修订时为 0）、删旧表、改名。
- 轨道 ID 沿用字幕提取的 ID（内封 `mkv:<轨号>`，外挂 `file:<文件名>`），重启后不变。
- Core `TrackLink(string MediaId, string TrackId, string TrackLabel, string SourceHash, DateTimeOffset LinkedUtc)`（`Translation.Cache`）。`ITranslationStore.LinkMedia(TrackLink link)` 按（`media_id`, `track_id`）插入或更新；`LinkedTracks(string mediaId)` 按 `linked_utc` 倒序返回这个视频的全部链接；去掉 `LinkedSourceHash`。
- 参考译文（TRN-24）加列 `reference_fingerprint`：这条轨最近一次开始翻译时用的参考指纹，不带参考为空串（迁移见 [architecture-translation-reference-request.md](architecture-translation-reference-request.md) 第 8 节）。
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
  3. 用这条链接的 `source_hash` 按第 2 节计算。没有链接时状态为未翻译。

  参考译文（TRN-24）：当前缓存键用当前模型配置的指纹加链接记下的 `reference_fingerprint` 拼出，不为显示状态去提取参考轨。播放页准备好参考后按实际的参考指纹重新计算。

  自动选择的轨不写 `media_subtitle_choice`，所以第 2 步退回最近开始翻译的那条，通常就是自动选择的轨。

### 3.4 字幕轨简称

Presentation `SubtitleTrackLabel.Short(SubtitleTrack track)`：内封轨为“名称 · 格式”（名称同 `SubtitleTrackLabel.Name`，格式为 SRT、ASS、SSA、MP4 文字，如“SDH · SRT”）；外挂轨为“外挂 ”加小写格式名（如“外挂 srt”）。用于后台翻译任务（UX-TRN-10、UX-BRW-08）、缓存列表和删除确认框（UX-SET-04、UX-SET-05）；开始翻译时写进 `TrackLink.TrackLabel`。迁移来的空简称显示为“英语字幕”。

## 4. 按字幕轨删除翻译缓存（TRN-15）

- Core 的 `ITranslationCacheMaintenance` 由 Infrastructure 的 `SqliteTranslationCacheMaintenance` 实现。`ListVideos` 为每个有修订的（`media_id`, `track_id`）返回一行 `CachedVideo`，含 `TrackId`、`TrackLabel` 和 `Key`，按该轨最近一次修订的创建时间倒序。`Totals` 按不同的 `media_id` 计视频数，按这些链接覆盖的修订计算译文和释义的 UTF-8 字节数。同一修订的空间只计一次。没有链接指向的旧修订不列出、不计入，也不主动清理。
- `Plan(TranslationJobKey key)` 找出与目标轨共用 `source_hash` 的链接，包括同一视频内容相同的其他轨。`Delete(TranslationJobKey key, bool deleteUnusedGlossaries)` 删掉这个 `source_hash` 的全部修订和链接，`cue_result` 随外键级联删除，请求记录一并清理。使用其他 `source_hash` 的字幕轨保留各自的译文。
- 删除前对每个受影响的键调用 `TranslationQueue.StopAndWaitAsync`。任一任务在 10 秒内未停下时中止删除。
- 对照表仍被其他 `source_hash` 的修订锁定时保留。没有其他修订使用时可选择删除该键下全部 `series_context` 修订及对应请求记录，默认保留。
