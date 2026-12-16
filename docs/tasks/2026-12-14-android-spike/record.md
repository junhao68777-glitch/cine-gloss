用途：记录安卓试做 S1～S5 的真机证据、路线判定和人工检查结果。
更新：2026-12-16，用户确认路线 A；补充横屏遮挡、画面比例和解锁短闪的核查结果。

路线 A（.NET for Android + 安卓原生控件），用户于 2026-12-16 确认，播放内核先按 Media3 做。后续规则见 [architecture-android.md](../../architecture/architecture-android.md)。
小米平板 5 和红米 K70 均复用了三个 C# 共享项目。两台设备用 libmpv 和 Media3 播放 4K 实片，完成跳转、连续播放、切后台和转屏复测。
两台设备的 Media3 人工检查均确认音画同步、解锁后可以继续播放，触屏查词与译文去模糊也符合预期。

平板 5 的 Media3 锁屏日志覆盖 2 次，K70 覆盖 6 次且每次短闪后恢复。HDR 观感与 ASS 兼容性仍需另行评估。

## 测试设备与片源

| 设备 | 系统 | 片源 |
| --- | --- | --- |
| 小米平板 5，21051182C | Android 13，`V816.0.3.0.TKXCNXM` | 《权力的游戏》S06E03，MKV，4K HEVC，杜比视界与 HDR10，英语 E-AC3，经本机 Jellyfin 和 ADB USB 端口转发 |
| 红米 K70，23113RKC6C | Android 16，`OS3.0.308.0.WNKCNXM` | 同一部实片，经本机 Jellyfin 和 ADB USB 端口转发 |

## S1 复用代码

通过。试做项目直接引用 Core、Infrastructure 和 Presentation，三个共享项目无需修改。两台设备的词典均可查到 `winter` 的释义、音标和考试标记，`ran` 归到 `run`。通过 Jellyfin 和 `HttpRangeStream` 均读到英文 442 条、中文 561 条，英文 `SourceHash` 与电脑本地读取结果一致。首轮完整读取在平板 5 耗时 145.5 秒，在 K70 耗时 110.66 秒。证据见 `T03/pc-hash.log`、`T03/pad-new-port-checks.log`、`T03/phone-reuse.log`。

## S2 libmpv

4K 播放、跳转、连续播放、后台与转屏检查通过。实际出声、音画同步与手动锁屏次数待用户确认。

| 设备与输出 | 播放和跳转 | 连续 5 分钟 | 后台／转屏 | HDR 和 ASS |
| --- | --- | --- | --- | --- |
| 平板 5 `embed` | 4K，跳转后继续，英语 E-AC3 解码后报告双声道输出 | 进度前进约 303 秒，报告 23.976 fps。硬解直出的实际显示掉帧留给人工观察 | 各 20 次，持续推进并保留进程 | 视频层为 BT2020 SMPTE 2084，合成 ASS 样片无字幕 |
| 平板 5 `gpu-next` | 4K，跳转后继续，英语 E-AC3 解码后报告双声道输出 | 进度前进约 303 秒，报告 23.976 fps，播放器掉帧计数增量 0 | 各 20 次，持续推进并保留进程 | `mediacodec-copy`，报告输出伽马 `bt.1886`，单 ASS 字幕轨副本显示了置顶样式 |
| K70 `embed` | 4K，跳转后到 1209.709 秒，英语 E-AC3 解码后报告双声道输出 | 606.564 → 915.289 秒，报告 23.976 fps | 各 20 次，持续推进并保留进程 | 实片视频层为 `BT2020_ITU_PQ`，合成 ASS 样片无字幕 |
| K70 `gpu-next` | 4K，跳转后到 1209.375 秒，英语 E-AC3 解码后报告双声道输出 | 606.648 → 915.957 秒，报告 23.976 fps，播放器掉帧计数增量 0 | 各 20 次，持续推进并保留进程 | `mediacodec-copy`，实片视频层为 `0x08810000`，mpv 报告输出伽马 `bt.1886`。单 ASS 轨样片确认竖屏置顶和横屏黄色样式，横屏置顶字幕未出现在可见画面中 |

