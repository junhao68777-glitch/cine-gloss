# M0 执行计划 G04：打包试跑与 M0 收尾

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度；任务做完只填写“结果”行。公共约束、执行授权和交接约定见主计划，本文件只补本组需要的事实和步骤。

**目标：** 自包含发布加 `vpk pack` 打出安装包，本机能安装、启动、卸载，卸载后数据目录仍在；CI 启动检查通过；M0 收尾。

**规格：** `E:\watch\docs\roadmap.md` 第 3 节 `m0/packaging-smoke` 行，第 2.5 节完成标准；`E:\watch\docs\architecture\architecture.md` 第 4 节（数据目录）、第 6 节；主计划“规格依据”。

**计划形式：** 执行计划。

**执行方式：** 当前会话串行执行（默认）。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`

**计划组编号：** G04

**所含任务编号：** T05

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G04-packaging-smoke.md`

**创建时间：** 2026-11-27 21:51（UTC+08:00）

**计划状态：** 待执行

## 全局约束

引用主计划“全局约束”“执行授权”“执行交接约定”三节（`E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`）。本组补充：

- 打包脚本只清理自己在 `tmp/` 下的输出目录。参数给出的目录不在 `<仓库>/tmp/` 下时，报错退出。
- CI 结果读取方式同 G02 的“全局约束”。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T05 | 打包脚本、启动检查、打包工作流、Velopack 启动入口；M0 收尾文档 | T04 已合并 | `scripts/`、`.config/`、`.github/workflows/package-smoke.yml`、App.Windows、M0 文档 |

## T05：打包试跑与 M0 收尾

**目标与验收：**
- `scripts/Build-Package.ps1 -Version 0.0.1` 生成 `tmp/package/releases/` 下的 `CineGloss.App-win-Setup.exe` 和 `CineGloss.App-win-Portable.zip`；
- 发布目录里的 `CineGloss.exe` 启动 10 秒不退出；
- 本机：安装后程序在 `%LOCALAPPDATA%\CineGloss.App\current\` 下运行；卸载后安装目录和开始菜单快捷方式都没了，`%LOCALAPPDATA%\CineGloss\m0-marker.txt` 仍在；
- PR 上 `ci` 和 `package-smoke` 都是绿灯；合并后手动触发 `package-smoke` 成功；
- M0 文档收尾。

**依赖与已知事实：**
- Velopack 卸载时删除整个 `%LOCALAPPDATA%\<packId>\`，更新时替换 `current\`（主计划“规格依据”）。
- `workflow_dispatch` 要在默认分支上才能触发，所以 PR 上靠 `pull_request` 的路径过滤来运行。
- 规划时本机没有 `%LOCALAPPDATA%\CineGloss.App\`。

**阅读入口：** architecture.md 第 6 节“发布流程”“安装位置”；主计划“共享接口”。

**Files：**
- Create：
  - `.config/dotnet-tools.json`；
  - `scripts/Build-Package.ps1`、`scripts/Test-AppStarts.ps1`；
  - `.github/workflows/package-smoke.yml`；
  - `source/CineGloss.App.Windows/Program.cs`。
- Modify：
  - `source/Directory.Packages.props`：加 Velopack 1.2.161；
  - App.Windows csproj：`PackageReference Include="Velopack"`，`DefineConstants` 追加 `DISABLE_XAML_GENERATED_MAIN`；
  - `architecture.md` 第 6 节的标注行；
  - M0 文档：`acceptance.md`、`record.md`、`docs/status.md`、本计划集。
- 允许写入：上述文件，`tmp/package/`；本机安装测试写入的位置见主计划“全局约束”。
- 禁止写入：其余 `source/` 文件。

**Interfaces：**
- Consumes：`Get-Deps.ps1`（T03）；`CineGloss.exe`（T01）
- Produces：
  - `Build-Package.ps1 -Version <semver> [-OutDir <path>]`，`OutDir` 默认 `tmp/package`，发布目录为 `<OutDir>/publish/`，包输出到 `<OutDir>/releases/`；
  - `Test-AppStarts.ps1 -Exe <path> [-Seconds 10]`。
  - M7 的发布流程在这两个脚本上扩展。

**失败与回滚：**
- 本机启动或安装失败属于代码或参数问题，修复后重跑。
- 卸载没删干净时，再跑一次卸载命令。仍有残留就删掉 `%LOCALAPPDATA%\CineGloss.App\`、对应的 HKCU 卸载注册表项和开始菜单快捷方式，在“结果”行注明。
- 安装前若已存在 `%LOCALAPPDATA%\CineGloss.App\`，停下（现场与前提不符）。
- CI 启动检查失败而本机通过时，看失败步骤打印的事件日志：
  - 是运行器环境原因（没有桌面会话、图形初始化失败）：给 `Start check` 步骤加 `continue-on-error: true` 和注释说明原因，acceptance 记“CI 启动：未验证（原因）”，PR 写明；
  - 否则按代码问题修复。

**结果：** 未完成

### 实施步骤

- [ ] **步骤 1：拉分支，加工具和 Velopack**

拉分支 `git switch -c m0/packaging-smoke`，再加工具：`dotnet new tool-manifest`，`dotnet tool install vpk --version 1.2.161`。

然后改两个文件：
- 在 `Directory.Packages.props` 加 Velopack 1.2.161；
- 在 App.Windows csproj 加 Velopack 引用和 `DISABLE_XAML_GENERATED_MAIN`。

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

- [ ] **步骤 2：写两个脚本**

`Test-AppStarts.ps1`：
- 用 `Start-Process -PassThru` 启动程序，`WaitForExit(Seconds*1000)`；
- 提前退出：报 `exited early with code <n>`，退出码 1；
- 没退出：结束该进程，输出 `running after <n> s`，退出码 0。

`Build-Package.ps1`：
1. 检查 `OutDir` 在 `tmp/` 下，然后清空；
2. 运行 `Get-Deps.ps1 -Purpose runtime`；
3. `dotnet publish source/CineGloss.App.Windows -c Release -r win-x64 --self-contained -o <OutDir>/publish`；
4. 核对发布目录里有 `CineGloss.exe` 和 `libmpv-2.dll`；
5. 把 `LICENSE` 和 `THIRD-PARTY-NOTICES.md` 复制进发布目录（`licenses/` 留给 M7）；
6. 运行 `dotnet tool restore`；
7. 运行 `dotnet vpk pack --packId CineGloss.App --packTitle CineGloss --packVersion <Version> --packDir <publish> --mainExe CineGloss.exe --outputDir <OutDir>/releases`；
8. 列出产物。

每条外部命令之后都检查 `$LASTEXITCODE`，非 0 就退出。

- [ ] **步骤 3：本机打包并做启动检查**

```powershell
pwsh scripts/Build-Package.ps1 -Version 0.0.1; "exit=$LASTEXITCODE"
pwsh scripts/Test-AppStarts.ps1 -Exe tmp/package/publish/CineGloss.exe; "exit=$LASTEXITCODE"
Test-Path tmp/package/releases/CineGloss.App-win-Setup.exe, tmp/package/releases/CineGloss.App-win-Portable.zip
```

判据：两次都输出 `exit=0`，启动检查输出 `running after 10 s`，最后输出两个 `True`。

- [ ] **步骤 4：本机安装并检查**

1. 记录现状：`$data = "$env:LOCALAPPDATA\CineGloss"; $dataExisted = Test-Path $data`；`Test-Path "$env:LOCALAPPDATA\CineGloss.App"` 必须为 `False`。
2. 运行 `Start-Process tmp/package/releases/CineGloss.App-win-Setup.exe -Wait`。
3. 安装完成后程序会自动启动。最多等 15 秒，直到 `Get-Process CineGloss` 出现。

判据：
- `Test-Path "$env:LOCALAPPDATA\CineGloss.App\current\CineGloss.exe"` 为 `True`；
- `(Get-Process CineGloss).MainWindowTitle` 为 `CineGloss`。

检查完运行 `Stop-Process -Name CineGloss`。

- [ ] **步骤 5：卸载，确认数据目录保留**

1. 写标记文件：`New-Item -ItemType Directory -Force $data`，再写入 `$data\m0-marker.txt`。
2. 找卸载命令：在 `HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\` 下找 `DisplayName` 为 `CineGloss` 的项，取它的 `UninstallString`，拆成程序和参数，用 `Start-Process -Wait` 运行。如果弹出确认框，请用户点确认。
3. 最多等 30 秒，直到安装目录消失。

判据：
- `Test-Path "$env:LOCALAPPDATA\CineGloss.App"` 为 `False`；
- `Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\CineGloss.lnk"` 为 `False`；
- `Test-Path "$data\m0-marker.txt"` 为 `True`。

