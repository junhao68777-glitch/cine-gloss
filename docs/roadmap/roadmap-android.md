# 开发路线图：安卓

用途：安卓首发版里程碑 A4～A6 的任务和验收标准，以及全部里程碑的排序理由和页面样式的做法；A0～A3 见 [roadmap-android-a0-a3.md](roadmap-android-a0-a3.md)，需求覆盖、风险与预案见 [roadmap-android-coverage.md](roadmap-android-coverage.md)，里程碑总表和开发流程见 [roadmap.md](roadmap.md)，需求见 [requirements-android.md](../requirements/requirements-android.md)，界面见 [product-design-android.md](../product-design/product-design-android.md) 和 [product-design-android-player.md](../product-design/product-design-android-player.md)，技术方案见 [architecture-android.md](../architecture/architecture-android.md)，不记录进度（见 [status.md](../status.md)）。
更新：2026-12-25，v1.9（A6 按定稿的做法改写三个任务；v1.8 A5 按定稿的设计改成五个任务；A0～A3 移到 roadmap-android-a0-a3.md）。

## 1. 任务

“验收”是该任务合并前必须满足的条件。除特别说明外，界面和播放的验收都在红米 K70 和小米平板 5 上各做一遍。

几条排序的理由：

- 两个可能推翻方案的问题（边播边读字幕的闪退、DTS 和 TrueHD 能否出声）放在 A0，查清后才往上做功能。
- 先接服务器再做本机文件：服务器走 HTTP，试做已经跑通；本机文件要改共享的扫描和字幕读取代码，会牵动 Windows 版，放到主流程稳定之后。
- 竖屏字幕列表和横屏字幕一起在 A2 做，两种布局共用同一份字幕状态，分开做要返工。

设置页的框架（手机的分组列表、平板的左右分栏）在 A1 做好，每个里程碑只加自己用到的项，A5 补齐其余。

### 页面样式怎么保证

样式由负责设计的会话定好并写成控件，按计划执行的 agent 只拼页面，不自己定样式。分两步，都由负责设计的会话完成：

1. **页面定稿**（A1 开始前完成）：补齐原型里还没有的页面：海报墙、详情页、搜索、最近观看、连接媒体服务器、“请求与回复”；每页补上加载、出错、空白和离线状态。颜色、字体沿用 [product-design-visual.md](../product-design/product-design-visual.md)。用 `scripts/android/Export-PrototypeShots.ps1` 按两台设备的 dp 尺寸导出参考图，由用户确认。
2. **安卓控件**（A1 的第一个任务 a1/ui-kit）：把颜色、字号、间距、按钮、卡片、菜单、面板、对话框、释义卡写成一套控件，在真机上对照参考图调好。之后的任务只用这套控件拼页面，不自行写颜色和尺寸；缺控件时先加进这一套再用。

A0～A3 的任务见 [roadmap-android-a0-a3.md](roadmap-android-a0-a3.md)。

### A4 本机文件

写计划前先补原型，由用户确认；同时在两台设备上做两项试验：从授权地址读取的耗时、HDR10 和杜比视界的截帧颜色。设计见 [A4 设计](../tasks/2026-12-24-a4-local-files/design.md)，技术方案见 [architecture-android-local-files.md](../architecture/architecture-android-local-files.md)。

