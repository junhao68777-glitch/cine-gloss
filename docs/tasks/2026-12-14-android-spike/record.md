用途：记录安卓试做 S1～S5 的真机证据、路线判定和用户检查项。
更新：2026-12-14，两台 Android 真机试做结果。

初步建议路线 A（.NET for Android + 安卓原生控件），待用户检查后确认。
小米平板 5 和红米 K70 均复用了三个 C# 共享项目。两台设备用 libmpv 和 Media3 播放 4K 实片，完成跳转、连续播放、切后台和转屏复测。
两台设备的字幕叠层均通过程序点词、释义卡、去模糊和帧率影响检查。实际音画、锁屏恢复和触屏手感待核对。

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
| 平板 5 `gpu-next` | 4K，跳转后继续，英语 E-AC3 解码后报告双声道输出 | 进度前进约 303 秒，报告 23.976 fps，播放器掉帧计数增量 0 | 各 20 次，持续推进并保留进程 | `mediacodec-copy`，报告输出伽马 `bt.1886`，合成 ASS 样片可见字幕 |
| K70 `embed` | 4K，跳转后到 1209.709 秒，英语 E-AC3 解码后报告双声道输出 | 606.564 → 915.289 秒，报告 23.976 fps | 各 20 次，持续推进并保留进程 | 实片视频层为 `BT2020_ITU_PQ`，合成 ASS 样片无字幕 |
| K70 `gpu-next` | 4K，跳转后到 1209.375 秒，英语 E-AC3 解码后报告双声道输出 | 606.648 → 915.957 秒，报告 23.976 fps，播放器掉帧计数增量 0 | 各 20 次，持续推进并保留进程 | `mediacodec-copy`，实片视频层为 `0x08810000`，mpv 报告输出伽马 `bt.1886`，合成 ASS 样片可见字幕 |

两台设备自动唤醒后均留在锁屏界面。平板手动解锁一次后进度继续推进。两台设备的多次锁屏检查按计划交用户操作。证据见 `T04/pad-local-samples.log`、`T04/pad-embed-surfaceflinger.log`、`T04/pad-mpv-direct-embed-cycles.log`、`T04/pad-mpv-direct-gpu-next-cycles.log`、`T04/pad-embed-manual-unlock.log`、`T04/phone-basic.log`、`T04/phone-embed-surfaceflinger.log`、`T04/phone-gpu-next-surfaceflinger.log`、`T04/phone-mpv-direct-embed-cycles.log`、`T04/phone-mpv-direct-gpu-next-cycles.log`、`T04/phone-mpv-direct-embed-resumed-lock-cycles.log`。

K70 首次打开本地样片遇到 `UnauthorizedAccessException`。给应用专属 `samples` 目录补上遍历权限后，两种输出均可播放本地 ASS 和 HDR10 样片。ASS 字幕显示结果同平板。截图为 `phone-embed-ass-retry.png`、`phone-gpu-next-ass-retry.png`，证据见 `T04/phone-samples-retry.log`。

现有 `MpvPlaybackEngine` 通过 Android 宿主适配，两台设备均可播放 `embed`，并各恢复 5 次后台和转屏。无需改动共享项目。该引擎用创建时传入的 `wid`，Android 宿主保存位置并重建引擎。若正式版要在同一个实例上恢复，需增加 Android `Surface` 绑定、尺寸更新和回调返回前同步解绑的接口。证据见 `T04/pad-mpv-engine-embed-logcat.log`、`T04/phone-mpv-engine-embed-cycles.log`。

## S3 Media3

4K 播放、跳转、连续播放、后台与转屏检查通过。实际出声、音画同步与手动锁屏次数待用户确认。

