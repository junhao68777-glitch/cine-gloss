# 架构：安卓

用途：安卓版（S3）的技术路线、复用边界、播放内核、播放页生命周期、字幕叠层、打包和测试方法；各模块共用的规则见 [architecture.md](architecture.md) 和各专题文档，这里只写安卓不同的部分。不写需求理由（见 [requirements-android.md](../requirements/requirements-android.md)）和界面交互（见 [product-design-android.md](../product-design/product-design-android.md)、[product-design-android-player.md](../product-design/product-design-android-player.md)），不记录进度（见 [status.md](../status.md)）。
更新：2026-12-23，v1.6（定 A2 的做法：打开影片时先进播放页、单句循环、字幕重读、句间点词、时间起点、词典压缩随包、原样模式只再试一次）。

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
- `MainApplication` 创建 `AppServices`，组装设置、日志、SQLite、服务器仓储及客户端、主线程调度和计时器。`MainActivity` 用 `PageHost` 和共享的 `NavigationStack` 切换浏览页，配置变化时保留 Activity。服务器令牌由 `ISecretStore` 的 Android Keystore 实现加密保存，服务器连接地址保存在应用私有 SQLite 数据库。`PlayerActivity` 显示播放页，`Media3PlaybackEngine` 实现 `IPlaybackEngine`，`PlayerHost` 持有播放会话。
- 数据放应用私有目录，内部结构沿用 [architecture.md](architecture.md) 第 4 节；每台设备各翻各的，不同步翻译缓存。
- `SyncCoordinator` 在应用启动、回到前台且距上次同步完成超过 10 分钟、用户下拉刷新时调用 `ILibraryService.SyncServers`。同步已在运行时跳过触发，后台不安排新一轮同步。“上次同步完成”的时间只存在内存里，有可同步的服务器时冷启动会同步一次。A1 的媒体库来自服务器，本机文件夹扫描在 A4 接入。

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

扩展的 AAR 由 CI 工作流 `android-ffmpeg.yml` 编译，发到本仓库一个单独的预发布版本（标签 `deps-media3-ffmpeg-<Media3 版本>-r<n>`，不以 `v` 开头，不触发发布流程；Windows 的更新检查只看正式版，不受影响），附 `revisions.txt` 和许可文本。`scripts/deps.lock.json` 记下载地址和 SHA-256，用途为 `android`，安卓构建前由 `Get-Deps.ps1 -Purpose android` 取到 `$(DepsDir)`；工程用 `<AndroidLibrary Bind="false">` 引用，文件缺失时构建报错。AAR 不入库。重新编译时递增 `r<n>`。

A1 使用预发布标签 `deps-media3-ffmpeg-1.11.1-r1`，AAR 的 SHA-256 为 `a6ad0783cf7178fe0b86e5b0daf44695d14c12d2fb25d41c8950aa4aa5095499`。两种 APK 中所有原生库的 ELF LOAD 段对齐均至少为 `0x4000`，两个 APK 均通过 16 KB `zipalign` 校验。

| 音轨 | 红米 K70 | 小米平板 5 |
| --- | --- | --- |
| AC3 | 系统 `c2.dolby.eac3.decoder.ac3` | 系统 `OMX.dolby.ac3.decoder` |
| E-AC3 | 系统 `c2.dolby.eac3.decoder.eac3` | 系统 `OMX.dolby.eac3.decoder` |
| DTS | FFmpeg `dca` | FFmpeg `dca` |
| DTS-HD MA | FFmpeg `dca` | FFmpeg `dca` |
| TrueHD | FFmpeg `truehd` | FFmpeg `truehd` |

五种音轨均被选中并报告 6 声道。DTS-HD MA 样片的音频通过日志判据，视频在两台设备分别掉 75、80 帧。扩展通过 [build-media3-ffmpeg.sh](../../scripts/android/build-media3-ffmpeg.sh) 构建，固定 Media3、FFmpeg 提交和 NDK 26.1.10909125。AAR 的 FFmpeg 配置是 LGPL 2.1 或更高版本，随工件附源码提交号和许可文本。A0 的 AAR 未按 16 KB 页对齐（两台试验机使用 4 KB 页）；A1 在原生库链接时加 `-Wl,-z,max-page-size=16384`，用 `llvm-readelf -l` 检查各 `LOAD` 段对齐为 `0x4000` 后再发布。

### 4.3 适配规则

