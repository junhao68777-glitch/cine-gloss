# G04 工程调研执行计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度，完成一步即勾选；每个任务做完只填写其“结果”行。用户显式启用 `pi-plan-execution` 后，主计划“执行授权”节的操作视为已授权，从 T10 连续做到 T12，不中途询问。

**目标：** 写出 T10～T12 三份调研结论文件：本地存储与密钥、安装包与自动发布、许可证矩阵。

**架构：** 只做调研，不写产品代码。已定 C# + WinUI 3（非打包、自包含，`WindowsPackageType=None`、`WindowsAppSDKSelfContained=true`，已用 `dotnet build` 在本机编译通过，不需要 Visual Studio）+ libmpv v0.42.0（官方 Windows 构建分 GPL 版和 LGPL 版）。

**技术栈：** .NET 10（SDK 10.0.404）、Windows App SDK 1.8.260921001、Vortice.Direct3D11 / Vortice.DXGI 3.8.3、libmpv v0.42.0。

**规格：** `E:\watch\docs\requirements.md`（需求 ID 见各任务；第 6 节的约束 C-01～C-06；NFR-05）；主计划“## 规格依据”：`E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`。

**计划形式：** 执行计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`

**计划组编号：** G04

**所含任务编号：** T10、T11、T12

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G04-engineering.md`

**创建时间：** 2026-11-27 12:50（UTC+8）

**计划状态：** 待审核

## 全局约束

- 公共约束：遵守主计划的“## 全局约束”和“## 执行授权”。要点如下：
  - 中文写作，每份文件不超过 20480 字节；关键事实附出处，推理标“（推断）”；只给推荐，不替用户决定。
  - 不调用需要 Key 的接口；`gh` 只用只读命令。
  - 规格文件按原项目绝对路径读取。
