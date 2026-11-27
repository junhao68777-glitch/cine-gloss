# 技术选型收尾验证主计划

> 本次交付：G05 测试包通过自验，C1～C6 已实测，T14 文档检查通过。
> ① HDR10 亮阶损失、P5 偏色，②两种样片均黑屏；按 R4 暂不推荐嵌入方式。
> G06 按用户指示跳过，已有 T15 保持不动。本次在原目录串行执行，未提交或合并。

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户显式启用 `pi-plan-execution` 后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 完成技术选型剩下的两项验证：一是指导用户在自己的 HDR 显示器上实测两种视频嵌入方式，并给出推荐；二是补调研可随开源项目分发、分英式和美式的音标数据。交付 `docs/tasks/2026-11-27-tech-selection/research/T14-embedding-test.md`、`T15-phonetics.md` 两份结论文件，由主对话据此写 `docs/architecture.md`。

**架构：** 已定 C# + WinUI 3 + libmpv v0.42.0，自有代码采用 MIT，配合 LGPL 版 libmpv。G05 把已有的一次性试验程序复制出来改造成测试包（不入库），用户照测试包里的引导脚本实测，执行者汇总结果。G06 只做数据调研和本机统计，不写产品代码。

**技术栈：** .NET 10（本机 SDK 10.0.404）、Windows App SDK 1.8、Vortice.Direct3D11 3.x、System.Drawing.Common 10.x（MIT，仅 Windows）、libmpv v0.42.0 官方 LGPL 版；PowerShell 7；Python 3.12（`python -I`）。

**规格：** 规格文件按原项目绝对路径读取：
- `E:\watch\docs\requirements.md`（v1.3）：PLY-01、PLY-02、PLY-09、NFR-02、INP-02、DIC-01、C-01、C-04；
- `E:\watch\docs\product-design\product-design-player.md`：UX-DIC-02、UX-DIC-04；
- `E:\watch\docs\tasks\2026-11-27-tech-selection\decisions.md`：C 节、D05；
- 本文件“规格依据”。

**计划形式：** 主计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\master.md`

**创建时间：** 2026-11-27 17:30（UTC+8，中国标准时间）

**计划状态：** 本次范围 G05 已完成；G06 跳过。

## 规格依据

以下是会话中已确认、执行者无法从仓库得知的事实。

- **两种待比较的嵌入方式**
  - ① render API：libmpv v0.42.0 的 D3D11 render API（`render_d3d11.h`）把画面渲染进应用自建的交换链，XAML 可以直接叠在视频上。它走旧渲染器 `vo_gpu`，不处理杜比视界的 RPU 元数据，杜比视界 Profile 5 可能偏紫或偏绿（推断）。Profile 8 会退回到 HDR10 基础层。
  - ② `wid`：mpv 用自己的 `gpu-next` 渲染器画进应用窗口，并打开 `target-colorspace-hint=yes`，HDR 和杜比视界的处理被认为正确。但 XAML 不能叠在视频上，屏内的字幕、查词卡片和手柄光标只能画成 BGRA 位图，再用 mpv 的 `overlay-add` 叠加（T02 推荐）。
- **已有试验程序**：`E:\watch\tmp\spike-player\SpikePlayer\`，含 `Program.cs`、`Mpv.cs`、`MainWindow.cs`、`SpikePlayer.csproj`。用法为 `SpikePlayer.exe <render|own> <视频路径>`。
  - `render` 模式：检测当前显示器是否开着 HDR。开着时用 `R10G10B10A2_UNORM` 交换链，色彩空间设为 `RgbFullG2084NoneP2020`，并设置 mpv 选项 `target-trc=pq`、`target-prim=bt.2020`；没开时用 `B8G8R8A8`。
  - `own` 模式：设置 `wid=<窗口句柄>`、`vo=gpu-next`、`gpu-api=d3d11`、`target-colorspace-hint=yes`。
  - 两种模式都有：底部一行 XAML 白色字幕、黄色手柄光标、状态行，以及手柄读数（WGI 和 XInput 两路）。
  - 当前链接的是 GPL 版 dll（`E:\watch\tmp\spike-player\libmpv\extracted\libmpv-2.dll`）。原目录只读，不修改。
- **之前的冒烟结果**（2026-11-27，GPL 版 dll）：
  - 显卡和显示器：NVIDIA RTX 4060 Laptop，`\\.\DISPLAY1`，hdr=False（Windows HDR 当时关着），maxNits=446；
  - render 模式能出画面；
  - own 模式实际为 gpu-next d3d11，2560x1440、144Hz。
- **用户的测试条件**：有 HDR 显示器、Xbox 协议手柄和杜比视界样片，没有 HDMI 功放，所以直通（PLY-03）不在本计划内。有没有纯 HDR10 样片、具体是杜比视界哪个 Profile、有没有 PotPlayer 和杜比视界插件这类参照播放器，都在 T14 里问用户。
- **本机没有**：ffmpeg、ffprobe、mpv 命令行。杜比视界 Profile 靠 libmpv 属性读取，读不到时请用户告知。
- **LGPL 版 libmpv 下载**：
  - 地址：`https://github.com/mpv-player/mpv/releases/download/v0.42.0/libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip`；
  - 大小：56,277,779 字节；
  - SHA-256：`8e5f77430efc53ef175804ba6618527e3af0448a0dcabf04d3cc72659d1a6fce`（来自 `gh release view v0.42.0 -R mpv-player/mpv` 的 assets digest）。