两台设备自动唤醒后均留在锁屏界面。平板手动解锁一次后进度继续推进。两台设备的多次锁屏检查按计划交用户操作。证据见 `T04/pad-local-samples.log`、`T04/pad-embed-surfaceflinger.log`、`T04/pad-mpv-direct-embed-cycles.log`、`T04/pad-mpv-direct-gpu-next-cycles.log`、`T04/pad-embed-manual-unlock.log`、`T04/phone-basic.log`、`T04/phone-embed-surfaceflinger.log`、`T04/phone-gpu-next-surfaceflinger.log`、`T04/phone-mpv-direct-embed-cycles.log`、`T04/phone-mpv-direct-gpu-next-cycles.log`、`T04/phone-mpv-direct-embed-resumed-lock-cycles.log`。

K70 首次打开本地样片遇到 `UnauthorizedAccessException`。给应用专属 `samples` 目录补上遍历权限后，两种输出均可播放本地多字幕轨样片和 HDR10 样片。多字幕轨样片的播放截图为 `phone-embed-ass-retry.png`、`phone-gpu-next-ass-retry.png`，证据见 `T04/phone-samples-retry.log`。

现有 `MpvPlaybackEngine` 通过 Android 宿主适配，两台设备均可播放 `embed`，并各恢复 5 次后台和转屏。无需改动共享项目。该引擎用创建时传入的 `wid`，Android 宿主保存位置并重建引擎。若正式版要在同一个实例上恢复，需增加 Android `Surface` 绑定、尺寸更新和回调返回前同步解绑的接口。证据见 `T04/pad-mpv-engine-embed-logcat.log`、`T04/phone-mpv-engine-embed-cycles.log`。

## S3 Media3

4K 播放、跳转、连续播放、后台与转屏检查通过。实际出声、音画同步与手动锁屏次数待用户确认。

小米平板 5 用 Media3 1.11.1 播放 4K，跳转到 1200 秒再推进到 1209.137 秒。选中的格式是 `video/dolby-vision`、`dvhe.08.06`，解码器是 `OMX.qcom.video.decoder.hevc`。视频层为 BT2020 SMPTE 2084 Limited range。系统 `OMX.dolby.eac3.decoder` 解码选中的 6 声道英语 E-AC3 音轨，可列出内封中英 SubRip 字幕。

K70 跳转到 1200 秒后推进到 1209.528 秒。选中 `video/dolby-vision`、`dvhe.08.06`，实际视频解码器是 `c2.dolby.decoder.hevc`，视频层为 `BT2020_ITU_PQ`（`0x108a0000`，10 位 P010）。英语 E-AC3 受支持并已选中，源音轨 6 声道，由系统 `c2.dolby.eac3.decoder.eac3` 解码。可列出内封中英 SubRip 字幕。见 `T05/phone-basic.log`、`T05/phone-basic-logcat.log`、`T05/phone-media3-surfaceflinger-full.log`。

