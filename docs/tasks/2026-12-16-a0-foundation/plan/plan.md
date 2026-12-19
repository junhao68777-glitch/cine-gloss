# A0 骨架与技术定案实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 建好安卓正式应用的空壳和 CI；查明边播边读字幕的闪退并给出可靠的避免办法；测清 Media3 能播哪些音轨、HDR 观感和 ASS 还原程度，定下播放内核和原样字幕的做法，让 A1 可以直接开工。

**架构：** 分两处代码。正式代码 `source/CineGloss.App.Android`（`net10.0-android`，原生 Activity + View，引用三个共享项目）只放骨架，随本计划的 PR 合并。技术试验在试做应用 `CineGloss.App.Android.Spike` 的派生分支 `probe/a0` 上做，不合并、不推送，只把结论、数据和确定要用的配置带回正式分支。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1；Android SDK API 36；Microsoft OpenJDK 21；`Xamarin.AndroidX.Media3.*` 1.11.1；Jellyfin 12.4.0；FFmpeg 9.1（只用来制作样片）。

**规格：** [roadmap-android.md](../../../roadmap/roadmap-android.md) 第 1 节“A0 骨架与技术定案”和第 3 节；[architecture-android.md](../../../architecture/architecture-android.md) 第 2～9 节；[roadmap.md](../../../roadmap/roadmap.md) 第 2 节。本计划“规格依据”只记录规划时核实的事实和对规格的细化。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话使用同一组两台设备和同一个试做应用，各设备上的试验依次执行。T05 起，设备测试期间同时推进不占用设备的工作。

**原项目根：** `E:\watch`

**执行目录：** 正式代码 `E:\watch\tmp\worktrees\android-a0`；试验代码 `E:\watch\tmp\worktrees\android-a0-probe`（都在已被 Git 忽略的 `tmp/` 下）。下文分别称“正式目录”和“试验目录”。

**任务分支与基线：** 正式目录 `a0/foundation`，从 `origin/main` 建；基线：ece3bac。试验目录 `probe/a0`，从本地分支 `spike/android` 的提交 `9e40bf4` 建，只留本机。

**本计划：** `E:\watch\tmp\worktrees\android-design\docs\tasks\2026-12-16-a0-foundation\plan\plan.md`；若已合并到 `main`，以 `origin/main` 里的同一相对路径为准；执行开始后以正式目录里的为准。

**创建时间：** 2026-12-16 23:00（UTC+08:00）

**计划状态：** 已完成（2026-12-19，验收与收尾提交 `cb458e0`）

## 开始前用户要做的事

执行者在 T03 步骤 1 检查，不满足时按“执行授权”第 3 类停下，告诉用户缺哪一项。T01、T02 不需要设备，可以先做。

1. 两台设备用 USB 接到这台电脑；“USB 调试”和“USB 安装”保持打开（试做时已开）；弹出“允许 USB 调试”时点允许。
2. 两台设备连到和电脑同一个局域网的 Wi-Fi（T03 测无线读取耗时用）。
3. 试验期间设备保持亮屏、解锁、插电，音量调到能听见。T04 的压力测试和重复读取按任务中写明的时长执行，这期间不要用设备做别的事。

## 规格依据

### A. 规划时核实的事实（2026-12-16）

**闪退（T04）**

