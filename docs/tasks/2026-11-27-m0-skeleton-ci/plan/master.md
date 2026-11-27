# M0 骨架与 CI 实施计划（主计划）

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交、PR 和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，“执行授权”节列出的操作视为已授权（“需当时确认”的除外），执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 建好 GitHub 私有仓库 `cine-gloss`、`CineGloss.slnx` 与 5 个项目、依赖方向测试、CI、锁定的外部输入、合成测试样片和打包试跑；M0 结束时 CI 绿灯，能打出能安装、启动、卸载的空壳安装包。

**架构：** 源码在 `source/`，依赖方向 `App.Windows → Presentation → Core`、`App.Windows → Infrastructure → Core`，由 `CineGloss.Core.Tests` 里解析 csproj 的测试守住。外部二进制和数据不入库，只在 `scripts/deps.lock.json` 记 URL、大小和 SHA-256，由 `scripts/Get-Deps.ps1` 下载到 `tmp/deps/` 并校验。样片由 `scripts/New-TestSamples.ps1` 用自写台词生成到 `tmp/samples/`。打包由 `scripts/Build-Package.ps1` 完成：自包含发布后执行 `vpk pack`。

**技术栈：** .NET SDK 10.0.404（本机已装）；WinUI 3：`Microsoft.WindowsAppSDK` 1.8.260921001，非打包、自包含；测试：`xunit.v3` 4.0.3，经 Microsoft Testing Platform 运行；打包：`Velopack` 与 `vpk` 1.2.161；脚本：PowerShell 7；CI：GitHub Actions `windows-latest`，`actions/checkout@v7`、`actions/setup-dotnet@v6`、`actions/cache@v6`、`actions/upload-artifact@v7`。

**规格：**
- [docs/roadmap.md](../../../roadmap.md)：第 2 节（开发流程），第 3 节“M0 骨架与 CI”表；
- [docs/architecture/architecture.md](../../../architecture/architecture.md)：第 1 节（技术栈）、第 2 节（解决方案结构与依赖方向）、第 6 节（构建、打包与发布）、第 7 节（测试策略）、第 8 节（第三方组件）；
- 本计划“规格依据”节：规划时核实、规格里没有写的数值。

**计划形式：** 主计划。按项目规则单份文档不超过 20KB，所以拆成四份执行计划；任务之间有先后依赖，按顺序执行。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`

**创建时间：** 2026-11-27 21:51（UTC+08:00，Singapore Standard Time）

**计划状态：** 待执行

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
- **workflow_dispatch**：工作流文件要先在默认分支上才能手动触发。所以打包工作流同时在改到打包相关文件的 PR 上运行，T05 的 PR 里就能验证。
- **本机现状**：没有 git remote；`gh` 已登录 `junhao68777-glitch`，权限含 `repo`、`workflow`；没有同名仓库；没有 ffmpeg、mkvtoolnix、vpk；`source/`、`scripts/` 只有 `.gitkeep`；`git config core.autocrlf` 为 `true`。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档用中文。
- 流程（roadmap 2.1）：
  - 每个任务一个分支 `m0/<名称>` 和一个 PR，分支从最新的 `main` 拉出；
  - 提交信息带类型前缀，末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`；
  - 开 PR 前先自审 diff；
  - 用户说“合并”后才执行 `gh pr merge <号> --squash --delete-branch`。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- 仓库里不放密钥、个人数据、影视字幕原文（C-02）；样片台词全部自写。外部二进制和数据只放 `tmp/`，不入库。
