# 架构：安卓翻译与后台运行

用途：安卓版翻译的宿主部分：后台运行、通知、从通知打开、导出和测试方法；翻译规则两端共用，见 [architecture-translation.md](architecture-translation.md)，断网等待见 [architecture-translation-network.md](architecture-translation-network.md)，总览见 [architecture-android.md](architecture-android.md)，界面见 [product-design-android-player.md](../product-design/product-design-android-player.md) 第 4 节。
更新：2026-12-24，v1.2（A3a/A3b 全部实现；补通知与打开入口细化、导出编码、`TranslationStatusCache`、`dataSync` 60 秒真实超时实测结论与自检 Key 暂存）。

第 1～6 节均已实现（第 1、2、6 节为 A3a，第 3～5 节为 A3b）。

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
- **时限**：安卓 15 起，`dataSync` 前台服务在 24 小时内累计最多运行 6 小时，应用回到前台时重新计算。收到 `OnTimeout` 后在回调里同步执行 `TranslationResultNotifier.StopForTimeLimit()`（为每个活动/排队任务各发一条“翻译已暂停”）、`StopForeground`、`StopSelf`。K70（Android 16）已通过 `device_config put activity_manager data_sync_fgs_timeout_duration 60000` 实测真机触发：进程号不变无崩溃，日志记录 `translation.service timeout type=1`，已完成条目保留并留下“翻译已暂停”通知，再次启动跳过已完成条目。
- **从最近任务划掉**：`OnTaskRemoved` 里停止全部任务并停止服务（AND-05）。
- **进程被系统结束**：队列不落盘，下次启动不自动继续，已完成的条目在缓存里，由用户点“继续翻译”。

在小米系统上实测结论（T01，2026-12-24）：

- **平板 5（Android 13）**：模拟深度休眠下两批 240 秒请求均正常完成（`status=200`、0 断开）。同时暴露出并发完成时的 `SqliteException`：在 T06 集成验证中复现并定位根因为 `SqliteLexiconStore` 在 UI 线程查词与后台翻译线程之间无锁共用同一个 `SqliteConnection` 和预编译 `SqliteCommand`（触发 `SQLite Error 21`）；已加锁保护全部查询与释放，并在 `SqliteTranslationStore` 记录 `SqliteErrorCode`、`SqliteExtendedErrorCode` 与方法名，任何意外异常都会让任务结束、释放唤醒锁、停止服务并保留已存译文供继续翻译。
- **K70（Android 16 / HyperOS 3）**：未放开省电限制时，锁屏后被小米 `GreezeManager`（`fz_timeout=5000`，`dumpsys greezer` 与 `logcat` 记录 `FZ uid … reason : from system`）每约 5 秒冻结一次，网络请求持续断开并失败。
- **决定**：不改 K70 省电策略，不做省电引导，也不换后台方案；接受小米锁屏冻结造成的中断，已完成的译文保留在缓存里，解锁后由用户继续翻译。

## 3. 通知

- 两个静音渠道：`translation_progress`（进行中，编号 `4101`，小图标 `ic_spark`）和 `translation_result`（翻译结果，编号 `4102`，tag 为“媒体 ID|字幕轨 ID”，静音可划掉、点开自动消失）。
- 通知文案与发送规则放在共享 `Presentation`：`VideoNameText` 统一生成“片名 第 x 季 第 y 集”（电影只写片名）；`TranslationNotices` 生成进度与结果文案（停止原因短写：`API Key 无效`、`余额不足`、`没有访问权限`、`模型不存在`、`服务不支持当前的思考强度或参数`、`还没有填写 API Key`、`AI 接口配置有误`）；`TranslationResultNotifier` 在 `MainApplication.OnCreate` 中创建，前台正在观看该视频、用户主动停止时不发结果通知，重新开始/重试时撤掉旧通知。
- 前台服务在主线程订阅队列并用 `ReloadThrottle` 每秒最多刷新一次；“停止翻译”按钮通过 `PendingIntent.GetService` 携带当前任务的媒体 ID 与字幕轨 ID，只停当前这一个，排队任务自动接上。
- 首次点开始类按钮时经 `NotificationPermission.RequestOnce` 请求权限（记录于 `SharedPreferences("cinegloss_notifications")`），不等用户回答即开始翻译；同意后立即刷新一次通知。

