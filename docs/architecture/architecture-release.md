# 架构：构建、发布与更新

用途：CI、锁定的外部输入、打包、`v*` tag 发布流程、随包许可文件与组件清单核对、libmpv 对应源码、自动更新、安装位置与便携版、第三方组件清单、软件图标、安装程序；总览见 [architecture.md](architecture.md)，安卓版的打包、发布和更新检查见 [architecture-android-release.md](architecture-android-release.md)。不写界面（见 [product-design-settings.md](../product-design/product-design-settings.md)）和进度（见 [status.md](../status.md)）。
更新：2026-12-25，v1.6（安卓版发布另见专题文档；v1.5 登记安卓 CI 与 FFmpeg 音频扩展构建）。

## 1. CI

已实现（M0）。

GitHub Actions 工作流：

- `ci.yml` 在推送到 `main` 或更新 PR 时触发。只改文档的提交跳过，同一分支的新提交取消旧运行。`build-test` 在 `windows-latest` 构建 Windows 解决方案并运行全部常规测试。`android` 在 `ubuntu-latest` 安装锁定的 Android 工作负载，使用 runner 的 Android SDK 和 JDK 21 构建 arm64 APK，上传 `cinegloss-android-debug` 工件。
- `android-ffmpeg.yml` 在音频扩展脚本或工作流变更时触发，也可手动触发。Ubuntu runner 上构建固定版本的 Media3 FFmpeg AAR，上传扩展、许可文本、源码提交号和校验值。
- `package-smoke.yml`：手动触发，或 PR 改到打包脚本时触发；打包并检查能启动。
- `release.yml`：推送 `v*` tag 时执行第 3 节的发布流程（NFR-05）。已实现（M7 T04）。

## 2. 固定的外部输入

已实现（M0）。

- 版本和 SHA-256 写在 `scripts/deps.lock.json` 里，由 `scripts/Get-Deps.ps1` 下载到 `tmp/deps/` 并校验，任何一项校验失败都中止构建。
- 下载目录可用环境变量 `CINEGLOSS_DEPS_DIR` 改到别处，例如让多个 git worktree 共用原目录的下载。`Get-Deps.ps1`、样片脚本和 MSBuild 属性 `DepsDir`（定义在 `source/Directory.Build.props`）都按“变量优先，未设置时用 `tmp/deps/`”找依赖。
- libmpv：官方 v0.42.0 `libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip`，只取 `libmpv-2.dll` 和压缩包内的许可文件 `LICENSE.LGPL`，不带 libbluray 的 JAR。
- 词典数据：ECDICT 提交 `39cfb9672c0906b63569e0453c2e6abfb9ab182a` 的 `ecdict.csv`、Britfone 3.0.1、CMUdict 固定提交；由 `scripts/Build-Dict.ps1` 调用 DictBuilder 生成，CI 按输入哈希缓存（见 [architecture-lexicon.md](architecture-lexicon.md) 7.5）。
- FFmpeg 和 MKVToolNix 的便携包只用于生成测试样片，本机和 CI 都按锁定文件下载，不随应用分发。
- 安卓的 Media3 FFmpeg 音频扩展由本仓库的单独预发布版本提供。本机和 CI 按 `scripts/deps.lock.json` 的地址和 SHA-256 下载并校验。

## 3. 发布流程

已实现（M7 T04）。

