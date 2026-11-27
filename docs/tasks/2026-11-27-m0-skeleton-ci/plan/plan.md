# M0 骨架与 CI 实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交、PR 和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 建好 GitHub 私有仓库 `cine-gloss`、`CineGloss.slnx` 与 5 个项目、依赖方向测试、CI、锁定的外部输入、合成测试样片和打包试跑；M0 结束时 CI 绿灯，能打出能安装、启动、卸载的空壳安装包。

**架构：** 源码在 `source/`，依赖方向 `App.Windows → Presentation → Core`、`App.Windows → Infrastructure → Core`，由 `CineGloss.Core.Tests` 里解析 csproj 的测试守住。外部二进制和数据不入库，只在 `scripts/deps.lock.json` 记 URL、大小和 SHA-256，由 `scripts/Get-Deps.ps1` 下载到 `DepsDir`（默认 `tmp/deps/`）并校验。样片由 `scripts/New-TestSamples.ps1` 用自写台词生成到 `tmp/samples/`。打包由 `scripts/Build-Package.ps1` 完成：自包含发布后执行 `vpk pack`。

**技术栈：** .NET SDK 10.0.404（本机已装）；WinUI 3：`Microsoft.WindowsAppSDK` 1.8.260921001，非打包、自包含；测试：`xunit.v3` 4.0.3，经 Microsoft Testing Platform 运行；打包：`Velopack` 与 `vpk` 1.2.161；脚本：PowerShell 7；CI：GitHub Actions `windows-latest`，`actions/checkout@v7`、`actions/setup-dotnet@v6`、`actions/cache@v6`、`actions/upload-artifact@v7`。

**规格：**
- `E:\watch\docs\roadmap.md`：第 2 节（开发流程），第 3 节“M0 骨架与 CI”表；
- `E:\watch\docs\architecture\architecture.md`：第 1 节（技术栈）、第 2 节（解决方案结构与依赖方向）、第 4 节（数据目录）、第 6 节（构建、打包与发布）、第 7 节（测试策略）、第 8 节（第三方组件）；
- 本计划“规格依据”节：规划时核实、规格里没有写的数值。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。任务之间有先后依赖，每个任务的 PR 合并后才开始下一个。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\plan.md`

**创建时间：** 2026-11-27 21:51（UTC+08:00）；2026-11-27 22:23 按新版规划规则合并为单文件。

**计划状态：** 执行中

“计划状态”只取三种值：`待执行`、`执行中`、`已完成（<本地日期>，最终 SHA <短 SHA>）`。它是判断计划是否仍在进行的唯一标记，执行开始和整体交付时各更新一次。

## 规格依据

以下数值在规划时核实（2026-11-27），规格文件里没有，按此执行：

- **外部输入**（`size` 单位为字节；后四项的 SHA-256 由规划时的本机副本算出，并用 `git hash-object --no-filters` 与上游固定提交里的 blob 核对一致）：

| name | purpose | url | size | sha256 |
| --- | --- | --- | --- | --- |
| libmpv | runtime | `https://github.com/mpv-player/mpv/releases/download/v0.42.0/libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip` | 56277779 | `8e5f77430efc53ef175804ba6618527e3af0448a0dcabf04d3cc72659d1a6fce` |
| ecdict | data | `https://raw.githubusercontent.com/skywind3000/ECDICT/39cfb9672c0906b63569e0453c2e6abfb9ab182a/ecdict.csv` | 66009548 | `d1ecbdf9ee2b920afb6f430ca6b6bb9f559588cf0dff86e04bd255f9390843cc` |
| britfone | data | `https://raw.githubusercontent.com/JoseLlarena/Britfone/1062be14adc96c358f2087ac5449d72130c7a6f4/britfone.main.3.0.1.csv` | 433285 | `59f197e98520856d1cc88e380beb54e4314d8712efc4d588b6778819c502d920` |
| cmudict | data | `https://raw.githubusercontent.com/cmusphinx/cmudict/74790861f652b15e4ac49015a90074ad62a27690/cmudict.dict` | 3618488 | `81917843c7f44ce2b094ac63873c2c7a4cf802040792c455ba3ca406891c3d22` |
| ffmpeg | devtool | `https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip` | 119467219 | `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd` |
| mkvtoolnix | devtool | `https://mkvtoolnix.download/windows/releases/103.0/mkvtoolnix-64-bit-103.0.zip` | 103859301 | `c860a10c707cb1ee587d1464f6171842f2ada3bb6f031dfff55fec75542f0417` |

  libmpv 的哈希来自 GitHub Release 的 assets digest；ffmpeg 的来自 GitHub Release digest；mkvtoolnix 的来自官方 `.sha256` 文件。mkvtoolnix 选 103.0 而不选更新的 104.0，因为 winget 当前给的也是 103.0，本机和 CI 用同一版本。

- **winget 包**（本机）：`Gyan.FFmpeg` 9.1（full 构建，ffprobe 版本与 CI 的 essentials 构建相同），`MoritzBunkus.MKVToolNix` 103.0.0。
- **Windows App SDK**：NuGet 上已有 2.x，architecture 定的是 1.8，因此用 1.8 的最新补丁 1.8.260921001，不升 2.x。
- **测试平台**：xunit.v3 4.x 默认走 Microsoft Testing Platform v2。仓库根 `global.json` 写 `"test": {"runner": "Microsoft.Testing.Platform"}`，测试项目只引用 `xunit.v3`，不引用 `Microsoft.NET.Test.Sdk` 和 `xunit.runner.visualstudio`。没有测试的测试项目会以退出码 8 失败，所以 M0 只建 `CineGloss.Core.Tests`（roadmap 2.3）。
- **mkvmerge 能力**：`--compression` 只接受 `none`、`zlib`、`mpeg4_p2`，header removal 只用于 MPEG-4 Part 2 视频，所以样片不含 header stripping 字幕轨，改由 M2 在测试里构造。部分字幕格式默认用 zlib，所以每条字幕轨都要显式写 `--compression`。
- **Velopack 安装目录**：Velopack 装到 `%LOCALAPPDATA%\<packId>\`，卸载时整个删除。数据目录是 `%LOCALAPPDATA%\CineGloss\`，所以 packId 用 `CineGloss.App`，`--packTitle` 用 `CineGloss`，主程序名 `CineGloss.exe`（architecture 第 6 节）。
- **Velopack 命令行**（1.2.161 官方文档）：`Setup.exe --silent` 隐藏所有对话框并对提示一律答“是”；`Update.exe` 的全局选项 `-s, --silent` 不显示任何提示，子命令 `uninstall` 删除快捷方式、文件和注册表项。
- **workflow_dispatch**：工作流文件要先在默认分支上才能手动触发。所以打包工作流同时在改到打包相关文件的 PR 上运行，T05 的 PR 里就能验证。
- **paths-ignore**：对 PR 来说比较的是整个 PR 与基线的差异，所以“只改文档就跳过”在代码 PR 里验证不了，改由收尾时推送到 `main` 的纯文档提交验证（T05 步骤 10）。
- **本机现状**：没有 git remote；`gh` 已登录 `junhao68777-glitch`，权限含 `repo`、`workflow`；没有同名仓库；没有 ffmpeg、mkvtoolnix、vpk；`source/`、`scripts/` 只有 `.gitkeep`；`git config core.autocrlf` 为 `true`；没有 `%LOCALAPPDATA%\CineGloss.App\`。
- **libmpv 压缩包内容**：`libmpv-2.dll`、`LICENSE.LGPL`、`include/`、`libmpv.dll.a` 和两个 libbluray JAR（规划时查看本机旧副本 `E:\watch\tmp\embed-test\libmpv-lgpl\extracted\` 得知）；只复制 `libmpv-2.dll`。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档用中文。
- 流程（roadmap 2.1）：
  - 每个任务一个分支 `m0/<名称>` 和一个 PR，分支从最新的 `main` 拉出；
  - 提交信息带类型前缀和任务编号，末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`。描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前先自审 `git diff main`，只对照本任务的目标、验收和写入边界；
  - 本任务验收满足、`gh pr checks` 全部 `pass` 后，执行者自己 squash 合并，见“执行授权”第 3 项。
