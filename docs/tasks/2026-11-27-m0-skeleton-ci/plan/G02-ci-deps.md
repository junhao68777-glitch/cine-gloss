# M0 执行计划 G02：CI 与锁定的外部输入

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度；任务做完只填写“结果”行。公共约束、执行授权和交接约定见主计划，本文件只补本组需要的事实和步骤。

**目标：** CI 在推送到 `main` 和 PR 时构建并测试，同一分支的旧运行会被取消；外部输入锁定在 `scripts/deps.lock.json`，由 `scripts/Get-Deps.ps1` 下载并校验；构建时把 `libmpv-2.dll` 复制到 App.Windows 输出目录。

**规格：** `E:\watch\docs\roadmap.md` 第 2.2 节，第 3 节 `m0/ci`、`m0/pinned-deps` 两行；`E:\watch\docs\architecture\architecture.md` 第 6 节；主计划“规格依据”的外部输入表。

**计划形式：** 执行计划。

**执行方式：** 当前会话串行执行（默认）。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`

**计划组编号：** G02

**所含任务编号：** T02、T03

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G02-ci-deps.md`

**创建时间：** 2026-11-27 21:51（UTC+08:00）

**计划状态：** 待执行

## 全局约束

引用主计划“全局约束”“执行授权”“执行交接约定”三节（`E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`）。本组补充：

- CI 结果只用 `gh pr checks <号>` 和 `gh run list` 读取。运行未结束时等它结束再读，不写轮询脚本。
- 对 PR 来说，`paths-ignore` 比较的是整个 PR 与基线的差异。所以“只改文档就跳过”在代码 PR 里验证不了，改由 T05 收尾时推送到 `main` 的纯文档提交来验证（见 G04 的 T05 步骤 10）。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T02 | `.github/workflows/ci.yml`，PR 绿灯，旧运行被取消 | T01 已合并 | `.github/workflows/ci.yml`、M0 文档登记 |
| T03 | 锁定文件、下载校验脚本、libmpv 复制，CI 先下载 libmpv | T02 已合并 | `scripts/deps.lock.json`、`scripts/Get-Deps.ps1`、App.Windows csproj、`ci.yml`、文档 |

## T02：CI 工作流

**目标与验收：**
- PR 上 `build-test` 检查为绿灯；
- 同一 PR 连推两次时，第一次运行显示 cancelled；
- 合并后 `main` 上的运行为绿灯。

**依赖与已知事实：** T01 已合并，`main` 有解决方案和依赖方向测试。私有仓库的 Windows 运行器按 2 倍计分钟数。

**阅读入口：** roadmap 2.2 节；主计划“技术栈”里的 action 版本。

**Files：**
- Create：`.github/workflows/ci.yml`
- Modify：`acceptance.md` T02 各行；G01 中 T01 的“结果”行（上一任务留下的改动）
- 允许写入：上述文件
- 禁止写入：`source/`、`scripts/`

**Interfaces：**
- Consumes：`source/CineGloss.slnx`、`global.json`（T01）
- Produces：工作流 `ci`，任务 `build-test`；T03、T04 在它的 `steps` 里、构建步骤之前插入步骤

**失败与回滚：** 工作流语法错误或运行失败时，读 `gh run view <id> --log-failed`，修复后推送到同一分支重跑。是本地代码问题就修代码，不放宽检查。

**结果：** 未完成

### 实施步骤

- [ ] **步骤 1：拉分支** `git switch -c m0/ci`（工作区带着 T01 的“结果”行改动）。

- [ ] **步骤 2：写 `.github/workflows/ci.yml`**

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

- [ ] **步骤 3：提交并开 PR**

提交信息为 `ci: build and test on main and pull requests (T02)`。推送 `m0/ci`，然后用 `gh pr create` 开 PR，PR 描述格式与 G01 步骤 10 相同。

- [ ] **步骤 4：验证取消旧运行**

开 PR 后立刻推送一个空提交：

```powershell
git commit --allow-empty -m "ci: verify run cancellation (T02)"
git push
```

两次运行都结束后，运行：

```powershell
gh run list --branch m0/ci --workflow ci --limit 2 --json conclusion,headSha --jq '.[] | .conclusion + " " + .headSha[0:7]'
```

判据：较早那次为 `cancelled`，较新那次为 `success`。如果较早那次在第二次推送前已经跑完，就再推一个空提交，然后对后两次运行重复检查。

- [ ] **步骤 5：读 PR 检查结果**

运行 `gh pr checks <PR 号>`。判据：`build-test` 为 `pass`。

- [ ] **步骤 6：登记**

`acceptance.md` 填 T02 的“PR 绿灯”和“取消旧运行”两行；“只改文档跳过”一行写“待 T05 收尾验证”。这两处改动提交并推送到同一 PR，提交信息为 `docs: record T02 acceptance`。

