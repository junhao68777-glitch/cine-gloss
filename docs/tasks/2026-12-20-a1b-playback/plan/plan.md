# A1b 播放实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 在两台安卓设备上播放 Jellyfin 和 Emby 上的影片：Media3 加 LGPL FFmpeg 音频扩展（16 KB 对齐，AAR 发布并锁定），默认选英语音轨；横屏和竖屏播放页，横竖切换和解锁不重建播放器；离开时暂停、断点续播、进度写回服务器、断网重连；屏幕手势；用移动数据播放前询问。

**架构：** `IPlaybackEngine` 的 Media3 实现放在 `source/CineGloss.App.Android/Playback`，由比 Activity 活得久的 `PlayerHost` 持有；播放页 `PlayerActivity` 只负责画面、控件和手势，绑定 Presentation 的 `PlayerViewModel`。两条只做计算的规则放共享项目并写测试：默认音轨（Core）和手势分类（Presentation）。FFmpeg 扩展的 AAR 由 CI 编译，发到本仓库的一个预发布版本，经 `scripts/deps.lock.json` 下载。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1（`E:\tools\cinegloss-android`）；`Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1（同版本的 `Media3.Common`、`Media3.DataSource` 随依赖）；Media3 `decoder_ffmpeg` 1.11.1 自编译（FFmpeg `release/6.0`，NDK 26.1.10909125）；Jellyfin 12.4.0、Emby 4.10.3.0；FFmpeg 9.1（只用来做样片）。

**规格：**

- [roadmap-android.md](../../../roadmap/roadmap-android.md) 第 1 节“A1 连接服务器与播放”的后五行：a1/playback-engine、a1/player-page、a1/pause-rules、a1/screen-gestures、a1/mobile-data。
- [product-design-android.md](../../../product-design/product-design-android.md) 第 2 节 UX-AND-11、第 3 节 UX-AND-12～UX-AND-14、第 4 节 UX-AND-23、UX-AND-25～UX-AND-29 和节末规则、第 6 节 UX-AND-36；原型 [android.html](../../../product-design/prototypes/android.html) 的“播放”场景。
- [product-design-sources.md](../../../product-design/product-design-sources.md) UX-SRC-22、UX-SRC-24。
- [architecture-android.md](../../../architecture/architecture-android.md) 第 4、5 节和第 6 节“手势分类”一条。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a1b`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a1b/playback`；基线：89a8e6d

**本计划：** 以 `origin/main` 里的同一相对路径为准；执行开始后以执行目录里的为准。

**创建时间：** 2026-12-20 23:50（UTC+08:00）

**计划状态：** 已完成（2026-12-23，08aa244）

## 开始前用户要做的事

1. A1a 已合并到 `main`（执行者在“开始执行”时检查 `origin/main` 里有 `source/CineGloss.App.Android/Shell/PageHost.cs`，没有就按第 3 类停下）。`E:\watch\tmp\worktrees\android-a1a` 还在，里面的 `tmp/a1a-servers/` 是本计划用的测试服务器数据，A1b 完成前不要删除它。
2. 防火墙规则“CineGloss test servers 8096”还在（A1a 计划“开始前”第 1 项）。没有它就不能启动 Emby。
3. 准备好 Emby 测试服务器 `cgtest` 的密码（A1a 时输错几次被临时锁定，原因是不知道密码）。T02 步骤 6 由用户在两台设备上登录 Emby（约 10 分钟）；T08 步骤 3 由用户在 Emby 的网页里新建一个测试库（约 3 分钟）。Jellyfin 的媒体库由执行者改，不需要用户。
4. 可选，影响 TrueHD 实片检查：在 `D:\迅雷云盘\` 下新建文件夹 `Mad Max Fury Road (2015)`，把 `Mad.Max.Fury.Road.2015.2160p.BluRay.REMUX.4K.UltraHD.HEVC.HDR.TrueHD.Atmos.7.1.mkv` 移进去（同一个盘，瞬间完成）。不做的话 TrueHD 只用合成样片检查，实片一项记为未验证。原因：把单个文件加进测试服务器的媒体库需要管理员权限才能建文件链接，文件夹链接不需要。
5. 两台设备用 USB 接到电脑，亮屏、解锁、插电，音量调到能听见。
6. 在 T08 的用户检查时段在场（约 60 分钟）：看画面、听声音、试手势、锁屏和解锁、手机切到移动数据。手机上需要一副有线或蓝牙耳机，还需要另一部手机打电话过来（没有就用语音消息代替来电）。

## 规格依据

### A. 规划时核实的事实（2026-12-20）

**A1a 留下的接口**（以 `origin/main` 为准，执行前核对名称）

- `MainActivity` + `Shell/PageHost`；`TitleDetailPage` 的播放回调 `Action<string path, bool fromStart>`，A1a 里只显示提示。
- 自检包的调试入口 `cg_page`、`cg_connect`、`cg_user` 等；`AppServices` 已注册服务器、仓储、同步、浏览相关服务；`Ui/Theme`、`Ui/Controls`。
- 签名：设置 `CINEGLOSS_ANDROID_KEYSTORE`、`CINEGLOSS_ANDROID_KEYPASS_FILE` 时用发布密钥（`Use-AndroidToolchain.ps1` 自动设置）。

**播放相关的共享类型**

- `IPlaybackEngine : IAsyncDisposable`：`OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct)`、`SetPaused(bool)`、`Seek(TimeSpan)`、`SetSpeed(double)`、`SetVolume(double)`、`SelectAudioTrack(string id)`、`SetEngineSubtitle(string? trackId, bool visible)`、`AddSubtitleFile(string path)`、`SetLoop(TimeSpan?, TimeSpan?)`、`IObservable<PlaybackState> State`（签名以 `source/CineGloss.Core/Playback/IPlaybackEngine.cs` 为准）。
- `PlaybackState(Position, Duration?, IsPaused, Speed, Volume, Tracks, SelectedAudioTrackId, IsLoaded, HasStarted, IsEnded, VideoParams? Video)`，另有 init 属性 `AudioOutput`、`SelectedSubtitleTrackId`、`EngineSubtitle`、`IsBuffering`、`StreamFailed`；`PlaybackState.Initial`。`VideoParams(int Width, int Height, string? Primaries, string? Gamma)`。
- `MediaTrack(string Id, MediaTrackKind Kind, string? Title, string? Language, string? Codec, string? CodecProfile, int? ChannelCount, bool IsDefault, bool IsForced, bool IsExternal, bool IsSelected)`。
- `IVideoSource { PlaybackUri; HttpHeaders; OpenReadAsync; Identity }`；服务器影片是 `ServerVideoSource`，有 `Client`、`Connection`、`Media`（`Media.ServerRowId`、`Media.Size` 字节数，未知时 ≤0）。
- `PlaybackLauncher.Prepare(string path, bool fromStart = false)` 返回 `LaunchResult`（不可用、文件缺失、或可打开的会话），`PlayerSession(string MediaId, string Title, IVideoSource Source, TimeSpan? StartAt)`。
- `PlayerViewModel(PlayerSession, IPlaybackEngine, IUiDispatcher, ITimerFactory, WatchProgressTracker? tracker = null, PlayerSubtitles? subtitles = null, PlayerLookup? lookup = null, GamepadCursor? cursor = null, ServerReconnectMonitor? reconnect = null)`；A1b 不传字幕、查词、手柄。`PlayerViewModel.TemporarySpeedToast = "2× 播放中"`。
- `WatchProgressTracker(mediaId, IWatchHistoryRepository, ISettingsStore, IClock, ITimerFactory, IPlaybackReporter? reporter = null)`；`ServerReconnectMonitor(Func<CancellationToken, Task> ping, ITimerFactory, IClock)`。Windows 的接法在 `source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs` 第 212～280 行：`opening.Source is ServerVideoSource remote` 时用 `remote.Client.PingAsync(remote.Connection, ct)` 建重连监视器，`IPlaybackReporter` 取自服务。
- `PlayerViewModel` 遇到 `StreamFailed` 时进入重连流程（同文件第 296～345 行），重连后的重新打开由它调用引擎完成；引擎只需如实报告 `IsBuffering` 和 `StreamFailed`。
- 设置模型 `source/CineGloss.Core/Abstractions/AppSettings.cs` 的 `MediaServerSettings` 目前只有 `DeviceId`。

**Media3 的 .NET 绑定写法**（A0 试做 `E:\watch\tmp\worktrees\android-a0-probe\source\CineGloss.App.Android.Spike\Players\Media3Player.cs`，本机分支 `probe/a0`，只读参考）

- `new DefaultHttpDataSource.Factory()` + `SetDefaultRequestProperties(IDictionary<string,string>)`；`new DefaultDataSource.Factory(context, httpFactory)`；`new DefaultRenderersFactory(context)` + `SetExtensionRendererMode(DefaultRenderersFactory.ExtensionRendererModeOn)`；`new ExoPlayerBuilder(context, renderers)` + `SetMediaSourceFactory(new DefaultMediaSourceFactory(dataSource))` + `Build()`。
- `player.SetVideoSurface(surface)`；`player.SetMediaItem(MediaItem.FromUri(uri), startMs)`；监听接口 `IPlayerListener`、`IAnalyticsListener`（`OnVideoDecoderInitialized`、`OnAudioDecoderInitialized`）；`player.VideoDecoderCounters?.DroppedBufferCount`。
- 试做里重新打开视频时回调到已释放对象而闪退：释放前先移除全部监听器。
- FFmpeg 扩展靠 `DefaultRenderersFactory` 反射加载 `androidx.media3.decoder.ffmpeg.FfmpegAudioRenderer`，不需要绑定；工程里写 `<AndroidLibrary Include="…aar" Bind="false" />`。A0 的 AAR SHA-256 是 `472849589253bb8a79f265a88c572536e6239f016f813ad79306d6b6398df758`，未按 16 KB 对齐。

**FFmpeg 扩展的构建**

- `scripts/android/build-media3-ffmpeg.sh <输出目录>`：固定 Media3 提交 `8c6678b6…`、FFmpeg 提交 `573f2b81…`、NDK `26.1.10909125`，解码器 `dca truehd`；输出 `media3-decoder-ffmpeg-1.11.1.aar`、`COPYING.LGPLv2.1`、`ffmpeg-config.h`、`revisions.txt`、`SHA256SUMS`。脚本已检查 `config.h` 里 `FFMPEG_LICENSE` 为 LGPL 2.1 或更高版本。
- `.github/workflows/android-ffmpeg.yml`：`workflow_dispatch`，或推送改动了上面脚本和该工作流时运行，产物名 `media3-decoder-ffmpeg`。
- 依赖锁：`scripts/deps.lock.json`（`schemaVersion` 1；每项 `name`、`version`、`purpose`、`url`、`size`、`sha256`、`archive`、`license`；不解压的写 `"archive": "none"`，参照 `noto-sans-sc`）；`scripts/Get-Deps.ps1` 的 `-Purpose` 目前只接受 `runtime`、`data`、`devtool`。
- Windows 的更新检查用 `GithubSource(RepoUrl, accessToken: null, prerelease: false)`，只看正式版；发布流程只在 `v*` 标签触发。

**测试片源**

- 《权力的游戏》S07E04（`D:\迅雷云盘\` 的第七季文件夹，7.4 GB，只读；2026-12-21 用 ffprobe 核实）：3840×2160，HEVC 杜比视界 Profile 5（没有 HDR10 兼容层），音轨 1 是粤语 E-AC3 2.0（标了默认），音轨 2 是英语 E-AC3 5.1。同一文件夹里其余各集还没下载完（`.xltd`），不使用。
- 《疯狂的麦克斯：狂暴之路》REMUX（42.6 GB）：3840×2160 HEVC HDR，2.39:1；音轨 1 是俄语 AC3 5.1 配音（标了默认），音轨 2 是英语 TrueHD 7.1 “Original”，音轨 3 是英语 AC3 5.1。码率很高，经 USB 转发可能读不够快。
- 测试服务器（只在本机的 `E:\watch\tmp\worktrees\media-server\tmp\servers\`）：程序在这里，数据目录用 `E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\`（Jellyfin 是 `jellyfin-wizard`，Emby 是 `emby`），见 A1a 计划规格依据 A“测试服务器”。账号 `cgtest` 设了密码，由用户登录，执行者不接触密码。两台轮流占用 `localhost:8096`；Emby 只在防火墙规则“CineGloss test servers 8096”存在、已启用且动作为 Block 时启动。Emby 的媒体库只有合成样片。
- 不用管理员权限能建的是文件夹链接（`New-Item -ItemType Junction`），不能建文件链接。
- 公开的 DTS-HD MA 样片：`https://samples.ffmpeg.org/A-codecs/DTS/bond_sample_dtshdma.m2ts`，10,485,760 字节，MD5 `3d99cebd66a37f7a6acac088cfd7624e`；A0 中它的视频在两台设备上掉 75、80 帧。