- CI 结果只用 `gh pr checks <号>`、`gh run list`、`gh run view` 读取；运行未结束时等它结束再读，不写轮询脚本。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 仓库里不放密钥、个人数据、影视字幕原文（C-02）；样片台词全部自写。外部二进制和数据只放 `tmp/`（或 `CINEGLOSS_DEPS_DIR` 指向的目录），不入库。
- 脚本只清理自己在 `<仓库>/tmp/` 下的输出目录；参数给出的输出目录不在 `<仓库>/tmp/` 下时报错退出。
- C# 代码：可空引用开启，警告视为错误。确实要压制的警告只在对应项目用 `NoWarn` 列出编号，并在旁边注释原因。代码里引用 WinRT 的 `Windows.*` 命名空间时，用文件顶部的 `using` 或 `global::Windows.`，因为 `CineGloss.App.Windows` 命名空间里的 `Windows` 会解析到自身。M0 不加 CommunityToolkit.Mvvm、DependencyInjection、CsWin32，不写任何占位类型。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/`、`.github/`、`.config/`、`global.json`、`.gitignore`、`.editorconfig`、本计划集文件夹 `docs/tasks/2026-11-27-m0-skeleton-ci/`、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture.md`、`E:\watch\CLAUDE.local.md`，以及 `E:\watch\tmp\` 下的临时目录；T05 的本机安装测试还会写入 `%LOCALAPPDATA%\CineGloss.App\`、`%LOCALAPPDATA%\CineGloss\m0-marker.txt`、HKCU 卸载注册表项和开始菜单快捷方式（均由安装程序写、卸载程序删）。
- 禁止：读取或复制 `E:\电影翻译` 的 `private/`、`data/`；改动用户已有的、与本计划无关的文件。`source/`、`scripts/` 的 `.gitkeep` 在放进真实文件后删除。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署均未授权。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。验证只使用各任务列出的命令与判据，执行和自审时不另加仿真、测试框架或额外检查；计划外的发现记为建议交用户。缺设备或缺环境的项记为“未验证”，不记为通过。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认（roadmap 2.6：写进计划执行授权的操作，“按计划执行”即视为确认）。

- 允许的操作：
  1. `gh repo create cine-gloss --private --source E:\watch --remote origin --push`，必要时 `gh repo edit … --visibility private`（T01）。
  2. 推送 `m0/*` 分支，用 `gh pr create` 开 PR，在 PR 分支上推送提交（含验证取消用的空提交）（T01～T05）。
  3. 本任务验收满足且 `gh pr checks <号>` 全部 `pass` 后（T01 时仓库还没有工作流，以 T01 步骤 7、8 的本地结论为依据）：`gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`（每个任务）。
  4. T05 合并后，把计划记录和 `acceptance.md` 的“只改文档跳过”一行作为两个只改文档的提交直接推送到 `main`，不开 PR（T05 步骤 10）。
  5. 用 `Get-Deps.ps1` 从“规格依据”表的 URL 下载文件（T03、T04、T05，CI 同样下载）。
  6. `winget install --id Gyan.FFmpeg --version 9.1 -e` 和 `winget install --id MoritzBunkus.MKVToolNix --version 103.0.0 -e`，均带 `--accept-package-agreements --accept-source-agreements`（T04）。
  7. `dotnet new tool-manifest`、`dotnet tool install vpk --version 1.2.161`（写入本仓库的工具清单）和 `dotnet tool restore`（T05）。
  8. 在本机静默运行打出的 `CineGloss.App-win-Setup.exe` 安装到当前用户，启动、检查后用注册表里的卸载命令静默卸载；残留时按 T05“失败与回滚”手动清理（T05）。
  9. 用 `gh workflow run package-smoke.yml --ref main` 手动触发打包工作流（T05 合并后）。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 只用 .NET SDK、没有 Visual Studio，构建 WinUI 3 非打包项目 | `dotnet build` 生成能显示空窗口的 `CineGloss.exe` | T01 步骤 7（构建并启动 10 秒） |
