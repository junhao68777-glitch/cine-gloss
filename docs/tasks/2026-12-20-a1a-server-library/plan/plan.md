# A1a 控件、签名、连接服务器和媒体库实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 安卓正式应用有一套照原型做好的控件；本机和 CI 都用发布密钥签名；托管异常、原生崩溃和无响应留下记录，并能在设置里分享日志；能连接 Jellyfin 和 Emby，浏览首页、媒体库、详情页和最近观看，按规则同步。A1b（播放）在本计划合并后开始。

**架构：** 全部安卓代码在 `source/CineGloss.App.Android`：单个 `MainActivity` 用一个页面容器切换各页面（原生 View），导航状态用 Presentation 的 `NavigationStack`；页面绑定 Presentation 现有的 ViewModel，不新写业务逻辑。样式集中在 `Ui/Theme`，页面只用 `Ui/Controls` 里的控件。共享项目只改一处：`ConnectServerViewModel` 的两句平台文字改为可注入。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1（私有工具链 `E:\tools\cinegloss-android`）；最低 API 33；`Xamarin.AndroidX.RecyclerView` 1.4.0.6、`Xamarin.AndroidX.SwipeRefreshLayout` 1.2.0.3、`Xamarin.AndroidX.Core` 1.19.1（版本冲突报 NU1605 时改用依赖要求的最低版本）；Jellyfin 12.4.0、Emby 4.10.3.0（测试服务器）。

**规格：**

- [roadmap-android.md](../../../roadmap/roadmap-android.md) 第 1 节“页面样式怎么保证”和“A1 连接服务器与播放”的前四行：a1/ui-kit、a1/signing-logs、a1/server-connect、a1/library-basic。
- [product-design-android.md](../../../product-design/product-design-android.md) 第 0、1 节、第 2 节 UX-AND-07、第 7 节（设置）；原型 [android.html](../../../product-design/prototypes/android.html)。
- [product-design-sources.md](../../../product-design/product-design-sources.md) 第 1 节和 UX-SRC-18～UX-SRC-25。
- [architecture-android.md](../../../architecture/architecture-android.md) 第 3、7、8、9、10 节。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a1a`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a1a/server-library`；基线：`984e066`

**本计划：** 合并前在 `E:\watch\tmp\worktrees\a1-design\docs\tasks\2026-12-20-a1a-server-library\plan\plan.md`；合并到 `main` 后以 `origin/main` 里的同一相对路径为准；执行开始后以执行目录里的为准。

**创建时间：** 2026-12-20 23:30（UTC+08:00）

**计划状态：** 已完成（2026-12-21，`800bf05`）。

## 开始前用户要做的事

中文字体已定为系统字体，发布密钥和两项 Secrets 已就绪。余下工作需要用户做的事：

1. **挡住局域网对测试服务器的访问**（Emby 联调的前提，约 1 分钟）。Emby 只能监听全部网卡，而系统里有两条允许 `EmbyServer.exe` 入站的规则。在管理员 PowerShell 里运行下面这条；本机访问和 `adb reverse` 不受影响。

   ```powershell
   New-NetFirewallRule -DisplayName "CineGloss test servers 8096" -Direction Inbound -Protocol TCP -LocalPort 8096 -Action Block
   ```

   A1b 也要用这条规则。A1 全部完成后用 `Remove-NetFirewallRule -DisplayName "CineGloss test servers 8096"` 删除。没做这一步时，执行者跳过 Emby，把它记为未验证。
2. 两台设备用 USB 接到电脑，亮屏、解锁、插电。不要在设备上断开现有的 Jellyfin 连接。
3. 在 T10 的 Emby 登录和用户检查时段在场（合计约 30 分钟）。

## 规格依据

### A. 规划时核实的事实（2026-12-20）

**现有安卓工程**

- `source/CineGloss.App.Android` 已有：`AppServices`（注册 `AppDataPaths`、`IUiDispatcher`、`ITimerFactory`、`IClock`、`IDelay`、`IAppLog`=`FileAppLog`、`ISettingsStore`=`JsonSettingsStore`、`SqliteDatabase`）、`MainApplication`、`Home/MainActivity.cs`（`LaunchMode.SingleTask`，主题 `Theme.Material.NoActionBar`，只显示应用名和版本）、`Threading/`、`SelfTest/AppSelfTest.cs`（`-p:CineGlossSelfTest=true` 时编入，logcat 标签 `CGSELFTEST`，每项 `check=<名称> ok=true|false`，最后 `done failed=<n>`）。`AndroidManifest.xml` 只有 `<application android:allowBackup="false" />`。
- 包版本集中在 `source/Directory.Packages.props`（`ManagePackageVersionsCentrally=true`），新包要先在那里登记版本。
- `ProjectDependencyTests` 已登记 `CineGloss.App.Android` → Core、Infrastructure、Presentation。
- 只能用 `-c Release` 构建（Debug 不把程序集打进 APK）。K70 安装要用 `adb install --no-incremental -r`。
- 小米系统默认不允许 `adb` 注入点按，所以自动检查不靠点屏幕，而靠自检包读取启动参数直接打开页面、执行操作（见 B 节）。Release 包不可调试，`run-as` 不可用，应用私有文件只能由自检代码自己检查。
- CI：`.github/workflows/ci.yml` 的 `android` 任务在 `ubuntu-latest` 上装工作负载、`dotnet build … -c Release`，上传 `*-Signed.apk`（目前签调试密钥，本机和 CI 的调试密钥不同）。

**要组装的共享类型（Windows 版 `source/CineGloss.App.Windows/AppServices.cs` 第 47～244 行是对照）**

- 服务器：`MediaServerHttp`、`MediaBrowserClientOptions(deviceName, version, Func<string> deviceId)`（Windows 用 `Environment.MachineName`；安卓改用 `Build.Model`；设备 ID 同 Windows，存在设置里）、`JellyfinClient`、`EmbyClient`、`IMediaServerClients`=`MediaServerClients`、`IServerProbe`=`ServerTypeProbe(MediaServerHttp, IAppLog)`。
- 仓储：`IMediaItemRepository`=`SqliteMediaItemRepository`、`ILibraryRepository`=`SqliteLibraryRepository`、`IMediaServerRepository`=`SqliteMediaServerRepository`、`IWatchHistoryRepository`=`SqliteWatchHistoryRepository`；`MediaServerStates` 启动时从仓储加载（同 Windows 写法）。
- 同步：`ServerImageCache(paths.PostersDirectory, …)`、`ServerPlaybackReporter`（同时注册为 `IPendingProgressReplayer`、`IPlaybackReporter`）、`IServerSyncRunner`=`MediaServerSyncService`、`LibraryChanges`、`LibraryScanner(ILibraryRepository, IMediaIdentifier, IClock)`、`IMediaIdentifier`=`MediaIdentifierChain([new FileNameMediaIdentifier()])`、`LibraryService(repo, scanner, changes, delay, log, path => …, servers, serverRepository)`；`ILibraryService.SyncServers(IReadOnlyCollection<long>? serverRowIds = null)` 是同步入口，`ScanStatusChanged` 报进度。A1 没有本机文件夹，`createWatcher` 传一个什么都不做的实现，不注册 `IMediaProber`、`MetadataService`。
- 浏览：`LibraryImages(paths.PostersDirectory, paths.FramesDirectory, File.Exists)`、`IMediaAvailability`=`MediaAvailabilityService(servers, states, File.Exists)`；`HomeViewModel`、`PosterWallViewModel(MediaKind, …, MediaServerStates?)`、`TitleDetailViewModel(long titleId, …)`、`RecentViewModel`、`ScanIndicatorViewModel`、`ServerNoticeViewModel`、`MediaServerListViewModel`、`ConnectServerViewModel`、`AboutViewModel(string, IAppUpdater)`。构造参数按各自源码；翻译状态参数（`Func<string, VideoTranslationStatus>`）在 A1 一律返回 `new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, false)`，`RecentViewModel` 的可选翻译参数不传。
- `IAppUpdater`：安卓在 A6 之前用一个 `Support = UpdateSupport.NotInstalled`、`CheckAsync` 返回 `null` 的实现。
- `ISecretStore { string? Read(string key); void Write(string key, string value); void Delete(string key); }`（以源码为准）。
- 播放入口 `PlaybackLauncher.Prepare(path, fromStart)` 在 A1b 接入；本计划的“播放”按钮只调用一个页面回调，A1a 里提示“播放在下一步接入”。

**`ConnectServerViewModel` 里的 Windows 文字**（`source/CineGloss.Presentation/MediaServers/ConnectServerViewModel.cs`）

- 第 28 行 `DoneText`：“……，顶栏的扫描标记会显示进度。同步时浏览页照常可用。”
- 第 142 行默认错误：“连不上这个地址。检查地址和端口，以及电脑和服务器是否在同一个网络。”
- “放在 Windows 凭据管理器”只在 Windows 的 XAML 里，不在 ViewModel 里。

**测试服务器**（只在本机的 `E:\watch\tmp\worktrees\media-server\tmp\servers\`，那个 worktree 必须保留）

- Jellyfin 12.4.0：`jellyfin\jellyfin.exe --datadir <servers>\jf-data --cachedir <servers>\jf-cache --logdir <servers>\jf-log`；媒体库是《权力的游戏》第六季（`jf-shows` 里的链接指向 `D:\迅雷云盘\…第六季…`，只读）。
- Emby 4.10.3.0：`emby\system\EmbyServer.exe -programdata <servers>\emby-data`；媒体库是 `media\Movies`、`media\Shows` 里的合成样片。
- 两台共用 `localhost:8096`，**只能轮流运行**；管理员 `cgtest`，都设了密码（规划时写的“密码为空”有误），所以 `cg_connect` 的空密码登录不可用，由用户在设备上手动登录。Emby 实际监听全部网卡，启动前要有“开始前”第 1 项的防火墙规则。就绪判据：Jellyfin `http://localhost:8096/System/Info/Public` 返回 200，Emby `http://localhost:8096/emby/System/Info/Public` 返回 200。设备经 `adb reverse tcp:8096 tcp:8096` 访问，地址填 `http://localhost:8096`。局域网发现经 USB 转发收不到，连接时手动输入地址。
- **余下任务使用 A1a 自己的实例**（执行目录 `tmp/a1a-servers/`，两台设备已登录 Jellyfin 这一台）：
  - Jellyfin：数据目录 `jellyfin-wizard`，缓存 `jf-wizard-cache`，日志 `jf-wizard-log`，只监听 `127.0.0.1`。程序是 `<servers>\jellyfin\jellyfin\jellyfin.exe`（比上面写的多一层目录）。媒体库已备好（2026-12-21）：剧集有《权力的游戏》第 6、7 季 17 集，电影有 6 部真实片名，资料、海报和剧照齐全。视频是 `ui-media/` 里按片名命名的合成样片，时长和画面与真实影片不同；原来的第六季片源已不在 D 盘。另有 3 部电影和 1 部剧是原来的合成样片，其中 `Alpha.Movie`、`Beta.Film`、`CineGloss Demo Show` 没有简介。
  - Emby：数据目录 `emby`，是 `media-server` 那份的副本。
  - 执行者不读取、不解密任何密码或令牌文件（包括 `*.dpapi`）。

**字体**