### B. 本计划的细化决定

- **默认音轨**：先选第一条英语音轨（`Language` 为 `en` 或 `eng`，不分大小写），没有英语时选第一条 `IsDefault` 的音轨，再没有就选第一条音轨；没有音轨返回 `null`。打开后第一次拿到轨道时选一次；用户在菜单里换过轨后不再自动改。
- **播放器的生命周期**：`PlayerHost`（单例，由 `AppServices` 持有）保存当前的引擎、`PlayerViewModel` 和会话。`PlayerActivity` 销毁不释放播放器；只有用户退出播放页（返回键、返回按钮）或播完后退出时才释放。`PlayerActivity` 的 `ConfigChanges` 同 `MainActivity`，加 `ScreenLayout`、`Navigation`。`LaunchMode.SingleTask`。`Surface` 销毁回调里先 `player.ClearVideoSurface()` 再返回，重新创建后再接上，位置不变。
- **画面比例**：`SurfaceView` 放在居中的容器里，按 `VideoSize`（含 `PixelWidthHeightRatio`）和容器算出最大不变形尺寸，留黑边。
- **方向**（UX-AND-12）：进入时保持当前方向，之后用 `ScreenOrientation.FullUser`（跟随设备，尊重系统锁定）；点全屏按钮时设为 `SensorLandscape` 或 `Portrait`，之后用户把设备转到同一方向时再恢复 `FullUser`（用 `OrientationEventListener` 判断）。
- **A1 的播放页内容**：横屏控制栏第一行进度条，第三行只放音轨、倍速（左）和播放（中），句子条、显示模式、上一句、下一句、单句循环、翻译、字幕列表在 A2、A3 加；控件位置按原型留空，不挪动已有控件。竖屏的上半部分是画面和画面上的返回、全屏按钮，下面是进度条、音轨和倍速一行、底部操作栏（只有播放），中间留给 A2 的字幕列表，A1 显示片名和集名。控制栏约 3.5 秒无操作自动隐藏（只在横屏；竖屏只有画面上的两个按钮淡出）。
- **暂停**（UX-AND-36）：`OnStop` 时暂停（锁屏、切到别的应用都会走到这里；下拉通知栏不会）；音频焦点用 `AudioManager.RequestAudioFocus` 自己处理，任何失去焦点（含短暂失去，例如来电）都暂停，焦点回来也不自动播放，ExoPlayer 的 `handleAudioFocus` 设为假；`SetHandleAudioBecomingNoisy(true)`，耳机断开时暂停。回到页面时显示控制栏。播放时 `Window` 加 `KeepScreenOn`，暂停时去掉。
- **手势分类**：纯计算，坐标一律 dp，时间毫秒。阈值：方向锁定 14 dp；左右边缘 20 dp、上下边缘 48 dp 内开始的触摸不处理（交给系统）；双击间隔 300 ms，两次点之间距离不超过 32 dp；按住判定 500 ms 且移动不到 14 dp；拖动满画面宽度为 90 秒；上下拖动满画面高度为亮度或音量的 0 到 1 全程。双击左右三分之一（UX-AND-24）在 A2 实现，A1 的分类器已经报出“左侧双击”“右侧双击”，播放页暂不处理。亮度和音量手势的开关（设置里一起关）在 A5，A1 默认开。
- **亮度和音量**：亮度改 `Window.Attributes.ScreenBrightness`，退出播放页时设回 `-1`（跟随系统）；音量改 `AudioManager.STREAM_MUSIC`，按 `GetStreamMaxVolume` 换算。调节时画面中间显示图标和百分比，松手 0.8 秒后淡出。
- **移动数据**：打开服务器影片前，`ConnectivityManager.GetNetworkCapabilities(ActiveNetwork)` 有 `TransportCellular` 且没有 `TransportWifi`、`TransportEthernet` 时询问（UX-AND-11 原文）。文件大小来自 `ServerVideoSource.Media.Size`，按“约 x.x GB”（小于 1 GB 时“约 n MB”）显示；大小未知时只写“正在使用移动数据。”。“不再询问”存进共享设置 `MediaServerSettings.AskBeforeMeteredPlayback`（布尔，默认真）；设置 → 媒体库加一行“用移动数据播放服务器影片”，值“每次询问”或“直接播放”，说明“原始文件很大，一集可能有几 GB”（原型原文）。
- **网络慢和解码慢分开记录**：每 30 秒和关闭时写一条 `playback.stats`：`rebuffers`（进入缓冲的次数，开头那次不算）、`rebuffer_ms`、`dropped`（`OnDroppedVideoFrames` 累计）、`underruns`（`OnAudioUnderrun` 次数）、`bandwidth_kbps`（最近一次 `OnBandwidthEstimate`）、`video_decoder`、`audio_decoder`。判断：有缓冲而掉帧少，记为“网络读不够快”；没有缓冲而掉帧多或音频欠载，记为“解码跟不上”。打开耗时写 `playback.first_frame ms=<从调用 OpenAsync 到 OnRenderedFirstFrame>`。
- **服务器影片的截帧**（A1a 遗留：继续观看、剧集行、最近观看只有纯色占位）：服务器上的每个媒体条目也要有截帧，写进 `media_item.frame_file`，浏览页按现有规则读 `Cache\frames\`。
  - 来源：剧集的一集用该集条目的 `Primary`（服务器的集剧照，16:9）；电影用 `Thumb`，没有时用第一张 `Backdrop`；都没有时保持为空，仍显示占位。
  - 下载 `maxWidth=480`，文件名 `srv-<服务器 Id>-<条目 ID>-frame-<tag>.jpg`（各段沿用 `ServerImageCache.SafeSegment`），放 `Cache\frames\`；与作品图片共用每台服务器最多 4 个同时下载、先写临时文件再改名的做法。标签变了文件名就变，只有存的文件名与应有的不同时才下载；离线时继续用已有文件。
  - Windows 和安卓共用这段代码，两端一起生效；本机文件的截帧不变（`MediaProbeWorker` 本来就跳过 `server_id` 不为空的条目）。
- **账户被锁定**（A1a 遗留：Emby 锁定账户后返回 403，应用写成“连不上这个地址”）：登录请求返回 403 时报 `MediaServerError.LockedOut`，密码框下写“这个账户暂时被服务器锁定了，通常是密码输错次数太多。等几分钟再试，或请服务器管理员解除锁定。”。登录以外的请求返回 403 不变。
- **设置子页返回键**（A1a `ui-parity.md` 的 P15）：手机设置子页的返回键现在因左负边距只露出 36 × 48 dp；去掉负边距，可点区域为完整的 48 × 48 dp，图标在屏幕上的位置不变（标题行的左内边距相应减 12 dp）。
- **自检包的调试入口**（`#if CINEGLOSS_SELFTEST`，加在 A1a 的入口旁边）：
  - `cg_play=<片名中的一段>`，可选 `cg_episode=<季>x<集>`：在媒体库里找到第一条匹配的影片或剧集，走和点“播放”相同的路径打开播放页。
  - `cg_audio=<轨号>`：打开后手动选第 n 条音轨，用来测“手动换轨后不再自动改”。
  - 自检包里 `IAppLog` 额外把每条日志写到 logcat 标签 `CGLOG`（正式包不写），方便读 `playback.*` 记录。