- **嵌入方式的推荐规则**：由 T14 按实测结果套用，推荐不等于决定，最终由用户定。
  - R1：①的 HDR10 和杜比视界 Profile 5 都正常 → 推荐①。
  - R2：①的 HDR10 正常、Profile 5 偏色，②全部正常 → 列出三个选项：
    - ②全用，所有屏内叠加都做成位图；
    - ①为主，杜比视界片源改用②，两套叠加都要实现；
    - ①全用，接受 Profile 5 偏色（PLY-09 是“应当”）。
    - 推荐按 ② 的位图叠加测试结果给：文字清晰、光标跟手，就推荐“②全用”；否则推荐“①全用”，并写明偏色代价。
  - R3：① 的 HDR10 也不正常 → 推荐②。
  - R4：②也不正常 → 不给推荐，写明现象，以及显卡驱动、Windows HDR 设置、样片这三方面的排查方向。
- **音标的决定**（decisions.md D05）：查词卡片坚持分别显示英式和美式音标（UX-DIC-04）。ECDICT 用户已确认可用，但它只有一个 `phonetic` 字段（以英式为主），整体覆盖率 28.2977%（T05 实测）。本机副本在 `E:\watch\tmp\research\G02\ecdict\ecdict.csv`，只读。表头为 `word,phonetic,definition,translation,pos,collins,oxford,tag,bnc,frq,exchange,detail,audio`，考试标签在 `tag` 字段（`zk gk cet4 cet6 ky toefl ielts gre`），`bnc`、`frq` 是词频排名（0 表示无）。
- **约束 C-01、C-04**：自有代码 MIT。第三方数据的许可证或条款必须允许随项目分发，并在项目里注明。

## 全局约束

