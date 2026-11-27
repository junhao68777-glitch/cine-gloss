# T11 安装包、自动发布与名称冲突调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

推荐以 Velopack（MIT）生成带更新能力的 Windows 安装包，同时提供可手动解压的 ZIP。推荐用 GitHub Actions 在 `v*` tag 上自动发布，构建使用 `actions/checkout`、`actions/setup-dotnet`、`actions/upload-artifact` 和 `actions/download-artifact`（均为 MIT），发版使用 `vpk` 或 `gh`（MIT）。libmpv 与词典从固定来源获取，先核对 SHA-256，再纳入发布目录。GitHub 上存在同名或近似仓库，App Store 已有同名语言学习播放器，推荐更改产品与仓库名称。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
|---|---|---|---|
| Velopack | MIT，可将自包含桌面构建目录打包成安装器，支持以 GitHub Release 为更新源 | 应用需接入更新生命周期。非打包自包含 WinUI 3 的安装、启动和更新待实测。未签名安装器或可执行文件可能触发 SmartScreen | 推荐安装器，可支持 NFR-05 和“检查更新” |
| Inno Setup | Inno Setup License，可把自包含文件安装到目标位置，脚本配置灵活 | 自动检查和下载更新需要另外实现。官方请求商业用户购许可证，但称并非强制。未签名时可能触发 SmartScreen | 传统安装和卸载体验，适合作为安装器备选 |
| WiX Toolset | MS-RL，可将自包含目录打入 MSI，适合企业部署、修复和升级 | 更新发现和下载需自建。配置较多，工具版本适用的维护费需核对。未签名下载物有 Windows 信任和企业策略摩擦 | 若明确需要 MSI，再考虑其额外成本（推断） |
| MSIX + App Installer | Windows 包格式，可打包自包含 Windows App SDK，App Installer 可以配置检查更新 | 需要改动现有非打包部署模式。旁加载包要求签名且机器信任证书。自签证书增加导入步骤 | 当前方案要保留 `WindowsPackageType=None`，推荐延后评估 |
| ZIP | 保持非打包、自包含发布目录，无安装器 | 手动解压和更新。下载后的 EXE 仍可能触发 SmartScreen 或被企业策略拦截 | 建议作为补充下载，NFR-05 仍需安装包 |

Microsoft 文档说明，未签名文件的信誉按文件版本重新积累。新签名文件也可能有提示，企业策略和 Smart App Control 可以阻止执行。MSIX 的信任证书是部署要求，与普通 EXE 下载信誉分开核对。产品是否已有签名证书尚未核实。来源见 Microsoft 部署、签名与 SmartScreen 文档。

### 发布流程与固定输入