## 4. 从通知和任务列表打开

通知、浏览页任务浮层和详情页状态按钮共用 `TranslationLink` / `AppServices.OpenTranslationAsync` 入口（UX-AND-53）：

- 通知点击打开无界面 `TranslationEntryActivity`（`Exported=false`、`Theme.NoDisplay`、`NoHistory=true`），按 `PlayerHost.Current` 分流到 `PlayerActivity` 或 `MainActivity`；每个任务用唯一转义的 `cinegloss://translation/<media>/<track>` Data URI 避免 `PendingIntent` 互相覆盖。
- 播放会话就是这个视频：直接打开“翻译”页，不重建播放器，不改变播放状态。
- 不是：先走关闭流程保存旧进度，再经 `OpenPlaybackAsync` 打开目标视频，`PlayerSession.OpenTranslationPanel` 为真、保持暂停；字幕读取完成后若目标字幕轨不是当前选中轨则切换并记住；移动数据询问（UX-AND-11）照常出现。
- **浏览页状态缓存**：`TranslationStatusCache` 按视频缓存翻译状态，队列事件只令对应视频失效，设置变更或回到前台时全部失效；`PageHost` 用 `ReloadThrottle` 每秒最多刷新一次可见浏览页的徽标与文字（不重载图片、不重置滚动与轮播）。

## 5. 导出

导出内容由共享 `BilingualExporter` 生成（UTF-8 带 BOM，写入时显式附加 `encoding.GetPreamble()`），选好格式即在内存生成内容，用 `ACTION_CREATE_DOCUMENT`（MIME 固定 `application/octet-stream` 防止系统为 `.ass` 追加扩展名）让用户选位置后于后台线程写入 URI；写入失败时尽量删除刚建的空文件，取消时不提示。不申请存储权限。

## 6. 测试

- 自动检查用假 AI 服务，不用真实 Key，也不产生费用。脚本 `scripts/android/Slow-Chat.cs` 按 OpenAI 流式格式返回合格的译文，每批耗时可调，支持运行时控制文件切换 `ok`、`http500`、`http401`、`http402` 并记下请求到达与断开时间。
- **自检 Key 暂存与清理**：设备已有真实 Key 时，`cg_ai=set` 先用 `ISecretStore` 备份为 `ai.key.selftest-backup` 并读回校验通过后再写测试 Key（日志 `key_backup=1`），同时将测试指纹追加到 `selftest-ai.json`；`cg_ai=restore` 恢复设置与原 Key（校验通过后才删备份）并清理记录指纹对应的修订、译文和请求记录目录（日志 `key_restored=0|1 revisions=<n>`）。
- **系统时限测试**：K70（Android 16）可通过 `device_config put activity_manager data_sync_fgs_timeout_duration 60000` 触发真实 `OnTimeout`，测完立即 `delete` 还原为 `null`；不可用时可改用自检 `cg_translate=timelimit` 直接走时限处理。
- 锁屏测试经 Wi-Fi 访问电脑上的假服务。`adb reverse` 走设备的本机地址，`NetworkGate` 会跳过回环地址的网络限制（因此测试“等待网络”“等待 Wi-Fi”需将接口指向非回环地址）。
- 充电时系统不进入深度休眠，分两步测：
  1. 用 `adb shell dumpsys battery unplug` 和 `adb shell dumpsys deviceidle force-idle` 模拟，测完用 `deviceidle unforce` 和 `battery reset` 还原。
  2. 拔掉数据线真实锁屏 10 分钟，之后对照假服务的记录和应用日志。
- 用真实服务完整翻译一集由用户完成，Key 由用户在设备上输入。
