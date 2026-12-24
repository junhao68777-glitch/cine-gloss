# 架构：安卓翻译与后台运行

用途：安卓版翻译的宿主部分：后台运行、通知、从通知打开、导出和测试方法；翻译规则两端共用，见 [architecture-translation.md](architecture-translation.md)，断网等待见 [architecture-translation-network.md](architecture-translation-network.md)，总览见 [architecture-android.md](architecture-android.md)，界面见 [product-design-android-player.md](../product-design/product-design-android-player.md) 第 4 节。
更新：2026-12-24，v1.1（A3a 已实现第 1、2、6 节；第 3～5 节随 A3b 实现；补充 `SqliteLexiconStore` 并发锁修复结论）。

第 1、2、6 节已实现（A3a）；第 3～5 节为目标规则，尚未实现（A3b）。

## 1. 接入

- `AppServices` 按 Windows 宿主的方式组装 `TranslationQueue`、缓存、请求记录和剧集背景。队列是应用级单例，不依赖播放页。
- `PlayerHost` 建会话时一并建 `PlayerTranslations`、`PlayerReference` 和 `LineTranslationReveal`，传给 `PlayerSubtitles` 和 `PlayerLookup`。
- 点“开始翻译”时词典还在解压（只在首次启动，约 1 秒），先等它就绪再入队，否则请求里没有词典未收录的词。词典不可用时照常翻译。

## 2. 后台运行

采用类型为 `dataSync` 的前台服务。

| 方案 | 结论 | 理由 |
| --- | --- | --- |
| `dataSync` 前台服务 | 采用 | 安卓 13 起可用；自带常驻通知，对应 AND-05；等待网络时服务仍在，恢复后能立刻继续 |
| 用户发起的数据传输任务（`setUserInitiated`） | 不采用 | 安卓 14 才有，安卓 13 还要另写一套；运行时机由系统决定 |
| WorkManager | 不采用 | 长任务最终也是前台服务，限制相同，只多一层 |

- **权限**：`FOREGROUND_SERVICE`、`FOREGROUND_SERVICE_DATA_SYNC`、`WAKE_LOCK`、`POST_NOTIFICATIONS`。
- **启动**：用户点“开始翻译”“继续翻译”“重试”时启动，这时应用一定在前台。应用在后台时系统一般不允许启动前台服务，所以等待网络期间不停止服务。
- **停止**：队列里没有活动任务时停止服务。用 `StartCommandResult.NotSticky`，进程被系统结束后不自动重建。
- **唤醒锁**：有请求在途或在退避时持有 `PARTIAL_WAKE_LOCK`，等待网络时释放。
- **时限**：安卓 15 起，`dataSync` 前台服务在 24 小时内累计最多运行 6 小时，应用回到前台时重新计算。收到 `onTimeout` 后立即停止全部任务并 `StopSelf`，超过几秒不停会被系统判为崩溃。
- **从最近任务划掉**：`OnTaskRemoved` 里停止全部任务并停止服务（AND-05）。
- **进程被系统结束**：队列不落盘，下次启动不自动继续，已完成的条目在缓存里，由用户点“继续翻译”。

在小米系统上实测结论（T01，2026-12-24）：

- **平板 5（Android 13）**：模拟深度休眠下两批 240 秒请求均正常完成（`status=200`、0 断开）。同时暴露出并发完成时的 `SqliteException`：在 T06 集成验证中复现并定位根因为 `SqliteLexiconStore` 在 UI 线程查词与后台翻译线程之间无锁共用同一个 `SqliteConnection` 和预编译 `SqliteCommand`（触发 `SQLite Error 21`）；已加锁保护全部查询与释放，并在 `SqliteTranslationStore` 记录 `SqliteErrorCode`、`SqliteExtendedErrorCode` 与方法名，任何意外异常都会让任务结束、释放唤醒锁、停止服务并保留已存译文供继续翻译。
- **K70（Android 16 / HyperOS 3）**：未放开省电限制时，锁屏后被小米 `GreezeManager`（`fz_timeout=5000`，`dumpsys greezer` 与 `logcat` 记录 `FZ uid … reason : from system`）每约 5 秒冻结一次，网络请求持续断开并失败。
- **决定**：不改 K70 省电策略，不做省电引导，也不换后台方案；接受小米锁屏冻结造成的中断，已完成的译文保留在缓存里，解锁后由用户继续翻译。

## 3. 通知

- 两个静音渠道：进行中、结果。进行中的通知由前台服务持有，用 `FOREGROUND_SERVICE_IMMEDIATE` 立即显示；不设的话系统可能延后约 10 秒，而一集常常不到 1 分钟就翻完。
- 内容取自队列快照，最多每秒更新一次。“停止翻译”用 `PendingIntent` 发给服务，只停当前显示的任务，排队的下一个接着开始。
- 结果通知按“视频 + 字幕轨”各一条，再次开始翻译时撤掉旧的。

## 4. 从通知和任务列表打开

通知和浏览页任务列表走同一个入口，带媒体 ID 和字幕轨 ID（UX-AND-53）：

- 播放会话就是这个视频：回到已有的播放页，打开“翻译”页，不重建播放器。
- 不是：经 `PlaybackLauncher` 打开，`PlayerSession.OpenTranslationPanel` 为真，并以暂停状态开始。原来的会话按平常的关闭流程保存进度。
- 移动数据询问（UX-AND-11）照常出现。

## 5. 导出

导出内容由共享的 `BilingualExporter` 生成，用 `ACTION_CREATE_DOCUMENT` 让用户选位置，写入返回的 URI。不申请存储权限。

## 6. 测试

- 自动检查用假 AI 服务，不用真实 Key，也不产生费用。脚本 `scripts/android/Slow-Chat.cs` 按 OpenAI 流式格式返回合格的译文，每批的耗时可调，并记下每个请求到达和断开的时间。把一集拖到 15 分钟以上，才能测出锁屏后的限制：真实服务翻完一集通常不到 1 分钟。
- 锁屏测试经 Wi-Fi 访问电脑上的假服务。`adb reverse` 走设备的本机地址，测不出系统对应用联网的限制。电脑的防火墙要临时放行这个端口，写进计划的“执行授权”，测完删除规则。
- 充电时系统不进入深度休眠，分两步测：
  1. 用 `adb shell dumpsys battery unplug` 和 `adb shell dumpsys deviceidle force-idle` 模拟，测完用 `deviceidle unforce` 和 `battery reset` 还原。
  2. 拔掉数据线真实锁屏 10 分钟，之后对照假服务的记录和应用日志。
- 用真实服务完整翻译一集由用户完成，Key 由用户在设备上输入。