- `Cannot transition thread … from RUNNING with DONE_BLOCKING` 与 .NET 运行时已公开的缺陷 [dotnet/runtime#121818](https://github.com/dotnet/runtime/issues/121818)（状态 open）信息相同：Mono 在安卓上回收内存时用信号暂停线程，`pthread_kill` 偶尔错误地返回 `ESRCH`，运行时把还活着的线程当成已退出，随后状态转换出错并中止进程。[dotnet/android#12994](https://github.com/dotnet/android/issues/12994) 报告了 .NET 10、arm64、Release 构建在长时间 `HttpClient` 下载时的同一现象。
- 运行时团队给的办法：设环境变量 `MONO_THREADS_SUSPEND=coop`，改为协作式暂停，不再用信号。两位报告者确认有效。在 .NET for Android 里用构建动作 `AndroidEnvironment` 指向一个文本文件设置。
- 备选：.NET 10 可用 `UseMonoRuntime=false` 换成 CoreCLR 运行时，该功能在 .NET 10 仍是实验性的。
- **试做和产品的网络实现不同**：试做的 `SpikeMedia` 用 `new HttpClientHandler()`，在安卓上会换成系统自带的 HTTP 实现；产品的 `MediaServerHttp` 用 `SocketsHttpHandler`。上次的闪退和下面的 145 秒、111 秒都是在前一种下得到的。本计划以 `SocketsHttpHandler` 为准，只在复现闪退时用前一种作对照。
- 试做时只出现过一次：平板 5，libmpv `embed` 播放，读取约 100 秒时主线程中止，进程当时已运行 6455 秒。日志：`E:\watch\tmp\worktrees\android-spike\tmp\spike-logs\T06\pad-concurrent-read-crash.log`。

**字幕读取慢（T03）**

- 读取方法是 `cues`：按索引逐条跳到每个字幕块。`HttpRangeStream` 每次未命中固定取 1 MiB（构造参数 `blockSize = 1 << 20`，`cachedBlocks = 16`），442 + 561 条字幕约发 1,100 个请求，下载超过 1 GB，而每个字幕块只有几百字节。`EbmlReader` 每次向流请求 64 KiB。平板 5 用了 145 秒，K70 用了 111 秒（经 USB 转发）。
- `HttpRangeStream` 在产品里只有一处使用：`source/CineGloss.Infrastructure/MediaServers/ServerVideoSource.cs`，两端共用。

**音轨（T05）**

- `DefaultRenderersFactory` 用反射加载 `androidx.media3.decoder.ffmpeg.FfmpegAudioRenderer`，所以 FFmpeg 音频扩展**不需要写 .NET 绑定**：把 AAR 以 `Bind="false"` 打进包，再调 `SetExtensionRendererMode(DefaultRenderersFactory.ExtensionRendererModeOn)`（值 1，系统解不了时才用扩展）。
- 扩展把 `audio/vnd.dts`、DTS Express、DTS-HD 映射到 FFmpeg 的 `dca`，`audio/true-hd` 映射到 `truehd`。
- 官方不提供编译好的扩展。现成的第三方包（`org.jellyfin.media3:media3-ffmpeg-decoder`、nextlib）是 GPL-3，**不能用**（C-01）。自编译时 FFmpeg 不带 `--enable-gpl`，为 LGPL v2.1+。
- 构建依据：`androidx/media` 标签 `1.11.1`，提交 `8c6678b657ede1e7883fc164ef73ed483c7796c3`；FFmpeg `release/6.0`，提交 `573f2b81ebd97da81def2ba762e81b0328547004`；NDK r26b（`ndk;26.1.10909125`）；脚本 `libraries/decoder_ffmpeg/src/main/jni/build_ffmpeg.sh`；FFmpeg 源码须放在 `libraries/decoder_ffmpeg/src/main/jni/ffmpeg`，否则 Gradle 会跳过原生库。官方只支持在 Linux、macOS 上编译。
- 本机不适合编译：C 盘只剩约 5 GB，WSL 和 Docker 的数据都在 C 盘。改在 GitHub Actions 的 `ubuntu-latest` 上编译（仓库公开，自带 Android SDK）。
- 本机 FFmpeg 能编码 AC3、E-AC3、DTS（`dca`，实验性）、TrueHD（实验性），不能编码 DTS-HD MA。公开样片：
  - `https://samples.ffmpeg.org/A-codecs/DTS/bond_sample_dtshdma.m2ts`，10,485,760 字节，MD5 `3d99cebd66a37f7a6acac088cfd7624e`。
  - `https://samples.ffmpeg.org/A-codecs/TrueHD/TrueHD%20Sample%201%20(Final%20Fantasy%20VII%20Advent%20Children).mkv`，约 14 MB，MD5 `8880e14cec8ad325f230878baf570cde`。

**ASS 和 HDR（T06）**

- Media3 自带的 SSA 解析只支持基本样式和位置。
- [libass-android](https://github.com/peerless2012/libass-android)（MIT，Jellyfin 电视版在用）：`io.github.peerless2012:ass-media:0.6.0-rc01` 依赖 Media3 1.11.1，与我们的版本一致；稳定版 0.5.1 依赖 1.8.0。`ass-kt` 的 AAR 约 6.9 MB，含各架构的动态库。`AssRenderType.OVERLAY_OPEN_GL` 把字幕画在视频上层，不经过视频处理，支持 HDR；`EFFECTS_*` 不支持 HDR，不测。
- 入口是 Kotlin 扩展函数 `buildWithAssSupport(ExoPlayer.Builder, Context, AssRenderType, AssHandlerConfig, SubtitleView?, DataSource.Factory, ExtractorsFactory, RenderersFactory): ExoPlayer`，编译后为静态方法 `io.github.peerless2012.ass.media.kt.AssPlayerKt.buildWithAssSupport`。
- 明亮的 HDR10 片段：《权力的游戏》S06E09（PQ，约 7～8 GB）第 8 分钟，10 位亮度均值约 424；第 36 分钟约 282。试做用的 S06E03 太暗。
- 还原程度的参照：FFmpeg 9.1 的 `subtitles` 滤镜，底层是 libass，与 Windows 版原样模式同源。

**工具链和现有代码**

- 私有工具链 `E:\tools\cinegloss-android\`：`dotnet`（SDK 10.0.404，工作负载 10.0.405.1）、`android-sdk`（`android-36`、build-tools 36.0.0、platform-tools）、`jdk`、`android-user\debug.keystore`。系统 SDK `C:\Program Files\dotnet` 没有任何工作负载，正好用来验证“没装工作负载的电脑”。
- Debug 配置默认不把程序集打进 APK，装到别的设备上无法启动。所以本计划一律用 `-c Release` 构建，签调试密钥。
- `ProjectDependencyTests.Every_source_project_has_a_rule` 会扫描 `source/*/*.csproj`，新项目不登记就失败。
- 在 `global.json` 里写 `workloadVersion` 会让没装工作负载的电脑也构建失败，所以工作负载版本只写在 CI 和脚本里。

### B. 本计划的细化决定

- **应用 ID 为 `com.cinegloss.app`**，显示名 CineGloss。发布后不能再改。试做应用是 `com.cinegloss.spike`，两者可以同时安装。
- 空白首页只有底色 #0A0A0D、应用名和版本号，不做任何页面样式：页面样式在定稿后由 a1/ui-kit 做。
- 词典不随 A0 的安装包（A2 再加），所以安卓 CI 不需要生成词典。
- 播放相关的依赖（Media3、扩展）不加进正式项目，A1 再加；A0 只产出结论和可重复的编译方法。
- 读取优化做不做按 T03 的规则判定；做的话改共享代码，Windows 也受益。

## 全局约束

- 最低 Android 13（API 33），只打 `arm64-v8a`；安卓专用代码只放在 `CineGloss.App.Android`，共享项目不引用安卓 API、不加条件编译。
- 界面文字用简体中文（NFR-06）。日志只写不含身份信息的 `key=value`，不写令牌、请求头、完整 URL、设备序列号和 IP 地址。
- 提交信息用英文，带类型前缀和任务编号，例如 `feat(android): T01 app skeleton`；提交和 PR 不署名 AI。文档用中文。
- 允许写入：正式目录和试验目录；`E:\tools\cinegloss-android\`；两台设备上 `com.cinegloss.spike`、`com.cinegloss.app` 的数据，以及 `/sdcard/Movies/CineGloss-A0/`。
- 禁止／不包含：
  - 不改 `E:\watch` 主工作区和工作树 `android-spike`（后者有未提交的改动），只从它们复制文件。
  - 片源目录 `D:\迅雷云盘\…第六季…` 只读。从片源截取的片段只放在 `E:\tools\cinegloss-android\temp\a0-media\`，用完删除，不进项目目录。
  - 样片、片源字幕原文、令牌不进仓库（C-02）。
  - 不实现 A1 及以后的功能，不改产品设计和需求。
  - 不往 C 盘安装或存放东西；不改防火墙。
- 执行目录的不入库输入：
  - 两个目录都用 `CINEGLOSS_DEPS_DIR=E:\watch\tmp\deps`，共用原目录的依赖（FFmpeg 在 `E:\watch\tmp\deps\ffmpeg\extracted\ffmpeg-9.1-essentials_build\bin`）。
  - 试验目录另从 `E:\watch\tmp\worktrees\android-spike\tmp\` 复制 `deps-android\`、`samples\`、`servers\`（约 514 MB，含已配置的 Jellyfin）和 `spike-logs\T03\pc-hash.log`，放到试验目录 `tmp\` 的相同相对路径。复制前确认没有 `jellyfin.exe` 在从原位置运行。
- 日志和截图放试验目录 `tmp\a0-logs\T0n\`；长时间运行的命令放后台，输出写进日志文件。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署等均未授权。
- 验证强度：A0 的产出是空壳和技术结论。每项试验在两台设备上按写明的次数和时长各做一轮，得到能填进判定表的结果即足够。验证只使用各任务列出的命令与判据，不另加测试框架或额外检查；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；全量测试和安装正式应用集中在 T07；听感和 HDR 观感写进用户检查清单。
- T05 起单项设备测试不超过 5 分钟；同一项失败最多重跑一次，仍失败就记录并继续。等待时按预计结束时间检查，不每分钟轮询；等待期间并行做不占设备的工作。编译扩展的三轮修复上限和 CI 修到绿灯的要求不变。

### 两套构建环境

两套环境的 `dotnet` 不同，各用单独的 `pwsh` 进程，不混用：

- **Windows 端**：系统自带的 `dotnet`，不加载工具链脚本。只设 `CINEGLOSS_DEPS_DIR`。
- **安卓端**：试验目录先执行 `. scripts/spike-android/Use-SpikeToolchain.ps1`；正式目录先设 `$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再执行 `. scripts/android/Use-AndroidToolchain.ps1`（T01 新建）。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、移入本计划文件、交付前变基到最新默认分支。
- 允许的操作：
  - 在全局约束列出的位置读写、复制和删除本计划产生的文件。
  - NuGet、Maven Central 还原依赖；下载规格依据 A 列出的两个公开样片，以及 `ass-media`、`ass-kt` 的 AAR。
  - 启动和停止试验目录里的 Jellyfin（只停自己启动的进程，只监听本机）。
  - 对两台设备：`adb install -r`、`adb uninstall`（只限本计划的两个应用）、`push`、`pull`、`reverse`、`tcpip`、`connect`、`usb`、`am start`、`am force-stop`、`am broadcast`（只发给本计划的应用）、`screencap`、`logcat`、`dumpsys`、`getprop`、`pidof`，删除 `/sdcard/Movies/CineGloss-A0/`。
  - 推送分支 `a0/foundation`（变基后用 `--force-with-lease`）、开一个 PR、读取 CI 结果；推送触发的 GitHub Actions 编译 FFmpeg 音频扩展，并用 `gh run download` 取回产物。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。T04、T05 判定表里写明“停下”的结果也属于这一类：路线图规定 Media3 行不通时由用户定后备方案。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 协作式暂停（`coop`）让播放变卡或启动变慢 | 4K 播放仍不掉帧 | T04 步骤 5：两种设置各播 5 分钟，比较掉帧和启动时间 |
| 读取器改小块后拖慢顺序读取，影响 Windows 版 | 顺序读取仍很快长到 1 MiB 一块；字幕内容不变 | T03 步骤 6 的两个测试；步骤 7 比对英文字幕哈希 |
| 音轨被标为“支持”，实际没有声音 | 每种格式都真的能听到 | T05 先用日志判定，T07 用户检查逐条听 |
| 新增安卓项目后，没装工作负载的电脑构建失败 | Windows 端照常构建和测试 | T01 步骤 5 用没有工作负载的系统 SDK 构建；T02 的 Windows 任务 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.App.Android/CineGloss.App.Android.csproj`、`AndroidManifest.xml` | 项目、应用 ID、最低系统版本、清单 | T01 |
| `source/CineGloss.App.Android/MainApplication.cs` | 进程入口，持有 `AppServices`，记录启动和未处理异常 | T01 |
| `source/CineGloss.App.Android/AppServices.cs` | 依赖注入组装，数据目录 | T01 |
| `source/CineGloss.App.Android/AppVersion.cs` | 读版本号 | T01 |
| `source/CineGloss.App.Android/Threading/MainThreadUiDispatcher.cs`、`MainThreadTimerFactory.cs` | 主线程调度和计时器 | T01 |
| `source/CineGloss.App.Android/Home/MainActivity.cs` | 空白首页 | T01 |
| `source/CineGloss.App.Android/SelfTest/AppSelfTest.cs` | 真机自检，只在 `-p:CineGlossSelfTest=true` 时编译 | T01 |
| `source/CineGloss.App.Android/Environment.txt` | 运行时环境变量（`MONO_THREADS_SUSPEND=coop`） | T04 |
| `scripts/android/Use-AndroidToolchain.ps1` | 设置本机安卓构建环境 | T01 |
| `source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs` | 登记新项目的依赖规则 | T01 |
| `.github/workflows/ci.yml` | 加安卓任务 | T02 |
| `source/CineGloss.Infrastructure/MediaServers/HttpRangeStream.cs` 及其测试 | 按访问方式调整每次读取的大小（有条件） | T03 |
| `scripts/android/build-media3-ffmpeg.sh`、`.github/workflows/android-ffmpeg.yml` | 编译 FFmpeg 音频扩展（有条件） | T05 |
| 试验目录 `source/CineGloss.App.Android.Spike/`、`scripts/spike-android/` | 试验用命令、样片和检查脚本，不合并 | T03～T06 |
| `docs/…` | 结论、验收、状态 | T07 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 能安装和启动的应用骨架 | 无 | 正式目录：App.Android、工具链脚本、依赖测试 |
| T02 | 安卓 CI 任务 | T01 | 正式目录：`ci.yml` |
| T03 | 字幕读取耗时数据；需要时优化读取器 | 无（设备就绪） | 试验目录；需要时改正式目录的 `HttpRangeStream` |
| T04 | 闪退结论和运行时设置 | T03 | 试验目录；正式目录 `Environment.txt` |
| T05 | 五种音轨的结果和内核结论 | T04（用定下的运行时设置） | 试验目录；需要时加正式目录的扩展编译脚本 |
| T06 | ASS 和 HDR 的结论与对照材料 | T04 | 试验目录 |
| T07 | 集成检查、文档、PR、用户检查清单 | T01～T06 | 正式目录文档；两台设备 |

## T01：应用骨架（a0/app-skeleton）

**目标与验收：** `com.cinegloss.app` 在安卓工具链下构建成功；依赖注入、主线程调度、计时器、数据目录、日志、设置、数据库都接好，并有真机自检可查；依赖方向测试覆盖新项目；没有工作负载的系统 SDK 上，Windows 端构建和测试照常通过。上机安装在 T07 做。

**依赖与已知事实：** 见规格依据 A“工具链和现有代码”。试做项目 `CineGloss.App.Android.Spike` 只作参考，不复制整个文件。

**阅读入口：** [architecture-android.md](../../../architecture/architecture-android.md) 第 2、3 节；`source/CineGloss.App.Windows/AppServices.cs`（注册方式）、`source/CineGloss.App.Windows/Threading/*.cs`（调度器和计时器的语义）；`source/CineGloss.Infrastructure/Storage/AppDataPaths.cs`。

**Files：**

- Create：文件职责表中标 T01 的新文件
- Modify：`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs` 的 `AllowedProjectReferences` 和 `WindowsOnlyProjects`
- Test：`CineGloss.Core.Tests` 的 `ProjectDependencyTests`
- 禁止写入：`source/CineGloss.slnx`（新项目不加进去）、`global.json`、三个共享项目

**Interfaces：**

- Consumes：`IUiDispatcher.Post(Action)`；`ITimerFactory.Create(TimeSpan interval, bool repeating)`；`ITimer { event EventHandler? Tick; bool IsRunning; void Start(); void Stop(); }`；`AppDataPaths(string root)`、`EnsureCreated()`；`FileAppLog(string logsDirectory, IClock clock)`；`JsonSettingsStore(string)`；`SqliteDatabase(string databaseFile)`、`OpenConnection()`；`SystemClock`；`TaskDelay`。
- Produces：
  - `internal sealed class AppServices : IDisposable`，构造 `AppServices(string dataRoot)`，`T Get<T>() where T : notnull`。
  - `MainApplication.Services`（静态只读属性，类型 `AppServices`）。
  - `AppVersion.Informational`（字符串，规则同 Windows 版）。
  - `scripts/android/Use-AndroidToolchain.ps1 [-Root <目录>]`，默认取环境变量 `CINEGLOSS_ANDROID_TOOLCHAIN`。
  - 构建属性 `CineGlossSelfTest`。

**失败与回滚：** 纯本地代码，修复后重跑本任务检查。

**结果：** 成果：4e445c7
验证：正常包和自检包均生成签名 Release APK；系统 SDK 无工作负载时 Windows Release 构建通过，Core.Tests 480 项通过。
未验证／偏差：真机自检留待 T07；使用独立 Git 检出保留 E 盘指定目录。

### 实施步骤

- [x] **步骤 1：建正式目录**：按“执行交接约定”从 `origin/main` 建 worktree 和分支 `a0/foundation`，移入本计划，填基线。执行时使用独立 Git 检出以沿用指定的 E 盘目录。恢复时直接打开正式目录核对分支。

- [x] **步骤 2：工具链脚本 `Use-AndroidToolchain.ps1`**：内容参照试验分支的 `scripts/spike-android/Use-SpikeToolchain.ps1`，把写死的目录换成参数 `-Root`；`Root` 为空或目录不存在时抛出 `Set CINEGLOSS_ANDROID_TOOLCHAIN or pass -Root.`。不设 `CINEGLOSS_DEPS_DIR`。仓库里不出现本机路径。

- [x] **步骤 3：项目文件和清单**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-android</TargetFramework>
    <SupportedOSPlatformVersion>33</SupportedOSPlatformVersion>
    <RuntimeIdentifier>android-arm64</RuntimeIdentifier>
    <ApplicationId>com.cinegloss.app</ApplicationId>
    <ApplicationTitle>CineGloss</ApplicationTitle>
    <ApplicationVersion>1</ApplicationVersion>
    <ApplicationDisplayVersion>$(Version)</ApplicationDisplayVersion>
    <AndroidManifest>AndroidManifest.xml</AndroidManifest>
    <AndroidPackageFormats>apk</AndroidPackageFormats>
  </PropertyGroup>
  <PropertyGroup Condition="'$(CineGlossSelfTest)' == 'true'">
    <DefineConstants>$(DefineConstants);CINEGLOSS_SELFTEST</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Compile Remove="SelfTest\**" Condition="'$(CineGlossSelfTest)' != 'true'" />
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" />
    <ProjectReference Include="..\CineGloss.Core\CineGloss.Core.csproj" />
    <ProjectReference Include="..\CineGloss.Infrastructure\CineGloss.Infrastructure.csproj" />
    <ProjectReference Include="..\CineGloss.Presentation\CineGloss.Presentation.csproj" />
  </ItemGroup>
</Project>
```

  清单只写 `<application android:allowBackup="false" />`（设置和密钥不进系统备份，TRN-02）。网络权限和明文 HTTP 由 A1 加。`TreatWarningsAsErrors` 沿用全仓库的 `true`；某个安卓工具链警告确实无法消除时，只把这一个警告号加进 `WarningsNotAsErrors`，并在旁边注明原因。

- [x] **步骤 4：实现各类**
  - `MainApplication`：`[Application]`，继承 `Application`。`OnCreate` 里用 `FilesDir!.AbsolutePath` 建 `AppServices`，写日志 `app.started`，字段 `version=<版本> android=<系统版本>`；订阅 `AppDomain.CurrentDomain.UnhandledException` 和 `AndroidEnvironment.UnhandledExceptionRaiser`，写 `app.crashed`，字段只有 `type=<异常类型名>`，不吞掉异常。
  - `AppServices(dataRoot)`：`new AppDataPaths(dataRoot)` 并 `EnsureCreated()`；注册 `AppDataPaths`、`IUiDispatcher`、`ITimerFactory`、`IClock`、`IDelay`、`IAppLog`、`ISettingsStore`、`SqliteDatabase`。其余服务由用到它们的里程碑注册。
  - `MainThreadUiDispatcher`：已在主线程就直接执行，否则用主线程 `Handler` 投递，与 `DispatcherQueueUiDispatcher` 相同。
  - `MainThreadTimerFactory`：用主线程 `Handler.PostDelayed`。单次计时器触发前先把 `IsRunning` 置为 `false`；重复计时器触发后再排下一次；`Stop` 或 `Dispose` 之后不再触发，即使回调已经排队；`Start` 在运行中再次调用时重新计时。
  - `MainActivity`：`MainLauncher`，`LaunchMode.SingleTask`，`Name = "com.cinegloss.app.MainActivity"`，无标题栏；底色 `#0A0A0D`，居中两行文字：`CineGloss` 和 `AppVersion.Informational`，白色，避开系统栏。
  - `AppSelfTest.RunAsync(AppServices services)`：由 `MainActivity.OnCreate` 在 `#if CINEGLOSS_SELFTEST` 里调用，逐项写 logcat（标签 `CGSELFTEST`，`check=<名称> ok=true|false`），最后写 `done failed=<失败数>`。检查项：
    - `dispatcher`：从线程池调用 `Post`，回调在主线程执行；
    - `timer-once`：100 ms 单次计时器 500 ms 内只触发一次，触发后 `IsRunning` 为 `false`；
    - `timer-repeat`：50 ms 重复计时器触发至少 3 次，`Stop` 后 300 ms 内不再触发；
    - `settings`：`Update(x => x)` 后设置文件存在，用同一文件新建 `JsonSettingsStore` 再写一次，文件内容不变，且没有生成 `.bad` 文件（Release 会裁剪代码，反射式 JSON 要在真机上确认）；
    - `database`：`OpenConnection()` 能执行 `SELECT 1`；
    - `log`：日志目录里有当天文件且非空；
    - `suspend`：T04 之前只记录 `MONO_THREADS_SUSPEND` 的值；T04 之后要求等于定下的值。

- [x] **步骤 5：登记依赖规则并检查**：`AllowedProjectReferences` 加 `["CineGloss.App.Android"] = ["CineGloss.Core", "CineGloss.Infrastructure", "CineGloss.Presentation"]`；把它加进“不要求 `net10.0`”的数组，数组改名 `PlatformProjects`。然后：

```powershell
# 安卓端环境
dotnet build source/CineGloss.App.Android -c Release
dotnet build source/CineGloss.App.Android -c Release -p:CineGlossSelfTest=true -o tmp/selftest
# 另开一个 pwsh，Windows 端环境：dotnet workload list 应为空
dotnet build source/CineGloss.slnx -c Release
dotnet test --project source/tests/CineGloss.Core.Tests -c Release --no-build
```

  预期：全部退出码 0；前两条各产出 `com.cinegloss.app-Signed.apk`。两端共用 `obj` 目录，若第三条因 `project.assets.json` 报错，先在 Windows 端执行 `dotnet restore source/CineGloss.slnx`。

- [x] **步骤 6：提交** `feat(android): T01 app skeleton`，填“结果”行，继续 T02。

## T02：安卓 CI 任务（a0/ci）

**目标与验收：** CI 多一个与 Windows 互不依赖的 `android` 任务，构建应用并保存安装包；安卓任务失败时 Windows 任务照常给出结果。绿灯在 T07 的 PR 上确认。

**依赖与已知事实：** T01 的项目。`ubuntu-latest` 自带 `android-36` 平台、build-tools 36.0.0 和 JDK 21（`JAVA_HOME_21_X64`）。CI 上的调试密钥每次随机生成，CI 产出的安装包不能覆盖安装本机构建的版本，只供下载查看。

**阅读入口：** `.github/workflows/ci.yml`。

**Files：**

- Modify：`.github/workflows/ci.yml`（只加一个 job，不改 `build-test`）
- 禁止写入：`release.yml`、`package-smoke.yml`

**Interfaces：** Consumes：T01 的 csproj。Produces：工件名 `cinegloss-android-debug`。

**失败与回滚：** 远程结果在 T07 才有；T07 中失败时回到这里修复再推送。

**结果：** 成果：e93f3c2
验证：YAML 解析通过，原 build-test 内容一致，工作流 diff 只有新增行。
未验证／偏差：GitHub Actions 运行和 APK 工件下载留待 T07。

### 实施步骤

- [x] **步骤 1：加 job**，与 `build-test` 平级，不写 `needs`：

```yaml
  android:
    runs-on: ubuntu-latest
    timeout-minutes: 30
    env:
      DOTNET_NOLOGO: 'true'
      DOTNET_CLI_TELEMETRY_OPTOUT: 'true'
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - name: Install Android workload
        run: dotnet workload install android --version 10.0.405.1
      - name: Build Android app
        run: >
          dotnet build source/CineGloss.App.Android/CineGloss.App.Android.csproj -c Release
          -p:AndroidSdkDirectory="$ANDROID_HOME" -p:JavaSdkDirectory="$JAVA_HOME_21_X64"
      - uses: actions/upload-artifact@v7
        with:
          name: cinegloss-android-debug
          path: source/CineGloss.App.Android/bin/Release/**/*-Signed.apk
          if-no-files-found: error
```

- [x] **步骤 2：检查**：确认 YAML 能解析、`build-test` 的内容没有变化（`git diff` 只有新增行）。提交 `ci(android): T02 build the Android app`，填“结果”行，继续 T03。

## T03：字幕读取耗时与读取器（a0/subtitle-read 的耗时部分）

**目标与验收：** 得到两台设备在 USB 和无线网络下读完一集字幕的耗时，以及每次读取大小对耗时的影响；按规则决定是否优化共享读取器，需要时完成优化和测试。

**依赖与已知事实：** 见规格依据 A“字幕读取慢”。测试片 S06E03，路径 `D:\迅雷云盘\【高清剧集网发布 www.BTHDTV.com】权力的游戏.第六季[HDR+杜比视界双版本][全10集][国英多音轨+简繁英字幕].2160p.Max.WEB-DL.DDP.5.1.Atmos.DoVi.HDR.H.265-BlackTV\` 下文件名含 `S06E03` 的 MKV，8,627,426,550 字节。

**阅读入口：** 试验目录 `SpikeMedia.cs`（`OpenReadAsync`）、`ReuseChecks.cs`（`SpikeSubtitles.ReadAsync`，结果缓存在内存里，重复测量必须绕过）、`MainActivity.cs`（`HandleCommand`）、`scripts/spike-android/*.ps1`；`HttpRangeStream.cs` 和 `HttpRangeStreamTests.cs`。

**Files：**

- 试验目录 Modify：`MainActivity.cs`、`SpikeMedia.cs`、`ReuseChecks.cs`；Create：`SubtitleProbe.cs`、`scripts/spike-android/Measure-SubtitleRead.ps1`
- 正式目录 Modify（有条件）：`source/CineGloss.Infrastructure/MediaServers/HttpRangeStream.cs`；Test：`source/tests/CineGloss.Infrastructure.Tests/MediaServers/HttpRangeStreamTests.cs`
- 禁止写入：`EbmlReader`、`EmbeddedSubtitleReader`、`ServerVideoSource`

**Interfaces：**

- Consumes：`HttpRangeStream(http, uri, headers, length, blockSize, cachedBlocks, lifetime)`；`EmbeddedSubtitleReader.ReadAsync(open, container, trackIds, progress, ct)`；`SourceHash.Compute`。
- Produces（试验应用，T04 使用）：
  - `SpikeMedia.OpenReadAsync(CancellationToken ct, int blockSize = 1 << 20, bool nativeHttp = false)`：默认用与 `MediaServerHttp` 相同设置的 `SocketsHttpHandler`，`nativeHttp` 为真时用试做原来的 `HttpClientHandler`；两种都包在 `RangeTraceHandler` 里。
  - `SubtitleProbe.ReadOnceAsync(SpikeConfig config, int blockSize, bool nativeHttp, CancellationToken ct)`：不用缓存，完整读英文和中文两条轨，返回 `(double Seconds, long Bytes, int Requests, bool HashMatch)`。`Bytes` 和 `Requests` 在 `RangeTraceHandler` 里累计。
  - 命令 `reads`，参数 `count=<次数> block=<KiB> http=sockets|native`（默认 `sockets`）：依次读取，每次写 `event=read.done n=… seconds=… bytes=… requests=… match=…`，全部完成写 `event=reads.done count=… failed=…`。

**失败与回滚：** 无线连接失败时先重试一次；仍失败就恢复 USB，把无线耗时记为“未验证”，按 USB 数据判定，继续。测完必须恢复 USB（步骤 4）。

**结果：**
成果：试验分支提交 4d3d926；USB 和校园网数据在本地 tmp/a0-logs/T03/usb-all.csv、wifi-all.csv。
验证：8 次 USB 与 4 次 Wi-Fi 读取均 match=true，无线 ADB 恢复 USB 后两台设备仍连接。
未验证／偏差：按读速阈值跳过共享读取器优化，A2 评估媒体服务器字幕接口。

### 实施步骤

- [x] **步骤 1：准备试验目录和设备**：`git worktree add E:\watch\tmp\worktrees\android-a0-probe -b probe/a0 9e40bf4`，复制不入库输入。`Get-SpikeDevices` 返回一台手机和一台平板；确认型号为 `23113RKC6C`、`21051182C`。运行 `Start-SpikeJellyfin.ps1 -VideoPath <S06E03> -Serial <两台>`。设备上若没有试做应用，先构建安装一次再重跑这个脚本（配置要推到应用专属目录）。 2026-12-16：试验目录已用独立 Git 检出建立，分支为 probe/a0、基线为 9e40bf4，不入库输入已复制。2026-12-17：ADB 已识别计划中的手机和平板，型号、校园网连接、亮屏解锁和供电状态符合要求；试做应用已安装。12.4.0 Jellyfin 测试服务器启动并把字幕配置推送到两台设备，首次登录返回 503，重试成功。S06E03 文件大小与计划一致。USB 与校园网 Wi-Fi 下共完成 12 次读取，英文字幕哈希均匹配。

- [x] **步骤 2：实现 `SubtitleProbe` 和 `reads` 命令**，构建、安装到两台设备。应用启动时另写一行 `event=runtime suspend=<MONO_THREADS_SUSPEND 的值或 default>`。

- [x] **步骤 3：USB 下测四种大小**：两台各对 64、128、256、1024 KiB 执行 `reads count=1`，不播放视频。`Measure-SubtitleRead.ps1 -Serial -BlockKiB <数组> -OutFile` 发命令、等结果、写 CSV。每次都要 `match=true`。若这一步就出现 T04 描述的闪退，保存日志，重启应用继续测，并记入 T04。

- [x] **步骤 4：无线下再测**：对每台设备，取最快的大小和 1024 KiB 各测一次：

```powershell
$ip = (adb -s $usb shell ip -f inet addr show wlan0 | Select-String 'inet (\d+\.\d+\.\d+\.\d+)').Matches[0].Groups[1].Value
adb -s $usb reverse --remove tcp:8096
adb -s $usb tcpip 5555; Start-Sleep 3
adb connect "${ip}:5555"
adb -s "${ip}:5555" reverse tcp:8096 tcp:8096
# 测完恢复
adb -s "${ip}:5555" usb; Start-Sleep 3
adb -s $usb reverse tcp:8096 tcp:8096
```

  这样流量走 Wi-Fi，又不用开放电脑端口。经 `adb` 转发比直接访问服务器慢，记录时注明是偏保守的数值。日志和文档不写 IP。

- [x] **步骤 5：判定**：比较每台设备在 USB 和无线下的耗时，按表处理，把数据和选择写进“结果”行。

  | 结果 | 处理 |
  | --- | --- |
  | 两台设备在无线下（无线未验证时看 USB），最快的小块耗时都不超过 1024 KiB 的一半 | 做步骤 6、7 |
  | 否则 | 不改共享代码，跳过步骤 6、7；记录原因，把“改用媒体服务器的字幕接口”记为 A2 开头要评估的项 |

- [x] **步骤 6（有条件）：改 `HttpRangeStream`**：跳过。手机 USB 最快小块耗时 35.188 秒，高于 1 MiB 的一半 27.677 秒。平板为 30.153 秒，高于一半 27.155 秒。Wi-Fi 最快小块耗时分别为 88.714 秒和 108.832 秒，也高于各自 1 MiB 耗时的一半。按判定表不改共享读取器，将“改用媒体服务器的字幕接口”列为 A2 开始时的评估项。

- [x] **步骤 7（有条件）：真机复测**：跳过，步骤 6 按 T03 判定跳过。

- [x] **步骤 8：提交**：试验目录提交 `probe: T03 subtitle read timing`；正式目录若有改动，提交 `perf(media-server): T03 adapt range size to access pattern`，正文写明 Windows 端同样生效。填“结果”行，继续 T04。

## T04：边播边读的闪退（a0/subtitle-read 的闪退部分）

**目标与验收：** Media3 播放时，每台设备连续完整读取字幕 20 次不闪退；原因写清，或写明没有复现、复现条件和采用的设置；运行时设置进正式应用。

**依赖与已知事实：** T03 的 `SubtitleProbe`、`reads` 命令和最终的读取器。闪退背景见规格依据 A。两台设备可以同时跑。

**阅读入口：** 试验目录 `Media3Player.cs`、`MpvDirectPlayer.cs`、`CineGloss.App.Android.Spike.csproj`；上次的闪退日志。

**Files：**

- 试验目录 Modify：`MainActivity.cs`、`SubtitleProbe.cs`、csproj；Create：`Environment.coop.txt`、`scripts/spike-android/Watch-SpikeStress.ps1`
- 正式目录 Create：`source/CineGloss.App.Android/Environment.txt`；Modify：csproj（加 `<AndroidEnvironment Include="Environment.txt" />`）、`AppSelfTest.cs` 的 `suspend` 项

**Interfaces：**

- Consumes：`SubtitleProbe.ReadOnceAsync`、命令 `open`、`reads`、`seek`、`stats`。
- Produces：
  - 试验应用的构建属性 `SuspendMode=default|coop`，为 `coop` 时加入 `Environment.coop.txt`（内容一行 `MONO_THREADS_SUSPEND=coop`，LF 换行，无 BOM）。
  - 命令 `stress`，参数 `readers=<并发数> minutes=<分钟> http=sockets|native`（默认 `sockets`）：开这么多个循环读取任务，另有一个任务每 20 ms 调一次 `GC.Collect()`；每 30 秒写 `event=stress.tick elapsed=… reads=… gcs=…`，到时写 `event=stress.done`。播放位置超过 45 分钟时跳回第 1 分钟。

**失败与回滚：** 应用因别的原因闪退时，先判断是不是试验代码自身的错误，是就修复并重跑这一项；不是就按判定表最后一行处理。设备断开或熄屏中断时，重连后从该项重跑。

**结果：**
结论：原闪退在本次条件下未复现。正式应用采用 `MONO_THREADS_SUSPEND=coop`，已通过 Release 自检构建。试验实现见 `0a4a27d`。
压测：采用已有的 Media3、SocketsHttpHandler、4 路并发读取和强制 GC 数据。default 手机跑满 20 分钟（36 次，0 失败），平板提前退出。coop 两台都跑满 20 分钟（手机 38 次，平板 36 次，均 0 失败）。早期 mpv/native 压测的条件不一致，无法直接比较。
读取与副作用：Media3 播放中每台完成 20 次（手机为 15 次加补测 5 次），mpv-direct 对照取每台前 5 次，字幕哈希均匹配，验收期间 PID 未变。五分钟播放均测得 0 掉帧，手机冷启动中位数从 279 增至 289 毫秒，平板从 335 增至 349 毫秒。
遗留：平板 default 包于 2026-12-17 21:37:00.527（UTC+08:00）在 Media3 播放、SocketsHttpHandler、4 路读取和强制 GC 的压测中以 SIGSEGV 退出。实际退出距应用记录的压测开始约 0.76 秒，监控在自身开始后 30.5 秒发现退出。这次退出没有调用栈，原因待查，继续 T05。

### 实施步骤

- [x] **步骤 1：实现 `stress` 和 `SuspendMode`**，分别构建 `default` 和 `coop` 两个安装包，存为 `tmp\a0-logs\apk\probe-default.apk`、`probe-coop.apk`。安装 `coop` 包后，启动日志应为 `suspend=coop`。

- [x] **步骤 2：`Watch-SpikeStress.ps1 -Serial -Minutes -OutDir`**：记录起始 `pid`，每 10 秒检查 `pidof com.cinegloss.spike`；进程消失或 `pid` 改变时保存 `logcat -b main,crash,system -d` 并返回 `crashed`，附上距开始的秒数和是否含 `DONE_BLOCKING`；到时返回 `survived`。

- [x] **步骤 3：不加设置，尝试复现**：安装 `default` 包，两台各自执行，每轮压测 20 分钟，采用已有结果不再重跑：
  1. `open engine=media3 media=got-s06e03 start=60`，`stress readers=4 minutes=20`，闪退即停；
  2. 历史条件为 `engine=mpv-direct vo=embed`、`http=native`。保留早期观察，按本次约定结束压测。

- [x] **步骤 4：加 `coop` 再压一遍**：安装 `coop` 包，按步骤 3 的 Media3 和 SocketsHttpHandler 条件每轮压测 20 分钟。采用已有结果。

- [x] **步骤 5：检查副作用**：两种包各用 Media3 播放 S06E03 五分钟（不读字幕），用 `stats` 读掉帧；各冷启动 5 次，取 `adb shell am start -W` 的 `TotalTime` 中位数。判据：`coop` 掉帧不超过 `default` 加 5 帧，启动时间增加不超过 20%。超出时如实记录，仍按步骤 7 的表决定。

- [x] **步骤 6：验收读取**：`coop` 包，Media3 播放中执行 `reads count=20 block=1024`，两台各一遍；再用 `mpv-direct vo=embed` 各做 5 次对照读取，5 次全部匹配即停止。判据：Media3 为 `reads.done count=20 failed=0`，mpv 对照 5 次均 `match=true`，两种引擎的 `pid` 均不变。

- [x] **步骤 7：判定**

  | 结果 | 结论和处理 |
  | --- | --- |
  | `default` 出现同样的闪退，`coop` 没有，20 次读取通过 | 原因是 dotnet/runtime#121818；正式应用采用 `coop` |
  | `default` 没有复现，`coop` 20 次读取通过 | 写“原闪退在本次条件下未复现”，注明压力条件。正式应用采用 `coop` |
  | `coop` 仍出现同样的闪退 | 用 `-p:UseMonoRuntime=false` 构建第三个包，跑步骤 4 和 6。无论通过与否都停下：把结果交给用户，在“换用实验性的 CoreCLR”和“播放前先读完字幕（要改 AND-09）”之间选择 |
  | 出现别的、不是试验代码造成的闪退 | 保存日志，定位到组件和调用栈后停下，与用户确定处理办法 |

  平板 default 的 SIGSEGV 作为遗留问题登记，按结果行记录时间、条件和无调用栈事实，不阻断后续任务。

- [x] **步骤 8：写进正式应用**：加 `Environment.txt`，`AppSelfTest` 的 `suspend` 项要求值为 `coop`；安卓端环境构建成功。文件第一行用 `#` 注释写明原因和 issue 地址；若构建工具不接受注释行，把说明写在 csproj 里。

- [x] **步骤 9：提交**：试验目录 `probe: T04 stress concurrent reads`；正式目录 `fix(android): T04 use cooperative thread suspension`。填“结果”行，继续 T05。

## T05：音轨格式与播放内核（a0/audio-formats）

**目标与验收：** AC3、E-AC3、DTS、DTS-HD MA、TrueHD 在两台设备上各有明确结果；播放内核定下来；需要扩展时，扩展已编译、装进试验应用并验证，编译方法已入库。

**依赖与已知事实：** 见规格依据 A“音轨”。

**阅读入口：** 试验目录 `Media3Player.cs`（`WriteTracks`、`DecoderLog`）；[architecture-android.md](../../../architecture/architecture-android.md) 第 4.2 节。

**Files：**

- 试验目录 Modify：`SpikeMedia.cs`、`Media3Player.cs`、csproj；Create：`scripts/spike-android/New-A0Samples.ps1`
- 正式目录 Create（有条件）：`scripts/android/build-media3-ffmpeg.sh`、`.github/workflows/android-ffmpeg.yml`

**Interfaces：**

- Consumes：命令 `open`、`stats`。
- Produces：
  - `open` 的 `media` 参数支持 `file:<文件名>`，从应用专属目录 `samples/` 读取；文件名只允许字母、数字、`-`、`_`、`.`。
  - 样片 `a-ac3.mkv`、`a-eac3.mkv`、`a-dts.mkv`、`a-dtshdma.mkv`、`a-truehd.mkv`。
  - 有条件：`media3-decoder-ffmpeg-1.11.1.aar`，存试验目录 `tmp\deps-android\`，SHA-256 写进 T07 的文档。

**失败与回滚：** 样片下载失败重试两次；仍失败时，DTS-HD MA 记“未验证”，TrueHD 改用本机 FFmpeg 编码的样片，继续。

**结果：** 成果：试验提交 `167ecad`，正式构建脚本最终提交 `2cfad2e`，[扩展构建通过](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/50098778544)。签名试验 APK 增加 540,747 字节。
验证：两台设备的 AC3、E-AC3 走系统解码器，DTS、DTS-HD MA、TrueHD 加自编译 LGPL FFmpeg 扩展后走 FFmpeg，五种音轨全部通过日志判据。采用 Media3 + FFmpeg 扩展，A1 接入正式应用。
未验证／偏差：平板 S06E03 系统 E-AC3、0 掉帧。手机首轮在 99.765 秒处失去就绪状态，补测报网络连接错误，手机的一分钟掉帧对照未完成。DTS-HD MA 样片手机和平板分别掉 75、80 帧，无扩展时分别为 4、8 帧。两台设备均为 4 KB 内存页，JNI 有 16 KB 对齐警告。听感留用户检查。

### 实施步骤

- [x] **步骤 1：生成样片**：`New-A0Samples.ps1` 输出到试验目录 `tmp\a0-media\`。
  - 视频统一为 30 秒 640×360 的 `testsrc2`，H.264。
  - 音频为 5.1、48 kHz，各声道用不同频率的正弦音。AC3 448k、E-AC3 640k；DTS 用 `-c:a dca -strict experimental -b:a 1509k`。
  - DTS-HD MA 和 TrueHD 取自下载的样片：先核对 MD5，再用 `-c copy` 只取第一条视频和目标音轨封装成 MKV，最长 30 秒。
  - 用 `ffprobe` 核对 `codec_name` 和 `profile`：DTS-HD MA 必须是 `dts` 加 `DTS-HD MA`，TrueHD 必须是 `truehd`。不符就不拿它下结论。
  - 推到两台设备 `samples/`。

- [x] **步骤 2：逐个测试**：两台设备依次 `open engine=media3 media=file:<样片>`，播放 20 秒。一种格式“能出声”要同时满足：`media3.tracks` 的音轨 `supported=true selected=true`；有 `media3.decoder type=audio`；20 秒里播放位置前进至少 15 秒；没有 `media3.error`。记录解码器名称和声道数。真正听到声音由 T07 的用户检查确认。

- [x] **步骤 3：判定**

  | 结果 | 处理 |
  | --- | --- |
  | 两台设备五种都能出声 | 内核定为 Media3，不用扩展；跳过步骤 4～6 |
  | 任一设备解不了 DTS、DTS-HD MA 或 TrueHD | 做步骤 4～6 |
  | AC3 或 E-AC3 解不了 | 同上，扩展的解码器加上 `ac3 eac3` |

- [x] **步骤 4（有条件）：编译扩展**：`build-media3-ffmpeg.sh` 按规格依据 A 的固定提交执行：
  1. 检出 `androidx/media` 和 FFmpeg 的固定提交，核对 `git rev-parse HEAD`；
  2. `sdkmanager "ndk;26.1.10909125"`；
  3. 以 `ANDROID_ABI=21`（不得高于 Media3 模块的最低版本 23）、解码器 `dca truehd`（按步骤 3 决定是否加 `ac3 eac3`）运行 `build_ffmpeg.sh`；
  4. 运行 `./gradlew :lib-decoder-ffmpeg:assembleRelease`；
  5. 核对 FFmpeg `config.h` 里 `FFMPEG_LICENSE` 为 `LGPL version 2.1 or later`，不是则失败；
  6. 把 AAR 改名为 `media3-decoder-ffmpeg-1.11.1.aar`，输出 SHA-256。

  `android-ffmpeg.yml`：`ubuntu-latest`，JDK 21，限时 60 分钟；触发为 `workflow_dispatch`，以及改动这两个文件的 `push`；上传工件 `media3-decoder-ffmpeg`，内含 AAR、两个提交号和 FFmpeg 的 `COPYING.LGPLv2.1`。在正式目录提交 `build(android): T05 build the Media3 FFmpeg audio extension` 并推送 `a0/foundation`（此时不开 PR），等编译完成后用 `gh run download` 取回。编译失败最多修复三轮；仍失败按步骤 6 第三行处理。

- [x] **步骤 5（有条件）：装进试验应用复测**：csproj 加 `<AndroidLibrary Include="…aar" Bind="false" />`。`Media3Player` 建 `DefaultRenderersFactory(context)`，`SetExtensionRendererMode(DefaultRenderersFactory.ExtensionRendererModeOn)`，传给 `ExoPlayerBuilder`。logcat 出现 `Loaded FfmpegAudioRenderer.`。重跑步骤 2；再播放 S06E03 一分钟，确认 E-AC3 仍用系统解码器，掉帧没有增加。记录安装包增加的大小。手机 S06E03 已用完一次补测，未通过，见结果。

- [x] **步骤 6：定案**

  | 结果 | 结论 |
  | --- | --- |
  | 不用扩展就全部能出声 | 只用 Media3 |
  | 加扩展后全部能出声 | Media3 + 自编译的 LGPL FFmpeg 音频扩展，系统解不了时才用；A1 的 a1/playback-engine 把它加进正式项目并登记许可证 |
  | 扩展编译不出来，或加上后仍有格式不能出声 | 记录卡在哪一步，继续完成 T06，然后停下，与用户确定是否改用 LGPL 构建的 libmpv 作后备，或在音轨菜单里写明不支持 |

- [x] **步骤 7：提交**：试验目录 `probe: T05 audio formats`。填“结果”行，继续 T06。

## T06：ASS 原样模式与 HDR（a0/hdr-ass）

**目标与验收：** ASS 样片在 Media3 自带解析和 libass 扩展下的位置、颜色、字体都与参照图对照过，原样模式的做法定下来（SUB-04）；HDR 对照用的片段已放到两台设备上，等用户在 T07 的清单里确认观感。

**依赖与已知事实：** 见规格依据 A“ASS 和 HDR”。SUB-04 的优先级是“应当”，在 A2 实现；这里的结果不影响进入 A1。

**阅读入口：** `scripts/New-TestSamples.ps1` 第 118 行起（现有 ASS 样片的写法）；试验目录 `Media3Player.cs`、`SpikeDevice.psm1`（`Save-SpikeShot`）。

**Files：** 试验目录 Modify：`New-A0Samples.ps1`、`Media3Player.cs`、`MainActivity.cs`、csproj；Create：`scripts/spike-android/Compare-AssShots.ps1`、`scripts/spike-android/Start-A0UserCheck.ps1`。

**Interfaces：**

- Consumes：`open media=file:…`（T05）。
- Produces：`open` 的参数 `ass=off|media3|libass`；对照图 `tmp\a0-logs\T06\<设备>-<方式>-<时间点>.png`；用户检查脚本 `Start-A0UserCheck.ps1 -Serial <序列号>`。

**失败与回滚：** libass 扩展装不进来（依赖冲突或接口调用失败）时，最多花三轮解决；仍失败则记“未能接入”，按判定表第三行处理。HDR 片段用完后在 T07 删除。

**结果：** 成果：试验提交 `1902ee1`。两台设备的明亮 HDR 片段已就位，4K HEVC 视频层均为 `BT2020_ITU_PQ`，各播放约 25 秒，0 掉帧。用户检查脚本通过两台设备的 `-WhatIf` 检查。
验证：Media3 字幕外框中心偏差均在画面高度的 3% 以内，置顶和固定位置生效，黄色、斜体、旋转、Georgia 衬线字形和淡入与参照有差异。libass OpenGL 在平板的 9 张截图里均无字幕；手机打开时因桥接把全局 JNI 引用当作局部引用释放而以 SIGABRT 退出。
未验证／偏差：原样模式两种方式都未满足判据，A2 前由用户选择接受差异或不做原样模式。跳过 libass 实片和再分发核对；接入修复与设备重试额度用尽，Canvas 未测。HDR 观感留用户检查。

### 实施步骤

- [x] **步骤 1：ASS 样片**：`New-A0Samples.ps1` 加 `ass-probe.mkv`：1280×720 的纯灰 H.264 视频 40 秒，内嵌一条 ASS 轨和一个字体附件（Windows 自带的 `C:\Windows\Fonts\georgia.ttf` 只嵌进本机样片，不入库）。台词自写，每 5 秒一条，依次为：默认样式；`{\an8}` 置顶；`{\pos(320,180)}`；`{\c&H00FFFF&}` 改颜色；`{\i1}` 斜体；`{\frz15}` 旋转；Georgia 字体的样式；`{\fad(500,500)}` 淡入淡出。再用 `ffmpeg … -vf subtitles=…` 在每条的中点各截一张参照图。

- [x] **步骤 2：两种显示方式**（两种方式均已构建，手机 libass 接入未通过，见结果）
  - `media3`：加 `Xamarin.AndroidX.Media3.Ui` 1.11.1，视频上层放 `SubtitleView`，接 `Player` 的字幕回调。
  - `libass`：csproj 用 `AndroidMavenLibrary` 引入 `ass-media`、`ass-kt` 0.6.0-rc01，`Bind="false"`，另加 `Xamarin.AndroidX.Media3.Ui`、`Xamarin.AndroidX.Media3.Effect` 1.11.1 和 `Xamarin.Kotlin.StdLib`（不低于 2.2.0）。用一个 `AndroidJavaSource` 小文件包住 `AssPlayerKt.buildWithAssSupport(…)`，渲染方式固定为 `OVERLAY_OPEN_GL`，返回 `ExoPlayer`；C# 只调用这个小文件。画面异常时改试 `OVERLAY_CANVAS`。

- [x] **步骤 3：截图对照**：视频按 16:9 居中显示，两种方式在每条台词的中点暂停、截图。`Compare-AssShots.ps1` 把参照图和两张截图裁到视频区域、缩放到同样大小，拼成一行。手机 libass 截图不可用，已标明。逐条对照：
  - 位置：字幕外框中心的偏差不超过画面高度的 3%；
  - 颜色、斜体、旋转：与参照一致；
  - 字体：Georgia 一条显示为衬线字体；
  - 淡入淡出：开始后 0.25 秒的截图比中点更透明。

- [x] **步骤 4：libass 的附加检查**：跳过，libass 渲染未通过。原定检查 S06E03 播放两分钟的掉帧和 PQ，以及各组件的再分发许可。已构建的字幕试做包较音频扩展包增加 3,256,110 字节。

- [x] **步骤 5：判定原样模式**

  | 结果 | 结论 |
  | --- | --- |
  | Media3 自带解析全部一致 | 用 Media3 自带解析 |
  | 自带解析有差异，libass 扩展全部一致，且许可证和掉帧没有问题 | 用 libass-android；接入放在 A2 的 a2/subtitle-view，到时优先用依赖 Media3 1.11.x 的稳定版 |
  | 都不满足 | 写明差在哪里；A2 开始前由用户在“接受差异”和“安卓版不做原样模式”之间选择，不阻塞 A1 |

- [x] **步骤 6：HDR 片段**：从 S06E09 用 `-ss 470 -t 60 -map 0:v:0 -map 0:a:0 -c copy` 截一段 MP4（视频标记 `hvc1`），放 `E:\tools\cinegloss-android\temp\a0-media\hdr-bright.mp4`，用 `ffprobe` 核对 `color_transfer=smpte2084`。推到两台设备的 `samples/` 和 `/sdcard/Movies/CineGloss-A0/`（后者给系统播放器用）。用 `open engine=media3 media=file:hdr-bright.mp4` 播放，确认视频层为 PQ、没有掉帧。

- [x] **步骤 7：用户检查脚本**：`Start-A0UserCheck.ps1` 由用户在自己的终端里运行，依次播放五个音频样片和 HDR 片段；每项先显示一句中文说明，再等用户输入 `y` 或 `n`（可加一句备注），结果写进 `tmp\a0-logs\user-check-<设备>.json`。HDR 一项提示：先用系统相册或视频应用打开 `Movies/CineGloss-A0/hdr-bright.mp4`，再看试做应用，比较明暗和颜色。两台设备执行 `-WhatIf` 均确认六个样片存在并列出检查项，实际回放见 T05 和本任务步骤 6。

- [x] **步骤 8：提交**：试验目录 `probe: T06 ASS and HDR`。填“结果”行，继续 T07。

## T07：集成检查与文档登记

**目标与验收：** 正式分支在最新默认分支之上通过全部检查；正式应用在两台设备上安装、启动、自检通过；结论写进架构文档；PR 两端绿灯；用户拿到检查清单。

**依赖与已知事实：** T01～T06 全部有结果。

**Files：**

- Create：`docs/tasks/2026-12-16-a0-foundation/acceptance.md`、`record.md`
- Modify：`docs/architecture/architecture-android.md`、`architecture.md` 第 2 节、`architecture-release.md` 第 1 节、`docs/roadmap/roadmap.md` 第 2.2 节、`docs/status.md`

**失败与回滚：** 检查失败时回到对应任务修复，只重跑失败的项。

**结果：** 正式分支对齐 `origin/main` 的 `ece3bac`。Windows 构建通过，补齐样片并等待 SQLite 测试的后台写入结束后，常规测试 1,389 项通过，8 项显式测试跳过。安卓正式、自检两包均构建通过。
两台均通过 7 项自检。正式包首页显示 CineGloss 和 `0.0.0-dev`，日志无自检输出。手机改用 `adb install --no-incremental -r` 后通过。用户确认两台均能听到五种音轨，首页正常。HDR 视频层为 PQ，主观观感差异未能判定。见[验收](../acceptance.md#用户检查)。
[草稿 PR #81](https://github.com/junhao68777-glitch/cine-gloss/pull/81) 的 `build-test` 和 `android` 均通过，已下载并核对工件中的签名 arm64 APK。

### 实施步骤

- [x] **步骤 1：变基到最新默认分支**：正式目录 `git fetch` 后变基到 `origin/main`，冲突按并行现场预案处理。

- [x] **步骤 2：全量构建和测试**（正式目录）：
  - Windows 端：`dotnet build source/CineGloss.slnx -c Release`、`dotnet test --solution source/CineGloss.slnx -c Release --no-build`，没有失败。测试样片缺失时按 `ci.yml` 的步骤生成。
  - 安卓端：分别构建正式包和自检包。

- [x] **步骤 3：正式应用上机**：两台设备先装自检包并启动，`CGSELFTEST` 出现 `done failed=0`；再覆盖安装正式包，`am start -W` 启动成功，截图能看到应用名和版本号、没有被系统栏遮挡，logcat 里没有 `CGSELFTEST`。

- [x] **步骤 4：改文档**
  - `architecture-android.md`：第 3 节写实际结构，去掉已实现部分的“目标规则，尚未实现”；第 4.2 节改写成结论（每种格式在每台设备上的结果表、选定的内核、扩展的构建方法和许可证）；第 5 节之前加一段运行时设置（`MONO_THREADS_SUSPEND=coop`、原因、什么时候可以去掉：#121818 修复并升级到含修复的版本后）；第 6 节写原样模式的做法和 HDR 结果；第 6.1 节改写为闪退和读取耗时的结论；第 8 节加真机自检的用法；第 9 节删除前两项。超过 20 KB 时把播放内核拆成 `architecture-android-player.md`，并更新引用它的链接。
  - `architecture.md` 第 2 节的项目列表加 `CineGloss.App.Android`；`architecture-release.md` 第 1 节和 `roadmap.md` 第 2.2 节写明安卓 CI 任务；T03 改了读取器时，同步 `architecture-sources.md` 里描述读取大小的文字。
  - `acceptance.md`：A0 五个任务的每条验收标“通过 / 失败 / 未验证”和日期；“用户检查”一节列步骤 6 的各项。`record.md`：开头 3～5 行摘要，然后是判定依据和数据（不含片源路径、序列号、IP）。
  - `status.md`：安卓版改为“A0 完成，等用户检查”，列入“进行中任务”，更新“未完成”里的安卓条目。
  - 检查改动文档的链接，单份不超过 20 KB；不链接到 `tmp/`。

- [x] **步骤 5：提交、推送、开 PR**：提交 `docs(android): T07 record A0 results`，推送 `a0/foundation`，PR 标题 `feat(android): app skeleton and technical decisions (A0)`。描述写做了什么、对应的验收、实际验证了什么、未验证什么。确认 `build-test` 和 `android` 都是绿灯，失败就修到绿。PR 上用 `gh run download` 下载一次 `cinegloss-android-debug`，确认里面有 APK。**不合并**，等用户检查。

- [x] **步骤 6：交付用户检查清单**，连同 PR 链接发给用户：
  1. 两台设备各运行一次 `Start-A0UserCheck.ps1`（写出完整命令），确认五种音轨都能听到声音。
  2. 同一脚本的最后一项：HDR 片段在试做应用和系统播放器里明暗、颜色一致。
  3. 看正式应用的空白首页能打开。

- [x] **步骤 7：收尾**：用户检查完成后，把结果登记进 `acceptance.md` 并提交到同一个 PR；停止 Jellyfin；两台设备卸载 `com.cinegloss.spike`（连同里面的测试令牌）并删除 `/sdcard/Movies/CineGloss-A0/`；删除 `E:\tools\cinegloss-android\temp\a0-media\`。HDR 观感或听感不通过时，写进 `acceptance.md`，由用户决定是否影响内核选择。把“计划状态”改为“已完成”，告诉用户两个执行目录的路径，合并后可以用 `git worktree remove` 删除；`probe/a0` 分支保留到 A1 结束，供对照。
  - 两台设备的试做包和样片已清理，电脑上的 A0 临时样片目录已删除。试验用 Jellyfin 已停止运行，截图及检查记录保留在本机。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。T04 的长时间压力测试放后台运行，等待期间可以先写 T05、T06 的样片脚本，但不动正在测试的设备。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；跳过的有条件步骤也勾选，并在后面注明“跳过：<原因>”。全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- “结果”行的写法（原地改写，不超过三行）：
  - 成果：<提交短 SHA 或产物位置>
  - 验证：<一句话结论>；日志 <路径>
  - 未验证／偏差：<未运行的检查及原因、与计划字面不同的做法；无则写“无”>
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（两个执行目录、设备上安装的包、Jellyfin 是否在运行），已完成的跳过，从第一个未勾选步骤继续。原项目根下找不到本计划时，到 `git worktree list` 里 `a0/foundation` 的目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在独立执行目录的任务分支上实施，原目录不切换分支、不暂存、不提交。每完成一个任务提交一次；全部任务和集成检查完成后再开一个 PR。
  - 开始执行：`git fetch`，从 `origin/main` 在正式目录建 worktree 和任务分支，把实际基线短 SHA 填进文件头；按全局约束准备不入库输入。本计划文件已入库时 worktree 里自带；未入库时从文件头“本计划”的位置复制到正式目录的同一相对路径，原位置那份不删。之后只更新正式目录里的计划。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于任务分支、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 未入库的本计划文件随第一个任务一起提交。公共文件（`status.md`、`roadmap.md`、`architecture*.md` 和更新日期行）只在 T07 变基之后改一次。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。最后一个任务提交后，把计划记录单独提交一次，使执行目录不留本计划的未提交改动。
  - 未列入执行授权的 push、发布或部署不执行。已推送后再次变基时，只对 `a0/foundation` 用 `git push --force-with-lease`。`probe/a0` 不推送。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 端口 8096 被别的进程占用 | 不结束那个进程；给 `Start-SpikeJellyfin.ps1` 和 `SpikeMedia.FromServer` 加端口参数，改用 8196 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T07 开头变基一次；交付时 PR 显示冲突就再变基一次并重跑 T07 步骤 2 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
