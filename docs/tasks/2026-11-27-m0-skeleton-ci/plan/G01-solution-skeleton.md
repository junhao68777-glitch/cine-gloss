# M0 执行计划 G01：仓库与解决方案骨架

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度；任务做完只填写“结果”行。公共约束、执行授权和交接约定见主计划，本文件只补本组需要的事实和步骤。

**目标：** 建私有仓库并推送 `main`；建 `CineGloss.slnx`、5 个项目和 `CineGloss.Core.Tests`；App.Windows 显示标题为 CineGloss 的空窗口；依赖方向测试能拦住反向引用。

**规格：** `E:\watch\docs\roadmap.md` 第 3 节 `m0/solution-skeleton` 行；`E:\watch\docs\architecture\architecture.md` 第 1、2 节；主计划“规格依据”节。

**计划形式：** 执行计划。

**执行方式：** 当前会话串行执行（默认）。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`

**计划组编号：** G01

**所含任务编号：** T01

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G01-solution-skeleton.md`

**创建时间：** 2026-11-27 21:51（UTC+08:00）

**计划状态：** 待执行

## 全局约束

引用主计划“全局约束”“执行授权”“执行交接约定”三节（`E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`）。本组补充：

- 本组只写主计划“文件职责”表里归 T01 的文件，以及 `docs/status.md`、`docs/architecture/architecture.md` 第 2 节开头那一行、本计划集的状态行和 `acceptance.md`。
- M0 不加 CommunityToolkit.Mvvm、DependencyInjection、CsWin32，等第一次用到时再加。不写任何占位类型。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 私有远程仓库；可构建、可测试的解决方案骨架；依赖方向测试 | 无 | 根配置文件、`source/`、M0 文档状态行 |

## T01：仓库与解决方案骨架

**目标与验收：**
- `origin` 指向私有仓库 `junhao68777-glitch/cine-gloss`，`main` 已推送；
- 在 `E:\watch` 运行 `dotnet build source/CineGloss.slnx` 时 0 警告、0 错误；
- `dotnet test --solution source/CineGloss.slnx` 全部通过；
- `CineGloss.exe` 启动 10 秒不退出，窗口标题为 `CineGloss`；
- 给 Presentation 临时加一条到 Infrastructure 的引用时，依赖方向测试失败，并点名这条引用；
- PR 已开，用户说“合并”后已合并。

**依赖与已知事实：**
- 本机 .NET SDK 只有 10.0.404，没有 WinUI 项目模板，所以项目文件手写；没有 Visual Studio。
- `gh` 已登录，没有同名仓库；本地 `main` 已包含本计划集，工作区干净。

**阅读入口：**
- architecture.md 第 2 节：目录树和依赖方向规则；
- 主计划“共享接口”：`RepoRoot`、`CineGloss.exe`。

**Files：**
- Create：
  - 根目录：`global.json`、`.editorconfig`；
  - `source/` 根：`CineGloss.slnx`、`Directory.Build.props`、`Directory.Packages.props`；
  - 四个 net10.0 项目：`source/CineGloss.Core/CineGloss.Core.csproj`、`source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj`、`source/CineGloss.Presentation/CineGloss.Presentation.csproj`、`source/CineGloss.DictBuilder/CineGloss.DictBuilder.csproj` 和 `Program.cs`；
  - App.Windows：`source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`、`app.manifest`、`App.xaml`、`App.xaml.cs`、`MainWindow.xaml`、`MainWindow.xaml.cs`；
  - 测试：`source/tests/Directory.Build.props`、`source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj`、`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`。
- Modify：
  - `.gitignore`：把“# 构建产物（技术选型后补充）”一行换成构建产物规则；
  - `docs/architecture/architecture.md`：第 2 节开头的标注行；
  - `docs/status.md`；
  - 本计划集各文件的“计划状态”；
  - `docs/tasks/2026-11-27-m0-skeleton-ci/acceptance.md`：T01 各行。
- Delete：`source/.gitkeep`。
- Test：`source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`。
- 禁止写入：`scripts/`、`.github/`，以及上面没有列出的其他文档。

**Interfaces：**
- Consumes：不适用。
- Produces：
  - `RepoRoot` MSBuild 属性；
  - 解决方案路径 `source/CineGloss.slnx`；
  - 主程序名 `CineGloss.exe`；
  - App.Windows 输出目录：`source/CineGloss.App.Windows/bin/<Configuration>/net10.0-windows10.0.19041.0/win-x64/`。

