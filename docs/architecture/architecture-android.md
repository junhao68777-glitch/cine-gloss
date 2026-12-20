# 架构：安卓

用途：安卓版（S3）的技术路线、复用边界、播放内核、播放页生命周期、字幕叠层、打包和测试方法；各模块共用的规则见 [architecture.md](architecture.md) 和各专题文档，这里只写安卓不同的部分。不写需求理由（见 [requirements-android.md](../requirements/requirements-android.md)）和界面交互（见 [product-design-android.md](../product-design/product-design-android.md)），不记录进度（见 [status.md](../status.md)）。
更新：2026-12-20，v1.3（ASS 原样模式改为先修好 libass 接入再测；v1.2 登记 A0 应用骨架、播放内核、音轨、ASS 和 HDR 试验结果）。

安卓宿主已实现应用骨架。播放、触屏输入、字幕和 Android Keystore 的规则将在后续里程碑实现。技术依据见[首次试做记录](../tasks/2026-12-14-android-spike/record.md)和 [A0 验证记录](../tasks/2026-12-16-a0-foundation/record.md)。

## 1. 路线

**C# / .NET for Android + 安卓原生控件**，复用 Core、Infrastructure、Presentation。用户于 2026-12-16 确认。

| 路线 | 结论 | 理由 |
| --- | --- | --- |
| .NET for Android + 原生控件 | 采用 | 三个共享项目在两台设备上一行未改就能运行，英文字幕的 `source_hash` 与 Windows 一致；字幕叠层不增加掉帧；翻译、查词、字幕规则只维护一份 |
| Kotlin + Compose 重写 | 不采用 | 核心代码和测试要重写，以后每次改规则两端各改一遍、各验收一遍 |
| Avalonia / MAUI 共用界面 | 不采用 | 原生视频视图会盖住上层控件，而字幕叠在画面上是核心 |
| Kotlin 界面 + C# 核心编成库 | 不采用 | 不是成熟做法 |

## 2. 技术栈

| 项 | 选型 |
| --- | --- |
| 运行时 | .NET 10，`net10.0-android`，只打 `arm64-v8a` |
| 系统 | 最低 Android 13（API 33） |
| 界面 | 安卓原生控件（Activity + View），不用 Compose、MAUI |
| 视频画面 | `SurfaceView` |
| 播放内核 | Media3 ExoPlayer 加自编译的 LGPL FFmpeg 音频扩展，见第 4 节 |
| 数据库、网络、词典 | 与 Windows 相同，直接用 Infrastructure |
| 密钥 | `ISecretStore` 的安卓实现，用 Android Keystore |
| 分发 | GitHub Release 发 APK，自行安装，不上商店 |
| 构建工具 | `android` 工作负载、Android SDK、Microsoft OpenJDK 21 |

先做手机和平板，以后做电视（遥控器焦点、功放直通到时再定）。

## 3. 项目结构

```text
source/
  CineGloss.App.Android/       net10.0-android；应用入口、依赖注入组装、首页、主线程调度和计时、自检
```

```text
App.Android → Presentation   → Core
App.Android → Infrastructure → Core
```

- 与 App.Windows 平级，两个宿主互不引用。
- 安卓专用代码只放在 App.Android；共享项目不引用任何安卓 API，也不为安卓加条件编译。确实要扩展共享接口时，加平台无关的成员，并跑 Windows 的相关测试。
- `MainApplication` 创建 `AppServices`，组装设置、日志、SQLite、主线程调度和计时器。`Home/MainActivity.cs` 显示应用名和版本。目标规则，尚未实现的部分是播放页面、`IPlaybackEngine` 的 Media3 适配、触屏输入和 `ISecretStore` 的 Keystore 实现。
- 数据放应用私有目录，内部结构沿用 [architecture.md](architecture.md) 第 4 节；每台设备各翻各的，不同步翻译缓存。

## 4. 播放内核

### 4.1 试做结果

