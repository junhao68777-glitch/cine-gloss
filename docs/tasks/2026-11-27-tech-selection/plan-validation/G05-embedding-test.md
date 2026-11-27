# G05 视频嵌入方式实测执行计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度，完成一步即勾选；每个任务做完只填写其“结果”行。用户显式启用 `pi-plan-execution` 后，主计划“执行授权”节列出的操作视为已授权，从 T13 连续做到 T14，只在 T14 的“等待用户实测”处按约定停顿。

**目标：** 把已有试验程序改造成换用 LGPL 版 libmpv 的测试包，附一个引导脚本，带用户逐项实测两种嵌入方式的 HDR10、杜比视界、位图叠加和手柄表现；再按推荐规则写出 `T14-embedding-test.md`。

**架构：** 测试包放在 `E:\watch\tmp\embed-test\`，不入库，是一次性代码。测试程序沿用 `render`、`own` 两种模式，新增 `probe` 模式、`RESULT` 日志、位图叠加测试和手柄记录；引导脚本 `Run-EmbedTests.ps1` 逐个启动用例、收集回答，写出 `results.json`。

**技术栈：** .NET 10、WinUI 3（Windows App SDK 1.8，非打包、自包含）、Vortice.Direct3D11 3.x、System.Drawing.Common 10.x、libmpv v0.42.0 LGPL 版、PowerShell 7。

**规格：**
- 主计划“## 规格依据”，写明了两种嵌入方式、原试验程序、LGPL 下载信息和推荐规则 R1～R4：`E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\master.md`；
- `E:\watch\docs\requirements.md` 的 PLY-01、PLY-02、PLY-09、NFR-02、INP-02；
- `E:\watch\docs\product-design\product-design-player.md` 的 UX-DIC-02（右摇杆移动光标）；
- T02、T03 的结论：`E:\watch\docs\tasks\2026-11-27-tech-selection\research\T02-subtitle-overlay.md`、`T03-gamepad-input.md`。

**计划形式：** 执行计划。

**执行方式：** 可用 pi-plan-execution 并行执行。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\master.md`

**计划组编号：** G05

**所含任务编号：** T13、T14

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-tech-selection\plan-validation\G05-embedding-test.md`

**创建时间：** 2026-11-27 17:30（UTC+8）

**计划状态：** T13、T14 已完成并自验；视频嵌入方式按 R4 暂不推荐。

## 全局约束

- 遵守主计划“## 全局约束”“## 执行授权”和“与执行技能的差异”第 3、4 条。
- `E:\watch\tmp\spike-player\` 只读，只从那里复制源码。
- 样片路径只留在引导脚本的内存里，不写进 `results.json`、计划或结论；日志留在 `tmp/`。
- 本组允许写入：`E:\watch\tmp\embed-test\`、`research/T14-embedding-test.md`、本文件的复选框、“结果”行和“计划状态”。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T13 | 测试包：LGPL 版 dll、改造后的测试程序、引导脚本，冒烟通过 | 无 | `E:\watch\tmp\embed-test\` |
| T14 | 用户实测结果和 `T14-embedding-test.md` | T13 | `E:\watch\tmp\embed-test\runs\`、`research/T14-embedding-test.md` |

## T13：测试包

**目标与验收：**
- `probe` 冒烟、`render` 冒烟、`own --overlay-test` 冒烟都通过（判据见步骤 7）；
- 输出目录里的 `libmpv-2.dll` 来自 LGPL 包；
- 引导脚本语法检查为 0 个错误。

**依赖与已知事实：** `MainWindow.cs` 的关键成员有 `StartRender()`、`StartOwn()`、`StartEventThread()`、`DetectOutput()`、`PollGamepad()`（16 ms 定时器）、`UpdateStatus()`、`Shutdown()`、`Log(string)`；`Mpv.cs` 已封装 `SetOption`、`Command`、`GetString`。libmpv 事件编号：`END_FILE=7`、`PLAYBACK_RESTART=21`。PowerShell 7 自带 `System.Drawing`。

**阅读入口：** 原试验程序四个源文件；原目录 `libmpv\extracted\include\mpv\render_d3d11.h`；mpv 手册的 `overlay-add`：https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst 。

**Files：**
- Create：
  - `E:\watch\tmp\embed-test\libmpv-lgpl\`：压缩包和解压目录；
  - `E:\watch\tmp\embed-test\SpikePlayer\`：从原目录复制的四个源文件，在这里改；
  - `E:\watch\tmp\embed-test\Run-EmbedTests.ps1`；
  - `E:\watch\tmp\embed-test\smoke\`：冒烟日志和兜底测试图。
- 允许写入：`E:\watch\tmp\embed-test\` 整个目录。
- 禁止写入：`E:\watch\tmp\spike-player\` 和仓库内所有文件。

**Interfaces：**
- Produces（T14 使用）：
  - 程序：`E:\watch\tmp\embed-test\SpikePlayer\bin\Release\net10.0-windows10.0.22621.0\win-x64\SpikePlayer.exe`；
  - 命令行：`SpikePlayer.exe probe --log <path>`、`SpikePlayer.exe <render|own> <视频> [--log <path>] [--exit-after <秒>] [--overlay-test]`；
  - 日志行格式：`HH:mm:ss.fff RESULT <事件> key=value ...`，事件见步骤 4；
  - `results.json` 的结构见步骤 8。

**失败与回滚：** SHA-256 不符时删掉重下一次，仍不符就停下（现场与计划前提不符）。编译或冒烟失败时修复后重跑。`av://lavfi` 打不开时用步骤 7 的兜底测试图，并在 T14 的“未核实”里注明。测试包可以整目录删掉重建，不影响仓库。

