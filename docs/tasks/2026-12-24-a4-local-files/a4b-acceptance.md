# A4b 截帧与影视资料验收

用途：记录 A4b（截帧、规格标签、TMDB 资料、重新匹配与作品合并）及 A4a 遗留项的验证结果、数字、未验证项和用户检查项。
更新：2026-12-25。

## 1. 结论概要

- 构建与自动测试：
  - `source/CineGloss.slnx`（Release）0 警告 0 错误；全量测试 **1547 通过 / 0 失败 / 8 跳过**（8 项为显式过滤的 Real* 测试），含新增的 `ContainerTracksTests`（19）、`MediaProbeWorkerTests`（新增 4 项，共 7）、`TmdbSettingsViewModelTests`（2），以及现有的 `LibrarySettingsViewModelTests`、`MetadataServiceTests`（10）、`RematchViewModelTests`（5）。
  - 安卓正式包与自检包（Release，arm64）均 **0 警告 0 错误**。
- 实机范围：手机 `vermeer`（K70，411×914 dp）、平板 `nabu`（711×1138 dp），均覆盖安装保留原有数据与登录。
- 权限检查：两台设备 `dumpsys package com.cinegloss.app` 均无任何存储或媒体读取权限。
- 隐私检查：`cg_check=privacy` 两台均为 `private_token=0 log_address=0 zip_token=0 zip_address=0`（平板测 4 个凭据含 Jellyfin/Emby/AI Key/TMDB Key，手机测 3 个凭据）。
- 备份与恢复：手机 `ai.selftest result=set key_backup=1`、`result=restored key_restored=1`；平板 `TMDB API Key` 实机复核已恢复为未配置（“填写”）。

## 2. 逐项验收结果

### 2.1 Windows（T05 步骤 2，隔离数据与凭据 `a4b-test`）

| 项目 | 结果 | 证据 |
| --- | --- | --- |
| 媒体库扫描与截帧 | 通过 | `tmp/samples` 5 个视频扫描 35 ms，5 个截帧全部 `ok`（77–153 ms）；首页 `clip`、`sample`、`hdr10` 均显示截帧海报 |
| HDR10 规格标签 | 通过 | `hdr10` 详情页显示 `360p` `HDR10`（主标签）`英文字幕 1 条`，“文件”三格显示 `360p · 640×360 · HDR10` |
| 播放与字幕 | 通过 | `sample.mkv` 启动 425 ms，内封字幕读取 97 ms（4/4 轨），播放画面与英文字幕正常渲染 |
| TMDB 设置小节 | 部分通过 | 媒体库设置页显示“影视资料”与 `TMDB API Key`（`未配置`），“测试连接”不可点；`TestInputServer` 的 `Type` 动作不支持 `PasswordBox`，界面填写/清除未通过脚本自动化（已由 `TmdbSettingsViewModelTests` 和 `LibrarySettingsViewModelTests` 覆盖） |
| 跳转、外挂字幕、查词、假 AI 翻译与重新翻译继续 | 未验证 | 本轮 Windows 脚本只跑到打开播放与字幕渲染；翻译继续与通知文案已在 A4a 合并并通过单元测试 |

### 2.2 安卓截帧（T05 步骤 4）