| GitHub 的 Windows 运行器上启动 WinUI 程序（无显卡或无交互桌面） | 10 秒内不退出；若环境原因必然失败，按预案改为只记录，标“未验证” | T05 步骤 7 及其“失败与回滚” |
| Velopack 卸载删除整个安装目录 | 安装目录 `%LOCALAPPDATA%\CineGloss.App\` 被删，数据目录 `%LOCALAPPDATA%\CineGloss\` 里的文件保留 | T05 步骤 5（标记文件检查） |
| 下载内容被篡改或锁定值写错 | 脚本删掉文件，报 `SHA-256 mismatch`，退出码 1 | T03 步骤 5 |
| 私有仓库的 Actions 分钟数：Windows 运行器按 2 倍计 | 旧运行被取消，下载有缓存，只改文档的提交不触发 | T02 步骤 4，T03 步骤 8 与 T04 步骤 7（缓存），T05 步骤 10 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `global.json` | 固定 SDK 10.0.404（`latestPatch`），测试平台设为 MTP | T01 |
| `.editorconfig`、`.gitignore` | 格式约定；忽略 `bin/`、`obj/`、`.vs/`、`*.user`、`TestResults/` | T01 |
| `source/CineGloss.slnx` | 解决方案，含 5 个项目和 `tests/CineGloss.Core.Tests` | T01 |
| `source/Directory.Build.props`、`source/Directory.Packages.props` | 公共编译属性与 `RepoRoot`、`DepsDir`；集中锁定 NuGet 版本 | T01（T03 加 `DepsDir`，T05 加 Velopack） |
| `source/CineGloss.{Core,Infrastructure,Presentation,DictBuilder}/*.csproj` | 四个 net10.0 项目（DictBuilder 为控制台） | T01 |
| `source/CineGloss.App.Windows/` | WinUI 3 空窗口；T03 复制 libmpv；T05 加 `Program.cs` 和 Velopack | T01、T03、T05 |
| `source/tests/Directory.Build.props`、`source/tests/CineGloss.Core.Tests/` | 测试项目公共属性；依赖方向测试 `ProjectDependencyTests.cs` | T01 |
| `.github/workflows/ci.yml` | 构建与测试；T03 加 libmpv 下载；T04 加样片生成 | T02、T03、T04 |
| `scripts/deps.lock.json`、`scripts/Get-Deps.ps1` | 锁定外部输入；下载与校验 | T03 |
| `scripts/samples/dialogue.txt`、`scripts/samples/expected-tracks.json`、`scripts/New-TestSamples.ps1` | 自写台词；期望轨道清单；生成样片 | T04 |
| `.config/dotnet-tools.json`、`scripts/Build-Package.ps1`、`scripts/Test-AppStarts.ps1`、`.github/workflows/package-smoke.yml` | vpk 工具版本；发布加打包；启动检查；打包工作流 | T05 |
| `docs/tasks/2026-11-27-m0-skeleton-ci/acceptance.md`、`record.md` | 里程碑验收结果；过程决定 | 各任务登记，T05 收尾 |
| `docs/status.md`、`docs/architecture/architecture.md` | 阶段状态；删去已实现部分的“目标规则，尚未实现” | T01、T03、T05 |

### 共享接口

- `RepoRoot`（T01 定义于 `source/Directory.Build.props`）：`$([MSBuild]::NormalizeDirectory('$(MSBuildThisFileDirectory)', '..'))`，即带结尾反斜杠的 `E:\watch\`。
- `DepsDir`（T03 加到 `source/Directory.Build.props`，紧跟 `RepoRoot`）：环境变量 `CINEGLOSS_DEPS_DIR` 有值时取它，否则为 `$(RepoRoot)tmp\deps\`，结果用 `$([MSBuild]::EnsureTrailingSlash(...))` 保证结尾反斜杠（architecture 第 6 节）。
- `scripts/deps.lock.json` 的结构（T03 定义，T04、T05 和 CI 使用）：`{ "schemaVersion": 1, "deps": [ { "name", "version", "purpose": "runtime"|"data"|"devtool", "url", "size", "sha256", "archive": "zip"|"none", "bin"?, "license" } ] }`。`bin` 是工具在解压目录里的相对目录，只有 devtool 有：ffmpeg 为 `ffmpeg-9.1-essentials_build/bin`，mkvtoolnix 为 `mkvtoolnix`。
- `scripts/Get-Deps.ps1 [-Name <string[]>] [-Purpose <string[]>] [-LockFile <path>] [-OutDir <path>]`（T03）：`OutDir` 默认取环境变量 `CINEGLOSS_DEPS_DIR`，未设置时为 `tmp\deps`；文件下载到 `<OutDir>\<name>\<url 的文件名>`，zip 解压到 `<OutDir>\<name>\extracted\`；校验失败时退出码为 1。
- libmpv 的位置：`$(DepsDir)libmpv\extracted\libmpv-2.dll`（T03）。
- `scripts/New-TestSamples.ps1 [-OutDir <path>] [-DepsDir <path>] [-ToolSource auto|deps|path]`（T04）：`OutDir` 默认 `tmp/samples`，`DepsDir` 默认取 `CINEGLOSS_DEPS_DIR`，未设置时为 `tmp/deps`，`ToolSource` 默认 `auto`。样片文件 `sample.mkv`、`sample-nocues.mkv`、`sample.mp4`、`external/clip.mp4`、`external/clip.srt`、`external/clip.ass`，清单 `tracks.json`。台词第 i 行（从 0 数）开始于 2.0 + 2.5·i 秒，结束于开始加 2.0 秒；M2 的读取器测试按这个规则断言。
- `scripts/Build-Package.ps1 -Version <semver> [-OutDir <path>]`（T05）：`OutDir` 默认 `tmp/package`，发布目录 `<OutDir>/publish/`，包输出到 `<OutDir>/releases/`。`scripts/Test-AppStarts.ps1 -Exe <path> [-Seconds 10]`（T05）。M7 的发布流程在这两个脚本上扩展。
- 主程序：`CineGloss.exe`（T01 设 `AssemblyName`），输出目录 `source/CineGloss.App.Windows/bin/<Configuration>/net10.0-windows10.0.19041.0/win-x64/`；Velopack packId 为 `CineGloss.App`（T05）。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 私有远程仓库；可构建、可测试的解决方案骨架；依赖方向测试 | 无 | 根配置文件、`source/`、M0 文档状态行 |
| T02 | `ci.yml`；PR 绿灯，旧运行被取消 | T01 已合并 | `.github/workflows/ci.yml`、`acceptance.md` |
| T03 | 锁定文件、下载校验脚本、libmpv 复制；CI 先下载 libmpv | T02 已合并 | `scripts/deps.lock.json`、`scripts/Get-Deps.ps1`、`source/Directory.Build.props`、App.Windows csproj、`ci.yml`、文档 |
| T04 | 台词、期望轨道清单、样片生成脚本；CI 生成样片 | T03 已合并（`Get-Deps.ps1`、`bin`） | `scripts/samples/`、`scripts/New-TestSamples.ps1`、`ci.yml`、`CLAUDE.local.md`、`acceptance.md` |
| T05 | 打包脚本、启动检查、打包工作流、Velopack 启动入口；M0 收尾 | T04 已合并 | `scripts/`、`.config/`、`.github/workflows/package-smoke.yml`、App.Windows、M0 文档 |

## T01：仓库与解决方案骨架

**目标与验收：**
- `origin` 指向私有仓库 `junhao68777-glitch/cine-gloss`，`main` 已推送；
- 在 `E:\watch` 运行 `dotnet build source/CineGloss.slnx` 时 0 警告、0 错误；`dotnet test --solution source/CineGloss.slnx` 全部通过；
- `CineGloss.exe` 启动 10 秒不退出，窗口标题为 `CineGloss`；
- 给 Presentation 临时加一条到 Infrastructure 的引用时，依赖方向测试失败，并点名这条引用；
- PR 已合并。

**依赖与已知事实：** 本机 .NET SDK 只有 10.0.404，没有 WinUI 项目模板，所以项目文件手写；没有 Visual Studio。本地 `main` 已包含本计划集，工作区应当干净。

**阅读入口：** architecture.md 第 2 节（目录树和依赖方向规则）；本计划“共享接口”的 `RepoRoot`、`CineGloss.exe`。

**Files：**
- Create：
  - 根目录：`global.json`、`.editorconfig`；
  - `source/` 根：`CineGloss.slnx`、`Directory.Build.props`、`Directory.Packages.props`；
  - 四个 net10.0 项目：`source/CineGloss.Core/CineGloss.Core.csproj`、`source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj`、`source/CineGloss.Presentation/CineGloss.Presentation.csproj`、`source/CineGloss.DictBuilder/CineGloss.DictBuilder.csproj` 和 `Program.cs`；
  - App.Windows：`source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`、`app.manifest`、`App.xaml`、`App.xaml.cs`、`MainWindow.xaml`、`MainWindow.xaml.cs`；
  - 测试：`source/tests/Directory.Build.props`、`source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj`、`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`。
- Modify：`.gitignore`（把“# 构建产物（技术选型后补充）”一行换成构建产物规则）；`docs/architecture/architecture.md` 第 2 节开头的标注行；`docs/status.md`；本计划“计划状态”；`acceptance.md` 的 A01～A04。
- Delete：`source/.gitkeep`。
- Test：`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`。
- 禁止写入：`scripts/`、`.github/`，以及上面没有列出的其他文档。

**Interfaces：**
- Consumes：不适用。
- Produces：`RepoRoot`；`source/CineGloss.slnx`；`CineGloss.exe` 及其输出目录（见“共享接口”）。

**失败与回滚：**
- 步骤 1 开始时 `git status --short` 不为空：只有本计划集文件夹、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture.md`、`AGENTS.md` 的改动时，以 `docs: update M0 plan` 提交到本地 `main` 后继续；有其他文件的改动时停下（现场与前提不符）。
- `gh repo create` 建好了仓库但推送失败时，重跑 `git push -u origin main`。
- 仓库可见性不是 PRIVATE 时，执行 `gh repo edit junhao68777-glitch/cine-gloss --visibility private --accept-visibility-change-consequences`，再核对。
- 构建失败或测试失败属于本地代码问题，修复后重跑本任务检查。
- 若还原时报缺 `Microsoft.Windows.SDK.BuildTools` 的版本，按 `Microsoft.WindowsAppSDK` 1.8.260921001 的 nuspec 依赖写的版本补一条 `PackageVersion`。
- 若解决方案级构建因平台映射报错（x64 与 Any CPU），在 `CineGloss.slnx` 里给 App.Windows 加 `<Platform Project="x64" />`。

**结果：** 2026-11-28，PR #1 合并为 `a5bc8f7`。A01～A04 通过。

### 实施步骤

- [x] **步骤 1：建远程仓库**

先核对 `git status --short`（按“失败与回滚”第一条处理），`git ls-files` 里没有 `CLAUDE.local.md` 和 `tmp/`。然后运行：

```powershell
gh repo create cine-gloss --private --source E:\watch --remote origin --push
gh repo view junhao68777-glitch/cine-gloss --json visibility,defaultBranchRef --jq '.visibility + " " + .defaultBranchRef.name'
```

判据：输出 `PRIVATE main`。

- [x] **步骤 2：拉分支，写根配置**

`git switch -c m0/solution-skeleton`。然后写：
- `global.json`：

```json
{
  "sdk": { "version": "10.0.404", "rollForward": "latestPatch" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

- `.editorconfig`：
  - `root = true`；
  - `[*]`：`charset = utf-8`、`indent_style = space`、`indent_size = 4`、`insert_final_newline = true`、`trim_trailing_whitespace = true`；
  - `[*.{json,yml,yaml,xml,csproj,props,slnx,xaml,manifest}]`：`indent_size = 2`；
  - `[*.md]`：`trim_trailing_whitespace = false`；
  - `[*.cs]`：`csharp_style_namespace_declarations = file_scoped:suggestion`、`dotnet_sort_system_directives_first = true`。
- `.gitignore`：“构建产物”段换成五行：`[Bb]in/`、`[Oo]bj/`、`.vs/`、`*.user`、`TestResults/`。

- [x] **步骤 3：写公共 MSBuild 文件和测试项目**

- `source/Directory.Build.props`：`RepoRoot` 按“共享接口”定义；`LangVersion` 为 `latest`；`Nullable`、`ImplicitUsings` 为 `enable`；`TreatWarningsAsErrors` 为 `true`。
- `source/Directory.Packages.props`：`ManagePackageVersionsCentrally` 为 `true`；`PackageVersion` 只有两条：`Microsoft.WindowsAppSDK` 1.8.260921001、`xunit.v3` 4.0.3。
- `source/tests/Directory.Build.props`：先用 `$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))` 导入上级同名文件；再设 `OutputType` 为 `Exe`、`IsPackable` 为 `false`；加全局 `<Using Include="Xunit" />`。
- `source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj`：`TargetFramework` 为 `net10.0`；`PackageReference Include="xunit.v3"`；引用 `..\..\CineGloss.Core\CineGloss.Core.csproj`。
- `source/CineGloss.Core/CineGloss.Core.csproj`：`Microsoft.NET.Sdk`，`TargetFramework` 为 `net10.0`，不加任何文件。
- 建解决方案：先运行 `dotnet new sln -n CineGloss --format slnx -o source`，再用 `dotnet sln source/CineGloss.slnx add` 加入这两个项目。测试项目放在解决方案文件夹 `tests` 下。

- [x] **步骤 4：写依赖方向测试**

文件 `source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`，命名空间 `CineGloss.Core.Tests`，类 `ProjectDependencyTests`。

查找方式：从 `AppContext.BaseDirectory` 逐级向上找，找到含 `CineGloss.slnx` 的目录即为 `source/`；只读 `source/*/*.csproj`（第一层目录，不含 `tests/`），用 `System.Xml.Linq` 解析：`ProjectReference/@Include`（取文件名，不含扩展名）、`PackageReference/@Include`、`TargetFramework`，以及是否有值为 `true` 的 `UseWinUI`、`UseWPF`、`UseWindowsForms`。

规则表：

```csharp
private static readonly Dictionary<string, string[]> AllowedProjectReferences = new()
{
    ["CineGloss.Core"] = [],
    ["CineGloss.Presentation"] = ["CineGloss.Core"],
    ["CineGloss.Infrastructure"] = ["CineGloss.Core"],
    ["CineGloss.DictBuilder"] = ["CineGloss.Core"],
    ["CineGloss.App.Windows"] = ["CineGloss.Core", "CineGloss.Infrastructure", "CineGloss.Presentation"],
};
```

测试：
- `Every_source_project_has_a_rule`：`source/*/*.csproj` 的项目名集合与规则表的键集合相等，项目缺失或多出都失败。
- `Project_references_stay_within_allowed_set(string project)`：`[Theory]`，数据为规则表的每个键。违规项格式为 `$"{project} -> {reference}"`，断言 `Assert.Empty(violations)`，失败信息就会列出违规引用。
- `Core_has_no_package_references`：Core 的 PackageReference 为空。
- `Presentation_packages_are_limited_to_mvvm`：Presentation 的 PackageReference 只能是 `CommunityToolkit.Mvvm`，没有也算通过。
- `Portable_projects_target_plain_net10(string project)`：`[Theory]`，数据为 Core、Infrastructure、Presentation、DictBuilder。`TargetFramework` 必须等于 `net10.0`，且三个 `Use*` 都不为 `true`。

- [x] **步骤 5：运行测试，确认因项目缺失而失败**

```powershell
dotnet test --project source/tests/CineGloss.Core.Tests
```

预期：`Every_source_project_has_a_rule` 失败，缺 Infrastructure、Presentation、DictBuilder、App.Windows 四项。如果失败原因是还原、SDK 或测试平台配置，那是环境问题，先修好再重跑，不能算目标失败。

- [x] **步骤 6：建其余 4 个项目，加入解决方案**

- Infrastructure、Presentation：与 Core 相同，引用 `..\CineGloss.Core\CineGloss.Core.csproj`。
- DictBuilder：`OutputType` 为 `Exe`，`TargetFramework` 为 `net10.0`，不引用其他项目；`Program.cs` 用顶级语句：先 `Console.Error.WriteLine("dict.db generation is not implemented yet (M3).");`，再 `return 1;`。
- App.Windows 的 csproj：
  - 属性：`OutputType` 为 `WinExe`，`TargetFramework` 为 `net10.0-windows10.0.19041.0`，`TargetPlatformMinVersion` 为 `10.0.17763.0`；
  - 名称：`RootNamespace` 为 `CineGloss.App.Windows`，`AssemblyName` 为 `CineGloss`，`ApplicationManifest` 为 `app.manifest`；
  - 平台：`Platforms` 为 `x64`，`RuntimeIdentifier` 为 `win-x64`，`AppendPlatformToOutputPath` 为 `false`（输出目录不带 `x64` 一级，与“共享接口”里的路径一致）；
  - WinUI 与打包：`UseWinUI`、`EnableMsixTooling`、`WindowsAppSDKSelfContained`、`SelfContained` 都为 `true`，`WindowsPackageType` 为 `None`；
  - 引用：`PackageReference Include="Microsoft.WindowsAppSDK"`，以及 Presentation、Infrastructure 两个项目。
- App.Windows 的文件：
  - `app.manifest`：`dpiAwareness` 为 `PerMonitorV2`，`supportedOS` 为 Windows 10/11 的 GUID `{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}`；
  - `App.xaml`：合并 `XamlControlsResources`；
  - `App.xaml.cs`：在 `OnLaunched` 里新建 `MainWindow` 并调用 `Activate()`，窗口实例存进私有字段；
  - `MainWindow.xaml`：`Title="CineGloss"`，内容只有一个空 `Grid`。
- 用 `dotnet sln source/CineGloss.slnx add` 加入这 4 个项目。删除 `source/.gitkeep`。

- [x] **步骤 7：构建、测试、启动**

```powershell
dotnet build source/CineGloss.slnx
dotnet test --solution source/CineGloss.slnx
$exe = 'source/CineGloss.App.Windows/bin/Debug/net10.0-windows10.0.19041.0/win-x64/CineGloss.exe'
$p = Start-Process $exe -PassThru; $exited = $p.WaitForExit(10000); $p.Refresh(); "$exited|$($p.MainWindowTitle)"; if (-not $exited) { Stop-Process -Id $p.Id }
```

判据：构建输出 `0 个警告`、`0 个错误`（英文环境为 `0 Warning(s)`、`0 Error(s)`）；测试全部通过，0 失败；最后一行为 `False|CineGloss`。

- [x] **步骤 8：确认依赖方向测试能拦住反向引用**

给 `source/CineGloss.Presentation/CineGloss.Presentation.csproj` 临时加 `<ProjectReference Include="..\CineGloss.Infrastructure\CineGloss.Infrastructure.csproj" />`，然后运行步骤 5 的命令。

预期：`Project_references_stay_within_allowed_set` 失败，输出里含 `CineGloss.Presentation -> CineGloss.Infrastructure`。删掉这一行后重跑，判据：全部通过。

- [x] **步骤 9：同步文档**

- `docs/architecture/architecture.md` 第 2 节开头的“目标规则，尚未实现。”改为：“项目划分和依赖方向已实现（M0）；2.0～2.2 的类型和接口仍是目标规则，尚未实现。”
- `docs/status.md`：“开发 / 运维”一行改为 M0 执行中，计划见 `tasks/2026-11-27-m0-skeleton-ci/plan/plan.md`；“未完成”里“M0：按计划执行”一项删去；“进行中任务”那一行去掉“计划已写，尚未执行”，改为“执行中”。
- 本计划“计划状态”改为“执行中”。
- `acceptance.md` 的 A01～A04 填结果和日期。

- [x] **步骤 10：自审、提交、开 PR**

自审后显式暂存本任务的文件，提交信息为 `feat: add solution skeleton and dependency rules (T01)`。

```powershell
git push -u origin m0/solution-skeleton
gh pr create --base main --head m0/solution-skeleton --title "feat: add solution skeleton and dependency rules" --body-file tmp/pr-body.md
```

PR 描述：做了什么（roadmap `m0/solution-skeleton`、T01）；实际验证（步骤 7、8 的结论）；未验证（此时还没有 CI，CI 结果由 T02 验证）。

- [x] **步骤 11：合并并收尾**

此时仓库还没有工作流，`gh pr checks` 没有检查项，按步骤 7、8 的结论作为合并依据。执行“执行授权”第 3 项，然后 `git log -1 --format=%h` 取短 SHA，写进本任务“结果”行。这次计划更新留在工作区，随 T02 提交。继续 T02。

## T02：CI 工作流

**目标与验收：**
- PR 上 `build-test` 检查为绿灯；
- 同一 PR 连推两次时，第一次运行显示 cancelled；
- 合并后 `main` 上的运行为绿灯。

**依赖与已知事实：** T01 已合并，`main` 有解决方案和依赖方向测试。私有仓库的 Windows 运行器按 2 倍计分钟数。

**阅读入口：** roadmap 2.2 节；本计划“技术栈”里的 action 版本，“规格依据”的 paths-ignore 一条。

**Files：**
- Create：`.github/workflows/ci.yml`
- Modify：`acceptance.md` 的 A05～A07；本计划 T01 的“结果”行（上一任务留下的改动）
- 禁止写入：`source/`、`scripts/`

**Interfaces：**
- Consumes：`source/CineGloss.slnx`、`global.json`（T01）
- Produces：工作流 `ci`，任务 `build-test`；T03、T04 在它的 `steps` 里、`Build` 步骤之前插入步骤

**失败与回滚：** 工作流语法错误或运行失败时，读 `gh run view <id> --log-failed`，修复后推送到同一分支重跑。是本地代码问题就修代码，不放宽检查。

**结果：** 2026-11-28，PR #2 合并为 `432f86c`。A05、A06 通过，A07 待 T05。

### 实施步骤

- [x] **步骤 1：拉分支** `git switch -c m0/ci`（工作区带着 T01 的“结果”行改动）。

- [x] **步骤 2：写 `.github/workflows/ci.yml`**

```yaml
name: ci
on:
  push:
    branches: [main]
    paths-ignore: ['docs/**', '**/*.md']
  pull_request:
    paths-ignore: ['docs/**', '**/*.md']
