# 安卓试做实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 用一个一次性的 .NET for Android 试做应用，在红米 K70 和小米平板 5 上验证：复用的 C# 代码能在安卓上运行（S1），C# 能稳定接上 libmpv（S2）或 Media3（S3）的播放画面，字幕层能叠在画面上点词查词（S4），并量出 APK 大小、启动时间和内存（S5）；最后按设计第 5 节写出路线判定，交用户确认。

**架构：** 试做宿主 `source/CineGloss.App.Android.Spike/`（`net10.0-android`，包名 `com.cinegloss.spike`）引用 Core、Infrastructure、Presentation，不改这三个项目。一个 Activity：`FrameLayout` 里依次是 `SurfaceView`（视频）、`SubtitleOverlayView`（字幕和查词卡）、一行调试文字。三种播放实现共用接口 `ISpikePlayer`：`MpvDirectPlayer`（自写最小 libmpv 绑定，按 mpv-android 的顺序挂接和卸下画面）、`MpvEnginePlayer`（直接用 Infrastructure 的 `MpvPlaybackEngine`，画面销毁时整体重建）、`Media3Player`（.NET Media3 绑定）。电脑通过 `adb` 广播发命令、读 logcat 里的 `CGSPIKE` 行；片源由本机 Jellyfin 经 `adb reverse` 提供，不走局域网。

**技术栈：** .NET SDK 10.0.404（仓库 `global.json`，`latestPatch`）+ `android` 工作负载，装在 E 盘的私有 SDK 副本里；Microsoft OpenJDK 21（.NET for Android 文档推荐版本）；Android SDK API 36；libmpv 取自 mpv-android 发布 `2026-09-17` 的 `app-default-arm64-v8a-release.apk`；`Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1（目标 `net10.0-android36.0`）；Jellyfin 12.4.0 Windows 免安装版。

**规格：** `E:\watch\docs\tasks\2026-12-14-android-spike\design.md`（以下简称“设计”）第 2～7 节；执行开始后以执行目录下同一相对路径为准。本计划“规格依据”只记录规划时核实的事实和对设计的细化。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。全部任务依赖同一组两台设备和同一个试做应用，不能并行。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-spike`（原项目根下已被 Git 忽略的 `tmp/`，与项目里其他 worktree 同处）

**任务分支与基线：** `spike/android`；基线：863be5d。交付文档另用分支 `docs/android-spike`（T07）。

**本计划：** `E:\watch\docs\tasks\2026-12-14-android-spike\plan\plan.md`；执行开始后以执行目录下同一相对路径的文件为准

**创建时间：** 2026-12-14 00:30（UTC+08:00）

**计划状态：** 文档已交付，待补测与用户确认（2026-12-14，T07 `3075aec`）

## 开始前用户要做的事

执行者在 T02 检查这些条件，不满足时按“执行授权”第 3 类停下，告诉用户缺哪一项。

1. 两台设备：设置 → 我的设备 → 全部参数 → 连点“OS 版本”打开开发者选项；在开发者选项里打开“USB 调试”和“USB 安装”。“USB 调试（安全设置）”可选：打开后锁屏测试可以自动做，不开则锁屏测试改由用户手动做（T04 步骤 6）。
2. 两台设备用 USB 线接到这台电脑，屏幕上“允许 USB 调试”的弹窗点允许（可勾“始终允许”）。
3. 测试期间两台设备保持亮屏、解锁，音量调到能听见。

## 规格依据

设计已写清的目标、判定规则和不做的事不在这里重复。

### A. 规划时核实的事实（2026-12-14）

- **本机工具**：系统 .NET SDK 只有 `C:\Program Files\dotnet` 下的 10.0.404，没有任何工作负载；C 盘只剩约 5.4 GB，E 盘约 51.6 GB，D 盘约 67.5 GB。没有 Android SDK、`adb`。`JAVA_HOME=D:\java_jdk`，是 JDK 26，不在 .NET for Android 推荐范围内，本计划不用它，也不改这个环境变量。`gh` 可用。
- **工作负载装在哪**：工作负载装进运行 `dotnet` 的那个 SDK 目录。为不往 C 盘装东西，用官方 `dotnet-install.ps1` 在 `E:\tools\cinegloss-android\dotnet` 另装一份 10.0.404，只在执行用的 PowerShell 进程里把它放到 `PATH` 前面（见全局约束“工具链环境”）。
- **Android 依赖**：.NET for Android 的 `InstallAndroidDependencies` 目标可把 Android SDK 和 JDK 装到指定目录：`dotnet build -t:InstallAndroidDependencies -f net10.0-android -p:AndroidSdkDirectory=<目录> -p:JavaSdkDirectory=<目录> -p:AcceptAndroidSDKLicenses=True`（dotnet/android 仓库 `Documentation/docs-mobile/getting-started/installation/dependencies.md`）。
- **libmpv**：mpv-android 发布 `2026-09-17` 有 `app-default-arm64-v8a-release.apk`（34.3 MB）。它的 FFmpeg 以共享库构建（`--enable-shared --enable-gpl --enable-version3`），所以 `av_jni_set_java_vm` 在 `libavcodec.so` 里导出。这份构建是 GPLv3，只用于试做、不分发。备选：media-kit `libmpv-android-video-build` 的 `v1.1.11` `default-arm64-v8a.jar`（5.7 MB，FFmpeg 可能静态链接，导出情况未知）。
- **mpv-android 的初始化和挂接顺序**（`app/src/main/jni/main.cpp`、`render.cpp`、`BaseMPVView.kt`）：
  - 创建 mpv 前：`av_jni_set_java_vm(JavaVM*, NULL)`；`av_jni_set_android_app_ctx(<应用 Context 的全局引用>, NULL)`。
  - 初始化前：`vo` 设为要用的输出，`force-window=no`，`idle=once`；`gpu` 输出另设 `gpu-context=android`、`opengl-es=yes`。
  - 画面创建：对 `Surface` 建 JNI 全局引用，`mpv_set_option(handle, "wid", MPV_FORMAT_INT64, &ref)`；`force-window=yes`；属性 `vo` 设回要用的输出。
  - 画面尺寸变化：属性 `android-surface-size=<宽>x<高>`。
  - 画面销毁：属性 `vo=null`，`force-window=no`，然后 `wid` 设 0，最后删除全局引用。顺序不能反。
- **.NET 侧**：`Java.Interop.JniEnvironment.Runtime.InvocationPointer` 就是 `JavaVM*`（java-interop 仓库 `JniRuntime.cs`）；`Android.Runtime.JNIEnv.NewGlobalRef(IntPtr)` / `DeleteGlobalRef(IntPtr)` 管理全局引用；`Surface.Handle`、`Application.Context.Handle` 是对应的 JNI 引用。
- **现有 C# 接口**（只引用，不修改）：
  - `MpvNative` 用 `LibraryImport("libmpv-2")`；安卓上的文件名是 `libmpv.so`，由宿主用 `NativeLibrary.SetDllImportResolver(typeof(MpvPlaybackEngine).Assembly, …)` 把 `libmpv-2` 映射过去。
  - `MpvPlaybackEngine(IEnumerable<KeyValuePair<string,string>> options, Action<string,string>? mpvLog = null, string mpvLogLevel = "warn")`：选项在 `mpv_initialize` 前设置；公开 `OpenAsync(IVideoSource, TimeSpan?, CancellationToken)`、`Seek`、`SetPaused`、`GetPropertyString(string)`、`State`、`DisposeAsync`。没有公开的设属性方法，所以运行中无法改 `vo` 和 `wid`。
  - `IVideoSource { string PlaybackUri; IReadOnlyList<KeyValuePair<string,string>> HttpHeaders; ValueTask<Stream> OpenReadAsync(CancellationToken); VideoIdentity Identity }`；`VideoIdentity(string Path, long Size, DateTimeOffset LastWriteTimeUtc)`。
  - `HttpRangeStream(HttpMessageInvoker http, Uri uri, IReadOnlyList<KeyValuePair<string,string>> headers, long length, int blockSize = 1 << 20, int cachedBlocks = 16, CancellationToken lifetime = default)`。
  - `EmbeddedSubtitleReader.FromExtension(string)`、`ListAsync(Func<CancellationToken, ValueTask<Stream>> open, EmbeddedContainer, CancellationToken)`、`ReadAsync(open, EmbeddedContainer, IReadOnlyCollection<string> trackIds, IProgress<double>?, CancellationToken)` → `SubtitleReadResult(Cues, Failures, Method)`。
  - `SourceHash.Compute(IReadOnlyList<Cue>)`；`Cue(int Index, TimeSpan Start, TimeSpan End, string Text, string? RawAss)`；`CueText.Segment(string)` → `TextSegment(Text, Kind)`，`Kind` 为 `Word`、`Other`、`LineBreak`。
  - `SqliteLexiconStore.TryOpen(string path, IAppLog log)`；`new StoreLexicon(ILexiconStore)`；`ILexicon.Lookup(string)` → `LookupResult(Entry, Surface, InflectedFrom, OwnSenses)`，`Entry` 为 `WordEntry(Word, Headword, PhoneticsUk, PhoneticsUs, Senses, Tags, …)`；`IAppLog.Write(string eventName, string fields)`。