截至 2026-12-14，试做所用的绑定包 1.11.1 与 AndroidX 稳定版版本一致，1.12.0-rc01 是候选版。[NuGet 绑定包](https://www.nuget.org/packages/Xamarin.AndroidX.Media3.ExoPlayer/1.11.1) · [AndroidX Media3 发布记录](https://developer.android.com/jetpack/androidx/releases/media3?hl=en)

平板重新打开视频时曾触发已释放的日志监听器回调。移除监听器后，两台设备各连续播放至少 5 分钟，`DroppedBufferCount` 增量均为 0。两台均完成 20 次后台恢复。平板完成 20 次转屏。K70 第一次转屏测试在第 15 次附近被来电界面打断，之后出现视频宽高为 0 和一次进度回退。单独重跑 20 次时，应用持续在前台，每次都恢复 3840 × 2160 和播放进度，进程保持存活。证据见 `T05/pad-reopen-crash.log`、`T05/pad-media3-embed-resumed-cycles.log`、`T05/phone-media3-embed-cycles.log`、`T05/phone-media3-embed-rotation-retry-cycles.log`。

## S4 原生字幕叠层

通过。两台设备的点词、卡片位置、去模糊和 0.5 个百分点的掉帧率增量判据均通过。

两台设备均在 600 秒附近测试第 1、第 3 和最后一个词。平板 5 在横屏和请求竖屏后的窄窗口各命中 3 次，K70 在横屏和竖屏各命中 3 次。`My`、`Well` 和 `father` 均查到释义，卡片在窗口内。两台设备均已复现译文模糊和点按去模糊。平板第一次边播边提取时，Android 运行时以 `SIGABRT` 退出。成功重跑在播放前预读并校验字幕，应用进程内复用读取结果。手指点按和位置观感见下文的用户检查。

第 933 秒双语画面中，平板 5 模糊前后视频取样区亮度均为 63.67，译文区由 35.06 变为 30.60。K70 视频取样区亮度均为 26.55，译文区由 39.83 变为 43.80。两个视频取样区均高于阈值 8。

两台设备均用 `embed` 从约 602 秒起各播约 2 分钟。采集 SurfaceFlinger 视频层的非零呈现时间戳，按媒体时间去重并检查相邻帧间隔。

| 设备 | 关闭字幕层 | 开启字幕层 | 缺帧率增量 |
| --- | ---: | ---: | ---: |
| 小米平板 5 | 2,975 帧（124.041 秒） | 2,967 帧（123.707 秒） | 0 个百分点 |
| 红米 K70 | 2,915 帧（121.538 秒） | 2,924 帧（121.913 秒） | 0 个百分点 |

四组采样均无缺帧间隔，最大相邻帧间隔均为 42.00 ms，与 23.976 fps 的帧间隔一致。证据见 `T06/pad-overlay-presentation.log`、`T06/pad-overlay-off-presentation.log`、`T06/pad-overlay-on-presentation.log`、`T06/phone-overlay-playback.log`、`T06/phone-overlay-off-presentation.log`、`T06/phone-overlay-on-presentation.log`。

证据见 `T06/pad-overlay.log`、`T06/pad-result.log`、`T06/pad-overlay-playback.log`、`T06/pad-concurrent-read-crash.log`、`T06/pad-bright-cue.log`、`T06/phone-result.log`、`T06/phone-bright-cue.log`，截图为 `pad-1-word-3.png`、`pad-2-word-last.png`、`phone-1-word-3.png`、`phone-2-word-last.png`、`phone-bright-blurred.png`、`phone-bright-revealed.png`。

## S5 APK、冷启动和内存

APK 为 78,727,023 字节（75.08 MiB），ZIP 条目解压后合计 109,295,529 字节。

| 条目 | APK 内字节 | 解压字节 |
| --- | ---: | ---: |
| libmpv 和依赖 | 14,522,379 | 31,853,136 |
| .NET 运行时和程序集 | 8,617,471 | 17,222,264 |
| 词典 `dict.db` | 52,629,504 | 52,629,504 |
| `classes*.dex`（含 Media3） | 2,817,610 | 7,373,436 |
| 其余文件 | 105,976 | 217,189 |
| ZIP 结构、签名和填充 | 34,083 | — |

S5 两台均已测。用 `embed` 播放 4K 约 60 秒后读取进程的 `TOTAL PSS`。

| 设备 | 冷启动样本（ms） | 中位数（ms） | 4K 播放 PSS |
| --- | --- | ---: | ---: |
| 小米平板 5 | 512、409、391、421、465 | 421 | 379,849 KiB（约 371 MiB） |
| 红米 K70 | 479、394、300、278、285 | 300 | 349,937 KiB（约 342 MiB） |

证据见 `T07/apk.txt`、`T07/pad-cold-start.log`、`T07/pad-memory.log`、`T07/phone-cold-start.log`、`T07/phone-memory.log`。

## 路线判定

按设计第 5 节，S1 和 S4 均通过，S2 与 S3 都已完成双机自动播放与恢复检查。建议路线 A。用户确认两台设备用 Media3 播放时音画同步，解锁后能继续播放。Media3 在平板 5 的日志仅覆盖 2 组锁屏恢复，K70 日志覆盖 6 组，K70 每次恢复可见短闪。保留人工锁屏 5 次的证据缺口，暂不判定 S3 完整通过。见[设计判定规则](design.md#5-判定规则)。

建议正式立项时优先评估 Media3 的播放与恢复，保留 libmpv 的 ASS 和输出对照。`gpu-next` 在两机上的输出伽马为 `bt.1886`，平板 5 已用单 ASS 字幕轨副本确认置顶样式。K70 通过同一样片确认竖屏置顶和横屏黄色，横屏未显示置顶字幕，Android 与 Windows 的字形和字距有差异。`embed` 在 K70 上得到 PQ 视频层。Media3 在两机上选中同一杜比视界格式，调用的系统解码器不同。正式选型时还需对照两台设备的 HDR 观感和 ASS 样式。

### 核查补充（2026-12-16）

按截图、试做代码和已有日志核对，没有重新上机：

- **K70 横屏顶部“裁切”是标题栏遮挡。** `k70-ass-only-top.png` 和 `comparison-1805.png` 中，系统状态栏和应用标题栏“CineGloss Android Spike”盖在视频上方。试做应用没有使用全屏、无标题栏主题，Android 16 上内容又延伸到系统栏下面，所以画面顶部、计时器和置顶 ASS 字幕被盖住。平板 5 为 Android 13，内容从标题栏下方开始，没有这个现象。
- **K70 横屏时 `embed` 和 Media3 的画面被横向拉伸。** `SurfaceView` 铺满屏幕，代码没有按视频比例计算大小；同一帧的 `gpu-next` 两侧有黑边，比例正确。
- **K70 解锁短闪很可能来自页面重建。** `k70-media3-lock-recheck.log` 的末 3 次解锁都有 `event=started` 和 `play.restore`，说明 Activity 重建、Media3 重新打开视频。计划要求不拦截方向变化，以便测试画面重建。前 3 次没有对应日志，改为不重建后是否消失尚未复测。
- **平板 5 的 `SIGABRT` 仍未查明原因。** `T06/pad-concurrent-read-crash.log` 显示主线程被 .NET 运行时中止，信息为 `Cannot transition thread … from RUNNING with DONE_BLOCKING`，当时 libmpv `embed` 正在播放，同时经 HTTP 读取字幕。

## 用户检查

小米平板 5 的首轮人工检查使用 libmpv `embed`，从 S06E03 的 15:30 开始。用户确认播放流畅、出声和音画同步正常，主观感觉画面略暗。保持屏幕亮度设置，从同一位置切到 `gpu-next` 后，用户表示暗场景看不清，亮度改善不明显。用 Media3 在同一台平板从 15:30 重播后，用户仍然难以看清暗场细节。暗场成因及 HDR 还原准确性仍待确认。

在平板 5 对 `embed`、`gpu-next`、Media3 分别截取 15:33、15:48、16:05 三个位置，截图中 `embed` 的人脸和衣服阴影较暗，另两种输出的暗部轮廓更易辨认。截图体现各输出的画面差异，屏幕实际亮度和用户观感仍需实机对照。证据见 `pad-dark-comparison.png`。

K70 以横屏复拍了 S06E03 的 15:33（933 秒）、15:48（948 秒）、16:05（965 秒）、18:05（1085 秒）、21:05（1265 秒），每个位置用 `embed`、`gpu-next`、Media3 暂停截图，共 15 张。18:05 和 21:05 的对照图中，两台设备的 `gpu-next` 均比 `embed` 更容易分辨暗部人脸和背景。K70 的 Media3 截图看起来也比平板上的 Media3 暗。K70 的三种输出在当前横屏布局中均有画面顶部裁切。用户在 K70 上用 Media3 查看 18:05 的暂停画面，反馈人脸比平板 5 上好辨认一点。证据见 `comparison-1533-1548-1605.png`、`comparison-1805.png`、`comparison-2105.png` 与 `k70-frame-stats.log`。

多字幕轨样片在平板 5 的 `gpu-next` 截图中，2.625 秒有字幕，22.5 秒直接跳转后和从头播放到 22.375 秒时均没有预期的置顶字幕。样片含强制 SRT 和 ASS。用只保留 ASS 字幕轨的副本重测，在 22.833 秒确认置顶位置与 Windows 参考截图一致，字形和字距有可见差异。复测后已恢复原样片并核对 SHA-256。证据见 `pad-ass-initial.png`、`pad-ass-first-cue.png`、`pad-ass-top-from-start.png`、`pad-ass-only-top.png`，Windows 参考为 `t04-ass-top.png`。

K70 用同一合成样片重新封装的单 ASS 轨副本复测 `gpu-next`。22.75 秒横屏截图的左上角计时器和置顶字幕均未出现在可见画面中，切竖屏后同一帧可见计时器和置顶字幕。32.75 秒横屏可见黄色字幕。两种样式的置顶与颜色分别和 Windows 参考一致，Android 的描边更显眼，词间距更紧。复测后已恢复设备原样片，前后 SHA-256 一致。证据见 `k70-ass-only-top.png`、`k70-ass-only-top-portrait.png`、`k70-ass-only-yellow.png`、`k70-ass-only-stats.log`，Windows 参考为 `t04-ass-top.png`、`t04-ass-yellow.png`。

平板 5 在 15:33 暂停做双语字幕手指操作。用户确认英文单词容易点中、释义卡不挡字幕，点击后译文清楚，并要求将中文译文移到英文下方。按既有设计调整后，Release 构建和覆盖安装成功。用程序点按 `father` 命中、显示释义卡并点击译文去模糊。真机截图确认英文在上、中文在下，释义卡位于字幕上方。证据见 `pad-layout-blurred.png`、`pad-layout-card.png`、`pad-layout-revealed.png`。

K70 转回横屏后预读英文 442 条、中文 561 条，英文哈希与电脑端一致。用 Media3 暂停在同一集的 15:33，截图确认英文在上、模糊译文在下。用户用手指确认英文单词容易点中，释义卡不遮挡字幕，点按去模糊后译文清楚。设备日志记录 `father` 命中、释义卡已显示和去模糊。证据见 `k70-touch-manual.log`、`k70-subtitle-preread.log`、`k70-touch-prepared.log`、`k70-touch-prepared.png`。

平板 5 用 libmpv `gpu-next` 连续播放时，用户反馈息屏后仍在播放，亮屏时画面会闪一下。系统日志在 19:40 至 19:41 记录了 8 组息屏和恢复到应用，均为同一进程，期间没有重新打开视频或崩溃记录。末次解锁后进度继续推进。证据见 `pad-gpu-next-manual-lock.log`。

平板 5 切到 Media3 播放同一实片，用户确认此前已在实片中留意过，音画同步和锁屏恢复均正常。息屏期间仍有声音，亮屏时未见闪屏。系统日志记录了 2 次息屏后回到应用，进程相同，无崩溃记录，末次解锁后播放进度继续推进。证据见 `pad-media3-manual-lock.log`。

K70 用 Media3 播放时，用户反馈息屏期间仍有声音、解锁后画面会闪。恢复 USB 转发后的系统日志记录了多次息屏并返回同一应用进程，无崩溃记录。末次恢复后，播放进度从 1344.980 秒继续到 1346.250 秒。用户随后用 Media3 从 S06E03 的 15:30 重播，确认对白清楚、口型与声音同步。锁屏日志见 `k70-media3-manual-lock.log`。

K70 从 18:05 重新播放后复测锁屏。用户反馈每次解锁画面都短暂闪一下，随后恢复播放，未报告持续黑屏。日志记录 6 组息屏、亮屏和返回播放器，均为同一进程。日志还记录了末 3 次解锁时播放页重新创建，Media3 从保存的位置重开。末次恢复后播放进度从 1525.846 秒继续到 1527.151 秒。闪屏原因待确认。证据见 `k70-media3-lock-recheck.log`。

- 两台设备的实际音画与触控已由用户确认。HDR 输出观感仍缺少与其他播放器的对照。
- 已对照 Windows 版核对样片中的置顶和黄色字幕，Android 的字形与字距有差异，K70 横屏置顶字幕被画面上缘裁切。
- K70 已有 6 组恢复记录，平板 5 的 Media3 日志留有 2 组。K70 恢复短闪与此前一次黑屏的原因尚未确认。

实片检查需启用本机 Jellyfin、ADB 端口转发，并按计划恢复设备临时配置。试做 APK 和两台设备上的应用及合成样片保留供复查。
