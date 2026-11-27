# 技术选型调研主计划

> T01～T12 共 12 份调研结论已验收，原目录的 PowerShell 7 统一检查全部通过。
> 本地 `main` 已包含四组成果，调研结论见 [research/](../research/)。
> 视频嵌入、项目许可和数据分发等决策由用户确认后再写入架构文档。

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户显式启用 `pi-plan-execution` 后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 为 WatchLingo 技术选型剩余的 12 个问题各产出一份有出处的调研结论文件（`docs/tasks/2026-11-27-tech-selection/research/T01～T12-*.md`），供主对话汇总后交用户决定，再据此编写 `docs/architecture.md`。

**架构：** 已定 C# + WinUI 3 + libmpv（mpv v0.42.0）；核心逻辑（翻译、校验、缓存、查词、字幕来源）写成不依赖界面的 .NET 库。本计划只做调研，不写产品代码；每个任务写一份结构固定的结论文件（格式见本文件“共享接口”），只给“推荐”，不替用户做决定。

**技术栈：** .NET 10（本机 SDK 10.0.404）、Windows App SDK 1.8（NuGet `Microsoft.WindowsAppSDK` 1.8.260921001）、Vortice.Direct3D11 / Vortice.DXGI 3.8.3、libmpv v0.42.0（官方 `libmpv-v0.42.0-x86_64-w64-mingw32-gpl.zip`）。调研用的临时脚本可用 PowerShell 7 或 Python（`python -I`）。

**规格：** `E:\watch\docs\requirements.md`（v1.2，全文的需求 ID）；`E:\watch\docs\product-design\product-design.md`、`E:\watch\docs\product-design\product-design-player.md`；会话中定稿的内容见本文件“规格依据”。