- **构建约定**：`source/Directory.Build.props` 开了 `TreatWarningsAsErrors`，依赖目录取环境变量 `CINEGLOSS_DEPS_DIR`，否则 `<仓库>\tmp\deps\`；`source/Directory.Packages.props` 开了集中版本管理。`E:\watch\tmp\deps\dict\dict.db` 存在（52.6 MB）。CI 只构建 `source/CineGloss.slnx`。
- **片源**：`D:\迅雷云盘\【高清剧集网发布 www.BTHDTV.com】权力的游戏.第六季[HDR+杜比视界双版本][全10集][国英多音轨+简繁英字幕].2160p.Max.WEB-DL.DDP.5.1.Atmos.DoVi.HDR.H.265-BlackTV\`，用其中 `Game.of.Thrones.S06E03.Oathbreaker…mkv`（4K HEVC，杜比视界 + HDR10，E-AC3 5.1 Atmos，中英多音轨，内封简繁英字幕）。只读，不复制。设计里写的第五季目录已不在本机，改用第六季（上次参考译文试做同样如此）。
- **Jellyfin**：上次任务的免安装程序还在 `E:\watch\tmp\worktrees\media-server\tmp\servers\jellyfin\jellyfin\`（12.4.0）。那个 worktree 随时可能被清理，T03 有下载预案。
- **合成样片**：`E:\watch\tmp\samples\` 下有 `sample.mkv`（带样式的 ASS 轨）、`hdr10.mkv`、`sample.mp4`；由 `scripts/New-TestSamples.ps1` 生成。

### B. 对设计的细化

- **片源怎么到设备**：`adb reverse tcp:8096 tcp:8096` 让设备上的 `http://127.0.0.1:8096` 经 USB 连到电脑的 Jellyfin，不需要局域网，也不改防火墙。合成样片 `adb push` 到应用专属目录 `/sdcard/Android/data/com.cinegloss.spike/files/samples/`，不需要存储权限。
- **设备上的操作不注入按键**：小米系统要另开“USB 调试（安全设置）”才允许 `input`。切后台用 `am start` 发 HOME 意图，转屏由应用自己设 `RequestedOrientation`，点词由应用自己派发触摸事件；只有锁屏要用 `input keyevent`，做不了时改由用户手动做 5 次。
- **“卡住超过 1 天”**改为：每项列出备选做法，备选都试过仍不行就记“不通过”和证据，转去下一项。
- **流畅度的线**：5 分钟内丢帧不超过总帧数的 1%（23.976 fps 时不超过 72 帧）。拿不到丢帧计数时（`mediacodec_embed` 下 mpv 不经手画面），改看 `estimated-vf-fps` 不低于 23，并写进用户检查。
- **MpvEnginePlayer** 只用来回答“现有 `MpvPlaybackEngine` 能不能原样用在安卓上”，不作为 S2 的通过条件；结果和需要给它加什么接口写进记录。

## 全局约束

- 试做代码一次性，不合并进 `main`；不把试做项目加进 `source/CineGloss.slnx`；不改 `source/CineGloss.Core`、`CineGloss.Infrastructure`、`CineGloss.Presentation` 的任何文件。确实要改才能跑的，记进 `record.md`（改了什么、为什么），在试做项目里用包装、反射或复制最小代码绕过，不动原项目。
- 试做项目 `CineGloss.App.Android.Spike.csproj`：`TargetFramework=net10.0-android`，`SupportedOSPlatformVersion=33`，`RuntimeIdentifier=android-arm64`，`ApplicationId=com.cinegloss.spike`，`TreatWarningsAsErrors=false`，`ManagePackageVersionsCentrally=false`（包写明版本），清单里 `android:usesCleartextTraffic="true"` 和 `INTERNET` 权限。Activity 用 `[Activity(Name = "com.cinegloss.spike.MainActivity", MainLauncher = true, LaunchMode = LaunchMode.SingleTask, ConfigurationChanges = …)]`，`ConfigurationChanges` 不含 `Orientation | ScreenSize`，让转屏真的重建画面。
- **工具链环境**：每个新开的 PowerShell 进程先执行（T02 把它写成 `scripts/spike-android/Use-SpikeToolchain.ps1`，之后点源加载）：

  ```powershell
  $root = 'E:\tools\cinegloss-android'
  $env:DOTNET_ROOT = "$root\dotnet"; $env:DOTNET_MULTILEVEL_LOOKUP = '0'
  $env:PATH = "$root\dotnet;$root\android-sdk\platform-tools;$env:PATH"
  $env:NUGET_PACKAGES = "$root\nuget"; $env:CINEGLOSS_DEPS_DIR = 'E:\watch\tmp\deps'
  $env:AndroidSdkDirectory = "$root\android-sdk"; $env:JavaSdkDirectory = "$root\jdk"
  ```

  不写用户或系统环境变量，不改 `JAVA_HOME`。