- **触发与版本**：tag 必须匹配 `^v(\d+)\.(\d+)\.(\d+)(-[0-9A-Za-z.]+)?$`，否则流程失败；版本号为去掉 `v` 的部分。带 `-` 后缀的（如 `v0.7.0-test.1`）发布为预发布，其余为正式版。
- **步骤**（`scripts/Build-Package.ps1 -Version <版本>`，本机和 CI 相同）：
  1. `dotnet publish` 自包含 win-x64，传 `-p:Version=<版本>`；
  2. 发布目录放入 `libmpv-2.dll`、`dict.db`、`LICENSE`、`THIRD-PARTY-NOTICES.md` 和第 4 节的 `licenses/`；
  3. 核对组件清单（第 4 节），不一致就中止；
  4. 发布安装程序 `source/CineGloss.Installer`（单文件、自包含、压缩，见第 10 节）；
  5. `vpk pack`（packId `CineGloss.App`，显示名 CineGloss，主程序 `CineGloss.exe`，安装包图标 `--icon` 用第 9 节的 `AppIcon.ico`）生成安装包 `CineGloss.App-win-Setup.exe`、便携包 `CineGloss.App-win-Portable.zip`、完整包 `CineGloss.App-<版本>-full.nupkg` 和更新清单 `releases.win.json` 等；V1 不生成增量包；
  6. 把 Velopack 生成的 `CineGloss.App-win-Setup.exe` 移出 `releases/`，与安装程序拼成最终的同名安装包（格式见第 10 节）。资产名不变，`assets.win.json` 不用改。
- **CI 额外步骤**：在 CI 机器上用安装程序静默安装、检查能启动且数据写在安装目录的 `data\` 下、静默卸载并确认目录和卸载登记都已删除（`scripts/Test-Installer.ps1`）；生成 `SHA256SUMS.txt`；用 `scripts/New-ReleaseNotes.ps1` 生成说明；`gh release create <tag> --verify-tag` 上传 `releases/` 下全部文件和 `SHA256SUMS.txt`。
- **发布说明**：有 `docs/releases/<tag>.md` 时用它作正文，否则正文为“测试版本，仅用于验证发布流程。”；之后固定附上：下载说明（安装包 / 便携版）、未签名提示（SmartScreen 可能提示“未知发布者”）、各资产的 SHA-256 表、libmpv 对应源码的获取位置（第 5 节）。

## 4. 随包许可文件与组件清单

已实现（M7 T04）。

- **Windows App SDK**：App 只引用实际使用的组件包 `Microsoft.WindowsAppSDK.WinUI` 和 `Microsoft.WindowsAppSDK.Runtime`（版本与原元包 1.8.260921001 解析出的一致），不再引用元包 `Microsoft.WindowsAppSDK`，避免把 ML、AI、Widgets 组件（`DirectML.dll`、ONNX Runtime 等）打进发布目录。
- **`licenses/` 的来源**：
  - `LGPL-3.0.txt`、`GPL-3.0.txt`、`Apache-2.0.txt`：许可证全文，入库在仓库根目录 `licenses/`；
  - `WindowsAppSDK-LICENSE.txt`：打包时从 NuGet 包 `microsoft.windowsappsdk.runtime/<版本>/license.txt` 复制；发布目录里其他 `Microsoft.WindowsAppSDK.*` 包的 `license.txt` 内容不同时，另存为 `<包 ID>-LICENSE.txt`；
  - `WebView2-LICENSE.txt`：`microsoft.web.webview2/<版本>/LICENSE.txt`；
  - `dotnet-THIRD-PARTY-NOTICES.txt`：`microsoft.netcore.app.runtime.win-x64/<版本>/THIRD-PARTY-NOTICES.TXT`；
  - `libmpv/LICENSE.LGPL`：libmpv 压缩包内的原始许可文件（mpv 自身代码为 LGPLv2.1 或更高版本；官方 LGPL 构建链接了按 `--enable-version3` 配置的 FFmpeg，整体按 LGPLv3 分发）。
  - 包版本一律从发布目录的 `CineGloss.deps.json` 读取，NuGet 根目录取 `dotnet nuget locals global-packages --list` 的结果。
- **组件清单核对**（`scripts/Test-ThirdPartyComponents.ps1`，清单 `scripts/third-party-components.json`）：
  - `CineGloss.deps.json` 里每个 `package` 都要被清单某一项的包名模式覆盖；
  - 清单里每个 NuGet 项至少匹配一个包，每一项的名称都出现在 `THIRD-PARTY-NOTICES.md` 里；`THIRD-PARTY-NOTICES.md` 第 3 节表格的每一行都要对应清单里的一项；
  - `deps.lock.json` 里 libmpv 的版本和 ECDICT 提交号出现在 `THIRD-PARTY-NOTICES.md` 里；
  - 清单每项列出的 `licenses/` 文件在发布目录里存在。

## 5. libmpv 的 LGPL 义务与对应源码

已实现（M7 T01、T06）。

- `libmpv-2.dll` 保持独立、可替换。
- 官方 LGPL 构建来自 mpv 的 CI（v0.42.0 的 `build` 工作流，作业 “mingw64-full (win64, lgpl)”）：在 BtbN FFmpeg-Builds 的 `win64-lgpl` 容器镜像里，用 `ci/build-mingw64-full.sh` 现场拉取 FFmpeg 和各依赖库的源码构建。上游不单独提供这次构建的对应源码，所以由本项目归档。
- `scripts/libmpv-source.lock.json` 记录每个编进 DLL 的组件：仓库、确切提交或版本、源码包地址、大小、SHA-256、许可证和判定依据（`log`：CI 日志或 DLL 内版本串给出；`ffmpeg-builds`：按拉取时刻前最新的 BtbN FFmpeg-Builds 提交 `c63bb308a1de656b425c132a8102f8fd5389afc5` 的 `scripts.d/` 固定提交；`clone-time`：克隆时刻默认分支的最新提交；`wrap`：meson wrapdb 固定版本）。`scripts/Get-LibmpvSource.ps1` 先核对 DLL 内嵌 FFmpeg 配置串的全部启用项均有覆盖，再逐个下载并校验。
- 源码包上传到本仓库的预发布 `libmpv-v0.42.0-source`（预发布不会被自动更新当作新版本）。每个版本的发布说明和 `THIRD-PARTY-NOTICES.md` 都指向它。换用新的 libmpv 时重新归档。

## 6. 自动更新

- 更新源：GitHub Release（`https://github.com/junhao68777-glitch/cine-gloss`，不带令牌，只看正式版）。环境变量 `CINEGLOSS_UPDATE_SOURCE` 为一个已存在的本地目录的绝对路径时，改用该目录（Velopack `SimpleFileSource`），用于本机测试。
- 只有安装版检查更新：便携版（`UpdateManager.IsPortable`）和开发构建（未安装）都不检查，“关于”页说明原因。
- 启动 10 秒后在后台检查一次；失败不提示。“关于”页可手动检查（D16）。
- 检查发现新版时按“自动下载更新”设置决定何时下载完整包。下载完成后，下次启动时由 `VelopackApp` 自动安装。点“立即重启”时调用 `WaitExitThenApplyUpdates(静默, 重启)`，再正常关闭窗口。
- 接口：`IAppUpdater`（Core）由 App.Windows 的 `VelopackAppUpdater` 实现；状态与文案在 Presentation 的 `UpdateViewModel`。
- 日志只写 `update check <ok|none|failed> <毫秒>`、`update download <ok|failed> <毫秒>`，不写 URL。