- 已定（2026-12-20）：只随包 Inter，中文用系统字体（小米上是 MiSans），不随包思源黑体（[architecture-android.md](../../../architecture/architecture-android.md) 第 7 节）。
- Inter 已在 `scripts/deps.lock.json`（用途 `runtime`），`Get-Deps.ps1 -Purpose runtime` 下载到 `$(DepsDir)inter\extracted\InterVariable.ttf`。Windows 工程的引用和缺失检查（`CheckFonts` 目标）在 `source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`，照着写，只引用 Inter。
- 一个 TextView 里英文用 Inter、中文用系统字体，靠 `Typeface.CustomFallbackBuilder`（API 29 起）：主字体 Inter，`SetSystemFallback("sans-serif")`。各字重用 `Font.Builder(...).SetFontVariationSettings("'wght' <值>")` 生成。

**签名**（[.NET for Android 构建属性](https://github.com/dotnet/android/blob/main/Documentation/docs-mobile/building-apps/build-properties.md)，2026-12-20 经 Context7 核实）

- `AndroidKeyStore=true`、`AndroidSigningKeyStore`、`AndroidSigningKeyAlias`、`AndroidSigningStorePass`、`AndroidSigningKeyPass`；口令属性支持 `file:<路径>` 和 `env:<变量>` 前缀，不在构建日志里显示口令。`env:` 不支持 aab，本项目只出 apk。
- PKCS12 密钥库的库口令和密钥口令相同，两个口令属性用同一个文件。

**崩溃记录**

- `ActivityManager.GetHistoricalProcessExitReasons(packageName, pid: 0, maxNum)` 返回 `ApplicationExitInfo` 列表，最新在前；`Reason`、`Timestamp`、`Description`、`Status`、`GetTraceInputStream()`。`REASON_ANR` 的 trace 是文本；`REASON_CRASH_NATIVE` 的 trace 是 tombstone protobuf，可能为空。
- tombstone 字段号（AOSP `system/core/debuggerd/proto/tombstone.proto`，main 分支，2026-12-20 核实）：
  - `Tombstone`：`signal_info`=10（`Signal`），`abort_message`=14（string），`tid`=6（uint32），`threads`=16（`map<uint32, Thread>`，即重复的条目消息：键=1，值=2）。
  - `Signal`：`number`=1（int32），`name`=2，`code`=3（int32），`code_name`=4。
  - `Thread`：`id`=1（int32），`name`=2，`current_backtrace`=4（重复的 `BacktraceFrame`）。
  - `BacktraceFrame`：`rel_pc`=1（uint64），`function_name`=4，`function_offset`=5（uint64），`file_name`=6，`build_id`=8。
  - 出事线程是 `threads` 里键等于 `tid` 的那个。其余字段（寄存器、内存、日志缓冲、打开的文件、内存映射）一律跳过不读。

### B. 本计划的细化决定

- **页面容器**：`MainActivity` 是唯一的浏览 Activity，`ConfigChanges` 包含 `Orientation | ScreenSize | ScreenLayout | SmallestScreenSize | Density | UiMode | Keyboard | KeyboardHidden`，方向和尺寸变化不重建 Activity，由页面重新排版。手机上浏览页固定竖屏（`RequestedOrientation = Portrait`），平板跟随设备。“平板”= `Configuration.SmallestScreenWidthDp >= 600`。
- **系统栏**：`Window.SetDecorFitsSystemWindows(false)`，状态栏、导航栏透明，各页面按 `WindowInsets` 让出高度（UX-AND 第 0 节“系统栏”）；首页和详情页的剧照铺到顶边。
- **返回**：用 `OnBackInvokedDispatcher`（API 33），顺序是对话框、菜单、页面栈（UX-AND-03）；栈空时交给系统。
- **主标签**：手机底部四个：首页、媒体库、最近观看、设置；平板顶部导航同 Windows。页面键沿用 `PageKey`（`Home`、`Movies`、`Tv`、`Recent`、`Detail`、`Settings`）；手机的“媒体库”在 `Movies` 和 `Tv` 之间用分段按钮切换。
- **A1 中暂不出现的入口**：搜索按钮（A5）、首次使用的“添加文件夹”“打开文件”卡片和“媒体库还是空的”里的“添加文件夹”按钮（A4）、后台翻译标记（A3）。设置只有“媒体库”和“关于”两组，其余组由以后的里程碑加。“媒体库”组只有服务器卡片和“连接媒体服务器”，文件夹列表在 A4。
- **同步时机**（UX-AND-41、architecture-android 第 3 节）：`MainActivity.OnStart` 时，若本进程还没同步过、或距上次同步完成超过 10 分钟，且 `ILibraryService.IsScanning` 为假，就调用 `SyncServers()`。判断写成 Presentation 里的纯函数并测试（T04）。下拉刷新也调用 `SyncServers()`，正在同步时不触发。结束提示由 `ScanStatusChanged` 前后的新增数决定：新增 n>0 写“已同步 · 新增 n 部”，0 写“已同步”，失败写“连不上‘名称’，显示上次同步的资料”。
- **图片**：海报、剧照、截帧都是 `ServerImageCache` 存下的本地文件。用 `BitmapFactory` 按控件尺寸取 `InSampleSize` 解码，放在后台线程；内存缓存用 `LruCache`，上限为可用内存的 1/8。不引入图片库。
- **调试入口**（只在自检包里，`#if CINEGLOSS_SELFTEST`）：`MainActivity` 读取启动参数：
  - `cg_page`：`home`、`movies`、`tv`、`recent`、`settings`、`settings-media`、`settings-about`、`connect`、`detail-first`（第一部剧集的详情）、`gallery`（样式页）。
  - `cg_connect=<地址>` 加 `cg_user=<用户名>`：在后台走完连接三步（探测、空密码登录、选全部媒体库、完成），每步结果写 `CGSELFTEST`。
  - `cg_offline=1`：把所有服务器状态设为离线，用来截离线状态。
  - `cg_crash=managed|native`：分别抛一个未处理的托管异常、调用 libc `abort()`。
  - `cg_check=privacy`：执行 T10 的隐私检查。
  - `cg_seed=watch`、`cg_seed=clear`：写入、删除三条示例观看记录（T09 步骤 1）。
  自检包的启动参数在正式包里不存在，正式包不编入这些代码。
- **密钥存储**：`AndroidKeystoreSecretStore` 用 Android Keystore 里别名 `cinegloss-secrets` 的 AES-256-GCM 密钥（不存在时生成，`SetUserAuthenticationRequired(false)`）。每个值单独加密，保存为应用私有目录 `secrets.json` 里的 `{键: base64(12 字节 IV + 密文)}`，写入时先写临时文件再替换。解密失败（例如系统重置了密钥）时当作不存在并删除这一项，写日志 `secrets.unreadable`（只写键名）。
- **签名**：工程属性只在环境变量 `CINEGLOSS_ANDROID_KEYSTORE`、`CINEGLOSS_ANDROID_KEYPASS_FILE` 都不为空时启用，别名固定 `cinegloss`。本机密钥目录 `E:\tools\cinegloss-android\signing\`，文件 `cinegloss-release.p12`、`keypass.txt`。CI 的 Secrets：`ANDROID_KEYSTORE_BASE64`、`ANDROID_KEY_PASSWORD`。

## 全局约束

- 共享项目不引用安卓 API，不加条件编译；唯一的共享改动是 T04 列出的两处，跑 Windows 相关测试。
- 页面代码不写颜色值、字号和间距数字，只用 `Ui/Theme` 的常量和 `Ui/Controls` 的控件；缺控件时先加进 `Ui/Controls`。
- 文案用产品设计文档和原型里的原文；原型与文档不一致时以文档为准。
- 日志字段同 Windows：不写令牌、口令、请求头、完整地址、服务器地址、设备序列号和 IP。
- **界面以原型的数值为准**（T08、T09）：
  - 尺寸单位是 dp（字号 sp），与原型 CSS 的 px 一一对应。计划里的数值与原型不同时以原型 CSS 为准，原型与产品设计文档不同时以文档为准。
  - 不得用“样片资料少”解释差异。确实因为缺资料而无法比较的，写明缺哪个字段、在哪一页。
  - 差异表的每一项只有三种结论：“一致”“已改并复核”“不适用（写原因）”。留有其他结论时，T09 不算完成。
- 允许写入：执行目录内的 `source/CineGloss.App.Android/`、`source/CineGloss.Presentation/MediaServers/ConnectServerViewModel.cs` 及新增的 `source/CineGloss.Presentation/Library/ForegroundSyncPolicy.cs`、`source/tests/CineGloss.Presentation.Tests/` 里对应的测试、`source/Directory.Packages.props`、`scripts/android/`、`.github/workflows/ci.yml`、`docs/`、执行目录的 `tmp/`；仓库外只写 `E:\tools\cinegloss-android\temp\`。
- 签名文件仅供生成、签名和向指定 Secrets 上传使用，其他检查只看文件是否存在。禁止把密钥、口令或其 Base64 写进仓库、日志、计划或提交信息；禁止修改 `media-server` worktree 里除服务器运行时数据以外的文件、修改 `D:\迅雷云盘` 或改动 Windows 宿主。
- 执行目录的不入库输入：
  - 下载的依赖：执行前设 `$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`（与原目录共用），运行 `./scripts/Get-Deps.ps1 -Purpose runtime`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再 `. scripts/android/Use-AndroidToolchain.ps1`。
  - 发布密钥：由执行者生成，存放在工具链的 `signing` 目录，上传到指定仓库 Secrets。
  - 测试服务器：直接使用 `E:\watch\tmp\worktrees\media-server\tmp\servers\`，不复制。
  - A0 试做代码（只读参考，本机分支 `probe/a0`）：`E:\watch\tmp\worktrees\android-a0-probe\source\CineGloss.App.Android.Spike\`。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署等均未授权。
- 验证强度：个人项目，单人使用；T08 起两台设备保留现有数据和 Jellyfin 登录。验证只使用各任务列出的命令与判据，不另加测试框架或额外检查；计划外的发现记为建议交用户。各任务只跑编译和受影响的单元测试；上机、截图、连接真实服务器集中在 T07、T09、T10（T08 只截一次字体）；观感和手动操作写进用户检查清单。
- **A0 的教训**：
  - 每项设备检查有时间上限（写在步骤里），超时按失败处理，失败项只重跑一次。
  - 不做超过 20 分钟的压力测试。
  - 勾选复选框一次只改一处，不用批量替换。
  - 需要用户在场的步骤在步骤开头写“用户在场”。
  - 推荐执行者推理强度 `high`。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、移入本计划文件、交付前变基到最新默认分支。
- 允许的操作：
  - 在全局约束列出的位置读写、复制和删除本计划产生的文件。
  - NuGet 还原；运行 `Get-Deps.ps1`。
  - 启动和停止 `media-server` worktree 里的 Jellyfin、Emby 程序，数据目录用执行目录的 `tmp/a1a-servers/`（只停自己启动的进程，轮流占用 8096）。Emby 只在“CineGloss test servers 8096”规则存在、已启用且动作为 Block 时启动，防火墙规则只读查询，不新建、不修改。
  - 对两台设备：`uiautomator dump`、`input tap`、`input swipe`、`input keyevent`，只用来操作和测量本应用。
  - 对两台设备：`adb install --no-incremental -r`、`adb uninstall com.cinegloss.app`（A0 的调试签名包换成发布签名前必须卸载）、`reverse`、`am start`、`am force-stop`、`screencap`、`exec-out`、`logcat`、`wm size`、`wm density`、`dumpsys`、`getprop`、`pidof`；T08 起不再 `pm clear` 或卸载应用，以保留 Jellyfin 登录；平板截横屏时临时改 `settings put system accelerometer_rotation` 和 `user_rotation`，截完恢复自动旋转。
  - 推送分支 `a1a/server-library`（变基后用 `--force-with-lease`）、开一个 PR、更新它的描述、读取 CI 结果，T10 完成后用 `gh pr ready` 转为正式（不合并），用 `gh run download` 取回 CI 产出的 APK；用 `gh secret list` 查看 Secrets 名称（不读值）。
  - 用户已单独授权在工具链的 `signing` 目录生成发布密钥并上传到本仓库的两个 Android 签名 Secrets。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。T07 步骤 2 所需的发布密钥未就绪时停在该步骤。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 系统重置 Keystore（清除锁屏、换机还原）后旧密文解不开 | 当作没有登录，服务器显示“登录失效”，可以重新登录，不闪退 | T05 自检 `secrets.unreadable_is_missing` |
| 第一次同步时服务器关着 | 媒体库写“没能连上‘名称’”、原因和“重试”，不闪退（UX-AND-43） | T09 步骤 6 的离线截图和 T10 用户检查第 3 项 |
| 发布签名的 APK 覆盖 A0 的调试签名包 | 安装失败；按授权先卸载再装，装好后数据从空开始 | T07 步骤 2 |
| 托管异常消息里带服务器地址 | 写日志前去掉 URL 和 IP | T02 单元测试 `Redacts_urls_and_ips`、T10 隐私检查 |
| tombstone 为空或字段缺失 | 只写一条 `app.exit`（原因 `crash_native`），不抛异常 | T02 自检 `tombstone.empty` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `scripts/android/New-SigningKey.ps1` | 用户运行：提示输入口令，生成密钥库和口令文件，打印上传 Secrets 的命令 | T01 |
| `scripts/android/Use-AndroidToolchain.ps1` | 加：密钥文件存在时设两个签名环境变量 | T01 |
| `source/CineGloss.App.Android/CineGloss.App.Android.csproj` | 签名属性、新包、字体和资源 | T01、T03、T05、T06 |
| `.github/workflows/ci.yml` | 安卓任务从 Secrets 还原密钥并签名 | T01 |
| `source/CineGloss.App.Android/Diagnostics/CrashRecorder.cs` | 挂三个托管异常处理器，写 `app.crash` | T02 |
| `source/CineGloss.App.Android/Diagnostics/LogRedaction.cs` | 去掉文本里的 URL 和 IP（纯函数） | T02 |
| `source/CineGloss.App.Android/Diagnostics/ExitHistoryReader.cs` | 读 `ApplicationExitInfo`，写 `app.native_crash`、`app.anr`、`app.exit` | T02 |
| `source/CineGloss.App.Android/Diagnostics/TombstoneSummary.cs` | 从 tombstone protobuf 取信号、中止消息、出事线程名和调用栈 | T02 |
| `source/CineGloss.App.Android/Diagnostics/LogSharing.cs` | 打包 `logs/` 为 zip，经 `FileProvider` 分享 | T02 |
| `source/CineGloss.App.Android/Resources/xml/file_paths.xml` | `FileProvider` 可分享的缓存子目录 | T02 |
| `source/CineGloss.App.Android/Ui/Theme/*.cs` | 颜色、字号、间距、圆角、动效时长、字体 | T03 |
| `source/CineGloss.App.Android/Ui/Controls/*.cs` | 全部控件 | T03 |
| `source/CineGloss.App.Android/Resources/drawable/ic_*.xml` | 由原型图标转成的矢量图 | T03 |
| `source/CineGloss.App.Android/SelfTest/StyleGalleryPage.cs` | 只在自检包里的样式页 | T03 |
| `source/CineGloss.Presentation/MediaServers/ConnectServerViewModel.cs` | 平台文字可注入 | T04 |
| `source/CineGloss.Presentation/Library/ForegroundSyncPolicy.cs` | 回到前台是否同步的判断 | T04 |
| `source/tests/CineGloss.Presentation.Tests/MediaServers/ConnectServerViewModelTests.cs` | 加平台文字测试 | T04 |
| `source/tests/CineGloss.Presentation.Tests/Library/ForegroundSyncPolicyTests.cs` | 同步判断测试 | T04 |
| `source/CineGloss.App.Android/Secrets/AndroidKeystoreSecretStore.cs` | `ISecretStore` 的 Keystore 实现 | T05 |
| `source/CineGloss.App.Android/Pages/Settings/*.cs` | 设置框架、媒体库组、关于组 | T05 |
| `source/CineGloss.App.Android/Pages/Connect/ConnectServerPage.cs` | 连接媒体服务器三步 | T05 |
| `source/CineGloss.App.Android/AppServices.cs` | 注册服务器、仓储、同步、浏览相关服务 | T05、T06 |
| `source/CineGloss.App.Android/Shell/*.cs` | 页面容器、导航栏、系统栏、返回、提示条、同步标记 | T06 |
| `source/CineGloss.App.Android/Pages/Home/*.cs`、`Pages/Library/*.cs`、`Pages/Detail/*.cs`、`Pages/Recent/*.cs` | 浏览页面 | T06 |
| `source/CineGloss.App.Android/Ui/Images/BitmapLoader.cs` | 按尺寸解码本地图片、内存缓存 | T06 |
| `source/CineGloss.App.Android/SelfTest/*.cs` | 新增自检项和调试入口 | T02、T05、T06、T07 |
| `source/CineGloss.App.Android/Ui/Theme/*.cs`、`Ui/Controls/*.cs`、`SelfTest/StyleGalleryPage.cs` | 按原型修正字体、字号和控件 | T08 |
| `source/CineGloss.App.Android/Shell/*.cs`、`Pages/**/*.cs`、`SelfTest/*.cs` | 按原型修正页面；示例观看记录 | T09 |
| `docs/tasks/2026-12-20-a1a-server-library/ui-parity.md` | 界面差异表：每项的结论 | T09 |
| `source/CineGloss.App.Android/SelfTest/SelfTestDiagnostics.cs` | 隐私检查的判据输出 | T10 |
| `docs/…` 规格的“尚未实现”标注、`docs/tasks/2026-12-20-a1a-server-library/acceptance.md`、`docs/status.md` | 文档登记 | T07、T10 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 发布签名（本机和 CI） | 无 | 签名脚本、工具链脚本、csproj 签名属性、ci.yml |
| T02 | 崩溃记录和日志分享的后台部分 | 无 | `Diagnostics/`、`Resources/xml/`、清单的 provider、自检 |
| T03 | 主题、字体、控件、图标、样式页 | 无 | `Ui/`、`Resources/drawable/`、样式页 |
| T04 | 共享层两处改动和测试 | 无 | 上表 T04 的四个文件 |
| T05 | 密钥存储、设置框架、连接服务器 | T02、T03、T04 | `Secrets/`、`Pages/Settings/`、`Pages/Connect/`、`AppServices.cs` |
| T06 | 导航骨架和浏览页面、同步时机 | T03、T04、T05 | `Shell/`、`Pages/Home|Library|Detail|Recent/`、`Ui/Images/` |
| T07 | 第一轮集成检查、草稿 PR | T01～T06 | 见 T07 |
| T08 | 主题和控件按原型修正 | T07 | `Ui/`、样式页 |
| T09 | 页面按原型修正，逐项对照 | T08 | `Shell/`、`Pages/`、`SelfTest/`、`ui-parity.md` |
| T10 | Emby 联调、隐私检查、用户检查、文档登记、PR 转正式 | T09 | 见 T10 |

## T01：发布签名

**目标与验收：** 设置了两个签名环境变量时，`dotnet build … -c Release` 产出的 APK 用发布密钥签名；没设置时照旧用调试密钥，构建不失败。CI 拿到 Secrets 时用发布密钥签名，拿不到时用调试密钥。密钥、口令和 Base64 不出现在仓库和构建日志里。

**依赖与已知事实：** 见规格依据 A“签名”和 B“签名”。`keytool` 在 `E:\tools\cinegloss-android\jdk\bin\keytool.exe`；`apksigner` 在 `E:\tools\cinegloss-android\android-sdk\build-tools\36.0.0\apksigner.bat`。

**阅读入口：** `source/CineGloss.App.Android/CineGloss.App.Android.csproj`；`scripts/android/Use-AndroidToolchain.ps1`；`.github/workflows/ci.yml` 的 `android` 任务。

**Files：**

- Create：`scripts/android/New-SigningKey.ps1`
- Modify：`scripts/android/Use-AndroidToolchain.ps1`、`source/CineGloss.App.Android/CineGloss.App.Android.csproj`、`.github/workflows/ci.yml`
- Test：构建命令和 `apksigner verify --print-certs`
- 允许写入：上述文件。
- 密钥生成获用户授权后，密钥库和口令文件写入 `E:\tools\cinegloss-android\signing\`。

**Interfaces：**

- Consumes：不适用。
- Produces：环境变量 `CINEGLOSS_ANDROID_KEYSTORE`、`CINEGLOSS_ANDROID_KEYPASS_FILE`；Secrets `ANDROID_KEYSTORE_BASE64`、`ANDROID_KEY_PASSWORD`。

**失败与回滚：** 修复后重跑本任务检查。本任务先验证调试签名回退路径，发布签名在 T07 步骤 2 验证。

**结果：** 签名配置、CI 回退和密钥生成脚本已实现。本机 Release 构建成功，APK 使用调试证书验证通过（SHA-256 `4081dc18f01f0d399345fccd11be610f6d4b03931dbb2a15d7201ee054c3f4bc`）。首次运行密钥生成命令时被自动审批拦截。用户在本机生成密钥后，执行者已上传两个 Actions Secrets。本机正式包和自检包均通过发布证书校验，见[验收记录](../acceptance.md)。提交 `7df3782`。

### 实施步骤

- [x] **步骤 1：检查开始条件**：两台设备 `adb devices` 可见；看不到时先做不需要设备的任务，T03 步骤 1 之前再查。
- [x] **步骤 2：工程属性**：在 csproj 加一个 `PropertyGroup`，条件为 `'$(CINEGLOSS_ANDROID_KEYSTORE)' != '' and '$(CINEGLOSS_ANDROID_KEYPASS_FILE)' != ''`，设 `AndroidKeyStore=true`、`AndroidSigningKeyStore=$(CINEGLOSS_ANDROID_KEYSTORE)`、`AndroidSigningKeyAlias=cinegloss`、`AndroidSigningStorePass=file:$(CINEGLOSS_ANDROID_KEYPASS_FILE)`、`AndroidSigningKeyPass=file:$(CINEGLOSS_ANDROID_KEYPASS_FILE)`。
- [x] **步骤 3：`Use-AndroidToolchain.ps1`**：末尾加：`$signing = Join-Path $toolchainRoot 'signing'`；`cinegloss-release.p12` 和 `keypass.txt` 都存在时设两个环境变量，否则把两个变量清空，并输出一行“Android release key not found; builds use the debug key.”。
- [x] **步骤 4：`New-SigningKey.ps1`**（用户已在本机运行脚本，执行者上传 Secrets）：
  - 参数 `-Root`（默认 `$env:CINEGLOSS_ANDROID_TOOLCHAIN`）。目标目录 `<Root>\signing`；`cinegloss-release.p12` 已存在时抛出 “Release key already exists; never regenerate it.” 并退出。
  - `Read-Host -AsSecureString` 读两次口令，不一致或少于 12 个字符时报错退出。口令转成明文后只写进 `<Root>\signing\keypass.txt`（UTF-8 无 BOM，APK 签名工具依次读取两行相同口令），不打印。
  - 调用 `keytool -genkeypair -keystore <p12> -storetype PKCS12 -alias cinegloss -keyalg RSA -keysize 4096 -validity 36500 -dname "CN=CineGloss" -storepass:file <keypass.txt> -keypass:file <keypass.txt>`。
  - 最后打印两条命令让用户自己运行（脚本不运行，不打印 Base64）：
    - `[Convert]::ToBase64String([IO.File]::ReadAllBytes('<p12>')) | gh secret set ANDROID_KEYSTORE_BASE64`
    - `Get-Content -Encoding utf8 -TotalCount 1 '<keypass.txt>' | gh secret set ANDROID_KEY_PASSWORD`
  - 发布签名的生成和上传在 T07 步骤 2 前检查。
- [x] **步骤 5：CI**：`android` 任务在构建前加一步 “Restore release key”，`env` 取两个 Secrets；两个都非空时把 Base64 解码到 `$RUNNER_TEMP/cinegloss-release.p12`，口令写到 `$RUNNER_TEMP/keypass.txt`（两行相同口令，分别供密钥库和密钥读取），再把两个路径写进 `$GITHUB_ENV`；任一为空时输出 “Release key unavailable; using the debug key.”。构建之后加一步 `if: always()` 删除这两个文件。不在任何 `run` 里 `echo` 口令或 Base64。
- [x] **步骤 6：本机构建检查并提交**：运行目录为执行目录。

```powershell
$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'; . scripts/android/Use-AndroidToolchain.ps1
dotnet build source/CineGloss.App.Android -c Release
```

预期：成功。密钥文件不存在时输出上面的提示，APK 用调试密钥；已存在时 `apksigner verify --print-certs <apk>` 的 `Signer #1 certificate DN` 为 `CN=CineGloss`。构建日志里搜 `keypass` 文件内容（不读文件，只搜 `-storepass`、`StorePass=` 后跟明文的模式）匹配 0 次。

## T02：崩溃记录和日志分享的后台部分

**目标与验收：** 未处理的托管异常写一条 `app.crash` 并落盘；启动后读系统记录的退出原因，原生崩溃写 `app.native_crash`（信号、中止消息、出事线程名、最多 32 帧调用栈），无响应写 `app.anr`（主线程段最多 200 行），其他原因写 `app.exit`；同一条记录不重复写。日志可以打成 zip 并用系统分享发出。

**依赖与已知事实：** 规格依据 A“崩溃记录”；[architecture-android.md](../../../architecture/architecture-android.md) 第 8 节。`FileAppLog` 在 `source/CineGloss.Infrastructure`，`IAppLog.Write(string eventName, …)` 的签名以源码为准；字段只写有记录的、不能识别个人的值。

**阅读入口：** `source/CineGloss.Core` 里的 `IAppLog`；`source/CineGloss.Infrastructure` 里的 `FileAppLog`（文件名 `cinegloss-yyyyMMdd.log`，保留 7 天）；`source/CineGloss.App.Android/MainApplication.cs`；`SelfTest/AppSelfTest.cs`。

**Files：**

- Create：规格“文件职责”表 T02 行的文件。
- Modify：`MainApplication.cs`（创建服务后注册 `CrashRecorder`，后台启动 `ExitHistoryReader`）、`AndroidManifest.xml`（`androidx.core.content.FileProvider`，authority `com.cinegloss.app.files`，`exported=false`，`grantUriPermissions=true`，元数据指向 `file_paths.xml` 的 `cache-path name="share" path="share/"`）、csproj（`Xamarin.AndroidX.Core`）、`Directory.Packages.props`、`SelfTest/AppSelfTest.cs`。
- Test：`LogRedaction` 的单元测试放不进现有测试项目（App.Android 没有测试项目），改为自检项；规则简单，自检覆盖即可。
- 允许写入：上述文件。
- 禁止写入：共享项目。

**Interfaces：**

- Produces：
  - `static class LogRedaction { static string Redact(string text); }`：把 `scheme://…` 到空白为止的整段换成 `<url>`，IPv4（四段数字）换成 `<ip>`。
  - `sealed class CrashRecorder { static void Install(IAppLog log); }`
  - `sealed class ExitHistoryReader(Context context, IAppLog log, ISettingsStore settings) { Task RunAsync(CancellationToken ct); }`：已处理的最新时间存进设置。设置模型里没有合适字段时，在 `App.Android` 用单独的小文件 `exit-history.txt`（应用私有目录，只存一个毫秒时间戳）保存，不改共享的设置模型。
  - `sealed record TombstoneSummary(int Signal, string? SignalName, string? AbortMessage, string? ThreadName, IReadOnlyList<string> Frames) { static TombstoneSummary? TryParse(ReadOnlySpan<byte> data); }`：每帧格式 `#nn pc <rel_pc 十六进制> <file_name> (<function_name>+<offset>) (BuildId: <build_id>)`，缺的部分省略；最多 32 帧。
  - `static class LogSharing { static Intent CreateShareIntent(Context context, string logsDirectory); }`：zip 写到 `cacheDir/share/cinegloss-logs-yyyyMMdd-HHmmss.zip`，先删掉该目录里的旧 zip；`ACTION_SEND`、类型 `application/zip`、`FLAG_GRANT_READ_URI_PERMISSION`，用 `Intent.CreateChooser` 包一层。
- Consumes：不适用。

**失败与回滚：** 纯本地代码，修复后重跑本任务检查。

**结果：** 托管崩溃记录、退出历史读取、tombstone 摘要、日志分享和自检项已实现。Release 与自检 Release 构建均通过，真机自检留到 T07。提交 `d5a0692`。

### 实施步骤

- [x] **步骤 1：`LogRedaction` 和 `CrashRecorder`**：三个处理器是 `AppDomain.CurrentDomain.UnhandledException`、`AndroidEnvironment.UnhandledExceptionRaiser`（只记录，不设 `Handled`）、`TaskScheduler.UnobservedTaskException`（记录后 `SetObserved()`，不让进程退出）。字段：`type`、`message`（经 `Redact`）、`stack`（经 `Redact`）、`source`（三选一）。写完立即落盘（`FileAppLog` 不缓冲时直接写；有缓冲时调用它的刷新方法）。
- [x] **步骤 2：`TombstoneSummary.TryParse`**：手写 protobuf 读取：varint、64 位、长度前缀、32 位四种线型；只进入 `signal_info`、`threads`（条目的值）和 `current_backtrace`，其他字段按线型跳过；任何越界返回 `null`。
- [x] **步骤 3：`ExitHistoryReader`**：`GetHistoricalProcessExitReasons(PackageName, 0, 5)`，跳过时间不晚于已处理时间的项，从旧到新处理；`REASON_CRASH_NATIVE` 读流后 `TryParse`，为空时写 `app.exit`（原因 `crash_native`）；`REASON_ANR` 读文本，从 `"main"` 那一行起取到下一个空行，最多 200 行，经 `Redact`；其他原因写 `app.exit`（`reason`、`status`、`time`）。全部处理完再写时间戳。
- [x] **步骤 4：自检项**（加进 `AppSelfTest`）：
  - `redact.url_ip`：`Redact("GET http://192.168.1.5:8096/Items?api_key=x failed at 10.0.0.2")` 等于 `"GET <url> failed at <ip>"`。
  - `tombstone.parse`：用代码拼出一段合成 tombstone（`tid`=7，`signal_info{number=6,name="SIGABRT"}`，`abort_message="boom"`，`threads{7: {id=7,name="main",current_backtrace=[{rel_pc=0x1234,function_name="abort",file_name="/apex/libc.so",build_id="ab"}]}}`，另加一个键为 8 的线程和一个字段号 17 的长度前缀字段作干扰），断言 `Signal==6`、`AbortMessage=="boom"`、`ThreadName=="main"`、`Frames[0]` 以 `#00 pc 1234 /apex/libc.so (abort` 开头。
  - `tombstone.empty`：空字节和截断字节都返回 `null`，不抛异常。
  - `share.zip`：在临时目录放两个日志文件，`CreateShareIntent` 生成的 zip 里有这两个文件；不实际弹出分享界面（自检只调用打包部分，打包写成 `LogSharing.CreateZip(string logsDirectory, string outputDirectory) -> string` 供自检调用）。
- [x] **步骤 5：编译并提交**：`dotnet build source/CineGloss.App.Android -c Release` 和 `… -p:CineGlossSelfTest=true -o tmp/selftest` 都成功。上机运行在 T07。

## T03：主题、字体、控件、图标、样式页

**目标与验收：** 原型里出现的全部颜色、字号、间距、圆角、动效都有对应常量；全部控件可用；自检包的样式页列出每个控件的各种状态。截图与参考图对照、用户确认在 T07。

**依赖与已知事实：**

- 原型 `docs/product-design/prototypes/android.html`：`:root` 和 `<style>` 里的颜色、尺寸（CSS px = dp）；图标是 `const P={…}` 里 24×24 视口的路径，由 `.ic` 样式描边（描边宽度、端点、填充以原型 CSS 为准）。
- [product-design-visual.md](../../../product-design/product-design-visual.md) 的配色、字号层级、按钮、卡片、焦点、动效；[product-design-android.md](../../../product-design/product-design-android.md) 第 0 节（按下缩到 97%、不做倾斜和高光、横排卡片手指滑动）。
- 字体做法见规格依据 A“字体”：只随包 Inter，不随包思源黑体。

**阅读入口：** 原型的 CSS 和 `shell()`、各页面绘制函数；Windows 版主题资源 `source/CineGloss.App.Windows/Themes/`（只对照数值，不复制 XAML）。

**Files：**

- Create：
  - `Ui/Theme/Palette.cs`（颜色）、`Ui/Theme/Dimens.cs`（dp 常量和 `Dp(Context, float)` 换算）、`Ui/Theme/TextStyles.cs`（字号层级：大小、字重、行高；`Apply(TextView, TextStyle)`）、`Ui/Theme/Fonts.cs`（启动时建好各字重的 `Typeface` 并缓存）、`Ui/Theme/Motion.cs`（时长、插值器、按下缩放）。
  - `Ui/Controls/`：`PillButton`（主、次、文字三种，含禁用和加载中）、`IconButton`、`SegmentedControl`、`PosterCard`（海报、左上角状态、右下角评分、离线变灰、占位）、`WideCard`（继续观看、截帧和进度）、`HeroBanner`（剧照、渐变、标题、按钮）、`EpisodeRow`、`EpisodeCard`、`Chip`、`CountPill`、`ListRow`（设置行：图标、标题、说明、右箭头或开关或按钮）、`Toggle`、`TextField`（含错误文字）、`Dialog`（确认框，平板居中宽 520）、`FullPageSheet`（手机整页、平板对话框）、`PopupMenu`、`Toast`、`Banner`（离线、登录失效）、`SkeletonBlock`（灰色占位，带闪光）、`Spinner`、`EmptyState`、`SectionHeader`、`StepIndicator`（连接三步）、`NavBar`（手机底部）、`TopNav`（平板顶部）。
  - `Resources/drawable/ic_<名称>.xml`：原型 `P` 里用到的每个图标一份 `<vector>`，`viewportWidth/Height=24`，`pathData` 用原型原文，`strokeColor` 用 `@android:color/white`、按需着色。
  - `SelfTest/StyleGalleryPage.cs`：纵向滚动，分节列出全部控件及其状态（正常、按下、禁用、加载中、错误、离线）。
- Modify：csproj（字体：用 `AndroidAsset` 引用 `$(DepsDir)` 里的字体，`Link` 到 `Assets/fonts/`；照 Windows 加缺失检查目标，文件不存在时报错 “Fonts missing; run scripts/Get-Deps.ps1 -Purpose runtime.”）、`Directory.Packages.props`（本任务若用到 RecyclerView 则登记）。
- 允许写入：上述文件。
- 禁止写入：页面文件（T05、T06 的）。

**Interfaces：**

- Produces：`Palette`、`Dimens`、`TextStyles`、`Fonts`、`Motion` 的公开常量和方法；各控件类的公开构造函数 `(Context context)` 和设置内容的属性或方法，名称由实施者定，但后续任务只通过这些控件出界面。
- Consumes：不适用。

**失败与回滚：** 纯本地代码，修复后重跑本任务检查。

**结果：** 主题、图标、控件和样式页源码已实现。普通与自检 Release 构建通过，样式页入口随 T06 接入。已按设备尺寸导出参考图，两台设备上的样式页均能打开。提交 `1c82557`。

### 实施步骤

- [x] **步骤 1：导出参考图**：两台设备各运行 `adb shell wm size` 和 `adb shell wm density`，dp 尺寸 = 像素 × 160 ÷ density（取整）。运行 `pwsh -NoProfile -Command "& ./scripts/android/Export-PrototypeShots.ps1 -Phone <宽>x<高> -Tablet <宽>x<高> -Font sys|noto -OutDir tmp/android-ref"`，得到 32 张参考图（时间上限 5 分钟）。
- [x] **步骤 2：主题和字体**：数值逐项取自原型 CSS；`Fonts` 按规格依据 A“字体”建 `CustomFallbackBuilder`，字重至少 400、500、600、700。
- [x] **步骤 3：图标**：转换原型 `P` 里的图标，保留原名（`ic_back`、`ic_play` 等）。
- [x] **步骤 4：控件**：每个控件只用主题常量；按下缩到 97%，时长取 `Motion`；所有可点控件有无障碍标签（`ContentDescription`）。
- [x] **步骤 5：样式页**：自检包里 `cg_page=gallery` 打开。
- [x] **步骤 6：编译并提交**：两种构建都成功；`git grep -nE "Color\.(Rgb|Argb|ParseColor)|TextSize\s*=|SetTextSize" -- source/CineGloss.App.Android ':!source/CineGloss.App.Android/Ui/Theme'` 无匹配（之前已有的 `Home/MainActivity.cs` 会在 T06 被替换，T06 之后再查）。

## T04：共享层两处改动和测试

**目标与验收：** `ConnectServerViewModel` 的两句 Windows 文字可由宿主替换，Windows 不传时文字不变；回到前台是否同步由一个纯函数判断。

**依赖与已知事实：** 规格依据 A“`ConnectServerViewModel` 里的 Windows 文字”；B“同步时机”。现有测试 `source/tests/CineGloss.Presentation.Tests/MediaServers/` 里已有该 ViewModel 的测试（文件名以实际为准）。

**阅读入口：** `source/CineGloss.Presentation/MediaServers/ConnectServerViewModel.cs` 第 10～30 行和第 135～145 行；现有测试的构造写法。

**Files：**

- Modify：`source/CineGloss.Presentation/MediaServers/ConnectServerViewModel.cs`
- Create：`source/CineGloss.Presentation/Library/ForegroundSyncPolicy.cs`、`source/tests/CineGloss.Presentation.Tests/Library/ForegroundSyncPolicyTests.cs`
- Test：现有 `ConnectServerViewModel` 测试文件加两条；`ForegroundSyncPolicyTests`
- 允许写入：上述文件。
- 禁止写入：Windows 宿主（不传新参数即可保持原文字）。

**Interfaces：**

- Produces：
  - `public sealed record ConnectServerTexts(string ProgressHint, string ThisDevice) { public static ConnectServerTexts Windows { get; } = new("顶栏的扫描标记会显示进度", "电脑"); }`；`ConnectServerViewModel` 构造函数末尾加可选参数 `ConnectServerTexts? texts = null`（null 用 `Windows`）。`DoneText` = `$"正在同步 {n} 部影片，{texts.ProgressHint}。同步时浏览页照常可用。"`；默认错误 = `$"连不上这个地址。检查地址和端口，以及{texts.ThisDevice}和服务器是否在同一个网络。"`。
  - `public static class ForegroundSyncPolicy { public static readonly TimeSpan Interval = TimeSpan.FromMinutes(10); public static bool ShouldSync(DateTimeOffset? lastCompleted, DateTimeOffset now, bool isSyncing); }`：`isSyncing` 为真返回假；`lastCompleted` 为空返回真；否则 `now - lastCompleted > Interval`。
- Consumes：不适用。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 默认文案保持 Windows 原文，安卓可注入设备和同步提示。前台同步间隔测试及连接流程定向测试共 17 项通过，其中平台文案测试已覆盖到连接完成。提交 `5aa74d4`。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `Default_texts_keep_windows_wording`：不传 `texts` 时，连不上的错误文字含“电脑和服务器”。
  - `Platform_texts_replace_device_and_hint`：传 `new ConnectServerTexts("页面顶部的“同步中”标记会显示进度", "这台设备")`，错误文字含“这台设备和服务器”，`DoneText` 含“页面顶部的“同步中”标记会显示进度”。
  - `ForegroundSyncPolicyTests`：`ShouldSync(null, now, false)` 为真；`ShouldSync(now - 10 分钟, now, false)` 为假；`ShouldSync(now - 10 分 1 秒, now, false)` 为真；`ShouldSync(null, now, true)` 为假。
- [x] **步骤 2：实现**：按 Interfaces。
- [x] **步骤 3：运行测试并提交**：

```powershell
dotnet test --project source/tests/CineGloss.Presentation.Tests -c Release --filter "FullyQualifiedName~ConnectServer|FullyQualifiedName~ForegroundSyncPolicy"
```

预期：通过，退出码 0。系统 SDK（`C:\Program Files\dotnet`）运行即可，不需要安卓工具链；若当前会话已加载安卓工具链，新开一个 PowerShell 运行。

## T05：密钥存储、设置框架、连接服务器

**目标与验收：** 令牌加密存在设备上；设置页手机是分组列表、平板左右分栏（UX-AND-44），有“媒体库”“关于”两组；能走完连接三步、看到服务器列表、断开、登录失效后重新登录；“关于”里有版本、源码链接和“分享日志”（UX-AND-45）；允许 HTTP 地址。

**依赖与已知事实：** 规格依据 A“要组装的共享类型”“测试服务器”；B“密钥存储”“A1 中暂不出现的入口”；[product-design-sources.md](../../../product-design/product-design-sources.md) 第 1 节；原型的 `drawConnect`、`drawSet`、`groupBody`。

**阅读入口：** `ConnectServerViewModel`（`ConnectStep { Find, Login, Libraries, Done }`、`StartAsync`、`NextAsync`、`LoginAsync(password)`、`CanFinish`）；`MediaServerListViewModel`；`AboutViewModel`；Windows 的连接对话框和设置页代码（只对照行为）。

**Files：**

- Create：`Secrets/AndroidKeystoreSecretStore.cs`、`Updates/NoAppUpdater.cs`、`Pages/Settings/SettingsPage.cs`、`Pages/Settings/MediaSettingsSection.cs`、`Pages/Settings/AboutSection.cs`、`Pages/Connect/ConnectServerPage.cs`
- Modify：`AppServices.cs`（规格依据 A 列出的服务器、仓储、同步相关注册，`ISecretStore`、`IAppUpdater`、`ConnectServerTexts` 安卓版、`MediaBrowserClientOptions` 用 `Build.Model`）、`AndroidManifest.xml`（`android:usesCleartextTraffic="true"`、`INTERNET`、`ACCESS_NETWORK_STATE`）、`SelfTest/AppSelfTest.cs`（自检项和 `cg_connect`）
- Test：自检项
- 允许写入：上述文件。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T03 的控件；T04 的 `ConnectServerTexts`；T02 的 `LogSharing.CreateShareIntent`。
- Produces：`SettingsPage`（参数选初始分组 `media` 或 `about`）、`ConnectServerPage`（完成或取消时回调）；T06 的页面容器用它们。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** Android Keystore 存储、设置分组、服务器管理及连接页已实现。两种 Release 构建通过，连接自检入口随 T06 接入，等待真机验证。提交 `e10cbff`。

### 实施步骤

- [x] **步骤 1：`AndroidKeystoreSecretStore`**：按规格依据 B。
- [x] **步骤 2：设置页**：分组列表每行是图标、组名、一行说明、右箭头；平板左栏宽 300；文字取原型 `GROUPS` 和 `groupBody` 里“媒体库”“关于”两组的原文。“关于”的“分享日志”按钮调用 `LogSharing.CreateShareIntent(context, paths.LogsDirectory)` 再 `StartActivity`。
- [x] **步骤 3：连接页**：三步（找服务器、登录、选媒体库）加完成页；手机整页、平板对话框宽 520；底部按钮随键盘上移（`WindowInsets` 的 IME 高度）。“密码保存”说明用“加密保存在这台设备上”。传 `new ConnectServerTexts("页面顶部的“同步中”标记会显示进度", "这台设备")`。
- [x] **步骤 4：服务器列表**：设置 → 媒体库里每台服务器一张卡片（状态：在线、离线、登录失效），按钮“断开”（确认框）和登录失效时的“重新登录”。
- [x] **步骤 5：自检项**：
  - `secrets.roundtrip`：写、读、删一个测试键。
  - `secrets.unreadable_is_missing`：直接往 `secrets.json` 写一条随机字节，`Read` 返回 `null`，该项被删除。
  - `cg_connect`：见规格依据 B，成功时输出 `connect=done servers=<n> libraries=<m>`。
- [x] **步骤 6：编译并提交**：两种构建都成功。

## T06：导航骨架和浏览页面、同步时机

**目标与验收：** 手机底部四个标签、平板顶部导航；首页（大图和三行：继续观看、最近添加的电影、最近添加的剧集）、媒体库（电影 / 电视剧、数量、排序）、详情页（剧照、片名、信息、按钮、简介、选季选集、来源）、最近观看列表；首次使用页；按规则同步并提示结果；下拉刷新；加载、首次同步失败、空白、离线、登录失效状态。

**依赖与已知事实：** 规格依据 B 的“页面容器”“系统栏”“返回”“主标签”“A1 中暂不出现的入口”“同步时机”“图片”；原型的 `drawHome`、`drawLib`、`drawDetail`、`drawRecent`、`drawFirst`、`ptr()`、`skelPosters`；UX-AND-01～UX-AND-05、UX-AND-07、UX-AND-41～UX-AND-43；UX-SRC-18～UX-SRC-25。

**阅读入口：** 上面列出的 ViewModel 源码（公开属性和 `Reload`）；`NavigationStack`、`PageRequest`；`ScanIndicatorViewModel`、`ServerNoticeViewModel`；Windows 对应页面（只对照行为）。

**Files：**

- Create：`Shell/PageHost.cs`（按 `PageRequest` 创建页面、保留栈、返回）、`Shell/SystemBars.cs`、`Shell/SyncCoordinator.cs`（启动、回到前台、下拉三个入口，用 `ForegroundSyncPolicy`；结束提示）、`Pages/Home/HomePage.cs`、`Pages/Home/FirstUsePage.cs`、`Pages/Library/PosterWallPage.cs`、`Pages/Detail/TitleDetailPage.cs`、`Pages/Recent/RecentPage.cs`、`Ui/Images/BitmapLoader.cs`
- Modify：`Home/MainActivity.cs`（改为页面容器的宿主，删去原来的版本文字页；调试入口 `cg_page`、`cg_offline`）、`AppServices.cs`（浏览相关注册）、csproj 和 `Directory.Packages.props`（RecyclerView、SwipeRefreshLayout）
- Test：编译；截图在 T07
- 允许写入：上述文件。
- 禁止写入：共享项目。

**Interfaces：**

- Consumes：T03 控件；T04 `ForegroundSyncPolicy`；T05 `SettingsPage`、`ConnectServerPage`。
- Produces：`MainActivity` 的调试入口（规格依据 B）；`TitleDetailPage` 的播放回调 `Action<string path, bool fromStart>`（A1b 接到播放页）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 导航、浏览页面、同步、离线状态和自检启动入口已接入。两种 Release 构建通过，界面和设备行为在 T07 验证。提交 `4d3ca0a`。

### 实施步骤

- [x] **步骤 1：页面容器、系统栏、返回、导航栏**：按规格依据 B。
- [x] **步骤 2：同步**：`SyncCoordinator` 在 `MainActivity.OnStart` 和下拉时调用；“同步中”标记绑定 `ScanIndicatorViewModel`；提示用 `Toast` 控件；`ServerNoticeViewModel.ExpiredText` 显示为页面顶部的 `Banner`。
- [x] **步骤 3：首页和首次使用**：媒体库为空、也没有服务器时显示首次使用页，只有“连接媒体服务器”一张卡片；离线时大图和卡片变灰，点离线卡片提示 UX-SRC-19 的文字。
- [x] **步骤 4：媒体库**：手机每行 3 张两端对齐，平板按宽度排满（海报宽 150、间距按原型）；排序按钮依次切换“最近添加、片名、年份、评分”；`SwipeRefreshLayout` 用主题色，触发距离 70 dp。
- [x] **步骤 5：详情页**：按 UX-AND-05 的 A1 部分（演员、资料、文件留到 A5）；播放按钮调用回调，A1a 里回调显示提示“播放在下一步接入”。
- [x] **步骤 6：最近观看**：列表行同原型；删除和全部清空按钮在 A5 前不显示。
- [x] **步骤 7：状态**：加载用 `SkeletonBlock`；首次同步失败、空白、离线、登录失效按 UX-AND-43 和 UX-SRC-18～UX-SRC-25。
- [x] **步骤 8：编译并提交**：两种构建都成功；T03 步骤 6 的 `git grep` 现在对全部页面无匹配。

## T07：第一轮集成检查和草稿 PR

**目标与验收：** 在最新 `main` 之上，Windows 构建和测试通过；两台设备上自检全部通过；连上 Jellyfin 并浏览；本机和 CI 的 APK 签名指纹相同；开一个草稿 PR。界面修正、Emby、隐私判据、用户检查和文档收尾在 T08～T10。

**结果：** 本机发布签名、双设备自检和崩溃检查已验证。两台通过 Jellyfin 浏览电影和剧集，下拉刷新验证断线时的缓存和服务恢复后的同步。Windows、Android 和 Windows 安装包检查通过，本机与 CI 的签名指纹一致。正式包首次覆盖安装时因程序集压缩索引不符启动中止，使用独立构建目录重建后双机启动通过。平板横竖切换曾导致详情页变空，修复后同一进程内保留第 2 季，两设备前后台同步和系统分享面板通过实测。Emby 公共接口正常，但监听通配地址，已停进程。分享日志未检出地址和令牌，应用私有 SQLite 保存重连地址，私有目录地址零命中的判据未通过（判据写错，T10 改正后重跑）。Emby 在 T10 补测。详见[验收记录](../acceptance.md)。

### 实施步骤

- [x] **步骤 1：变基并全量检查**：`git fetch` 后变基到 `origin/main`。

```powershell
dotnet build source/CineGloss.slnx -c Release
dotnet test --solution source/CineGloss.slnx -c Release --no-build
```

预期：没有失败（测试样片缺失时按 `ci.yml` 的步骤生成）。然后在安卓工具链下构建正式包和自检包。

- [x] **步骤 2：签名和安装**（时间上限 20 分钟）：确认 `E:\tools\cinegloss-android\signing\` 里两个文件都在（只看是否存在），不在时按第 3 类停下。加载工具链脚本后构建，正式包和自检包分别用不同的 `--artifacts-path`（如 `tmp/a1a-release/official` 和 `tmp/a1a-release/selftest`），避免混用程序集的中间文件。`apksigner verify --print-certs` 显示 `CN=CineGloss`，记下证书 SHA-256。两台设备 `adb uninstall com.cinegloss.app`（A0 的调试签名包），装自检包。
- [x] **步骤 3：自检**（每台时间上限 5 分钟）：`am start -W -n com.cinegloss.app/com.cinegloss.app.MainActivity`，`adb logcat -s CGSELFTEST:I` 出现 `done failed=0`（A0 的 7 项加本计划新增的项）。
- [x] **步骤 4：Jellyfin 连接和第一轮截图**：两台已连接并截图，与参考图的差异由 T08、T09 处理。
- [x] **步骤 5：崩溃**：`cg_crash=managed`、`cg_crash=native` 两台都留下记录。隐私检查的判据改正后在 T10 重跑。
- [x] **步骤 6：CI 和签名指纹**：推送分支，开 PR（描述不署名 AI）。CI 两端绿灯后 `gh run download` 取回 APK，`apksigner verify --print-certs` 的证书 SHA-256 与步骤 2 相同。`gh secret list` 里两项都在；缺少任一项时把签名指纹记为未验证，并写进 PR。

## T08：主题和控件按原型修正

**目标与验收：** 字体各字重在两台设备上对中文和英文都生效；下面两张表的字号和控件数值与原型一致；样式页列出全部改过的控件；两种构建成功。

**文件：** 修改 `Ui/Theme/Fonts.cs`、`Ui/Theme/TextStyles.cs`、`Ui/Theme/Dimens.cs`、`Ui/Theme/Palette.cs`、`Ui/Controls/CardControls.cs`、`Ui/Controls/NavigationControls.cs`、`Ui/Controls/PrimitiveControls.cs`、`SelfTest/StyleGalleryPage.cs`；控件签名变化时同步改调用处，让工程能编译。

**阅读入口：** 原型 [android.html](../../../product-design/prototypes/android.html) 的 `<style>`，以及 `poster`、`topBar`、`tabbar`、`drawHome`、`drawLib`、`drawDetail`、`drawRecent`、`groupBody` 这几个函数。

**Interfaces（Produces，T09 使用）：**

- `TextStyles.Apply(TextView view, TextRole role, bool tablet = false)`、`ControlHelpers.Text(Context, string, TextRole, bool tablet = false)`
- `StatusBadge`：`SetTranslation(StatusTag? tag)`（空时隐藏）、`SetOffline()`
- `PosterCard`：`SetContent(string title, string? subtitle)`、`SetBadge(StatusTag? tag)`、`SetOffline(bool)`、`SetScore(string?)`、`SetPoster(Drawable?)`、`SetImageWidth(int px)`；高度由内容决定
- `WideCard.SetContent(Drawable? image, string title, string? caption, float progress)`、`SetBadge(StatusTag?)`、`SetOffline(bool)`、`SetImageWidth(int px)`
- `EpisodeRow(Context, float thumbnailWidthDp)`、`EpisodeCard(Context)`：`SetContent(Drawable? image, string title, string? meta, string? overview, float progress)`、`SetBadge(StatusTag?)`、`SetOffline(bool)`
- `HeroBanner`：`SetTablet(bool)`、`SetContent(Drawable? image, string? eyebrow, string title, string? meta, bool offline)`
- `DetailBackdrop`：`SetImage(Drawable?)`、`SetOffline(bool)`
- `OutlineChip(Context, string text)`
- `PillButton`：`SetIcon(int? drawableId)`、`Compact`（布尔）
- `TopNav`：`SetMode(bool tablet, bool showBack)`、事件 `SettingsClick`、`BackClick`，标签只有首页、电影、电视剧、最近观看
- `SettingsGroup`：`AddRow(string title, string? description, View? trailing, Action? click)`

**失败与回滚：** 编译失败就地修复。字体按步骤 1 的顺序换方案，三种都不行时保留效果最好的一种，把实测比值写进“结果”行，继续后面的步骤。

**结果：** 第一种字重方案通过。亮像素 800／400，红米 K70 中文 1.682、英文 1.698，小米平板 5 中文 1.694、英文 1.737。已更新字号、C1～C17 控件和样式页；正式包、自检包各以独立目录构建，均 0 警告、0 错误。

### 字号

| 角色 | 手机 | 平板 | 字重 | 行高 | 颜色 |
| --- | --- | --- | --- | --- | --- |
| `HeroTitle` 首页大图片名 | 36 | 60 | 800 | 1.05 | `Text` |
| `DetailTitle` 详情页片名（新增） | 30 | 48 | 800 | 1.15 | `Text` |
| `PageTitle` 媒体库、最近观看 | 28 | 34 | 800 | 1.15 | `Text` |
| `SettingsTitle` 设置（新增） | 30 | 30 | 800 | 1.15 | `Text` |
| `SectionTitle` 各节标题 | 18 | 18 | 700 | 1.25 | `Text` |
| `Overline` 大图小标题、设置分组名 | 12 | 12 | 700 | 1.4 | `FaintText` |
| `CardTitle` 图内片名 | 14 | 14 | 700 | 1.3 | `White` |
| `PosterCaption` 海报下的片名（新增） | 13 | 13 | 700 | 1.35 | `Text` |
| `FaintCaption` 海报、继续观看、剧集的第二行，来源小字（新增） | 12 | 12 | 400 | 1.5 | `FaintText` |
| `Badge` 角标、评分（新增） | 11 | 11 | 600 | 1.2 | `Text` |
| `Meta` 详情页信息行（新增） | 13 | 13 | 400 | 1.6 | `SecondaryText` |
| `Overview` 详情页简介（新增） | 14 | 14 | 400 | 1.7 | `SecondaryText` |
| `NavLabel` 底部导航（新增） | 11 | — | 600 | 1.2 | 见 C6 |

### 控件

| 编号 | 控件 | 现状 | 目标 |
| --- | --- | --- | --- |
| C1 | `PosterCard` | 片名压在图里，图下没有文字 | 图 2:3，圆角 12。图下 8 是片名（`PosterCaption`，一行，超出省略），再下一行是 `FaintCaption`。图里只有角标和评分；**没有海报图时**才在图中央写片名（15、字重 800、最多 3 行） |
| C2 | 角标 `StatusBadge` | 纯文字胶囊，离左上 6 | 离左、上各 8，高 22，左右内边距 9，底色 `rgba(20,20,25,.78)`。翻译状态是 7 的圆点加文字（间距 6），圆点颜色：已翻译 `Success`、翻译中 `Accent`。离线是 12 的 `ic_wifioff` 图标加“离线”，代替翻译状态 |
| C3 | 评分 | 内边距 6／4 | 离右、下各 6，内边距 7／2，`Badge` 字号但字重 700，底色同角标 |
| C4 | 离线的图片（海报、继续观看、剧集） | 整张卡片透明度 0.58 | 图片去色，再盖一层 `rgba(10,10,13,.5)`；角标在这一层上面；卡片文字不变淡 |
| C5 | `WideCard` | 宽 200；第二行在图里 | 图宽手机 236、平板 290，16:9，圆角 12。片名在图内左下（内边距左右 12、下 16）；进度条左右 10、离底 7、高 3、圆角 3，轨道 `FillSelected`。第二行在图下 7 处，`FaintCaption` |
| C6 | `NavBar` | 选中项有灰底，图标不变色 | 底色 `RaisedBackground`，上边 1 的 `Divider` 线；内边距上 6、左右 6；每项最小高 48，图标 24 与文字间距 3。选中：图标和文字都是白色，**没有底色**；未选中：图标和文字都是 `FaintText` |
| C7 | `TopNav` | 不透明底色；没有软件名；“设置”是文字标签 | 背景透明，浮在页面上。左边“CineGloss” 16、字重 700。平板：软件名右边 18 开始是标签，间距 4，高 42，左右内边距 16，15、字重 600；选中底色 `FillSelected`、白字。最右是 48 的 `ic_gear` 图标按钮（无底色，在设置页时图标用 `Accent`）。`showBack` 时软件名左边多一个 48 的返回按钮，向左偏 12。手机只显示软件名。左内边距手机 20、平板 40，右内边距手机 10、平板 30 |
| C8 | `HeroBanner` | 没有小标题；内边距都是 20；按钮没有图标 | 自下而上渐变到 `Background`：25% 处透明，97% 处不透明。文字区手机内边距左右 20、下 18，平板左右 40、下 40。顺序：`Overline` 小标题、片名（上 4 下 6，最多 2 行）、信息行（14、`SecondaryText`，下 14）、按钮（间距 10）。离线：图去色并压暗到 55%，信息行末尾加 `Warning` 色的“服务器离线” |
| C9 | `PillButton` | 不能带图标；竖排时被拉满整行 | 图标 18，与文字间距 8，颜色同文字；宽度按内容，调用处要求时才占满。`Compact`：高 38，字号 13 |
| C10 | `IconButton` | 默认灰底 | 默认无底色，按下时 `FillSecondary`。另有深色底 `rgba(20,20,25,.55)`，用于手机详情页的返回按钮。大小 48，图标 24 |
| C11 | `EpisodeRow` | 整行灰底；没有进度和角标 | 没有底色；内边距上下 8、左右 0；截帧 16:9、圆角 10，与文字间距 12，顶端对齐。截帧上有角标，进度条左右 8、离底 6、高 3。文字：集名 14、字重 700；信息行 `FaintCaption`；简介 12、`SecondaryText`、最多两行，上距 4 |
| C12 | `EpisodeCard` | 灰底卡片，文字在卡片内 | 没有底色：上面是截帧（圆角 10，角标和进度条同 C11），下 10 是集名、信息行、两行简介，样式同 C11；高度由内容决定 |
| C13 | `OutlineChip` | 无（规格标签混在信息行里） | 高 24，左右内边距 8，圆角 6，1 的 `FillSelected` 描边，无底色，11、字重 700、`SecondaryText` |
| C14 | `DetailBackdrop` | 无 | 图片铺满；渐变从上到下：0% `rgba(0,0,0,.35)`，30% 和 45% 透明，98% `Background` |
| C15 | `SettingsGroup` | 每行一个独立圆角块，行间留空 | 一个圆角 14 的 `Fill` 底，行最小高 56，内边距 16／10，行间 1 的 `Divider` 线。标题 14，说明 `FaintCaption` |
| C16 | `CountPill` | 内边距 8／4 | 高 26，左右内边距 10，12、字重 600、`SecondaryText`，底色 `FillSecondary` |
| C17 | `SegmentedControl`、排序按钮 | 选中文字 `Text` | 分段：选项高 38、内边距 14、13／600，选中底色 `FillSelected`、白字。排序按钮：高 40、内边距 14、底色 `Fill`、13／600，文字右边 16 的 `ic_down` |

### 实施步骤

- [x] **步骤 1：字体**（时间上限 40 分钟）：在样式页最上面加四行“继续观看 Continue 128”，字重 400、600、700、800，字号 24。两台截图，用 Python 分别数中文部分和英文部分的亮像素（亮度大于 128）。判据：两台设备上，800 的亮像素都不少于 400 的 1.15 倍，中文和英文分别判断。按下面的顺序试，第一个达标的就用它：
  1. `Font.Builder` 加 `SetWeight(<字重>)`，`CustomFallbackBuilder` 加 `SetStyle(new FontStyle(<字重>, FontSlant.Upright))`。现有代码只设了可变字体的 `wght`，没有告诉系统字重，中文回退字体因此可能一直取常规体（推测，以实测为准）。
  2. 在 1 的结果上再用 `Typeface.Create(typeface, <字重>, false)`。
  3. `new Typeface.Builder(assets, 路径)`，设 `SetFontVariationSettings`、`SetWeight`、`SetFallback("sans-serif")`。
- [x] **步骤 2：字号和常量**：按“字号”表改 `TextStyles`，平板值由 `tablet` 参数选择；控件表里的尺寸进 `Dimens`，新颜色进 `Palette`；删掉不再使用的常量。
- [x] **步骤 3：控件**：按“控件”表 C1～C17 修改；每个控件只管自己的样子，不读服务或 ViewModel。
- [x] **步骤 4：样式页**：每个改过的控件都有一份，状态包括有图、无图、离线、已翻译、有进度，手机和平板各用自己的数值。
- [x] **步骤 5：编译并提交**：正式包和自检包用各自的 `--artifacts-path`（同 T07 步骤 2）构建成功，页面代码仍没有颜色值、字号和间距数字。

## T09：页面按原型修正并逐项对照

**目标与验收：** 首页、媒体库、详情、最近观看、设置、连接页的布局与原型一致；`ui-parity.md` 里每一项都有结论和依据；用真实剧集资料截图对照。

**文件：** 修改 `Shell/PageHost.cs`、`Pages/Home/`、`Pages/Library/`、`Pages/Detail/`、`Pages/Recent/`、`Pages/Settings/`、`Pages/Connect/`、`SelfTest/`；新建 `docs/tasks/2026-12-20-a1a-server-library/ui-parity.md`。

**Interfaces：** Consumes T08 的控件；Produces 不适用。

**禁止写入：** 共享项目。需要的文字都已有字段：`PosterCardItem.Subtitle`、`WideCardItem.Detail`／`Footer`／`Overview`／`Progress`／`Status`、`HeroItem.Eyebrow`／`Meta`、`TitleDetailViewModel.SpecTags`／`TranslationLabel`／`ServerMetadataNote`。

**失败与回滚：** 对照不通过的项改完只重截那一页，每项最多改两轮；仍不一致时在 `ui-parity.md` 写明现状和原因，继续下一项，最后在回复里列给用户。

**结果：** 两轮正式包与自检包构建均通过，已完成双机拼图复核并清理示例记录。剧集、继续观看和最近观看未取得截帧，手机设置返回键可见宽度及其他缺口见[界面对照](../ui-parity.md)。提交 `9beb29e`。

### 页面

| 编号 | 页面 | 目标 |
| --- | --- | --- |
| P1 | 顶部栏（两端） | `TopNav` 从竖排布局里移出，叠在页面上层，页面内容从屏幕顶边开始；离顶 = 状态栏高度。平板所有主页面和详情页都显示；手机只在首页显示。登录失效的提示条在顶部栏下方，左右边距同页面。“同步中”胶囊在顶部栏右侧、设置图标左边；手机媒体库页在标题行右侧 |
| P2 | 首页大图 | 手机高 430、平板 470，剧照铺到屏幕顶边。按 C8 写小标题、片名、信息行。“继续播放”带播放图标，“详情”是次要按钮；离线时主按钮不可点，图标 `ic_wifioff`，文字“服务器离线” |
| P3 | 首页大图的切换圆点 | 叠在大图右下角，不占大图下面的高度。圆点 6、选中的宽 20，视觉间距 6，每个点的可点高度不小于 32 |
| P4 | 首页各行 | 标题内边距上 20、下 10，左右手机 20、平板 40；卡片间距手机 12、平板 18，最后一张后面不留多余间距。继续观看卡第二行写“第 2 季 第 1 集 · 剩 19 分钟”，离线时“第 2 季 第 1 集 · 服务器离线”；海报第二行用 `Subtitle`，离线时“服务器离线” |
| P5 | 手机媒体库 | 标题“媒体库”用 `PageTitle`；下面 12 是分段按钮、数量胶囊，最右是带下箭头的排序按钮，再下 16 是海报。每行 3 张、图宽 112、两端对齐（左右边距 20，中间的空由系统均分），行距 18 |
| P6 | 平板媒体库 | 标题离顶 = 状态栏高度加 66。标题、数量胶囊在左，右边是分段按钮“最近添加、片名、年份、评分”，点哪个按哪个排，不再是循环切换。海报图宽 150，按宽度排满，列距不小于 18，行距 24，左右边距 40 |
| P7 | 详情页头部 | `DetailBackdrop` 高：手机 300，平板竖屏 560、横屏 470。正文与剧照重叠：手机 86、平板 210；平板文字最宽 680。顺序：片名、原名（`Meta`）、信息行（`Meta`）、一排 `OutlineChip`（间距 6，上 10 下 16，可换行）、按钮、来源小字、简介。不再用 `HeroBanner` |
| P8 | 详情页返回 | 手机：48 的深色底按钮，离左 8、离顶 = 状态栏高度。平板：在顶部栏里（`showBack`） |
| P9 | 详情页按钮 | 主按钮带播放图标，手机占满宽度，平板按内容；下面 10（平板在同一行）是“从头播放”，以及圆点加 `TranslationLabel` 的胶囊。胶囊在 A3 之前只显示状态、不可点；没有翻译时圆点用 `FaintText` |
| P10 | 详情页简介 | 去掉“简介”标题；`ServerMetadataNote` 有值时在按钮下 10 处写成 `FaintCaption`；简介用 `Overview`，上距 16 |
| P11 | 详情页剧集 | “剧集”标题和季的分段按钮在同一行，分段按钮靠右，季多时可左右滑；标题行上 28、下 12。手机用 `EpisodeRow`（截帧宽 136），平板用 `EpisodeCard`，竖屏两列、横屏三列，列距 18、行距 22。离线的集可以点，点了提示“服务器‘名称’现在连不上” |
| P12 | 详情页来源 | 卡片圆角 14、内边距 14／12，手机一列、平板两列，间距 10。图标加名称 14、字重 700；地址用等宽字体 12、`FaintText`、一行省略；规格 12。将要播放的一份有 1.5 的白色描边和右上角“将播放这一份”；离线时规格换成 `DangerText` 的“服务器离线” |
| P13 | 最近观看 | 标题行同媒体库。每行截帧宽手机 128、平板 200，进度条同 C11；行内边距手机 8／左 20、平板 10／左 40；离线的行变暗，信息行末尾加 `Warning` 色“服务器离线” |
| P14 | 设置首页 | 标题用 `SettingsTitle`。分组列表是一个圆角 16 的整块：行最小高 64，左边 36 的圆角 10 图标底（`FillSecondary`）和 20 的图标，组名 15／600，说明 `FaintCaption`，手机右边有箭头。平板左栏宽 300，右边 1 的分隔线，选中行底色 `FillSecondary`，右栏标题 22／700 |
| P15 | 设置 → 媒体库 | 手机标题 20／700，与 48 的返回按钮同一行。分组名用 `Overline`。服务器卡圆角 14、内边距 16／14：服务器图标加“名称 · 类型”15／700；地址等宽 12、`FaintText`；用户行；状态是 7 的圆点加一行文字（没有底色和边框）；按钮“选择媒体库”“断开”并排、按内容宽、用 `Compact`。说明文字 `FaintCaption`。“连接媒体服务器”按内容宽，带服务器图标 |
| P16 | 设置 → 关于 | 上面是 60 的圆角 16 软件图标（用应用自己的图标）、“CineGloss”18／700 和版本行；下面一个 `SettingsGroup`：源代码（右侧“GitHub”）、开源许可、分享日志（说明加带分享图标的 `Compact` 按钮“分享”） |
| P17 | 连接页 | 手机占满一页，平板对话框宽 520、圆角 22。输入框高 52、圆角 14、底色 `Fill`，聚焦时 1.5 的 `Accent` 描边，出错时 1.5 的 `Danger` 描边；字段名 12／700、`FaintText`、上 18 下 6 |

### 实施步骤

- [x] **步骤 1：示例观看记录**：自检包加 `cg_seed=watch`，经 `IWatchHistoryRepository`（签名以源码为准）给第一部剧集的第 1 集写 25%、第 2 集写 62%，给第一部电影写 30%；`cg_seed=clear` 只删这三条。正式包不编入。A1a 没有播放功能，没有观看记录就看不到首页大图的“继续观看”、继续观看行、进度条和最近观看。
- [x] **步骤 2：测试资料**：启动 `jellyfin-wizard` 实例，两台 `adb reverse tcp:8096 tcp:8096`，下拉同步后能看到《权力的游戏》和 6 部真实片名的电影。媒体库已由规划会话备好，不需要用户操作，也不改服务器数据。
- [x] **步骤 3：外壳、首页、媒体库**：P1～P6。
- [x] **步骤 4：详情、最近观看**：P7～P13。
- [x] **步骤 5：设置、连接页**：P14～P17。两种构建成功，提交。
- [x] **步骤 6：截图**（每台时间上限 20 分钟）：装自检包（覆盖安装，不清数据），下拉同步，确认《权力的游戏》是剧集，有海报、简介、截帧。用 `cg_seed=watch` 写入记录后截：`home`、`movies`、`tv`、详情（《权力的游戏》，顶部和滚动到剧集各一张）、`recent`、`settings`、`settings-media`、`settings-about`、`connect`、`gallery`；平板另截横屏的 `home`、`tv`、详情；`cg_offline=1` 再截 `home`、`tv`、详情。平板截完恢复自动旋转。
- [x] **步骤 7：逐项对照**（时间上限 60 分钟）：每页把设备截图和 `tmp/android-ref/` 的参考图缩放到同一宽度，左右拼成一张，存到 `tmp/a1a-shots/parity/`，**打开拼图看过再下结论**。`ui-parity.md` 按 C1～C17、P1～P17 每项一行，列“手机结论、平板结论、依据”。尺寸类的项用 `uiautomator dump` 的边界换算成 dp 核对，允许差 1.5；颜色和样式类的项看拼图。只有结论不是“一致”的项才修改和重截。
- [x] **步骤 8：收尾**：两台 `cg_seed=clear`；提交代码和 `ui-parity.md`。

## T10：第二轮检查、文档登记和交付

**目标与验收：** Emby 在两台设备上能连接和浏览（没有防火墙规则时如实记为未验证）；令牌不出现在 `secrets.json` 以外的任何文件，服务器地址不出现在日志和分享的压缩包里；用户确认观感、键盘和分享；文档登记完成，CI 通过，PR 转为正式。

**失败与回滚：** 用户检查发现的界面问题回到 T08、T09 对应的项修改，只重截那一页。Emby 失败只重跑一次。

**结果：** 双机正式包人工检查、实际停服与恢复、隐私判据通过。Emby 认证重试未成功，双机选库和浏览未验证。Windows、Android 及安装包冒烟检查通过，CI APK 签名与 T07 一致。详见[验收记录](../acceptance.md)。提交 `800bf05`。

### 实施步骤

- [x] **步骤 1：变基和全量检查**：`git fetch` 后变基到 `origin/main`。`origin/main` 没有前进、T08 以来也没有改共享项目时，沿用 T07 的 Windows 测试结果，只构建两种安卓包；否则重跑 T07 步骤 1。两台装自检包，启动自检 `done failed=0`。
- [x] **步骤 2：Emby**（用户在场约 10 分钟；每台时间上限 15 分钟）：
  - 先查规则：`Get-NetFirewallRule -DisplayName "CineGloss test servers 8096"`，要求 `Enabled=True`、`Direction=Inbound`、`Action=Block`。查不到就跳过本步骤，记为“未验证，原因：没有防火墙规则”，不启动 Emby，继续步骤 3。
  - 停止 Jellyfin，启动 Emby，两台 `adb reverse tcp:8096 tcp:8096`。用户在每台设备的设置 → 媒体库 → 连接媒体服务器里输入 `http://localhost:8096`、`cgtest` 和密码，选全部媒体库。执行者不接触密码。
  - 登录成功后截 `home`、`settings-media` 和一部剧集的详情。Jellyfin 此时显示离线属正常。T10 重试后仍未登录，截图未验证，见[验收记录](../acceptance.md)。
  - 停止 Emby，确认 8096 没有监听，再启动 Jellyfin。
- [x] **步骤 3：隐私**（每台时间上限 5 分钟）：`CheckPrivacy` 输出 `privacy private_token=<n> log_address=<n> zip_token=<n> zip_address=<n> tested_tokens=<n>`。
  - `private_token`：应用私有目录里除 `secrets.json` 以外的全部文件；`log_address`：只查 `Logs/`；`zip_*`：`LogSharing.CreateZip` 的产物。地址标记是 `localhost:8096` 和 `8096`。
  - 判据：前四项都是 0，`tested_tokens` 不小于 1。应用私有 SQLite 里的服务器地址是重新连接必需的，不计入（原判据要求整个私有目录零命中，是计划写错了）。
- [x] **步骤 4：用户检查**（用户在场，约 20 分钟）：两台装正式包，用户完成下面各项，执行者把结果写进 `acceptance.md`：
  1. 看首页、媒体库、详情、设置，对照 `tmp/a1a-shots/parity/` 的拼图：观感一致、协调。
  2. 打开连接页，用普通的底部键盘（不是悬浮键盘）输入地址：“取消”“下一步”停在键盘上方，不被挡住。
  3. 执行者停掉 Jellyfin 后下拉：提示连不上，页面变成离线样子；恢复后下拉，页面恢复。
  4. 设置 → 关于 → 分享日志：发给自己，在电脑上能打开压缩包。
- [x] **步骤 5：文档登记**：
  - `acceptance.md`：更新各项结论和日期；“截图对照”改为引用 `ui-parity.md`，删去把差异归因于样片的说法；“隐私”按新判据改写；写入 Emby、键盘、分享和观感的结果。
  - `docs/status.md`：A1a 完成情况、仍未验证的项、下一步为 A1b。
  - 规格文档的“尚未实现”标注已在 T07 处理，只核对没有遗漏。
  - 提醒用户在 `CLAUDE.local.md` 里加一行发布密钥的位置（`E:\tools\cinegloss-android\signing\`）。
- [x] **步骤 6：交付**：提交并推送；CI 通过后，从 CI 取回的 APK 证书 SHA-256 仍与 T07 记录的相同；更新 PR 描述（不署名 AI），`gh pr ready` 转为正式，**不合并**。停止自己启动的服务器，设备上保留正式包。告诉用户：A1b 还要用执行目录 `tmp/a1a-servers/` 里的测试服务器，A1b 完成前不要删除 `E:\watch\tmp\worktrees\android-a1a`。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。T10 步骤 2（Emby 登录）和步骤 4（用户检查）需要用户，执行者提前告诉用户大约开始时间；用户不在时先做后面不依赖它的步骤，等用户回来再补。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选（一次只改一处），每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（执行目录、设备上装的包、哪台服务器在运行），已完成的跳过，从第一个未勾选步骤继续。原项目根下找不到本计划时，到 `git worktree list` 里 `a1a/server-library` 的执行目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在独立执行目录的一个任务分支上实施，原目录不切换分支、不暂存、不提交。每完成一个任务提交一次；全部任务和集成检查完成后开一个 PR。
  - 开始执行：`git fetch`，从 `origin/main` 在 `E:\watch\tmp\worktrees\android-a1a` 建 worktree 和分支 `a1a/server-library`，把实际基线短 SHA 填进文件头；按全局约束准备不入库输入。本计划已入库时 worktree 里自带；未入库时复制到执行目录的同一相对路径，再删除原位置的这一份。之后只更新执行目录里的计划。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于 `a1a/server-library`、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 公共文件（`docs/status.md`、规格文档的更新日期行）在 T10 变基之后再改一次，T08、T09 不改。
  - 提交信息用英文，写明任务编号，不加 `Co-Authored-By` 或 “Generated with” 之类的行。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次。
  - 已推送后再次变基时，只对本任务分支用 `git push --force-with-lease`。
- 并行现场预案：

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `a1a/server-library-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T10 开头变基一次；交付时 PR 显示冲突就再变基一次并重跑 T10 步骤 1 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
  | 8096 端口被别的进程占用 | 不结束那个进程；查是不是另一台测试服务器忘了停（执行目录 `tmp/a1a-servers/*.owned` 或 `media-server` worktree 的 `*.pid`，核对进程路径后再停），是就停掉它；不是就按第 3 类停下 |
  | `media-server` worktree 不存在 | 按第 3 类停下（Emby 测试服务器只在那里） |