- 文档用简体中文，代码标识符用英文。结论文件用下方“共享接口”的格式，不超过 20480 字节；关键事实附出处，推理标“（推断）”；只给推荐，不替用户决定。
- C-02：仓库里不能有密钥、个人数据或影视内容。用户样片的文件名、路径和画面截图一律不写进结论文件，只写“HDR10 样片”“杜比视界 P5 样片”这类类别。日志留在 `tmp/`，不入库。
- 不调用需要 API Key 的接口，不向外部服务发送个人信息。
- 允许写入：
  - G05：`E:\watch\tmp\embed-test\`、`docs/tasks/2026-11-27-tech-selection/research/T14-embedding-test.md`、G05 执行计划的复选框和“结果”行；
  - G06：`E:\watch\tmp\research\G06\`、`docs/tasks/2026-11-27-tech-selection/research/T15-phonetics.md`、G06 执行计划的复选框和“结果”行。
- 禁止写入：
  - `source/`、`scripts/`；
  - `docs/` 下其他文件，包括 `status.md`、`requirements.md`、`decisions.md`、`record.md`、`product-design/`、本主计划；
  - `E:\watch\tmp\spike-player\`（只读）、`E:\watch\tmp\research\G02\`（只读）；
  - 用户的样片所在目录（只读）。
  - 执行前已有的用户改动一律不动。
- 外部操作：见“执行授权”节；未列入的安装、系统设置修改、push、发布都没有授权。
- 验证强度：这两项都是供决策用的一次性验证，测试包随时可以丢弃。T14 算“足够”的标准：每个测试用例都有用户的回答或“未测”及原因，推荐规则套用得有据可查。T15 算“足够”的标准：每个候选来源都有许可证结论和本机覆盖率数字，或写明未核实的原因。验证只用各任务列出的命令和判据，不另加测试。

## 执行授权

用户显式启用 `pi-plan-execution` 即授权本节全部操作，执行中不再逐步确认。

- G05：
  - 下载“规格依据”里的 LGPL 版 libmpv 压缩包，存到 `E:\watch\tmp\embed-test\libmpv-lgpl\`，核对 SHA-256 后解压；
  - `dotnet restore`、`dotnet build` 拉取 NuGet 包 `Microsoft.WindowsAppSDK`、`Vortice.Direct3D11`、`System.Drawing.Common`；
  - 运行编译出的测试程序，做冒烟测试和用户实测；
  - 和用户对话，或用引导脚本 `Read-Host`，收集实测回答。
  - 不授权：替用户改 Windows HDR 或显示设置、安装驱动和解码器、下载任何视频。
- G06：
  - 网页搜索和读取公开页面，`gh` 只读命令；
  - 把候选音标数据的公开文件下载到 `E:\watch\tmp\research\G06\<来源名>\`，每个来源一个新建的空目录，单个文件不超过 500 MB，超过就不下载，写进“未核实”；
  - 在 `E:\watch\tmp\research\G06\scripts\` 写统计脚本，用 `python -I` 运行，数据路径作为参数传入。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或会改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。
- T14 的“等待用户实测”是计划内的停顿，不属于以上三类。做法见 G05 计划 T14 步骤 1 和本文件“与执行技能的差异”第 3 条。
- 其他失败：下载失败、网页打不开、某个用例用户没法测，写进结论文件的“未核实”，然后继续，不停下来询问。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 用户的 Windows HDR 没打开，测出来全是 SDR | 引导脚本先跑 `probe`，hdr=False 时提示用户打开 HDR 再测，不往下走 | T13 的 `probe` 模式；T14 步骤 2 |
| LGPL 版 dll 缺功能，比如没有 d3d11va 硬解或打不开 HEVC | 冒烟测试和实测都记录 `hwdec-current`、`current-vo`、出错日志，写进 T14 的“LGPL 版观察” | T13 步骤 7；T14 结论 |
| 样片文件名或路径泄漏进仓库 | 结论只写样片类别；检查命令扫描视频扩展名 | T14 步骤 6 |
| 读不到杜比视界 Profile | 引导脚本让用户确认 Profile；结论注明 Profile 的来源 | T13 引导脚本；T14 |
| 音标数据的许可证是 CC BY-SA 这类“相同方式共享”条款 | 写清它对随包分发的音标数据库的要求，列进“待用户决定” | T15 步骤 3 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `E:\watch\tmp\embed-test\`（不入库） | 测试包：LGPL 版 dll、改造后的测试程序、引导脚本、每次实测的结果和日志 | T13、T14 |
| `docs/tasks/2026-11-27-tech-selection/research/T14-embedding-test.md` | 嵌入方式实测结论和推荐 | T14 |
| `E:\watch\tmp\research\G06\`（不入库） | 音标候选数据、统计脚本和统计输出 | T15 |
| `docs/tasks/2026-11-27-tech-selection/research/T15-phonetics.md` | 英美音标数据调研结论 | T15 |

## 子计划索引与依赖

| 计划组 | 执行主体 | 执行计划绝对路径 | 任务编号 | 交付与验收 | 前置依赖／放行批次 | 写入边界 | 组审核与合并状态 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| G05 | 执行者 | `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\G05-embedding-test.md` | T13、T14 | 测试包冒烟通过；T14 结论文件检查通过，含用户实测回答 | 无；批次 1；组内 T13 先于 T14；T14 中途等待用户实测 | `E:\watch\tmp\embed-test\`、`research/T14-embedding-test.md` | 已串行交付并自验；未提交或合并 |
| G06 | 执行者 | `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\G06-phonetics.md` | T15 | T15 结论文件检查通过 | 无；批次 1 | `E:\watch\tmp\research\G06\`、`research/T15-phonetics.md` | 按用户指示跳过；不改已有 T15 |

`research/` 指 `docs/tasks/2026-11-27-tech-selection/research/`。T13 的成果只在 `tmp/`，不入库，不单独提交。

### 共享接口

- **结论文件格式**：与上一套计划相同，依次包含下列标题，不缺不改名：
  - `# T1x <题目>调研结论`
  - `用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。`
  - `更新：<本地日期>。`
  - `## 结论`、`## 选项与取舍`、`## 需求对照`、`## 许可证与条款`、`## 待用户决定`、`## 未核实`、`## 来源`

  各节的写法见 `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`“### 共享接口”中的模板。