### 6.1 自动下载（NFR-09、UX-SET-07）

- 设置 `AppSettings.Update.AutoDownload`（`UpdateSettings` 记录，默认 `true`），“关于”页的“自动下载更新”开关只在安装版显示。
- 打开时：启动检查或手动检查发现新版本后，`UpdateViewModel` 直接开始下载，记为静默下载。静默下载进行中和失败时 `IsBannerVisible` 为假，“关于”页照常显示进度和“下载更新失败，请重试”；下载完成显示“已下载”提示条。关闭时先在浏览页显示“发现新版本”，用户点“下载更新”后再下载，下载失败时显示可重试的提示条。
- 下载好的包不用另外处理：`VelopackApp.Build().Run()` 默认在下次启动时自动安装（`SetAutoApplyOnStartup` 默认开），`Program.cs` 不改。
- 播放页时 `RootFrame` 换成 `PlayerPage`，外壳的提示条本来不在播放页出现；回到浏览页时按当前状态显示。

## 7. 安装位置与便携版

- 安装位置由用户在安装程序里选（NFR-08，第 10 节），只装给当前用户，不需要管理员权限。Velopack 卸载删除整个安装目录（含 `data\` 和指向安装目录的快捷方式），更新只替换其中的 `current\`。packId `CineGloss.App` 发布后固定（v1.0 的默认安装目录 `%LOCALAPPDATA%\CineGloss.App\` 由它而来，现在是只有 C 盘时的默认位置）。
- 数据在安装目录的 `data\`，规则和 v1.0 数据迁移见 [architecture.md](architecture.md) 第 4 节。
- 便携版：`vpk pack` 生成的 `CineGloss.App-win-Portable.zip`，不检查更新（第 6 节），数据在解压目录的 `data\`；不迁移 v1.0 的数据。
- V1 不签名。

## 8. 第三方组件

每一项都写进根目录的 [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)，附许可证全文或随包全文的位置（C-04）。新增依赖前先确认许可证允许随 MIT 项目分发，再补进本表、`THIRD-PARTY-NOTICES.md` 和 `scripts/third-party-components.json`。

| 组件 | 许可证 | 分发方式 |
| --- | --- | --- |
| .NET 运行时 | MIT | 随自包含发布 |
| Windows App SDK 运行时（WinUI、Foundation、InteractiveExperiences 等组件） | Microsoft 再分发条款 | 随包；发布前核准条款 |
| Microsoft.Web.WebView2（WinUI 的依赖） | BSD 式（包内 `LICENSE.txt`） | NuGet，随包 |
| libmpv v0.42.0 LGPL 版（含 FFmpeg、libass、libplacebo 等） | LGPLv3 | 独立 DLL，对应源码见第 5 节 |
| CommunityToolkit.Mvvm、Microsoft.Extensions.DependencyInjection | MIT | NuGet |
| Microsoft.Data.Sqlite / SQLitePCLRaw / SQLite | MIT / Apache-2.0 / 公有领域 | NuGet |
| Velopack | MIT | NuGet + 安装器 |
| WPF（.NET 桌面运行时） | MIT | 只打进安装程序（单文件），不装到安装目录 |
| ECDICT | MIT（数据来源按 T05 注明） | 合成进 `dict.db` |
| Britfone | MIT | 合成进 `dict.db` |
| CMUdict | BSD 式 | 合成进 `dict.db` |
| Inter v4.1、Noto Sans SC（可变字体） | SIL OFL 1.1 | 字体文件随包放在 `Assets/Fonts/`，许可全文在 `licenses/fonts/` |
| xUnit | Apache-2.0 | 只用于测试，不分发 |
| ffmpeg、mkvtoolnix | GPL / LGPL | 只作开发工具，在本机和 CI 生成测试样片，不分发 |

## 9. 软件图标

- 外观见 [product-design-visual.md](../product-design/product-design-visual.md) UX-VIS-12。`scripts/New-AppIcon.ps1` 用 System.Drawing 按 64×64 网格绘制，生成 `source/CineGloss.App.Windows/Assets/AppIcon.ico`（16、20、24、32、40、48、64、256 八个尺寸；256 存 PNG，其余存 32 位 DIB）和标题栏用的 48px `AppIcon.png`。两个文件入库；改图标时改脚本再重新生成，不手工编辑。
- 使用：csproj 的 `ApplicationIcon` 把图标写进 `CineGloss.exe`；两个文件作为 Content 复制到输出目录，`MainWindow` 用 `AppWindow.SetIcon` 设置窗口和任务栏图标，`ShellPage` 标题栏用 `ms-appx:///Assets/AppIcon.png`；`Build-Package.ps1` 把 `.ico` 传给 `vpk pack --icon`。