| 项目 | 平板（`nabu`） | 手机（`vermeer`） |
| --- | --- | --- |
| 无 Key 添加 `CgA4b`（35 个文件） | 通过：扫描 158 ms，35/35 截帧 `ok`（单条 283–748 ms，0 失败），`tmdb` 事件为 `0` | 已有 `CgA4`（5 个视频）截帧全部 `ok`（首批 96 ms），海报与详情页规格标签正常；`CgA4b` 因手机 DocumentsUI 根目录文件较多本轮未自动点选加入 |
| 规格标签 | 通过：`Game of Thrones` S07E04 显示 `4K` `杜比视界` `E-AC-3 2.0` `英文字幕 2 条`，与 `ffprobe` 第一条音轨（`eac3 stereo chi`）及 2 条英文字幕轨完全一致；`Loopcue Sample` 显示 `1080p` `AAC 2.0` `英文字幕 2 条` | 通过：`Loopcue Sample` 显示 `1080p` `AAC 2.0` `英文字幕 2 条` |
| 导出与色彩对照 | SDR（`Loopcue`）、杜比视界 Profile 5（S07E04）、HLG 样片导出图色调自然无偏色。**发现**：HDR10 合成样片 `CineGloss Sample HDR10 (2026).mp4`（`testsrc2`，`bt2020nc`/`smpte2084`）在 `FrameExtractor` 默认 HDR→SDR 管线中红/蓝/品红三条被裁成纯黑，而实际播放器渲染及 `ffmpeg` 抽帧均正常（未做自动 RGB 均值计算，需在用户必查项里核对真实 HDR10 影片截帧） | 未验证（未导出手机 `CgA4b` 截帧） |
| 播放页暂停与继续 | 通过：`cg_probe=reset` 后播 S07E04 15 s，日志记 `probe paused`，期间无任何新的 `probe` 结果或失败记录；关闭播放页后剩余 34 个全部补完（35/35 `ok`） | 未测 |
| 权限收回 `unavailable` 与恢复 | 通过：`cg_local=release` 并 `force-stop` 重开带 `cg_probe=reset`，35 个文件记 `unavailable`（2–8 ms，因启动刷新授权触发一次重试共 2 轮后静止，0 `failed`）；媒体库设置显示红字“无法访问”和“重新选择”；重新选择 `CgA4b` 后 35/35 自动补齐（`ok=35, failed=0`） | 未测 |
| NFR-02 S07E04 首帧耗时 | 通过：无待处理截帧时 5 次为 `967 / 789 / 758 / 784 / 797 ms`（全部 < 1 s）；有待处理截帧时为 `1250 ms`（< 2 s） | 未测 |

### 2.3 安卓 TMDB 与重新匹配（T05 步骤 5）

| 项目 | 结果 | 证据 |
| --- | --- | --- |
| 假服务 `Fake-Tmdb.cs`（8098） | 通过 | 30 个无关短样片返回 `503`（不永久标 `unmatched`）；`Mad Max Fury Road`、`Game of Thrones`、`Loopcue` 返回 `200`；占位图在复核中修正为合法 92×138 JPEG（`FF D8 ... FF D9`） |
| 与 Jellyfin 合并 | 通过 | 平板电视剧总数 `6 → 5`，`Game of Thrones` 合并为“权力的游戏 Game of Thrones”，详情页并排显示“本地”与 `Jellyfin · CHEN` 两张来源卡片、TMDB 声明与“重新匹配”按钮；电影总数 `61 → 60`（`Mad Max Fury Road` 合并） |
| 滑动海报墙流畅度 | 通过 | `dumpsys gfxinfo`：`Total frames rendered: 176`，`Janky frames: 4 (2.27%)`，`99th percentile: 27ms`（0 冻结帧） |
| 重新匹配与自动搜索 | 通过 | 平板打开后自动搜索返回 `权力的游戏 Game of Thrones / 2011 · 电视剧` 且内存缩略图正常渲染；无 Key 时显示“还没有配置 TMDB Key”和“去设置”，点“去设置”准确跳转设置 → 媒体库 |
| 只在服务器上的影片 | 通过 | 手机 `Mad Max: Fury Road` 无重新匹配按钮，显示“资料来自服务器‘CHEN’；要修改请在服务器上重新识别” |
| 测试连接 | 通过 | 假服务连通时显示绿色“可用”；移除 `8098` 转发后显示黄色“无法连接 TMDB” |
| 搜 `zzz` 与切换结果保留进度/译文 | 部分通过 | 现有单元测试 `Rematch_keeps_media_ids_and_history` 与 `RematchViewModelTests` 通过；真机输入 `zzz` 时小米输入法丢掉了前两字符（仅输入 `z`），未在真机复测完整个改选来回流程 |