concurrency:
  group: ci-${{ github.ref }}
  cancel-in-progress: true
permissions:
  contents: read
jobs:
  build-test:
    runs-on: windows-latest
    timeout-minutes: 30
    env:
      DOTNET_NOLOGO: 'true'
      DOTNET_CLI_TELEMETRY_OPTOUT: 'true'
      TESTINGPLATFORM_TELEMETRY_OPTOUT: '1'
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - name: Build
        run: dotnet build source/CineGloss.slnx -c Release
      - name: Test
        run: dotnet test --solution source/CineGloss.slnx -c Release --no-build
```

- [x] **步骤 3：提交并开 PR**

提交信息为 `ci: build and test on main and pull requests (T02)`。推送 `m0/ci`，用 `gh pr create` 开 PR，描述格式同 T01 步骤 10。

- [x] **步骤 4：验证取消旧运行**

开 PR 后立刻推送一个空提交：

```powershell
git commit --allow-empty -m "ci: verify run cancellation (T02)"
git push
```

两次运行都结束后：

```powershell
gh run list --branch m0/ci --workflow ci --limit 2 --json conclusion,headSha --jq '.[] | .conclusion + " " + .headSha[0:7]'
```

判据：较早那次为 `cancelled`，较新那次为 `success`。如果较早那次在第二次推送前已经跑完，就再推一个空提交，对后两次运行重复检查。

- [x] **步骤 5：读 PR 检查结果**

运行 `gh pr checks <PR 号>`。判据：`build-test` 为 `pass`。

- [x] **步骤 6：登记**

`acceptance.md` 填 A05 的 PR 部分和 A06；A07 写“待 T05 收尾验证”。提交 `docs: record T02 acceptance` 并推送到同一 PR，等这次运行结束后再读一次 `gh pr checks`，判据仍为 `pass`。

- [x] **步骤 7：合并并收尾**

执行“执行授权”第 3 项。等 `main` 上的运行结束后：

```powershell
gh run list --branch main --workflow ci --limit 1 --json conclusion --jq '.[0].conclusion'
```

判据：输出 `success`，填 A05 的合并部分（随 T03 提交）。把短 SHA 和结论写进本任务“结果”行，继续 T03。

## T03：锁定外部输入并下载校验

**目标与验收：**
- `pwsh scripts/Get-Deps.ps1` 下载并校验 6 项，退出码 0；再跑一次时全部显示已缓存；
- 改错一个哈希值时，脚本报 `SHA-256 mismatch for <name>`，退出码 1，目标位置不留文件；
- 设了 `CINEGLOSS_DEPS_DIR` 时，脚本下载到该目录；
- `dotnet build` 后，`libmpv-2.dll` 在 App.Windows 输出目录里，哈希与解压出来的一致；缺少 libmpv 时构建报错，并提示先运行 `Get-Deps.ps1`；
- CI 绿灯。

**依赖与已知事实：** 6 项外部输入的 URL、大小、SHA-256 和 libmpv 压缩包内容见“规格依据”。PowerShell 7 本机可用，CI 默认 shell 也是 `pwsh`。

**阅读入口：** architecture.md 第 6 节“固定的外部输入”；本计划“共享接口”中的 `DepsDir`、锁定文件结构和 `Get-Deps.ps1` 签名。

**Files：**
- Create：`scripts/deps.lock.json`、`scripts/Get-Deps.ps1`
- Modify：
  - `source/Directory.Build.props`：加 `DepsDir`；
  - `source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`：复制 libmpv，缺失时报错；
  - `.github/workflows/ci.yml`：构建前缓存并下载 runtime 项；
  - `docs/architecture/architecture.md` 第 6 节开头的标注行；
  - `acceptance.md` 的 A05 合并部分（T02 留下）、A08～A10；本计划 T02 的“结果”行。
- Delete：`scripts/.gitkeep`
- 允许写入：上述文件，以及 `tmp/deps/`、`tmp/deps-test/`
- 禁止写入：其余 `source/` 文件

**Interfaces：**
- Consumes：`RepoRoot`（T01）；工作流 `ci` 的 `build-test`（T02）
- Produces：`DepsDir`、锁定文件结构、`Get-Deps.ps1` 签名、libmpv 的位置、devtool 的 `bin` 值（均见“共享接口”）

**失败与回滚：**
- 下载失败（网络）时重跑一次。仍失败的是 data 或 devtool 项时，在“结果”行写明是哪一项，继续其余步骤（T04 改用 winget 装的工具）；仍失败的是 runtime 项时停下（现场与前提不符）。
- 下载结果的哈希与锁定值不符时，属于上游变动，停下告诉用户。
- 解压后目录结构与 `bin` 值不符时，按实际目录改 `bin`，在“结果”行注明。

**结果：** 2026-11-28，PR #3 合并为 `8819e5e`，A08～A10 通过，CI 运行 `46042868095` 通过。

### 实施步骤

- [x] **步骤 1：拉分支** `git switch -c m0/pinned-deps`。

- [x] **步骤 2：写 `scripts/deps.lock.json`**

按“共享接口”的结构，6 项按“规格依据”表的顺序写，`schemaVersion` 为 1。

| name | version | archive | license |
| --- | --- | --- | --- |
| libmpv | `v0.42.0` | `zip` | `LGPL-3.0-or-later` |
| ecdict | `39cfb9672c0906b63569e0453c2e6abfb9ab182a` | `none` | `MIT` |
| britfone | `3.0.1@1062be14adc96c358f2087ac5449d72130c7a6f4` | `none` | `MIT` |
| cmudict | `74790861f652b15e4ac49015a90074ad62a27690` | `none` | `BSD-2-Clause` |
| ffmpeg | `9.1` | `zip` | `GPL-3.0-or-later` |
| mkvtoolnix | `103.0` | `zip` | `GPL-2.0-or-later` |

两项 devtool 的 `bin` 值按“共享接口”填写。

- [x] **步骤 3：写 `scripts/Get-Deps.ps1`**

参数：`[string[]] $Name`；`[ValidateSet('runtime','data','devtool')] [string[]] $Purpose`；`[string] $LockFile`，默认 `$PSScriptRoot/deps.lock.json`；`[string] $OutDir`，默认取环境变量 `CINEGLOSS_DEPS_DIR`，未设置时为 `$PSScriptRoot/../tmp/deps`。

开头设 `$ErrorActionPreference = 'Stop'` 和 `$ProgressPreference = 'SilentlyContinue'`。

行为：
1. **选项**：按 `$Name` 和 `$Purpose` 取交集选出要处理的项；两个都不给时处理全部。`$Name` 里有锁定文件中不存在的名字时，报 `Unknown dependency: <name>`，退出码 1。
2. **已有文件**：目标文件为 `<OutDir>/<name>/<url 最后一段>`。已存在且 SHA-256 一致时输出 `<name>: cached`；已存在但不一致时删掉，按未下载处理。
3. **下载**：先下载到 `<目标>.part`，再依次核对大小和 SHA-256（不区分大小写）。
   - 大小不符：删掉 `.part`，报 `Size mismatch for <name>: expected <n>, got <m>`，退出码 1；
   - 哈希不符：删掉 `.part`，报 `SHA-256 mismatch for <name>: expected <x>, got <y>`，退出码 1；
   - 都一致：改名为目标文件，输出 `<name>: downloaded`。
4. **解压**：`archive` 为 `zip` 时解压到 `<OutDir>/<name>/extracted/`。如果 `extracted/.sha256` 的内容等于锁定的哈希，就跳过；否则删掉整个 `extracted/` 重新 `Expand-Archive`，然后写入 `.sha256`。
5. **出错**：错误信息写到标准错误，然后 `exit 1`；全部成功时 `exit 0`。

- [x] **步骤 4：下载全部，确认缓存和目录结构**

```powershell
pwsh scripts/Get-Deps.ps1; "exit=$LASTEXITCODE"
pwsh scripts/Get-Deps.ps1; "exit=$LASTEXITCODE"
Test-Path tmp/deps/ffmpeg/extracted/ffmpeg-9.1-essentials_build/bin/ffprobe.exe, tmp/deps/mkvtoolnix/extracted/mkvtoolnix/mkvmerge.exe, tmp/deps/libmpv/extracted/libmpv-2.dll
```

前提：执行环境没有设 `CINEGLOSS_DEPS_DIR`（设了就把路径里的 `tmp/deps` 换成它的值）。判据：第一次 6 行都是 `downloaded`，`exit=0`；第二次 6 行都是 `cached`，`exit=0`；最后输出三个 `True`。

- [x] **步骤 5：确认改错哈希时中止，环境变量生效**

```powershell
New-Item -ItemType Directory -Force tmp/deps-test | Out-Null
$lock = Get-Content scripts/deps.lock.json -Raw | ConvertFrom-Json
($lock.deps | Where-Object name -eq 'britfone').sha256 = '0' * 64
$lock | ConvertTo-Json -Depth 5 | Set-Content tmp/deps-test/lock.json
pwsh scripts/Get-Deps.ps1 -Name britfone -LockFile tmp/deps-test/lock.json -OutDir tmp/deps-test/out; "exit=$LASTEXITCODE"
Test-Path tmp/deps-test/out/britfone/britfone.main.3.0.1.csv, tmp/deps-test/out/britfone/britfone.main.3.0.1.csv.part
pwsh scripts/Get-Deps.ps1 -Name nosuch; "exit=$LASTEXITCODE"
$env:CINEGLOSS_DEPS_DIR = "$PWD/tmp/deps-test/env"
pwsh scripts/Get-Deps.ps1 -Name britfone; "exit=$LASTEXITCODE"
Remove-Item Env:CINEGLOSS_DEPS_DIR
Test-Path tmp/deps-test/env/britfone/britfone.main.3.0.1.csv
```

判据：
- 第一次运行的错误输出含 `SHA-256 mismatch for britfone`，并输出 `exit=1`；接着输出两个 `False`；
- `nosuch` 那次的错误输出含 `Unknown dependency: nosuch`，并输出 `exit=1`；
- 设了 `CINEGLOSS_DEPS_DIR` 的那次输出 `exit=0`，最后输出 `True`。

- [x] **步骤 6：App.Windows 复制 libmpv**

先在 `source/Directory.Build.props` 的 `RepoRoot` 之后按“共享接口”定义 `DepsDir`。再在 App.Windows csproj 里加两处：
- 一个 `None` 项：`Include="$(DepsDir)libmpv\extracted\libmpv-2.dll"`，`Link="libmpv-2.dll"`，`CopyToOutputDirectory` 和 `CopyToPublishDirectory` 都为 `PreserveNewest`，`Visible="false"`；
- 一个目标 `CheckLibmpv`：`BeforeTargets="PrepareForBuild"`，条件为上述文件不存在，内容是 `<Error Text="libmpv-2.dll not found. Run: pwsh scripts/Get-Deps.ps1 -Purpose runtime" />`。

- [x] **步骤 7：确认复制和缺失报错**

```powershell
dotnet build source/CineGloss.slnx
$out = 'source/CineGloss.App.Windows/bin/Debug/net10.0-windows10.0.19041.0/win-x64/libmpv-2.dll'
(Get-FileHash $out).Hash -eq (Get-FileHash tmp/deps/libmpv/extracted/libmpv-2.dll).Hash
Rename-Item tmp/deps/libmpv/extracted extracted-off
dotnet build source/CineGloss.App.Windows; "exit=$LASTEXITCODE"
Rename-Item tmp/deps/libmpv/extracted-off extracted
Test-Path tmp/deps/libmpv/extracted/libmpv-2.dll
```

判据：第一次构建 0 警告、0 错误；哈希比较输出 `True`；第二次构建失败，输出含 `libmpv-2.dll not found`，`exit` 不为 0；最后输出 `True`。

- [x] **步骤 8：CI 先下载 runtime 项**

在 `ci.yml` 的 `setup-dotnet` 之后、`Build` 之前插入两步：
- `actions/cache@v6`：`path: tmp/deps/libmpv`，`key: deps-runtime-${{ hashFiles('scripts/deps.lock.json') }}`；
- `name: Get runtime deps`：`run: ./scripts/Get-Deps.ps1 -Purpose runtime`，`shell: pwsh`。

- [x] **步骤 9：同步文档**

- `architecture.md` 第 6 节开头的标注行改为：“CI 与固定的外部输入已实现（M0）；打包、发布流程和自动更新仍是目标规则，尚未实现。”
- 删除 `scripts/.gitkeep`。
- `acceptance.md` 填 A08～A10。

- [x] **步骤 10：自审、提交、开 PR，读检查结果**

提交信息为 `feat: pin external inputs and fetch libmpv for builds (T03)`。PR 描述的“未验证”写：data 项只在本机下载，CI 不下载。然后运行 `gh pr checks <PR 号>`，判据：`build-test` 为 `pass`。

- [x] **步骤 11：合并并收尾**

执行“执行授权”第 3 项，把短 SHA 和结论写进本任务“结果”行，继续 T04。

## T04：合成测试样片

**目标与验收：**
- `scripts/New-TestSamples.ps1` 生成 6 个文件，ffprobe 得到的轨道清单与 `scripts/samples/expected-tracks.json` 完全一致；
- sample.mkv 恰有一条 zlib 压缩轨并带 `Cues`，sample-nocues.mkv 不带 `Cues`；
- 用两种工具来源各跑一次，`tracks.json` 相同；
- CI 绿灯（CI 也生成样片）。

**依赖与已知事实：** mkvmerge 不能为字幕轨生成 header stripping，部分字幕格式默认用 zlib（“规格依据”）。本机 winget 可用。用户的片源目录尚未提供，记在 `docs/status.md`“未完成”里。

**阅读入口：** “规格依据”的 winget 包和 mkvmerge 能力两条；“共享接口”的 `New-TestSamples.ps1` 与 `bin` 值。

**Files：**
- Create：`scripts/samples/dialogue.txt`、`scripts/samples/expected-tracks.json`、`scripts/New-TestSamples.ps1`
- Modify：
  - `.github/workflows/ci.yml`：构建前生成样片；
  - `E:\watch\CLAUDE.local.md`、`docs/status.md`：仅当用户在对话里给出了片源目录时才改（见步骤 2）；
  - `acceptance.md` 的 A11、A12；本计划 T03 的“结果”行。
- 允许写入：上述文件，以及 `tmp/samples/`、`tmp/samples-check/`
- 禁止写入：`source/`

**Interfaces：**
- Consumes：`Get-Deps.ps1`、`scripts/deps.lock.json` 的 `bin`（T03）
- Produces：`New-TestSamples.ps1`、样片文件、`tracks.json` 和时间规则（见“共享接口”）

**失败与回滚：**
- winget 安装失败时，跳过步骤 1 的判据，步骤 6 两次都用 `-ToolSource deps`，在“结果”行注明“path 来源未验证”。
- 装好后 PATH 里仍找不到工具：先从注册表重载 `Path` 再试（`Machine` 和 `User` 两级拼起来）。mkvtoolnix 的安装程序不加 PATH，脚本会回退到 `$env:ProgramFiles\MKVToolNix\`。
- mkvinfo 的输出格式与步骤 5 的匹配规则不符时，看一次实际输出再改正则，在“结果”行注明。

**结果：** 2026-11-28，PR #4 合并为 `7e2be06`，A11、A12 通过。`mkvinfo --ui-language en --continue` 可看到 Cues 和压缩节点，省略的算法编号按 Matroska 默认值 0（zlib）核对。

### 实施步骤

- [x] **步骤 1：用 winget 安装**

```powershell
winget install --id Gyan.FFmpeg --version 9.1 -e --accept-package-agreements --accept-source-agreements
winget install --id MoritzBunkus.MKVToolNix --version 103.0.0 -e --accept-package-agreements --accept-source-agreements
```

判据：`winget list --id Gyan.FFmpeg` 显示 9.1，`winget list --id MoritzBunkus.MKVToolNix` 显示 103.0。

- [x] **步骤 2：拉分支，登记片源目录**

`git switch -c m0/test-samples`。执行时不为片源目录停下询问：
- 用户已在对话里给出路径：在 `CLAUDE.local.md` 加一行“本机真实片源目录：`<路径>`（只读，M2 实测字幕提取耗时用，不复制进仓库）”，并在 `docs/status.md` 的“未完成”里删去这一项（status.md 随 T05 提交；`CLAUDE.local.md` 不入库）；
- 没有给出：保持原样，M0 收尾汇报时提一句。

- [x] **步骤 3：写 `scripts/samples/dialogue.txt`**

格式：UTF-8，每个非空行是一条字幕，`#` 开头的是注释；行首为 `!` 表示这条也放进强制字幕轨（写入时去掉 `!`）；`|` 表示字幕内换行。