**失败与回滚：**
- `gh repo create` 建好了仓库但推送失败时，重跑 `git push -u origin main`。
- 仓库可见性不是 PRIVATE 时，执行 `gh repo edit junhao68777-glitch/cine-gloss --visibility private --accept-visibility-change-consequences`，再核对。
- 构建失败或测试失败属于本地代码问题，修复后重跑本任务检查。
- 若还原时报缺 `Microsoft.Windows.SDK.BuildTools` 的版本，按 `Microsoft.WindowsAppSDK` 1.8.260921001 的 nuspec 依赖写的版本补一条 `PackageVersion`。
- 若解决方案级构建因平台映射报错（x64 与 Any CPU），在 `CineGloss.slnx` 里给 App.Windows 加 `<Platform Project="x64" />`。

**结果：** 未完成

### 实施步骤

- [ ] **步骤 1：确认后建远程仓库**

先核对 `git status --short` 为空，`git ls-files` 里没有 `CLAUDE.local.md` 和 `tmp/`。然后问用户：“现在建私有仓库 `cine-gloss` 并推送 `main`，可以吗？”用户同意后运行：

```powershell
gh repo create cine-gloss --private --source E:\watch --remote origin --push
gh repo view junhao68777-glitch/cine-gloss --json visibility,defaultBranchRef --jq '.visibility + " " + .defaultBranchRef.name'
```

判据：输出 `PRIVATE main`。

- [ ] **步骤 2：拉分支，写根配置**

`git switch -c m0/solution-skeleton`。然后写以下文件：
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

- [ ] **步骤 3：写公共 MSBuild 文件和测试项目**

- `source/Directory.Build.props`：
  - `RepoRoot` 按主计划“共享接口”定义；
  - `LangVersion` 为 `latest`；
  - `Nullable`、`ImplicitUsings` 为 `enable`；
  - `TreatWarningsAsErrors` 为 `true`。
- `source/Directory.Packages.props`：
  - `ManagePackageVersionsCentrally` 为 `true`；
  - `PackageVersion` 只有两条：`Microsoft.WindowsAppSDK` 1.8.260921001、`xunit.v3` 4.0.3。
- `source/tests/Directory.Build.props`：
  - 先用 `$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))` 导入上级同名文件；
  - 再设 `OutputType` 为 `Exe`、`IsPackable` 为 `false`；
  - 加全局 `<Using Include="Xunit" />`。
- `source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj`：
  - `TargetFramework` 为 `net10.0`；
  - `PackageReference Include="xunit.v3"`；
  - 引用 `..\..\CineGloss.Core\CineGloss.Core.csproj`。
- `source/CineGloss.Core/CineGloss.Core.csproj`：`Microsoft.NET.Sdk`，`TargetFramework` 为 `net10.0`，不加任何文件。
- 建解决方案：先运行 `dotnet new sln -n CineGloss --format slnx -o source`，再用 `dotnet sln source/CineGloss.slnx add` 加入这两个项目。测试项目放在解决方案文件夹 `tests` 下。

- [ ] **步骤 4：写依赖方向测试**

文件 `source/tests/CineGloss.Core.Tests/ProjectDependencyTests.cs`，命名空间 `CineGloss.Core.Tests`，类 `ProjectDependencyTests`。

查找方式：从 `AppContext.BaseDirectory` 逐级向上找，找到含 `CineGloss.slnx` 的目录即为 `source/`；只读 `source/*/*.csproj`（第一层目录，不含 `tests/`），用 `System.Xml.Linq` 解析：
- `ProjectReference/@Include`：取文件名，不含扩展名；
- `PackageReference/@Include`；
- `TargetFramework`；
- 是否有值为 `true` 的 `UseWinUI`、`UseWPF`、`UseWindowsForms`。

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
- `Portable_projects_target_plain_net10(string project)`：`[Theory]`，数据为 Core、Infrastructure、Presentation、DictBuilder 四个项目。`TargetFramework` 必须等于 `net10.0`，且三个 `Use*` 都不为 `true`。

- [ ] **步骤 5：运行测试，确认因项目缺失而失败**

```powershell
dotnet test --project source/tests/CineGloss.Core.Tests
```

预期：`Every_source_project_has_a_rule` 失败，缺 Infrastructure、Presentation、DictBuilder、App.Windows 四项。如果失败原因是还原、SDK 或测试平台配置，那是环境问题，先修好再重跑，不能算目标失败。

- [ ] **步骤 6：建其余 4 个项目，加入解决方案**

- Infrastructure、Presentation：与 Core 相同，引用 `..\CineGloss.Core\CineGloss.Core.csproj`。
- DictBuilder：
  - `OutputType` 为 `Exe`，`TargetFramework` 为 `net10.0`，不引用其他项目；
  - `Program.cs` 用顶级语句：先 `Console.Error.WriteLine("dict.db generation is not implemented yet (M3).");`，再 `return 1;`。