**结果：** 测试包已生成于 `E:\watch\tmp\embed-test\`（不入库，无提交 SHA）。Release 构建成功，输出 DLL 与已核验的 LGPL 包一致（附 `LICENSE.LGPL`），脚本语法错误 0；probe、render、own 三项冒烟均正常退出，两个播放模式均记录首帧及预期 `vo`，own 记录两个 `overlay_added`。`lavfi` 可用，未用兜底图。冒烟时 HDR 关闭，不验证 HDR、杜比视界或手柄。

- [x] **步骤 1：下载并核对 LGPL 版 libmpv**

```powershell
$root = 'E:\watch\tmp\embed-test'
New-Item -ItemType Directory -Force "$root\libmpv-lgpl" | Out-Null
$zip = "$root\libmpv-lgpl\libmpv.zip"
if (-not (Test-Path $zip)) { Invoke-WebRequest -Uri 'https://github.com/mpv-player/mpv/releases/download/v0.42.0/libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip' -OutFile $zip }
(Get-Item $zip).Length; (Get-FileHash $zip -Algorithm SHA256).Hash
Expand-Archive $zip -DestinationPath "$root\libmpv-lgpl\extracted" -Force
Test-Path "$root\libmpv-lgpl\extracted\libmpv-2.dll"
```

判据：大小为 `56277779`；哈希为 `8E5F77430EFC53EF175804BA6618527E3AF0448A0DCABF04D3CC72659D1A6FCE`；最后一行输出 `True`。解压目录里有 LGPL 许可证文件，记下文件名。

- [x] **步骤 2：复制源码**：把 `E:\watch\tmp\spike-player\SpikePlayer\` 下的 `Program.cs`、`Mpv.cs`、`MainWindow.cs`、`SpikePlayer.csproj` 复制到 `$root\SpikePlayer\`，不复制 `bin\`、`obj\`。

- [x] **步骤 3：改 `SpikePlayer.csproj`**
  - 把链接的 dll 改成 `..\libmpv-lgpl\extracted\libmpv-2.dll`，保留 `Link="libmpv-2.dll"`、`CopyToOutputDirectory="PreserveNewest"`；
  - 增加 `<PackageReference Include="System.Drawing.Common" Version="10.*" />`；
  - 其他属性不变。

- [x] **步骤 4：改程序行为**，只做下列改动。

  1. **命令行**（`Program.cs`）：
     - 第一个参数为 `probe` 时，在启动 WinUI 之前完成探测：枚举所有显卡和显示器（`IDXGIFactory6` 加 `IDXGIOutput6.Description1`），每个显示器写一行 `RESULT probe adapter=<名称> output=<设备名> hdr=<True|False> maxNits=<整数> bits=<位深>`，然后退出，退出码 0。其中 hdr 的判定是 `ColorSpace == RgbFullG2084NoneP2020`。
     - 其余情况解析模式、视频和三个可选参数。`--log` 默认写到程序目录的 `spike-<mode>.log`。
  2. **render 模式**：探测到 HDR 且 `maxNits > 0` 时，再设置 `target-peak=<maxNits 取整>`。
  3. **事件**：
     - 在 `loadfile` 前启动 `Stopwatch`；
     - 收到第一个 `PLAYBACK_RESTART`（21）时写 `RESULT first_frame_ms=<毫秒>`；
     - 收到 `END_FILE`（7）时写 `RESULT end_file`。
  4. **状态快照**：每 5 秒写一行 `RESULT status vo= hwdec= codec= size=<宽>x<高> prim= gamma= sigpeak= dvprofile= out= pos=`。取值与 `UpdateStatus()` 里读的属性相同，空值写 `<none>`。
  5. **手柄**：
     - 光标改由**右摇杆**移动（UX-DIC-02），死区 0.12、速度 14 不变。
     - A 键按下沿仍发送 `cycle pause`，同时写 `RESULT a_press fg=<self|other>`。判定方法：`GetAncestor(GetForegroundWindow(), GA_ROOT)` 等于本窗口句柄时为 `self`。
     - 订阅 `Gamepad.GamepadAdded`、`Gamepad.GamepadRemoved`，分别写 `RESULT gamepad_added`、`RESULT gamepad_removed`。
     - 每次轮询都重新读 `Gamepad.Gamepads`，读数为空时状态行显示“无手柄”。
     - XInput 连接状态变化时写 `RESULT xinput connected=<True|False>`。
  6. **`--overlay-test`**：只在 own 模式生效；render 模式忽略，并写 `RESULT overlay_test ignored`。收到第一个 `PLAYBACK_RESTART` 后：
     - **字幕位图**：用 System.Drawing 建 1200x120、`Format32bppPArgb` 的透明位图，用白色 40px 的“Microsoft YaHei”写 `位图叠加测试 Overlay — 白色文字（SDR 白）`，再在右侧画三块 60x60 的灰阶方块，亮度分别为 255、180、100。用 `LockBits` 锁住，执行 `overlay-add 1 <x> <y> &<像素地址十进制> 0 bgra 1200 120 <stride>`。位置是底部居中：x =（`osd-width` − 1200）/ 2，y = `osd-height` − 200。成功后写 `RESULT overlay_added id=1`。
     - **光标位图**：48x48 的黄色实心圆，作为 overlay id 2，跟随右摇杆移动。坐标换算成物理像素（XAML 坐标 × `RasterizationScale`），位置变化时重新执行 `overlay-add 2 ...`。首次成功后写 `RESULT overlay_added id=2`。
     - 两个位图在整个运行期间都保持锁定。`Shutdown()` 里先执行 `overlay-remove 1`、`overlay-remove 2`，再解锁并释放位图。
  7. **`--exit-after <秒>`**：到时间后关闭窗口，走正常的 `Shutdown()`。

- [x] **步骤 5：编译**：在 `$root\SpikePlayer` 运行 `dotnet build -c Release`。

  判据：
  - 退出码 0；
  - 生成了上面 Produces 里的 exe；
  - exe 旁边的 `libmpv-2.dll` 与 `$root\libmpv-lgpl\extracted\libmpv-2.dll` 的 SHA-256 相同。

  警告可以忽略。

- [x] **步骤 6：写引导脚本 `Run-EmbedTests.ps1`**（PowerShell 7，用户在自己的终端里运行）。
  - **开始**：新建 `$root\runs\<yyyyMMdd-HHmmss>\`，打印一段中文说明：需要 HDR 显示器、手柄和样片，每个用例关掉测试窗口后才会出现问题。
  - **HDR 检查**：运行 `probe`，日志写到本次目录的 `probe.log`，列出各显示器的 hdr 和 maxNits。全部为 False 时，提示“请在 设置 → 系统 → 屏幕 → 使用 HDR 里打开 HDR，然后按回车重新检测”，最多重试 3 次。仍为 False 就记 `hdrOn=false`，继续测，并提示用户结果只能作参考。
  - **样片清单**：用 `Read-Host` 依次询问：
    - 纯 HDR10 样片路径（可以留空）；
    - 至少一个杜比视界样片路径，可以输入多个，每个都追问 Profile：5、7、8 或“不知道”。
    - 每个路径都用 `Test-Path` 校验。路径只存在变量里。
  - **参照播放器**：询问有哪种可用：PotPlayer + 杜比视界插件、Windows 媒体播放器 + 杜比视界扩展、无。
  - **用例**：每个用例先打印“要看什么”和操作提示，再用 `Start-Process -Wait` 启动 exe，加 `--log <本次目录>\<用例>.log`。用户关掉窗口后逐题提问。回答只接受列出的选项，输入序号即可；每个用例最后可以选填“备注”。
    - C1：render + HDR10 样片。没有就用 Profile 8 样片，并记 `sampleKind=DV-P8-as-HDR10`；再没有就跳过，记原因。
    - C2：own + 与 C1 相同的样片。
    - C3：render + 杜比视界 Profile 5 样片。没有 P5 就用 P7，再用“不知道”的样片，记实际类别。
    - C4：own + 与 C3 相同的样片，加 `--overlay-test`。
    - C5：手柄，render 模式，任选一个样片。
    - C6：手柄，own 模式 + `--overlay-test`，与 C5 用同一个样片。
  - **问题**（文字照写，括号里是选项，用户输入序号）：
    - C1、C2：
      - Q1 画面是不是 HDR 效果：高光明显比白色界面亮，暗部有层次，不发灰？（正常／不正常／不确定）
      - Q2 颜色是否自然，肤色和天空没有偏色？（正常／不正常／不确定）
      - Q3 底部那行白色界面字幕亮度如何？（舒适／刺眼／发灰／看不到）
      - Q4 播放是否流畅？（流畅／卡顿／不确定）
      - 仅 C2：Q5 和 C1 比，哪个画面更好？（C1 更好／C2 更好／差不多）
    - C3、C4：
      - Q1 颜色是否正常？整体偏紫、偏绿或发粉都算不正常。（正常／不正常／不确定）
      - Q2 和参照播放器比，有没有明显偏色？（无偏色／有偏色／无参照）
      - Q3 亮度和对比度是否正常？（正常／过暗／过亮／不确定）
      - 仅 C4：Q4 位图测试文字是否清晰、亮度合适？（清晰合适／刺眼／发灰／模糊／看不到）
      - 仅 C4：Q5 推右摇杆时，黄色圆形光标是否跟手、不闪烁？（跟手／有延迟／闪烁／看不到）
    - C5、C6，先打印操作步骤：
      1. 按 A 暂停，再按 A 继续；
      2. 推右摇杆移动光标；
      3. 拔掉手柄等 3 秒再插回，按 A；
      4. 仅 C6：先用鼠标点一下视频画面，再按 A；
      5. 按 Alt+Tab 切到别的窗口，按 A，看视频有没有暂停。

      然后提问：
      - Q1 按 A 能暂停和继续吗？（能／不能）
      - Q2 右摇杆能移动光标吗？（能／不能）
      - Q3 拔插手柄后还能用吗？（能／不能）
      - Q4（仅 C6）点击视频画面后，手柄还能用吗？（能／不能）
      - Q5 切到别的窗口时按 A，视频暂停了吗？（暂停了／没暂停）
      - Q6 状态行里 WGI 和 XInput 有没有读数？own 模式下状态在窗口标题里。（都有／只有 WGI／只有 XInput／都没有）
  - **收尾**：写本次目录的 `results.json`（UTF-8），结构如下；打印文件路径，提示用户回到执行者会话，或把路径告诉主对话。

```json
{"createdAt":"2026-11-27T20:00:00+08:00","probe":{"hdrOn":true,"attempts":1},"reference":"PotPlayer|WindowsMediaPlayer|none",
 "samples":[{"kind":"HDR10|DV-P5|DV-P7|DV-P8|DV-unknown"}],
 "cases":[{"id":"C1","mode":"render","sampleKind":"HDR10","skipped":false,"skipReason":null,"answers":{"Q1":"正常"},"note":"","log":"C1.log"}]}