**计划形式：** 主计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`

**创建时间：** 2026-11-27 12:50（UTC+8，中国标准时间）

**计划状态：** 已完成

## 规格依据

会话中已确认、执行者无法从仓库得知的事实：

- **已定：** 界面框架为 C# + WinUI 3，播放内核为 libmpv。不整体改造现成播放器；媒体库等功能参考 Jellyfin、Kodi 的做法，自行实现，不复制代码。
- **视频嵌入方式待用户实测，不在本计划内：**
  - ①libmpv render API 的 D3D11 后端（v0.42.0 新增，头文件 `render_d3d11.h`）：渲染进应用自建的交换链，格式可以是 `R10G10B10A2_UNORM` 或 `R16G16B16A16_FLOAT`，XAML 可以直接叠在画面上。但它走旧渲染器 `vo_gpu`（源码 `video/out/d3d11/libmpv_d3d11.c` 基于 `video/out/gpu/libmpv_gpu.c`），杜比视界 Profile 5 的颜色可能不正确（推断）。
  - ②`wid` 嵌入：mpv 用自己的 `gpu-next` 渲染器，HDR 和杜比视界正确，但 XAML 无法透明叠加在视频窗口上。
  - 试验程序在 `E:\watch\tmp\spike-player\`（不入库），由主对话和用户完成，执行者**不得运行或修改**。凡依赖嵌入方式的结论，需分别写出①、②两种情况。
- **测试条件：** 用户有 HDR 显示器、Xbox 协议手柄和杜比视界样片，没有 HDMI 功放；直通（PLY-03）只能记为“未验证”。本机显卡为 NVIDIA RTX 4060 Laptop 和 AMD 780M。
- **已发现的资料：** ECDICT（https://github.com/skywind3000/ECDICT）可能同时提供释义、音标、词形和考试标记，许可证可能是 MIT，需 T05 核实。
- **用户思维导图里的原话：** 在“搜索 API 支持哪几家”下写了“先只支持 DeepSeek”，含义不明（DeepSeek 是模型服务商，不是搜索服务商），由 T07 分别核实两种理解。

## 全局约束

- 文档使用简体中文，代码标识符用英文。每份结论文件不超过 20480 字节（UTF-8），开头保留“用途”“更新”两行。
- 每个关键事实都附可点击的出处链接或本机文件路径；凭推理得出的结论标“（推断）”；资料互相矛盾时，两种说法都写进“未核实”。不把未核实的内容写成结论。
- 只给推荐和取舍，不替用户决定；需要用户拍板的事项写进“待用户决定”。
- 旧项目 `E:\电影翻译` 只读参考：不得读取或复制其中的 `private/`（含密钥）和 `data/`（含字幕数据）；也不读 `node_modules/`、`dist/`。参考其中的逻辑时用自己的话描述，不粘贴代码（C-05）。
- 不调用任何需要 API Key 的接口，不向外部服务发送用户的姓名、邮箱、项目名等个人信息；可达性测试只发不带身份信息的 HTTPS 请求。
- 允许写入：本组任务的结论文件 `docs/tasks/2026-11-27-tech-selection/research/<任务文件>`（仓库相对路径，在实际执行目录下）；本组临时目录 `E:\watch\tmp\research\<组号>\`（不入库）；本组执行计划中本组步骤的复选框、“结果”行和“计划状态”。
- 禁止写入：`source/`、`scripts/`、`docs/` 下其他所有文件（包括 `status.md`、`requirements.md`、`product-design/`、`architecture.md`、`record.md`、主计划）、`E:\watch\tmp\spike-player\`、`E:\电影翻译`。执行前已有的用户改动一律不动。
- 外部操作：见“执行授权”节；未列入的安装、push、发布均未授权。
- 验证强度：调研结论只供决策，不是交付代码。“足够”的标准是：每个问题都在“结论”或“需求对照”里有答案，或在“未核实”里写明原因和验证方法；格式检查命令通过。验证只用各任务列出的检查命令和判据，不另加测试；计划外的发现写进结论文件的“未核实”或“待用户决定”。

## 执行授权

用户显式启用 `pi-plan-execution` 即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 网页搜索和读取公开网页、文档、GitHub 仓库、issue 和发布页（只读）；
  - `gh` 只读命令，如 `gh search repos`、`gh api` 的 GET 请求（本机 gh 2.93.0 已登录）；
  - 把 ECDICT 仓库的公开数据文件下载到 `E:\watch\tmp\research\G02\ecdict\`（T05）；
  - 对下列地址做不带凭据的 HTTPS 可达性测试：`curl -sS -o NUL -w "%{http_code} %{time_total}" --max-time 15 <URL>`（T07、T09）；
  - 在本组临时目录里写并运行一次性统计脚本。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或会改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。
- 其他失败：例如网页打不开、下载失败、资料缺失，把该问题写进“未核实”（写明原因和以后怎么验证），然后继续，不停下来询问。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 资料过时（mpv 0.42、TMDB 条款、DeepSeek 接口在 2026 年有变化） | 优先引用官方文档、源码和发布页，并注明访问日期；只有论坛来源时标“（推断）” | 所有任务的“来源”节；检查命令里的 `links` 计数 |
| 许可证误判（数据集的上游来源不清，或 libmpv 的 GPL 版和 LGPL 版功能不同） | 引用许可证原文所在的文件或网址；上游不清写进“未核实” | T05、T12 的“许可证与条款”节 |
| API 在中国大陆无法访问 | 写出从本机实测的 HTTP 状态码和耗时，并注明只代表本机此刻的结果 | T07、T09 的可达性步骤 |
| 旧项目的密钥或字幕原文泄漏进结论文件 | 不读 `private/`、`data/`；检查命令扫描密钥格式 | T08 检查命令中的 `secret=False` |
| 执行者把推荐写成定论 | 结论里只写“推荐”；需要拍板的事项都列进“待用户决定” | 所有任务：检查命令确认存在“## 待用户决定”节 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `docs/tasks/2026-11-27-tech-selection/research/T01-passthrough.md` | 多声道直通与下混 | T01 |
| `docs/tasks/2026-11-27-tech-selection/research/T02-subtitle-overlay.md` | 字幕读取、渲染与查词叠加 | T02 |
| `docs/tasks/2026-11-27-tech-selection/research/T03-gamepad-input.md` | 手柄接口与输入抽象 | T03 |
| `docs/tasks/2026-11-27-tech-selection/research/T04-android-path.md` | 安卓扩展路线 | T04 |
| `docs/tasks/2026-11-27-tech-selection/research/T05-dictionary.md` | 词典、基础词表、考试词表 | T05 |
| `docs/tasks/2026-11-27-tech-selection/research/T06-tmdb-library.md` | TMDB 条款与文件名识别 | T06 |
| `docs/tasks/2026-11-27-tech-selection/research/T07-search-api.md` | 搜索 API 与 DeepSeek 联网能力 | T07 |
| `docs/tasks/2026-11-27-tech-selection/research/T08-legacy-logic.md` | 旧项目翻译逻辑提炼 | T08 |
| `docs/tasks/2026-11-27-tech-selection/research/T09-batching-llm-client.md` | 分批、截断检测、模型调用库、是否需要编排器 | T09 |
| `docs/tasks/2026-11-27-tech-selection/research/T10-storage-secrets.md` | 本地存储与密钥存放 | T10 |
| `docs/tasks/2026-11-27-tech-selection/research/T11-packaging-ci.md` | 安装包、自动发布、名称冲突 | T11 |
| `docs/tasks/2026-11-27-tech-selection/research/T12-licenses.md` | 许可证矩阵与项目许可证 | T12 |

## 子计划索引与依赖

| 计划组 | 执行主体 | 执行计划绝对路径 | 任务编号 | 交付与验收 | 前置依赖／放行批次 | 写入边界 | 组审核与合并状态 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| G01 | 执行者 | `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G01-playback-input.md` | T01、T02、T03、T04 | 4 份结论文件，检查命令通过 | 无；批次 1 | `research/T01～T04-*.md`、`E:\watch\tmp\research\G01\` | 通过（r1），合并 `30cd4c1` |
| G02 | 执行者 | `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G02-data-sources.md` | T05、T06、T07 | 3 份结论文件，检查命令通过 | 无；批次 1 | `research/T05～T07-*.md`、`E:\watch\tmp\research\G02\` | 通过（r1），合并 `7ad599e` |
| G03 | 执行者 | `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G03-translation.md` | T08、T09 | 2 份结论文件，检查命令通过 | 无；批次 1（组内 T08 先于 T09） | `research/T08～T09-*.md`、`E:\watch\tmp\research\G03\` | 通过（r1），合并 `63a3952` |
| G04 | 执行者 | `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\G04-engineering.md` | T10、T11、T12 | 3 份结论文件，检查命令通过 | 无；批次 1（组内顺序 T10→T11→T12） | `research/T10～T12-*.md`、`E:\watch\tmp\research\G04\` | 通过（r0），合并 `f87861f` |

`research/` 指 `docs/tasks/2026-11-27-tech-selection/research/`。

### 共享接口

- **跨计划接口：结论文件格式。** 所有任务都是生产方，主对话汇总时是消费方。每份文件依次包含下列标题，不能缺少，也不能改名：

```markdown
# T0x <题目>调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：<本地日期>。