- **设备约定**：`adb devices` 里两台都为 `device` 状态。用 `getprop ro.build.characteristics` 区分：含 `tablet` 的是平板 5，否则是 K70；记录 `ro.product.model`、`ro.build.version.release`、`ro.build.version.incremental`。下文 `<phone>`、`<pad>` 指两台的序列号。
- **命令通道**：`adb -s <序列号> shell am broadcast -a com.cinegloss.spike.CMD -p com.cinegloss.spike --es cmd <命令> --es arg "<参数>"`。应用把结果写成 logcat 行：标签 `CGSPIKE`，正文 `event=<名称> k=v k=v …`；值里的空格换成 `_`。日志里不写令牌、请求头和完整 URL。
- **日志与截图**：执行目录 `tmp\spike-logs\<任务>\<phone|pad>-<步骤>.log`，截图 `tmp\spike-shots\<任务>\…png`。`record.md` 只引用这些路径的结论，不粘贴输出，也不链接 `tmp/`。
- 允许写入：执行目录内 `source/CineGloss.App.Android.Spike/`、`scripts/spike-android/`、`docs/tasks/2026-12-14-android-spike/`、`tmp/`；`docs/status.md`（只在 T07）；`E:\tools\cinegloss-android\`；两台设备上应用 `com.cinegloss.spike` 自己的数据和专属目录。
- 禁止／不包含：原项目根 `E:\watch` 的工作区（有用户未提交的改动），不读、不改、不 stash；片源目录只读；不改两台设备的系统设置；不签名发布、不上传 APK。
- 执行目录的不入库输入：
  - 依赖目录：用 `CINEGLOSS_DEPS_DIR=E:\watch\tmp\deps`（只读共用）。
  - 合成样片：把 `E:\watch\tmp\samples\sample.mkv`、`hdr10.mkv` 复制到执行目录 `tmp\samples\`；源不存在时在执行目录运行 `scripts/New-TestSamples.ps1` 生成。
  - libmpv 动态库、Jellyfin 程序与数据、设备配置文件：分别由 T04、T03 在执行目录的 `tmp\` 下准备。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署均未授权。
- 验证强度：试做，单人使用，一次性代码。没有单元测试；每个任务的验收就是两台真机上的测量和日志，判据写在各任务里。设备测试是每项的交付物，所以放在各自任务里跑，不集中到最后。需要人眼和手感判断的（HDR 观感、颜色、ASS 样式、流畅感、手指点词）写进 T07 的用户检查清单，不做模拟。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、移入本计划文件、交付前变基到最新默认分支。
- 允许的操作：
  - 下载 `https://dot.net/v1/dotnet-install.ps1` 到 `E:\tools\cinegloss-android\` 并运行 `-Version 10.0.404 -InstallDir E:\tools\cinegloss-android\dotnet`；用这份 SDK 执行 `dotnet workload install android`。
  - 运行 `InstallAndroidDependencies`，把 Android SDK 装到 `E:\tools\cinegloss-android\android-sdk`、JDK 装到 `E:\tools\cinegloss-android\jdk`，接受 Android SDK 许可。
  - NuGet 还原试做项目的包（含 `Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1 及其依赖）到 `E:\tools\cinegloss-android\nuget`。
  - `gh release download 2026-09-17 -R mpv-android/mpv-android -p app-default-arm64-v8a-release.apk -D <执行目录>\tmp\deps-android\download`；备选 `gh release download v1.1.11 -R media-kit/libmpv-android-video-build -p default-arm64-v8a.jar -D …`。只解压出 `.so`，不运行其中任何程序。
  - 复制或下载 Jellyfin 12.4.0 免安装程序到执行目录 `tmp\servers\jellyfin\`（预案见 T03），以执行目录 `tmp\servers\` 下的数据、缓存、日志目录在本机运行；完成首次设置，建管理员 `cgspike`（随机密码，DPAPI 加密存到 `tmp\servers\jf-password.dpapi`），关闭远程访问；建剧集库只读挂载第六季目录（关闭保存到媒体文件夹的元数据和图片）；登录取得令牌（DPAPI 存 `tmp\servers\jf-token.dpapi`）；调用查询接口。Windows 防火墙若弹窗，交给用户选（建议不允许外部访问，`adb reverse` 走本机不受影响），不算停下条件。
  - 对两台设备：`adb install -r`、`adb uninstall com.cinegloss.spike`、`adb reverse`、`adb push` 到应用专属目录、`am start`、`am force-stop`、`am broadcast`（仅本应用）、`input keyevent KEYCODE_SLEEP|KEYCODE_WAKEUP`、`wm dismiss-keyguard`、`screencap`、`logcat`、`dumpsys`（`SurfaceFlinger`、`meminfo`、`window`）、`getprop`、`pidof`。
  - 在执行目录的 `spike/android` 上提交；T07 建 `docs/android-spike` 分支、`git push -u origin docs/android-spike`、`gh pr create --draft` 对 `main` 开一个 PR。`spike/android` 不推送。
  - 按进程 ID 结束本计划启动的 Jellyfin 和 `adb` 服务。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权（例如合并 PR）；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。例如：T02 时 `adb devices` 里不是两台已授权设备；“开始前用户要做的事”第 1、2 条没做（`INSTALL_FAILED_USER_RESTRICTED` 表示没开“USB 安装”）；片源目录不存在。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 画面销毁时 mpv 仍在用旧 `Surface`（顺序错或回调线程竞态） | 先 `vo=null`、`force-window=no`，再 `wid=0`，最后删全局引用；`SurfaceDestroyed` 回调返回前完成。20 次切后台、20 次转屏不崩溃、不黑屏 | T04 步骤 3、6 |
| 片源有杜比视界层，Media3 在 K70 上选了杜比视界解码器 | 照常播放；记录实际选中的 `sampleMimeType` 和 `codecs`，不算失败 | T05 步骤 3 |
| 片源默认音轨是国语 | 两种内核都显式选英语音轨（mpv `alang=eng,en`；Media3 首选音频语言 `en`），记录实际选中的音轨 | T04 步骤 2、T05 步骤 2 |
| Jellyfin 的 `static=true` 流在长时间 Range 读取中断开 | S1 读取失败时重试一次，仍失败记“不通过”并附 Jellyfin 日志路径；不改用其他来源 | T03 步骤 5 |
| 截图拍不到 `SurfaceView` 画面（全黑），而播放器报告在播 | 黑屏判断改用两次 `stats` 的位置前进和 `dumpsys SurfaceFlinger` 中本应用画面层存在，截图只作参考，并写进用户检查 | T04 步骤 6 |

## 文件职责

全部在执行目录的 `spike/android` 分支上；`docs/` 下三个文件最后进 `docs/android-spike` 分支。

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `docs/tasks/2026-12-14-android-spike/design.md` | 设计（从原目录复制） | T01 |
| `docs/tasks/2026-12-14-android-spike/plan/plan.md` | 本计划 | T01 |
| `scripts/spike-android/Use-SpikeToolchain.ps1` | 设置工具链环境变量（全局约束原文） | T02 |
| `scripts/spike-android/SpikeDevice.psm1` | 设备辅助函数：`Get-SpikeDevices`、`Send-SpikeCommand`、`Get-SpikeLog`、`Save-SpikeShot`、`Measure-SpikeShot` | T02 |
| `source/CineGloss.App.Android.Spike/CineGloss.App.Android.Spike.csproj` | 试做项目（约束见全局约束） | T02 |
| `source/CineGloss.App.Android.Spike/AndroidManifest.xml` | 权限、明文 HTTP | T02 |
| `source/CineGloss.App.Android.Spike/MainActivity.cs` | 布局、命令接收、画面回调转给当前播放器、定时刷新字幕 | T02，T04～T06 扩充 |
| `source/CineGloss.App.Android.Spike/SpikeLog.cs` | `CGSPIKE` 日志行；`IAppLog` 实现 | T02 |
| `source/CineGloss.App.Android.Spike/SpikeConfig.cs` | 读设备上的 `spike-config.json` | T03 |
| `source/CineGloss.App.Android.Spike/ReuseChecks.cs` | S1 三项检查 | T03 |
| `source/CineGloss.App.Android.Spike/SpikeMedia.cs` | 片源描述与 `IVideoSource` 实现 | T03 |
| `scripts/spike-android/SubtitleHash.cs` | 电脑端：列字幕轨、对本地文件算 `SourceHash`（.NET 10 文件式程序，`#:project` 引用 Infrastructure） | T03 |
| `scripts/spike-android/Start-SpikeJellyfin.ps1` | 准备并启动 Jellyfin、建库、取令牌和条目、生成设备配置 | T03 |
| `source/CineGloss.App.Android.Spike/Players/ISpikePlayer.cs` | 三种播放器的共用接口与统计记录 | T04 |
| `source/CineGloss.App.Android.Spike/Players/MpvAndroid.cs` | JNI 初始化、库名映射、自写最小 libmpv 绑定 | T04 |
| `source/CineGloss.App.Android.Spike/Players/MpvDirectPlayer.cs` | 自写绑定的播放器 | T04 |
| `source/CineGloss.App.Android.Spike/Players/MpvEnginePlayer.cs` | 用 `MpvPlaybackEngine` 的播放器 | T04 |
| `source/CineGloss.App.Android.Spike/Players/Media3Player.cs` | ExoPlayer 播放器 | T05 |
| `source/CineGloss.App.Android.Spike/Overlay/SubtitleOverlayView.cs` | 原文、译文、点词命中、释义卡、模糊 | T06 |
| `scripts/spike-android/Measure-SpikeApk.ps1` | APK 大小拆分 | T07 |
| `docs/tasks/2026-12-14-android-spike/record.md` | 结果、证据、判定、用户检查清单 | T07 |
| `docs/status.md` | 进行中任务加一行 | T07 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 设计和计划进任务分支 | 无 | `docs/tasks/2026-12-14-android-spike/` |
| T02 | 工具链装好，空壳应用在两台设备上启动 | T01 | `scripts/spike-android/`、试做项目骨架、`E:\tools\cinegloss-android\` |
| T03 | S1：复用代码在安卓上跑通（词典、HTTP 读字幕、哈希一致） | T02 | `SpikeConfig.cs`、`ReuseChecks.cs`、`SpikeMedia.cs`、`SubtitleHash.cs`、`Start-SpikeJellyfin.ps1`、`MainActivity.cs` 的 `checks` 命令 |
| T04 | S2：libmpv 两种输出在两台设备上的结果 | T03（片源、配置） | `Players/`（mpv 部分）、`MainActivity.cs` 的播放命令、csproj 原生库项 |
| T05 | S3：Media3 对照结果 | T04（`ISpikePlayer`、命令） | `Players/Media3Player.cs`、csproj 包引用 |
| T06 | S4：字幕叠层、点词、模糊 | T03（字幕和词典）、T04 或 T05 中通过的播放器 | `Overlay/`、`MainActivity.cs` 的叠层命令 |
| T07 | S5 测量、`record.md`、判定、文档 PR | T03～T06 | `Measure-SpikeApk.ps1`、`record.md`、`docs/status.md` |

## T01：设计和计划进任务分支

**目标与验收：** 执行目录建好，`spike/android` 上第一个提交包含设计和本计划。

**依赖与已知事实：** 两个文件只在原目录 `E:\watch\docs\tasks\2026-12-14-android-spike\` 下，未提交；原目录另有用户自己的未提交改动（需求文档移动），与本计划无关。

**阅读入口：** 本计划“执行交接约定”。

**Files：**

- Create：执行目录 `docs/tasks/2026-12-14-android-spike/design.md`、`plan/plan.md`（从原目录复制）
- 允许写入：上述两个文件
- 禁止写入：原目录的其他任何文件

**Interfaces：** 不适用。

**失败与回滚：** 复制或提交失败时删除执行目录（`git worktree remove --force`）后重做本任务。

**结果：** 已完成，执行目录与独立分支已建立，设计和计划已移入；提交 8b2f42d。

### 实施步骤

- [x] **步骤 1：建执行目录**：按“执行交接约定 → 开始执行”从 `origin/main` 建 `E:\watch\tmp\worktrees\android-spike` 和分支 `spike/android`，基线短 SHA 填进文件头。
- [x] **步骤 2：移入两个文件**：把 `design.md` 和 `plan/plan.md` 复制到执行目录同一相对路径；确认内容与原目录一致后，删除原目录的这两份（及空目录 `docs\tasks\2026-12-14-android-spike\`）。之后只更新执行目录里的计划。
- [x] **步骤 3：提交**：显式暂存这两个文件，提交 `docs(android-spike): T01 add spike design and plan`，填“结果”。

## T02：工具链与空壳应用上机

**目标与验收：** 私有 SDK、`android` 工作负载、Android SDK、JDK 21 都装在 `E:\tools\cinegloss-android\`；空壳应用在两台设备上冷启动成功（`am start -W` 输出 `Status: ok`），logcat 出现 `CGSPIKE event=started`。

**依赖与已知事实：** 规格依据 A“本机工具”“工作负载装在哪”“Android 依赖”。

**阅读入口：** 全局约束（csproj 约定、工具链环境、设备约定、命令通道）。

**Files：**

- Create：`scripts/spike-android/Use-SpikeToolchain.ps1`、`scripts/spike-android/SpikeDevice.psm1`、`source/CineGloss.App.Android.Spike/CineGloss.App.Android.Spike.csproj`、`AndroidManifest.xml`、`MainActivity.cs`、`SpikeLog.cs`
- 允许写入：上述文件；`E:\tools\cinegloss-android\`
- 禁止写入：`source/CineGloss.slnx` 及三个复用项目

**Interfaces：**

- Produces：
  - `static class SpikeLog { void Event(string name, params (string Key, object? Value)[] fields); }`，写 `Android.Util.Log.Info("CGSPIKE", "event=<name> k=v …")`；`sealed class SpikeAppLog : IAppLog` 把 `Write(eventName, fields)` 转成 `SpikeLog.Event`。
  - `MainActivity`：注册接收 `com.cinegloss.spike.CMD` 的广播（`ReceiverFlags.Exported`），按 `cmd` 分派；本任务只实现 `ping`（写 `event=pong`）。启动时写 `event=started device=<model> android=<release> abi=<首个 ABI>`。
  - `SpikeDevice.psm1`：`Get-SpikeDevices` → `@{ Phone = <序列号>; Pad = <序列号> }`（按设备约定识别，不是恰好一台手机一台平板就抛错）；`Send-SpikeCommand -Serial -Cmd [-Arg]`；`Get-SpikeLog -Serial [-Since <时间>]` 返回 `CGSPIKE` 行解析成的对象（`Event` 加各字段）；`Save-SpikeShot -Serial -Path`（`adb exec-out screencap -p`）；`Measure-SpikeShot -Path [-Region x,y,w,h]` 用 `System.Drawing` 按 16×16 网格取样，返回平均亮度（0～255）。

**失败与回滚：**

- `dotnet workload install android` 失败：用 `--skip-manifest-update` 重试一次；仍失败时删 `E:\tools\cinegloss-android\dotnet` 重装 SDK 后再试一次，仍失败按第 3 类停下。
- `InstallAndroidDependencies` 没装上 JDK：从 Microsoft Build of OpenJDK 下载 21 的 Windows x64 ZIP（`https://aka.ms/download-jdk/microsoft-jdk-21-windows-x64.zip`）解压到 `E:\tools\cinegloss-android\jdk`，属于本节已授权的 JDK 安装。
- 安装 APK 报 `INSTALL_FAILED_USER_RESTRICTED`：第 3 类停下，请用户打开“USB 安装”（小米要求登录小米账号或插 SIM 卡）。