内容：恰好 20 条，全部自写，内容是一段普通的日常对话。其中要有：至少 2 条带换行；至少 3 个缩写（如 don't、I'm、we'll）；短语动词 “give up” 和 “look into” 各出现一次；至少 1 个连字符词；至少 1 个数字；恰好 3 条带 `!`。

- [x] **步骤 4：写 `scripts/samples/expected-tracks.json`**

结构：一个数组，每项为 `{ "file", "streams": [...] }`，`file` 用相对 `OutDir` 的正斜杠路径。每个流的字段按类型固定顺序，缺少的标签写 `null`：
- video：`type`、`codec`；
- audio：`type`、`codec`、`channels`、`language`、`title`；
- subtitle：`type`、`codec`、`language`、`title`、`forced`（布尔）。

每个文件的流：
- `sample.mkv`：video `h264`；audio `ac3` 6 声道 `eng` 标题 `5.1`；audio `flac` 8 声道 `eng` 标题 `7.1`；subtitle `subrip` `eng` 标题 `Full` forced `false`；subtitle `ass` `eng` 标题 `Styled` forced `false`；subtitle `subrip` `eng` 标题 `Forced` forced `true`；subtitle `subrip` `eng` 标题 `Zlib` forced `false`。
- `sample-nocues.mkv`：与 `sample.mkv` 相同。
- `sample.mp4`：video `h264`；audio `aac` 2 声道 `eng` 标题 `null`；subtitle `mov_text` `eng` 标题 `null` forced `false`。
- `external/clip.mp4`：video `h264`；audio `aac` 2 声道 `eng` 标题 `null`。
- `external/clip.srt`：一条 subtitle `subrip`，语言和标题为 `null`，forced `false`。
- `external/clip.ass`：一条 subtitle `ass`，语言和标题为 `null`，forced `false`。