## 结论
<推荐方案 1～5 句，用“推荐”措辞；涉及嵌入方式时分 ①render API／②wid 两种写>

## 选项与取舍
| 选项 | 优点 | 缺点 | 对需求的影响 |

## 需求对照
| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |

## 许可证与条款
| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
（不涉及第三方时写一行“不涉及”）

## 待用户决定
1. <问题、选项、推荐>（没有就写“无”）

## 未核实
- <内容>：<原因>；<以后怎么验证>（没有就写“无”）

## 来源
- [标题](URL)（访问日期）
```

- **统一检查命令**（PowerShell 7，在实际执行目录根运行，把 `$f` 换成任务文件）：

```powershell
$f = 'docs/tasks/2026-11-27-tech-selection/research/T01-passthrough.md'
$t = Get-Content -Raw -Encoding utf8 $f
$need = '^# T\d\d ','^用途：','^更新：','^## 结论','^## 选项与取舍','^## 需求对照','^## 许可证与条款','^## 待用户决定','^## 未核实','^## 来源'
$miss = $need | Where-Object { $t -notmatch "(?m)$_" }
$links = ([regex]::Matches($t, 'https?://')).Count
$secret = $t -match 'sk-[A-Za-z0-9]{20,}|(?i)api[_-]?key\s*[:=]\s*[A-Za-z0-9]{16,}'
"size=$((Get-Item $f).Length) missing=[$($miss -join ',')] links=$links secret=$secret"
```

  通过判据：`size` < 20480，`missing=[]`，`links` 不少于该任务规定的数目，`secret=False`。

- **共享资源：** 各组只用自己的临时目录 `E:\watch\tmp\research\G0x\`，不读写其他组的目录。网络和 `gh` 只读，无独占资源。

## 执行交接约定

### 并行执行

- 执行入口：用户显式启用 `pi-plan-execution`；本计划不自动启动执行。
- 任务关联：`plan_path` 统一为 `E:\watch\docs\tasks\2026-11-27-tech-selection\plan\master.md`；`task_id` 用 T01～T12。执行计划路径见“子计划索引”，作为阅读入口；返工和恢复沿用同一组 `plan_path＋task_id＋round`。
- 执行组织与分组：4 组相互独立，同批并行。依据：各组写入不同的结论文件和临时目录，且组间不互相引用结论。组内任务按编号顺序完成。
- 主对话兼任组：无。主对话只派发、审核、合并，然后做下文的“必要集成与整体验收”。
- 共享资源：各组临时目录分别归 G01～G04 独占；其余见“共享接口”。
- 与执行技能的差异：
  1. 基线提交 `89f0be6` 里还没有需求 v1.2、产品设计文档和本计划集，它们都是未提交的改动。执行者一律按“规格”字段的**原项目绝对路径**读取，不依赖 worktree 里的副本。原因：用户尚未要求提交这些文件。
  2. 执行者在原项目路径下更新本组执行计划的复选框和“结果”行，不在 worktree 里另建计划副本。原因同上。
  3. 同批 4 组按技能上限最多同时运行 3 组，有空位即派发 G04。计划文件沿用差异 1、2 的原目录未提交管理方式，汇总分支只收录 12 份调研结论。
- 目录与版本：从当前 HEAD 建共同基线，每组一个任务 worktree 和分支。结论文件在任务分支上提交，提交信息写 `docs: tech-selection research Txx-Tyy`，并附项目要求的署名行。
- 任务顺序：同组任务连续完成，整组完成后审核一次。审核只对照该任务的“目标与验收”、共享接口格式和检查命令。
- 维护归属：主对话维护本文件的“计划状态”、索引状态列和“运行状态”；执行者只维护本组执行计划。
- 必要集成与整体验收：全部合并后，在原目录对 12 份文件逐一运行统一检查命令，全部通过。之后由主对话通读，把各文件“待用户决定”汇总成一份决策清单交给用户。决策清单和 `docs/architecture.md` 不属于本计划的任务。

## 结果汇总

### 运行状态

- 模型／思考强度：`magpie/bytebridge-api-4/gpt-6.2-sol:high`。共同基线及原 `main` 起点：`89f0be632c0f46575839fd0a21a7432cc3b8cfe1`。汇总分支：`tech-selection-2026-11-27/integration`；目录：`E:\watch\tmp\tech-selection-2026-11-27\worktrees\integration`。

| 计划组 | sessionPath | cwd／分支 | round | 当前状态／下一步 |
| --- | --- | --- | --- | --- |
| G01 | `C:\Users\junha\.pi\agent\sessions\--E--watch-tmp-tech-selection-2026-11-27-worktrees-G01--\2026-11-27T05-08-38-612Z_e3dfb1e0-90abf825-eb81a131-7f5a.jsonl` | `E:\watch\tmp\tech-selection-2026-11-27\worktrees\G01`／`tech-selection-2026-11-27/G01` | 1 | 复审通过。源成果 `e962b93077868d1802c42fa8a5734cc64823a6aa` 已合入 `30cd4c1c6a59aed881687881352931a0d23aba22`。T03/T04 正文出处已核对。恢复过早造成短暂超额，已中断并在 G02 送审释放名额后续作同一轮。双嵌入、手柄及音频效果仍待实测。 |
| G02 | `C:\Users\junha\.pi\agent\sessions\--E--watch-tmp-tech-selection-2026-11-27-worktrees-G02--\2026-11-27T05-09-07-086Z_d6b08f7e-30e66fe1-5373616a-d97a.jsonl` | `E:\watch\tmp\tech-selection-2026-11-27\worktrees\G02`／`tech-selection-2026-11-27/G02` | 1 | 复审通过。源成果 `d017520e513c6f78274a367f6de0c32fc75d63a6` 已合入 `7ad599e7b00f7c77ccbf277567492d524fba6bf3`。T06/T07 共享表格、评分出处和 TRN-18 前置顺序已核对。ECDICT 数据权、TMDB 与搜索条款和带凭据调用仍待确认。 |
| G03 | `C:\Users\junha\.pi\agent\sessions\--E--watch-tmp-tech-selection-2026-11-27-worktrees-G03--\2026-11-27T05-09-31-991Z_ee67ed49-a4219fb3-f075b974-d771.jsonl` | `E:\watch\tmp\tech-selection-2026-11-27\worktrees\G03`／`tech-selection-2026-11-27/G03` | 1 | 复审通过。源成果 `818284c7361923fff0a3294a586476dd2417bee5` 已合入 `63a3952b3700652d9f246b1db91503b5ff6bd03e`。已核对旧项目与新需求边界、释义预算、重试计数、DeepSeek 接口依据及共享表格。真实模型、供应商 tokenizer 和 SDK 重试行为仍待验证。 |
| G04 | `C:\Users\junha\.pi\agent\sessions\--E--watch-tmp-tech-selection-2026-11-27-worktrees-G04--\2026-11-27T05-30-19-651Z_e8a7389a-19c63b39-7489870b-fc7a.jsonl` | `E:\watch\tmp\tech-selection-2026-11-27\worktrees\G04`／`tech-selection-2026-11-27/G04` | 0 | 审核通过。源成果 `cd025ec73de4fa45e017603616a8caa4215f0194` 已合入 `f87861f571a9d649c9f0e2145be8464a0422c11f`。已核对三份静态检查、名称搜索记录及 Windows App SDK 与 libmpv 分发条款。凭据读写、安装更新、GPL/LGPL 功能和对应源码仍待验证。 |

### 整体结果

- 四组固定成果均已合入汇总分支，差异只新增 [T01～T12 调研结论](../research/)。原 `main` 已安全前进至最终汇总提交 `f87861f571a9d649c9f0e2145be8464a0422c11f`。原有未提交内容保留，本计划及各组执行计划仍按原目录未提交方式管理。
- 在 `E:\watch` 逐份执行共享检查。12 份均小于 20480 字节、标题齐全、链接数达到各任务下限，密钥模式扫描均为 `False`。同步后核对了全部报告与最终提交的内容。
- 本轮在公开资料、只读本机证据和计划指定的无凭据探测范围内验证。播放嵌入及画质、功放直通、手柄交互、真实模型调用、凭据读写和安装更新仍待实测。许可证与数据授权问题保留在各份结论中，待用户确认后再定架构。