**结果：** 私有 .NET SDK 10.0.404、Android 工作负载 36.1.135、Android SDK API 36、Microsoft OpenJDK 21.0.13.1 已验证。小米平板 5（`21051182C`，Android 13，`V816.0.3.0.TKXCNXM`）换线后安装成功，单次冷启动 1,733 ms。红米 K70（`23113RKC6C`，Android 16，`OS3.0.308.0.WNKCNXM`）增量安装时 USB 短暂断开，改用 `adb install --no-incremental -r` 安装了 T06 Release APK，单次冷启动 525 ms。两台设备均出现 `started`、`pong`。提交 `668c233`。证据见 `T02/pad-cgspike.log`、`T02/phone-install.log`、`T02/phone-launch.log`、`T03/phone-reuse.log`。

### 实施步骤

- [x] **步骤 1：装工具链**：建 `E:\tools\cinegloss-android\`，按“执行授权”装 SDK 10.0.404 和 `android` 工作负载；写 `Use-SpikeToolchain.ps1`，点源加载后 `dotnet --version` 输出 `10.0.404`，`dotnet workload list` 含 `android`。
- [x] **步骤 2：建空壳项目并装 Android 依赖**：按全局约束写 csproj、清单、`MainActivity`（一个黑底 `FrameLayout`，里面只有调试文字）、`SpikeLog`；在执行目录运行 `InstallAndroidDependencies`（参数见规格依据 A）。之后 `adb version` 能运行。
- [x] **步骤 3：构建并上机**：`dotnet build source/CineGloss.App.Android.Spike -c Release`，输出的 `com.cinegloss.spike-Signed.apk` 用 `adb -s <序列号> install -r` 装到两台设备。写 `SpikeDevice.psm1`。
- [x] **步骤 4：启动检查**：对两台各执行 `am force-stop com.cinegloss.spike`、`am start -W -n com.cinegloss.spike/com.cinegloss.spike.MainActivity`，再发 `ping`。判据：`Status: ok`；`Get-SpikeLog` 有 `started` 和 `pong`。日志存 `tmp\spike-logs\T02\`。
- [x] **平板先行：** T02 步骤 3、4 的小米平板 5 检查通过。
- [x] **步骤 5：提交**：T02 平板先行版本已提交，K70 补测时登记结果。

## T03：S1 复用代码在安卓上跑通

**目标与验收（设计 S1）：** 试做项目引用 Core、Infrastructure、Presentation 后不改它们就能编译；在两台设备上：`dict.db` 能打开并查到词；经 Jellyfin 用 `HttpRangeStream` 读出 S06E03 的英文字幕全部条目，`SourceHash` 与电脑上直接读本地文件算出的相同。

**依赖与已知事实：** 规格依据 A“现有 C# 接口”“片源”“Jellyfin”。

**阅读入口：** `docs/architecture/architecture-sources.md` 第 1、5、6 节（Jellyfin 认证头、`static=true` 流、`HttpRangeStream`）；`source/CineGloss.Infrastructure/Subtitles/EmbeddedSubtitleReader.cs`；`source/CineGloss.Core/Subtitles/SourceHash.cs`；`scripts/Measure-ReferenceAlignment.cs`（文件式程序引用 Infrastructure 的写法）。

**Files：**

- Create：`SpikeConfig.cs`、`SpikeMedia.cs`、`ReuseChecks.cs`、`scripts/spike-android/SubtitleHash.cs`、`scripts/spike-android/Start-SpikeJellyfin.ps1`
- Modify：csproj（三个 `ProjectReference`、`dict.db` 资源项）、`MainActivity.cs`（`checks` 命令）
- 允许写入：上述文件；执行目录 `tmp\servers\`、`tmp\spike-logs\T03\`
- 禁止写入：三个复用项目

**Interfaces：**

- Consumes：T02 的 `SpikeLog`、`SpikeAppLog`、`SpikeDevice.psm1`。
- Produces：
  - 设备上的配置文件 `/sdcard/Android/data/com.cinegloss.spike/files/spike-config.json`，对应 `sealed record SpikeConfig(string ServerUrl, string AuthHeaderName, string AuthHeaderValue, string ItemId, string MediaSourceId, long Size, string Container, string EnglishTrackId, string ChineseTrackId, string ExpectedEnglishHash)`；`static SpikeConfig SpikeConfig.Load(Context)`。`ServerUrl` 固定为 `http://127.0.0.1:8096`。
  - `sealed class SpikeMedia : IVideoSource`：`static SpikeMedia FromServer(SpikeConfig)`（`PlaybackUri` 为 `{ServerUrl}/Videos/{ItemId}/stream?static=true&mediaSourceId={MediaSourceId}`，`HttpHeaders` 为认证头一项，`OpenReadAsync` 返回 `HttpRangeStream`，`Identity` 为 `new VideoIdentity($"jellyfin:{ItemId}", Size, DateTimeOffset.UnixEpoch)`）；`static SpikeMedia FromLocal(string path)`（`file://` 路径和 `FileStream`）。另有属性 `string Name`。`static SpikeMedia Resolve(Context context, SpikeConfig config, string name)` 按名字取片源：`got-s06e03` → `FromServer(config)`；`sample-ass` → `FromLocal(<GetExternalFilesDir(null)>/samples/sample.mkv)`；`hdr10-local` → `FromLocal(<同上>/samples/hdr10.mkv)`。
  - `static class SpikeSubtitles { Task<(IReadOnlyList<Cue> English, IReadOnlyList<Cue> Chinese)> LoadAsync(SpikeConfig, CancellationToken) }`，结果缓存在内存，T06 用。
  - `static class SpikeLexicon { ILexicon? Open(Context) }`：首次把资源 `dict.db` 复制到 `FilesDir/dict.db`（大小相同就不再复制），用 `SqliteLexiconStore.TryOpen` + `StoreLexicon`。