| 项 | Media3 | libmpv `embed` | libmpv `gpu-next` |
| --- | --- | --- | --- |
| 4K HEVC 连续播放 5 分钟 | 两台掉帧计数 0 | 两台进度正常，拿不到掉帧计数 | 两台掉帧计数 0 |
| HDR | 选中杜比视界轨；两台视频层均为 PQ | 两台视频层均为 PQ | 两台报告输出伽马 `bt.1886`，即转成 SDR |
| E-AC3 5.1 | 用系统的杜比解码器 | FFmpeg 解码为双声道 | 同左 |
| ASS 样式 | 未测 | 不显示 | libass 显示，字形和字距与 Windows 有差异 |
| 随包大小 | 已含在约 2.8 MB 的 dex 里 | 约 14.5 MB 动态库 | 同左 |

libmpv 在安卓上的两种输出不能同时做到 HDR 和 ASS 样式。Media3 兼顾 HDR、系统硬解和包体积，所以优先。

### 4.2 音频解码

采用 Media3 1.11.1 和自编译的 FFmpeg 音频扩展。使用 `EXTENSION_RENDERER_MODE_ON`，让系统解码器优先。A1 接入正式播放项目。

| 音轨 | 红米 K70 | 小米平板 5 |
| --- | --- | --- |
| AC3 | 系统 `c2.dolby.eac3.decoder.ac3` | 系统 `OMX.dolby.ac3.decoder` |
| E-AC3 | 系统 `c2.dolby.eac3.decoder.eac3` | 系统 `OMX.dolby.eac3.decoder` |
| DTS | FFmpeg `dca` | FFmpeg `dca` |
| DTS-HD MA | FFmpeg `dca` | FFmpeg `dca` |
| TrueHD | FFmpeg `truehd` | FFmpeg `truehd` |

五种音轨均被选中并报告 6 声道。DTS-HD MA 样片的音频通过日志判据，视频在两台设备分别掉 75、80 帧。扩展通过 [build-media3-ffmpeg.sh](../../scripts/android/build-media3-ffmpeg.sh) 构建，固定 Media3、FFmpeg 提交和 NDK 26.1.10909125。AAR 的 FFmpeg 配置是 LGPL 2.1 或更高版本，随工件附源码提交号和许可文本。16 KB 页对齐未通过工具链检查，两台试验机使用 4 KB 页。

### 4.3 适配规则

- 用 `IPlaybackEngine` 包住 ExoPlayer，ViewModel 不接触 Media3 类型。
- ExoPlayer 只能在创建它的线程上访问，统一用主线程；其他线程的调用经 `IUiDispatcher` 转过去。
- 服务器影片用 `DefaultHttpDataSource`，认证信息取 `IVideoSource.HttpHeaders` 放进请求头，不放进 URL。
- 释放播放器前先移除监听器。试做中没有移除，重新打开视频时回调到已释放的对象而闪退。
- 片源默认音轨可能是国语配音，必须按 PLY 的选轨规则显式选轨，不依赖 Media3 的默认选择。

## 5. 播放页

目标规则，尚未实现。

- **全屏**：播放页使用无标题栏主题，隐藏系统栏。Android 15 起内容默认延伸到系统栏下面，试做应用保留了标题栏，K70 横屏时画面顶部和置顶字幕被它盖住。
- **画面比例**：`SurfaceView` 的大小由视频宽高比和容器算出，居中留黑边。直接铺满时，Media3 和 libmpv `embed` 会把画面拉伸到屏幕比例。
- **播放器不跟着页面销毁**：播放器由比 Activity 活得久的对象持有；播放页自行处理方向和屏幕尺寸变化，不让系统重建页面。试做中日志显示 K70 解锁时页面重建、视频重新打开，解锁后的短闪很可能由此而来，按本条实现后复测。
- **画面交接**：`Surface` 销毁的回调返回前，播放器必须已经放开它；重新创建后再接上，位置不变。若用 libmpv，顺序是 `vo=null`、`force-window=no`、`wid=0`，最后删除 JNI 全局引用。
- 锁屏、切到后台、来电和耳机断开时暂停（AND-04）；试做没有处理，锁屏后会继续出声。

## 6. 字幕与查词