- **统一检查命令**：PowerShell 7，在实际执行目录根运行，把 `$f` 换成任务文件。

```powershell
$f = 'docs/tasks/2026-11-27-tech-selection/research/T14-embedding-test.md'
$t = Get-Content -Raw -Encoding utf8 $f
$need = '^# T\d\d ','^用途：','^更新：','^## 结论','^## 选项与取舍','^## 需求对照','^## 许可证与条款','^## 待用户决定','^## 未核实','^## 来源'
$miss = $need | Where-Object { $t -notmatch "(?m)$_" }
$links = ([regex]::Matches($t, 'https?://')).Count
$secret = $t -match 'sk-[A-Za-z0-9]{20,}|(?i)api[_-]?key\s*[:=]\s*[A-Za-z0-9]{16,}'
$media = ([regex]::Matches($t, '(?i)\.(mkv|mp4|m2ts|ts|mov)\b')).Count
"size=$((Get-Item $f).Length) missing=[$($miss -join ',')] links=$links secret=$secret media=$media"
```

  通过判据：`size` < 20480，`missing=[]`，`links` 不少于该任务规定的数目，`secret=False`，`media=0`。
- **共享资源**：用户的显示器、手柄和注意力归 G05 独占；G06 全程不需要用户参与。两组的临时目录互不读写。

## 执行交接约定

### 并行执行

- 执行入口：用户显式启用 `pi-plan-execution`；本计划不自动启动执行。
- 任务关联：
  - `plan_path` 统一为 `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\master.md`；
  - `task_id` 用 T13～T15；
  - 执行计划路径见“子计划索引”，作为阅读入口；返工和恢复沿用同一组 `plan_path＋task_id＋round`。
- 执行组织与分组：两组相互独立，同批并行。依据：写入的文件和目录不重叠，组间不互相引用结论。
- 主对话兼任组：无。
- 共享资源：见“共享接口”。
- 与执行技能的差异：
  1. 基线提交 `f87861f` 里没有需求 v1.3、`decisions.md` 和本计划集，它们都是未提交的改动。执行者一律按原项目绝对路径读取。原因：用户尚未要求提交这些文件。
  2. 执行者在原项目路径下更新本组执行计划的复选框和“结果”行，不在 worktree 里另建计划副本。
  3. G05 的 T14 需要用户在场实测。如果执行者会话能和用户对话，就逐项指导，用户完成后继续。如果不能，执行者完成 T14 步骤 1，把给用户的指引写在回复里，并把 T14“结果”行写成“等待用户实测”，然后结束本轮。用户运行引导脚本、生成 `results.json` 后，用同一组 `plan_path＋T14＋round` 恢复，从 T14 步骤 3 继续。主对话转达时，原话引用用户的回答。
  4. `E:\watch\tmp\embed-test\` 不在 git 里，worktree 中看不到。执行者一律按这个绝对路径读写，审核者也按这个路径核对测试包。
- 目录与版本：从当前 HEAD 建共同基线，每组一个任务 worktree 和分支。结论文件在任务分支上提交，提交信息写 `docs: tech-selection validation Txx`，并附项目要求的署名行。
- 任务顺序：同组任务连续完成，整组完成后审核一次。审核只对照任务的“目标与验收”、共享接口格式和检查命令。
- 维护归属：主对话维护本文件的“计划状态”、索引状态列和“运行状态”；执行者只维护本组执行计划。
- 必要集成与整体验收：
  - 两组合并后，在原目录对 T14、T15 运行统一检查命令，全部通过；
  - 主对话请用户按 T14 的推荐定下嵌入方式，按 T15 定下音标数据源，记入 `decisions.md`；
  - 这两项决定和 `architecture.md` 不属于本计划的任务。

## 结果汇总

### 运行状态

- 本次按用户指示跳过 G06，只剩一组，不适用并行执行；由当前会话在原目录串行执行。未派发、未建 worktree 或汇总分支；起点 `main` / `f87861f`。

| 计划组 | sessionPath | cwd／分支 | round | 当前状态／下一步 |
| --- | --- | --- | --- | --- |
| G05 | 当前会话 | `E:\watch` / `main` | 0 | T13、T14 已自验；T14 按用户要求直接开窗并逐项对话，非脚本问卷 |
| G06 | 不适用 | 不适用 | 0 | 本次跳过 |

### 整体结果

本次范围已完成。[T14 实测报告](../research/T14-embedding-test.md)符合统一检查，视频嵌入和字幕叠加方式尚无推荐；手柄维持 WGI 首选。G06 未运行。未提交或合并。