- [x] **步骤 5：写 `scripts/New-TestSamples.ps1`**

**工具解析**：要找的是 `ffmpeg`、`ffprobe`、`mkvmerge`、`mkvinfo`。
- `deps`：只在 `<DepsDir>/<name>/extracted/<bin>/` 里找，`bin` 取自锁定文件；
- `path`：先找 `Get-Command`，mkvtoolnix 的工具再回退到 `$env:ProgramFiles\MKVToolNix\`；
- `auto`：先 `deps`，再 `path`；
- 找不到时报 `<tool> not found; run scripts/Get-Deps.ps1 -Purpose devtool or install with winget`，退出码 1。
- 开头打印工具路径、`ffmpeg -version` 的第一行和 `mkvmerge --version`。

**准备**：检查 `OutDir` 在 `<仓库>/tmp/` 下，删掉并重建，中间文件放 `<OutDir>/work/`，脚本结束时删除。

**生成文字字幕**：由 dialogue.txt 生成 `full.srt`、`forced.srt`、`styled.ass`。
- 时间按“共享接口”的规则；`forced.srt` 里的条目保留原时间，序号从 1 重新数。
- SRT 时间格式为 `HH:MM:SS,mmm`，换行就是普通换行。
- ASS 时间格式为 `H:MM:SS.cc`，换行写 `\N`，第 5 条（i = 4）整句包在 `{\i1}…{\i0}` 里。ASS 头部：
  - `[Script Info]`：`ScriptType: v4.00+`、`PlayResX: 640`、`PlayResY: 360`；
  - `[V4+ Styles]`：标准 `Format:` 行，加一条 `Style: Default,Arial,24,&H00FFFFFF,&H000000FF,&H00000000,&H64000000,0,0,0,0,100,100,0,0,1,2,0,2,20,20,20,1`；
  - `[Events]`：标准 `Format:` 行，每条台词一行 `Dialogue: 0,<开始>,<结束>,Default,,0,0,0,,<文本>`。

**生成视频和音频**：ffmpeg 每次都加 `-y -v error`。
- 视频：`-f lavfi -i testsrc2=size=640x360:rate=24 -t 60 -c:v libx264 -preset veryfast -pix_fmt yuv420p -an`，输出 `video.mp4`。
- 5.1：`-f lavfi -i "aevalsrc=<6 个 0.1*sin(2*PI*f*t) 用 | 连接>:c=5.1:s=48000:d=60" -c:a ac3 -b:a 384k`，输出 `a51.ac3`。
- 7.1：同样用 8 个表达式，`c=7.1`，`-c:a flac`，输出 `a71.flac`。
- 立体声：2 个表达式，`c=stereo`，`-c:a aac -b:a 128k`，输出 `stereo.m4a`。
- 每个声道用不同的频率，取 110 到 880 之间的值。

**封装 mkv**：
- `sample.mkv` 的输入依次为：
  - `video.mp4`；
  - `--language 0:eng --track-name 0:5.1 a51.ac3`；
  - `--language 0:eng --track-name 0:7.1 a71.flac`；
  - `--language 0:eng --track-name 0:Full --compression 0:none --cues 0:all full.srt`；
  - `--language 0:eng --track-name 0:Styled --compression 0:none --cues 0:all styled.ass`；
  - `--language 0:eng --track-name 0:Forced --forced-display-flag 0:yes --compression 0:none --cues 0:all forced.srt`；
  - `--language 0:eng --track-name 0:Zlib --compression 0:zlib --cues 0:all full.srt`。
- `sample-nocues.mkv`：输入相同但不带 `--cues`，并加全局选项 `--no-cues`。

**封装 mp4**：
- `sample.mp4`：`-i video.mp4 -i stereo.m4a -i full.srt -map 0:v -map 1:a -map 2:s -c:v copy -c:a copy -c:s mov_text -metadata:s:a:0 language=eng -metadata:s:s:0 language=eng`。
- `external/clip.mp4`：同上，但去掉字幕输入和字幕映射。
- `external/clip.srt`、`external/clip.ass`：复制 `full.srt` 和 `styled.ass`。

**核对**：
- 对 expected 里的每个文件运行 `ffprobe -v error -show_entries "stream=codec_type,codec_name,channels:stream_tags=language,title:stream_disposition=forced" -of json`，按步骤 4 的字段顺序组成有序对象，写入 `<OutDir>/tracks.json`；
- 把它和 expected 都序列化为 `ConvertTo-Json -Depth 6 -Compress` 后比较字符串，不同就打印两份并以退出码 1 结束；
- `mkvinfo sample.mkv` 输出里匹配 `zlib`（不区分大小写）的行恰好 1 行，且有匹配 `\+ Cues` 的行；`mkvinfo sample-nocues.mkv` 没有匹配 `\+ Cues` 的行。不满足时报具体哪一项，退出码 1。

- [x] **步骤 6：两种工具来源各跑一次**

```powershell
pwsh scripts/New-TestSamples.ps1 -ToolSource path -OutDir tmp/samples-check; "exit=$LASTEXITCODE"
pwsh scripts/New-TestSamples.ps1 -ToolSource deps; "exit=$LASTEXITCODE"
(Get-FileHash tmp/samples-check/tracks.json).Hash -eq (Get-FileHash tmp/samples/tracks.json).Hash
```

判据：两次都输出 `exit=0`，最后一行输出 `True`。

- [x] **步骤 7：CI 生成样片**

在 `ci.yml` 的 `Get runtime deps` 之后、`Build` 之前插入三步，命令步骤的 shell 都是 `pwsh`：
- `actions/cache@v6`：`path` 为 `tmp/deps/ffmpeg` 和 `tmp/deps/mkvtoolnix` 两行，`key: deps-devtool-${{ hashFiles('scripts/deps.lock.json') }}`；
- `Get dev tools`：`./scripts/Get-Deps.ps1 -Purpose devtool`；
- `Generate test samples`：`./scripts/New-TestSamples.ps1 -ToolSource deps`。

- [x] **步骤 8：登记、提交、开 PR、合并**

- 填 `acceptance.md` 的 A11、A12。
- 提交信息为 `test: generate synthetic subtitle and audio samples (T04)`，推送并开 PR。
- 运行 `gh pr checks <号>`，判据：`build-test` 为 `pass`，且该次运行的日志里 `Generate test samples` 一步成功（`gh run view <id> --log` 里该步无错误、退出码 0）。
- 执行“执行授权”第 3 项，把结果写进本任务“结果”行，继续 T05。

## T05：打包试跑与 M0 收尾

**目标与验收：**
- `scripts/Build-Package.ps1 -Version 0.0.1` 生成 `tmp/package/releases/` 下的 `CineGloss.App-win-Setup.exe` 和 `CineGloss.App-win-Portable.zip`；
- 发布目录里的 `CineGloss.exe` 启动 10 秒不退出；
- 本机：安装后程序在 `%LOCALAPPDATA%\CineGloss.App\current\` 下运行；卸载后安装目录和开始菜单快捷方式都没了，`%LOCALAPPDATA%\CineGloss\m0-marker.txt` 仍在；
- PR 上 `build-test` 和 `package` 都是绿灯；合并后手动触发 `package-smoke` 成功；
- 只改文档的提交推到 `main` 时不触发 CI；M0 文档收尾。

**依赖与已知事实：** Velopack 的安装目录、卸载行为和命令行参数见“规格依据”。`workflow_dispatch` 要在默认分支上才能触发，所以 PR 上靠 `pull_request` 的路径过滤来运行。

**阅读入口：** architecture.md 第 4 节（数据目录）、第 6 节“发布流程”“安装位置”；roadmap 2.5 节完成标准；本计划“共享接口”。

**Files：**
- Create：`.config/dotnet-tools.json`；`scripts/Build-Package.ps1`、`scripts/Test-AppStarts.ps1`；`.github/workflows/package-smoke.yml`；`source/CineGloss.App.Windows/Program.cs`。
- Modify：
  - `source/Directory.Packages.props`：加 Velopack 1.2.161；
  - App.Windows csproj：`PackageReference Include="Velopack"`，`DefineConstants` 追加 `DISABLE_XAML_GENERATED_MAIN`；
  - `architecture.md` 第 6 节的标注行；
  - M0 文档：`acceptance.md`、`record.md`、`docs/status.md`、本计划（含 T04 的“结果”行）。
- 允许写入：上述文件，`tmp/package/`；本机安装测试写入的位置见“全局约束”。
- 禁止写入：其余 `source/` 文件。

**Interfaces：**
- Consumes：`Get-Deps.ps1`（T03）；`CineGloss.exe`（T01）
- Produces：`Build-Package.ps1`、`Test-AppStarts.ps1`（见“共享接口”）

**失败与回滚：**
- 本机启动或安装失败属于代码或参数问题，修复后重跑。
- 安装前若已存在 `%LOCALAPPDATA%\CineGloss.App\`，停下（现场与前提不符）。
- 安装后 15 秒内程序没有自动启动：直接运行 `%LOCALAPPDATA%\CineGloss.App\current\CineGloss.exe` 再检查，在“结果”行注明。
- 卸载命令因参数报错退出：改为运行 `& "$env:LOCALAPPDATA\CineGloss.App\Update.exe" --silent uninstall`，在“结果”行注明。
- 卸载后仍有残留：再跑一次卸载命令。仍有残留就删掉 `%LOCALAPPDATA%\CineGloss.App\`、HKCU 卸载注册表里 `DisplayName` 为 `CineGloss` 的项和 `CineGloss.lnk` 快捷方式，在“结果”行注明，A15 记失败。
- CI 启动检查失败而本机通过时，看失败步骤打印的事件日志：
  - 是运行器环境原因（没有桌面会话、图形初始化失败）：给 `Start check` 步骤加 `continue-on-error: true` 和注释说明原因，acceptance 记“CI 启动：未验证（原因）”，PR 写明；
  - 否则按代码问题修复。

**结果：** 未完成

### 实施步骤

- [x] **步骤 1：拉分支，加工具和 Velopack**

`git switch -c m0/packaging-smoke`，再加工具：`dotnet new tool-manifest`，`dotnet tool install vpk --version 1.2.161`。然后在 `Directory.Packages.props` 加 Velopack 1.2.161，在 App.Windows csproj 加 Velopack 引用和 `DISABLE_XAML_GENERATED_MAIN`。

`Program.cs` 写成下面这样，Velopack 必须在任何界面代码之前运行：

```csharp
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace CineGloss.App.Windows;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}
```

- [x] **步骤 2：写两个脚本**

`Test-AppStarts.ps1`：用 `Start-Process -PassThru` 启动程序，`WaitForExit(Seconds*1000)`；提前退出时报 `exited early with code <n>`，退出码 1；没退出时结束该进程，输出 `running after <n> s`，退出码 0。

`Build-Package.ps1`：
1. 检查 `OutDir` 在 `<仓库>/tmp/` 下，然后清空；
2. 运行 `Get-Deps.ps1 -Purpose runtime`；
3. `dotnet publish source/CineGloss.App.Windows -c Release -r win-x64 --self-contained -o <OutDir>/publish`；
4. 核对发布目录里有 `CineGloss.exe` 和 `libmpv-2.dll`；
5. 把 `LICENSE` 和 `THIRD-PARTY-NOTICES.md` 复制进发布目录（`licenses/` 留给 M7）；
6. 运行 `dotnet tool restore`；
7. 运行 `dotnet vpk pack --packId CineGloss.App --packTitle CineGloss --packVersion <Version> --packDir <publish> --mainExe CineGloss.exe --outputDir <OutDir>/releases`；
8. 列出产物。

每条外部命令之后都检查 `$LASTEXITCODE`，非 0 就退出。

- [x] **步骤 3：本机打包并做启动检查**

```powershell
pwsh scripts/Build-Package.ps1 -Version 0.0.1; "exit=$LASTEXITCODE"
pwsh scripts/Test-AppStarts.ps1 -Exe tmp/package/publish/CineGloss.exe; "exit=$LASTEXITCODE"
Test-Path tmp/package/releases/CineGloss.App-win-Setup.exe, tmp/package/releases/CineGloss.App-win-Portable.zip
```

判据：两次都输出 `exit=0`，启动检查输出 `running after 10 s`，最后输出两个 `True`。

- [ ] **步骤 4：本机安装并检查**

1. 记录现状：`$data = "$env:LOCALAPPDATA\CineGloss"; $dataExisted = Test-Path $data`；`Test-Path "$env:LOCALAPPDATA\CineGloss.App"` 必须为 `False`。
2. 运行 `Start-Process tmp/package/releases/CineGloss.App-win-Setup.exe -ArgumentList '--silent' -Wait`。
3. 最多等 15 秒，直到 `Get-Process CineGloss` 出现（没出现按“失败与回滚”处理）。

判据：`Test-Path "$env:LOCALAPPDATA\CineGloss.App\current\CineGloss.exe"` 为 `True`；`(Get-Process CineGloss).MainWindowTitle` 为 `CineGloss`。检查完运行 `Stop-Process -Name CineGloss`。

- [ ] **步骤 5：卸载，确认数据目录保留**

1. 写标记文件：`New-Item -ItemType Directory -Force $data`，再写入 `$data\m0-marker.txt`。
2. 在 `HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\` 下找 `DisplayName` 为 `CineGloss` 的项，取它的 `UninstallString`，拆成程序和参数，在参数后追加 ` --silent`，用 `Start-Process -Wait` 运行。
3. 最多等 30 秒，直到安装目录消失。

判据：`Test-Path "$env:LOCALAPPDATA\CineGloss.App"` 为 `False`；`Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\CineGloss.lnk"` 为 `False`；`Test-Path "$data\m0-marker.txt"` 为 `True`。