- C# 代码：可空引用开启，警告视为错误。确实要压制的警告只在对应项目用 `NoWarn` 列出编号，并在旁边注释原因。代码里引用 WinRT 的 `Windows.*` 命名空间时，用文件顶部的 `using` 或 `global::Windows.`，因为 `CineGloss.App.Windows` 命名空间里的 `Windows` 会解析到自身。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/`、`.github/`、`.config/`、`global.json`、`.gitignore`、`.editorconfig`、本计划集文件夹、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture.md`、`E:\watch\CLAUDE.local.md`，以及 `E:\watch\tmp\` 下的临时目录；T05 的本机安装测试还会写入 `%LOCALAPPDATA%\CineGloss.App\`、`%LOCALAPPDATA%\CineGloss\m0-marker.txt`。
- 禁止：读取或复制 `E:\电影翻译` 的 `private/`、`data/`；改动用户已有的、与本计划无关的文件；`source/`、`scripts/` 的 `.gitkeep` 在放进真实文件后删除。
- 外部操作：见“执行授权”节；未列入的 push、发布、部署均未授权。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。验证只使用各任务列出的命令与判据，执行和自审时不另加仿真、测试框架或额外检查；计划外的发现记为建议交用户。缺设备或缺环境的项记为“未验证”，不记为通过。

## 执行授权

用户要求“按计划执行”即授权本节操作。标“需当时确认”的，按 roadmap 2.6 在执行那一步之前单独问用户，用户同意后再做。