之后删除标记文件；如果 `$dataExisted` 为 `False`，再删除 `$data`。

- [ ] **步骤 6：写打包工作流 `.github/workflows/package-smoke.yml`**

触发：
- `workflow_dispatch`；
- `pull_request`，`paths` 为 `.github/workflows/package-smoke.yml`、`scripts/Build-Package.ps1`、`scripts/Test-AppStarts.ps1`、`.config/dotnet-tools.json`。

公共设置：
- `concurrency` 分组 `package-smoke-${{ github.ref }}`，取消旧运行；
- `permissions: contents: read`。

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

提交信息为 `build: add packaging smoke test with Velopack (T05)`。推送后开 PR，然后运行 `gh pr checks <号>`。

判据：`build-test` 和 `package` 都是 `pass`。失败时按本任务“失败与回滚”处理。

- [ ] **步骤 8：M0 收尾文档（推送到同一 PR）**

- `architecture.md` 第 6 节的标注行改为：“CI、固定的外部输入和打包试跑已实现（M0）；发布流程、自动更新和便携版去掉更新功能仍是目标规则，尚未实现。”
- `acceptance.md`：除“只改文档跳过”以外，每行都有结果和日期；干净系统安装记“未验证（无干净系统）”。
- `record.md`：开头写 3～5 行摘要。
- `docs/status.md`：
  - “开发 / 运维”改为 M0 完成，下一步写 M1（播放）的详细计划；
  - “进行中任务”改为“无”；
  - “未完成”的第一项改为 M1 计划。

提交信息为 `docs: close milestone M0`。

- [ ] **步骤 9：等待合并，手动触发打包工作流**

停下，等用户说“合并”。之后：
1. 执行授权第 3 项；
2. 运行 `gh workflow run package-smoke.yml --ref main`；
3. 运行结束后，运行 `gh run list --workflow package-smoke --branch main --limit 1 --json conclusion --jq '.[0].conclusion'`。

判据：输出 `success`。

- [ ] **步骤 10：计划记录并验证“只改文档跳过”**

1. 把 T05 的“结果”行和主计划、四份执行计划的“计划状态”改为“已完成（<日期>，最终 SHA <T05 的 squash 短 SHA>）”，主计划“整体结果”写不超过五行。
2. 提交 `docs: record M0 plan results`，直接推送到 `main`（授权第 4 项）。
3. 运行 `gh run list --commit <这次提交的 SHA>`。判据：没有任何运行。
4. 把 `acceptance.md` 的“只改文档跳过”一行填为通过，依据写这个 SHA。提交 `docs: record docs-only CI skip`，再推送到 `main`。

到此 M0 结束，向用户汇报。