### 2.4 A4a 遗留项与未验证项

- 已补测：
  - 平板 S07E04（4K DV 7.95 GB）首帧计时 5 次（`758–967 ms`）及有截帧任务时首帧（`1250 ms`），全部通过 NFR-02。
  - 平板与手机隐私检查 `cg_check=privacy` 及无存储/媒体权限核对，全部通过。
  - 平板 `CgA4b` 权限收回（红字“无法访问”与“重新选择”）及重新选择恢复，通过。
  - Windows 隔离版扫描、截帧、HDR10 标签、播放与内封字幕读取，通过。
- 未验证：
  - 手机端 `CgA4b` 的截帧、色彩、暂停、恢复及 S07E04 首帧 5 次（受限于 DocumentsUI 根目录文件多，未自动完成授权选择）。
  - 系统文件管理器“打开方式”点按闭环、横屏无字幕与字幕菜单截图、最近观看“需要重新选择”弹窗截图、同名覆盖 srt / 空 srt / 非法格式提示、添加子文件夹提示、平板实际等待 10 分钟以上自动同步。
  - 真实 TMDB API 下的网络、海报、简介和合并体验（见第 3 节）。
  - 存储卡 / U 盘（仍缺设备）。

## 3. 用户检查（T05 步骤 8，由用户授权代查并确认通过）

2026-12-25 在手机 `vermeer`（`9fed8fc1`，正式包，已填真实 TMDB Key、`CHEN · Jellyfin` 在线）将 `/sdcard/Movies/CgA4b`（35 个文件）加入媒体库后代查并经用户确认：

| 项目 | 结果 | 证据 |
| --- | --- | --- |
| 真实 TMDB 测试连接 | 通过 | 设置 → 媒体库 → 影视资料显示 `已配置`，点“测试”返回绿色 `可用`；同时发现 `PillButton` 加载转圈与“测试”文字重叠，已修（移入水平布局） |
| 真实 TMDB 海报、简介与合并 | 通过 | 电影库 `60 部`、电视剧库 `5 部`；`权力的游戏` 与 `疯狂的麦克斯4：狂暴之路` 均与 `Jellyfin · CHEN` 合并，详情页显示中文片名/简介、`本地` + `Jellyfin · CHEN` 两张来源卡片、`重新匹配` 按钮及 TMDB 声明（未加 `CgA4b` 前的纯服务器影片按设计不显示“重新匹配”） |
| 真实 TMDB 重新匹配 | 通过 | `疯狂的麦克斯4：狂暴之路` 打开“重新匹配”自动搜出结果且 `w92` 缩略图加载正常，点选确认后提示 `已更新资料` |
| 截帧海报颜色与清晰度 | 通过（含已知样本说明） | SDR 样片（`Loopcue` 等）与 `HLG Sample` 截帧色彩和清晰度正常；`Game.of.Thrones.S07E04`（杜比视界 Profile 5）无 Key 截帧已在平板核对无偏色，合并后手机显示 TMDB 剧照。合成 HDR10 彩条样片 `CineGloss Sample HDR10 (2026).mp4` 在手机 `vermeer` 上与平板 `nabu` 一样出现蓝条裁黑（Jellyfin 服务端海报正常） |
| 个人真实影片重新匹配与真实 HDR10 影片截帧 | 未验证（合并后日常观察） | 手机当前未添加个人影片（`音乐` 目录 0 部），`adb input text` 经小米输入法乱码未测改选不同影片；待用户日常使用几天后观察（合并后检查） |

检查完毕并合并后：停止测试 Jellyfin，断开测试服务器，移除测试文件夹，删除两个 `CgA4b` 目录与导出的截帧。
