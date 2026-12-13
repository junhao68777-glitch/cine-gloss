# 媒体服务器验收

用途：记录 SRC-01（接入 Jellyfin、Emby）的自动测试、本机测试服务器检查与用户检查。
更新：2026-12-13（本机集成验收与对话框外观复测）。

本机使用 Jellyfin 12.4.0、Emby 4.10.3.0。Jellyfin 使用用户授权的《权力的游戏》第六季，Emby 使用合成样片。步骤见 [plan/plan.md](plan/plan.md)。

| 检查项 | 结果 | 日期 |
| --- | --- | --- |
| 全量 Debug 构建与测试 | 通过。0 警告、0 错误，1,342 项通过、8 项显式跳过。 | 2026-12-13 |
| Jellyfin 同机发现、手动地址、登录、选库、同步 | 通过。使用临时测试密码，Shows 和 Movies 均已同步。截图 `connect-find.png`、`connect-libraries.png`、`settings-online.png`。 | 2026-12-13 |
| Jellyfin 与本地合并，默认本地，记住所选来源 | 通过。《权力的游戏》一张剧集卡，10 集各有两份，集列表无重复。截图 `detail-merged-fixed.png`、`detail-selected-server.png`。 | 2026-12-13 |
| Jellyfin 独有电影单独成卡 | 通过。详情显示服务器资料来源，无“重新匹配”入口。截图 `jf-server-only-details.png`。 | 2026-12-13 |
| Jellyfin 原始文件直放、内封字幕与译文复用 | 通过。S06E03 的 5 条候选字幕哈希与本地一致，复用了已缓存译文。截图 `play-server-source.png`、`jf-embedded-tracks.png`。 | 2026-12-13 |
| Jellyfin 进度和已看双向同步 | 通过。S06E03 本机保存 `478102 ms`，服务器返回 `4781029999 ticks`。服务器标记 S06E04 已看后，同步在应用显示“在其他设备上观看”。截图 `jf-recent-other-device.png`。 | 2026-12-13 |
| Jellyfin 断线时重连提醒、离线标记、恢复后补写 | 通过。S06E04 停服后跳到未缓存区，显示重连提醒和超时对话框。本机待补写和观看记录均为 `626291 ms`、未看完。重启并重新扫描后，Jellyfin 恢复在线，待补写记录清空，`UserData` 返回 `6262910000 ticks`、`Played=false`。截图 `t10-reconnecting.png`、`t10-connection-lost.png`、`t10-card-offline.png`、`t10-jellyfin-restored.png`。 | 2026-12-13 |
| Jellyfin 4K 直放分辨率 | 通过。S06E03 的远程和本地播放均为 HEVC 3840×2160，使用相同的 SDR 输出配置。 | 2026-12-13 |
| Jellyfin HDR 显示输出 | 未验证。本机比对时 Windows HDR 处于关闭状态。 | 2026-12-13 |
| 服务器离线时播放本地文件 | 通过。截图 `jf-local-playback.png`。 | 2026-12-13 |
| 应用日志无令牌和测试服务器地址 | 通过。对 `Token=`、`X-Emby-Token` 及两个本机测试地址搜索，匹配 0 次。 | 2026-12-13 |
| 第六季片源只读使用 | 通过。验收前后 13 个源文件的路径、大小、秒级写入时间差异为 0。 | 2026-12-13 |
| Emby 同机发现、手动识别、登录、选库、同步、播放 | 通过。合成剧 `CineGloss Demo Show` S01E01 列出 4 条内封和 1 条外挂字幕。截图 `emby-recognized.png`、`emby-libraries.png`、`emby-tracks.png`。 | 2026-12-13 |
| Emby 公开信息和类型识别 | 通过。带和不带 `/emby` 的公开信息路由都返回 200。响应无 `ProductName`，应用通过带前缀的探测识别为 Emby。 | 2026-12-13 |
| Emby 按原格式读取外挂 SRT | 通过。服务端返回 `1449` 字节，源文件 `1467` 字节。两者统一为 LF 后逐字节一致。 | 2026-12-13 |
| Emby 使用 Sessions 写入进度 | 通过。测试剧集库的最短续播时长设为 0，暂停在 5 秒时 `UserData` 返回 `50000000 ticks`、`Played=false`。 | 2026-12-13 |
| Emby 英文字幕翻译与重开复用 | 通过。S01E01 翻译 20 / 20 句，重开应用播放同一集直接显示中文。截图 `emby-translated.png`。 | 2026-12-13 |
| 统一对话框外观 | Windows 应用 Debug 构建 0 警告、0 错误。离线提示默认聚焦“确定”，Enter 关闭；连接向导和重新匹配可用 Esc 关闭；断开确认默认聚焦“取消”，Enter 取消；清空记录确认默认聚焦“取消”，方向键可移到“清空”，Esc 取消。停服后播放页的断线弹窗默认聚焦“重试”，点击“退出播放”返回首页。截图 `dialog-offline-final.png`、`dialog-connect-final.png`、`dialog-disconnect-final.png`、`dialog-rematch-final.png`、`dialog-clear-history-final.png`、`dialog-reconnect-final.png`。 | 2026-12-13 |

## 用户检查

| 检查项 | 结果 | 日期 |
| --- | --- | --- |
| 自己的 NAS 或另一台电脑上的服务器：局域网发现、跨设备进度同步 | 未验证 | |
| 手柄走连接对话框（B 键返回）和详情页来源选择 | 未验证 | |
| 离线卡片、提示条、重连提示的观感 | 未验证 | |
| 大剧集库（几千集）的同步耗时 | 未验证 | |
| 打开 Windows HDR 后比较同一 4K 片源的本地和远程 HDR 输出 | 未验证 | |
