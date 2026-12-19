# 需求：多端与视频来源

用途：远程视频来源（Jellyfin、Emby、WebDAV、局域网共享）和多端同步的需求及验收标准（SRC、SYN）；约定、强度和其他功能需求见 [requirements.md](requirements.md)，安卓版见 [requirements-android.md](requirements-android.md)。不写界面交互（见 [product-design-sources.md](../product-design/product-design-sources.md)）和技术方案（见 [architecture-sources.md](../architecture/architecture-sources.md)），不记录当前进度（见 [status.md](../status.md)）。
更新：2026-12-20，v1.0（从 requirements.md 4.7 节整节移出，内容不变）。

## 1. 后续版本

远程视频来源按 SRC-01、SRC-02 的顺序做；SRC-03 随时可以验证。Plex 和网盘直连（阿里云盘、115、百度网盘等）暂不接：Plex 登录要走 plex.tv 账号授权，部分功能要付费订阅；网盘接口不公开、经常变，还有账号风控和服务条款风险。网盘用户可以把网盘挂成 WebDAV，通过 SRC-02 使用。

| ID | 强度 | 需求 | 验收标准 |
| --- | --- | --- | --- |
| SRC-01 | 可选 | 接入 Jellyfin 和 Emby 媒体服务器：填写服务器地址并登录后，在浏览页像本地媒体库一样浏览服务器上的电影和剧集，海报、简介、季集分组直接使用服务器整理好的资料；播放时读取原始文件，服务器不转码，画质和音频直通与本地文件相同（PLY-02、PLY-03）；内封和外挂的英文字幕能照常翻译、查词，翻译缓存和观看历史与本地视频一样保留 | 分别连上一台 Jellyfin 和一台 Emby 服务器，能看到服务器上的电影和按季分组的剧集；播放一部 4K HDR 片源时输出分辨率等于源分辨率、HDR 正常；对其英文字幕开始翻译，关掉重开后直接显示译文；服务器离线时浏览页给出提示，本地媒体库照常可用 |
| SRC-02 | 可选 | 接入 WebDAV：添加 WebDAV 地址里的文件夹作为媒体库，按 LIB-01、LIB-02 的规则识别和展示，播放、翻译、查词与本地视频相同 | 添加一个 WebDAV 文件夹后，按 LIB-01 的验收列出电影和剧集，并能播放和翻译 |
| SRC-03 | 可选 | 局域网共享：在 Windows 上用 `\\设备名\共享` 路径或映射的盘符添加媒体库文件夹，用法与本地文件夹相同；不单独做 SMB 协议接入 | 用共享路径添加一个文件夹后，按 LIB-01 的验收列出电影和剧集，并能播放和翻译 |
| SYN-01 | 可选 | 在多台设备之间同步翻译缓存和学习数据 | — |