**失败与回滚：**

- 第一次建 Jellyfin 库或扫描失败：停掉 Jellyfin，删执行目录 `tmp\servers\jf-*` 数据目录，重做步骤 2。
- 某个 Jellyfin 首次设置接口返回 404：读 `http://localhost:8096/api-docs/openapi.json` 里 `Startup` 开头的路由，按实际路由调用。
- 编译三个复用项目时报安卓相关错误：按全局约束第一条处理（不改原项目，记录原因），S1 记“不通过”。

**结果：** 两台设备的 S1 通过。`winter`、`ran` 查词成功，`ran` 归到 `run`。通过 Jellyfin 和 `HttpRangeStream` 均读出英文 442 条、中文 561 条，英文 `SourceHash` 与电脑本地读取结果一致。平板 5 首次读取耗时 145.5 秒，K70 首次读取耗时 110.66 秒。三个复用项目无需改动。提交 `f2973e8`。证据见 `T03/pc-hash.log`、`T03/pad-new-port-checks.log`、`T03/phone-reuse.log`。

### 实施步骤

- [x] **步骤 1：电脑端算预期值**：写 `SubtitleHash.cs`（`#:project ../../source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj`），参数是本地文件路径：列出全部字幕轨（Id、Language、Title、Format）；按语言标记的主语言选非 SDH 英文和优先简体的中文（实片英文标记为 `en-US`）；读两条轨，输出两条的 Id、条目数和英文轨的 `SourceHash`。用系统 SDK 对片源目录里的 S06E03 运行，输出存 `tmp\spike-logs\T03\pc-hash.log`。
- [x] **步骤 2：准备 Jellyfin**：写 `Start-SpikeJellyfin.ps1`，做以下事情：
  1. 程序：`E:\watch\tmp\worktrees\media-server\tmp\servers\jellyfin\jellyfin\jellyfin.exe` 存在就整目录复制到执行目录 `tmp\servers\jellyfin\`；否则从 `https://repo.jellyfin.org/files/server/windows/` 找 12.4.0 的 `amd64` ZIP 下载并解压。
  2. 运行 `jellyfin.exe --datadir tmp\servers\jf-data --cachedir tmp\servers\jf-cache --logdir tmp\servers\jf-log`，PID 存 `tmp\servers\jellyfin.pid`，等 `GET /System/Info/Public` 返回 200。
  3. 首次设置：`POST /Startup/Configuration`（`en-US`、`US`、`en`）、`POST /Startup/User`（`cgspike` + 随机 24 位密码）、`POST /Startup/RemoteAccess`（关闭远程访问）、`POST /Startup/Complete`。
  4. `POST /Users/AuthenticateByName` 取令牌和用户 ID，按规格依据 A 的方式存 DPAPI。
  5. `POST /Library/VirtualFolders?name=GoT6&collectionType=tvshows&refreshLibrary=true`，正文 `LibraryOptions` 里 `PathInfos` 为第六季目录、`SaveLocalMetadata=false`；轮询 `GET /Items?userId=…&IncludeItemTypes=Episode&Recursive=true&Fields=MediaSources,Path&SearchTerm=Oathbreaker` 直到返回路径以 `S06E03…mkv` 结尾的条目（最多 5 分钟）。
  6. 用条目的 `Id`、`MediaSources[0].Id`、`Size`、`Container` 和步骤 1 的轨道 Id、英文哈希写 `tmp\servers\spike-config.json`；认证头名 `Authorization`，值为 `MediaBrowser Client="CineGloss Spike", Device="Android", DeviceId="cg-android-spike", Version="0.0.1", Token="<令牌>"`。
  7. 对两台设备 `adb reverse tcp:8096 tcp:8096`，`adb push` 配置到设备专属目录。
- [x] **步骤 3：引用复用项目并实现检查**：csproj 加三个 `ProjectReference` 和 `<AndroidAsset Include="$(DepsDir)dict\dict.db" Link="Assets\dict.db" />`；实现 `SpikeConfig`、`SpikeMedia`、`SpikeSubtitles`、`SpikeLexicon`、`ReuseChecks`。`checks` 命令依次写：
  - `event=s1.compile ok=true`（能运行即说明编译通过）；
  - `event=s1.lexicon word=winter found=<bool> headword=… us=<首个美式音标> tags=<ExamTags>`，再查 `oathbreaker`、`ran`（应为 `run` 的变形），每词一行；
  - `event=s1.subtitles track=<英文轨 Id> cues=<条数> hash=<SourceHash> expected=<ExpectedEnglishHash> match=<bool> seconds=<耗时> method=<SubtitleReadResult.Method>`，中文轨同样写一行（不比哈希）。
