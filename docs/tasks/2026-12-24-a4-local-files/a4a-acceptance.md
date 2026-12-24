# A4a 验收记录

用途：记录安卓 A4a（本机文件、文件夹、单独打开、打开方式、重新授权）以及随同修复的两个 A3b 问题的验收结果、实际数据和未验证项。
更新：2026-12-24（T07 完成，用户必查项 1、2 通过）。

## 1. 概述与构建

- 分支：`a4a/local-files`，基线：`67fae09`（`origin/main` 未前进）。
- 任务提交：T01 `0ca2dfb`、T02 `22fd56e`、T03 `fbccec7`、T04 `bb4a146`、T05 `1fd3ef1`、T06 `aeccce5`。
- 解决方案构建：`dotnet build source/CineGloss.slnx -c Release` 0 警告。
- 全量测试：`dotnet test --solution source/CineGloss.slnx -c Release --no-build` → **1560 通过，0 失败，8 跳过**（共 1568；顺手修复了 `TranslationQueueTests.StopAll_stops_running_and_queued_jobs_without_starting_the_next` 既有竞态：在调用 `StopAll()` 前等待 `transport.Requests.Count == 1`）。
- 安卓包：正式包（`tmp/a4a/official`）和自检包（`tmp/a4a/selftest`）均为 **0 警告**。

## 2. 已验证项

### 2.1 Windows 数据库升级（T07 步骤 2）

- 使用用户现有数据库 `cinegloss.db` 的只读副本验证迁移（未改原库，检查后已删除副本）：
  - `user_version` 从 **15 → 16**；
  - 新表 `local_grant` 已创建，行数为 **0**；
  - `watch_history` **18** 条未变、`library_root` **5** 条未变（路径逐条相同）、`translation_revision` **15** 条未变；
  - 原有 **131** 条 `media_item` 路径无一移除（启动自动扫描新发现 1 条本地视频，变为 132 条）。

### 2.2 安卓权限与入口（T07 步骤 5）

- 两台设备（K70 / Android 16，小米平板 5 / Android 13）执行 `dumpsys package com.cinegloss.app` 核对：无任何 `READ_EXTERNAL`、`WRITE_EXTERNAL`、`READ_MEDIA`、`MANAGE_EXTERNAL`、`STORAGE` 权限。
- `OpenWithActivity` intent filter 已注册 `video/mp4`、`video/x-matroska`、`video/matroska`、`application/x-matroska` 四种 MIME 类型。
- 自检包 `cg_check=privacy`（含 `cinegloss-local://` 与 `content://` 检查）：两台均 `private_token=0 log_address=0 zip_token=0 zip_address=0 tested_tokens=3`；`CGLOG` 日志中未检出 `cinegloss-local://` 或 `content://`。
- 自检包基础检查：两台均 `done failed=0`。

### 2.3 单独打开、字幕、断网与通知（T07 步骤 3、5）

- **K70**：
  - 单独打开 `NoSubSample.mkv`（`Download/CgA4/`）：`playback.origin ms=0`、`playback.first_frame ms=463`。
  - 添加外挂字幕 `sub_v1.srt`：`subtitle.loaded ms=29 tracks=1 candidates=1 cached=0 read=1 failed=0 method=file`，添加后立即选中并显示；菜单显示 `sub_v1.srt · 自动 · 外挂 SRT · 2 条`。
  - 后台翻译完成与 T06 通知：`android.title=String (已翻译)`，`android.text=String (NoSubSample)`，无多余说明行。
  - 删除原 `sub_v1.srt`、强制结束应用后在飞行模式下打开：`subtitle.loaded ms=45 tracks=1 candidates=1 cached=1 read=0 failed=0 method=none`，`playback.first_frame ms=547`，模糊译文与 `● 已翻译` 按钮直接显示（测完已关闭飞行模式）。
  - `Offsetcue Sample (2026).mkv`（起点 12 秒）：`playback.origin ms=12000`、`first_frame ms=364`，播放 `00:02` 时字幕对齐 `00:00 Loop cue number 1 back to back.`。
  - `Offsetmp Sample (2026).mp4`（起点 12 秒）：`EmbeddedSubtitleReader.ReadStartTimeAsync` 对非 Matroska 容器返回 `TimeSpan.Zero`，`playback.origin ms=0`，画面 `00:14` 与 `00:12 Loop cue number 1` 对齐。
  - `Extsub Sample (2026).mkv`：自动加载同目录外挂 ASS（`method=file`，`first_frame ms=291`）。
- **平板 5**：
  - `Offsetcue Sample (2026).mkv`：`playback.origin ms=12000`、`first_frame ms=854`。
  - `Offsetmp Sample (2026).mp4`：`playback.origin ms=0`。

### 2.4 文件夹与重新授权（T07 步骤 4）

- **K70**：
  - 添加 `Movies/CgA4`（5 部视频）：`library scan 1 5/0/0/0 88`（88 ms）；仅含集号的 `SignalShow/E01.mkv` 按文件夹名出现在电视剧墙。
  - `cg_local=age` 后回到前台：触发增量扫描 `library scan 1 0/0/0/0 68`（68 ms）。
  - `cg_local=release` 后强制结束并重开（系统 `releasePersistableUriPermission` 在进程结束前仍保留临时授权，重启后生效）：设置页显示 `CgA4`、红字 `5 部 · 无法访问`、白色 `重新选择` 按钮和 `移除` 按钮。
  - 重新选择 `Movies/CgA4`：`library scan 1 0/0/0/0 45`（45 ms），5 条记录全部保留，红色告警清除。