小米平板 5 用 Media3 1.11.1 播放 4K，跳转到 1200 秒再推进到 1209.137 秒。选中的格式是 `video/dolby-vision`、`dvhe.08.06`，解码器是 `OMX.qcom.video.decoder.hevc`。视频层为 BT2020 SMPTE 2084 Limited range。系统 `OMX.dolby.eac3.decoder` 解码选中的 6 声道英语 E-AC3 音轨，可列出内封中英 SubRip 字幕。

K70 跳转到 1200 秒后推进到 1209.528 秒。选中 `video/dolby-vision`、`dvhe.08.06`，实际视频解码器是 `c2.dolby.decoder.hevc`，视频层为 `BT2020_ITU_PQ`（`0x108a0000`，10 位 P010）。英语 E-AC3 受支持并已选中，源音轨 6 声道，由系统 `c2.dolby.eac3.decoder.eac3` 解码。可列出内封中英 SubRip 字幕。见 `T05/phone-basic.log`、`T05/phone-basic-logcat.log`、`T05/phone-media3-surfaceflinger-full.log`。

截至 2026-12-14，试做所用的绑定包 1.11.1 与 AndroidX 稳定版版本一致，1.12.0-rc01 是候选版。[NuGet 绑定包](https://www.nuget.org/packages/Xamarin.AndroidX.Media3.ExoPlayer/1.11.1) · [AndroidX Media3 发布记录](https://developer.android.com/jetpack/androidx/releases/media3?hl=en)

平板重新打开视频时曾触发已释放的日志监听器回调。移除监听器后，两台设备各连续播放至少 5 分钟，`DroppedBufferCount` 增量均为 0。两台均完成 20 次后台恢复。平板完成 20 次转屏。K70 第一次转屏测试在第 15 次附近被来电界面打断，之后出现视频宽高为 0 和一次进度回退。单独重跑 20 次时，应用持续在前台，每次都恢复 3840 × 2160 和播放进度，进程保持存活。证据见 `T05/pad-reopen-crash.log`、`T05/pad-media3-embed-resumed-cycles.log`、`T05/phone-media3-embed-cycles.log`、`T05/phone-media3-embed-rotation-retry-cycles.log`。

## S4 原生字幕叠层

通过。两台设备的点词、卡片位置、去模糊和 0.5 个百分点的掉帧率增量判据均通过。

两台设备均在 600 秒附近测试第 1、第 3 和最后一个词。平板 5 在横屏和请求竖屏后的窄窗口各命中 3 次，K70 在横屏和竖屏各命中 3 次。`My`、`Well` 和 `father` 均查到释义，卡片在窗口内。两台设备均已复现译文模糊和点按去模糊。平板第一次边播边提取时，Android 运行时以 `SIGABRT` 退出。成功重跑在播放前预读并校验字幕，应用进程内复用读取结果。手指点按和位置观感留待用户检查。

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

按设计第 5 节，S1 和 S4 均通过，S2 与 S3 都已完成双机自动播放与恢复检查。建议路线 A。最终确认需完成 S2 或 S3 至少一种内核的双机人工音画和锁屏检查。见[设计判定规则](design.md#5-判定规则)。

内核仍待确认。`gpu-next` 在两机上都能显示 ASS，输出伽马为 `bt.1886`。`embed` 在 K70 上得到 PQ 视频层，样片没有显示 ASS。Media3 在两机上选中同一杜比视界格式，调用的系统解码器不同。正式选型时还需对照两台设备的 HDR 观感和 ASS 样式。

## 用户检查

- 在平板 5 和 K70 观察 4K 片源的亮度、颜色、播放是否流畅，以及音画同步和能否听到声音。
- 对照 Windows 版检查 `sample-ass` 样式。
- 手指点词和点译文，检查命中手感、释义卡位置、去模糊反馈。
- 手动锁屏再解锁 5 次，确认画面和进度恢复，应用仍在运行。

实片检查需启用本机 Jellyfin、ADB 端口转发，并按计划恢复设备临时配置。试做 APK 和两台设备上的应用及合成样片保留供复查。
