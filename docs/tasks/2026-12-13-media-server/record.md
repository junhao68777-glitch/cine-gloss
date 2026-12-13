# 媒体服务器记录

用途：记录接入 Jellyfin、Emby（SRC-01）过程中的决定、依据和问题。
更新：2026-12-13（建立）。

## 规划时的决定

- 不改 `roadmap.md`：v1 的 M0～M7 已完成，之后的功能都按单个任务目录管理；roadmap 本身已超过 20KB，另行拆分。
- 任务分支 `feat/media-server` 从 `main` 新建，带上需求、产品设计和技术方案的两个文档提交，不与中文影视的分支混在一起。规划在 worktree `E:\watch-sources` 里写；执行目录定为 `E:\watch\tmp\worktrees\media-server`（项目里其他 worktree 也放在被忽略的 `tmp/` 下），执行开始时把规划用的 worktree 移过去。
- 用户选定：内封字幕用自己的读取器通过 HTTP 分段读；服务器条目并进现有的 `media_item` 和 `library_title`。
- 对技术方案的细化（请求头经 `IVideoSource.HttpHeaders`、修改时间取 `DateCreated`、按作品记住来源 `preferred_source`、外挂字幕下载到缓存、可用性统一判断、服务器状态内存表、剧集键同本地规则、测试服务器、方案拆分）见计划“规格依据 B”，由 T01 写回方案。
- 真机测试用 Jellyfin 12.4 和 Emby 4.10.3.0 的免安装包，在 `tmp/` 下轮流运行；管理员密码为空，避免输入或保存任何密码。