- 用 `IPlaybackEngine` 包住 ExoPlayer，ViewModel 不接触 Media3 类型。
- ExoPlayer 只能在创建它的线程上访问，统一用主线程；其他线程的调用经 `IUiDispatcher` 转过去。
- 服务器影片用 `DefaultHttpDataSource`，认证信息取 `IVideoSource.HttpHeaders` 放进请求头，不放进 URL。
- 释放播放器前先移除监听器。试做中没有移除，重新打开视频时回调到已释放的对象而闪退。
- 默认音轨：先选第一条英语音轨（语言标记 `en` 或 `eng`），没有英语时选标了“默认”的第一条，再没有就选第一条。规则放在 Core，只做计算并写测试。Media3 默认按系统语言挑音轨，中文系统上会选中国语配音，所以打开后用这条规则算出音轨，再用 `TrackSelectionOverride` 显式选中；用户手动换轨后不再自动改。
- 打开影片时先建好 `PlayerHost` 的会话并进入播放页，再等引擎准备好（UX-AND-46）。准备期间离开播放页就取消打开并释放播放器。首次打开完成前，引擎不报告 `IsBuffering` 和 `StreamFailed`：`ServerReconnectMonitor` 把持续 5 秒的缓冲当成断线，否则服务器响应慢时会误入重连流程。
- **不能跳转的文件**：没有 `Cues` 的 MKV，Media3 报告为不可跳转，任何跳转都会回到 0（1.11.1 的 `ProgressiveMediaPeriod`）。引擎用 `IsCurrentMediaItemSeekable` 判断，不可跳转时忽略跳转和循环（UX-AND-51）。
- 单句循环（`SetLoop`）：在循环终点登记 ExoPlayer 的 `PlayerMessage`（`SetPosition`，不在送达后删除），送达时跳回起点。换循环区间、取消循环和释放播放器时先取消旧的消息；断线重连会重新设置媒体项，之后要重新登记。循环终点等于片尾时收不到消息，改在播放结束时跳回起点。位置计时器每 250 ms 一次，精度不够，不用它判断终点。

## 5. 播放页

- **全屏**：播放页使用无标题栏主题，横屏隐藏系统栏，竖屏保留系统栏。Android 15 起内容默认延伸到系统栏下面，试做应用保留了标题栏，K70 横屏时画面顶部和置顶字幕被它盖住。
- **画面比例**：`SurfaceView` 的大小由视频宽高比和容器算出，居中留黑边。直接铺满时，Media3 和 libmpv `embed` 会把画面拉伸到屏幕比例。
- **播放器不跟着页面销毁**：播放器由比 Activity 活得久的对象持有；播放页自行处理方向和屏幕尺寸变化，不让系统重建页面。试做中日志显示 K70 解锁时页面重建、视频重新打开，解锁后的短闪很可能由此而来，按本条实现后复测。
- **画面交接**：`Surface` 销毁的回调返回前，播放器必须已经放开它；重新创建后再接上，位置不变。若用 libmpv，顺序是 `vo=null`、`force-window=no`、`wid=0`，最后删除 JNI 全局引用。
- 锁屏、切到后台、来电和耳机断开时暂停（AND-04）；试做没有处理，锁屏后会继续出声。

## 6. 字幕与查词

目标规则，尚未实现：字幕绘制、点词和 ASS 原样模式在 A2 接入，译文显示在 A3 接入。