- [x] **步骤 4：构建上机**：构建，装到两台设备；构建日志存 `tmp\spike-logs\T03\build.log`。判据：三个复用项目没有任何改动（`git status` 只有试做项目和脚本）。
- [x] **步骤 5：两台设备各跑一次 `checks`**：等 `s1.subtitles` 两行出现（最多 10 分钟）。读取失败时重跑一次。判据：两词以上 `found=true` 且 `ran` 的 headword 为 `run`；英文轨 `match=true`。日志存 `tmp\spike-logs\T03\`。
- [x] **平板先行：** T03 步骤 2、4、5 在小米平板 5 上通过。
- [x] **步骤 6：提交**：提交 T03 平板先行版本，两台设备的结果按实际进度登记。

## T04：S2 C# + libmpv

**目标与验收（设计 S2）：** 两台设备上，`MpvDirectPlayer` 至少一种输出方式做到：出画面且音画同步、拖动后恢复（1）；4K HDR 5 分钟丢帧在线内（2）；E-AC3 解码出声（3）；切后台、转屏各 20 次、锁屏 20 次（或用户手动 5 次）不崩溃不黑屏（6）。ASS 样式（4）和 HDR 表现（5）照实记录。另记 `MpvEnginePlayer` 能否原样复用。

**依赖与已知事实：** 规格依据 A“libmpv”“mpv-android 的初始化和挂接顺序”“.NET 侧”；规格依据 B。

**阅读入口：** `source/CineGloss.Infrastructure/Mpv/MpvNative.cs`（P/Invoke 写法）、`MpvPlaybackEngine.cs`（构造函数选项、`OpenAsync`、HTTP 请求头写法）；`docs/architecture/architecture-sources.md` 第 5 节（令牌不进 URL）。

**Files：**

- Create：`Players/ISpikePlayer.cs`、`Players/MpvAndroid.cs`、`Players/MpvDirectPlayer.cs`、`Players/MpvEnginePlayer.cs`
- Modify：csproj（`AndroidNativeLibrary` 项）、`MainActivity.cs`（`SurfaceView` 和播放命令）
- 允许写入：上述文件；执行目录 `tmp\deps-android\`、`tmp\spike-logs\T04\`、`tmp\spike-shots\T04\`
- 禁止写入：三个复用项目

**Interfaces：**

- Consumes：T03 的 `SpikeConfig`、`SpikeMedia`。
- Produces：
  - `interface ISpikePlayer : IAsyncDisposable { string Engine { get; } void SurfaceCreated(Surface surface); void SurfaceChanged(int width, int height); void SurfaceDestroyed(); Task OpenAsync(SpikeMedia media, TimeSpan start, CancellationToken ct); void Seek(TimeSpan position); TimeSpan Position { get; } SpikeStats ReadStats(); }`
  - `sealed record SpikeStats(string Engine, string Output, double PositionSeconds, long DroppedFrames, long DecoderDroppedFrames, double? EstimatedFps, string? VideoCodec, string? HwDec, string? AudioCodec, int? AudioChannelsOut, string? OutputGamma, int VideoWidth, int VideoHeight)`；`stats` 命令把它写成 `event=stats` 一行。
  - `static class MpvAndroid { void EnsureInitialized(Context context); }`：只做一次。先 `NativeLibrary.SetDllImportResolver(typeof(MpvPlaybackEngine).Assembly, …)` 把 `libmpv-2` 映射到 `libmpv.so`；再 `NativeLibrary.Load("libavcodec.so")`，用 `TryGetExport` 取 `av_jni_set_java_vm` 和 `av_jni_set_android_app_ctx`，以 `JniEnvironment.Runtime.InvocationPointer` 和应用 Context 的全局引用调用。取不到 `av_jni_set_java_vm` 时写 `event=mpv.jni ok=false` 并让 mpv 播放全部记为不通过；只缺 `av_jni_set_android_app_ctx`（旧版 FFmpeg 没有）时记 `app_ctx=missing`，继续。另含自写最小绑定 `MpvHandle`（`mpv_create`、`mpv_initialize`、`mpv_set_option`（INT64）、`mpv_set_option_string`、`mpv_set_property_string`、`mpv_get_property_string`、`mpv_command`、`mpv_wait_event`、`mpv_terminate_destroy`），库名 `libmpv.so`。
  - 播放命令：`open`，参数 `engine=<mpv-direct|mpv-engine|media3> vo=<embed|gpu-next|gpu> media=<got-s06e03|sample-ass|hdr10-local> start=<秒>`；`seek <秒>`；`stats`；`rotate`（在横屏和竖屏之间切 `RequestedOrientation`）；`close`。
- 输出方式对应的 mpv 选项：
  - `embed`：`vo=mediacodec_embed`、`hwdec=mediacodec`。
  - `gpu-next`：`vo=gpu-next`、`gpu-context=android`、`opengl-es=yes`、`hwdec=mediacodec-copy`（首选）或 `mediacodec`（备选）。
  - `gpu`：同上，`vo=gpu`，只在 `gpu-next` 不出画面时作备选。
  - 共同：`alang=eng,en`、`slang=eng,en`、`sub-visibility=no`（`sample-ass` 时为 `yes`）、`keep-open=yes`、`force-window=no`、`idle=once`；HTTP 片源经 `http-header-fields` 带认证头，写法同 `MpvPlaybackEngine`（`change-list http-header-fields append`）。

**失败与回滚：**

- `libavcodec.so` 里没有 `av_jni_set_java_vm`：换备选 media-kit 的 jar，从 `libmpv.so` 取同名导出；仍没有时 S2 记“不通过：JNI 初始化无法完成”，继续 T05。
- 某种输出方式崩溃或不出画面：按上面的备选换一次；仍不行就记该方式“不通过”和日志路径，测下一种。
- 应用崩溃导致设备上残留：`am force-stop` 后继续；同一步连续崩溃 3 次，该项记“不通过”。

**结果：** 两台设备的 `embed` 和 `gpu-next` 均完成 4K 实片跳转、连续播放 5 分钟及各 20 次后台和转屏，英语 E-AC3 解码后报告双声道。K70 的 1200 秒附近截图较暗，两个输出均另取得亮度超过 8 的恢复截图。两台设备的 `gpu-next` 可见 ASS，`embed` 无 ASS，合成 HDR10 文件可播。K70 样片目录修正遍历权限后本地播放成功。现有 `MpvPlaybackEngine` 经 Android 宿主适配在两台设备各恢复 5 次后台和转屏。两机自动唤醒均停在锁屏界面，音画同步、HDR 观感、ASS 样式和手动 5 次锁屏留用户核对。见[记录](../record.md#s2-libmpv)。提交 `6d801be`。

### 实施步骤

- [x] **步骤 1：准备动态库**：按“执行授权”下载 mpv-android 的 APK，用 `System.IO.Compression.ZipFile` 解出 `lib/arm64-v8a/*.so` 到 `tmp\deps-android\mpv-android-2026-09-17\arm64-v8a\`，去掉 `libplayer.so`（它是 mpv-android 自己的 JNI 层）；把文件名和大小清单存为 `tmp\spike-logs\T04\libs.txt`。csproj 用 `<AndroidNativeLibrary Include="$(RepoRoot)tmp\deps-android\mpv-android-2026-09-17\arm64-v8a\*.so" Abi="arm64-v8a" />`。
- [x] **步骤 2：实现 `MpvAndroid` 和 `MpvDirectPlayer`**：`MpvDirectPlayer` 在构造时按规格依据 A 的顺序初始化，画面回调严格按“挂接／尺寸变化／销毁”三段顺序调用，`SurfaceDestroyed` 在回调线程上同步完成。事件循环在后台线程跑 `mpv_wait_event`，在 `event=mpv.log` 记录 `warn` 及以上的组件与等级，并记录 `end-file` 错误码。`ReadStats` 读 `time-pos`、`frame-drop-count`、`decoder-frame-drop-count`、`estimated-vf-fps`、`video-codec`、`hwdec-current`、`audio-codec-name`、`audio-out-params/channel-count`、`video-target-params/gamma`、`video-params/w`、`video-params/h`。
- [x] **步骤 3：实现 `MpvEnginePlayer`**：用 `MpvPlaybackEngine`，选项同上但含 `wid=<全局引用>`；`SurfaceDestroyed` 时记下位置、`DisposeAsync` 引擎、删全局引用；`SurfaceCreated` 时新建引擎并 `OpenAsync` 到记下的位置。`ReadStats` 用 `GetPropertyString`。
- [x] **步骤 4：上机，测基本播放（检查 1、3、5）**：推合成样片（全局约束“不入库输入”）到设备专属目录 `files/samples/`。两台设备 × `embed`、`gpu-next` 两种方式：`open … media=got-s06e03 start=600`，30 秒后 `stats`，`seek 1200`，10 秒后 `stats`，存截图。判据：位置在前进；`seek` 后位置在 1200 秒附近且仍在前进；`audio-codec-name` 为 `eac3` 且 `audio-out-params/channel-count` 大于 0；截图视频区平均亮度大于 8。HDR：K70 上记 `dumpsys SurfaceFlinger` 里本应用画面层的 dataspace（含 `BT2020_PQ`、`ST2084` 或 `HDR` 视为 HDR 输出）和 mpv 的 `video-target-params/gamma`；平板 5 同样记录。
- [x] **步骤 5：测 ASS 和本地文件（检查 4）**：`gpu-next` 方式下 `open … media=sample-ass`，选中 ASS 轨，存截图供用户检查样式；`embed` 方式同样截一张（预期不显示，照实记）。`open … media=hdr10-local` 确认本地文件路径可播。
- [x] **步骤 6：测流畅度和生命周期（检查 2、6）**：对每台设备上检查 1、3 通过的每种方式：
  1. 从 600 秒播放 5 分钟，开头和结尾各 `stats` 一次，算丢帧；
  2. 切后台 20 次：发 HOME 意图（`am start -a android.intent.action.MAIN -c android.intent.category.HOME`），等 2 秒，`am start` 本应用，等 4 秒，检查进程在（`pidof`）、`logcat -b crash` 无本应用记录、`stats` 位置比上次大；每 5 次截一张图测亮度；
  3. 转屏 20 次：发 `rotate`，等 4 秒，同样检查；
  4. 锁屏 20 次：`input keyevent KEYCODE_SLEEP`，等 2 秒，`KEYCODE_WAKEUP`、`wm dismiss-keyguard`，等 4 秒，同样检查。`input` 被拒（没开“USB 调试（安全设置）”）或解锁后仍停在锁屏（有密码）时，跳过这一项，写进用户检查清单：“手动锁屏再解锁 5 次，画面恢复、不崩溃”。

  `mpv-engine` 只做 2 和 3 各 5 次，记录结果。判据：见本任务“目标与验收”和规格依据 B 的流畅度线。
- [x] **平板先行：** 步骤 4～6 的自动检查已完成，人工观察和锁屏次数列入用户检查清单。
- [x] **步骤 7：提交**：提交 `feat(android-spike): T04 libmpv playback (S2)`，“结果”登记两台设备的实测结果。

## T05：S3 C# + Media3（对照）

**目标与验收（设计 S3）：** 两台设备上 `Media3Player` 做到 S2 的检查 1、2、3、6；另记 MKV 内封字幕轨是否列得出、E-AC3 是否依赖系统解码器、绑定包版本。

**依赖与已知事实：** 规格依据 A“技术栈”；`Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1 支持 `net10.0-android36.0`。

**阅读入口：** T04 的 `ISpikePlayer`、命令、步骤 4～6 的检查方法。

**Files：**

- Create：`Players/Media3Player.cs`
- Modify：csproj（`<PackageReference Include="Xamarin.AndroidX.Media3.ExoPlayer" Version="1.11.1" />`）、`MainActivity.cs`（`engine=media3` 分支）
- 允许写入：上述文件；`tmp\spike-logs\T05\`、`tmp\spike-shots\T05\`

**Interfaces：**

- Consumes：T04 的 `ISpikePlayer`、`SpikeStats`、命令格式；T03 的 `SpikeMedia`。
- Produces：`Media3Player : ISpikePlayer`。`ExoPlayer` 用 `DefaultHttpDataSource.Factory` 并 `SetDefaultRequestProperties` 带认证头；`SetVideoSurfaceHolder`（或 `SetVideoSurface`）接画面；首选音频语言 `en`。`ReadStats`：`DecoderCounters.DroppedBufferCount` 填 `DroppedFrames`，`VideoFormat.SampleMimeType`/`Codecs` 填 `VideoCodec`，`AudioFormat.SampleMimeType` 填 `AudioCodec`，`AudioFormat.ChannelCount` 填 `AudioChannelsOut`。另写 `event=media3.tracks`：每个轨道组的类型、语言、`sampleMimeType`、`IsSupported`。

**失败与回滚：** 绑定包与工作负载版本不兼容导致无法编译：改用 1.11.0 再试一次；仍不行记 S3“不通过：绑定包无法编译”和错误摘要，继续 T06。其他同 T04。

**结果：** 两台设备用 Media3 1.11.1 完成 4K 播放、跳转、至少 5 分钟长播（掉帧计数增量均为 0）和各 20 次后台与转屏。K70 首轮转屏被来电打断，单独重跑 20 次恢复 4K 与进度。两机均选中 `video/dolby-vision`（`dvhe.08.06`）和英语 `audio/eac3`，枚举出中英文内封 SubRip，并记录系统解码器与视频层 dataspace。锁屏与音画体验留用户检查。见[记录](../record.md#s3-media3)。提交 `0e63faa`。

### 实施步骤

- [x] **步骤 1：实现 `Media3Player`**，构建上机。
- [x] **步骤 2：测基本播放**：同 T04 步骤 4（不分输出方式），另记 `media3.tracks`：英文音轨是否被选中、字幕轨是否列出、E-AC3 组是否 `IsSupported`。
- [x] **步骤 3：记杜比视界**：K70 上记实际选中的视频 `sampleMimeType` 和 `codecs`（`video/dolby-vision` 还是 `video/hevc`）以及画面层 dataspace；平板 5 同样记录。
- [x] **步骤 4：测流畅度和生命周期**：同 T04 步骤 6 的 1～4。
- [x] **平板先行：** 步骤 2～4 的平板自动检查已完成，锁屏沿用用户检查。
- [x] **步骤 5：提交**：提交 `feat(android-spike): T05 Media3 playback (S3)`，填“结果”。

## T06：S4 字幕叠在画面上

**目标与验收（设计 S4）：** 叠层没有黑块、遮挡或错位；程序派发的点按命中正确的词并弹出释义卡；译文模糊、点按后去模糊；开着字幕层播放，丢帧与不开时相比增加不超过总帧数的 0.5 个百分点。

**依赖与已知事实：** 用 T04 或 T05 里通过的播放器：两者都通过时用 `mpv-direct`（`embed` 方式；它不通过则用 `gpu-next`）；都不通过时仍做本任务，用合成样片和 `media3` 或 `mpv-direct` 中能出画面的那个，并在“结果”里注明。

**阅读入口：** `docs/product-design/product-design-player.md` UX-DIC-01、UX-SUB 中模糊遮挡（SUB-07）一节（只取外观参考：白色圆角高亮、卡片内容），不实现完整交互；`source/CineGloss.Core/Subtitles/CueText.cs`。

**Files：**

- Create：`Overlay/SubtitleOverlayView.cs`
- Modify：`MainActivity.cs`（`overlay`、`tapword`、`reveal` 命令；每 100 ms 按播放位置刷新字幕）
- 允许写入：上述文件；`tmp\spike-logs\T06\`、`tmp\spike-shots\T06\`

**Interfaces：**

- Consumes：T03 的 `SpikeSubtitles`、`SpikeLexicon`；T04/T05 的 `ISpikePlayer.Position`。
- Produces：`SubtitleOverlayView : FrameLayout`：
  - 两个 `TextView`：原文（白字、细黑描边或阴影，离底 64 dp）和其上方的译文；当前条目用二分查找按 `Start <= 位置 < End` 取。
  - 原文文本由 `CueText.Segment(cue.Text)` 拼成（`LineBreak` 换成 `\n`），同时记下每个 `Word` 段的起止字符位置。
  - 点按命中：`ACTION_UP` 时 `Layout.GetLineForVertical(y - PaddingTop)`、`Layout.GetOffsetForHorizontal(line, x - PaddingLeft)` 得到字符位置，落在哪个 `Word` 段里就是哪个词；写 `event=s4.hit word=<词> expected=<词>`。命中后暂停播放、在该词上方显示释义卡（`Headword`、首个美式音标、前两条 `Senses`、考研/六级标记），点卡片外关闭并继续播放。
  - 译文 `SetRenderEffect(RenderEffect.CreateBlurEffect(18f, 18f, Shader.TileMode.Decal))`；点译文去掉效果，换句后恢复模糊。
  - `tapword <n>`：取第 n 个 `Word` 段的中心坐标，用 `MotionEvent.Obtain` 构造按下和抬起事件派发给原文 `TextView`，走与手指相同的命中代码；`reveal`：同样向译文派发点按。

**失败与回滚：** 修复后重跑本任务检查；`RenderEffect` 导致掉帧明显时，记录数值后改用不模糊的半透明遮罩重测一次，两种结果都记。

**结果：** 两台设备在各自的横屏和竖屏或窄窗口完成点词 6/6、释义卡边界和去模糊。第 933 秒取样点的画面亮度在切换前后均保持，平板为 63.67，K70 为 26.55。两台设备运行字幕层开关各约 2 分钟，播放器计数增量均为 0。K70 的 SurfaceFlinger 帧间隔未见缺帧，平板缺少屏幕端呈现数据，0.5 个百分点判据待重连补采。见[记录](../record.md#s4-原生字幕叠层)。提交 `e469b6d`。

### 实施步骤

- [x] **步骤 1：实现 `SubtitleOverlayView` 和命令**，构建上机。
- [x] **步骤 2：命中与卡片**：两台设备，横屏和竖屏各一次：在 S06E03 第 600 秒附近暂停，对当前句的第 1、第 3 和最后一个词各发 `tapword`。判据：每次 `word` 等于 `expected`，卡片显示（截图），卡片不超出屏幕。
- [x] **步骤 3：模糊**：截图对比模糊和 `reveal` 后的译文区域；判据：两张图该区域的平均亮度或细节明显不同，且模糊时视频区域没有黑块（视频区平均亮度大于 8）。
- [ ] **步骤 4：叠层对流畅度的影响**：用同一播放器、同一位置，`overlay off` 和 `overlay on` 各播 2 分钟，比较丢帧；判据见本任务“目标与验收”。
- [x] **平板先行：** 平板程序检查完成，实际显示掉帧待重新连接后补采。
- [x] **步骤 5：提交**：提交 `feat(android-spike): T06 subtitle overlay (S4)`，填“结果”。

## T07：S5 测量、记录、判定与交付

**目标与验收：** 量出 S5 的数；写好 `record.md`（每项结果、证据、量到的数、按设计第 5 节得出的路线判定和理由、用户检查清单）；`docs/status.md` 加进行中任务；文档单独开一个草稿 PR。

**依赖与已知事实：** T03～T06 的“结果”行和日志。

**阅读入口：** 设计第 4.5、5、8 节；已有试做记录的写法 `docs/tasks/2026-12-05-reference-spike/record.md`；`docs/status.md`“进行中任务”节；AGENTS.md“文档维护”（开头两行、20KB、不链接 `tmp/`）。

**Files：**

- Create：`scripts/spike-android/Measure-SpikeApk.ps1`、`docs/tasks/2026-12-14-android-spike/record.md`
- Modify：`docs/status.md`（只在本任务）
- 允许写入：上述文件；本计划的复选框、“结果”行和文件头状态

**Interfaces：** 不适用。

**失败与回滚：** PR 创建失败时保留本地分支，“结果”写明原因，交付时告诉用户分支名。

**结果：** APK 78,727,023 字节（75.08 MiB）。5 次冷启动中位数平板 421 ms、K70 300 ms。4K 播放约 60 秒后 PSS 分别为 379,849 和 349,937 KiB。建议路线 A，最终待人工检查及平板屏幕端数据。已基于 `origin/main`（`863be5d`）重新构建 Release，0 警告、0 错误。T07 提交 `3075aec`。见[记录](../record.md)和[草稿 PR #78](https://github.com/junhao68777-glitch/cine-gloss/pull/78)。 已清理 K70 的临时配置并关闭本任务启动的 Jellyfin 和 ADB。平板 5 离线，待重连复测后清理其配置。

### 实施步骤

- [x] **步骤 1：APK 大小**：`Measure-SpikeApk.ps1 -Apk <Release APK>` 用 `ZipFile` 读条目，按以下分类汇总压缩后和解压后大小：libmpv 及其依赖（`lib/arm64-v8a/` 下来自 mpv-android 的文件）、.NET 运行时与程序集（`lib/arm64-v8a/` 下其余文件和 `assemblies/`）、`assets/dict.db`、Media3 相关（`classes*.dex` 合计）、其余。输出存 `tmp\spike-logs\T07\apk.txt`。
- [x] **步骤 2：启动时间和内存**：两台设备各冷启动 5 次（`am force-stop` 后 `am start -W`），取 `TotalTime` 的中位数；用 T06 选定的播放器播放 S06E03 60 秒后取 `dumpsys meminfo com.cinegloss.spike` 的 `TOTAL PSS`。
- [x] **平板先行：** 步骤 2 的平板启动和内存测量完成。
- [x] **步骤 3：写 `record.md`**：开头两行（用途、更新日期），然后 3～5 行摘要（结论先行：判定的路线和一句理由）；正文按 S1～S5 每项写“通过／不通过／未测”、两台设备的关键数值和证据（日志的文件名，不写 `tmp/` 链接）；`MpvEnginePlayer` 的复用结论和它缺的接口；按设计第 5 节写判定；最后是用户检查清单，至少包括：
  - K70 上 S06E03 用各通过方式播放时，HDR 观感是否正常（与系统相册或其他播放器对比）；
  - 平板 5 上 HDR 片源颜色是否正常、播放是否流畅；
  - `sample-ass` 截图里的 ASS 样式是否与 Windows 版一致；
  - 用手指点几个词：是否容易点中、卡片位置是否合适；点译文去模糊的手感；
  - 能听到声音、音画同步；
  - T04 步骤 6 跳过时：手动锁屏解锁 5 次。
- [x] **步骤 4：变基与构建**：`git fetch` 后把 `spike/android` 变基到 `origin/main`，重新构建试做项目一次确认仍能编译（不重跑设备测试）。
- [x] **步骤 5：状态登记**：在 `docs/status.md`“进行中任务”加一行：“安卓试做（S3 立项前）：C# 接 libmpv / Media3 的真机试做完成，结论见记录，等用户检查并确认路线。”；更新该文件第二行的日期和说明。勾选到本步，提交 `docs(android-spike): T07 record and status`。
- [x] **步骤 6：文档 PR**：在执行目录 `git switch -c docs/android-spike origin/main`，`git checkout spike/android -- docs/tasks/2026-12-14-android-spike docs/status.md`，提交 `docs: add Android spike design, plan and record`；`git push -u origin docs/android-spike`；`gh pr create --draft --base main`，标题 `docs: Android spike (S3 route decision)`，正文写判定结论、两台设备的关键数值、未验证项和用户检查清单，不写 AI 署名。
- [x] **步骤 7：计划登记**：仍在 `docs/android-spike` 上：勾选步骤 6、7，填本任务“结果”（含 PR 地址），文件头“计划状态”改为“已完成（日期，最终 SHA 写步骤 5 的提交）”，提交 `docs(android-spike): record plan` 并推送。然后 `git switch spike/android`，`git checkout docs/android-spike -- docs/tasks/2026-12-14-android-spike/plan/plan.md`，提交同名提交，使两条分支上的计划一致。
- [ ] **步骤 8：收尾与交付**：按 PID 结束 Jellyfin 和 `adb kill-server`；删除两台设备上的 `spike-config.json`（`adb shell rm`），试做应用保留供用户检查，告诉用户检查完后可 `adb uninstall com.cinegloss.spike`。告诉用户：PR 地址、执行目录 `E:\watch\tmp\worktrees\android-spike`（`spike/android` 只在本地，确认路线后可用 `git worktree remove` 删除）、`E:\tools\cinegloss-android\` 占用的空间（路线定为 B 时可整个删除）。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（执行目录、分支、`E:\tools\cinegloss-android\`、设备上是否已装应用、Jellyfin 是否在运行），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。原项目根下找不到本计划时，到 `git worktree list` 里 `spike/android` 的执行目录找。
- 汇报依据：说某项“已完成”“通过”“正在运行”必须有本轮实际工具结果；没有依据时写“未知”。设备上的结果以 `CGSPIKE` 日志和截图为准。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在执行目录的 `spike/android` 上实施，原目录不切换分支、不暂存、不提交。每完成一个任务提交一次。
  - 开始执行：`git fetch`，从 `origin/main` 在文件头的执行目录建 worktree 和分支 `spike/android`，基线短 SHA 填进文件头；按全局约束准备不入库输入。本计划和设计按 T01 移入执行目录。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`；不提交 `tmp/` 下任何文件。
  - 提交前在同一条命令里核对当前分支等于 `spike/android`、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。T07 步骤 6、7 在 `docs/android-spike` 上的提交核对的是该分支和它的上一次提交。
  - 公共文件 `docs/status.md` 只在 T07 变基之后改一次。
  - 提交信息写明任务编号，不加 AI 署名。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写 T07 的提交，之后把计划记录单独提交一次。
  - 未列入执行授权的 push、发布或部署不执行；`spike/android` 不推送。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作（T01 只读取并删除本计划的两个文件） |
  | 分支名 `spike/android` 或 `docs/android-spike` 已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T07 步骤 4 变基一次；PR 显示冲突就再变基 `docs/android-spike` 一次 |
  | 变基冲突只在 `docs/status.md` 的更新日期行或“进行中任务”列表的增补条目 | 保留双方内容；日期取当天；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
  | 两台设备中途断开或重启 | 重新 `adb devices` 和 `adb reverse`，从当前步骤重做；同一步因断开失败 3 次，按第 3 类停下 |