- App.Windows 的 csproj：
  - 属性：`OutputType` 为 `WinExe`，`TargetFramework` 为 `net10.0-windows10.0.19041.0`，`TargetPlatformMinVersion` 为 `10.0.17763.0`；
  - 名称：`RootNamespace` 为 `CineGloss.App.Windows`，`AssemblyName` 为 `CineGloss`，`ApplicationManifest` 为 `app.manifest`；
  - 平台：`Platforms` 为 `x64`，`RuntimeIdentifier` 为 `win-x64`，`AppendPlatformToOutputPath` 为 `false`（输出目录不带 `x64` 一级，与“Interfaces”里的路径一致）；
  - WinUI 与打包：`UseWinUI`、`EnableMsixTooling`、`WindowsAppSDKSelfContained`、`SelfContained` 都为 `true`，`WindowsPackageType` 为 `None`；
  - 引用：`PackageReference Include="Microsoft.WindowsAppSDK"`，以及 Presentation、Infrastructure 两个项目。
- App.Windows 的文件：
  - `app.manifest`：`dpiAwareness` 为 `PerMonitorV2`，`supportedOS` 为 Windows 10/11 的 GUID `{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}`；
  - `App.xaml`：合并 `XamlControlsResources`；
  - `App.xaml.cs`：在 `OnLaunched` 里新建 `MainWindow` 并调用 `Activate()`，窗口实例存进私有字段；
  - `MainWindow.xaml`：`Title="CineGloss"`，内容只有一个空 `Grid`。
- 用 `dotnet sln source/CineGloss.slnx add` 加入这 4 个项目。删除 `source/.gitkeep`。

- [ ] **步骤 7：构建、测试、启动**

```powershell
dotnet build source/CineGloss.slnx
dotnet test --solution source/CineGloss.slnx
$exe = 'source/CineGloss.App.Windows/bin/Debug/net10.0-windows10.0.19041.0/win-x64/CineGloss.exe'
$p = Start-Process $exe -PassThru; $exited = $p.WaitForExit(10000); $p.Refresh(); "$exited|$($p.MainWindowTitle)"; if (-not $exited) { Stop-Process -Id $p.Id }
```

判据：
- 构建输出 `0 个警告`、`0 个错误`（英文环境为 `0 Warning(s)`、`0 Error(s)`）；
- 测试全部通过，0 失败；
- 最后一行为 `False|CineGloss`。

- [ ] **步骤 8：确认依赖方向测试能拦住反向引用**

给 `source/CineGloss.Presentation/CineGloss.Presentation.csproj` 临时加 `<ProjectReference Include="..\CineGloss.Infrastructure\CineGloss.Infrastructure.csproj" />`，然后运行步骤 5 的命令。

预期：`Project_references_stay_within_allowed_set` 失败，输出里含 `CineGloss.Presentation -> CineGloss.Infrastructure`。

删掉这一行后重跑，判据：全部通过。

- [ ] **步骤 9：同步文档**

- `docs/architecture/architecture.md` 第 2 节开头的“目标规则，尚未实现。”改为：“项目划分和依赖方向已实现（M0）；2.0～2.2 的类型和接口仍是目标规则，尚未实现。”
- `docs/status.md`：
  - “开发 / 运维”一行改为：M0 执行中，计划见 `tasks/2026-11-27-m0-skeleton-ci/plan/master.md`；
  - “进行中任务”写同一个目录；
  - “未完成”里“M0：按计划执行”一项删去，“进行中任务”那一行去掉“尚未执行”。
- 把主计划和四份执行计划的“计划状态”改为“执行中”。
- `acceptance.md` 的 T01 各行填结果和日期。

- [ ] **步骤 10：自审、提交、开 PR**

自审 `git diff main`，只对照本任务的目标、验收和写入边界。然后显式暂存本任务的文件，提交信息为 `feat: add solution skeleton and dependency rules (T01)`，末尾加主计划“全局约束”里的 Co-Authored-By 行。

```powershell
git push -u origin m0/solution-skeleton
gh pr create --base main --head m0/solution-skeleton --title "feat: add solution skeleton and dependency rules" --body-file tmp/pr-body.md
```

`tmp/pr-body.md` 写：
- 做了什么：对应 roadmap `m0/solution-skeleton`、T01；
- 实际验证：步骤 7、8 的结论；
- 未验证：此时还没有 CI，CI 结果由 T02 验证；
- 末尾的 Claude Code 行。

- [ ] **步骤 11：等待合并并收尾**

停下，告诉用户 PR 链接，等用户说“合并”。之后运行：

```powershell
gh pr merge <PR 号> --squash --delete-branch
git switch main
git pull --ff-only
git log -1 --format=%h
```

把短 SHA 和验证结论写进本任务“结果”行。这次计划更新留在工作区，随 T02 的 PR 提交。然后开始 T02。
