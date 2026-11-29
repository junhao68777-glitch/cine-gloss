# M7 发布实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 发布 CineGloss v1.0.0：浏览页支持浅色 / 深色 / 跟随系统和“减少动画”；设置里能按视频删除翻译缓存（TRN-15）、在“关于”页看版本、许可证和数据来源；推送 `v*` tag 自动构建安装包、便携版并发布到 GitHub Release（NFR-05），随包带齐许可文件并核对组件清单（C-04），libmpv 的对应源码归档并公开（C-01）；安装版能检查更新、下载并在重启时安装；按 requirements 逐条验收后公开仓库并发布 v1.0.0。

**架构：** 主题由 `MainWindow` 根 `Frame` 的 `RequestedTheme` 决定，浏览页颜色全部走 `Themes/BrowseTheme.xaml` 的主题画刷，代码里建的元素经 `BrowseBrushes.Get` 按元素的实际主题取画刷；“减少动画”集中在 App.Windows 的 `Motion`。缓存删除由 Core `ITranslationCacheMaintenance`（Infrastructure `SqliteTranslationCacheMaintenance`）按 `source_hash` 一次删除，翻译中的视频先经 `TranslationQueue.StopAndWaitAsync` 停止。发布由 `scripts/Build-Package.ps1`（本机与 CI 共用）加 `.github/workflows/release.yml` 完成；自动更新由 Core `IAppUpdater`、App.Windows `VelopackAppUpdater` 和 Presentation `UpdateViewModel` 组成。libmpv 对应源码由 `scripts/libmpv-source.lock.json` 锁定、`scripts/Get-LibmpvSource.ps1` 下载，上传到本仓库的预发布 `libmpv-v0.42.0-source`。

**技术栈：** .NET SDK 10.0.404；WinUI 3 / Windows App SDK 1.8（本计划把元包 `Microsoft.WindowsAppSDK` 1.8.260921001 换成组件包 `Microsoft.WindowsAppSDK.WinUI` 1.8.260803003 和 `Microsoft.WindowsAppSDK.Runtime` 1.8.260921001）；Velopack 1.2.161（NuGet）与 vpk 1.2.161（`.config/dotnet-tools.json`）；`Microsoft.Data.Sqlite` 10.0.15；`CommunityToolkit.Mvvm` 8.4.2；测试 `xunit.v3` 4.0.3；GitHub CLI 2.93.0（本机）与 GitHub Actions `windows-latest`。不新增其他 NuGet 包。

**规格：**