- 学习模式的字幕由叠在 `SurfaceView` 上方的原生 `TextView` 绘制，数据来自共享的字幕读取器，不用播放内核的字幕输出。英文在上，译文在下。
- 点词：用 `Layout` 的行和字符位置换算出点中的字符，再对应到 `CueText.Segment` 的单词段；释义卡内容来自 `ILexicon`。
- 模糊译文用 `RenderEffect`，点按后显示，换句后恢复。
- 播放手势已接入，交互规则见 [product-design-android-player.md](../product-design/product-design-android-player.md) 第 2、3 节。手势分类（方向锁定、边缘让给系统、双击分区、拖动距离换算成时间、亮度和音量）只做坐标和时间的计算，放在 Presentation 并写单元测试，坐标一律用 dp；App.Android 只把 `MotionEvent` 换算成 dp 交给它，再把结果转成播放命令、窗口亮度和系统音量。
- 直接复用 Presentation 的 `PlayerSubtitles` 和 `PlayerLookup`。点词用 `PlayerLookup.OpenAt`，不走为鼠标准备的 `PointerAt`（有停留和移开计时）。
- **句间点词**：`PlayerLookup` 只在 `CurrentLines` 里找单词，两句之间它是空的，竖屏列表里保持高亮的上一句就查不了。给共享代码加“当前参考句”的行（取自 `CueTimeline.ReferenceIndex`），由安卓竖屏交给查词；Windows 仍用 `CurrentLines`，行为不变，跑两者的现有测试。
- **字幕重读**：`PlayerSubtitles` 现在只读一次，失败后不能再读。加平台无关的重读入口，状态为失败时才生效；用户点“重试”、`ServerReconnectMonitor` 回到已连接、从后台回到播放页时调用（UX-AND-47）。字幕读取中断时，视频可能靠缓冲继续播放，不会进入重连流程，所以字幕因读取失败而停下时另外每 5 秒试一次连接，连上就重读，连续自动重读最多 3 次。
- **时间起点**：MKV 读取器减去首个簇的时间，和 mpv 的 `time-pos` 一致。Media3 不减（1.11.1 的 `MatroskaExtractor` 直接用簇时间加块时间），起始时间不为 0 的 MKV 会差出这一段。打开影片时另外读出首个簇的时间，在 `Media3PlaybackEngine` 里统一换算位置、时长、跳转和循环点，读取器的结果不变。MP4 的起始时间用样片实测。Media3 不报告字幕时间，`CueTimeAligner` 在安卓上不起作用。
- **没有字幕索引的文件**：读取器要顺序扫描整个文件。用无索引的大样片实测扫描期间的播放缓冲次数和读完耗时；影响播放时限制扫描速度，仍不行再评估媒体服务器的字幕接口。
- ASS 原样模式：Media3 自带渲染保留置顶和固定位置，样片颜色、斜体、旋转、Georgia 字形和淡入有差异，不采用。libass-android 未能接入，结果不能说明 libass 本身不行：手机上的退出来自试做的桥接代码把全局 JNI 引用当作局部引用释放；平板上 OpenGL 方式不显示字幕，原因未查明；`OVERLAY_CANVAS` 方式没有测。A2b 用一个任务修好桥接，再用两种方式重测样片。仍不满足时首发不做原样模式，菜单里不出现这一项，ASS 轨按学习模式显示和查词（用户于 2026-12-23 确认）。
- HDR 输出：明亮 4K HEVC 片段在两台设备上都输出 `BT2020_ITU_PQ`，约 25 秒采样各掉 0 帧。明暗和颜色还需与系统播放器目测对照。

### 6.1 并发读取和运行时