```

- [x] **步骤 7：冒烟测试**（PowerShell 7，`$exe` 为 Produces 里的程序路径）

```powershell
$s = "$root\smoke"; New-Item -ItemType Directory -Force $s | Out-Null
Start-Process -Wait $exe -ArgumentList "probe --log `"$s\probe.log`""
Start-Process -Wait $exe -ArgumentList "render `"av://lavfi:testsrc2=size=1280x720:rate=30`" --log `"$s\render.log`" --exit-after 8"
Start-Process -Wait $exe -ArgumentList "own `"av://lavfi:testsrc2=size=1280x720:rate=30`" --log `"$s\own.log`" --exit-after 8 --overlay-test"
Select-String -Path "$s\*.log" -Pattern 'RESULT (probe|first_frame_ms|status|overlay_added)' | Select-Object -First 20
```

判据：
- `probe.log` 至少有一行 `RESULT probe`；
- `render.log` 有 `first_frame_ms=`，且有含 `vo=libmpv` 的 status 行；
- `own.log` 有 `first_frame_ms=`、含 `vo=gpu-next` 的 status 行，以及 `overlay_added id=1`、`overlay_added id=2` 两行；
- 三个进程都正常退出。

`lavfi` 打不开时的兜底：用 PowerShell 的 `System.Drawing` 生成一张 1280x720 的 `$s\test.png`（彩色渐变加一行文字），用它代替 `av://lavfi:...` 重跑后两条命令，判据不变，并记下“lavfi 不可用”。冒烟不能验证 HDR 和手柄，这两项留给 T14。