- 允许的操作：
  1. 需当时确认：`gh repo create cine-gloss --private --source E:\watch --remote origin --push`（T01）。
  2. 推送 `m0/*` 分支，用 `gh pr create` 开 PR，在 PR 分支上推送提交以验证 CI（T01～T05）。
  3. 用户在对话里说“合并”后，执行 `gh pr merge <号> --squash --delete-branch`，再执行 `git switch main` 和 `git pull --ff-only`（每个任务）。
  4. 最后一个 PR 合并后，把计划记录（T05 的“结果”行、“计划状态”“整体结果”）和 `acceptance.md` 的“只改文档跳过”一行，作为两个只改文档的提交直接推送到 `main`，不再开 PR（G04 T05 步骤 10）。
  5. 用 `Get-Deps.ps1` 从“规格依据”表的 URL 下载文件到 `E:\watch\tmp\deps\`（T03、T04、T05，CI 同样下载）。
  6. 需当时确认：`winget install --id Gyan.FFmpeg --version 9.1 -e` 和 `winget install --id MoritzBunkus.MKVToolNix --version 103.0.0 -e`（T04）。
  7. `dotnet new tool-manifest`、`dotnet tool install vpk --version 1.2.161`（写入本仓库的工具清单）和 `dotnet tool restore`（T05）。
  8. 在本机运行打出的 `CineGloss.App-win-Setup.exe` 安装到当前用户，启动、检查后用注册表里的卸载命令卸载（T05）。
  9. 用 `gh workflow run` 手动触发 `package-smoke.yml`（T05 合并后）。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案；
  4. 项目流程规定的等待：标“需当时确认”的操作执行前；每个 PR 开好后等用户说“合并”。用户说“合并”就视为可以继续下一个任务，不再另问。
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
| `source/Directory.Build.props`、`source/Directory.Packages.props` | 公共编译属性与 `RepoRoot`；集中锁定 NuGet 版本 | T01（T05 加 Velopack） |
| `source/CineGloss.{Core,Infrastructure,Presentation,DictBuilder}/*.csproj` | 四个 net10.0 项目（DictBuilder 为控制台） | T01 |
| `source/CineGloss.App.Windows/` | WinUI 3 空窗口；T03 复制 libmpv；T05 加 `Program.cs` 和 Velopack | T01、T03、T05 |
| `source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs` | 依赖方向测试 | T01 |
| `.github/workflows/ci.yml` | 构建与测试；T03 加 libmpv 下载；T04 加样片生成 | T02、T03、T04 |
| `scripts/deps.lock.json`、`scripts/Get-Deps.ps1` | 锁定外部输入；下载与校验 | T03 |
| `scripts/samples/dialogue.txt`、`scripts/samples/expected-tracks.json`、`scripts/New-TestSamples.ps1` | 自写台词；期望轨道清单；生成样片 | T04 |
| `.config/dotnet-tools.json`、`scripts/Build-Package.ps1`、`scripts/Test-AppStarts.ps1`、`.github/workflows/package-smoke.yml` | vpk 工具版本；发布加打包；启动检查；打包工作流 | T05 |
| `docs/tasks/2026-11-27-m0-skeleton-ci/acceptance.md`、`record.md` | 里程碑验收结果；过程决定 | 各任务登记，T05 收尾 |
| `docs/status.md`、`docs/architecture/architecture.md` | 阶段状态；删去已实现部分的“目标规则，尚未实现” | T01、T05 |

## 子计划索引与依赖

| 计划组 | 执行主体 | 执行计划绝对路径 | 任务编号 | 交付与验收 | 前置依赖／放行批次 | 写入边界 | 组审核与合并状态 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| G01 | 当前会话（串行） | `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G01-solution-skeleton.md` | T01 | 远程仓库；解决方案能构建和测试；依赖方向测试能拦住反向引用 | 无；第 1 批 | 根配置文件、`source/` | 待执行 |
| G02 | 当前会话（串行） | `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G02-ci-deps.md` | T02、T03 | CI 绿灯、取消、跳过文档；锁定文件和校验 | T01 合并后；第 2 批 | `.github/workflows/ci.yml`、`scripts/deps.lock.json`、`scripts/Get-Deps.ps1`、App.Windows csproj | 待执行 |
| G03 | 当前会话（串行） | `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G03-test-samples.md` | T04 | 样片轨道清单一致，CI 也生成 | T03 合并后；第 3 批 | `scripts/samples/`、`scripts/New-TestSamples.ps1`、`ci.yml`、`CLAUDE.local.md` | 待执行 |
| G04 | 当前会话（串行） | `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G04-packaging-smoke.md` | T05 | 安装包能装、启、卸，数据目录保留；CI 启动检查；M0 收尾 | T04 合并后；第 4 批 | `scripts/`、`.config/`、`.github/workflows/package-smoke.yml`、App.Windows、M0 文档 | 待执行 |

任务顺序：T01 → T02 → T03 → T04 → T05。每个任务的 PR 合并后才开始下一个。

### 共享接口

- `RepoRoot`（T01 定义于 `source/Directory.Build.props`）：`$([MSBuild]::NormalizeDirectory('$(MSBuildThisFileDirectory)', '..'))`，即带结尾反斜杠的 `E:\watch\`；T03 用它找 `tmp\deps\`。
- `scripts/deps.lock.json` 的结构（T03 定义，T04、T05 和 CI 使用）：`{ "schemaVersion": 1, "deps": [ { "name", "version", "purpose": "runtime"|"data"|"devtool", "url", "size", "sha256", "archive": "zip"|"none", "bin"?, "license" } ] }`。`bin` 是工具在解压目录里的相对目录，只有 devtool 有。
- `scripts/Get-Deps.ps1 [-Name <string[]>] [-Purpose <string[]>] [-LockFile <path>] [-OutDir <path>]`（T03）：文件下载到 `<OutDir>\<name>\<url 的文件名>`，zip 解压到 `<OutDir>\<name>\extracted\`；校验失败时退出码为 1。
- libmpv 的位置：`$(RepoRoot)tmp\deps\libmpv\extracted\libmpv-2.dll`（T03）。
- 主程序：`CineGloss.exe`（T01 设 `AssemblyName`），Velopack packId 为 `CineGloss.App`（T05）。

## 执行交接约定

### 串行执行（默认）

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。只在“执行授权”节列出的情况停下：需当时确认的操作、等待“合并”、以及三类异常。停下时说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把本文件和各执行计划的“计划状态”改为“执行中”，并在 `docs/status.md` 的“进行中任务”写明 M0 正在执行，这些改动随 T01 的 PR 提交。每完成一步勾选。每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交。T05 合并后按授权第 4 项单独提交计划记录。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（`git status`、`git branch -a`、`gh pr list`），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。本计划集与本次规划改动的文档已在规划时提交到本地 `main`，由 T01 的 `gh repo create --push` 一起推送。

## 整体结果

未完成。