- 原闪退在本次条件下未复现。平板的 default 试验包另有一次无调用栈的 SIGSEGV。正式宿主使用 `MONO_THREADS_SUSPEND=coop`。等 [dotnet/runtime#121818](https://github.com/dotnet/runtime/issues/121818) 修复且宿主升级至含修复的版本后，再复测并评估移除。
- Media3 播放时两台设备各读取 20 次，mpv 对照各 5 次，字幕哈希全部匹配。USB 和校园网 Wi-Fi 的读取结果通过校验，共享读取器沿用原实现，A2 评估媒体服务器字幕接口。

## 7. 打包

- `dict.db` 约 52.6 MB，占试做 APK（75 MB）的大部分。SQLite 不能直接打开 APK 里的文件，首次启动时复制到应用私有目录，版本变化时替换，所以安装后占两份空间。随包的是 gzip 压缩后的文件（约 21 MB），首次启动时在后台解压到临时文件，校验长度和 SHA-256 后改名；词典内容变化时按同样步骤替换。解压完成前点词提示“词典正在准备”。空间不足或校验失败时查词不可用，其余功能不受影响。CI 的安卓任务同样要先生成 `dict.db`。
- 签名：`New-SigningKey.ps1` 将发布用密钥库（PKCS12，别名 `cinegloss`）和口令文件放在仓库外的工具目录。工程在设置了 `CINEGLOSS_ANDROID_KEYSTORE` 和 `CINEGLOSS_ANDROID_KEYPASS_FILE` 时启用发布签名，口令用 `file:` 前缀传给 MSBuild。本机由 `Use-AndroidToolchain.ps1` 在文件存在时设好这两个变量。CI 从 GitHub Secrets（`ANDROID_KEYSTORE_BASE64`、`ANDROID_KEY_PASSWORD`）还原到 `$RUNNER_TEMP`，用完删除。缺少签名配置时使用调试密钥。本机、CI 和发布的 APK 使用同一发布密钥才能覆盖安装并保留数据。A0 装的调试签名包要先卸载一次。
- 家用服务器多为 HTTP 地址，需要允许明文 HTTP。
- 字体：只随包 Inter；中文用系统字体（小米上是 MiSans），不随包思源黑体，安装包因此少约 10 MB。原型里两种并排对照过，看不出明显区别。用 `Typeface.CustomFallbackBuilder` 以 Inter 为主字体、系统 `sans-serif` 为后备。
- 应用内更新、CI 构建和随包许可文件在发布里程碑里定，写进 [architecture-release.md](architecture-release.md)。

## 8. 日志和崩溃记录

- 运行日志沿用共享的 `FileAppLog`：写在应用私有目录的 `Logs/`，每天一个文件，保留 7 天。字段规则同 Windows：不写令牌、请求头、完整地址、服务器地址、设备序列号和 IP。
- 托管代码的未处理异常：`AppDomain.CurrentDomain.UnhandledException`、`AndroidEnvironment.UnhandledExceptionRaiser`、`TaskScheduler.UnobservedTaskException` 各挂一个处理器，写一条 `app.crash` 日志（异常类型、消息、调用栈）并立即落盘。异常消息可能带地址，写前按日志规则去掉 URL 和 IP。
- 原生崩溃和无响应：每次启动后在后台读 `ActivityManager.GetHistoricalProcessExitReasons(包名, 0, 5)`，只处理时间晚于上次已处理记录的项，处理完把最新时间存进私有目录的 `exit-history.txt`。
  - `REASON_CRASH_NATIVE`：`GetTraceInputStream()` 给的是 tombstone 的 protobuf，可能为空。只解析信号、中止消息、出事线程名和该线程的调用栈（每帧的库文件名、函数名、相对地址、build id），不读内存、寄存器和日志缓冲；写一条 `app.native_crash`。解析器是 App.Android 里的一个小型 protobuf 读取器，字段号以 AOSP `system/core/debuggerd/proto/tombstone.proto` 为准。
  - `REASON_ANR`：给的是文本，只保留主线程那一段，最多 200 行，写一条 `app.anr`。
  - 其他退出原因只写一条 `app.exit`（原因、状态码、时间），用来对照设备上的问题。
- 分享日志（UX-AND-45）：把 `Logs/` 下的日志打成 zip 放进缓存目录，经 `FileProvider` 给出 `content://` 地址，用 `ACTION_SEND` 打开系统分享。日志脱敏在写入时进行，打包时不再改内容。

## 9. 测试

- 共享项目的规则继续由现有测试覆盖，不为安卓重复写。
- 安卓宿主在红米 K70 和小米平板 5 上按清单验证，两台的系统版本、屏幕类型和宽高比不同，播放页改动两台都要测。
- 只做计算、不调用安卓 API 的通用规则（例如手势分类）放共享项目，用现有测试项目测；只有安卓用到或要调用安卓 API 的（Keystore 读写、tombstone 解析、播放器打开和释放）放 App.Android，由真机自检验证。
- 设备经 USB 用 `adb reverse` 访问电脑上的 Jellyfin，不需要局域网，也不改防火墙。
- 小米系统默认不允许 `adb` 注入点按，自动检查由应用内的调试入口触发；调试入口不进正式版。
- 构建时设 `-p:CineGlossSelfTest=true`，安装并打开首页。用 `adb logcat -s CGSELFTEST:I` 查主线程调度、计时器、设置、SQLite、日志和运行时挂起模式，全部通过时输出 `done failed=0`。后续里程碑的设备检查加进同一个自检。
- HDR 观感用明亮的 HDR 片源与系统播放器对比；试做用的片段太暗，不适合判断。

## 10. 待定

| 项 | 什么时候定 |
| --- | --- |
| 首发是否有 ASS 原样模式（第 6 节） | A2b 重测 libass 之后 |
| 本机文件怎么读取（AND-06：系统文件选择器返回的是 URI，不是路径；共享的扫描和字幕读取器按路径工作）、后台翻译怎么保活（AND-05） | 本机文件在 A4 开头，后台翻译在 A3 开头 |
| WebDAV（两端共用） | 单独立项 |