A4 分两份计划依次执行：A4a 看本机视频（前四个任务），A4b 海报和资料（其余任务）。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a4/local-source | 固定地址、与平台无关的本机文件接口、起始时间校正；Windows 的行为不变 | 播放、跳转、读取内封字幕都正常；起点不为 0 的 MKV 和 MP4 字幕与声音对得上；NFR-02；Windows 相关测试全部通过，用本地文件走一遍主流程 |
| a4/open-file | 首次使用的三张卡片、单独打开文件、手动添加字幕文件（UX-AND-07、UX-AND-10、LIB-04） | AND-06 的单个文件部分；重启手机后能从最近观看继续播放；断网时译文和查词可用 |
| a4/folders | 添加和移除文件夹、扫描时机、外挂字幕、失去权限后重新选择、单独打开过的文件归入文件夹（UX-AND-08、UX-AND-09、UX-AND-41、LIB-01） | AND-06 的文件夹部分；收回权限后写“无法访问”，重新选择后影片、进度和译文都在；先单独打开再添加文件夹时只有一条记录 |
| a4/open-with | 从文件管理器打开、授权失效后重新选择（UX-AND-58、UX-AND-59） | AND-06 的“打开方式”部分，用两台设备自带的文件管理器测 |
| a4/frames | 截帧和技术信息，播放时暂停（LIB-02） | SDR、HDR10、杜比视界样片的截帧与播放画面对照，不发灰、不偏色；播放时不启动新的截帧 |
| a4/tmdb | TMDB Key、资料、重新匹配、和服务器影片合并（UX-AND-60、LIB-02、LIB-03） | 不填 Key 时没有请求，海报用截帧；填 Key 后与服务器上的同一部影片合并；重新匹配后进度和译文不变 |

### A5 浏览与设置补齐

写计划前先补原型，由用户确认；再补测 A4 的未验证项，发现的问题先修。设计见 [A5 设计](../tasks/2026-12-25-a5-browse-settings/design.md)。五个任务写成一份计划，开一个 PR。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a5/history-delete | 最近观看的删除和清空；服务器影片只在本机删除，两端共用（UX-AND-04、UX-BRW-09、[architecture-sources-sync.md](../architecture/architecture-sources-sync.md) 第 2.4 节） | PLY-10；删除后同步不再出现，服务器上的进度不变，在别处又看过后重新出现；断网看过再删除，联网后也不出现；Windows 旧数据库升级后记录不变 |
| a5/search-sync | 搜索（UX-AND-40）、同步标记的浮层（UX-AND-01、UX-AND-41） | 按片名和本机文件名都能搜到，返回后结果还在；手机首页同时有同步和翻译任务时，按钮都完整可见 |
| a5/detail | 详情页的视频文件、演员、资料、文件（UX-AND-05） | 手机和平板截图与原型一致；TMDB 资料、只在服务器上、有两个本地文件的影片各看一部 |
| a5/position | 返回和旋转时保持位置（UX-AND-02、UX-AND-61） | 从详情页返回后，海报墙的排序和位置不变；平板 5 在首页、海报墙、详情页横竖切换后，原来的影片仍在屏幕内 |
| a5/cache-motion | 缓存管理（TRN-15、UX-SET-04、UX-SET-05）、减少动画（UX-AND-62） | 删除一条字幕轨的译文后显示为未翻译，它的请求记录也不存在（TRN-22），同一视频的其他字幕轨不受影响；系统关闭动画后大图不轮换 |

### A6 发布

写计划前先补原型：新版本提示和开源许可页先在原型里定稿。

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a6/release-pipeline | 用 A1 的发布密钥签名、打包核对、随包许可文件、安卓专用的 tag 和发布流程、原生库对应源码、更新日志。规则写进 [architecture-android-release.md](../architecture/architecture-android-release.md) | 缺签名密钥时不发布；签名密钥不进仓库和日志；Windows 旧版检查更新、README 的“最新版本”和下载链接都仍指向 Windows 版 |
| a6/update-check | 启动后检查新版本并提示，由用户下载安装（AND-08）；开源许可页；提示条位置和对话框底色的修复 | 有新版本时能提示并下载；启动检查失败不打扰；安卓版不把 Windows 的发布当成新版本 |
| a6/v1-release | 逐条验收 AND-01～AND-09、用两个正式的测试版本实测升级、用户检查、README 加安卓版说明、发布 1.0.0 | 从上一个版本覆盖安装，设置、译文、观看记录都在；“必须”项全部通过，没通过的由用户决定是否放行；发布按 [roadmap.md](roadmap.md) 2.6 节确认 |