- 结论文件格式和统一检查命令：见主计划“### 共享接口”。必须依次包含这些标题：`# T0x …`、`用途：`、`更新：`、`## 结论`、`## 选项与取舍`、`## 需求对照`、`## 许可证与条款`、`## 待用户决定`、`## 未核实`、`## 来源`。
- 本组允许写入：`docs/tasks/2026-11-27-tech-selection/research/T10-storage-secrets.md`、`T11-packaging-ci.md`、`T12-licenses.md`；`E:\watch\tmp\research\G04\`；本文件的复选框、“结果”行和“计划状态”。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T10 | 本地存储与密钥存放结论 | 无 | `research/T10-storage-secrets.md` |
| T11 | 安装包、自动发布与名称冲突结论 | 无（同组按顺序完成） | `research/T11-packaging-ci.md` |
| T12 | 许可证矩阵与项目许可证推荐 | T10、T11（同组按顺序完成，纳入两者推荐的依赖） | `research/T12-licenses.md` |

## T10：本地存储与密钥存放

**目标与验收：** 推荐以下几项：
- 媒体库、观看历史、断点、翻译缓存、对照表的本地存储方案和数据目录；
- 翻译缓存键的组成（TRN-07）；
- 文件移动后历史记录的处理（PLY-10）；
- WinUI 3 非打包应用存放 API Key 的方式（TRN-02）。

文件通过统一检查，`links` ≥ 5。

**依赖与已知事实：** 缓存长期保留，不自动清理；可以按视频删除缓存（TRN-15）。删除某集缓存时，会询问是否连同该剧的对照表一起删除（产品设计）。所有 Key（AI、TMDB、搜索服务）都不得出现在配置文件、日志、缓存和崩溃报告里。

**阅读入口：** `E:\watch\docs\requirements.md` 的 PLY-10、PLY-11、TRN-02、TRN-07、TRN-08、TRN-15、TRN-18、LIB-01～LIB-04、NFR-01。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T10-storage-secrets.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G04\`

**Interfaces：**
- Produces：`T10-storage-secrets.md` 的“## 结论”中列出的推荐依赖，含包名和许可证，供 T12 使用。

**失败与回滚：** 只写本地文档；检查不通过就修改后重跑检查。

**结果：** 成果 `cd025ec`。
验证：PowerShell 7 统一检查通过（`size=13108 missing=[] links=27 secret=False`）。日志 `E:\watch\tmp\research\G04\check-T10.txt`。
未验证／偏差：非打包 WinUI 3 的凭据读写、日志与崩溃报告、文件移动找回及 Android 路径待后续实测。

- [x] **步骤 1：读需求条目。**
- [x] **步骤 2：存储调研**
  - Q1：比较 `Microsoft.Data.Sqlite`（可另加轻量 ORM，例如 Dapper）、EF Core + SQLite、LiteDB，写清许可证、体积和以后在安卓上的可用性。
  - Q2：数据目录的位置（例如 `%LOCALAPPDATA%\WatchLingo\`），以及非打包应用怎样取得这个路径。
  - Q3：缓存键草案：字幕内容的规范化哈希，加上翻译配置（模型名、提示词版本、输出格式版本、对照表版本等）。说明哪些配置变化会让缓存失效，哪些不会。
  - Q4：怎样识别“同一个视频”：路径、大小加修改时间、内容局部哈希。比较这几种做法在文件移动和重命名时的表现（PLY-10、LIB-03）。
- [x] **步骤 3：密钥调研**
  - Q5：比较 `Windows.Security.Credentials.PasswordVault` 在非打包 WinUI 3 应用中能否使用、Windows 凭据管理器（`CredWrite`/`CredRead` P/Invoke 或封装库）、DPAPI（`ProtectedData`）。写清各自的安全性、能否使用、安卓上的对应方案（接口抽象成 `ISecretStore`）。
  - Q6：防止 Key 进入日志和崩溃报告的做法，例如日志脱敏、`HttpClient` 日志的请求头过滤。
- [x] **步骤 4：按共享接口格式写 `T10-storage-secrets.md`**。“需求对照”覆盖阅读入口中列出的需求 ID。
- [x] **步骤 5：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 5，`secret=False`。
- [x] **步骤 6：勾选步骤，继续 T11。**

## T11：安装包、自动发布与名称冲突

**目标与验收：** 推荐以下几项：
- Windows 安装包的形式；
- 每次打版本 tag 时自动构建并发布到 GitHub Release 的流程（NFR-05）；
- 构建时怎样获取 libmpv 和词典数据；
- 核实名称 WatchLingo 和仓库名 `watch-lingo` 在 GitHub 上是否冲突（C-06）。

文件通过统一检查，`links` ≥ 5。

**依赖与已知事实：** 应用是非打包的自包含 WinUI 3 程序；libmpv 来自 https://github.com/mpv-player/mpv/releases/tag/v0.42.0 （GPL 版 zip 65.7MB，LGPL 版 zip 56.3MB）；代码开源，没有代码签名证书（推断，用户未提供）。

**阅读入口：** `E:\watch\docs\requirements.md` 的 NFR-05、C-01、C-06；Windows App SDK 关于非打包应用部署的文档。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T11-packaging-ci.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G04\`

**Interfaces：**
- Produces：`T11-packaging-ci.md` 的“## 结论”中列出的推荐依赖和工具，含许可证，供 T12 使用。

**失败与回滚：** `gh` 命令失败时，改用网页搜索 github.com 核实；仍然失败就写进“未核实”。

**结果：** 成果 `cd025ec`。
验证：PowerShell 7 统一检查通过（`size=11855 missing=[] links=38 secret=False`）。日志 `E:\watch\tmp\research\G04\check-T11.txt`。
未验证／偏差：两条 `gh` 搜索均以退出码 4 失败，按预案用 GitHub 网页核实，见 `E:\watch\tmp\research\G04\names.txt`。未运行安装、更新或发布，包体积为估算。

- [x] **步骤 1：读需求条目和部署文档。**
- [x] **步骤 2：安装包调研**
  - Q1：比较 Velopack、Inno Setup、WiX、MSIX、单纯 zip 便携版，写清许可证、能否自动更新、没有签名证书时的 SmartScreen 表现，以及对自包含 WinUI 3 的支持。
  - Q2：自包含 WinUI 3 + libmpv + 词典数据大约有多大。参考 libmpv-2.dll 约 100MB 以上（推断，以解压后的实际大小为准，可只读查看 `E:\watch\tmp\spike-player\libmpv\extracted\libmpv-2.dll` 的文件大小，不修改该目录）。
- [x] **步骤 3：CI 调研**
  - Q3：GitHub Actions 的流程草案：tag 触发 → `windows-latest` 运行 → `dotnet publish -r win-x64` → 下载 libmpv 并校验 SHA256 → 生成词典 SQLite → 打包 → 上传到 Release。写出关键 action 名称及其许可证。
  - Q4：仓库里不放二进制文件时，libmpv 和词典的固定版本与校验方式。
- [x] **步骤 4：名称冲突核实**：运行 `gh search repos WatchLingo --limit 20` 和 `gh search repos watch-lingo --limit 20`，并网页搜索“WatchLingo app”，输出保存到 `E:\watch\tmp\research\G04\names.txt`。在结论里列出同名或近似名的项目，含星数和用途。
- [x] **步骤 5：按共享接口格式写 `T11-packaging-ci.md`**。“需求对照”覆盖 NFR-05、C-06。
- [x] **步骤 6：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 5，`secret=False`。
- [x] **步骤 7：勾选步骤，继续 T12。**

## T12：许可证矩阵与项目许可证

**目标与验收：** 列出全部候选依赖的许可证，回答 libmpv 用 GPL 版还是 LGPL 版，并据此推荐本项目的许可证（C-01、C-04），以及 THIRD_PARTY_NOTICES 应包含的内容。文件通过统一检查，`links` ≥ 8。

**依赖与已知事实：** 已知候选依赖：
- libmpv v0.42.0（发布说明：GPL 版为 GPLv3，含 `--enable-gpl --enable-version3` 的 FFmpeg；LGPL 版为 LGPLv3，用 `-Dgpl=false` 构建）；
- Windows App SDK、Vortice.Direct3D11 / Vortice.DXGI、ECDICT（待 T05 核实）；
- T10、T11 推荐的依赖。

其他组（T02 字幕库、T03 手柄库、T09 调用库）的新依赖不在本任务范围内，由主对话汇总时补齐。

**阅读入口：**
- mpv 发布页 https://github.com/mpv-player/mpv/releases/tag/v0.42.0 ；
- mpv 仓库的 `Copyright` 文件和 `meson.options` 中的 `gpl` 选项说明；
- `E:\watch\docs\tasks\2026-11-27-tech-selection\research\T10-storage-secrets.md`、`T11-packaging-ci.md`。若原目录还没有，读本组 worktree 里的同路径文件。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T12-licenses.md`
- 允许写入：上述文件、`E:\watch\tmp\research\G04\`

**Interfaces：**
- Consumes：T10、T11“## 结论”中的推荐依赖清单。
- Produces：不适用。

**失败与回滚：** 同 T10。

**结果：** 成果 `cd025ec`。
验证：PowerShell 7 统一检查通过（`size=20120 missing=[] links=79 secret=False`）。日志 `E:\watch\tmp\research\G04\check-T12.txt`。
未验证／偏差：实际 DLL 与对应源码、WinAppSDK 再分发和终端条款待发包前核准。未实测嵌入或 HDMI 直通，ECDICT 数据待 T05，其他组依赖由主对话补齐。

- [x] **步骤 1：读阅读入口。**
- [x] **步骤 2：libmpv 的 GPL 版和 LGPL 版**
  - Q1：`-Dgpl=false` 会关掉哪些功能（以 mpv 源码的 meson 配置和 `Copyright` 为准），其中是否影响 d3d11、libplacebo/`gpu-next`、HDR、杜比视界、直通、libass、硬件解码、本项目需要的格式支持（H.264、HEVC、AV1、TrueHD、DTS-HD）。
  - Q2：用 GPL 版时，本项目必须采用的许可证，以及分发时的义务（提供源码、写明构建方式）；用 LGPL 版时，可以采用哪些许可证（如 MIT），以及动态链接的义务。
- [x] **步骤 3：许可证矩阵**：逐项核实以下组件的许可证原文出处——Windows App SDK、Vortice、ECDICT、T10 和 T11 推荐的依赖、TMDB（是条款而不是许可证，引用 T06 的范围即可，不重复调研）。
- [x] **步骤 4：推荐项目许可证**：给出 1 个推荐和 1 个备选，并说明与 libmpv 版本选择的对应关系。写出 THIRD_PARTY_NOTICES 需要列出的条目清单。最终选择写进“待用户决定”。
- [x] **步骤 5：按共享接口格式写 `T12-licenses.md`**。“需求对照”覆盖 C-01、C-04。
- [x] **步骤 6：运行统一检查命令**，判据：`size` < 20480，`missing=[]`，`links` ≥ 8，`secret=False`。
- [x] **步骤 7：勾选步骤。整组完成后，按主计划“### 并行执行”的约定一次提交 3 份文件（只显式暂存这 3 个路径），再把短 SHA 和验证结论写进 T10～T12 的“结果”行，送审。**
