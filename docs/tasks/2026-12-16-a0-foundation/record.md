# A0 骨架与技术定案记录

用途：记录安卓 A0 的实施依据、真机数据和选型。
更新：2026-12-19。

- 安卓宿主接好首页、共享项目、设置、日志、数据库和主线程调度，CI 增加独立的 arm64 APK 构建任务。
- 原闪退在本次条件下未复现。正式应用采用 `MONO_THREADS_SUSPEND=coop`。
- 采用 Media3 1.11.1 与 LGPL FFmpeg 音频扩展。两台设备的五种样片均通过解码日志判据。
- 两台设备的 HDR 视频层为 PQ。用户检查确认两台的五种音轨均能听到，正式应用首页正常。两台 HDR 观感均无法判定。ASS 原样模式两种方式均未通过，A2 前决定是否接受 Media3 的渲染差异。

## 字幕并发读取与挂起

USB 共读 8 次，校园网 Wi-Fi 共读 4 次，英文轨哈希全部匹配。未触发共享读取器优化阈值。Media3 播放中两台各读 20 次，mpv 对照各读 5 次，哈希均匹配且进程未换。

使用 Media3 播放、SocketsHttpHandler、4 路并发读取和强制 GC。default 手机 20 分钟内完成 36 次读取，失败 0 次。coop 两台各完成 20 分钟，手机 38 次、平板 36 次，均失败 0 次。平板 default 于 2026-12-17 21:37:00.527（UTC+08:00）在压测开始约 0.76 秒后以 SIGSEGV 退出，无调用栈。两种包的五分钟播放均为 0 掉帧。冷启动中位数手机 279 → 289 ms，平板 335 → 349 ms。

## 音轨

| 样片 | 红米 K70 | 小米平板 5 |
| --- | --- | --- |
| AC3 | `c2.dolby.eac3.decoder.ac3` | `OMX.dolby.ac3.decoder` |
| E-AC3 | `c2.dolby.eac3.decoder.eac3` | `OMX.dolby.eac3.decoder` |
| DTS | `ffmpegLavc60.3.100-dca` | `ffmpegLavc60.3.100-dca` |
| DTS-HD MA | `ffmpegLavc60.3.100-dca` | `ffmpegLavc60.3.100-dca` |
| TrueHD | `ffmpegLavc60.3.100-truehd` | `ffmpegLavc60.3.100-truehd` |

两台设备都选中并初始化五种音轨，报告 6 声道，播放位置前进至少 15 秒。无扩展时系统只支持 AC3 和 E-AC3。DTS-HD MA 样片接入扩展后手机掉 75 帧、平板掉 80 帧，基线分别为 4、8 帧。S06E03 平板有无扩展均用系统 E-AC3 且为 0 掉帧。手机首轮证实仍用系统 E-AC3，随后在 99.765 秒处失去就绪，补测报 `ERROR_CODE_IO_NETWORK_CONNECTION_FAILED`。

扩展构建用 Media3 `8c6678b657ede1e7883fc164ef73ed483c7796c3`、FFmpeg `573f2b81ebd97da81def2ba762e81b0328547004`、NDK 26.1.10909125。FFmpeg 配置报告 LGPL 2.1 或更高，编进 `dca`、`truehd`。AAR SHA-256 为 `472849589253bb8a79f265a88c572536e6239f016f813ad79306d6b6398df758`。试验 APK 从 78,759,791 字节增至 79,300,538 字节。两台设备为 4 KB 内存页，JNI 的 16 KB 对齐留待 A1。见 [FFmpeg 构建工件](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/50098778544)。

## ASS 和 HDR

Media3 自带解析的字幕外框中心在九个取样点的偏差最大约为画面高度的 1.9%，置顶和固定位置生效。字幕使用系统字形与黑色底，黄色、斜体、旋转、Georgia 衬线字形和淡入未还原。libass Android 0.6.0-rc01 的 OpenGL 模式在平板九张截图中未显示字幕，手机在打开时以 SIGABRT 退出，ART 报全局 JNI 引用被按局部引用释放。两种方案均未满足原样模式判据。没有继续做 Canvas、libass 实片和许可证核验。字幕试做包较音频扩展包增加 3,256,110 字节。

明亮片段为 3840×2160 HEVC、`hvc1`、`smpte2084`，长度 60.155 秒。两机的 SurfaceFlinger 视频层均为 `BT2020_ITU_PQ`，约 25 秒采样均为 0 掉帧。用户认为手机的系统播放器可能略亮，平板对照后仍难以判断。手机两组截图的画幅和取帧时刻不同。平板两组相近画面在截图中的亮度接近，屏幕实际亮度未测量。见[用户检查](acceptance.md#用户检查)。