- 发布与更新：`E:\watch\docs\architecture\architecture-release.md`（v1.0，本计划规划时从 architecture.md 第 6、8 节移出并补全）；
- 缓存删除：`E:\watch\docs\architecture\architecture.md` 第 4.1 节“按视频删除翻译缓存”（v1.14）；缓存身份：`E:\watch\docs\architecture\architecture-translation.md` 第 5 节；
- 界面：`E:\watch\docs\product-design\product-design.md` 第 2.1、2.5 节 UX-VIS-01、UX-VIS-02、UX-VIS-07～11，第 4 节“外观”“缓存管理”“关于”和 UX-SET-04～07（v1.5）；
- 需求：`E:\watch\docs\requirements.md` TRN-15、NFR-05、NFR-06、C-01、C-02、C-04～C-06，以及 T06 逐条验收的全部条目；
- 流程：`E:\watch\docs\roadmap.md` 第 2 节、第 3 节 M7（v1.10）；
- 本计划“规格依据”节记录会话中定下、规格里没写的决定和规划时核实的事实。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。T02～T05 依次改同一批公共文件（`AppServices.cs`、`SettingsPage.xaml(.cs)`、`ShellPage.xaml(.cs)`、`Build-Package.ps1`、`Directory.Build.props`）；T05 的本机升级依赖 T04 的打包脚本；T06 需要用户检查、仓库公开和发布 tag，必须最后做。每个代码任务的 PR 合并后才开始下一个。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-29-m7-release\plan\plan.md`

**创建时间：** 2026-11-29 16:44（UTC+08:00）

**计划状态：** 已完成（2026-11-29，最终 SHA 94f1d1c）

## 规格依据

### 会话中定下的决定（2026-11-29，用户：“按推荐，开始写计划”）

1. **自动更新与私有仓库**：私有仓库的 GitHub 更新源需要令牌，不能打进安装包。T05 用本地目录作更新源走通升级；仓库公开后在 T06 发两个临时正式版 `v0.9.0`、`v0.9.1` 测一次真实 GitHub 升级，测完删除。不拿 v1.0.0 → v1.0.1 做首次验证。仓库在 T06 用户检查通过后公开。
2. **便携版**：直接用 `vpk pack` 生成的 `CineGloss.App-win-Portable.zip`；应用检测到便携版时不检查更新、不显示“检查更新”，不另打 ZIP。
3. **缓存删除粒度**：见下方“规划时的调整”第 1 条（规划时核实后改为按 `source_hash` 一起删除）。翻译中的视频先停止再删除，确认框写明。
4. **对照表**：只有该剧对照表不再被其他集的修订锁定时，确认框才给“同时删除”复选框，默认不勾；否则写明保留。不另做对照表管理。
5. **深色主题工作量**：`m7/settings-rest` 拆成 `m7/appearance`（主题、减少动画）和 `m7/cache-about`（缓存管理、关于页）。
6. **减少动画**：应用开关打开，或 Windows 关闭了动画效果（`UISettings.AnimationsEnabled == false`），任一成立就减少动画。范围：页面切换过渡、控制栏淡入淡出（改为立即显示 / 隐藏）、字幕随控制栏的移动。设置里说明一句。
7. **第三方许可文本**：LGPL-3.0、GPL-3.0、Apache-2.0 全文入库到仓库根目录 `licenses/`；Windows App SDK 条款、WebView2 许可、.NET 第三方声明在打包时从对应 NuGet 包复制，版本取自发布目录的 `CineGloss.deps.json`；libmpv 的许可文件从依赖压缩包复制；组件清单由脚本核对，不一致就让打包失败。
8. **libmpv 对应源码**：先研究；上游给不出精确源码时，把各库源码包传到 Release（见“规划时核实的事实”第 1 条：属于后一种情况）。
9. **签名与干净系统**：V1 不签名，发布说明写 SmartScreen 提示；发布流程在 CI 机器上“静默安装 → 启动检查 → 静默卸载”，真正的干净系统安装仍记为未验证。
10. **M1 遗留的隐藏指针**：并入 `m7/appearance`，按 M1 记录里建议的 `IInputCursorStaticsInterop.CreateFromHCursor` 方案试一次，不成功按预案保留可见。

### 规划时的调整（与会话推荐不同之处，按核实的代码事实改定）

1. **共用字幕的缓存一起删除**：会话中推荐“只删只被这个视频引用的修订”。核实代码后发现：视频状态由 `media_translation.source_hash` 查出，播放页按字幕内容的 `source_hash` 找修订（`TranslationQueue.StatusOf`、`TranslationCache.Resolve`）；保留共用修订会让删除后重新打开的视频仍显示译文，违反 TRN-15 的验收。改为：删除该 `source_hash` 的全部修订和所有指向它的 `media_translation`，确认框列出受影响的其他视频（architecture.md 4.1、UX-SET-05）。
2. **Windows App SDK 改用组件包**：现在的发布目录（`tmp/package/publish/`，M1 时打出）里有元包带进来的 `DirectML.dll`、`Microsoft.ML.OnnxRuntime.dll`、`Microsoft.Windows.AI.*.dll`；`Microsoft.WindowsAppSDK.ML` 的 `license.txt` 内容与主包不同（另含 Windows Machine Learning 条款）。CineGloss 不用这些组件，改为只引用 `Microsoft.WindowsAppSDK.WinUI` 和 `Microsoft.WindowsAppSDK.Runtime`，减少分发范围和要核准的条款（C-04）。失败时退回元包（T04 预案）。
3. **不生成增量包**：首个版本没有上一版可比较，增量包也不是需求；V1 只发完整包，以后需要时再加 `vpk download github`。
4. **用 `gh release create` 上传**：发布说明、预发布标记和 SHA-256 附件都要自己控制，不用 `vpk upload github`。Velopack 的 GitHub 更新源只需要 release 里有 `releases.win.json` 和完整包。
5. **源码归档放在单独的预发布**：`libmpv-v0.42.0-source` 标为预发布，Velopack `GithubSource(prerelease: false)` 会跳过它；所有版本的发布说明都指向它。
6. **测试用的版本号**：T04 测试 tag `v0.7.0-test.1`（预发布，测完删除）；T05 本机升级 `0.8.0-local.1` → `0.8.0-local.2` → `0.8.0-local.3`（只在本机，不推 tag）；T06 候选版 `1.0.0-rc.1`（只在本机）和 GitHub 升级测试 `v0.9.0`、`v0.9.1`（测完删除）。
7. **版本号来源**：`source/Directory.Build.props` 设 `<Version>0.0.0-dev</Version>`，打包时 `-p:Version=<版本>` 覆盖；界面版本取 Velopack 的 `CurrentVersion`，未安装时取程序集 `InformationalVersion` 去掉 `+` 之后的部分；`0.0.0-dev` 显示为“开发版”。
8. **许可证文件在开发构建里也存在**：`LICENSE`、`THIRD-PARTY-NOTICES.md` 由 App.Windows 的 csproj 复制到输出目录，`Build-Package.ps1` 不再单独复制；`licenses/` 只在打包时组装，“关于”页只在该文件夹存在时显示“打开许可证文件夹”。

### 规划时核实的事实

1. **libmpv 的构建来源**（2026-11-29 只读查询 GitHub）：mpv v0.42.0 发布说明写明 Windows 资产来自 CI 运行 <https://github.com/mpv-player/mpv/actions/runs/41936479105>（2026-11-04T23:47:33Z 开始）。LGPL x64 资产来自作业 “mingw64-full (win64, lgpl)”（作业 ID 126946096816），在容器 `ghcr.io/btbn/ffmpeg-builds/win64-lgpl:latest`（日志中的摘要 `sha256:d2290020ecfd15e95366c828f236c7e3d8066fd6a92507d93b6b119bc3aed48a`）里运行 `ci/build-mingw64-full.sh`。该脚本用 `git clone --depth=1 --recursive --shallow-submodules` 现场拉取 FFmpeg（日志第 273 行）、LuaJIT、libsixel、libarchive、uchardet、subrandr、windows-rs、winmd 等的默认分支最新代码，不固定版本；mpv 自身为 `b0841e8 Release 0.42.0`；meson 子项目有 mujs 1.3.8；FFmpeg 版本串 `git-2026-11-04-baa68e6`；libplacebo `v7.387.0`。DLL 内嵌的 FFmpeg 配置串以 `--prefix=/opt/ffbuild` 开头，列出全部 `--enable-*` / `--disable-*`。上游不提供这次构建的依赖源码，所以由本项目按“日志 + BtbN 构建脚本 + 克隆时刻”确定版本并归档。该作业的完整日志已存到 `E:\watch\tmp\m7-libmpv\job-win64-lgpl.log`（881,342 字节，不入库）；GitHub 对公开仓库的作业日志默认保留 90 天（约到 2027-02-02），所以 T01 排在最前。
2. **libmpv 压缩包里的许可文件** `LICENSE.LGPL` 是 LGPL **2.1** 全文（mpv 自身代码为 LGPLv2.1+）；官方说明 LGPL 构建整体为 LGPLv3。`THIRD-PARTY-NOTICES.md` 第 2 节要写清这一点。GPL-3.0 全文在 `tmp/deps/ffmpeg/extracted/ffmpeg-9.1-essentials_build/LICENSE`（674 行）也有一份，作下载失败时的备选。
3. **发布目录里的包**（M1 时的 `tmp/package/publish/CineGloss.deps.json`）：CommunityToolkit.Mvvm、Microsoft.Data.Sqlite(.Core)、Microsoft.Extensions.DependencyInjection(.Abstractions)、Microsoft.Web.WebView2、Microsoft.WindowsAppSDK 及 AI / Foundation / InteractiveExperiences / ML / Widgets / WinUI、SQLitePCLRaw.*、System.Numerics.Tensors、Velopack；没有 OpenAI SDK（M4 改为手写 `HttpClient`），但 `THIRD-PARTY-NOTICES.md` 第 3 节和旧 architecture 第 8 节还列着它。
4. **NuGet 包内的许可文件**（本机 `E:\watch\tmp\nuget\packages`）：`microsoft.windowsappsdk.runtime/1.8.260921001/license.txt`（与主包、WinUI、Foundation、InteractiveExperiences、Base、AI 相同）；`microsoft.windowsappsdk.ml` 和 `.widgets` 的不同；`microsoft.web.webview2/1.0.3179.45/LICENSE.txt`；`microsoft.netcore.app.runtime.win-x64/10.0.15/THIRD-PARTY-NOTICES.TXT`。
5. **Velopack 1.2.161 API**（包内 `lib/net8.0/Velopack.xml`）：`UpdateManager(IUpdateSource, UpdateOptions?, IVelopackLocator?)`、`CheckForUpdatesAsync()` 无更新返回 null、`DownloadUpdatesAsync(UpdateInfo, Action<int>?, CancellationToken)`、`WaitExitThenApplyUpdates(VelopackAsset?, bool silent, bool restart, string[]?)`（更新器最多等 60 秒）、`IsInstalled`、`IsPortable`、`CurrentVersion`（未安装为 null）、`UpdatePendingRestart`；`GithubSource(string repoUrl, string? accessToken, bool prerelease, IFileDownloader? = null)`；`SimpleFileSource(DirectoryInfo)`；`VelopackApp.SetAutoApplyOnStartup` 默认开（下次启动自动安装已下载的更新）。`Program.Main` 已调用 `VelopackApp.Build().Run()`。
6. **本机已有安装**：`E:\watch\tmp\installed\CineGloss.App\`（M0 用 `--installto` 装的，含 `Update.exe`、`current\`）；M0 记录：`Setup.exe --silent --installto <目录>` 安装，`Update.exe --silent uninstall` 卸载，卸载会删除安装目录。
7. **GitHub CLI 2.93.0**：`gh repo edit --visibility public` 必须加 `--accept-visibility-change-consequences`；`gh release create` 有 `--verify-tag`、`--prerelease`、`--notes-file`。仓库 `junhao68777-glitch/cine-gloss` 现为私有。提交作者邮箱（`git log --format=%ae`）会在仓库公开后可见。
8. **现有代码**：`ShellPage` 固定 `RequestedTheme="Light"`；浏览页 XAML 有约 60 处写死的浅色（`SettingsPage.xaml` 32 处、`ShellPage.xaml` 5 处、`RecentPage.xaml` 3 处），代码里还有 `ShellPage.xaml.cs`、`SettingsPage.xaml.cs`（按键表）、`LibrarySettingsPanel.xaml.cs`、`PosterCard.ResolveToneBrush` 用 `Application.Current.Resources` 或写死颜色；控制栏淡入淡出在 `PlayerPage.UpdateVisibility`（200 ms）、字幕移动在 `SubtitleOverlay.SetControlsVisible`（200 ms）；页面切换用 `Frame.Navigate` 的默认过渡（`ShellPage.ShowContent`、`PageNavigator`）。`SettingsPage.xaml.cs` 已有 336 行。

### 规划时定下的实现决定

| 项目 | 决定 |
| --- | --- |
| 任务拆分 | roadmap M7 改为 6 个任务：T01 `m7/libmpv-source`、T02 `m7/appearance`、T03 `m7/cache-about`、T04 `m7/release-pipeline`、T05 `m7/auto-update`、T06 v1 发布（只改文档和外部操作，修复走单独分支） |
| 主题设置 | `AppSettings.Appearance`：`AppTheme Theme = System`、`bool ReduceMotion = false`；`settings.json` 里为 `"appearance": { "theme": "system" \| "light" \| "dark", "reduceMotion": false }`；未知值读成 `System` |
| 主题生效 | `RootFrame.RequestedTheme` = `Default`（跟随系统）/ `Light` / `Dark`；`PlayerPage`、`SubtitleListPanel` 保留 `RequestedTheme="Dark"`；`ContentDialog` 显示前设 `RequestedTheme = XamlRoot.Content` 的 `ActualTheme`。标题栏按钮颜色随当前页面的 `ActualTheme`：浅色前景 `#1B1B1F`、深色前景 `#ECECF0`，按钮背景透明，悬停背景用 `BrowseHoverBrush` 的颜色 |
| 写死颜色的例外 | 盖在图片上的半透明层可写死：`WideCard.xaml` 的 `#66000000`、`PosterCard.xaml` 的 `#CC111113`；`TitleDetailPage.xaml.cs` 由背景图取色的 `Color.FromArgb(…, tint.…)` |
| 颜色映射 | `#F0F3F8`→`BrowseCardBrush`；`#555B66`、`#4E5C70`→`BrowseTextSecondaryBrush`；`#E9EDF4`→`BrowseWindowBrush`；`#FAFBFD`→`BrowseContentBrush`；`#275EBD`→`BrowseAccentBrush`；`#C42B1C`、`#B32727`→`BrowseDangerBrush`；Shell 选中项底色 `#F9FBFF`→`BrowseSelectedBrush`，竖条→`BrowseAccentBrush` |
| 缓存列表 | `media_translation` 中其 `source_hash` 至少有一个修订的行；按该 `source_hash` 修订的 `MAX(created_utc)` 倒序；片名：作品为剧集且有季、集时“<剧名> 第 s 季 第 e 集”，剧名取 `library_title.display_title`，没有时取 `library_title.title`；否则取 `media_item.title` |
| 占用空间 | `SUM(length(CAST(translation AS BLOB)) + length(CAST(glosses AS BLOB)))`，范围为列表里各 `source_hash` 的修订；格式见 UX-SET-04（1 MB = 1,048,576 字节，保留一位小数，`CultureInfo.InvariantCulture`） |
| 停止等待 | `StopAndWaitAsync` 最多等 10 秒；超时不删除 |
| 版本显示 | 见“规划时的调整”第 7 条与 UX-SET-06 |
| 打开许可证 | `Process.Start("notepad.exe", <文件完整路径>)`；文件夹用 `Process.Start("explorer.exe", <文件夹>)`；文件在 `AppContext.BaseDirectory` 下 |
| 更新源 | `GithubSource("https://github.com/junhao68777-glitch/cine-gloss", null, false)`；`CINEGLOSS_UPDATE_SOURCE` 是已存在目录的绝对路径时用 `SimpleFileSource`（所有构建都读，便于测安装版） |
| 启动检查 | `App.OnLaunched` 后 10 秒一次，只在 `UpdateSupport.Installed` 时；失败只写日志 |
| 立即重启 | `WaitExitThenApplyUpdates(null, silent: true, restart: true)` 后关闭主窗口（走正常关闭流程） |
| 发布说明 | `scripts/New-ReleaseNotes.ps1`；正文来自 `docs/releases/<tag>.md`，没有时为“测试版本，仅用于验证发布流程。”；固定段落见 T04 |
| 源码发布 | tag `libmpv-v0.42.0-source`，指向当时 `main` 的最新提交，标题“libmpv v0.42.0 对应源码”，预发布 |
| 开发启动 | 一律用 `scripts/Start-App.ps1`；T05 起加 `-UpdateSource <目录>` 参数，设置 `CINEGLOSS_UPDATE_SOURCE` |

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文；界面文案按 product-design 原文，不自行改写。
- 构建环境：Git Bash 每个 shell 先 `source tmp/m1-env.sh`；PowerShell 设置同样的环境变量（`NUGET_PACKAGES=E:\watch\tmp\nuget\packages` 等、`TEMP`/`TMP=E:\watch\tmp\dotnet-temp`、代理 `HTTPS_PROXY=HTTP_PROXY=http://127.0.0.1:10808`）。解决方案 `source/CineGloss.slnx`。
- 流程（roadmap 2.1）：
  - 代码任务（T01～T05）一个分支 `m7/<名称>` 和一个 PR，分支从最新的 `main` 拉出；
  - 提交信息带类型前缀和任务编号（如 `feat: add theme and reduce-motion settings (T02)`），末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`；描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 合并条件：验收满足，且 PR 最新提交的检查全部结束并为 `pass`（等 CI 用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`；有 `pending` 时不合并）；
  - 合并用 `gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；
  - 只改文档的提交（T06 的登记、发布说明、收尾）不开分支和 PR，自审后直接提交到 `main` 并推送；计划复选框和结果行的登记并进下一个任务的 PR；
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- C# 代码：可空引用开启，警告视为错误；接口只加本计划用到的成员；单个 `.xaml.cs` 超过 400 行时把独立部分拆成控件（设置页的新分组一律做成 `Controls/*SettingsPanel`）。
- 依赖方向（`ProjectDependencyTests`）：Core 不加包、不引用 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；SQLite 只在 Infrastructure；Velopack、WinUI、`UISettings`、`Process.Start` 只在 App.Windows。
- 已有测试不删除、不放宽；改动接口时同步更新受影响的测试替身。
- 配色：浏览页（Shell、首页、最近观看、海报墙、详情、设置、搜索浮层、重新匹配对话框和它们用到的控件）只用 `BrowseTheme.xaml` 的画刷（例外见“规划时定下的实现决定”）；播放页不改配色。
- 密钥（TRN-02）：不读取、不打印用户的 Key；本计划不新增 Key。发布流程只用 GitHub Actions 自带的 `GITHUB_TOKEN`，不新建令牌或仓库密钥。
- 日志只写白名单字段（architecture.md 第 5 节）；新增：`cache delete <修订数> <视频数> <对照表数> <毫秒>`、`update check …`、`update download …`（architecture-release 第 6 节）；不写路径、URL、片名。
- 开发启动一律用 `scripts/Start-App.ps1`；数据目录用 `tmp/appdata-m7-<用途>`；启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`，截图用 `-Action Screenshot -Out tmp/m7-shots/<名称>.png`，点击用 `-Action Click -X -Y`（坐标取自刚截的图）。桌面锁屏截不到图时，该项视觉检查记“未验证（T06 用户检查）”，不阻塞。
- 开发者检查不调用 AI 接口，不按“开始 / 继续翻译”“测试连接”；真实片源（路径见 `CLAUDE.local.md`）只读使用。
- 安装测试只用 `--installto` 装到 `E:\watch\tmp\installed\CineGloss.App`（Velopack 会在当前用户的开始菜单建快捷方式、在 `HKCU` 写卸载项，卸载时删除）。启动安装版和便携版前都设 `CINEGLOSS_DATA_DIR`（`Start-App.ps1` 会传给子进程）；规划时 `%LOCALAPPDATA%\CineGloss` 不存在，每次安装版检查后若它出现了（例如 Velopack 重启时没带上环境变量），删除该目录并在结果行写明。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/`、`licenses/`（新建）、`.github/workflows/release.yml`（新建）、`.github/workflows/package-smoke.yml`、`THIRD-PARTY-NOTICES.md`、`docs/releases/`（新建）、本计划集文件夹 `docs/tasks/2026-11-29-m7-release/`、`docs/status.md`、`docs/roadmap.md`（只改 M7 节）、`docs/architecture/`（`architecture-release.md` 全部；`architecture.md` 第 1～4、7、9 节；`architecture-translation.md` 只删除已实现小节的“目标规则，尚未实现”标注）、`docs/product-design/product-design.md`（第 4 节）、`E:\watch\tmp\` 下的临时目录。
- 禁止：改 `ci.yml`；新增 NuGet 包（Windows App SDK 元包换组件包除外）；安装软件；在 C 盘写测试或开发数据（Velopack 安装的快捷方式和卸载项除外）；把真实片源、字幕、截帧、日志或 `tmp/` 下的文件放进仓库；修改 `D:\` 下的任何文件。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署等均未授权。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条相关主流程；CI 跑全部测试。界面检查用截图并读图，判据写在各步骤里。主题观感、减少动画的手感、真实缓存删除、安装版主流程由用户在 T06 检查；功放直通、干净系统安装记为“未验证”，写进发布说明，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 每个代码任务推送 `m7/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支；只改文档的提交直接推送到 `main`；
  - 运行本计划列出的构建、测试、脚本，启动开发构建、安装版和便携版并截图、点击；在 `tmp/` 下建临时目录、复制数据目录；
  - T01：只读调用 GitHub API（`gh api`）、code.videolan.org 等 GitLab 的公开 API、ghcr.io 的匿名镜像清单接口；按 `scripts/libmpv-source.lock.json` 下载源码包到 `E:\watch\tmp\m7-libmpv\sources\`；
  - T03：把 `E:\watch\tmp\appdata` 复制到 `E:\watch\tmp\appdata-m7-cache`，在副本里删除一个视频的翻译缓存；
  - T04：从 `https://www.gnu.org/licenses/lgpl-3.0.txt`、`https://www.gnu.org/licenses/gpl-3.0.txt`、`https://www.apache.org/licenses/LICENSE-2.0.txt` 下载许可证全文；推送 tag `v0.7.0-test.1`（失败重试时依次用 `-test.2`、`-test.3`），让 `release.yml` 生成预发布，下载其中的 `SHA256SUMS.txt` 和 `releases.win.json` 核对，之后用 `gh release delete <tag> --cleanup-tag --yes` 删除该预发布和 tag；
  - T05：卸载 `E:\watch\tmp\installed\CineGloss.App` 现有的 M0 安装；把本机打出的测试版本安装到同一目录、升级、最后卸载；解压便携版到 `tmp/`；T05、T06 的安装版检查若新建了 `%LOCALAPPDATA%\CineGloss`（规划时不存在），删除它；
  - T06：网页检索 CineGloss 的商标和应用商店同名情况；在本机安装 `1.0.0-rc.1` 供用户检查；用户检查通过且仓库扫描无问题后，依次：创建预发布 `libmpv-v0.42.0-source` 并上传 T01 的源码包、`gh repo edit junhao68777-glitch/cine-gloss --visibility public --accept-visibility-change-consequences`、推送 tag `v0.9.0` 和 `v0.9.1`、下载 `v0.9.0` 的安装包安装并测试升级、删除这两个 release 和 tag 并卸载测试安装、提交 `docs/releases/v1.0.0.md`、推送 tag `v1.0.0` 生成正式版。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。下列情况属于这一类：T01 某个组件的源码无法取得或单个源码文件超过 2 GiB；T06 发现商标或商店同名冲突、Windows App SDK 条款不允许本项目这样随包分发、仓库历史里有密钥 / 个人数据 / 影视字幕原文。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 两个视频共用同一份字幕，用户只想删其中一个 | 两个都变为“未翻译”，确认框事先列出另一个；重新打开被删的视频不再显示旧译文 | T03 `SqliteTranslationCacheMaintenanceTests.Shared_source_reports_other_videos_and_deletes_them_together`、步骤 9 的副本检查 |
| 删除时该视频正在翻译，进行中的批次在删除后写回结果 | 先停止并等任务结束（最多 10 秒）再删；超时不删并提示 | T03 `TranslationQueueTests.StopAndWait_returns_after_running_job_stops`、`CacheSettingsViewModelTests.Delete_reports_timeout_without_deleting` |
| 发布目录多出未登记的第三方 DLL（如元包带进的 ML / AI 组件） | 打包失败并指出未覆盖的包 | T04 `Test-ThirdPartyComponents.ps1` 步骤 6 的反例检查 |
| 用户在播放或翻译中，更新下载完成后点“立即重启” | 播放页不显示提示条；有翻译任务时先确认；更新器等应用正常退出后安装并重启 | T05 `UpdateViewModelTests.Restart_confirmation_when_translations_active`、步骤 11 的本机升级 |
| 源码预发布让更新源误判“最新版本” | 预发布被 `GithubSource(prerelease: false)` 跳过，v0.9.0 仍能找到 v0.9.1 | T06 步骤 9 的 GitHub 真实升级（源码预发布已存在时进行） |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `scripts/libmpv-source.lock.json` | libmpv 构建来源与每个组件的确切源码 | T01 |
| `scripts/Get-LibmpvSource.ps1` | 核对 DLL 配置串的覆盖、下载并校验源码、生成 README | T01 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | `AppTheme`、`AppearanceSettings` | T02 |
| `source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | 读设置时规范化 `Appearance.Theme` | T02 |
| `source/CineGloss.Presentation/Settings/SettingsViewModel.cs` | 外观选项与读写 | T02 |
| `source/CineGloss.App.Windows/Themes/BrowseBrushes.cs` | 按元素实际主题取 `BrowseTheme.xaml` 画刷 | T02 |
| `source/CineGloss.App.Windows/Themes/ThemeController.cs` | 应用主题设置、标题栏按钮颜色 | T02 |
| `source/CineGloss.App.Windows/Themes/Motion.cs` | 减少动画判断与无过渡导航 | T02 |
| `source/CineGloss.App.Windows/Controls/AppearanceSettingsPanel.xaml(.cs)` | 设置“外观”组 | T02 |
| `source/CineGloss.App.Windows/Input/HiddenCursor.cs` | 播放页透明指针（试做，失败则不提交） | T02 |
| `source/tests/CineGloss.Core.Tests/BrowseColorTests.cs` | 浏览页不写死颜色 | T02 |
| `source/CineGloss.Core/Translation/Cache/TranslationCacheMaintenance.cs` | 缓存维护的记录类型与 `ITranslationCacheMaintenance` | T03 |
| `source/CineGloss.Core/Translation/Queue/TranslationQueue.cs` | `StopAndWaitAsync`、`Forget` | T03 |
| `source/CineGloss.Infrastructure/Storage/SqliteTranslationCacheMaintenance.cs` | 列表、统计、删除计划与事务删除 | T03 |
| `source/CineGloss.Presentation/Settings/CacheSettingsViewModel.cs` | 缓存管理文案、确认框内容、删除流程 | T03 |
| `source/CineGloss.Presentation/Settings/AboutViewModel.cs` | 关于页版本与更新行文案 | T03（T05 改） |
| `source/CineGloss.App.Windows/Controls/CacheSettingsPanel.xaml(.cs)`、`AboutSettingsPanel.xaml(.cs)` | 设置“缓存管理”“关于”组 | T03（T05 改关于） |
| `source/CineGloss.App.Windows/AppVersion.cs` | 程序集版本串 | T03 |
| `source/Directory.Build.props` | `<Version>0.0.0-dev</Version>` | T03 |
| `source/Directory.Packages.props`、`source/CineGloss.App.Windows/CineGloss.App.Windows.csproj` | Windows App SDK 组件包；复制 `LICENSE`、`THIRD-PARTY-NOTICES.md` | T03（csproj 复制）、T04（包） |
| `licenses/LGPL-3.0.txt`、`GPL-3.0.txt`、`Apache-2.0.txt` | 许可证全文 | T04 |
| `scripts/Copy-ReleaseLicenses.ps1` | 组装发布目录的 `licenses/` | T04 |
| `scripts/third-party-components.json`、`scripts/Test-ThirdPartyComponents.ps1` | 组件清单与核对 | T04 |
| `scripts/Build-Package.ps1` | 打包（版本、许可、核对、vpk） | T03、T04 |
| `scripts/Test-Installer.ps1` | 静默安装、启动检查、静默卸载 | T04 |
| `scripts/New-ReleaseNotes.ps1` | 生成发布说明 | T04 |
| `.github/workflows/release.yml`、`package-smoke.yml` | `v*` tag 发布；打包试跑加安装检查 | T04 |
| `THIRD-PARTY-NOTICES.md` | libmpv 许可说明与源码位置；修正组件表 | T01、T04 |
| `source/CineGloss.Core/Abstractions/IAppUpdater.cs` | 更新接口 | T05 |
| `source/CineGloss.App.Windows/Updates/VelopackAppUpdater.cs` | Velopack 实现 | T05 |
| `source/CineGloss.Presentation/Settings/UpdateViewModel.cs` | 更新状态机与文案 | T05 |
| `scripts/Start-App.ps1` | `-UpdateSource` | T05 |
| `docs/releases/v1.0.0.md` | v1.0.0 发布说明正文 | T06 |
| `docs/tasks/2026-11-29-m7-release/acceptance.md`、`record.md` | 验收与记录 | T01 建，各任务登记 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 `m7/libmpv-source` | libmpv 源码锁定文件、下载脚本、本机下载齐全的源码包 | 无 | `scripts/` 两个新文件；`THIRD-PARTY-NOTICES.md` 第 2 节；architecture-release 第 5 节；验收与记录 |
| T02 `m7/appearance` | 主题、减少动画、浏览页颜色走画刷；隐藏指针试做 | 无 | Core 设置模型；Infrastructure 设置存储；Presentation `SettingsViewModel`；App.Windows `Themes/`、浏览页 XAML 与代码、播放页两处动画、设置页、`MainWindow`、`PageNavigator`；Core 测试 |
| T03 `m7/cache-about` | 缓存管理、关于页（版本、许可证、来源、源代码地址） | T02（画刷与设置页结构） | Core 缓存维护与队列；Infrastructure 仓储；Presentation 两个 ViewModel；App.Windows 两个面板、`AppServices`、`AppVersion`、csproj；`Directory.Build.props`；`Build-Package.ps1` 去掉复制 |
| T04 `m7/release-pipeline` | 组件包、`licenses/`、组件核对、发布说明、`release.yml`、CI 安装检查；测试 tag 预发布 | T01（源码发布地址写进说明）、T03（版本号、许可证复制） | `licenses/`；`scripts/` 五个文件；两个工作流；两个 props/csproj；`THIRD-PARTY-NOTICES.md`；architecture-release 第 1、3、4 节 |
| T05 `m7/auto-update` | 检查、提示条、关于页更新行、重启安装；本机三版本升级 | T04 | Core `IAppUpdater`；Presentation `UpdateViewModel`、`AboutViewModel`；App.Windows `Updates/`、`ShellPage`、`AboutSettingsPanel`、`App.xaml.cs`、`AppServices`；`Start-App.ps1`；architecture-release 第 6 节 |
| T06 | 发布前核查、逐条验收、用户检查、源码上传、仓库公开、GitHub 升级实测、v1.0.0、M7 收尾 | T01～T05 | 只改文档和外部状态；修复走 `m7/<简短英文名>` 分支 |

开始执行前的文档状态（规划时已提交到 `main`）：本计划；`docs/architecture/architecture-release.md` v1.0（新建）；`architecture.md` v1.14（第 6、8 节改为指向新文件，第 4.1 节加删除缓存规则）；`product-design.md` v1.5（外观、缓存管理、关于、UX-SET-04～07）；`roadmap.md` v1.10（M7 改为 6 个任务）；`status.md`（M7 进行中）；`AGENTS.md` 文档表加 architecture-release。

## T01：libmpv 对应源码锁定与下载

**目标与验收：** `scripts/libmpv-source.lock.json` 列出编进官方 `libmpv-2.dll`（v0.42.0 x64 LGPL）的每个组件的确切源码；`scripts/Get-LibmpvSource.ps1 -Dll <DLL>` 核对 DLL 内 FFmpeg 配置串里启用的每一项都有组件覆盖，下载全部源码包并逐个校验大小和 SHA-256，生成 `README.md`。验收：A01（覆盖核对通过）、A02（全部下载校验通过，记录总大小）。

**依赖与已知事实：** 见“规划时核实的事实”第 1、2 条。日志在 `E:\watch\tmp\m7-libmpv\job-win64-lgpl.log`。`scripts/Get-Deps.ps1` 已有“下载 → 校验大小和 SHA-256”的写法可参考（不复用其参数）。

**阅读入口：** architecture-release 第 5 节；`scripts/Get-Deps.ps1`（下载与校验）；mpv 仓库 `ci/build-mingw64-full.sh`（`gh api "repos/mpv-player/mpv/contents/ci/build-mingw64-full.sh?ref=v0.42.0" --jq .content | base64 -d`）；BtbN/FFmpeg-Builds 仓库 `scripts.d/`。

**Files：**

- Create：`scripts/libmpv-source.lock.json`、`scripts/Get-LibmpvSource.ps1`；`docs/tasks/2026-11-29-m7-release/acceptance.md`、`record.md`
- Modify：`THIRD-PARTY-NOTICES.md` 第 2 节 libmpv；`docs/architecture/architecture-release.md` 第 5 节（按结果改写，删除“目标规则，尚未实现”中已实现的部分，保留“上传在 T06”的说明）
- Test：脚本运行结果（无 C# 测试）
- 允许写入：上述文件；`E:\watch\tmp\m7-libmpv\`
- 禁止写入：`source/`；`scripts/deps.lock.json`

**Interfaces：**

- Consumes：不适用。
- Produces：

```text
scripts/Get-LibmpvSource.ps1
  -OutDir <目录>   默认 <仓库>/tmp/m7-libmpv/sources
  -Dll <路径>      可选；给出时先核对覆盖，不通过退出 1
  -Record          可选；为 size 或 sha256 为空的组件下载后填入并写回锁定文件
  退出码 0：全部组件已下载且校验通过，OutDir 下有 README.md 和 libmpv-source.lock.json 副本
```

```json
{
  "schemaVersion": 1,
  "libmpv": { "version": "v0.42.0", "asset": "libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip",
              "sha256": "8e5f77430efc53ef175804ba6618527e3af0448a0dcabf04d3cc72659d1a6fce" },
  "build": {
    "run": "https://github.com/mpv-player/mpv/actions/runs/41936479105",
    "job": "mingw64-full (win64, lgpl)",
    "image": "ghcr.io/btbn/ffmpeg-builds/win64-lgpl@sha256:d2290020ecfd15e95366c828f236c7e3d8066fd6a92507d93b6b119bc3aed48a",
    "ffmpegBuildsCommit": "<40 位提交>",
    "ffmpegBuildsEvidence": "image-label | before-image-created | before-pull",
    "script": "ci/build-mingw64-full.sh@v0.42.0"
  },
  "configureIgnore": ["version3", "pthreads", "static", "cuda-llvm", "schannel"],
  "components": [
    { "name": "ffmpeg", "repo": "https://github.com/FFmpeg/FFmpeg", "ref": "<40 位提交>",
      "url": "https://github.com/FFmpeg/FFmpeg/archive/<提交>.tar.gz", "file": "ffmpeg-<提交>.tar.gz",
      "size": 0, "sha256": "", "license": "LGPL-3.0-or-later", "evidence": "log", "ffmpegFlags": [] }
  ]
}
```

`evidence` 取值：`log`（CI 日志或 DLL 版本串直接给出）、`ffmpeg-builds`（BtbN 脚本固定的提交或版本）、`clone-time`（克隆时刻默认分支的最新提交）、`wrap`（mpv 仓库 `subprojects/*.wrap` 固定的版本）。`ffmpegFlags` 写该组件覆盖的配置项名（去掉 `--enable-`），如 `"libdav1d"`；一个组件可覆盖多项（如 Vulkan 头文件和加载器分两个组件时，`"vulkan"` 写在两者之一）。

**失败与回滚：** 只读查询和下载到 `tmp/`，不改外部状态。某个仓库或提交已不存在、源码包取不到：先试同一提交的其他地址（GitHub 归档、GitLab 归档、发布页 tarball）；都不行按“必须停下”第 3 类停下，报告组件名和已试地址。单个源码文件超过 2 GiB 同样停下。下载中断时重跑脚本（已校验的文件跳过）。

**结果：** 完成（`41ef862`，PR #55）：97 个组件覆盖 57 项启用配置并完成下载与二次校验（99 文件，1,217,363,075 字节）；源码上传在 T06。

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m7/libmpv-source`；建 `acceptance.md`、`record.md`；计划状态改为“执行中”**

`acceptance.md` 开头两行写用途和更新日期，表头与 M6 验收相同（编号、检查、来源、结果、日期、依据），先列下面各项，结果都写“未验证”；末尾留“需求逐条结果”节（T06 填）：

A01 libmpv 源码覆盖 FFmpeg 配置串（T01）；A02 libmpv 源码下载校验（T01）；A03 浅色、深色、跟随系统截图（T02）；A04 浏览页颜色测试（T02）；A05 减少动画（T02）；A06 播放页隐藏指针（T02）；A07 删除缓存后显示未翻译 TRN-15（T03）；A08 共用字幕与对照表规则（T03）；A09 关于页（T03）；A10 组件清单核对与反例（T04）；A11 测试 tag 生成预发布 NFR-05（T04）；A12 CI 安装检查（T04）；A13 本机升级：立即重启（T05）；A14 本机升级：下次启动安装（T05）；A15 便携版不检查更新（T05）；A16 GitHub 真实升级（T06）；A17 v1.0.0 发布资产与 SHA-256（T06）；A18 仓库扫描 C-02（T06）；U01 外观与减少动画；U02 缓存管理；U03 安装版主流程；U04 关于与更新。`record.md` 开头两行写用途和更新日期，留“已知限制”节。

- [x] **步骤 2：从保存的日志提取构建事实**

运行目录：原项目根，Git Bash。

```bash
L=tmp/m7-libmpv/job-win64-lgpl.log
test "$(stat -c %s $L)" = 881342
grep -nE "Digest: sha256|HEAD is now at|Cloning into|Project version|Subproject .* finished|FFmpeg version|libplacebo version" $L
sed -n '/Subprojects (for host machine)/,/^.*User defined options/p' $L
```

判据：得到镜像摘要、mpv 提交、每个“Cloning into”的目录名和时间戳（行首 UTC 时间）、meson 子项目及版本。日志文件缺失或大小不符时，重新下载：`gh run view -R mpv-player/mpv --job 126946096816 --log > tmp/m7-libmpv/job-win64-lgpl.log`；下载失败（日志已过期）时按“必须停下”第 3 类停下。用 `gh api repos/mpv-player/mpv/commits/b0841e8 --jq .sha`、`gh api repos/FFmpeg/FFmpeg/commits/baa68e6 --jq .sha` 取完整提交号。把镜像摘要、各克隆项和时间戳写进 `record.md`“libmpv 源码”节。

- [x] **步骤 3：确定 BtbN FFmpeg-Builds 的提交**

PowerShell：

```powershell
$token = (Invoke-RestMethod 'https://ghcr.io/token?scope=repository:btbn/ffmpeg-builds/win64-lgpl:pull').token
$h = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.oci.image.index.v1+json, application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.v2+json' }
$m = Invoke-RestMethod -Headers $h 'https://ghcr.io/v2/btbn/ffmpeg-builds/win64-lgpl/manifests/sha256:d2290020ecfd15e95366c828f236c7e3d8066fd6a92507d93b6b119bc3aed48a'
# 是索引时取其中 linux/amd64 的清单再取 config；config 是 blob：/v2/btbn/ffmpeg-builds/win64-lgpl/blobs/<config digest>
```

判据与分支：config 的 `config.Labels` 有 `org.opencontainers.image.revision` 时用它，`ffmpegBuildsEvidence = image-label`；否则取 config 的 `created`，用 `gh api "repos/BtbN/FFmpeg-Builds/commits?sha=master&until=<created>&per_page=1" --jq '.[0].sha'`，记 `before-image-created`；清单已取不到时用拉取时刻 `2026-11-04T23:54:31Z` 同样查询，记 `before-pull`。

- [x] **步骤 4：列出 BtbN 镜像里编进 win64-lgpl 的组件**

`gh api "repos/BtbN/FFmpeg-Builds/git/trees/<提交>?recursive=1" --jq '.tree[].path' | grep '^scripts.d/.*\.sh$'`，逐个读脚本（`gh api "repos/BtbN/FFmpeg-Builds/contents/<路径>?ref=<提交>" --jq .content | base64 -d`）。取 `SCRIPT_REPO`、`SCRIPT_COMMIT`（或 `SCRIPT_TAG`、`SCRIPT_REV`、脚本里下载的版本化 tarball 地址）；按 `ffbuild_enabled` 判断 `TARGET=win64`、`VARIANT=lgpl` 时是否启用，未启用的跳过；没有源码仓库的工具脚本（只配置工具链的）跳过。每个启用的组件写一条，`evidence = ffmpeg-builds`，`license` 按其仓库的许可证文件填 SPDX 标识。

- [x] **步骤 5：列出 mpv 构建脚本现场拉取的组件**

读 mpv `ci/build-mingw64-full.sh`（v0.42.0）里每个 `$gitclone <地址> [目录]` 和 `gettar <地址>`：

- `gettar`：版本由脚本里的变量给出，`evidence = log`，`url` 用脚本里的地址；
- `gitclone`：用步骤 2 的克隆时间戳 `<ts>` 查默认分支在该时刻的最新提交：GitHub 用 `gh api "repos/<o>/<r>/commits?until=<ts>&per_page=1" --jq '.[0].sha'`；GitLab（如 code.videolan.org）用 `https://<主机>/api/v4/projects/<URL 编码的路径>/repository/commits?until=<ts>&per_page=1`；`evidence = clone-time`。日志里有 `HEAD is now at <短号>` 的以日志为准，记 `log`；
- 带子模块的仓库：读父仓库在该提交下的子模块条目（`gh api "repos/<o>/<r>/contents/<子模块路径>?ref=<提交>" --jq .sha`），每个子模块各写一条组件；
- meson 子项目（mujs 等）：按 mpv v0.42.0 的 `subprojects/*.wrap` 写版本和地址，`evidence = wrap`；
- 再加 `mpv` 本身（`https://github.com/mpv-player/mpv/archive/<b0841e8 的完整提交>.tar.gz`，`LGPL-2.1-or-later`）。

源码包地址：GitHub `https://github.com/<o>/<r>/archive/<提交>.tar.gz`；GitLab `https://<主机>/<路径>/-/archive/<提交>/<名称>-<提交>.tar.gz`；`file` 统一为 `<name>-<ref 前 12 位或版本>.<扩展名>`。

- [x] **步骤 6：写 `Get-LibmpvSource.ps1`**

行为：

- 读锁定文件；`-Dll` 给出时，以 Latin-1 读 DLL 字节，取第一个以 `--prefix=/opt/ffbuild` 开头、到 `\0` 为止的串，按出现顺序处理 `--enable-<x>` / `--disable-<x>`（后出现的覆盖前面的），得到启用集合；去掉 `configureIgnore` 后，每项都必须出现在某个组件的 `ffmpegFlags` 里，缺的逐行打印 `missing <x>` 并退出 1；
- 逐个组件：目标文件已存在且大小、SHA-256 都符合则跳过；否则 `Invoke-WebRequest -Uri <url> -OutFile <临时文件>`（走环境里的代理），校验后改名；不符时删除临时文件、打印组件名并退出 1；`-Record` 时为空的 `size`、`sha256` 用下载结果填入，最后按原缩进写回锁定文件；
- 生成 `<OutDir>/README.md`：中英文各一段说明“这些文件是 CineGloss 随包分发的 `libmpv-2.dll`（mpv v0.42.0 官方 Windows x64 LGPL 构建）的对应源码；构建方法：在 `<image>` 容器里运行 mpv 仓库 `<script>`”，再列组件表（名称、版本或提交、文件、许可证、依据）；复制锁定文件到 `OutDir`；
- 结束时打印文件数和总字节数。

- [x] **步骤 7：运行覆盖核对和下载**

```powershell
pwsh -NoProfile -File scripts/Get-LibmpvSource.ps1 -Dll tmp/deps/libmpv/extracted/libmpv-2.dll -Record
pwsh -NoProfile -File scripts/Get-LibmpvSource.ps1 -Dll tmp/deps/libmpv/extracted/libmpv-2.dll
```

判据：两次都退出 0；第二次全部跳过（已校验）；锁定文件里没有空的 `size`、`sha256`。第一次报 `missing` 时回到步骤 4、5 补组件，不改 `configureIgnore`（确需忽略的项另写理由进 `record.md` 后再加）。把文件数和总大小写进 `record.md`，登记 A01、A02。

- [x] **步骤 8：更新 `THIRD-PARTY-NOTICES.md` 第 2 节和 architecture-release 第 5 节**

第 2 节 libmpv 改写为：mpv 自身代码 LGPLv2.1 或更高版本（原始许可文件 `licenses/libmpv/LICENSE.LGPL`）；官方 LGPL 构建链接按 `--enable-version3` 配置的 FFmpeg 等库，整体按 LGPLv3 分发（`licenses/LGPL-3.0.txt`、`licenses/GPL-3.0.txt`）；对应源码：<https://github.com/junhao68777-glitch/cine-gloss/releases/tag/libmpv-v0.42.0-source>，清单见仓库 `scripts/libmpv-source.lock.json`。删掉原来“写在每个 GitHub Release 的说明中”一句。architecture-release 第 5 节按实际依据改写判定方法，开头标注改为“锁定文件和下载脚本已实现（M7 T01）；上传在 v1 发布前完成”。

- [x] **步骤 9：自审、提交、开 PR、等 CI、合并**

提交 `feat: pin libmpv corresponding source (T01)`。PR 写明：源码包总大小、各依据的组件数、未上传（T06）。

## T02：主题、减少动画与浏览页配色

**目标与验收：** 设置新增“外观”组（排在最前）：主题（跟随系统 / 浅色 / 深色）即时生效，浏览页颜色全部来自 `BrowseTheme.xaml`，深色下标题栏按钮可见；播放页始终深色（UX-VIS-01、UX-VIS-02）。“减少动画”打开或 Windows 关闭动画效果时，页面切换无过渡、控制栏立即显示 / 隐藏、字幕立即移动，焦点描边不变（UX-VIS-11）。试做播放页控制栏淡出后隐藏指针。验收：A03（三种主题截图）、A04（`BrowseColorTests`）、A05（减少动画代码路径与截图）、A06（隐藏指针，失败时按预案记录）。

**依赖与已知事实：** 见“规划时核实的事实”第 8 条和“规划时定下的实现决定”的主题、颜色映射、例外三行。`BrowseTheme.xaml` 已有 Light / Dark 两套 15 个画刷（`BrowseWindowBrush` … `BrowseDangerBrush`）。`MainWindow` 设 `ExtendsContentIntoTitleBar = true`，`PageNavigator` 在切页时 `SetTitleBar`。M1 记录“T04 指针隐藏偏差”写了已试过、未成功的三种做法。

**阅读入口：** product-design 第 2.1～2.5 节、第 4 节“外观”；`source/CineGloss.App.Windows/Themes/BrowseTheme.xaml`；`MainWindow.xaml.cs`；`Navigation/PageNavigator.cs`；`Pages/ShellPage.xaml(.cs)`（`ShowContent`、`RenderTasks`、选中项画刷）；`Pages/SettingsPage.xaml(.cs)`（`RenderGamepadKeyTable`、导航按钮）；`Controls/LibrarySettingsPanel.xaml.cs`（`Render`）；`Controls/PosterCard.xaml.cs`（`ResolveToneBrush`）；`Pages/PlayerPage.xaml.cs`（`UpdateVisibility`）；`Controls/SubtitleOverlay.xaml.cs`（`SetControlsVisible`）；`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`（读源码文件的写法）；`docs/tasks/2026-11-28-m1-playback/record.md` “T04 指针隐藏偏差”。

**Files：**

- Create：`source/CineGloss.App.Windows/Themes/BrowseBrushes.cs`、`ThemeController.cs`、`Motion.cs`；`Controls/AppearanceSettingsPanel.xaml(.cs)`；`Input/HiddenCursor.cs`（试做成功才保留）；`source/tests/CineGloss.Core.Tests/BrowseColorTests.cs`
- Modify：`source/CineGloss.Core/Abstractions/AppSettings.cs`；`source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs`；`source/CineGloss.Presentation/Settings/SettingsViewModel.cs`；App.Windows：`MainWindow.xaml.cs`（暴露 `RootFrame`、创建 `ThemeController`）、`Navigation/PageNavigator.cs`、`Pages/ShellPage.xaml(.cs)`、`Pages/SettingsPage.xaml(.cs)`、`Pages/RecentPage.xaml`、`Pages/HomePage.xaml`、`Pages/LibraryWallPage.xaml`、`Pages/TitleDetailPage.xaml`、`Controls/PosterCard.xaml.cs`、`Controls/WideCard.xaml(.cs)`、`Controls/LibrarySettingsPanel.xaml(.cs)`、`Controls/SearchFlyout.xaml`、`Controls/RematchDialog.xaml(.cs)`、`App.xaml.cs`（“找不到源文件”对话框主题）、`Pages/PlayerPage.xaml.cs`（`UpdateVisibility`、指针）、`Controls/SubtitleOverlay.xaml.cs`（`SetControlsVisible`）、`Controls/TranslationPanel.xaml.cs`（对话框主题，只改这一处）
- Test：`source/tests/CineGloss.Infrastructure.Tests/Storage/JsonSettingsStoreTests.cs`（加两个测试）；`source/tests/CineGloss.Presentation.Tests/Settings/SettingsViewModelTests.cs`（加一个）；`source/tests/CineGloss.Core.Tests/BrowseColorTests.cs`
- 允许写入：上述文件；`BrowseTheme.xaml` 只在缺语义画刷时补（补的画刷两套都写，颜色取 product-design 2.2 表）
- 禁止写入：播放页配色；翻译、媒体库逻辑

**Interfaces：**

- Consumes：`ISettingsStore.Current`、`Update`、`Changed`。
- Produces（T03、T05 直接使用）：

```csharp
// Core/Abstractions/AppSettings.cs
public enum AppTheme { System, Light, Dark }
public sealed record AppearanceSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;
    public bool ReduceMotion { get; init; }
}
// AppSettings 加：public AppearanceSettings Appearance { get; init; } = new();

// Presentation/Settings/SettingsViewModel.cs 新成员
public IReadOnlyList<SettingOption<AppTheme>> ThemeOptions { get; }   // 跟随系统、浅色、深色
public AppTheme Theme { get; set; }
public bool ReduceMotion { get; set; }

// App.Windows/Themes/BrowseBrushes.cs
internal static class BrowseBrushes
{
    // 按 scope.ActualTheme 从 BrowseTheme.xaml 的 ThemeDictionaries["Light"|"Dark"] 取画刷
    public static Brush Get(FrameworkElement scope, string key);
}

// App.Windows/Themes/Motion.cs
internal static class Motion
{
    public static bool IsReduced { get; }   // 设置 ReduceMotion 或 !new UISettings().AnimationsEnabled（UISettings 实例缓存）
    public static bool Navigate(Frame frame, Type page, object? parameter);   // 减少时传 SuppressNavigationTransitionInfo
    public static void GoBack(Frame frame);
}

// App.Windows/Themes/ThemeController.cs
internal sealed class ThemeController(MainWindow window, ISettingsStore settings, IUiDispatcher dispatcher) : IDisposable
{
    public void Apply();   // 设 RootFrame.RequestedTheme，刷新标题栏按钮颜色；订阅 Changed、RootFrame.ActualThemeChanged、RootFrame.Navigated
}
```

代码里建的浏览页元素（Shell 任务列表、设置页按键表、媒体库文件夹行、海报状态标签）一律用 `BrowseBrushes.Get(this, key)`，并在宿主的 `ActualThemeChanged` 时重绘。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。隐藏指针：按步骤 9 试一次，判据不通过就撤掉 `HiddenCursor.cs` 和 `PlayerPage` 的相关改动，在 `record.md` 写明结果，`status.md` 的该条保留并改写原因；不影响本任务其他部分的合并。

**结果：** 完成（`2d66138`，PR #56）：外观设置、主题控制器、减少动画、浏览页主题画刷与 `BrowseColorTests` 全部通过；截图留 T06 U01，隐藏指针按预案保留可见。

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m7/appearance`**

- [x] **步骤 2：写设置相关的失败测试**

`JsonSettingsStoreTests`：

```csharp
[Fact]
public void Reads_settings_without_appearance_as_defaults()
{
    // settings.json 只写 {"playback":{"watchedThresholdPercent":5}}
    // 断言：Current.Appearance.Theme == AppTheme.System；ReduceMotion == false
}

[Fact]
public void Normalizes_unknown_theme_to_system()
{
    // settings.json 写 {"appearance":{"theme":"sepia","reduceMotion":true}}
    // 断言：Theme == AppTheme.System；ReduceMotion == true
}
```

`SettingsViewModelTests.Appearance_settings_are_saved`：`ThemeOptions` 的标签为 `["跟随系统", "浅色", "深色"]`；默认 `Theme == AppTheme.System`、`ReduceMotion == false`；设 `Theme = AppTheme.Dark`、`ReduceMotion = true` 后 `store.Current.Appearance` 对应改变。

`sepia` 不是合法枚举名时，`JsonStringEnumConverter` 会让整份反序列化失败；`JsonSettingsStore` 现有的失败回退若是“整份用默认值”，本测试会因 `ReduceMotion` 丢失而失败，此时把 `appearance.theme` 的读取改为按字符串读取后再映射（只对这一项），保证其余设置保留。

- [x] **步骤 3：写 `BrowseColorTests.Browse_views_use_theme_brushes`**

用 `TestPaths.RepoRoot` 定位 `source/CineGloss.App.Windows`，扫描以下文件：`Pages/` 下 `ShellPage`、`HomePage`、`RecentPage`、`LibraryWallPage`、`TitleDetailPage`、`SettingsPage` 的 `.xaml` 与 `.xaml.cs`；`Controls/` 下 `PosterCard`、`WideCard`、`LibrarySettingsPanel`、`SearchFlyout`、`RematchDialog`、`AppearanceSettingsPanel`，以及本里程碑后续新增的 `CacheSettingsPanel`、`AboutSettingsPanel`（文件不存在时跳过）。匹配 `#[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?\b` 和 `Color\.FromArgb\(`、`Colors\.[A-Z]`；允许清单只含：`WideCard.xaml` 的 `#66000000`、`PosterCard.xaml` 的 `#CC111113`、`TitleDetailPage.xaml.cs` 的 `Color.FromArgb(`。断言命中列表为空，失败消息逐行写 `文件:行: 文本`。

- [x] **步骤 4：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~BrowseColorTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~JsonSettingsStoreTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~SettingsViewModelTests"
```

预期：`BrowseColorTests` 列出现有的写死颜色而失败；设置测试因缺少 `Appearance` / `ThemeOptions` 编译失败。

- [x] **步骤 5：实现设置模型、规范化和 ViewModel**

`AppSettings.cs` 按接口加类型；`JsonSettingsStore` 的规范化方法里 `Enum.IsDefined(appearance.Theme)` 为假时改为 `System`；`SettingsViewModel` 按现有属性写法加三个成员（写入用 `settings.Update(s => s with { Appearance = s.Appearance with { … } })`）。重跑两条设置测试，预期通过。

- [x] **步骤 6：实现 `BrowseBrushes`、`ThemeController`、`Motion` 并接入**

- `BrowseBrushes.Get`：从 `Application.Current.Resources.MergedDictionaries` 找到 `Source` 以 `Themes/BrowseTheme.xaml` 结尾的字典，取 `ThemeDictionaries[scope.ActualTheme == ElementTheme.Dark ? "Dark" : "Light"]` 里的键；找不到键时抛 `KeyNotFoundException`（开发期暴露错误）。
- `ThemeController`：`MainWindow` 构造时创建并 `Apply()`，`Closed` 时 `Dispose()`。主题映射见“规划时定下的实现决定”。标题栏按钮颜色用 `AppWindow.TitleBar.ButtonForegroundColor`、`ButtonInactiveForegroundColor`、`ButtonBackgroundColor`、`ButtonInactiveBackgroundColor`、`ButtonHoverBackgroundColor`、`ButtonHoverForegroundColor`，依据 `RootFrame.Content` 的 `ActualTheme`（播放页为深色）。
- `Motion`：`ShellPage.ShowContent` 里 6 处 `ContentFrame.Navigate` 改为 `Motion.Navigate(ContentFrame, …)`；`PageNavigator` 的 `root.Navigate(typeof(ShellPage))`、`root.Navigate(typeof(PlayerPage), session)` 和 `root.GoBack()` 改为 `Motion.Navigate` / `Motion.GoBack`；`PlayerPage.UpdateVisibility` 在 `Motion.IsReduced` 时停止旧动画、直接设 `Opacity`；`SubtitleOverlay.SetControlsVisible` 在 `Motion.IsReduced` 时停止旧动画、直接设 `ShiftTransform.Y` 并同步触发 `Shifted`。
- `ShellPage.xaml` 去掉 `RequestedTheme="Light"`。三处 `ContentDialog`（`App.xaml.cs` 的“找不到源文件”、`TranslationPanel` 的搜索确认、`RematchDialog`）在 `ShowAsync` 前设 `RequestedTheme`（`TranslationPanel` 在播放页内，设为 `ElementTheme.Dark`）。

- [x] **步骤 7：替换写死颜色，做“外观”组**

按“颜色映射”把步骤 3 列出文件里的颜色改为 `{ThemeResource …}` 或 `BrowseBrushes.Get`；`PosterCard.ResolveToneBrush` 改为 `ResolveToneBrush(FrameworkElement scope, StatusTone tone)`，调用处传卡片自身；代码里建元素的宿主在 `ActualThemeChanged` 时重绘。新建 `AppearanceSettingsPanel`（写法同 `LibrarySettingsPanel`，行样式与设置页其他行一致，底色 `BrowseCardBrush`）：“主题”下拉框和“减少动画”开关，说明文字按 product-design 第 4 节原文；`SettingsPage` 左侧导航最前加“外观”按钮，右侧最前放面板。重跑步骤 4 的三条命令，预期全部通过；登记 A04。

- [x] **步骤 8：截图检查主题和减少动画**

准备：`Copy-Item -Recurse tmp/appdata tmp/appdata-m7-ui`（已存在则先删）。构建 `dotnet build source/CineGloss.slnx -c Debug`。三轮启动（每轮先改 `tmp/appdata-m7-ui/Settings/settings.json` 的 `appearance.theme` 为 `light`、`dark`、`system`），`$env:CINEGLOSS_DATA_DIR='E:\watch\tmp\appdata-m7-ui'` 后运行 `scripts/Start-App.ps1`，截首页、电视剧墙、一个详情页、设置页顶部、设置页“媒体库”组、搜索浮层。

判据（读图）：浅色与 product-design 2.2 的浅色语义一致；深色下没有浅色底块、文字可读、标题栏最小化 / 最大化 / 关闭按钮可见；`system` 一轮与当前 Windows 主题一致（不改 Windows 设置，另一种系统主题记“未验证（U01）”）；从深色浏览页进播放页再返回，播放页为深色、返回后浏览页仍为深色。减少动画：设 `"reduceMotion": true` 启动，切换导航项后 100 ms 内截图，内容已完整显示；播放页鼠标静止 3 秒后控制栏立即消失。登记 A03、A05（手感留 U01）。

- [x] **步骤 9：试做隐藏指针**

在 `Input/HiddenCursor.cs` 用 CsWin32 创建 1×1 全透明 `HCURSOR`（`CreateCursor`，AND 掩码全 1、XOR 掩码全 0），经 Windows App SDK 的 `IInputCursorStaticsInterop.CreateFromHCursor` 得到 `InputCursor`；`PlayerPage` 在控制栏淡出时把播放区域根元素的 `ProtectedCursor` 设为它，控制栏重新显示或指针移出窗口时恢复为 `InputSystemCursor.Create(InputSystemCursorShape.Arrow)`。

检查：`scripts/Start-App.ps1 -File tmp/samples/sample.mkv` 播放，指针移到画面中央后静止 4 秒，运行 `scripts/Invoke-AppWindow.ps1 -Action CursorState`，期望报告指针不可见；再 `-Action MoveCursor -X <中央+40> -Y <中央>` 后 `CursorState` 报告可见。两项都满足登记 A06 通过，并把 `status.md` 该条删除（随本任务 PR）；否则按“失败与回滚”撤掉，A06 记“失败（按预案保留可见）”。

- [x] **步骤 10：自审、提交、开 PR、等 CI、合并**

提交 `feat: add theme and reduce-motion settings (T02)`。PR 写明截图结论、`system` 只验证了当前系统主题、隐藏指针结果。

## T03：缓存管理与关于页

**目标与验收：** 设置新增“缓存管理”“关于”两组（排在最后）。缓存管理按 UX-SET-04 列出翻译过的视频和总占用；“删除缓存”按 UX-SET-05 确认后删除，删除后再打开该视频显示为“未翻译”（TRN-15）；共用同一份字幕的视频一起删除并事先列出；对照表按规则询问；翻译中的先停止。关于页按 UX-SET-06 显示版本（T03 先不做更新行，开发构建显示“开发版不检查更新”）、许可证、源代码地址、数据来源。验收：A07、A08、A09。

**依赖与已知事实：** 表结构见 `0005_translation.sql`（`translation_revision`、`cue_result ON DELETE CASCADE`、`media_translation`）和 `0006_media_identity.sql`（`series_context` 主键 `series_key, revision`）；`SqliteDatabase` 打开连接时执行 `PRAGMA foreign_keys=ON`。`TranslationQueue.Stop(mediaId)` 只请求停止；`TranslationJob.IsActive` 为 `Queued`/`PreparingContext`/`Running`；`TranslationChangeKind.JobRemoved` 已定义但未使用。`TranslationText.VideoStatus` 给出“翻译中 xx%”“已翻译”“部分翻译”“未翻译”。`AppServices` 用 `queue.StatusOf` 给 ViewModel 传委托。

**阅读入口：** architecture.md 4.1“按视频删除翻译缓存”；product-design UX-SET-04～06；`source/CineGloss.Core/Translation/Cache/ITranslationStore.cs`、`TranslationCache.cs`；`source/CineGloss.Core/Translation/Queue/TranslationQueue.cs`（`Stop`、`StatusOf`、`WorkerLoopAsync`）；`source/CineGloss.Infrastructure/Storage/SqliteTranslationStore.cs`；`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteTranslationStoreTests.cs`（临时库写法）；`source/tests/CineGloss.Core.Tests/Translation/TranslationQueueTests.cs`（队列与假传输层）；`source/CineGloss.App.Windows/AppServices.cs`。

**Files：**

- Create：`source/CineGloss.Core/Translation/Cache/TranslationCacheMaintenance.cs`；`source/CineGloss.Infrastructure/Storage/SqliteTranslationCacheMaintenance.cs`；`source/CineGloss.Presentation/Settings/CacheSettingsViewModel.cs`、`AboutViewModel.cs`；`source/CineGloss.App.Windows/Controls/CacheSettingsPanel.xaml(.cs)`、`AboutSettingsPanel.xaml(.cs)`、`AppVersion.cs`
- Modify：`TranslationQueue.cs`；`AppServices.cs`；`Pages/SettingsPage.xaml(.cs)`（导航与宿主）；`CineGloss.App.Windows.csproj`（复制 `LICENSE`、`THIRD-PARTY-NOTICES.md`）；`source/Directory.Build.props`（`<Version>0.0.0-dev</Version>`）；`scripts/Build-Package.ps1`（删去 `Copy-Item -LiteralPath 'LICENSE', 'THIRD-PARTY-NOTICES.md'`，改为在“Missing published file”检查里加这两个文件）；`docs/architecture/architecture.md` 4.1（删去“目标规则，尚未实现”）
- Test：`source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteTranslationCacheMaintenanceTests.cs`；`source/tests/CineGloss.Core.Tests/Translation/TranslationQueueTests.cs`（加两个）；`source/tests/CineGloss.Presentation.Tests/Settings/CacheSettingsViewModelTests.cs`、`AboutViewModelTests.cs`
- 允许写入：上述文件
- 禁止写入：翻译缓存身份、修订规则；数据库迁移（本任务不加迁移）

**Interfaces：**

- Consumes：T02 的 `BrowseBrushes.Get`、设置页结构；`TranslationText.VideoStatus`；`VideoTranslationStatus`。
- Produces：

```csharp
// Core/Translation/Cache/TranslationCacheMaintenance.cs
public sealed record CachedVideo(string MediaId, string Title, string? SeriesTitle, int? Season, int? Episode,
    string SourceHash, DateTimeOffset LastTranslatedUtc);
public sealed record CacheTotals(int VideoCount, long Bytes);
public sealed record GlossaryUse(string SeriesKey, string? SeriesTitle, int OtherEpisodeCount); // 其他 source_hash 中锁定该键的个数
public sealed record CacheDeletionPlan(CachedVideo Video, IReadOnlyList<CachedVideo> SharedWith, IReadOnlyList<GlossaryUse> Glossaries);
public sealed record CacheDeletionResult(int Revisions, int Videos, int Glossaries);
public interface ITranslationCacheMaintenance
{
    IReadOnlyList<CachedVideo> ListVideos();
    CacheTotals Totals();
    CacheDeletionPlan? Plan(string mediaId);                       // 该视频不在列表里时为 null
    CacheDeletionResult Delete(string mediaId, bool deleteUnusedGlossaries); // 一个事务；只删 OtherEpisodeCount == 0 的对照表
}

// Core/Translation/Queue/TranslationQueue.cs 新成员
public Task<bool> StopAndWaitAsync(string mediaId, TimeSpan timeout, CancellationToken ct); // 没有活动任务时立即 true；超时 false
public void Forget(string mediaId);   // 移除非活动任务；有移除时触发 Changed(JobRemoved)

// Presentation/Settings/CacheSettingsViewModel.cs
public sealed record CacheVideoItem(string MediaId, string Title, string StatusText);
public sealed record CacheDeletePrompt(string MediaId, string Title, IReadOnlyList<string> Paragraphs,
    string? GlossaryCheckboxText, bool StopsTranslation);
public sealed class CacheSettingsViewModel(
    ITranslationCacheMaintenance cache,
    Func<string, VideoTranslationStatus> statusOf,
    Func<string, TimeSpan, CancellationToken, Task<bool>> stopAndWait,
    Action<string> forget,
    IAppLog log)
{
    public string SummaryText { get; }                 // UX-SET-04
    public IReadOnlyList<CacheVideoItem> Items { get; }
    public void Reload();
    public CacheDeletePrompt? PrepareDelete(string mediaId);
    public Task<string?> DeleteAsync(CacheDeletePrompt prompt, bool deleteGlossary, CancellationToken ct); // 成功返回 null 并 Reload；超时返回 UX-SET-05 的超时文案
    public static string FormatSize(long bytes);
}

// Presentation/Settings/AboutViewModel.cs（T03 版本；T05 加 IAppUpdater）
public sealed class AboutViewModel(string informationalVersion)
{
    public string VersionText { get; }     // “CineGloss 1.0.0”；以 0.0.0-dev 开头时“CineGloss 开发版”
    public string UpdateRowText { get; }   // T03 固定为“开发版不检查更新”（非开发版为空串）
    public const string SourceUrl = "https://github.com/junhao68777-glitch/cine-gloss";
    public const string ReleasesUrl = "https://github.com/junhao68777-glitch/cine-gloss/releases";
    public const string DataSourceText = "影视资料来自 TMDB；本产品与 TMDB 无隶属关系";
}

// App.Windows/AppVersion.cs
internal static class AppVersion { public static string Informational { get; } } // 去掉 '+' 及之后
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。数据目录副本出问题时删掉 `tmp/appdata-m7-cache` 重新复制；不动 `tmp/appdata` 原目录。

**结果：** 完成（`9404720`，PR #57）：缓存列表/统计/联删/对照表规则/停止等待与关于页已实现，44 项定向测试与 `package-smoke` 全通过；界面交互留 T06 U02/U04。

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m7/cache-about`**

- [x] **步骤 2：写仓储失败测试 `SqliteTranslationCacheMaintenanceTests`**

用临时库（同 `SqliteTranslationStoreTests`）；数据用 `SqliteMediaItemRepository.GetOrAdd`、`SqliteTranslationStore.CreateBuilding` / `SaveResults` / `Promote` / `LinkMedia`、`SqliteSeriesContextStore.Save` 准备；剧集与季集用 `SqliteLibraryRepository` 的扫描写入或直接 SQL 插入 `library_title` 并更新 `media_item.title_id`、`season`、`episode`。

```csharp
[Fact] public void Lists_linked_videos_newest_first_with_titles()
// m1（电影，title "Movie A"，修订 created T0）、m2（剧集，display_title "权力的游戏"，S05E02，修订 T0+1h）
// 断言：ListVideos() 顺序 [m2, m1]；m2.SeriesTitle == "权力的游戏"、Season 5、Episode 2；m1.SeriesTitle == null
// 只有 media_translation、没有修订的 m3 不出现

[Fact] public void Delete_removes_revisions_results_and_links_for_source()
// m1 有 ready 修订（3 条结果）和一个 building 修订（1 条结果），同一 source_hash
// Delete("m1", false) 返回 Revisions 2、Videos 1、Glossaries 0
// 断言：store.LinkedSourceHash("m1") == null；Find(key, Ready) == null；cue_result 行数为 0；ListVideos() 为空

[Fact] public void Shared_source_reports_other_videos_and_deletes_them_together()
// m1、m2 LinkMedia 到同一 source_hash "S"，m3 到 "T"
// Plan("m1").SharedWith 只含 m2；Delete("m1", false) 后 m1、m2 的 LinkedSourceHash 为 null，m3 不变

[Fact] public void Glossary_offered_only_when_no_other_episode_uses_it()
// series_context "tv:x" 修订 1；S 的修订锁定 ("tv:x",1)；T 的修订也锁定 ("tv:x",1)
// Plan(m1).Glossaries == [("tv:x", 剧名, 1)]；Delete(m1, true) 后 SqliteSeriesContextStore.Latest("tv:x") 仍在
// 先删 T 所在视频再删 m1（true）：Latest("tv:x") == null，返回 Glossaries 1

[Fact] public void Totals_sum_utf8_bytes_of_results()
// 一条结果 translation "你好"（6 字节）、glosses "[]"（2 字节）；断言 Totals() == new CacheTotals(1, 8)
```

- [x] **步骤 3：写队列失败测试**

`TranslationQueueTests`：

- `StopAndWait_returns_after_running_job_stops`：用现有假传输层让第一批挂起（同文件里已有的挂起写法），`Start` 后等状态为 `Running`，调用 `StopAndWaitAsync("m1", TimeSpan.FromSeconds(10), ct)`，断言返回 `true` 且 `Snapshot("m1").State == JobState.Stopped`；对不存在的 `"none"` 立即返回 `true`。
- `Forget_removes_inactive_job_snapshot`：任务停止后 `Forget("m1")`，断言 `Snapshot("m1") == null`，且收到一次 `TranslationChangeKind.JobRemoved`；对活动任务调用 `Forget` 不移除。

- [x] **步骤 4：写 ViewModel 失败测试**

`CacheSettingsViewModelTests`（假 `ITranslationCacheMaintenance` 写在测试文件里，`IAppLog` 用 `MemoryLog`）：

```csharp
[Fact] public void Items_show_titles_and_status_counts()
// 剧集 S05E02 状态 Translated 1234/1234 → ("权力的游戏 第 5 季 第 2 集", "已翻译 · 1,234 条")
// 电影 Partial 300/1234 → "部分翻译 · 300 / 1,234 条"；活动 45% → "翻译中 45%"

[Fact] public void Summary_formats_size()
// 0 个视频 → "还没有翻译过的视频"；(1, 524_288) → "共 1 个视频，小于 1 MB"
// (2, 12_900_000) → "共 2 个视频，约 12.3 MB"；(3, 1_288_490_189) → "共 3 个视频，约 1.2 GB"

[Fact] public void Delete_prompt_lists_shared_videos_and_glossary_choice()
// SharedWith 4 个 → 第二段 "另有 4 个视频使用同一份字幕，它们的译文会一起删除：A、B、C 等 4 个"
// Glossaries [("tv:x","权力的游戏",0)] → GlossaryCheckboxText == "同时删除‘权力的游戏’的人名术语对照表（之后翻译这部剧时会重新生成）"
// Glossaries [("tv:x",null,2)] → 段落含 "‘这部剧’的其他 2 集仍在使用人名术语对照表，对照表保留。"，复选框为 null

[Fact] public void Delete_stops_active_translation_first()
// statusOf 返回 IsActive；断言 stopAndWait 先被调用、随后 Delete 被调用、forget 被调用；StopsTranslation == true

[Fact] public void Delete_reports_timeout_without_deleting()
// stopAndWait 返回 false → 返回 "停止翻译超时，没有删除缓存，请稍后再试。"，Delete 未调用
```

`AboutViewModelTests.Version_text_for_release_and_dev`：`"1.0.0"` → `"CineGloss 1.0.0"`；`"0.0.0-dev"` → `"CineGloss 开发版"`、`UpdateRowText == "开发版不检查更新"`。

首段固定为 `"删除后，‘<标题>’的译文和本句释义需要重新翻译，会重新请求 AI 接口。"`，活动时加 `"这个视频正在翻译，删除前会先停止翻译。"`；段落顺序：首段、共用、翻译中、对照表保留说明。

- [x] **步骤 5：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~SqliteTranslationCacheMaintenanceTests"
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~TranslationQueueTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~CacheSettingsViewModelTests|FullyQualifiedName~AboutViewModelTests"
```

预期：因缺少类型或成员编译失败。

- [x] **步骤 6：实现 Core、Infrastructure 与 ViewModel**

- `SqliteTranslationCacheMaintenance(SqliteDatabase database)`：`Delete` 在一个事务里：按 `mediaId` 取 `source_hash` S；收集 S 的修订锁定的 `glossary_series_key` 集合 K；`deleteUnusedGlossaries` 时，对每个 k 计算“`source_hash <> S` 且锁定 k 的修订数”，为 0 的 `DELETE FROM series_context WHERE series_key = $k`；`DELETE FROM translation_revision WHERE source_hash = $S`；`DELETE FROM media_translation WHERE source_hash = $S`。`OtherEpisodeCount` 为锁定 k 的其他 `source_hash` 的去重个数。剧名取自该视频所属作品（`media_item.title_id` → `library_title`）。
- `TranslationQueue.StopAndWaitAsync`：在 `gate` 内取任务；无任务或非活动返回 `true`；否则订阅 `Changed`（`MediaId` 相同且任务已非活动时完成），调用 `Stop`，`Task.WhenAny(完成, Task.Delay(timeout, ct))`；退出前取消订阅。`Forget`：在 `gate` 内对非活动任务从 `jobs`、`activeOrder` 移除，然后触发 `JobRemoved`。
- `CacheSettingsViewModel.DeleteAsync`：`statusOf(id).IsActive` 时先 `stopAndWait(id, TimeSpan.FromSeconds(10), ct)`，`false` 返回超时文案；然后 `cache.Delete`，对被删的每个视频 `forget`，写日志 `cache delete <修订数> <视频数> <对照表数> <毫秒>`，`Reload()`。
- `AppServices`：注册 `ITranslationCacheMaintenance`（单例）、`CacheSettingsViewModel`（瞬态，委托取 `queue.StatusOf`、`queue.StopAndWaitAsync`、`queue.Forget`）、`AboutViewModel`（瞬态，`AppVersion.Informational`）。

重跑步骤 5，预期全部通过。

- [x] **步骤 7：实现两个设置面板与版本号**

- `CacheSettingsPanel`：顶部摘要；每行片名、状态、右侧“删除缓存”；点按钮后 `PrepareDelete`，用 `ContentDialog`（标题“删除翻译缓存？”，段落逐个 `TextBlock`，有 `GlossaryCheckboxText` 时加 `CheckBox`，主按钮“删除”、关闭按钮“取消”、默认关闭按钮、`RequestedTheme` 同面板）确认；`DeleteAsync` 返回文案时在面板顶部显示（危险色）。面板显示时订阅 `TranslationQueue.Changed`，用现有 `ReloadThrottle` 1 秒节流后 `Reload`。
- `AboutSettingsPanel`：按 UX-SET-06：版本行、更新行（T03 只显示 `UpdateRowText`，为空时隐藏）、“本软件按 MIT 许可证开源”+“查看许可证”、“第三方组件”+“查看第三方声明”、`licenses` 存在时“打开许可证文件夹”、源代码 `HyperlinkButton`（显示 `github.com/junhao68777-glitch/cine-gloss`）、数据来源一行。打开方式见“规划时定下的实现决定”。
- `SettingsPage`：左侧导航末尾加“缓存管理”“关于”，右侧末尾放两个面板。
- csproj：`<None Include="..\..\LICENSE" Link="LICENSE" CopyToOutputDirectory="PreserveNewest" />` 和同样的 `THIRD-PARTY-NOTICES.md`；`Directory.Build.props` 加 `<Version>0.0.0-dev</Version>`；`Build-Package.ps1` 按 Files 节修改。

- [x] **步骤 8：构建并运行受影响的测试**

```bash
dotnet build source/CineGloss.slnx -c Debug
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~BrowseColorTests|FullyQualifiedName~TranslationQueueTests|FullyQualifiedName~ProjectDependencyTests"
```

预期：构建 0 警告；测试全部通过（`BrowseColorTests` 现在也扫描两个新面板）。

- [x] **步骤 9：在数据副本上走一遍删除（TRN-15）**

```powershell
if (Test-Path tmp/appdata-m7-cache) { Remove-Item -Recurse -Force tmp/appdata-m7-cache }
Copy-Item -Recurse tmp/appdata tmp/appdata-m7-cache
$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-m7-cache'
pwsh -NoProfile -File scripts/Start-App.ps1
```

截设置“缓存管理”组（判据：摘要与列表符合 UX-SET-04）。选列表里一个片源文件存在的视频，点“删除缓存”，截确认框（判据：段落符合 UX-SET-05），点“删除”；列表少了它（以及共用字幕的视频）。从最近观看或媒体库打开该视频，截字幕菜单或翻译面板，判据为“未翻译”、没有译文。副本里没有任何翻译缓存时，A07 的界面部分记“未验证（U02）”，以步骤 2 的测试为准。截“关于”组（判据：版本“CineGloss 开发版”、“开发版不检查更新”、三个许可证按钮中前两个可点并用记事本打开正确文件、来源声明）。登记 A07～A09。

- [x] **步骤 10：自审、提交、开 PR、等 CI、合并**

提交 `feat: add translation cache management and about page (T03)`。

## T04：发布流程

**目标与验收：** `scripts/Build-Package.ps1 -Version <版本>` 产出的发布目录里有 `licenses/` 全部文件、没有 ML / AI 组件，组件清单核对通过；推送 `v*` tag 时 `release.yml` 打包、在 CI 机器上安装检查、生成 SHA-256 和发布说明并创建 GitHub Release（带 `-` 的为预发布）。验收：A10（核对通过且反例会失败）、A11（`v0.7.0-test.1` 生成预发布，资产与 SHA-256 正确，NFR-05）、A12（CI 安装检查）。

**依赖与已知事实：** 见“规划时核实的事实”第 2～4 条和“规划时的调整”第 2～5 条。`Build-Package.ps1` 现在：取依赖、建词典、`dotnet publish`、检查三个文件、复制两份许可文件（T03 已改为 csproj 复制）、`vpk pack --packId CineGloss.App --packTitle CineGloss --packVersion $Version --packDir $publish --mainExe CineGloss.exe --outputDir $releases --runtime win-x64 --shortcuts StartMenuRoot`。`package-smoke.yml` 在 PR 改到打包脚本时运行。CI 机器上 `gh` 已安装。

**阅读入口：** architecture-release 第 3、4 节；`scripts/Build-Package.ps1`；`scripts/Test-AppStarts.ps1`；`.github/workflows/package-smoke.yml`、`ci.yml`；`THIRD-PARTY-NOTICES.md`；`scripts/deps.lock.json`。

**Files：**

- Create：`licenses/LGPL-3.0.txt`、`GPL-3.0.txt`、`Apache-2.0.txt`；`scripts/Copy-ReleaseLicenses.ps1`、`scripts/third-party-components.json`、`scripts/Test-ThirdPartyComponents.ps1`、`scripts/Test-Installer.ps1`、`scripts/New-ReleaseNotes.ps1`；`.github/workflows/release.yml`
- Modify：`source/Directory.Packages.props`、`source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`（组件包）；`scripts/Build-Package.ps1`；`.github/workflows/package-smoke.yml`；`THIRD-PARTY-NOTICES.md`（第 1 节 Windows App SDK 文件名、第 3 节表格：删 OpenAI .NET SDK，按核对结果补 Microsoft.Web.WebView2 等；第 4 节 CMUdict 写出锁定的提交号）；`docs/architecture/architecture-release.md` 第 1、3、4 节（删去已实现部分的标注；组件包退回元包时改写第 4 节第一条）
- Test：脚本检查与 CI（无新增 C# 测试）
- 允许写入：上述文件
- 禁止写入：`ci.yml`；`source/` 下除两个包配置文件外的代码

**Interfaces：**

- Consumes：T01 的源码发布地址；T03 的 `<Version>` 与 csproj 复制。
- Produces（T05、T06 使用）：

```text
scripts/Build-Package.ps1 -Version <SemVer> [-OutDir <tmp 下目录>]   产物在 <OutDir>/publish 与 <OutDir>/releases
scripts/Copy-ReleaseLicenses.ps1 -PublishDir <dir> -DepsDir <dir>
scripts/Test-ThirdPartyComponents.ps1 -PublishDir <dir>              不一致时逐行打印原因并退出 1
scripts/Test-Installer.ps1 -Setup <Setup.exe> -InstallDir <dir>      安装→启动 10 秒→卸载→确认目录已删
scripts/New-ReleaseNotes.ps1 -Tag <tag> -ReleasesDir <dir> -OutFile <file>
```

`scripts/third-party-components.json`：

```json
{
  "schemaVersion": 1,
  "components": [
    { "name": ".NET 运行时", "kind": "runtime", "licenses": ["licenses/dotnet-THIRD-PARTY-NOTICES.txt"] },
    { "name": "Windows App SDK", "kind": "nuget", "packages": ["Microsoft.WindowsAppSDK*"], "licenses": ["licenses/WindowsAppSDK-LICENSE.txt"] },
    { "name": "Microsoft.Web.WebView2", "kind": "nuget", "packages": ["Microsoft.Web.WebView2"], "licenses": ["licenses/WebView2-LICENSE.txt"] },
    { "name": "CommunityToolkit.Mvvm", "kind": "nuget", "packages": ["CommunityToolkit.Mvvm"] },
    { "name": "Microsoft.Extensions.DependencyInjection", "kind": "nuget", "packages": ["Microsoft.Extensions.DependencyInjection*"] },
    { "name": "Microsoft.Data.Sqlite", "kind": "nuget", "packages": ["Microsoft.Data.Sqlite*"] },
    { "name": "SQLitePCLRaw", "kind": "nuget", "packages": ["SQLitePCLRaw.*"], "licenses": ["licenses/Apache-2.0.txt"] },
    { "name": "SQLite", "kind": "embedded" },
    { "name": "Velopack", "kind": "nuget", "packages": ["Velopack"] },
    { "name": "libmpv", "kind": "deps-lock", "lock": "libmpv", "licenses": ["licenses/LGPL-3.0.txt", "licenses/GPL-3.0.txt", "licenses/libmpv/LICENSE.LGPL"] },
    { "name": "ECDICT", "kind": "deps-lock", "lock": "ecdict" },
    { "name": "Britfone", "kind": "deps-lock", "lock": "britfone" },
    { "name": "CMUdict", "kind": "deps-lock", "lock": "cmudict" }
  ]
}
```

核对规则（architecture-release 第 4 节）：`nuget` 项的模式（`*` 为通配）至少匹配一个 `CineGloss.deps.json` 的 `package`，且每个 `package` 都被某个模式匹配；每项 `name` 出现在 `THIRD-PARTY-NOTICES.md` 全文；第 3 节表格每行第一格是某项的 `name`；`deps-lock` 项对应 `deps.lock.json` 条目的 `version`（取 `@` 之前）出现在 `THIRD-PARTY-NOTICES.md`；`licenses` 列出的文件在发布目录存在。核对出现计划外的包（如 `System.Numerics.Tensors`）时：先查它被谁带进来，属于 Windows App SDK 组件的依赖就加一项并在 `THIRD-PARTY-NOTICES.md` 写明许可证；不在本计划核实范围内的新许可证类型按“必须停下”第 1 类处理。

**失败与回滚：**

- 组件包：换成 `WinUI` + `Runtime` 后 Release 构建失败、启动检查失败或播放样片失败时，恢复元包引用（`git checkout main -- source/Directory.Packages.props source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`），清单加 ML / AI / Widgets 的许可文件项（从各自 NuGet 包复制 `license.txt` 为 `<包 ID>-LICENSE.txt`），`THIRD-PARTY-NOTICES.md` 第 1 节写明这些组件，architecture-release 第 4 节第一条改写为“暂用元包”，`record.md` 写原因；继续本任务。
- 许可证全文下载失败：GPL-3.0 用“规划时核实的事实”第 2 条的本地副本；LGPL-3.0、Apache-2.0 改用 `https://raw.githubusercontent.com/spdx/license-list-data/main/text/LGPL-3.0-only.txt`、`…/Apache-2.0.txt`；仍失败则按“必须停下”第 3 类停下。
- 测试 tag：工作流失败时 `gh release delete v0.7.0-test.<n> --cleanup-tag --yes`（release 不存在时只删 tag：`git push origin :refs/tags/v0.7.0-test.<n>`），在分支 `m7/release-fix` 上修复、走 PR 合并后用下一个编号重推；最多到 `-test.3`，仍失败则结束本任务并在结果行写明，T05 照常进行（它只依赖本机打包）。

**结果：** 完成（`01520ce`，PR #58）：Windows App SDK 换组件包、随包 `licenses/`、组件清单核对与反例、CI 安装检查与 `v0.7.0-test.1` 预发布流程全部通过并清理。

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m7/release-pipeline`**

- [x] **步骤 2：换 Windows App SDK 组件包**

`Directory.Packages.props`：删 `Microsoft.WindowsAppSDK`，加 `Microsoft.WindowsAppSDK.WinUI` 1.8.260803003、`Microsoft.WindowsAppSDK.Runtime` 1.8.260921001；csproj 的 `PackageReference` 同步替换。`dotnet build source/CineGloss.slnx -c Release` 通过（0 警告）。

- [x] **步骤 3：加入许可证全文**

下载三个地址（“执行授权”T04 一条）到 `licenses/`，统一 LF 换行、UTF-8 无 BOM。判据：`LGPL-3.0.txt` 第 1 行含 `GNU LESSER GENERAL PUBLIC LICENSE`、第 2 行含 `Version 3, 29 June 2007`；`GPL-3.0.txt` 第 1～2 行为 `GNU GENERAL PUBLIC LICENSE` / `Version 3, 29 June 2007`、共 674 行；`Apache-2.0.txt` 含 `Apache License` 和 `Version 2.0, January 2004`。

- [x] **步骤 4：写 `Copy-ReleaseLicenses.ps1`**

按 architecture-release 第 4 节“`licenses/` 的来源”：建 `<PublishDir>/licenses/`；复制仓库 `licenses/*.txt`；读 `<PublishDir>/CineGloss.deps.json`，NuGet 根目录取 `dotnet nuget locals global-packages --list` 输出里 `global-packages:` 之后的路径；`Microsoft.WindowsAppSDK.Runtime` 的 `license.txt` → `WindowsAppSDK-LICENSE.txt`，其他 `Microsoft.WindowsAppSDK.*` 包的 `license.txt` 内容（SHA-256）不同时另存 `<包 ID>-LICENSE.txt`；`Microsoft.Web.WebView2` 的 `LICENSE.txt` → `WebView2-LICENSE.txt`；`runtimepack.Microsoft.NETCore.App.Runtime.win-x64/<版本>` 对应 `microsoft.netcore.app.runtime.win-x64/<版本>/THIRD-PARTY-NOTICES.TXT` → `dotnet-THIRD-PARTY-NOTICES.txt`；`<DepsDir>/libmpv/extracted/LICENSE.LGPL` → `licenses/libmpv/LICENSE.LGPL`。任何源文件缺失都退出 1 并打印路径。

- [x] **步骤 5：写 `third-party-components.json` 和 `Test-ThirdPartyComponents.ps1`，改 `Build-Package.ps1`**

清单按 Interfaces 节。`Build-Package.ps1`：`dotnet publish` 加 `"-p:Version=$Version"`；检查 `CineGloss.exe`、`libmpv-2.dll`、`dict.db`、`LICENSE`、`THIRD-PARTY-NOTICES.md` 存在后，运行 `Copy-ReleaseLicenses.ps1 -PublishDir $publish -DepsDir $depsDir` 和 `Test-ThirdPartyComponents.ps1 -PublishDir $publish`，失败即退出 1；再检查发布目录里没有 `DirectML.dll`、`Microsoft.ML.OnnxRuntime.dll`、`Microsoft.Windows.AI.*.dll`（组件包预案触发时去掉这条检查）；然后 `vpk pack`（参数不变）。按核对结果改 `THIRD-PARTY-NOTICES.md`（见 Files 节）。

- [x] **步骤 6：本机打包并做反例检查**

```powershell
pwsh -NoProfile -File scripts/Build-Package.ps1 -Version 0.7.0-local.1 -OutDir tmp/package-m7-t04
pwsh -NoProfile -File scripts/Test-AppStarts.ps1 -Exe tmp/package-m7-t04/publish/CineGloss.exe
(Get-Item tmp/package-m7-t04/publish/CineGloss.exe).VersionInfo.ProductVersion
```

判据：打包退出 0；`releases/` 下有 `CineGloss.App-win-Setup.exe`、`CineGloss.App-win-Portable.zip`、`CineGloss.App-0.7.0-local.1-full.nupkg`、`releases.win.json`；`publish/licenses/` 有 Interfaces 清单列出的全部文件；启动检查输出 `running after 10 s`；`ProductVersion` 以 `0.7.0-local.1` 开头。反例：临时把清单里 `Velopack` 项删掉，单独运行 `Test-ThirdPartyComponents.ps1 -PublishDir tmp/package-m7-t04/publish`，期望退出 1 并打印 `Velopack`；临时在 `THIRD-PARTY-NOTICES.md` 第 3 节加一行 `| OpenAI .NET SDK | … |`，期望退出 1；两处都改回后再运行一次，退出 0。用 `scripts/Start-App.ps1 -Exe tmp/package-m7-t04/publish/CineGloss.exe -File tmp/samples/sample.mkv` 播放样片并截图，判据画面和字幕正常。登记 A10。

- [x] **步骤 7：写 `Test-Installer.ps1`**

行为：`Start-Process -Wait -PassThru <Setup> -ArgumentList '--silent','--installto',<InstallDir>`，退出码须为 0；`<InstallDir>/current/CineGloss.exe` 存在；`Test-AppStarts.ps1 -Exe <InstallDir>/current/CineGloss.exe`（运行时设 `CINEGLOSS_DATA_DIR` 为 `<InstallDir>` 同级的 `appdata-installer-test`，测完删除）须退出 0；运行 `<InstallDir>/Update.exe --silent uninstall`（M0 验证过的写法）并等它退出；最多等 30 秒确认 `<InstallDir>` 已不存在。任一步失败打印原因并退出 1。

- [x] **步骤 8：写 `New-ReleaseNotes.ps1`**

输出 UTF-8 文件，结构：

```markdown
<docs/releases/<tag>.md 的全文；不存在时为“测试版本，仅用于验证发布流程。”>

## 下载

- `CineGloss.App-win-Setup.exe`：安装版，装到当前用户目录，能自动更新。
- `CineGloss.App-win-Portable.zip`：便携版，解压即用，不自动更新。
- 其他文件（`.nupkg`、`releases.win.json` 等）供自动更新使用，不需要手动下载。

安装包没有数字签名，Windows SmartScreen 可能提示“已保护你的电脑”，点“更多信息 → 仍要运行”。

## SHA-256

| 文件 | SHA-256 |
| --- | --- |
| <ReleasesDir 下每个文件，按文件名排序> | <小写十六进制> |

## 第三方组件与源码

CineGloss 按 MIT 许可证开源。随包的 `libmpv-2.dll`（mpv v0.42.0 官方 Windows x64 LGPL 构建）按 LGPLv3 分发，可替换为兼容的自建版本；对应源码见 [libmpv-v0.42.0-source](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/libmpv-v0.42.0-source)。全部第三方组件的许可见安装目录里的 `THIRD-PARTY-NOTICES.md` 和 `licenses/`。
```

同时写 `<ReleasesDir>/../SHA256SUMS.txt`（每行 `<sha256>  <文件名>`，两个空格，按文件名排序）。运行 `pwsh -NoProfile -File scripts/New-ReleaseNotes.ps1 -Tag v0.7.0-local.1 -ReleasesDir tmp/package-m7-t04/releases -OutFile tmp/package-m7-t04/notes.md`，读文件确认结构与表格正确。

- [x] **步骤 9：写 `release.yml`，改 `package-smoke.yml`**

`release.yml`：

```yaml
name: release
on:
  push:
    tags: ['v*']
concurrency:
  group: release-${{ github.ref }}
  cancel-in-progress: false
permissions:
  contents: write
jobs:
  release:
    runs-on: windows-latest
    timeout-minutes: 60
    env:
      DOTNET_NOLOGO: 'true'
      DOTNET_CLI_TELEMETRY_OPTOUT: 'true'
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - uses: actions/cache@v6
        with:
          path: tmp/deps/libmpv
          key: deps-runtime-${{ hashFiles('scripts/deps.lock.json') }}
      - name: Read version
        id: version
        shell: pwsh
        run: |
          $tag = '${{ github.ref_name }}'
          if ($tag -notmatch '^v(\d+)\.(\d+)\.(\d+)(-[0-9A-Za-z.]+)?$') { throw "Invalid tag: $tag" }
          "version=$($tag.Substring(1))" >> $env:GITHUB_OUTPUT
          "prerelease=$($tag.Contains('-').ToString().ToLowerInvariant())" >> $env:GITHUB_OUTPUT
      - name: Build package
        shell: pwsh
        run: ./scripts/Build-Package.ps1 -Version ${{ steps.version.outputs.version }}
      - name: Install check
        shell: pwsh
        run: ./scripts/Test-Installer.ps1 -Setup tmp/package/releases/CineGloss.App-win-Setup.exe -InstallDir "$env:RUNNER_TEMP\cinegloss-install"
      - name: Release notes
        shell: pwsh
        run: ./scripts/New-ReleaseNotes.ps1 -Tag ${{ github.ref_name }} -ReleasesDir tmp/package/releases -OutFile tmp/package/notes.md
      - name: Publish release
        shell: pwsh
        env:
          GH_TOKEN: ${{ github.token }}
        run: |
          $files = @(Get-ChildItem tmp/package/releases -File | ForEach-Object FullName) + (Resolve-Path tmp/package/SHA256SUMS.txt).Path
          $ghArgs = @('release', 'create', '${{ github.ref_name }}') + $files + @('--verify-tag', '--title', 'CineGloss ${{ steps.version.outputs.version }}', '--notes-file', 'tmp/package/notes.md')
          if ('${{ steps.version.outputs.prerelease }}' -eq 'true') { $ghArgs += '--prerelease' }
          gh @ghArgs
          if ($LASTEXITCODE -ne 0) { throw "gh release create failed: $LASTEXITCODE" }
```

`package-smoke.yml`：`paths` 加 `scripts/Copy-ReleaseLicenses.ps1`、`scripts/Test-ThirdPartyComponents.ps1`、`scripts/third-party-components.json`、`scripts/Test-Installer.ps1`、`licenses/**`、`THIRD-PARTY-NOTICES.md`、`source/Directory.Packages.props`；在 “Start check” 之后加 “Install check” 步骤（同 `release.yml` 的命令）。

- [x] **步骤 10：改 architecture-release，自审、提交、开 PR、等 CI 与 package-smoke、合并**

第 1 节 `release.yml` 一句、第 3、4 节删去“目标规则，尚未实现”（预案触发时按实际改写）。提交 `ci: add tag release workflow with licenses and component check (T04)`。PR 会触发 `ci` 和 `package-smoke`，两者都 `pass` 才合并；`package-smoke` 的 Install check 通过即登记 A12。

- [x] **步骤 11：推测试 tag，核对预发布，然后删除**

```bash
git switch main && git pull --ff-only
git tag v0.7.0-test.1 && git push origin v0.7.0-test.1
gh run list --workflow release.yml --limit 1 --json databaseId,headBranch,status
gh run watch <databaseId> --exit-status
gh release view v0.7.0-test.1 --json isPrerelease,assets --jq '{pre: .isPrerelease, assets: [.assets[].name]}'
mkdir -p tmp/m7-release-check && gh release download v0.7.0-test.1 -p SHA256SUMS.txt -p releases.win.json -D tmp/m7-release-check --clobber
```

判据：运行成功；`pre` 为 `true`；资产含 Setup、Portable、`CineGloss.App-0.7.0-test.1-full.nupkg`、`releases.win.json`、`SHA256SUMS.txt`；`sha256sum tmp/m7-release-check/releases.win.json` 与 `SHA256SUMS.txt` 中该行一致；`gh release view v0.7.0-test.1 --json body --jq .body` 含“## SHA-256”和源码链接。登记 A11，然后：

```bash
gh release delete v0.7.0-test.1 --cleanup-tag --yes
git tag -d v0.7.0-test.1
```

## T05：自动更新

**目标与验收：** 安装版启动 10 秒后检查更新，有新版时浏览页顶部显示提示条（UX-SET-07），可下载、立即重启安装或下次启动安装；“关于”页有检查更新和全部状态文案（UX-SET-06）；便携版和开发构建不检查并说明原因。验收：A13（本机 `0.8.0-local.1` → `.2`，立即重启）、A14（`.2` → `.3`，下次启动安装）、A15（便携版不检查）。

**依赖与已知事实：** 见“规划时核实的事实”第 5、6 条和“规划时定下的实现决定”的更新源、启动检查、立即重启三行。T03 的 `AboutViewModel(string)`、`AboutSettingsPanel` 已有；T04 的 `Build-Package.ps1` 可打指定版本。

**阅读入口：** architecture-release 第 6 节；product-design UX-SET-06、UX-SET-07；`source/CineGloss.App.Windows/Program.cs`、`App.xaml.cs`（`OnLaunched`）；`Pages/ShellPage.xaml(.cs)`（内容区 `Border`）；`source/tests/Shared/TranslationFakes.cs` 的 `ManualDelay`、`MemoryLog`；`source/tests/CineGloss.Presentation.Tests/Fakes/ImmediateDispatcher.cs`。

**Files：**

- Create：`source/CineGloss.Core/Abstractions/IAppUpdater.cs`；`source/CineGloss.Presentation/Settings/UpdateViewModel.cs`；`source/CineGloss.App.Windows/Updates/VelopackAppUpdater.cs`；`source/tests/CineGloss.Presentation.Tests/Settings/UpdateViewModelTests.cs`
- Modify：`source/CineGloss.Presentation/Settings/AboutViewModel.cs`；`source/tests/CineGloss.Presentation.Tests/Settings/AboutViewModelTests.cs`；`AppServices.cs`；`App.xaml.cs`；`Pages/ShellPage.xaml(.cs)`（提示条）；`Controls/AboutSettingsPanel.xaml(.cs)`（更新行）；`scripts/Start-App.ps1`（`-UpdateSource`）；`docs/architecture/architecture-release.md` 第 6 节（删去标注）
- Test：`UpdateViewModelTests`、`AboutViewModelTests`
- 允许写入：上述文件；`E:\watch\tmp\installed\`、`tmp/package-m7-*`、`tmp/portable-m7`、`tmp/appdata-m7-update`
- 禁止写入：`Program.cs`（`VelopackApp.Build().Run()` 保持默认的启动时自动安装）

**Interfaces：**

- Consumes：`IUiDispatcher`、`IDelay`、`IAppLog`；`TranslationQueue.ActiveJobs`（计数）。
- Produces：

```csharp
// Core/Abstractions/IAppUpdater.cs
public enum UpdateSupport { Installed, Portable, NotInstalled }
public sealed record AvailableUpdate(string Version);
public interface IAppUpdater
{
    UpdateSupport Support { get; }
    string? CurrentVersion { get; }                    // Velopack 的当前版本；未安装为 null
    AvailableUpdate? PendingRestart { get; }           // 已下载、等待安装
    Task<AvailableUpdate?> CheckAsync(CancellationToken ct);
    Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken ct);
    void ApplyOnExitAndRestart();                      // WaitExitThenApplyUpdates(null, true, true)
}

// Presentation/Settings/UpdateViewModel.cs（单例）
public enum UpdateStage { Unsupported, Idle, Checking, UpToDate, Available, Downloading, Downloaded, CheckFailed, DownloadFailed }
public sealed class UpdateViewModel(IAppUpdater updater, IUiDispatcher dispatcher, IDelay delay, IAppLog log, Func<int> activeTranslations)
    : ObservableObject
{
    public UpdateStage Stage { get; }
    public string StatusText { get; }          // UX-SET-06 的状态文字；Idle 为空串
    public bool CanCheck { get; }              // Installed 且不在 Checking/Downloading
    public bool CanDownload { get; }           // Available 或 DownloadFailed
    public bool CanRestart { get; }            // Downloaded
    public bool IsBannerVisible { get; }       // Available/Downloading/Downloaded/DownloadFailed 且未关闭
    public string BannerText { get; }          // UX-SET-07
    public string? BannerActionText { get; }   // "下载更新" | "立即重启" | "重试" | null
    public Task CheckOnStartupAsync(CancellationToken ct);   // 等 10 秒；只在 Installed；失败回到 Idle 不出提示条
    public Task CheckAsync(CancellationToken ct);
    public Task DownloadAsync(CancellationToken ct);
    public void DismissBanner();
    public string? RestartConfirmation { get; }  // 有活动翻译时 UX-SET-07 的确认正文，否则 null
    public void Restart();                       // ApplyOnExitAndRestart 后触发 RestartRequested
    public event EventHandler? RestartRequested;
}

// Presentation/Settings/AboutViewModel.cs（改为）
public sealed class AboutViewModel(string informationalVersion, IAppUpdater updater)
// VersionText：Installed →“CineGloss <CurrentVersion>”；Portable →“CineGloss <CurrentVersion ?? informational>（便携版）”；
//              NotInstalled → informational 以 0.0.0-dev 开头时“CineGloss 开发版”，否则“CineGloss <informational>”
// UpdateRowText：Portable →“便携版不自动更新，请到 GitHub 发布页下载新版本”；NotInstalled →“开发版不检查更新”；Installed → 空串（显示 UpdateViewModel）
```

构造时 `updater.PendingRestart` 非空则直接进入 `Downloaded`；`Support != Installed` 时 `Stage = Unsupported`，任何检查方法直接返回。

**失败与回滚：**

- 现有 M0 安装卸载失败：按 M0 的写法，在 `HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\` 下找 `DisplayName` 为 `CineGloss` 的项，运行其 `UninstallString` 加 ` --silent`；仍残留时删除 `E:\watch\tmp\installed\CineGloss.App` 目录和该注册表项、开始菜单 `CineGloss.lnk`，在结果行写明。
- 某一轮升级没有发生（版本没变）：读 `E:\watch\tmp\installed\CineGloss.App\` 下的 Velopack 日志（`Velopack.log` 或安装目录里的 `*.log`）和 `tmp/appdata-m7-update/Logs/`，修代码后重新打包被测的两个版本，重跑这一轮；修不好则该项记“失败”并在结果行写原因，继续后续检查。
- 结束时一律卸载测试安装（同上写法），删除 `tmp/portable-m7`。

**结果：** 完成（`52f31e1`，PR #59）：自动更新接口、状态机、Velopack 实现、提示条与关于页更新行均已完成，25 项定向测试与 A15 便携版通过，安装版 10s 后台检查命中新版；锁屏下点击升级留 T06 验证。

### 实施步骤

- [x] **步骤 1：从 `main` 拉分支 `m7/auto-update`**

- [x] **步骤 2：写 `UpdateViewModelTests` 和 `AboutViewModelTests` 的失败测试**

假 `IAppUpdater` 写在测试文件里（可设定 `Support`、`CurrentVersion`、`PendingRestart`、`CheckAsync` 的结果或异常、`DownloadAsync` 的进度序列或异常，记录 `ApplyOnExitAndRestart` 调用次数）；`IDelay` 用 `ManualDelay`，调度器用 `ImmediateDispatcher`，日志用 `MemoryLog`。

```csharp
[Fact] public async Task Startup_check_waits_ten_seconds_and_shows_banner()
// ManualDelay.HoldNext()；启动 CheckOnStartupAsync；断言 Waits[0] == TimeSpan.FromSeconds(10)、此时未调用 CheckAsync
// Release 后：Stage == Available，BannerText == "发现新版本 0.8.0-local.2"，BannerActionText == "下载更新"，IsBannerVisible

[Fact] public async Task Startup_check_failure_is_silent()
// CheckAsync 抛 HttpRequestException → Stage == Idle、IsBannerVisible == false、StatusText == ""；日志含 "update check failed"

[Fact] public async Task Manual_check_texts()
// 无更新 → "已是最新版本"；抛异常 → "检查更新失败，请检查网络后重试"；检查中 → "正在检查更新…"

[Fact] public async Task Download_reports_progress_then_downloaded()
// 进度 45 时 StatusText == "正在下载更新… 45%"、BannerText 同；完成后 "新版本 0.8.0-local.2 已下载，下次启动时安装"，BannerActionText == "立即重启"

[Fact] public async Task Download_failure_offers_retry()
// StatusText == "下载更新失败，请重试"；BannerText == "下载更新失败"；BannerActionText == "重试"；CanDownload

[Fact] public async Task Portable_and_dev_never_check()
// Support 为 Portable / NotInstalled：Stage == Unsupported；CheckOnStartupAsync、CheckAsync 都不调用 updater.CheckAsync；ManualDelay.Waits 为空

[Fact] public async Task Dismissed_banner_stays_hidden_but_status_remains()
// Available 后 DismissBanner → IsBannerVisible == false；再下载完成仍为 false；StatusText 为已下载文案

[Fact] public void Restart_confirmation_when_translations_active()
// activeTranslations 返回 2 → RestartConfirmation == "有 2 个视频正在翻译。重启会停止翻译，已完成的批次已保存。"；返回 0 → null
// Restart() 调用 ApplyOnExitAndRestart 一次并触发 RestartRequested

[Fact] public void Pending_restart_on_launch_shows_downloaded()
// PendingRestart = new("0.8.0-local.2") → 构造后 Stage == Downloaded、CanRestart
```

`AboutViewModelTests.Version_text_for_installed_portable_and_dev`：Installed + `"0.8.0-local.1"` → `"CineGloss 0.8.0-local.1"`、`UpdateRowText == ""`；Portable → `"CineGloss 0.8.0-local.1（便携版）"`、`"便携版不自动更新，请到 GitHub 发布页下载新版本"`；NotInstalled + `"0.0.0-dev"` → `"CineGloss 开发版"`、`"开发版不检查更新"`。T03 的 `Version_text_for_release_and_dev` 按新构造函数改为传 NotInstalled 的假更新器，断言不变。

- [x] **步骤 3：运行测试，确认失败**

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~UpdateViewModelTests|FullyQualifiedName~AboutViewModelTests"
```

预期：因缺少 `IAppUpdater`、`UpdateViewModel` 编译失败。

- [x] **步骤 4：实现 `IAppUpdater`、`UpdateViewModel`、新 `AboutViewModel`**

状态与文案按 Interfaces 节和 UX-SET-06、UX-SET-07 原文；后台结果经 `dispatcher` 切回再改属性；`DownloadAsync` 的进度回调同样经 `dispatcher`；日志 `update check <ok|none|failed> <毫秒>`、`update download <ok|failed> <毫秒>`。重跑步骤 3，预期全部通过。

- [x] **步骤 5：实现 `VelopackAppUpdater`**

构造：读 `CINEGLOSS_UPDATE_SOURCE`，`Path.IsPathFullyQualified` 且 `Directory.Exists` 时 `new SimpleFileSource(new DirectoryInfo(值))`，否则 `new GithubSource("https://github.com/junhao68777-glitch/cine-gloss", null, false)`；`new UpdateManager(source)`。`Support`：`IsPortable` → Portable；`IsInstalled` → Installed；否则 NotInstalled。`CurrentVersion` → `manager.CurrentVersion?.ToString()`。`CheckAsync` 保存返回的 `UpdateInfo`，返回 `new AvailableUpdate(info.TargetFullRelease.Version.ToString())`；`DownloadAsync` 用保存的 `UpdateInfo`；`PendingRestart` 取 `UpdatePendingRestart?.Version`；`ApplyOnExitAndRestart` → `manager.WaitExitThenApplyUpdates(null, silent: true, restart: true)`。

- [x] **步骤 6：接入应用**

- `AppServices`：注册 `IAppUpdater`（单例 `VelopackAppUpdater`）、`UpdateViewModel`（单例，`activeTranslations` 取 `queue.ActiveJobs.Count`）、`AboutViewModel`（瞬态，新构造函数）。
- `App.OnLaunched`：`MainWindow.Activate()` 之后 `_ = updates.CheckOnStartupAsync(lifetimeCts.Token)`（`lifetimeCts` 在主窗口 `Closed` 时取消）；订阅 `RestartRequested` → `MainWindow.Close()`。
- `ShellPage`：内容区 `Border` 里改为两行 `Grid`，第一行 `InfoBar`（`IsClosable = true`，`Severity = Informational`，下载失败时 `Warning`），绑定 `IsBannerVisible`、`BannerText`、`BannerActionText`（`ActionButton` 为 `Button`，文字为空时不显示）；动作：“下载更新”/“重试”→ `DownloadAsync`，“立即重启”→ 有 `RestartConfirmation` 时先弹 `ContentDialog`（标题“立即重启？”，按钮“立即重启”“取消”，默认取消，`RequestedTheme` 同 Shell 的 `ActualTheme`）再 `Restart()`；关闭 → `DismissBanner()`。颜色用主题画刷。
- `AboutSettingsPanel`：更新行：`UpdateRowText` 非空时显示它（便携版另加 `HyperlinkButton`“打开发布页”指向 `AboutViewModel.ReleasesUrl`）；为空时显示 `UpdateViewModel.StatusText` 和按钮（“检查更新”`CanCheck`、“下载更新”`CanDownload`、“立即重启”`CanRestart`，只显示可用的一个）。
- `Start-App.ps1`：加 `[string] $UpdateSource`，非空时 `$start.Environment['CINEGLOSS_UPDATE_SOURCE'] = (Resolve-Path -LiteralPath $UpdateSource).ProviderPath`。

`dotnet build source/CineGloss.slnx -c Debug` 0 警告；`dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~BrowseColorTests|FullyQualifiedName~ProjectDependencyTests"` 通过。

- [x] **步骤 7：打三个测试版本**

```powershell
foreach ($n in 1..3) { pwsh -NoProfile -File scripts/Build-Package.ps1 -Version "0.8.0-local.$n" -OutDir "tmp/package-m7-v$n" }
```

每次单独放后台运行（单次超时 30 分钟）。判据：三个 `releases/` 都有 Setup 和 `CineGloss.App-0.8.0-local.<n>-full.nupkg`。

- [x] **步骤 8：卸载 M0 安装，安装 `.1`**

```powershell
$dir = 'E:\watch\tmp\installed\CineGloss.App'
if (Test-Path "$dir\Update.exe") { Start-Process -Wait "$dir\Update.exe" -ArgumentList '--silent','uninstall' }
Start-Sleep -Seconds 5; Test-Path $dir   # 期望 False；否则按“失败与回滚”清理
$p = Start-Process -Wait -PassThru tmp/package-m7-v1/releases/CineGloss.App-win-Setup.exe -ArgumentList '--silent','--installto',$dir; $p.ExitCode   # 期望 0
(Get-Item "$dir\current\CineGloss.exe").VersionInfo.ProductVersion   # 以 0.8.0-local.1 开头
```

- [x] **步骤 9：升级一：立即重启（`.1` → `.2`）**

```powershell
$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-m7-update'
pwsh -NoProfile -File scripts/Start-App.ps1 -Exe E:\watch\tmp\installed\CineGloss.App\current\CineGloss.exe -UpdateSource tmp/package-m7-v2/releases
```

等 15 秒截图，判据：首页顶部提示条“发现新版本 0.8.0-local.2”。点“下载更新”，截到“新版本 0.8.0-local.2 已下载，下次启动时安装”，点“立即重启”。等应用重新出现（最多 90 秒），进设置“关于”截图，判据“CineGloss 0.8.0-local.2”；`ProductVersion` 以 `0.8.0-local.2` 开头。登记 A13。按进程 ID 结束应用。

重启后的进程由 Velopack 启动，可能不带 `CINEGLOSS_UPDATE_SOURCE`；“关于”页显示“已是最新版本”或检查失败都不影响 A13 判据。

- [x] **步骤 10：升级二：下次启动安装（`.2` → `.3`）**

用 `-UpdateSource tmp/package-m7-v3/releases` 启动，等提示条，点“下载更新”，看到“已下载”后不点重启，按进程 ID 结束应用；再不带 `-UpdateSource` 启动一次（Velopack 启动时自动安装后再运行应用），等 30 秒，截“关于”页，判据“CineGloss 0.8.0-local.3”。登记 A14。

- [x] **步骤 11：便携版**

`Expand-Archive tmp/package-m7-v1/releases/CineGloss.App-win-Portable.zip tmp/portable-m7 -Force`，用 `-Exe` 启动其中的 `CineGloss.exe`（同样带 `-UpdateSource tmp/package-m7-v3/releases`），等 20 秒截首页（判据：没有提示条）和“关于”页（判据：“CineGloss 0.8.0-local.1（便携版）”、“便携版不自动更新，请到 GitHub 发布页下载新版本”和“打开发布页”）。登记 A15。

- [x] **步骤 12：清理**

按进程 ID 结束本任务启动的 CineGloss；卸载测试安装（步骤 8 的卸载命令），确认目录已删；删除 `tmp/portable-m7`。

- [x] **步骤 13：改 architecture-release 第 6 节，自审、提交、开 PR、等 CI、合并**

提交 `feat: add update check, banner, and restart install (T05)`。PR 写明三项本机检查结果和“真实 GitHub 更新源在 T06 验证”。

## T06：v1 验收与发布

**目标与验收：** 完成发布前核查（Windows App SDK 条款、商标与商店检索、仓库扫描）；按 requirements 逐条登记结果；用户在本机安装的 `1.0.0-rc.1` 上完成 U01～U04；然后上传 libmpv 源码、公开仓库、用 `v0.9.0` → `v0.9.1` 验证真实 GitHub 升级并删除这两个版本、发布 v1.0.0；收尾 M7。验收：A16、A17、A18、U01～U04，“需求逐条结果”中每个“必须”项都有结果。只改文档，直接提交到 `main`；修复走 `m7/<简短英文名>` 分支和 PR。

**依赖与已知事实：** T01～T05 已合并；源码包在 `E:\watch\tmp\m7-libmpv\sources\`（缺失时重跑 `Get-LibmpvSource.ps1`）。各里程碑验收文件在 `docs/tasks/2026-11-2*-m*/acceptance.md`。

**阅读入口：** `docs/requirements.md` 全文的需求表；M0～M6 的 `acceptance.md`；本计划集的 `acceptance.md`、`record.md`；`docs/status.md`；roadmap 2.5、2.6。

**Files：**

- Create：`docs/releases/v1.0.0.md`
- Modify：`docs/tasks/2026-11-29-m7-release/acceptance.md`、`record.md`、`plan/plan.md`（结果行、计划状态）；`docs/status.md`；`docs/architecture/architecture-release.md` 第 5 节（上传后删去标注）；`docs/architecture/architecture.md`、`architecture-translation.md`（只删已实现小节的“目标规则，尚未实现”）
- Interfaces：不适用。

**失败与回滚：**

- 核查发现商标或商店同名冲突、Windows App SDK 条款不允许、仓库里有密钥 / 个人数据 / 字幕原文：按“必须停下”第 3 类停下，报告证据，不公开仓库。
- 用户检查有不通过项：照实记“失败”，在 `status.md`“未完成”写一条并提出修复任务（分支 `m7/<名称>`），修复合并后重新打 `1.0.0-rc.<n+1>` 复测；全部通过后才进入步骤 6。
- 仓库公开后发现问题：改回私有 `gh repo edit junhao68777-glitch/cine-gloss --visibility private --accept-visibility-change-consequences`，停下报告。
- `v0.9.x` 工作流失败：删掉该 release 和 tag（同 T04），修复后重推同名 tag。GitHub 升级没有发生：读 Velopack 日志；若原因是源码预发布干扰了更新源，按“必须停下”第 3 类停下，由用户决定源码换个存放方式；其他原因修复后重测。无论结果，`v0.9.0`、`v0.9.1` 测完都删除。
- `v1.0.0` 工作流失败：删除 release（如已创建）和 tag，修复后重推 `v1.0.0`。

**结果：** 完成（2026-11-29，标题栏修复 PR #60 `94f1d1c`）：发布前核查与仓库扫描 A18 通过；用户检查 U01～U04 通过（PLY-03 缺功放未验证）；已上传 `libmpv-v0.42.0-source`（99 文件）、公开仓库、完成 `v0.9.0` → `v0.9.1` 真实 GitHub 更新源验证（A16 后台检查通过，锁屏未测点击重启）并清理；已发布正式版 `v1.0.0`（A17 通过）并完成 M7 收尾。

### 实施步骤

- [x] **步骤 1：发布前核查**

- Windows App SDK：读 `licenses/WindowsAppSDK-LICENSE.txt`（打包产物里的那份）中关于“Distributable Code”的条款，逐条对照本项目做法（非打包自包含、随安装包和便携 ZIP 分发、不修改、附条款），结论和条款原文的节号写进 `record.md`；
- 商标与商店：网页检索 “CineGloss” 的商标（USPTO、WIPO 品牌数据库、中国商标网的公开检索结果）、Microsoft Store、Apple App Store、Google Play 同名应用，结论和检索日期写进 `record.md`；
- 仓库扫描（C-02）：

```bash
git log --all --name-only --format= | grep -iE '\.(srt|ass|ssa|vtt|sup|env|pfx|pem|key)$' | sort -u
git grep -nIE 'sk-[A-Za-z0-9]{20,}|api_key=[A-Za-z0-9]{16,}|Bearer [A-Za-z0-9._-]{20,}' $(git rev-list --all) -- ':!docs/tasks/*/plan/*' | head
git grep -nI -e '迅雷云盘' -e 'C:\\Users\\' $(git rev-list --all) | head
git log --format='%an <%ae>' | sort -u
```

判据：前三条无输出（命中时逐条判断是否为测试夹具或文档示例，真实密钥、个人路径、字幕原文按“失败与回滚”停下）；第四条的作者邮箱在步骤 5 的检查单里告知用户。登记 A18。

- [x] **步骤 2：删除过期的“目标规则，尚未实现”标注**

`grep -rn "尚未实现" docs/architecture`，逐个对照代码：已实现的删掉标注（内容与代码不符的按代码改写）；仍未实现的保留并在 `status.md`“未完成”写一条。只改文档，提交 `docs: drop implemented target-rule labels (T06)` 并推送。

- [x] **步骤 3：需求逐条结果**

在 `acceptance.md`“需求逐条结果”节列 `requirements.md` 里每条“必须”“应当”需求（不含“不做”节）：`ID | 优先级 | 结果 | 依据`。依据写里程碑验收编号（如“M4 A05、U02”）或本里程碑的 A / U 编号；没有证据的写“未验证”和原因。M7 新增的 TRN-15、NFR-05、C-01、C-02、C-04、C-06 指向本里程碑的编号。

- [x] **步骤 4：打并安装候选版**

```powershell
pwsh -NoProfile -File scripts/Build-Package.ps1 -Version 1.0.0-rc.1 -OutDir tmp/package-m7-rc1
$p = Start-Process -Wait -PassThru tmp/package-m7-rc1/releases/CineGloss.App-win-Setup.exe -ArgumentList '--silent','--installto','E:\watch\tmp\installed\CineGloss.App'; $p.ExitCode
```

判据：退出 0，`ProductVersion` 以 `1.0.0-rc.1` 开头。

- [x] **步骤 5：交给用户检查**

在回复里给出启动命令（PowerShell：`$env:CINEGLOSS_DATA_DIR='E:\watch\tmp\appdata'` 后运行 `scripts/Start-App.ps1 -Exe E:\watch\tmp\installed\CineGloss.App\current\CineGloss.exe`）、检查单和需要用户决定的事项，等用户给出结果：

- **U01 外观（UX-VIS-01、UX-VIS-11）**：设置“外观”切换浅色、深色、跟随系统（可在 Windows 设置里换一次系统主题看是否跟随）；打开“减少动画”后切页、播放页控制栏、字幕移动都没有过渡；焦点描边仍在；
- **U02 缓存管理（TRN-15）**：选一个不再需要译文的视频删除缓存（会丢失这一集的译文，重新翻译要付费），确认框内容正确，再打开该视频显示“未翻译”；也可只看列表和确认框后点“取消”；
- **U03 安装版主流程**：用真实片源走一遍：4K HDR 播放、字幕与逐句跳转、查词、已翻译那一集的双语显示（不重新翻译）、海报墙与详情页、只用手柄走遍；有功放时测直通（PLY-03），没有就跳过；
- **U04 关于与更新**：“关于”页版本“CineGloss 1.0.0-rc.1”，三个许可证按钮能打开，源代码链接正确；仓库还是私有，“检查更新”会显示失败，这是预期；
- **需要用户知道的事**：仓库公开后，所有提交的作者邮箱（步骤 1 第四条命令的结果）会公开可见；用户检查通过即按计划继续公开仓库并发布。

- [x] **步骤 6：按反馈修复并复测，登记 U01～U04**

- [x] **步骤 7：上传 libmpv 源码（预发布）**

```bash
git switch main && git pull --ff-only
gh release create libmpv-v0.42.0-source tmp/m7-libmpv/sources/* --target main --prerelease \
  --title "libmpv v0.42.0 对应源码" --notes "CineGloss 随包分发的 libmpv-2.dll（mpv v0.42.0 官方 Windows x64 LGPL 构建）的对应源码。清单与构建方法见 README.md 和仓库里的 scripts/libmpv-source.lock.json。"
gh release view libmpv-v0.42.0-source --json isPrerelease,assets --jq '{pre: .isPrerelease, n: (.assets|length)}'
```

判据：`pre` 为 `true`，资产数等于源码目录文件数。上传中断时用 `gh release upload libmpv-v0.42.0-source <缺的文件> --clobber` 补齐。architecture-release 第 5 节删去标注，随步骤 12 的文档提交。

- [x] **步骤 8：公开仓库**

```bash
gh repo edit junhao68777-glitch/cine-gloss --visibility public --accept-visibility-change-consequences
gh repo view junhao68777-glitch/cine-gloss --json visibility --jq .visibility   # 期望 PUBLIC
```

- [x] **步骤 9：真实 GitHub 升级（`v0.9.0` → `v0.9.1`）**

先卸载候选版（T05 步骤 8 的卸载命令）。两个 tag 打在同一提交上，依次推送，各自等工作流成功（命令同 T04 步骤 11 的 `gh run list` / `gh run watch`），并确认两者都不是预发布：

```bash
git switch main && git pull --ff-only
git tag v0.9.0 && git push origin v0.9.0     # 等 release 工作流成功
git tag v0.9.1 && git push origin v0.9.1     # 等 release 工作流成功
gh release list --limit 5
```

下载并安装 `v0.9.0`：

```powershell
gh release download v0.9.0 -p CineGloss.App-win-Setup.exe -D tmp/m7-gh-090 --clobber
$p = Start-Process -Wait -PassThru tmp/m7-gh-090/CineGloss.App-win-Setup.exe -ArgumentList '--silent','--installto','E:\watch\tmp\installed\CineGloss.App'; $p.ExitCode
$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\appdata-m7-update'
pwsh -NoProfile -File scripts/Start-App.ps1 -Exe E:\watch\tmp\installed\CineGloss.App\current\CineGloss.exe
```

（不带 `-UpdateSource`，走 GitHub。）判据：15 秒内出现“发现新版本 0.9.1”；下载、立即重启后“关于”为“CineGloss 0.9.1”。登记 A16。然后：

```bash
gh release delete v0.9.1 --cleanup-tag --yes
gh release delete v0.9.0 --cleanup-tag --yes
git fetch --prune --prune-tags
```

卸载测试安装。

- [x] **步骤 10：写 v1.0.0 发布说明并提交**

`docs/releases/v1.0.0.md` 开头两行写用途和更新日期，正文：“CineGloss 1.0.0”一句话介绍；主要功能（按 requirements 的功能组各一行）；已知限制与未验证项（来自 `acceptance.md` 和 `record.md`：功放直通、干净系统安装、未签名、隐藏指针结果、其他“未验证”项）；系统要求（Windows 10 1809 及以上 x64，与 `TargetPlatformMinVersion` 10.0.17763.0 一致）。提交 `docs: add v1.0.0 release notes (T06)` 并推送到 `main`。

- [x] **步骤 11：发布 v1.0.0**

```bash
git switch main && git pull --ff-only
git tag v1.0.0 && git push origin v1.0.0
gh run list --workflow release.yml --limit 1 --json databaseId
gh run watch <databaseId> --exit-status
gh release view v1.0.0 --json isPrerelease,isLatest,assets,body --jq '{pre: .isPrerelease, latest: .isLatest, assets: [.assets[].name]}'
gh release download v1.0.0 -p SHA256SUMS.txt -p releases.win.json -D tmp/m7-release-v1 --clobber
```

判据：`pre` 为 `false`、`latest` 为 `true`；资产齐全；`releases.win.json` 的 SHA-256 与 `SHA256SUMS.txt` 一致；正文以 `docs/releases/v1.0.0.md` 开头并含源码链接。登记 A17。

- [x] **步骤 12：登记验收、记录和状态，收尾**

`acceptance.md` 每项写结果和日期；`record.md` 开头写 3～5 行摘要；`status.md`：阶段表写 M7 完成及链接、“v1.0.0 已发布”及 Release 链接，“未完成”删去已完成的发布前事项、保留仍未验证的项（功放直通等），“进行中任务”改为“无”，“下一步”写“v1.0 发布后的维护；安卓（S3）立项前另行规划”；计划状态改为 `已完成（<日期>，最终 SHA <最后一个代码任务的 SHA>）`。自审后提交 `docs: close M7 release milestone (T06)` 并推送到 `main`。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T06 步骤 5，在步骤 5 等用户的检查结果；用户回复检查通过后从步骤 6 继续到最后。任务之间不询问是否继续，不在中途结束回复。
- 必须停下的情况：只限“执行授权”节列出的三类。停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；T05 的结果和 T06 的登记随 T06 的文档提交；
  - 不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场（`git log`、`gh pr list`、`gh release list`、`gh repo view --json visibility`、分支、`tmp/installed/`），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“已合并”“已发布”“已公开”必须有本轮实际工具结果；没有依据时写“未知”。
- 版本：每个代码任务一个分支和 PR；只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。未列入执行授权的 push、发布或部署不执行。