- [x] **步骤 8：检查脚本语法**

```powershell
$e = $null; [void][System.Management.Automation.Language.Parser]::ParseFile("$root\Run-EmbedTests.ps1", [ref]$null, [ref]$e); $e.Count
```

判据：输出 `0`。

- [x] **步骤 9：填写结果，继续 T14。** 成果写测试包路径（无 SHA），验证写冒烟结论，偏差写是否用了兜底图。

## T14：引导用户实测并写结论

**目标与验收：**
- 拿到用户的 `results.json`：每个用例都有回答，或注明跳过及原因；
- 写出 `T14-embedding-test.md`，统一检查通过：`links` ≥ 3，`media=0`；
- “结论”按主计划的 R1～R4 给出推荐，并写明套用了哪一条规则、依据是哪几个用例的回答。

**依赖与已知事实：** T13 的测试包和引导脚本。用户回答以 `results.json` 为准；用户在对话里补充的说法，原话记进对应用例的备注。

**阅读入口：**
- 主计划“规格依据”中的推荐规则；
- `E:\watch\tmp\embed-test\runs\<最新目录>\results.json` 和各用例的日志；
- T02 的“结论”第 2、3 项，T03 的“结论”。

**Files：**
- Create：`docs/tasks/2026-11-27-tech-selection/research/T14-embedding-test.md`
- 允许写入：上述文件、`E:\watch\tmp\embed-test\runs\`

**Interfaces：**
- Consumes：T13 的程序、命令行、`RESULT` 日志格式和 `results.json` 结构。
- Produces：不适用，由主对话汇总。

**失败与回滚：**
- 用户中途放弃某个用例：按跳过处理，写进“未核实”。
- 全部用例都没测：不写推荐，T14“结果”行写“等待用户实测”，停在这里（见主计划“与执行技能的差异”第 3 条）。

**结果：** 按用户要求直接启动 C1～C6，在对话中收集验证结果并汇总为本机 `results.json`，未让用户填写引导脚本。HDR 开启后实测：① HDR10 亮阶损失、P5 偏色；② HDR10 和 P5 均黑屏，位图不可见；按 R4 暂不推荐嵌入方式，手柄维持 WGI 首选。[结论](../research/T14-embedding-test.md)通过统一检查；测试窗口已关闭，本次下载的两份样片已删除。串行原地交付，无提交 SHA。

- [x] **步骤 1：给用户发测试指引**（用中文，适合不熟悉技术的用户）：
  1. 在 Windows 设置里打开 HDR；
  2. 插上手柄；
  3. 准备好样片，知道的话说明杜比视界是哪个 Profile；
  4. 在 PowerShell 7 里运行 `pwsh -NoProfile -File E:\watch\tmp\embed-test\Run-EmbedTests.ps1`，照屏幕提示操作；
  5. 测完把 `results.json` 的路径告诉执行者。

  能和用户对话时，陪用户逐个用例测，回答用户的疑问。不能对话时，按主计划“与执行技能的差异”第 3 条结束本轮，恢复后从步骤 3 开始。

- [x] **步骤 2：处理 HDR 没打开的情况**：用户三次检测都是 `hdrOn=false` 时，结论里注明“HDR 未打开，C1～C4 不能用于判断 HDR”，不套用 R1～R4，在“待用户决定”里建议打开 HDR 后重测。

- [x] **步骤 3：汇总数据**：读取最新的 `results.json` 和各用例日志的 `RESULT` 行，按用例整理 `vo`、`hwdec`、`codec`、`size`、`prim`、`gamma`、`dvprofile`（读不到就用用户填的）、`first_frame_ms`，以及手柄事件 `a_press fg=`、`gamepad_added`、`gamepad_removed`、`xinput connected=`。

- [x] **步骤 4：套用推荐规则**：
  - **嵌入方式**：R1、R2 看 C1～C4 的 Q1、Q2；R2 的推荐方向再看 C4 的 Q4、Q5。
  - **手柄**（T03 待决事项）：WGI 在两种模式下的 A 键、右摇杆、拔插、点击视频后是否可用，决定推荐“WGI 首选”还是“改用 XInput”。C5、C6 的 Q5 只用于描述失焦时的行为，不作为否决条件：正式版会按 T03 只在窗口激活时处理输入。
  - **LGPL 版观察**：硬件解码是否为 d3d11va 一类、是否有解不开的编码，回答 T12 里“LGPL 版能力待验证”。
  - **首帧耗时**：只作 NFR-02 的参考。样片不是本地 4K 时，注明不可比。

- [x] **步骤 5：写 `T14-embedding-test.md`**，按共享接口格式：
  - **结论**：推荐的嵌入方式、所依据的规则和用例；手柄的推荐；LGPL 版能力的观察。
  - **选项与取舍**：表格列出 ①全用、②全用、①为主加杜比视界片源用②，每项写画质、叠加实现成本、对 PLY-09 和 UX-DIC-02 的影响。
  - **需求对照**：PLY-01（只覆盖实测到的编码）、PLY-02、PLY-09、NFR-02、INP-02、UX-DIC-02。
  - **许可证与条款**：LGPL 版 libmpv，写明许可证文件名，以及“可替换的独立 dll，需提供对应源码”；System.Drawing.Common 写 MIT，注明只在测试包里用。
  - **待用户决定**：第 1 项为选定嵌入方式。
  - **未核实**：PLY-03 直通（没有功放）；没测到的 Profile 和用例；HDR 未打开等情况。
  - **来源**：至少 3 个链接：mpv 手册的 `overlay-add` 和 `target-colorspace-hint`、`render_d3d11.h`（GitHub v0.42.0 标签）、T02 引用过的 WinUI 文档。
  - 不写样片的文件名、路径或截图。

- [x] **步骤 6：运行主计划“### 共享接口”中的统一检查命令**（`$f` 换成结论文件）。判据：`size` < 20480，`missing=[]`，`links` ≥ 3，`secret=False`，`media=0`。

- [x] **步骤 7：整组交付。** 本轮按主计划的运行记录原地串行，由当前会话自验；分支提交和送审不适用。