- [ ] **步骤 7：等待合并并收尾**

停下，等用户说“合并”。然后执行主计划授权第 3 项（squash 合并、切回 `main`、拉取）。等 `main` 上的运行结束后：

```powershell
gh run list --branch main --workflow ci --limit 1 --json conclusion --jq '.[0].conclusion'
```

判据：输出 `success`。把短 SHA 和结论写进本任务“结果”行，继续 T03。

## T03：锁定外部输入并下载校验

**目标与验收：**
- `pwsh scripts/Get-Deps.ps1` 下载并校验 6 项，退出码 0；再跑一次时全部显示已缓存；
- 改错一个哈希值时，脚本报 `SHA-256 mismatch for <name>`，退出码 1，目标位置不留文件；
- `dotnet build` 后，`libmpv-2.dll` 在 App.Windows 输出目录里，哈希与解压出来的一致；
- 缺少 libmpv 时，构建报错，并提示先运行 `Get-Deps.ps1`；
- CI 绿灯。

**依赖与已知事实：**
- 6 项外部输入的 URL、大小、SHA-256 见主计划“规格依据”表。
- libmpv 压缩包解压后有 `libmpv-2.dll`、`LICENSE.LGPL`、`include/`、`libmpv.dll.a` 和两个 libbluray JAR（规划时查看本机旧副本 `E:\watch\tmp\embed-test\libmpv-lgpl\extracted\` 得知）；只复制 `libmpv-2.dll`。
- PowerShell 7 本机可用，CI 默认 shell 也是 `pwsh`。

**阅读入口：** architecture.md 第 6 节“固定的外部输入”；主计划“共享接口”中锁定文件结构和 `Get-Deps.ps1` 签名。

**Files：**
- Create：`scripts/deps.lock.json`、`scripts/Get-Deps.ps1`
- Modify：
  - `source/CineGloss.App.Windows/CineGloss.App.Windows.csproj`：复制 libmpv，缺失时报错；
  - `.github/workflows/ci.yml`：构建前缓存并下载 runtime 项；
  - `docs/architecture/architecture.md` 第 6 节开头的标注行；
  - `acceptance.md` T03 各行。
- Delete：`scripts/.gitkeep`
- 允许写入：上述文件，以及 `tmp/deps/`、`tmp/deps-test/`
- 禁止写入：其余 `source/` 文件

**Interfaces：**
- Consumes：`RepoRoot`（T01）；工作流 `ci` 的 `build-test`（T02）
- Produces：
  - 锁定文件结构；
  - `Get-Deps.ps1` 签名；
  - libmpv 的位置（均见主计划“共享接口”）；
  - devtool 的 `bin` 值：ffmpeg 为 `ffmpeg-9.1-essentials_build/bin`，mkvtoolnix 为 `mkvtoolnix`（T04 用）。

**失败与回滚：**
- 下载失败（网络）时重跑一次。仍失败就在“结果”行写明是哪一项，继续其余步骤；若失败的是 runtime 项，则停下（现场与前提不符）。
- 下载结果的哈希与锁定值不符时，属于上游变动，停下告诉用户。
- 解压后目录结构与 `bin` 值不符时，按实际目录改 `bin`，在“结果”行注明。

**结果：** 未完成

### 实施步骤

- [ ] **步骤 1：拉分支** `git switch -c m0/pinned-deps`。

- [ ] **步骤 2：写 `scripts/deps.lock.json`**

按主计划“共享接口”的结构，6 项按“规格依据”表的顺序写，`schemaVersion` 为 1。

各项的 `version`：
- libmpv：`v0.42.0`；
- ecdict：`39cfb9672c0906b63569e0453c2e6abfb9ab182a`；
- britfone：`3.0.1@1062be14adc96c358f2087ac5449d72130c7a6f4`；
- cmudict：`74790861f652b15e4ac49015a90074ad62a27690`；
- ffmpeg：`9.1`；
- mkvtoolnix：`103.0`。

`archive`：libmpv、ffmpeg、mkvtoolnix 为 `zip`，其余为 `none`。

`license`：
- libmpv：`LGPL-3.0-or-later`；
- ecdict：`MIT`；
- britfone：`MIT`；
- cmudict：`BSD-2-Clause`；
- ffmpeg：`GPL-3.0-or-later`；
- mkvtoolnix：`GPL-2.0-or-later`。

两项 devtool 的 `bin` 值按上面 Interfaces 填写。

- [ ] **步骤 3：写 `scripts/Get-Deps.ps1`**

参数：
- `[string[]] $Name`；
- `[ValidateSet('runtime','data','devtool')] [string[]] $Purpose`；
- `[string] $LockFile`，默认 `$PSScriptRoot/deps.lock.json`；
- `[string] $OutDir`，默认 `$PSScriptRoot/../tmp/deps`。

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

- [ ] **步骤 4：下载全部，确认缓存和目录结构**

```powershell
pwsh scripts/Get-Deps.ps1; "exit=$LASTEXITCODE"
pwsh scripts/Get-Deps.ps1; "exit=$LASTEXITCODE"
Test-Path tmp/deps/ffmpeg/extracted/ffmpeg-9.1-essentials_build/bin/ffprobe.exe, tmp/deps/mkvtoolnix/extracted/mkvtoolnix/mkvmerge.exe, tmp/deps/libmpv/extracted/libmpv-2.dll
```

判据：
- 第一次 6 行都是 `downloaded`，`exit=0`；
- 第二次 6 行都是 `cached`，`exit=0`；
- 最后输出三个 `True`。

- [ ] **步骤 5：确认改错哈希时中止**

```powershell
New-Item -ItemType Directory -Force tmp/deps-test | Out-Null
$lock = Get-Content scripts/deps.lock.json -Raw | ConvertFrom-Json
($lock.deps | Where-Object name -eq 'britfone').sha256 = '0' * 64
$lock | ConvertTo-Json -Depth 5 | Set-Content tmp/deps-test/lock.json
pwsh scripts/Get-Deps.ps1 -Name britfone -LockFile tmp/deps-test/lock.json -OutDir tmp/deps-test/out; "exit=$LASTEXITCODE"
Test-Path tmp/deps-test/out/britfone/britfone.main.3.0.1.csv, tmp/deps-test/out/britfone/britfone.main.3.0.1.csv.part
pwsh scripts/Get-Deps.ps1 -Name nosuch; "exit=$LASTEXITCODE"
```

判据：
- 第一次运行的错误输出含 `SHA-256 mismatch for britfone`，并输出 `exit=1`；
- 接着输出两个 `False`；
- 最后一次运行的错误输出含 `Unknown dependency: nosuch`，并输出 `exit=1`。

- [ ] **步骤 6：App.Windows 复制 libmpv**

在 csproj 里加两处：
- 一个 `None` 项：`Include="$(RepoRoot)tmp\deps\libmpv\extracted\libmpv-2.dll"`，`Link="libmpv-2.dll"`，`CopyToOutputDirectory` 和 `CopyToPublishDirectory` 都为 `PreserveNewest`，`Visible="false"`；
- 一个目标 `CheckLibmpv`：`BeforeTargets="PrepareForBuild"`，条件为上述文件不存在，内容是 `<Error Text="libmpv-2.dll not found. Run: pwsh scripts/Get-Deps.ps1 -Purpose runtime" />`。

- [ ] **步骤 7：确认复制和缺失报错**

```powershell
dotnet build source/CineGloss.slnx
$out = 'source/CineGloss.App.Windows/bin/Debug/net10.0-windows10.0.19041.0/win-x64/libmpv-2.dll'
(Get-FileHash $out).Hash -eq (Get-FileHash tmp/deps/libmpv/extracted/libmpv-2.dll).Hash
Rename-Item tmp/deps/libmpv/extracted tmp/deps/libmpv/extracted-off
dotnet build source/CineGloss.App.Windows; "exit=$LASTEXITCODE"
Rename-Item tmp/deps/libmpv/extracted-off tmp/deps/libmpv/extracted
```

判据：
- 第一次构建 0 警告、0 错误；
- 哈希比较输出 `True`；
- 第二次构建失败，输出含 `libmpv-2.dll not found`，`exit` 不为 0；
- 改回目录名后，`Test-Path tmp/deps/libmpv/extracted/libmpv-2.dll` 为 `True`。

- [ ] **步骤 8：CI 先下载 runtime 项**

在 `ci.yml` 的 `setup-dotnet` 之后、`Build` 之前插入两步：
- `actions/cache@v6`：`path: tmp/deps/libmpv`，`key: deps-runtime-${{ hashFiles('scripts/deps.lock.json') }}`；
- `name: Get runtime deps`：`run: ./scripts/Get-Deps.ps1 -Purpose runtime`，`shell: pwsh`。

- [ ] **步骤 9：同步文档**

- `architecture.md` 第 6 节开头的标注行改为：“CI 与固定的外部输入已实现（M0）；打包、发布流程和自动更新仍是目标规则，尚未实现。”
- 删除 `scripts/.gitkeep`。
- `acceptance.md` 填 T03 各行。

- [ ] **步骤 10：自审、提交、开 PR**

提交信息为 `feat: pin external inputs and fetch libmpv for builds (T03)`。PR 描述的“未验证”一栏写：data 项只在本机下载，CI 不下载。然后运行 `gh pr checks <PR 号>`，判据：`build-test` 为 `pass`。

- [ ] **步骤 11：等待合并并收尾**

停下，等用户说“合并”。然后执行授权第 3 项，把短 SHA 和结论写进本任务“结果”行，继续 G03 的 T04。