目标规则，尚未实现。

- 学习模式的字幕由叠在 `SurfaceView` 上方的原生 `TextView` 绘制，数据来自共享的字幕读取器，不用播放内核的字幕输出。英文在上，译文在下。
- 点词：用 `Layout` 的行和字符位置换算出点中的字符，再对应到 `CueText.Segment` 的单词段；释义卡内容来自 `ILexicon`。
- 模糊译文用 `RenderEffect`，点按后显示，换句后恢复。
- 手势和点词的判定规则见 [product-design-android.md](../product-design/product-design-android.md) 第 4、5 节。手势识别放在 App.Android，识别结果转成共享的播放和查词命令。
- ASS 原样模式：Media3 自带渲染保留置顶和固定位置，样片颜色、斜体、旋转、Georgia 字形和淡入有差异。libass-android 未能接入，结果不能说明 libass 本身不行：手机上的退出来自试做的桥接代码把全局 JNI 引用当作局部引用释放；平板上 OpenGL 方式不显示字幕，原因未查明；`OVERLAY_CANVAS` 方式没有测。A2 先修好桥接，用两种方式重测样片；仍不满足时，再由用户在接受 Media3 的渲染差异和取消安卓原样模式之间选。
- HDR 输出：明亮 4K HEVC 片段在两台设备上都输出 `BT2020_ITU_PQ`，约 25 秒采样各掉 0 帧。明暗和颜色还需与系统播放器目测对照。

### 6.1 并发读取和运行时

- 原闪退在本次条件下未复现。平板的 default 试验包另有一次无调用栈的 SIGSEGV。正式宿主使用 `MONO_THREADS_SUSPEND=coop`。等 [dotnet/runtime#121818](https://github.com/dotnet/runtime/issues/121818) 修复且宿主升级至含修复的版本后，再复测并评估移除。
- Media3 播放时两台设备各读取 20 次，mpv 对照各 5 次，字幕哈希全部匹配。USB 和校园网 Wi-Fi 的读取结果通过校验，共享读取器沿用原实现，A2 评估媒体服务器字幕接口。

## 7. 打包

- `dict.db` 约 52.6 MB，占试做 APK（75 MB）的大部分。SQLite 不能直接打开 APK 里的文件，首次启动时复制到应用私有目录，版本变化时替换，所以安装后占两份空间。能否压缩后随包，开发时再定。
- 签名密钥由用户保管，不入库；更新时签名必须一致，否则无法覆盖安装。
- 家用服务器多为 HTTP 地址，需要允许明文 HTTP。
- 应用内更新、CI 构建和随包许可文件在发布里程碑里定，写进 [architecture-release.md](architecture-release.md)。

## 8. 测试

- 共享项目的规则继续由现有测试覆盖，不为安卓重复写。
- 安卓宿主在红米 K70 和小米平板 5 上按清单验证，两台的系统版本、屏幕类型和宽高比不同，播放页改动两台都要测。
- 设备经 USB 用 `adb reverse` 访问电脑上的 Jellyfin，不需要局域网，也不改防火墙。
- 小米系统默认不允许 `adb` 注入点按，自动检查由应用内的调试入口触发；调试入口不进正式版。
- 构建时设 `-p:CineGlossSelfTest=true`，安装并打开首页。用 `adb logcat -s CGSELFTEST:I` 查主线程调度、计时器、设置、SQLite、日志和运行时挂起模式，全部通过时输出 `done failed=0`。
- HDR 观感用明亮的 HDR 片源与系统播放器对比；试做用的片段太暗，不适合判断。

## 9. 待定

| 项 | 什么时候定 |
| --- | --- |
| 原样模式用 libass 还是 Media3 自带渲染（第 6 节） | a2/subtitle-view 重测 libass 之后 |
| 本机文件怎么读取（AND-06：系统文件选择器返回的是 URI，不是路径；共享的扫描和字幕读取器按路径工作）、后台翻译怎么保活（AND-05） | 本机文件在 A4 开头，后台翻译在 A3 开头 |
| WebDAV（两端共用） | 单独立项 |