1. `push` `v*` tag 触发构建。`windows-latest` runner 上用 `actions/checkout` 检出 tag 对应提交，依 `global.json` 固定 .NET SDK 补丁版本，锁定 NuGet 依赖并以 locked mode 还原。把 action 引用固定为经过核实的完整 commit SHA。
2. `dotnet publish -c Release -r win-x64 --self-contained true --no-restore`。保留 `WindowsPackageType=None` 和 `WindowsAppSDKSelfContained=true`。.NET 和 Windows App SDK 各自需要自包含设置。
3. 下载固定的 mpv v0.42.0 x64 ZIP，核对仓库锁定的 SHA-256 后解压 `libmpv-2.dll` 与适用声明，失败即结束构建。推荐候选是 LGPL，最终按 T12 决定。官方 Release API 的 x64 [LGPL 资产](https://api.github.com/repos/mpv-player/mpv/releases/assets/711455242) 为 56,277,779 字节，SHA-256 为 `8e5f77430efc53ef175804ba6618527e3af0448a0dcabf04d3cc72659d1a6fce`。[GPL 资产](https://api.github.com/repos/mpv-player/mpv/releases/assets/711455244) 为 65,742,725 字节，SHA-256 为 `b99e0d183024ae479d1b36a93fa262c0297dfb025b99715b98da377ffb6c2913`。以上为上游元数据，本组未下载或独立散列两份资产。
4. 待 T05 核准数据的许可与版本后，锁定上游 commit 或 release asset、具体数据文件、预期 SHA-256、导入工具版本和 schema。先验证数据，再按稳定次序生成 SQLite，放入发布目录。若获批使用其现成 SQLite，固定原始 ZIP 和数据库文件校验值即可。构建按 hash 校验，禁止以 `latest` 或移动分支作为输入。未提供上游 digest 的资产由维护者审核后首次计算并登记，后续自动化仅对照登记值。
5. `vpk pack` 从完整发布目录生成安装包、更新包及更新索引，可先 `vpk download github` 取上次发布以生成增量。另生成手动解压 ZIP，附 `THIRD_PARTY_NOTICES`、配套源码或获取说明及最终资产 SHA-256。使用 Actions artifact 在作业间交接。发布作业单独授予 `contents: write`，用 `vpk upload github --publish` 或 `gh release create` 上传安装包、ZIP、完整更新资产和校验清单到该 tag 的 Release。构建作业保留 `contents: read`。

### 体积预算

- 原项目仅查看了 `E:\watch\tmp\spike-player\libmpv\extracted\libmpv-2.dll` 的大小，159,640,576 字节，约 152 MiB。这个数属于现有试验文件，待测或待发布的 LGPL DLL 大小另计。
- 两个下载体积参照为 `.NET` win-x64 runtime NuGet 约 38 MB，以及 Windows App SDK 1.8 的 WinUI NuGet 约 56 MB。后者含多架构资产，前者未涵盖整个 Windows App SDK 的其他组件。只据此把运行时加播放器的首次下载安装预算放在低数百 MB，解压体积会更大（推断）。
- 词典体积取决于 T05 选用的数据。ECDICT 1.0.28 增强版的 SQLite ZIP 已约 217 MB（[发布元数据](https://api.github.com/repos/skywind3000/ECDICT/releases/tags/1.0.28)），全量内置会使下载安装进入数百 MB，裁剪词库的大小按实际生成文件测量（推断）。正式发版前分别记录发布目录、词典、安装器及便携 ZIP 大小。

### 名称冲突

| 项目／条目 | 星数 | 用途 |
|---|---:|---|
| [guneyoznur0-pixel/WatchLingo](https://github.com/guneyoznur0-pixel/WatchLingo) | 0 | Chrome 扩展，Netflix／YouTube 字幕可点击并查土耳其语译文，名称与使用场景接近 |
| [kieranqgh-svg/Watchlingo2.0](https://github.com/kieranqgh-svg/Watchlingo2.0) | 0 | Wear OS 语言学习 |
| [bobaax/watch-lingo](https://github.com/bobaax/watch-lingo) | 0 | 有标题为 Watch Lingo 的静态页面，具体用途待核实 |
| [ace-han/clingo-python](https://github.com/ace-han/clingo-python) | 0 | 用短视频学习语言 |
| [App Store 的 WatchLingo](https://apps.apple.com/sg/app/watchlingo/id6820892286) | 不适用 | 本地优先的语言学习播放器，名称和用途都重合 |

两条 `gh search repos` 命令因当前环境缺少可用认证均返回退出码 4。按计划以 GitHub 公开网页兜底，`WatchLingo` 查询返回 2 项，`watch-lingo` 返回 7 项。仓库地址按 owner 区分，同名仓库带来搜索和品牌辨识风险，目标 owner 命名空间的可用性需单独查验。命令与网页结果保存在 `E:\watch\tmp\research\G04\names.txt`。

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
|---|---|---|
| NFR-05 | 部分 | 给出 tag、Windows 构建、依赖核验、安装包和 GitHub Release 流程，待实现并实际发布演练 |
| C-01 | 部分 | 公开源码及 Release 的路径明确，实际发布文件须通过 T12 的许可核对 |
| C-06 | 部分 | 已查到公开同名仓库和同领域同名 App，推荐由用户决定是否修改既定名称 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
|---|---|---|---|
| Velopack 运行时、安装器及 `vpk` | MIT | 可，随包附版权及许可条款 | [LICENSE](https://github.com/velopack/velopack/blob/develop/LICENSE) |
| Inno Setup | Inno Setup License | 可按许可证使用商业及非商业用途，商业购买政策单独参考 | [许可证](https://jrsoftware.org/files/is/license.txt)、[购买政策](https://jrsoftware.org/inno-setup/purchase) |
| WiX Toolset | MS-RL | 可按互惠条款使用，核对具体版本和维护费要求 | [LICENSE](https://github.com/wixtoolset/wix/blob/main/LICENSE.TXT)、[维护费](https://docs.firegiant.com/wix/osmf/) |
| MSIX 或 ZIP | 包格式。打包工具各有自己的许可证 | 格式不决定载荷的再分发权 | [MSIX 文档](https://learn.microsoft.com/en-us/windows/msix/overview) |
| GitHub Actions、GitHub CLI | 四个 action 和 `gh` 均为 MIT。GitHub 平台另有服务条款 | 构建、发布用工具，不随运行包分发 | [checkout](https://github.com/actions/checkout/blob/main/LICENSE)、[setup-dotnet](https://github.com/actions/setup-dotnet/blob/main/LICENSE)、[upload-artifact](https://github.com/actions/upload-artifact/blob/main/LICENSE)、[download-artifact](https://github.com/actions/download-artifact/blob/main/LICENSE)、[gh](https://github.com/cli/cli/blob/trunk/LICENSE)、[GitHub 服务条款](https://docs.github.com/site-policy/github-terms/github-terms-of-service) |
| libmpv、词典及 Windows App SDK 运行时 | 随实际版本与资产适用的许可 | T12 核对再分发条款，词典数据须等 T05 | [mpv 发布页](https://github.com/mpv-player/mpv/releases/tag/v0.42.0)、[Windows App SDK NuGet 条款](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/1.8.260921001/License) |

## 待用户决定

1. 推荐 Velopack 安装包加手动解压 ZIP。决定首版是否同时提供自动更新，以及是否给安装器和 EXE 签名。
2. 推荐改用更易区分的产品名和仓库名。确认新名称后检查 GitHub 目标 owner、相关应用商店和目标市场商标。

## 未核实

- 当前认证下的 `gh` 搜索、目标 owner 内的实际可用性、私有仓库、商标及 `bobaax/watch-lingo` 的具体用途。网页足以证明公开同名项目存在。定名时由目标仓库所有者复核。
- 目标环境的 Velopack 启动、自动更新、卸载、保留用户数据及 SmartScreen 表现。实现后用干净 Windows 环境及真实下载的安装物核对。
- 最终安装器、ZIP 和词典体积，以及 ECDICT 字段、固定版本和校验值。等 T05 及实际发布构建后记录。

## 来源

- [Microsoft：自包含部署](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps)、[分发非打包 WinUI 应用](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/unpackage-winui-app)（2026-11-27）
- [Microsoft：SmartScreen 信誉](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)、[MSIX 签名](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview)、[App Installer 更新](https://learn.microsoft.com/en-us/windows/msix/app-installer/auto-update-and-repair--overview)（2026-11-27）
- [Velopack：集成](https://docs.velopack.io/integrating/overview)、[GitHub Actions](https://docs.velopack.io/distributing/github-actions)、[GitHub Actions 安全文档](https://docs.github.com/en/actions/security-for-github-actions/security-guides/security-hardening-for-github-actions)（2026-11-27）
- [mpv v0.42.0 发布 API](https://api.github.com/repos/mpv-player/mpv/releases/tags/v0.42.0)、[.NET Runtime x64 NuGet](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.win-x64/10.0.10)、[WinUI NuGet](https://www.nuget.org/packages/Microsoft.WindowsAppSDK.WinUI/1.8.260803003)、[ECDICT Release 1.0.28](https://github.com/skywind3000/ECDICT/releases/tag/1.0.28)（2026-11-27）
- [GitHub 搜索 WatchLingo](https://github.com/search?q=WatchLingo&type=repositories)、[GitHub 搜索 watch-lingo](https://github.com/search?q=watch-lingo&type=repositories)、[bobaax 网页源码](https://github.com/bobaax/watch-lingo/blob/main/index.html)、[App Store WatchLingo](https://apps.apple.com/sg/app/watchlingo/id6820892286)（2026-11-27）