之后删除标记文件；如果 `$dataExisted` 为 `False`，再删除 `$data`。

- [x] **步骤 6：写打包工作流 `.github/workflows/package-smoke.yml`**

触发：`workflow_dispatch`；`pull_request`，`paths` 为 `.github/workflows/package-smoke.yml`、`scripts/Build-Package.ps1`、`scripts/Test-AppStarts.ps1`、`.config/dotnet-tools.json`。

公共设置：`concurrency` 分组 `package-smoke-${{ github.ref }}`，取消旧运行；`permissions: contents: read`。

任务 `package`：`runs-on: windows-latest`，`timeout-minutes: 40`。步骤依次为：
1. checkout；
2. setup-dotnet，`global-json-file: global.json`；
3. 与 ci 相同的 runtime 缓存；
4. `Build package`：`./scripts/Build-Package.ps1 -Version 0.0.${{ github.run_number }}`；
5. `Start check`：`./scripts/Test-AppStarts.ps1 -Exe tmp/package/publish/CineGloss.exe`；
6. 只在失败时运行（`if: failure()`）：`Get-WinEvent -LogName Application -MaxEvents 30 | Format-List TimeCreated,ProviderName,Id,Message`；
7. `actions/upload-artifact@v7`：`name: cinegloss-package`，`path: tmp/package/releases`，`retention-days: 7`。