- **平板 5**：
  - 添加 `Movies/CgA4`：`library scan 1 5/0/0/0 133`（133 ms）。
  - `cg_local=age` 后回到前台：`library scan 1 0/0/0/0 66`（66 ms）。
  - `cg_local=release` 后强制结束并重开：显示红字 `5 部 · 无法访问` 与 `重新选择` 按钮。
  - 重新选择 `Movies/CgA4`：5 条记录全部保留恢复。

### 2.5 T05 重新翻译继续（真机 + 单测）

- 单元测试（`TranslationPanelViewModelTests`）：42/42 通过，覆盖停下后继续、重建队列和 ViewModel 后继续（假服务只收到未完成批次）、有失败批次优先重试、无未完成修订时保持 `已翻译`。
- **K70 真机**：对 `Offsetcue Sample`（55 条，批次大小 20）首次翻完 4 批后开始重新翻译，完成第 3 批（18 条）和第 1 批（20 条）后停止（`state=stopped done=38 total=55`）；强制结束并重开后“翻译”页主按钮为强调色 `继续重新翻译`；点击后假服务仅收到未完成的第 2 批（17 条）并完成（`done=55 total=55`）。

### 2.6 首帧速度（NFR-02）

- 使用本地 335 MB 的 `Loopcue Sample (2026).mkv` 在两台设备各测 5 次（点播放到首帧）：
  - **K70**：`421, 404, 411, 429, 425 ms`（均 < 2 秒）。
  - **平板 5**：`372, 601, 356, 432, 408 ms`（均 < 2 秒）。
- 说明：因 USB 推送约 7.95 GB 的 4K S07E04 耗时较长，本次以 335 MB 本地 MKV 样片替代测量；4K S07E04 本机首帧未单独计时。

### 2.7 设备恢复（T07 步骤 6）

- 已停止假服务 `Slow-Chat.cs`。
- 已执行 `cg_ai=restore`：K70 日志为 `result=restored key_restored=1 revisions=3`（真实 Key 已还原，测试修订已清理）；平板 5 日志为 `result=restored key_restored=0 revisions=0`（原无 Key）。
- 已恢复旋转设置、关闭飞行模式、清除 `adb reverse` 与 `/sdcard/` 临时截图文件。
- 两台均已覆盖安装正式包 `0.0.0-dev`，保留 `/sdcard/Movies/CgA4`、`/sdcard/Download/CgA4` 及已添加的测试文件夹供用户检查。

## 3. 未验证项与替代说明

以下项目本次未在真机执行或缺乏条件，未记为通过（其中核心规则多已有单元测试覆盖）：

- **Windows 端到端界面冒烟**：未在隔离数据目录启动 `App.Windows` 走完样片播放、查词、翻译和重新翻译界面操作（仅验证了全量构建测试和真实数据库副本升级）。
- **“打开方式”真机点按闭环**：已通过 `dumpsys` 核对 4 类 MIME 注册和编译通过，未在两台系统文件管理器中实际点击打开 MKV/MP4、播放超过 1 分钟、切视频保存进度、以及强制结束触发 `NeedsRepick` 对话框和选错文件提示（详见 `a4a-ui-parity.md`）。
- **字幕边界与错误提示真机操作**：同名不同内容字幕覆盖、`empty.srt` 提示“这个字幕文件读不出来”、选图片或 `fake.avi` 提示“只支持 mkv 和 mp4 文件”未在真机逐步录屏（逻辑由 `AddedSubtitlesTests`、`LocalFileOpenerTests` 等覆盖）。
- **文件夹部分真机场景**：先单独打开再添加文件夹归并、新增文件三种触发（含平板实际静默等待 10 分钟以上）、手动改名文件夹、移除再添加、添加子文件夹提示、以及连接在线 Jellyfin 共用同步标记，未全部在真机逐项走完（核心规则由 `LocalFoldersTests`、`SqliteLibraryRepositoryTests` 等覆盖）。
- **NFR-02 大体积 4K 样片**：以 335 MB 本地 MKV 样片替代约 7.95 GB 的 S07E04 测量。
- **横屏与重新选择弹窗截图**：详见 [a4a-ui-parity.md](a4a-ui-parity.md)。
- **存储卡 / U 盘**：无对应硬件设备，记为未验证。

## 4. 用户检查（T07 步骤 7，约 10 分钟）

1. **合并前必查**：两台设备各重启一次并由用户解锁。确认文件夹里的视频和单独打开的视频都能直接续播；重启前从文件管理器打开的视频，按提示重新选择后从原位置继续。—— **已通过**（2026-12-24，用户确认）。
2. **合并前必查**：在 K70 上添加一个自己的文件夹，再从文件管理器打开一个自己的视频，确认操作和返回都顺手。—— **已通过**（2026-12-24，用户确认）。
3. **合并后检查**：日常使用几天，观察扫描有没有漏掉或重复的影片。—— **待完成**。