## 全局约束

- 共享项目不引用安卓 API；共享改动只有 T02 列出的几处，跑 Windows 相关测试。Windows 宿主只改 `AppServices.cs` 里 `ServerImageCache` 的构造参数和最近观看的取图回调（Windows 是否改用新的默认音轨规则另行决定）。
- 页面只用 A1a 的 `Ui/Theme` 和 `Ui/Controls`；缺控件时先加进 `Ui/Controls`。界面以原型 CSS 的数值为准（px 对应 dp），原型与产品设计文档不同时以文档为准；不得用“样片资料少”解释差异。
- ExoPlayer 只在主线程访问，其他线程的调用经 `IUiDispatcher` 转过去。认证信息只放请求头，不放 URL。
- 日志不写令牌、请求头、完整地址、服务器地址、设备序列号和 IP。
- 允许写入：执行目录内的 `source/CineGloss.App.Android/`、`source/CineGloss.Core/Playback/DefaultAudioTrack.cs`、`source/CineGloss.Core/Abstractions/AppSettings.cs`（只加一个属性）、`source/CineGloss.Presentation/Player/Touch/`、`source/tests/` 对应测试、`source/Directory.Packages.props`、`scripts/android/`、`scripts/deps.lock.json`、`scripts/Get-Deps.ps1`（只加用途 `android`）、`.github/workflows/ci.yml`、`THIRD-PARTY-NOTICES.md`、`docs/`、执行目录的 `tmp/`。仓库外：`E:\tools\cinegloss-android\temp\`；`E:\watch\tmp\worktrees\media-server\tmp\servers\` 下新建的 `a1-movies\`、`a1-emby-shows\` 和两台服务器的运行时数据。
- 禁止：修改或移动 `D:\迅雷云盘` 里的任何文件（只读，建文件夹链接指向它）；删除文件夹链接时用会递归删除目标内容的命令（只能用 `[IO.Directory]::Delete(<链接路径>)` 这种只删链接的写法，且本计划不要求删除）；改动 Windows 宿主；读取签名目录里的文件内容。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool`；T01 之后再加 `android`。
  - 安卓工具链：同 A1a。
  - 测试服务器和真实片源：见规格依据 A“测试片源”。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署等均未授权。
- 验证强度：个人项目，单人使用；两台设备保留现有数据和服务器登录，只覆盖安装，不清数据、不卸载；测试服务器只在本机。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；上机、播放、截图集中在 T08；听感、观感、手感写进用户检查清单。
- **A0 的教训**：
  - 每项设备检查有时间上限（写在步骤里），超时按失败处理，失败项只重跑一次。
  - 连续播放最长 20 分钟。
  - 勾选复选框一次只改一处。
  - 需要用户在场的步骤在开头写“用户在场”。
  - 推荐执行者推理强度 `high`。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- T04～T07 可修改 `source/CineGloss.App.Android/` 下完成对应任务所必需的接线。原清单外改动要补进对应任务的 Files，并在“结果”中用一句话说明原因。修改共享项目（Core、Presentation、Infrastructure）或 Windows 宿主前仍需用户确认；本节其他停下条件继续适用。
- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、移入本计划文件、交付前变基到最新默认分支。
- 允许的操作：
  - 在全局约束列出的位置读写、复制和删除本计划产生的文件。
  - NuGet 还原；`Get-Deps.ps1`；下载规格依据 A 列出的 DTS-HD MA 样片。
  - 推送分支 `a1b/playback`（变基后用 `--force-with-lease`）；推送触发 `android-ffmpeg` 工作流，或用 `gh workflow run android-ffmpeg.yml --ref a1b/playback` 手动触发；`gh run download` 取回产物。
  - **在本仓库建一个预发布版本**：标签 `deps-media3-ffmpeg-1.11.1-r1`（已存在时用 `-r2`，依次递增），`gh release create <标签> --prerelease --latest=false --target <T01 的提交> --title "Media3 FFmpeg audio extension 1.11.1 (r<n>)" --notes <说明>`，上传 T01 产出的五个文件。说明写明：只供安卓构建下载，FFmpeg 配置为 LGPL 2.1 或更高版本，对应源码提交见 `revisions.txt`。
  - 启动和停止测试服务器（只停自己启动的进程）；数据目录用 A1a 的 `tmp/a1a-servers/`；只读查询防火墙规则，不新建、不修改。Jellyfin 的媒体库由执行者在它停止时改 `jellyfin-wizard` 的库配置文件（先备份，做法见 T08 步骤 3）；Emby 的媒体库由用户在网页里新建。
  - 在 `…\servers\a1-emby-shows\` 建指向《权力的游戏》第七季文件夹的文件夹链接；用户做了“开始前”第 4 项时，在 `…\servers\a1-movies\` 建指向 `D:\迅雷云盘\Mad Max Fury Road (2015)` 的文件夹链接。
  - 对两台设备：A1a 计划允许的 `adb` 操作，加 `settings put system accelerometer_rotation` 和 `user_rotation`（测完恢复自动旋转）、`input keyevent KEYCODE_POWER` 和 `KEYCODE_WAKEUP`（锁屏和点亮；设备有锁屏密码时解锁留给用户）、`dumpsys SurfaceFlinger`、`dumpsys media.audio_flinger`。
  - 开一个 PR、读取 CI 结果。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 片源默认音轨是配音（麦克斯：俄语标为默认） | 选英语音轨；用户手动换轨后不再改 | T02 测试 `Prefers_first_english_over_default_dub`；T08 步骤 4 的 `lang-dub` 样片和实片 |
| 4K REMUX 码率超过 USB 转发的带宽 | 能播但会缓冲；`playback.stats` 记为网络读不够快，不当成解码失败 | T03 的统计；T08 步骤 5 |
| 解锁时系统把页面转成竖屏再转回 | 不重建播放器，不重新打开视频 | T04 的 `ConfigChanges` 和 `PlayerHost`；T08 步骤 6 的 `playback.open` 计数 |
| 从系统边缘开始的滑动 | 不触发进度、亮度、音量，留给系统返回手势 | T02 测试 `Edge_touch_is_left_to_system`；用户检查第 5 项 |
| 服务器条目没有任何可用图片，或图片下载失败 | 截帧保持为空，显示占位；下次同步再试，不影响同步结果 | T02 测试 `ApplySync_lists_frames_by_item_type`；步骤 6 截图 |
| 发布了 AAR 但锁定文件的哈希写错 | `Get-Deps` 校验失败，构建中止，不会用错文件 | T01 步骤 6 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `scripts/android/build-media3-ffmpeg.sh` | 只编 arm64-v8a；链接时 16 KB 对齐并检查 | T01 |
| `scripts/deps.lock.json`、`scripts/Get-Deps.ps1` | 锁定 AAR；新用途 `android` | T01 |
| `.github/workflows/ci.yml` | 安卓构建前 `Get-Deps -Purpose android` | T01 |
| `THIRD-PARTY-NOTICES.md` | 加“安卓版”一节 | T01 |
| `source/CineGloss.Core/Playback/DefaultAudioTrack.cs` | 默认音轨规则 | T02 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | `MediaServerSettings.AskBeforeMeteredPlayback` | T02 |
| `source/CineGloss.Presentation/Player/Touch/PlayerGestureClassifier.cs` 等 | 手势分类 | T02 |
| `source/tests/CineGloss.Core.Tests/Playback/DefaultAudioTrackTests.cs` | 选轨测试 | T02 |
| `source/tests/CineGloss.Presentation.Tests/Player/PlayerGestureClassifierTests.cs` | 手势测试 | T02 |
| `source/CineGloss.Infrastructure/MediaServers/ServerImageCache.cs`、`MediaServerSyncService.cs` | 下载服务器截帧 | T02 |
| `source/CineGloss.Infrastructure/Storage/SqliteMediaServerRepository.cs` | 列出要下载的截帧、保存截帧文件名 | T02 |
| `source/CineGloss.Infrastructure/MediaServers/Http/MediaBrowserClient.cs` | 读 `Thumb` 标签；登录 403 报锁定 | T02 |
| `source/CineGloss.Presentation/MediaServers/ConnectServerViewModel.cs` | 锁定提示文字 | T02 |
| `source/CineGloss.App.Android/Pages/Settings/SettingsPage.cs` | 手机设置子页返回键 | T02 |
| `source/CineGloss.App.Android/Playback/Media3PlaybackEngine.cs` | `IPlaybackEngine` 实现 | T03 |
| `source/CineGloss.App.Android/Playback/PlaybackStats.cs` | 缓冲、掉帧、欠载、打开耗时 | T03 |
| `source/CineGloss.App.Android/Playback/PlayerHost.cs` | 持有当前播放器，跨 Activity | T03、T04 |
| `source/CineGloss.App.Android/Player/PlayerActivity.cs`、`Player/*.cs` | 播放页、画面比例、控制栏、方向 | T04 |
| `source/CineGloss.App.Android/Player/PausePolicy.cs` | 离开、音频焦点、耳机、熄屏 | T05 |
| `source/CineGloss.App.Android/Player/GestureLayer.cs` | `MotionEvent` 转 dp、执行手势结果 | T06 |
| `source/CineGloss.App.Android/Player/MeteredNetworkPrompt.cs` | 移动数据询问 | T07 |
| `scripts/android/New-A1Samples.ps1` | 生成 T08 用的样片 | T08 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 16 KB 对齐的 AAR 已发布、锁定并接入工程 | 无 | 构建脚本、锁定文件、Get-Deps、ci.yml、csproj、许可说明 |
| T02 | 默认音轨、手势分类、移动数据设置项；服务器截帧、账户锁定提示、设置返回键；Emby 补测 | 无 | Core、Presentation、Infrastructure 和测试中上表列出的文件，两端 `AppServices.cs`，`SettingsPage.cs` |
| T03 | Media3 引擎和播放器宿主 | T01、T02 | `Playback/` |
| T04 | 播放页 | T03 | `Player/`（除 T05～T07 的文件）、`TitleDetailPage` 回调、`AppServices.cs` |
| T05 | 暂停规则、续播、历史、写回进度、重连 | T04 | `Player/PausePolicy.cs`、`PlayerActivity.cs` 的接线 |
| T06 | 屏幕手势 | T02、T04 | `Player/GestureLayer.cs` |
| T07 | 移动数据询问和设置行 | T02、T04 | `Player/MeteredNetworkPrompt.cs`、设置媒体库组 |
| T08 | 样片和测试库、集成检查、用户检查、文档、PR | T01～T07 | 见 T08 |

## T01：16 KB 对齐的 FFmpeg 扩展

**目标与验收：** CI 编出只含 arm64-v8a、各 `LOAD` 段按 `0x4000` 对齐的 AAR；它作为预发布版本的附件发布；`deps.lock.json` 锁定其地址、大小和 SHA-256；`Get-Deps.ps1 -Purpose android` 下载并校验；安卓工程引用它，文件缺失时构建报错；CI 的安卓任务先下载再构建。

**依赖与已知事实：** 规格依据 A“FFmpeg 扩展的构建”“Media3 的 .NET 绑定写法”；[architecture-android.md](../../../architecture/architecture-android.md) 第 4.2 节。

**阅读入口：** `scripts/android/build-media3-ffmpeg.sh` 全文；`.github/workflows/android-ffmpeg.yml`；`scripts/Get-Deps.ps1`；`scripts/deps.lock.json` 的 `noto-sans-sc` 项；Windows csproj 的 `CheckFonts` 目标写法；`THIRD-PARTY-NOTICES.md` 第 2 节 libmpv 的写法。

**Files：**

- Modify：`scripts/android/build-media3-ffmpeg.sh`、`scripts/deps.lock.json`、`scripts/Get-Deps.ps1`、`.github/workflows/ci.yml`、`source/CineGloss.App.Android/CineGloss.App.Android.csproj`、`source/Directory.Packages.props`、`THIRD-PARTY-NOTICES.md`
- Test：工作流里的对齐检查；`Get-Deps.ps1 -Purpose android`；安卓构建
- 允许写入：上述文件。
- 禁止写入：`android-ffmpeg.yml` 以外的工作流（除 `ci.yml`）；发布流程。

**Interfaces：**

- Produces：锁定项 `name: "media3-ffmpeg"`、`version: "1.11.1-r<n>"`、`purpose: "android"`、`archive: "none"`、`license: "LGPL-2.1-or-later AND Apache-2.0"`；下载位置 `$(DepsDir)media3-ffmpeg\media3-decoder-ffmpeg-1.11.1.aar`。
- Consumes：不适用。

**失败与回滚：**

- 加了 `abiFilters` 后 Gradle 报错：去掉这一行，保留全部架构，检查改为只查 arm64-v8a 的库；T08 确认 APK 的 `lib/` 里只有 `arm64-v8a`。
- 对齐检查不通过：先确认 CMake 目标名（`CMakeLists.txt` 里 `add_library` 的名字）与追加的 `target_link_options` 一致，改正后重跑工作流；两次仍不通过时按第 3 类停下（16 KB 对齐是路线图验收项）。
- 发布后发现附件有误：`gh release delete <标签> --cleanup-tag --yes` 删除自己建的版本，改正后用下一个 `r<n>` 重新发布。

**结果：** 完成。CI 50957936818 通过 arm64-v8a 与 16 KB 对齐检查，AAR 发布为 deps-media3-ffmpeg-1.11.1-r1，依赖下载及错误哈希检查通过。提交 333087e、8335b3a。

### 实施步骤

- [x] **步骤 1：构建脚本**：在 `android.ndkVersion` 那一行之后再追加 `android.defaultConfig.ndk.abiFilters.add("arm64-v8a")`；向 `$module/src/main/jni/CMakeLists.txt` 末尾追加 `target_link_options(<目标名> PRIVATE "-Wl,-z,max-page-size=16384")`；在输出目录的检查段加：用 NDK 的 `llvm-readelf -lW` 读 `libffmpegJNI.so`，每个 `LOAD` 行的对齐列都是 `0x4000`，否则退出码 1；确认 AAR 里的 `jni/` 只有 `arm64-v8a`。
- [x] **步骤 2：在 CI 编译**：提交步骤 1，推送分支，等 `android-ffmpeg` 工作流完成（时间上限 60 分钟），`gh run download <run> -n media3-decoder-ffmpeg -D tmp/media3-ffmpeg`。
- [x] **步骤 3：发布**：按“执行授权”建预发布版本并上传五个文件；用 `gh release view <标签> --json assets` 确认五个附件都在、AAR 的大小与本地一致。
- [x] **步骤 4：锁定和下载**：`Get-Deps.ps1` 的 `ValidateSet` 加 `android`；`deps.lock.json` 加锁定项，`url` 是附件的下载地址，`size` 和 `sha256` 取本地文件；运行 `./scripts/Get-Deps.ps1 -Purpose android` 成功。
- [x] **步骤 5：工程和 CI**：`Directory.Packages.props` 登记 `Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1；csproj 加 `PackageReference` 和 `<AndroidLibrary Include="$(DepsDir)media3-ffmpeg/media3-decoder-ffmpeg-1.11.1.aar" Bind="false" />`，加一个构建前目标，文件不存在时报错 “Media3 FFmpeg extension missing; run scripts/Get-Deps.ps1 -Purpose android.”；`ci.yml` 的 `android` 任务在构建前运行 `pwsh ./scripts/Get-Deps.ps1 -Purpose android`。
- [x] **步骤 6：许可说明并提交**：`THIRD-PARTY-NOTICES.md` 在第 5 节之后加“安卓版”一节（原第 6 节顺延，核对仓库里指向这些标题的链接）：Media3（Apache-2.0）、Media3 FFmpeg 解码模块（Apache-2.0）及其中的 FFmpeg（LGPL 2.1 或更高版本，提交号，预发布版本的地址里有对应源码说明）、AndroidX 程序库（Apache-2.0）。不放进第 3 节的 NuGet 表格（那张表由 Windows 的组件核对检查）。安卓构建成功，`deps.lock.json` 的 `sha256` 改错一位时 `Get-Deps` 报校验失败（检查后改回）。

## T02：共享规则和 A1a 遗留修正

**目标与验收：** 默认音轨、手势分类、移动数据设置项、服务器截帧、账户锁定各有规则测试；Windows 相关测试不受影响。两台设备上 Jellyfin 的剧集行、继续观看、最近观看显示服务器剧照，设置子页返回键为 48 × 48 dp；Emby 在两台设备上登录、选库、同步和浏览（补 A1a 未验证项）。

**依赖与已知事实：** 规格依据 B 的“默认音轨”“手势分类”“移动数据”“服务器影片的截帧”“账户被锁定”“设置子页返回键”。A1a 的 `ui-parity.md` 和 `acceptance.md` 在 `docs/tasks/2026-12-20-a1a-server-library/`。

**阅读入口：** `source/CineGloss.Core/Playback/MediaTrack.cs`；`source/CineGloss.Core/Abstractions/AppSettings.cs`；`source/tests/CineGloss.Core.Tests/` 和 `source/tests/CineGloss.Presentation.Tests/Player/` 的现有测试写法；设置存储的 JSON 往返测试（Infrastructure 测试里 `JsonSettingsStore` 相关）；`source/CineGloss.Infrastructure/MediaServers/ServerImageCache.cs`、`MediaServerSyncService.cs`；`SqliteMediaServerRepository.ApplySync` 和 `SaveMedia`；`MediaBrowserClient.SendAsync`、`MapItem`；`source/tests/CineGloss.Infrastructure.Tests/MediaServers/` 下的 `SqliteMediaServerRepositoryTests`、`MediaServerClientTests`、`MediaServerSyncServiceTests`；`source/tests/CineGloss.Presentation.Tests/MediaServers/ConnectServerViewModelTests.cs`。

**Files：**

- Create：`source/CineGloss.Core/Playback/DefaultAudioTrack.cs`、`source/CineGloss.Presentation/Player/Touch/PlayerGestureClassifier.cs`、`source/CineGloss.Presentation/Player/Touch/PlayerGestureTypes.cs`、`source/tests/CineGloss.Core.Tests/Playback/DefaultAudioTrackTests.cs`、`source/tests/CineGloss.Presentation.Tests/Player/PlayerGestureClassifierTests.cs`
- Modify：`source/CineGloss.Core/Abstractions/AppSettings.cs`、`source/CineGloss.Core/Library/MediaItem.cs`；`source/CineGloss.Core/MediaServers/MediaServerTypes.cs`、`IMediaServerRepository.cs`；上表 T02 的 Infrastructure、Presentation 文件；`source/CineGloss.Infrastructure/Storage/SqliteMediaItemRepository.cs`、`source/CineGloss.Presentation/Library/HomeViewModel.cs`；`source/CineGloss.App.Android/AppServices.cs`、`source/CineGloss.App.Windows/AppServices.cs`（Windows 只改 `ServerImageCache` 的构造参数和最近观看的取图回调）；`source/CineGloss.App.Android/Pages/Settings/SettingsPage.cs`
- Test：上面两个新测试文件，加上 `SqliteMediaServerRepositoryTests`、`MediaServerClientTests`、`MediaServerSyncServiceTests`、`ConnectServerViewModelTests`、`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteMediaItemRepositoryTests.cs`、`source/tests/CineGloss.Presentation.Tests/Library/HomeViewModelTests.cs`
- 允许写入：上述文件；`docs/tasks/2026-12-20-a1b-playback/acceptance.md`（步骤 6 的结果）。
- 禁止写入：Windows 宿主的其余文件。

**Interfaces：**

- Produces：
  - `public static class DefaultAudioTrack { public static string? Choose(IReadOnlyList<MediaTrack> tracks); }`
  - `MediaServerSettings` 加 `public bool AskBeforeMeteredPlayback { get; init; } = true;`
  - 手势：

```csharp
public sealed record PlayerGestureOptions(double WidthDp, double HeightDp)
{
    public double DirectionLockDp { get; init; } = 14;
    public double EdgeXDp { get; init; } = 20;
    public double EdgeYDp { get; init; } = 48;
    public double DoubleTapSlopDp { get; init; } = 32;
    public long DoubleTapMs { get; init; } = 300;
    public long HoldMs { get; init; } = 500;
    public TimeSpan SeekPerWidth { get; init; } = TimeSpan.FromSeconds(90);
}

public enum PlayerGestureKind { SingleTap, DoubleTapLeft, DoubleTapCenter, DoubleTapRight,
    SeekDrag, BrightnessDrag, VolumeDrag, HoldStart, HoldEnd }

public sealed record PlayerGesture(PlayerGestureKind Kind, bool IsFinal)
{
    public TimeSpan SeekOffset { get; init; }   // SeekDrag：相对按下时的进度偏移
    public double LevelDelta { get; init; }     // Brightness/Volume：相对按下时的变化，-1～1
}

public sealed class PlayerGestureClassifier(PlayerGestureOptions options)
{
    public IReadOnlyList<PlayerGesture> Down(double x, double y, long timeMs);
    public IReadOnlyList<PlayerGesture> Move(double x, double y, long timeMs);
    public IReadOnlyList<PlayerGesture> Up(double x, double y, long timeMs);
    public IReadOnlyList<PlayerGesture> Cancel();
    public IReadOnlyList<PlayerGesture> Tick(long timeMs);   // 宿主每 50 ms 调一次：发出到期的单击和按住
    public void Resize(double widthDp, double heightDp);
}
```

  规则：边缘开始的触摸整段忽略；移动超过 14 dp 前不定方向，之后横向为进度、纵向按按下点在左半边或右半边为亮度或音量，方向不再改变；单击要等 300 ms 内没有第二次点才发出 `SingleTap`；第二次点在 300 ms 内、距离不超过 32 dp 时按第二次点的横坐标三等分发出双击，且不再发出单击；按住 500 ms 未移动发出 `HoldStart`，松手发出 `HoldEnd`，按住期间的移动不再改为拖动；拖动中每次 `Move` 发出 `IsFinal=false` 的结果，`Up` 发出 `IsFinal=true`；进度偏移 = 横向位移 ÷ 宽度 × 90 秒；亮度音量变化 = 向上位移 ÷ 高度。
- 截帧和锁定（名称以此为准，现有类型的其余成员不变）：
  - `ServerImageTags` 加 `public string? Thumb { get; init; }`；`MediaBrowserClient.MapItem` 从 `ImageTags["Thumb"]` 读。`SqliteMediaServerRepository.ImageSignature` 不包含它（作品图片的签名不变）。
  - `public sealed record ServerFrameImage(string MediaId, string ItemId, string ImageType, string Tag);`
  - `ServerSyncApplied` 末尾加参数 `IReadOnlyList<ServerFrameImage> FramesToFetch`。`ApplySync` 按规格依据 B“服务器影片的截帧”给每个写入的媒体条目算出应有的来源和文件名，存的 `frame_file` 不同时加进列表。
  - 新文件 `source/CineGloss.Infrastructure/MediaServers/ServerImageNames.cs`：`public static string Frame(string serverId, string itemId, string tag)`，作品图片的文件名也改由这里生成（`SafeSegment` 移到这里）；`ApplySync` 和 `ServerImageCache` 都用它。
  - `IMediaServerRepository` 加 `void SaveMediaFrame(string mediaId, string frameFile);`
  - `ServerImageCache(string postersDirectory, string framesDirectory, IMediaServerRepository repository)`；加 `Task SaveFramesAsync(IMediaServerClient client, ServerConnection connection, string serverId, IReadOnlyList<ServerFrameImage> frames, CancellationToken ct)`。单张下载失败只跳过这一张（`MediaServerException` 或 `IOException`），不让同步失败。`MediaServerSyncService` 在保存作品图片之后调用它。
  - `MediaServerError` 加 `LockedOut`；`MediaBrowserClient.SendAsync` 在 `operation == "login"` 且状态码为 403 时抛出它；`ConnectServerViewModel.ErrorText` 用规格依据 B 的原文。
- Consumes：不适用。

**失败与回滚：** 修复后重跑本任务检查。步骤 6 的 Emby 登录再次失败时，先看 Emby 日志里登录请求的结果（只看结果，不记录请求头）：是密码错误或锁定就请用户核对密码再试一次，仍失败记为未验证；是应用的问题就修复后重测。

**结果：** 双机首轮发现首页继续观看和最近观看仍按旧文件名取图，T02 补上读取媒体条目的截帧文件名并保留旧文件名回退；补修提交 `0137453`，双机 Jellyfin 截帧、返回键尺寸和 Emby 登录、同步、截帧均通过，详见[验收记录](../acceptance.md)。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `DefaultAudioTrackTests`：`Prefers_first_english_over_default_dub`（俄语标默认、英语 TrueHD、英语 AC3 → 第二条）；`Falls_back_to_default_then_first`（无英语时选标默认的；都没标时选第一条；没有音轨返回 `null`）；`Language_match_ignores_case`（`ENG`）。
  - `PlayerGestureClassifierTests`（画面 800×400 dp）：
    - `Edge_touch_is_left_to_system`：从 x=10 横滑 300 dp，不发出任何结果。
    - `Direction_locks_after_14dp`：先横移 15 dp 再纵移 200 dp，结果一直是 `SeekDrag`。
    - `Seek_full_width_is_90s`：横滑 400 dp 松手，最后一条 `SeekDrag` 的 `SeekOffset` 为 45 秒，`IsFinal` 为真。
    - `Left_vertical_is_brightness_right_is_volume`：x=200 向上 200 dp 为 `BrightnessDrag`、`LevelDelta`=0.5；x=600 为 `VolumeDrag`。
    - `Single_tap_waits_for_double_tap_window`：点一下，`Tick(299)` 无结果，`Tick(301)` 发出 `SingleTap`。
    - `Double_tap_thirds`：在 x=400 连点两次发出 `DoubleTapCenter` 且之后 `Tick` 不再发出单击；x=100 为左、x=700 为右。
    - `Hold_starts_and_ends`：按下不动，`Tick(500)` 发出 `HoldStart`，`Up` 发出 `HoldEnd`；按住后移动 50 dp 不发出拖动。
  - 设置：在已有的设置 JSON 往返测试里加一条断言，旧的设置文件（没有该字段）读出来 `AskBeforeMeteredPlayback` 为真。
  - `SqliteMediaServerRepositoryTests`：
    - `ApplySync_lists_frames_by_item_type`：一集有 `Primary` → 列出 `Primary`；电影有 `Thumb` 和 `Backdrop` → `Thumb`；电影只有 `Backdrop` → 第一张 `Backdrop`；什么都没有 → 不列出。
    - `ApplySync_skips_saved_frame_until_tag_changes`：`SaveMediaFrame` 存入应有的文件名后，同样的条目再同步不列出；标签改变后再次列出。
  - `MediaServerClientTests`：`Login_403_is_locked_out`（登录返回 403 → `LockedOut`；取媒体库返回 403 仍是原来的错误）；`Maps_thumb_tag`。
  - `MediaServerSyncServiceTests`：`Frame_download_failure_does_not_fail_sync`（一张截帧下载抛错，同步仍成功，其余截帧照常保存）。
  - `ConnectServerViewModelTests`：`Locked_out_shows_lockout_text`（密码错误文字为规格依据 B 的原文）。
- [x] **步骤 2：实现**：按 Interfaces；两端 `AppServices.cs` 传 `paths.FramesDirectory`；`SettingsPage.cs` 按规格依据 B 改返回键。
- [x] **步骤 3：运行测试并提交**：

```powershell
dotnet test --project source/tests/CineGloss.Core.Tests -c Release --filter "FullyQualifiedName~DefaultAudioTrack"
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Release --filter "FullyQualifiedName~PlayerGestureClassifier"
dotnet test --project source/tests/CineGloss.Infrastructure.Tests -c Release --filter "FullyQualifiedName~Settings|FullyQualifiedName~MediaServer"
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Release --filter "FullyQualifiedName~ConnectServer"
```

预期：全部通过。用系统 SDK 运行。

- [x] **步骤 4：两种构建**：安卓工具链下构建正式包和自检包，各用独立的 `--artifacts-path`（`tmp/a1b-release/official`、`tmp/a1b-release/selftest`）；Windows `dotnet build source/CineGloss.slnx -c Release` 成功。提交。
- [x] **步骤 5：截帧和返回键**（每台时间上限 15 分钟）：启动 A1a 的 `jellyfin-wizard` 实例（媒体库沿用 A1a 结束时的状态），两台 `adb reverse tcp:8096 tcp:8096`，覆盖安装自检包，下拉同步。用 `cg_seed=watch` 写入记录后截首页、《权力的游戏》详情滚动到剧集、最近观看：剧集行、继续观看、最近观看都显示服务器剧照，不是纯色占位。`uiautomator dump` 量手机设置子页返回键为 48 × 48 dp（允许差 1.5）。截完 `cg_seed=clear`。
- [x] **步骤 6：Emby 补测**（用户在场，约 10 分钟）：查防火墙规则“CineGloss test servers 8096”（要求已启用、入站、Block），查不到就跳过本步骤，记为未验证。停止 Jellyfin，启动 A1a 的 `emby` 实例。用户在每台设备的设置 → 媒体库 → 连接媒体服务器里输入 `http://localhost:8096`、`cgtest` 和密码，选全部媒体库；执行者不接触密码。下拉同步后截 Emby 的首页、剧集详情、设置 → 媒体库：两台服务器都列出，Emby 的剧集有截帧。结论写进 `acceptance.md` 的“Emby 补测”一行。停止 Emby，确认 8096 没有监听，再启动 Jellyfin 供后面使用。提交。

## T03：Media3 引擎和播放器宿主

**目标与验收：** `Media3PlaybackEngine` 实现 `IPlaybackEngine` 的播放部分：带认证头打开服务器影片、从指定位置开始、暂停、跳转、倍速、音量、选音轨、报告轨道和状态（含缓冲和读流失败）、视频尺寸和色彩；按默认音轨规则自动选轨；记录打开耗时和统计。字幕相关的三个方法在 A2 实现，A1 里什么都不做（不抛异常）。

**依赖与已知事实：** 规格依据 A“播放相关的共享类型”“Media3 的 .NET 绑定写法”；B“默认音轨”“播放器的生命周期”“网络慢和解码慢分开记录”；[architecture-android.md](../../../architecture/architecture-android.md) 第 4.3 节。

**阅读入口：** 试做的 `Media3Player.cs`；Windows 的 `source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs`（状态怎样合并、`Tracks` 怎样报告，只对照语义）。

**Files：**

- Create：`source/CineGloss.App.Android/Playback/Media3PlaybackEngine.cs`、`Playback/Media3Tracks.cs`（`Tracks` ↔ `MediaTrack` 换算，轨道 ID 为 `"<组序号>:<轨序号>"`）、`Playback/PlaybackStats.cs`、`Playback/PlayerHost.cs`、`SelfTest/LogcatMirrorAppLog.cs`
- Modify：`AppServices.cs`（`PlayerHost`；自检包里用 `LogcatMirrorAppLog` 包住 `FileAppLog`）
- Test：编译；上机在 T08
- 允许写入：上述文件。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T01 的 AAR；T02 的 `DefaultAudioTrack.Choose`。
- Produces：
  - `sealed class Media3PlaybackEngine(Context context, IUiDispatcher dispatcher, ITimerFactory timers, IAppLog log) : IPlaybackEngine`，另有 `void AttachSurface(Surface? surface)`、`event Action<int width, int height, float pixelRatio>? VideoSizeChanged`。
  - `sealed class PlayerHost { PlayerViewModel? Current; Media3PlaybackEngine? Engine; PlayerSession? Session; Task OpenAsync(PlayerSession session); Task CloseAsync(); }`（具体成员由实施者定，T04～T07 只通过它取当前播放器）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 正式包和自检包构建均为 0 警告、0 错误，播放和统计在 T08 双机检查，提交 3b4b363。

### 实施步骤

- [x] **步骤 1：创建和释放**：按试做写法建播放器；`ExtensionRendererModeOn`；`SetAudioAttributes(..., handleAudioFocus: false)`；`SetHandleAudioBecomingNoisy(true)`。`DisposeAsync` 先移除全部监听器，再 `Stop`、`Release`。
- [x] **步骤 2：打开**：`SetDefaultRequestProperties` 放 `IVideoSource.HttpHeaders`；`SetMediaItem(MediaItem.FromUri(PlaybackUri), startMs)`、`Prepare`、`PlayWhenReady=true`。第一次 `OnTracksChanged` 时算默认音轨，用 `TrackSelectionOverride` 选中（用户调用过 `SelectAudioTrack` 后不再自动选）。
- [x] **步骤 3：状态**：监听器事件和一个每 250 ms 的主线程计时器（只在播放时运行）合成 `PlaybackState` 推给订阅者：`Position`、`Duration`、`IsPaused`、`Speed`、`Volume`、`Tracks`、`SelectedAudioTrackId`、`IsLoaded`（`STATE_READY` 出现过）、`HasStarted`（首帧出现过）、`IsEnded`、`IsBuffering`（`STATE_BUFFERING`）、`StreamFailed`（`PlaybackException` 的错误码属于 `ERROR_CODE_IO_*`）、`Video`（宽高；色彩用 `ColorInfo` 的 `ColorSpace`、`ColorTransfer` 换算成 `bt.2020`/`pq`/`hlg` 等与 Windows 相同的字符串）。其他错误写 `playback.error`（错误码名）并作为 `StreamFailed` 以外的失败交给 `PlayerViewModel`（看它现有的处理方式）。
- [x] **步骤 4：统计**：按规格依据 B 写 `playback.open`（编码、分辨率、动态范围，不写地址）、`playback.first_frame`、`playback.stats`、`playback.decoders`。
- [x] **步骤 5：编译并提交**：两种构建都成功。

## T04：播放页

**目标与验收：** 从详情页（和首页继续观看）点播放打开 `PlayerActivity`；横屏画面居中不拉伸、隐藏系统栏、底部悬浮控制栏；竖屏上半是画面、下面是 A1 的控件；全屏按钮切换方向；旋转和尺寸变化不重建播放器；退出时释放。

**依赖与已知事实：** 规格依据 B 的“播放器的生命周期”“画面比例”“方向”“A1 的播放页内容”；UX-AND-12～UX-AND-14；原型“播放”场景（`drawPlay` 等函数）；[architecture-android.md](../../../architecture/architecture-android.md) 第 5 节。

**阅读入口：** `PlaybackLauncher`；`PlayerViewModel` 的公开属性和命令（进度、播放暂停、倍速、音轨列表 `AudioTracks`、`SelectAudioTrack`、提示）；A1a 的 `TitleDetailPage` 回调和 `HomePage` 的继续观看卡片。

**Files：**

- Create：`Player/PlayerActivity.cs`、`Player/VideoSurfaceLayout.cs`（按比例算尺寸）、`Player/LandscapeControls.cs`、`Player/PortraitControls.cs`、`Player/OrientationController.cs`、`Ui/Controls/PlaybackControls.cs`、`ui-parity.md`
- Modify：`AppServices.cs`（`PlaybackLauncher`、视频源工厂、播放入口和提示）、`Shell/PageHost.cs`（首页、详情和最近观看的共用回调）、`Home/MainActivity.cs`（自检入口）、`Pages/Detail/TitleDetailPage.cs`、`Pages/Home/HomePage.cs`、`Pages/Recent/RecentPage.cs`（统一交由播放入口处理不可用文件和登录失效）
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T03 `PlayerHost`、`Media3PlaybackEngine.AttachSurface`、`VideoSizeChanged`。
- Produces：`PlayerActivity` 的意图参数 `media_path`、`from_start`；`PlayerActivity` 上供 T05～T07 挂接的生命周期钩子（由实施者定）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 正式包和自检包均为 0 警告、0 错误；共用播放回调和自检参数在宿主入口接入，最近观看沿用共用回调，进度和按键用共用控件实现，提交 457f479。

### 实施步骤

- [x] **步骤 1：Activity 和画面**：无标题栏主题；横屏用 `WindowInsetsController.Hide(SystemBars)`，行为 `BehaviorShowTransientBarsBySwipe`；`SurfaceView` 回调接 `AttachSurface`；`VideoSurfaceLayout` 按规格依据 B 算尺寸。
- [x] **步骤 2：控件**：先从原型 `<style>` 和 `drawPlay` 取出播放页每个控件的大小、间距、字号、颜色和图标，写成 `docs/tasks/2026-12-20-a1b-playback/ui-parity.md` 的“目标”一栏，再照着写。横屏和竖屏两套控件按规格依据 B 的 A1 范围；全部用 `Ui/Controls`；倍速 0.75、1、1.25、1.5（原型）；音轨菜单列出 `AudioTracks`。
- [x] **步骤 3：方向**：`OrientationController` 按规格依据 B。
- [x] **步骤 4：打开和退出**：首页、详情和最近观看共用的回调用 `PlaybackLauncher.Prepare`，成功时由 `PlayerHost.OpenAsync` 打开再启动 `PlayerActivity`；返回时 `PlayerHost.CloseAsync` 后结束 Activity。自检入口 `cg_play`、`cg_episode`、`cg_audio`。
- [x] **步骤 5：编译并提交**：两种构建都成功。

## T05：暂停规则、续播、历史、写回进度、重连

**目标与验收：** 锁屏、切到别的应用、来电（音频焦点）、耳机断开时暂停，回来停在原处并显示控制栏，不自动播放；播放时不熄屏；断点续播、观看历史、把进度写回服务器；断网时进入重连流程（UX-SRC-22）。

**依赖与已知事实：** 规格依据 B“暂停”；规格依据 A 里 `WatchProgressTracker`、`ServerReconnectMonitor` 和 Windows 的接法；PLY-10、PLY-11、UX-SRC-24。

**Files：**

- Create：`Player/PausePolicy.cs`
- Modify：`Player/PlayerActivity.cs`、`Playback/PlayerHost.cs`（进度、重连及写回提示）、`Playback/Media3PlaybackEngine.cs`（中断后的播放开关）、`AppServices.cs`（装配历史和进度服务）、`Home/MainActivity.cs`（从播放器返回媒体库设置）
- Test：编译
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：** Consumes T03、T04；Produces 不适用。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 正式包和自检包均为 0 警告、0 错误；引擎拦住离开页面或失去焦点后的恢复播放，宿主装配进度和重连服务，主页面承接重新登录入口，提交 3909f7e。

### 实施步骤

- [x] **步骤 1：`PausePolicy`**：`OnStop` 暂停；音频焦点请求和放弃（开始播放时请求，退出时放弃），失去焦点一律暂停；`KeepScreenOn` 随播放状态切换。回到 `OnStart` 时显示控制栏。
- [x] **步骤 2：进度和重连**：按 Windows 的接法组装；退出播放页时 `tracker` 写最后位置并通知服务器停止播放。
- [x] **步骤 3：编译并提交**：两种构建都成功。

## T06：屏幕手势

**目标与验收：** UX-AND-23、UX-AND-25～UX-AND-29 和第 4 节节末规则在播放页生效；竖屏只在画面区域内有效。

**依赖与已知事实：** T02 的 `PlayerGestureClassifier`；规格依据 B“亮度和音量”；`PlayerViewModel.TemporarySpeedToast`。

**Files：**

- Create：`Player/GestureLayer.cs`（覆盖在画面上的透明 View：`MotionEvent` 的像素坐标除以 `DisplayMetrics.Density` 交给分类器；每 50 ms 调 `Tick`；把结果转成播放命令、窗口亮度、系统音量、2 倍速；拖动进度时显示目标时间和差值，松手才 `Seek`）、`Player/LevelIndicator.cs`
- Modify：`Player/PlayerActivity.cs`
- Test：编译；手感由用户检查
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目。

**Interfaces：** Consumes T02、T04；Produces 不适用。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 正式包和自检包均为 0 警告、0 错误，手势手感和位置跳转留待 T08 双机检查，提交 0165f68。

### 实施步骤

- [x] **步骤 1：接线**：`SingleTap` 显示或隐藏控制栏；`DoubleTapCenter` 播放或暂停；`DoubleTapLeft`/`Right` 暂不处理；`SeekDrag` 显示目标时间和差值，`IsFinal` 时跳转；`BrightnessDrag`、`VolumeDrag` 改亮度和音量；`HoldStart` 设 2 倍速并显示 `TemporarySpeedToast`，`HoldEnd` 恢复原倍速。画面尺寸变化时调用 `Resize`。退出播放页时亮度设回 `-1`。
- [x] **步骤 2：编译并提交**：两种构建都成功。

## T07：移动数据询问和设置行

**目标与验收：** 按规格依据 B“移动数据”询问；“不再询问”和设置行生效。

**Files：**

- Create：`Player/MeteredNetworkPrompt.cs`
- Modify：`AppServices.cs`（打开前询问）、`Pages/Settings/MediaSettingsSection.cs`（设置行）、`Pages/Settings/SettingsPage.cs`（传入设置服务）、`Ui/Controls/OverlayControls.cs`（对话框复选框）
- Test：编译；在 T08 由用户在手机上检查
- 允许写入：上述文件和执行授权允许的安卓宿主接线。
- 禁止写入：共享项目（设置属性已在 T02 加好）。

**Interfaces：** Consumes T02 的 `AskBeforeMeteredPlayback`、T04；Produces 不适用。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 正式包和自检包均为 0 警告、0 错误；共用对话框加入复选框，设置页传入同一设置服务，移动数据实测留待 T08，提交 245c8f9。

### 实施步骤

- [x] **步骤 1：询问框**：用 `Ui/Controls.Dialog`，文字和按钮同 UX-AND-11；勾选“不再询问”后点“播放”时把设置改为假。
- [x] **步骤 2：设置行**：值在“每次询问”“直接播放”之间切换。
- [x] **步骤 3：编译并提交**：两种构建都成功。

## T08：样片和测试库、集成检查、用户检查、文档登记、PR

**目标与验收：** 在最新 `main` 之上，Windows 构建和测试通过；两台设备上播放两台服务器上的 4K HDR 影片，默认选英语音轨；TrueHD、DTS 能出声，掉帧不比 E-AC3 多，网络和解码分开记录；APK 的原生库通过 16 KB 对齐检查；记录服务器 4K 影片的打开耗时；连续旋转 5 次、解锁 5 次不重建播放器；暂停规则、续播、写回进度成立；用户确认画面、声音、手势和移动数据询问；文档登记完成，开一个 PR。

### 实施步骤

- [x] **步骤 1：变基并全量检查**：变基到 `origin/main`；`dotnet build source/CineGloss.slnx -c Release`、`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓工具链下构建正式包和自检包，各用独立的 `--artifacts-path`（如 `tmp/a1b-release/official`、`tmp/a1b-release/selftest`；共用中间目录会让正式包启动即崩溃）；用 `unzip -l` 确认 APK 的 `lib/` 只有 `arm64-v8a`，用 `llvm-readelf -lW`（工具链里 NDK 没装时，用 `E:\tools\cinegloss-android\android-sdk` 里任一 `llvm-readelf`；都没有时用 `zipalign -c -P 16 -v 4 <apk>`）确认 APK 里每个 `.so` 的 `LOAD` 对齐不小于 `0x4000`。
- [x] **步骤 2：样片**（时间上限 15 分钟）：新建 `scripts/android/New-A1Samples.ps1`（参照 `scripts/New-DecodeSamples.ps1` 找 FFmpeg 的写法；参数 `-OutDir`，必须在 `E:\watch\tmp\` 之下），生成 60 秒的样片，每个放进以片名命名的文件夹：
  - `CineGloss Sample EAC3 (2026)`：1920×1080 H.264 + E-AC3 5.1（英语，标默认）。
  - `CineGloss Sample DTS (2026)`：同一画面 + DTS 5.1（`-c:a dca -strict -2`，英语）。
  - `CineGloss Sample TrueHD (2026)`：同一画面 + TrueHD 5.1（`-c:a truehd -strict -2`，英语）。
  - `CineGloss Sample Dub (2026)`：同一画面，音轨 1 俄语 AC3 5.1 标默认、音轨 2 英语 AC3 5.1 不标默认，标题分别为 `Dub`、`Original`。
  - `CineGloss Sample Scope (2026)`：1920×804（2.39:1）H.264 + AAC 立体声。
  - `CineGloss Sample Academy (2026)`：1440×1080（4:3）H.264 + AAC 立体声。
  - `CineGloss Sample HDR10 (2026)`：3840×2160、24 fps、60 秒，HEVC Main 10（`hvc1`），BT.2020、PQ（`smpte2084`），带 HDR10 静态元数据，AAC 立体声；生成后用 `ffprobe` 确认 `color_transfer=smpte2084`。
  - 另把 DTS-HD MA 公开样片下载为 `CineGloss Sample DTSHDMA (2026)\…m2ts` 并核对 MD5。
  输出到 `E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\`。用户做了“开始前”第 4 项时，在同一目录建文件夹链接 `Mad Max Fury Road (2015)` → `D:\迅雷云盘\Mad Max Fury Road (2015)`。在 `…\servers\a1-emby-shows\` 建文件夹链接 `Game of Thrones (2011)` → 第七季文件夹。
- [x] **步骤 3：测试库**（用户在场；每台服务器时间上限 20 分钟）：Jellyfin 由执行者改，不需要登录：
  1. 确认 Jellyfin 已停止，把 `jellyfin-wizard/root` 备份到 `tmp/a1a-servers/backup-a1b/`。
  2. 在 `root/default/电影` 和 `root/default/剧集测试库` 里，把 `options.xml` 的 `ui-media\Movies`、`ui-media\Shows` 路径分别换成 `…\servers\a1-movies`、`…\servers\a1-emby-shows`，两个 `ui-*.mblink`（内容就是路径，UTF-8 无 BOM）同样换掉。换掉是为了避免同名的合成样片与真实片源合并。
  3. 新建 `jellyfin-wizard/config/ScheduledTasks/7738148f-fcd0-7979-c7ce-b148e06b3aed.js`，内容 `[{"Type":"StartupTrigger"}]`，启动 Jellyfin 后会自动扫描；日志出现“扫描媒体库 Completed”后删除这个文件。

  然后停止 Jellyfin，核对防火墙规则后启动 Emby，请用户新建剧集库“A1 Shows”（路径 `…\servers\a1-emby-shows`，关闭章节图和进度条预览图）并扫描；完成后切回 Jellyfin。两台设备覆盖安装自检包（不清数据），`adb reverse tcp:8096 tcp:8096`。A1a 的登录仍有效，Jellyfin 沿用原来两个库，不用重新勾选；Emby 的新库由用户在设置 → 媒体库 → 选择媒体库里勾上，没登录过时由用户登录。轮流启动时另一台显示离线，属正常。没有防火墙规则时跳过 Emby 的全部检查，记为未验证。
- [x] **步骤 4：音轨和选轨**（每台时间上限 20 分钟，每个样片播 60 秒）：用 `cg_play` 依次播放 EAC3、DTS、TrueHD、Dub、DTSHDMA 样片，读 `CGLOG` 里的 `playback.decoders`、`playback.stats`；判据：DTS、TrueHD 的音频解码器是 FFmpeg（`ffmpeg` 开头），声道数与样片一致；DTS、TrueHD 的 `dropped` 不超过 EAC3 的 `dropped` 加 5；Dub 样片和 S07E04 自动选中英语音轨；`cg_audio=0` 打开 Dub 后保持俄语（手动选择不被改）。DTSHDMA 只记录结果。
- [x] **步骤 5：4K 和打开耗时**（每台时间上限 30 分钟）：
  - Jellyfin S07E04 播 5 分钟，Emby 上同一集播 3 分钟：`HasStarted`，视频解码器为硬件解码，`playback.stats` 记录。它是杜比视界 Profile 5，设备不支持时颜色可能偏绿偏紫；数据空间、解码器名和颜色是否正常只如实记录，不作为通过判据。
  - HDR10 样片播完一遍：`dumpsys SurfaceFlinger` 里视频层的数据空间为 PQ（同 A0 的判据）。
  - 打开耗时：S07E04 从详情页的播放路径打开 3 次（每次先退出），取 `playback.first_frame` 的中位数，两台分别记录（NFR-02 的 2 秒针对本机文件，这里只记录）。
  - 麦克斯实片（有链接时）每台播 10 分钟：自动选中英语 TrueHD；按规格依据 B 判断缓冲来自网络还是解码，两类都如实写进验收；没有链接时写“实片未验证，原因：用户未移动文件”。
- [x] **步骤 6：生命周期**（每台时间上限 15 分钟）：
  - 播放中用 `settings put system accelerometer_rotation 0` 和 `user_rotation 0/1` 连续切换 5 次横竖屏，`playback.open` 只出现 1 次，`PlayerActivity` 的创建日志只出现 1 次；结束后恢复自动旋转。
  - Scope、Academy 样片横屏和竖屏各截一张图：画面比例正确，不被系统栏遮挡。
  - 播放中 `input keyevent KEYCODE_POWER` 锁屏，日志显示暂停；`KEYCODE_WAKEUP` 点亮，设备无锁屏密码时 `wm dismiss-keyguard` 解锁，否则由用户解锁；K70 上重复 5 次，`playback.open` 不增加。
  - 播放 2 分钟后退出，再从详情页播放：从上次位置开始；自检包用已登录的连接读服务器上该集的观看位置并写进 `CGSELFTEST`（只写秒数），与退出位置相差不超过 10 秒。
  - 界面对照：横屏、竖屏播放页和移动数据询问框，每张与 `tmp/android-ref/` 的参考图左右拼图，打开看过后在 `ui-parity.md` 逐项写“一致”“已改并复核”或“不适用（原因）”；尺寸用 `uiautomator dump` 换算成 dp，允许差 1.5。每项最多改两轮。

  **结果：** 双机旋转 5 次未增加 `playback.open` 或 `player.activity_created`；锁屏事件均记录 `playback.pause reason=background`，唤醒后仍在播放页；Scope、Academy 横竖屏截图与移动数据提示截图均核对通过，拼图对照已写入 `ui-parity.md`（10 项全一致）。Emby 写回位置已验证为 217.605 秒，Jellyfin 5 分钟播放进度和停止事件均返回 204；从详情页断点续播和 K70 锁屏解锁 5 次观感并入步骤 7 用户检查。
- [x] **步骤 7：用户检查**（用户在场，约 60 分钟）：两台装正式包。执行者把结果写进 `acceptance.md`：
  1. 4K HDR 画面的明暗和颜色正常；E-AC3、DTS、TrueHD 都能听到声音；麦克斯（有链接时）原声是英语。
  2. 横屏控制栏、竖屏布局、全屏按钮、系统锁定旋转时的表现符合 UX-AND-12～UX-AND-14。
  3. 锁屏后解锁（K70 5 次）：不闪黑、不重新加载，停在原处、显示控制栏。
  4. 切到别的应用再回来、来电（或语音消息）、拔掉或断开耳机：都暂停，回来不自动播放；下拉通知栏不暂停；播放时屏幕不熄。
  5. 手势：单击、双击中间、左右滑调进度（看目标时间和差值）、左边上下滑亮度、右边上下滑音量、按住 2 倍速；从屏幕边缘滑动是系统返回，不触发进度；两台设备的手感都合适。
  6. 手机关掉 Wi-Fi、打开移动数据（USB 仍连着电脑）：打开服务器影片时询问，大小正确；“不再询问”后直接播放；设置里改回“每次询问”后又会询问；打开 Wi-Fi 后不询问（AND-07 的播放部分）。
- [x] **步骤 8：文档登记**：
  - `docs/tasks/2026-12-20-a1b-playback/acceptance.md`：各项结论、打开耗时、网络和解码的分开结论、未验证项。
  - [architecture-android.md](../../../architecture/architecture-android.md)：第 4.2 节写入 AAR 的发布标签、SHA-256 和对齐结论，删去“目标规则，尚未实现”；第 4.3 节默认音轨一条、第 5 节、第 6 节手势分类一条删去该标注；第 6.1 节的 DTS-HD MA 掉帧若仍存在，保留在 status 的未完成里。
  - [architecture-release.md](../../../architecture/architecture-release.md) 第 2 节加一条：安卓的 FFmpeg 扩展由预发布版本提供，按锁定文件下载。
  - [architecture-sources-sync.md](../../../architecture/architecture-sources-sync.md) 第 1.3 节加“服务器影片的截帧”一条（规格依据 B 原文的规则）；[product-design-sources.md](../../../product-design/product-design-sources.md) UX-SRC-05 加锁定时的提示原文。
  - `docs/tasks/2026-12-20-a1a-server-library/ui-parity.md` 不改（任务记录完成后不再修改）；A1a 遗留项的结论写在本计划的 `acceptance.md`。
  - [product-design-android.md](../../../product-design/product-design-android.md) UX-AND-11 补“大小未知时只写‘正在使用移动数据。’”；本计划实现的规则删去“尚未实现”的说法。
  - `docs/status.md`：A1 完成情况、未验证项（例如麦克斯实片、HDR 主观观感）、下一步 A2；“未完成”里删去“JNI 16 KB 对齐待验证”。
- [x] **步骤 9：交付**：提交并推送，开 PR（描述不署名 AI），CI 两端通过；PR 显示冲突时再变基一次并重跑步骤 1。停止自己启动的服务器；两个测试库和文件夹链接保留，在 `acceptance.md` 里写明位置。告诉用户执行目录，合并后可用 `git worktree remove E:\watch\tmp\worktrees\android-a1b` 删除。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续；只有“执行授权”节列出的三类情况才停下。T01 步骤 2 等 CI 时先做 T02。T02 步骤 6 需要用户在场，执行者提前告诉用户。T08 步骤 7 需要用户在场，执行者提前告诉用户大约开始时间；用户不在时先完成步骤 8 中不依赖用户检查的部分。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选（一次只改一处），每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（执行目录、预发布版本是否已建、设备上装的包、哪台服务器在运行），已完成的跳过，从第一个未勾选步骤继续。原项目根下找不到本计划时，到 `git worktree list` 里 `a1b/playback` 的执行目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：全部任务在独立执行目录的一个任务分支上实施，原目录不切换分支、不暂存、不提交。每完成一个任务提交一次；全部完成后开一个 PR。
  - 开始执行：`git fetch`，从 `origin/main` 在 `E:\watch\tmp\worktrees\android-a1b` 建 worktree 和分支 `a1b/playback`，填基线短 SHA；核对“开始前用户要做的事”第 1 项；准备不入库输入。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于 `a1b/playback`、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 公共文件（`docs/status.md`、规格文档的更新日期行）只在 T08 变基之后改一次。T01 的推送是为了触发 CI 编译扩展，不开 PR。
  - 提交信息用英文，写明任务编号，不加 `Co-Authored-By` 或 “Generated with” 之类的行。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次。
  - 已推送后再次变基时，只对本任务分支用 `git push --force-with-lease`。
- 并行现场预案：

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `a1b/playback-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T08 开头变基一次；交付时 PR 显示冲突就再变基一次并重跑步骤 1 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
  | 预发布标签已存在 | 不改动已有版本，改用下一个 `r<n>` |
  | 8096 端口被别的进程占用 | 查是不是另一台测试服务器忘了停（`media-server` worktree 的 `*.pid`），是就停掉它；不是就按第 3 类停下 |
  | 设备有锁屏密码，`wm dismiss-keyguard` 解不开 | 解锁由用户在步骤 7 里做，步骤 6 的解锁 5 次并入用户检查第 3 项 |