## 10. 安装程序

界面与文案见 [product-design-installer.md](../product-design/product-design-installer.md)。

- **为什么自己写**：Velopack 的 Setup.exe 不能选位置、没有步骤页。安装程序是独立的 WPF 项目 `source/CineGloss.Installer`，单文件自包含发布（约 65 MB，压缩），把 Velopack 的 Setup.exe 内嵌在自己末尾，由它静默调用。WinUI 3 不能单文件运行（启动时报并行配置错误）、裁剪会让 ILLink 崩溃，NativeAOT 需要本机 C++ 链接器，所以选 WPF。单文件运行时会把 WPF 的原生 DLL（约 8 MB）解到 `%TEMP%\.net\`。
- **内嵌格式**：`[安装程序 exe][Velopack Setup.exe][清单 JSON][24 字节尾部]`。尾部为 ASCII `CGSETUP1`、int64 小端 Setup 长度、int64 小端清单长度；清单为 `{"schemaVersion":1,"version":"<版本>","installedBytes":<发布目录总字节数>}`。读不到或格式不对时显示“安装包不完整”（`SetupPayload.Read`）。
- **安装步骤**（`InstallSession`）：
  1. 重新安装时先把 `<安装目录>\data` 改名暂存到同级 `<安装目录>.data-<8 位十六进制>`：Velopack 遇到非空目标会把整个目录换掉。
  2. 把内嵌的 Setup.exe 解到同级 `<安装目录>.setup-<8 位十六进制>\`（不用 `%TEMP%`，避免占 C 盘），运行 `Setup.exe --silent --installto <安装目录> --log <日志>`，结束后删掉解出的文件夹。退出码非 0 即失败，暂存的数据移回原处。
  3. 首次安装且选了“把已有数据移到这里”：`DataMover` 把旧数据移成 `data\`。同盘直接改名；跨盘先复制到 `data.partial\`（按字节报告进度），完成后改名为 `data\` 再删旧文件夹；复制失败删掉 `data.partial\`，旧数据不动，结果为“旧数据没移成”。首次安装但不移旧数据时建空的 `data\`，让 App 不再自动迁移。
  4. 重新安装时把暂存的数据移回 `data\`。
  5. 选了桌面快捷方式时用 `IShellLinkW` 写 `%Desktop%\CineGloss.lnk`，指向 `<安装目录>\current\CineGloss.exe`；失败只记日志。开始菜单快捷方式仍由 Velopack 建。
- **已安装检测**：读 `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\CineGloss.App` 的 `InstallLocation`、`DisplayVersion`，`Update.exe` 还在才算。检测正在运行：进程名 `CineGloss`。
- **默认位置与检查**：`InstallLocationRules`，规则和顺序见 product-design-installer.md 第 5 节；磁盘、文件夹、可写检查经 `IDiskProbe`，测试用假实现。
- **日志**：`%TEMP%\CineGloss-Setup-<yyyyMMdd-HHmmss>.log`，Velopack 自己的日志在同目录 `…-velopack.log`。
- **静默模式**（脚本和 CI 用）：`--silent [--installto <目录>] [--no-desktop-shortcut] [--keep-legacy-data] [--log <文件>] [--legacy-data-dir <目录>]`。不给 `--installto` 用默认位置；已安装时只能装回原位置。位置检查出错、CineGloss 正在运行都直接失败；静默模式不启动 App。退出码：0 成功，1 失败，2 参数错误，3 程序装好但旧数据没移成。`--legacy-data-dir` 替换旧数据位置，测试用它避免碰真实数据。窗口模式也认 `--installto`、`--log`、`--legacy-data-dir`；环境变量 `CINEGLOSS_INSTALLER_THEME=light|dark` 强制主题，供截图对比。
- **验证**：`CineGloss.Installer.Tests` 测位置规则、内嵌数据、安装步骤；`scripts/Test-Installer.ps1`（CI）测静默安装、启动、卸载；`scripts/Test-InstallerScenarios.ps1`（本机）再测非空文件夹自动加 `\CineGloss` 且卸载不删其他文件、移动旧数据、重新安装保留数据、已安装时换位置被拒、App 使用 `data\`、卸载删除程序和数据。