脚本步骤的 shell 都是 `pwsh`。

- [ ] **步骤 7：提交、开 PR、读检查结果**

提交信息为 `ci: add packaging smoke test with Velopack (T05)`。推送后开 PR，然后运行 `gh pr checks <号>`。判据：`build-test` 和 `package` 都是 `pass`。失败时按本任务“失败与回滚”处理。

- [ ] **步骤 8：M0 收尾文档（推送到同一 PR）**

- `architecture.md` 第 6 节的标注行改为：“CI、固定的外部输入和打包试跑已实现（M0）；发布流程、自动更新和便携版去掉更新功能仍是目标规则，尚未实现。”
- `acceptance.md`：除 A07 以外，每行都有结果和日期；A17 记“未验证（无干净系统）”。
- `record.md`：开头写 3～5 行摘要；“执行中的决定和问题”补上执行中与计划字面不同的做法。
- `docs/status.md`：“开发 / 运维”改为 M0 完成，下一步写 M1（播放）的详细计划；“进行中任务”改为“无”；“未完成”的第一项改为 M1 计划。

提交信息为 `docs: close milestone M0`，推送后再读一次 `gh pr checks <号>`，判据：仍全部 `pass`。

- [ ] **步骤 9：合并，手动触发打包工作流**

1. 执行“执行授权”第 3 项；
2. 运行 `gh workflow run package-smoke.yml --ref main`；
3. 运行结束后，运行 `gh run list --workflow package-smoke --branch main --limit 1 --json conclusion --jq '.[0].conclusion'`。

判据：输出 `success`，填 A16 的合并部分（随步骤 10 提交）。

- [ ] **步骤 10：计划记录并验证“只改文档跳过”**

1. 把 T05 的“结果”行写好，“计划状态”改为“已完成（<日期>，最终 SHA <T05 的 squash 短 SHA>）”。
2. 显式暂存本计划和 `acceptance.md`，提交 `docs: record M0 plan results`，直接推送到 `main`（授权第 4 项）。
3. 等约 1 分钟后运行 `gh run list --commit <这次提交的完整 SHA>`。判据：没有任何运行。
4. 把 `acceptance.md` 的 A07 填为通过，依据写这个 SHA。提交 `docs: record docs-only CI skip`，再推送到 `main`。

到此 M0 结束，向用户汇报；用户未提供片源目录时一并提醒。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交。每完成一步勾选。每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；T05 的结果按其步骤 10 直接提交到 `main`。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（`git status`、`git branch -a`、`gh pr list --state all`），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。每个任务在自己的 `m0/*` 分支上提交，PR 合并后回到 `main`。
  - 只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 本计划集与规划改动的文档已在规划时提交到本地 `main`，由 T01 的 `gh repo create --push` 一起推送。
  - 未列入执行授权的 push、发布或部署不执行。
