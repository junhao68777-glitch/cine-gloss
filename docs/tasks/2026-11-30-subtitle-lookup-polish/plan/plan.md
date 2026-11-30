# 字幕与查词打磨实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 让播放页的字幕和查词更跟手、更好看：手柄和键盘只在需要时唤出控制栏；字幕手动换行合并、多人对话一人一行；鼠标和手柄按扩大的指向范围查词（手柄不吸附），查词计时更短、卡片先定位再淡入，指着字幕时字幕不随控制栏移动；高亮改为白色圆角底；原文模式下的译文默认模糊遮挡；进度条的翻译着色换成“一句一段”的句子条，翻译失败时按钮显示红点。

**架构：** Core 放纯规则：`InputActionTraits`（哪些动作唤出控制栏）、`CueText.JoinDisplayLines`（换行合并）、`WordHitAreas`（指向范围）。Presentation 放可测的状态：`SubtitleShiftLock`（字幕位置锁定）、`CueStripWindow`（句子条窗口）、`SubtitleLinePresenter` 的模糊标记、`PlayerLookup` 的计时与 `HoveredSpan`、`GamepadCursor.PointedWord`。App.Windows 负责画：`SubtitleOverlay` 的高亮、模糊层和指向范围，`CueStripView`，`LookupCardView` 淡入，手柄按帧读取。

**技术栈：** .NET SDK 10.0.404；WinUI 3（`Microsoft.WindowsAppSDK.WinUI` 1.8.260803003，运行时 1.8.260921001，见 `source/Directory.Packages.props`）；`CommunityToolkit.Mvvm` 8.4.2；测试 `xunit.v3` 4.0.3。**不新增 NuGet 包**（模糊用合成 `DropShadow`，不引入 Win2D）。

**规格：**

- 界面：`E:\watch\docs\product-design\product-design-player.md` v1.5 第 1 节 UX-PLY-02、UX-PLY-03、UX-PLY-06，第 2 节 UX-SUB-15，第 2.1 节 UX-SUB-06～UX-SUB-18，第 4 节 UX-DIC-01、UX-DIC-02、UX-DIC-03、UX-DIC-09，第 5.1 节“唤出控制栏”，第 5.3 节表下一段；`E:\watch\docs\product-design\product-design-player-translation.md` v1.0 UX-TRN-01；`E:\watch\docs\product-design\product-design-settings.md` v1.6“字幕”组三行和“减少动画”说明。
- 技术：`E:\watch\docs\architecture\architecture-player.md` v1.19 第 3.4、3.5 节；`E:\watch\docs\architecture\architecture-input.md` v1.0 第 1.1、2、4 节。
- 需求：`E:\watch\docs\requirements.md` v1.8 SUB-07、SUB-10、INP-02、INP-03。
- 决定过程和数据依据：`E:\watch\docs\tasks\2026-11-30-subtitle-lookup-polish\record.md`。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。T03～T05 都改 `SubtitleOverlay` 和 `PlayerPage`，T04 依赖 T03 的 `WordHitAreas`，T05 依赖 T04 的字幕区域；每个任务的 PR 合并后才开始下一个。T07 需要用户真机检查。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-30-subtitle-lookup-polish\plan\plan.md`

**创建时间：** 2026-11-30 12:36（UTC+08:00）

**计划状态：** 已完成（2026-11-30，T02～T06 由 PR #65 合并为 `2d9b118`，唤出范围修正和收尾由 PR #66 合并）

## 规格依据

规则全部写在上列规格文件里，本节不重复。规格里“目标规则，尚未实现”的标注由各任务在实现后删去，对应关系见各任务“文档”一步。

## 全局约束

- 分支与 PR 按 `E:\watch\docs\roadmap.md` 第 2.1 节：每个代码任务从最新 `main` 拉 `polish/<名称>` 分支，一个 PR，CI 通过后 squash 合并并删除远端分支；提交信息英文带类型前缀，不加 `Co-Authored-By` 或“Generated with”之类的署名行。PR 描述写做了什么、需求 ID、实际验证了什么、哪些未验证。
- `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- C# 代码：可空引用开启，警告视为错误；不写占位类型；接口只加本计划用到的成员。依赖方向（`ProjectDependencyTests`）：Core 不加包、不引用 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；WinUI 和合成 API 只在 App.Windows。
- 已有测试不删除、不放宽。行为按规格改变的测试原地改写，并在 PR 描述里逐个列出改写的测试名和原因；本计划已点名的有 `GamepadCursorTests` 中名字含 `Snap`/`snap` 的 5 个、`PlayerLookupTests.Opens_after_200ms`。唯一例外：`VirtualCursorTests.Snaps_within_28_and_releases_beyond_36` 和 `Containing_box_wins_over_current` 的被测对象 `VirtualCursor.Snap` 按规格删除，这两项随之删除，由 `WordHitAreasTests` 取代，PR 里写明。
- 开发启动一律用 `scripts/Start-App.ps1`，需要模拟手柄时先设 `CINEGLOSS_GAMEPAD_EMULATION=1`；启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`，截图 `-Action Screenshot -Out tmp/polish-shots/<任务>-<名称>.png`，鼠标 `-Action MoveCursor -X -Y` 和 `-Action Click -X -Y`（坐标取自刚截的图）。桌面锁屏截不到图时，该项记“未验证（T07 用户检查）”，不阻塞。
- 两种开发数据：
  - 合成样片：`tmp/samples/external/clip.mp4`。T02 起在 `tmp/polish-samples/` 放它的副本和自写的 `clip.srt`（内容见 T02 步骤 6），数据目录 `tmp/appdata-polish-<任务>`（新建）。
  - 已翻译的真实片源：先 `Copy-Item -Recurse tmp/appdata-m4-t12 tmp/appdata-polish-<任务>-real`（已存在则先删），它有 S05E02、S05E03 的完整译文缓存；打开 `D:\迅雷云盘\【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季[全10集][简繁英字幕].Game.of.Thrones.S05.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV\Game.of.Thrones.S05E02.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV.mkv`（只读，不复制进项目）。不改 `tmp/appdata-m4-t12` 本身。
- 开发者检查不调用 AI 接口：不按“开始 / 继续翻译”“测试连接”“重新翻译”。
- 允许写入：`E:\watch` 下的 `source/`、本计划集文件夹 `docs/tasks/2026-11-30-subtitle-lookup-polish/`、`docs/status.md`、本计划“规格”所列文档中对应小节的“目标规则，尚未实现”标注（以及实现时发现需要改写的对应小节）、`E:\watch\tmp\` 下的临时目录。
- 禁止：新增 NuGet 包；改 `.github/workflows/`；安装软件；在 C 盘写测试或开发数据；复制真实片源或其字幕进项目；改动键盘以外的按键映射（`GamepadBindings`、`KeyboardBindings` 的表不变）。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条相关主流程；CI 跑全部测试。界面检查用截图并读图，判据写在各步骤里。手感（跟手程度、模糊观感、句子条滚动是否平滑）记为“未验证（T07 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 每个代码任务推送 `polish/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支；
  - 只改文档的提交（计划登记、验收、记录、status）直接推送到 `main`；
  - 在本机启动、关闭 CineGloss 开发构建（含 `CINEGLOSS_GAMEPAD_EMULATION=1`），通过 `scripts/Send-Gamepad.ps1` 和 `scripts/Invoke-AppWindow.ps1` 操作它；在 `tmp/` 下复制、删除本计划用的数据目录和样片副本；只读打开上面的真实片源。
- 不做：安装软件、推 tag、发布、改仓库设置或系统设置、调用 AI 或搜索接口。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围（例如必须新增 NuGet 包才能做出模糊）；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。包括：T05 步骤 8 的模糊预案全部用完后截图里仍能认出汉字。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 换行合并改变了单词序号，查词卡片或考研/六级下划线错位 | 合并只改分隔符，单词序列与合并前完全相同 | T02 `CueTextTests.Join_keeps_word_sequence`；T02 步骤 6 截图核对下划线位置 |
| 指着字幕时控制栏淡出或出现，字幕被控制栏盖住或从指针下跑开 | 指针或光标在字幕区域内、或卡片打开时字幕不动；在字幕区域内移动不唤出控制栏 | T04 `SubtitleShiftLockTests` 全部；T04 步骤 7 第 2～4 条 |
| 合成 `DropShadow` 的模糊不够，仍能认出汉字；或模糊层留下黑色描边轮廓 | 读不出内容，只看得出长度；描边在模糊时隐藏 | T05 步骤 8（含 BlurRadius 预案） |
| 模糊行与原文单词的指向范围重叠，指向译文时误开查词卡片 | 指向范围只来自原文单词；模糊行另算，互不影响 | T05 步骤 8 第 3 条 |
| 句子条每帧重建造成卡顿或内存增长 | 只在可见时订阅帧回调，复用矩形元素 | T06 `CueStripWindowTests`；T06 步骤 8 自审核对 `Update` 只在段数超过现有元素数时新建；T06 步骤 7 第 4 条 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Input/InputActionTraits.cs`（新建） | 动作是否唤出控制栏 | T01 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | `Handle` 按 `ShowsControls` 报告活动 | T01 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.Gamepad.cs` | 手柄事件不再无条件报告活动；光标改用指向范围 | T01、T03 |
| `source/CineGloss.Core/Subtitles/CueText.cs` | `JoinDisplayLines` | T02 |
| `source/CineGloss.Presentation/Player/Subtitles/SubtitleLinePresenter.cs` | 原文、译文换行合并；模糊标记 | T02、T05 |
| `source/CineGloss.Core/Input/WordHitAreas.cs`（新建） | 单词指向范围的生成与查找 | T03 |
| `source/CineGloss.Core/Input/VirtualCursor.cs` | 删除吸附 | T03 |
| `source/CineGloss.Presentation/Player/Lookup/GamepadCursor.cs` | `PointedWord`，不吸附 | T03 |
| `source/CineGloss.App.Windows/Controls/GamepadCursorView.cs` | 单一样式 | T03 |
| `source/CineGloss.App.Windows/Input/GamepadInput.cs` | 按帧读取 | T03 |
| `source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml(.cs)` | 指向范围、高亮样式、字幕区域、模糊层、模糊行范围 | T03、T04、T05 |
| `source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs` | 打开延迟、立即换卡、`HoveredSpan` | T04 |
| `source/CineGloss.Presentation/Player/SubtitleShiftLock.cs`（新建） | 字幕是否上移及锁定 | T04 |
| `source/CineGloss.App.Windows/Controls/LookupCardView.xaml(.cs)` | 先定位后淡入 | T04 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)` | 接线：锁定、字幕区域内指针不报告活动、模糊行指向、“译”按钮条件、句子条、红点、删除进度条着色 | T04、T05、T06 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | `OriginalModeTranslation`、`ShowCueStrip`、`CueStripPlacement` | T05、T06 |
| `source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | 新枚举的非法值回退默认 | T05、T06 |
| `source/CineGloss.Presentation/Settings/SettingsViewModel.cs`、`source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)` | 字幕组三个新设置 | T05、T06 |
| `source/CineGloss.Presentation/Player/Subtitles/CueStripWindow.cs`（新建） | 句子条窗口计算 | T06 |
| `source/CineGloss.App.Windows/Controls/CueStripView.cs`（新建） | 句子条绘制与点击 | T06 |
| `source/CineGloss.Presentation/Player/Translation/TranslationPanelViewModel.cs` | `ControlDot.Failed` | T06 |
| `docs/tasks/2026-11-30-subtitle-lookup-polish/acceptance.md`、`record.md`；`docs/status.md` | 验收登记、记录、状态 | T01～T07 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 `polish/controls-wake` | 只有结果显示在控制栏上的按键唤出控制栏 | 无 | Core `Input/InputActionTraits.cs`；`PlayerViewModel.Handle`；`PlayerPage.Gamepad.cs` `OnGamepad`；测试 |
| T02 `polish/line-join` | 换行合并、多人对话一人一行 | T01 已合并 | Core `CueText`；`SubtitleLinePresenter`；测试 |
| T03 `polish/word-hit-areas` | 扩大的指向范围；手柄不吸附；按帧读取 | T02 已合并 | Core `WordHitAreas`、`VirtualCursor`；`GamepadCursor`；`SubtitleOverlay.HitTest`、命中表；`GamepadCursorView`；`GamepadInput`；`PlayerPage.Gamepad.cs` |
| T04 `polish/lookup-feel` | 查词计时、白色高亮、卡片淡入、字幕位置锁定 | T03 已合并 | `PlayerLookup`；`SubtitleShiftLock`；`SubtitleOverlay` 高亮与 `InteractionBounds`；`LookupCardView`；`PlayerPage` 接线 |
| T05 `polish/blurred-translation` | 原文模式下的模糊遮挡译文及设置 | T04 已合并 | `AppSettings`、`JsonSettingsStore`、`SettingsViewModel`、`SettingsPage`；`SubtitleLinePresenter`；`SubtitleOverlay` 模糊层；`PlayerPage` 指向与“译”按钮 |
| T06 `polish/cue-strip` | 句子条及两个设置；删除进度条着色；翻译红点 | T05 已合并 | `CueStripWindow`、`CueStripView`；`AppSettings`、`JsonSettingsStore`、`SettingsViewModel`、`SettingsPage`；`PlayerPage`；`TranslationPanelViewModel` |
| T07 | 用户真机检查与收尾 | T01～T06 已合并 | `acceptance.md`、`record.md`、`status.md`、本计划 |

## T01：控制栏唤出规则

**目标与验收：** 观看状态下，只有 `TogglePlay`、`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ToggleControls`、`ToggleFullScreen` 让控制栏出现；按 A（翻译本句）、Y、换句、重听、RT、LT 等不再让控制栏出现。键盘同一规则（键盘走同一个 `Handle`）。鼠标和虚拟光标的规则不变（T04 再改鼠标在字幕区域内的情况）。

**依赖与已知事实：** 现在 `PlayerViewModel.Handle` 第一行无条件 `ReportActivity()`，`PlayerPage.OnGamepad` 在走到 `Handle` 之前也无条件调用 `vm.ReportActivity()`。`ToggleFullscreen()` 自己调用 `ReportActivity()`，保持不变。`ClickAtCursor` 里的 `ReportActivity()`（光标点击）保持不变。

**阅读入口：** `architecture-input.md` 第 1.1 节；`product-design-player.md` 第 5.1 节“唤出控制栏”、第 5.3 节表下一段；`source/CineGloss.Presentation/Player/PlayerViewModel.cs` `Handle`；`source/CineGloss.App.Windows/Pages/PlayerPage.Gamepad.cs` `OnGamepad`；测试写法参考 `source/tests/CineGloss.Presentation.Tests/Player/PlayerViewModelLookupTests.cs` `Card_open_keeps_controls_visible`（播放状态推进 3 秒让控制栏淡出）。

**Files：**

- Create：`source/CineGloss.Core/Input/InputActionTraits.cs`；`source/tests/CineGloss.Core.Tests/Input/InputActionTraitsTests.cs`
- Modify：`PlayerViewModel.Handle`；`PlayerPage.Gamepad.cs` `OnGamepad`
- Test：`InputActionTraitsTests`；`source/tests/CineGloss.Presentation.Tests/Player/PlayerViewModelGamepadTests.cs` 新增两项
- 允许写入：上述文件；`docs/architecture/architecture-input.md` 第 1.1 节、`docs/product-design/product-design-player.md` 第 5.1、5.3 节的标注。
- 禁止写入：`ControlsAutoHide`（规则不变）。

**Interfaces：**

- Consumes：不适用。
- Produces：`public static class InputActionTraits { public static bool ShowsControls(InputAction action); }`（命名空间 `CineGloss.Core.Input`）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（PR #63，`43d1ecd`）。

### 实施步骤

- [x] **步骤 1：写测试**
  - `InputActionTraitsTests.Shows_controls`：`[Theory]`，对 `TogglePlay`、`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ToggleControls`、`ToggleFullScreen` 断言 `true`；`Hides_controls`：对 `Confirm`、`ShowLineTranslation`、`CycleSubtitleMode`、`PreviousCue`、`NextCue`、`ReplayCue`、`ToggleCueLoop`、`TemporarySpeedUp`、`PointFirstWord`、`Back`、`ToggleSidePanel` 断言 `false`。
  - `PlayerViewModelGamepadTests.Line_translation_does_not_show_controls`：播放状态推进 3 秒，`Assert.False(vm.AreControlsVisible)`；`vm.Handle(new(InputAction.ShowLineTranslation))` 后仍 `False`；同样对 `NextCue`、`CycleSubtitleMode` 各断言一次。`Seek_shows_controls`：淡出后 `vm.Handle(new(InputAction.SeekForward, 10))`，断言 `True`。
- [x] **步骤 2：运行确认失败**

```powershell
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~InputActionTraitsTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerViewModelGamepadTests"
```

预期：前者因缺 `InputActionTraits` 编译失败；后者 `Line_translation_does_not_show_controls` 失败。

- [x] **步骤 3：实现**：新建 `InputActionTraits`（`switch` 表达式，列出 7 个返回 `true` 的动作）；`Handle` 第一行改为 `if (InputActionTraits.ShowsControls(command.Action)) ReportActivity();`；删除 `OnGamepad` 中 `ApplyAction(vm.Handle(command))` 之前那一处无条件 `vm.ReportActivity();`。
- [x] **步骤 4：重跑步骤 2 的命令，确认全部通过**；再跑 `--filter "FullyQualifiedName~PlayerViewModel|FullyQualifiedName~ControlsAutoHideTests"` 确认原有测试不受影响。
- [x] **步骤 5：构建并模拟检查**：`dotnet build source/CineGloss.slnx -c Debug` 无警告。设 `CINEGLOSS_GAMEPAD_EMULATION=1`、`CINEGLOSS_DATA_DIR=E:\watch\tmp\appdata-polish-t01`，`scripts/Start-App.ps1 -File tmp/samples/external/clip.mp4`；等 5 秒让控制栏淡出后截图 `t01-hidden`；`Send-Gamepad.ps1 -Commands 'press A'` 后 0.5 秒内截图 `t01-a`，判据：没有控制栏；`press RightShoulder` 后截图 `t01-rb`，判据：控制栏出现。
- [x] **步骤 6：文档**：`architecture-input.md` 第 1.1 节开头改为“目标规则，尚未实现：鼠标在字幕区域内不报告活动（第 3 条）。”；`product-design-player.md` 第 5.1 节标注删去“本节‘唤出控制栏’一段”，第 5.3 节标注删去“表下‘唤出控制栏’一句”。
- [x] **步骤 7：自审、提交、PR、合并**：只对照本任务目标和写入边界自审 diff；提交 `feat: show player controls only for actions that change them`；推分支、开 PR、CI 通过后 squash 合并；`acceptance.md` A01 登记结果；填本任务“结果”行。

## T02：换行合并

**目标与验收：** 原文和译文显示时按 UX-SUB-15 合并换行；多人对话一人一行；单词序列不变；翻译请求、缓存身份、导出不变。

**依赖与已知事实：** 原文显示链路是 `SubtitleLinePresenter.WordsOf` → `CueText.Segment(CueText.ForDisplay(cue.Text))`；译文在 `PlayerSubtitles.PresentCue` 里经 `CueText.ForDisplay` 后传入 `Present`。翻译请求和查词分析（`TranslationItems`、`GlossFilter`）直接用 `CueText.Segment(CueText.ForDisplay(...))`，本任务不改它们。真实片源中每集约 140 条单人多行字幕、47～73 条多人对话字幕、0 条时间重叠（见 record.md）。

**阅读入口：** `architecture-player.md` 3.4“换行合并”；`product-design-player.md` UX-SUB-15；`source/CineGloss.Core/Subtitles/CueText.cs`；`source/CineGloss.Presentation/Player/Subtitles/SubtitleLinePresenter.cs`。

**Files：**

- Modify：`CueText.cs`（加 `JoinDisplayLines`）；`SubtitleLinePresenter.cs`（`WordsOf` 和 `Present` 里的译文都先合并）
- Test：`source/tests/CineGloss.Core.Tests/Subtitles/CueTextTests.cs`；`source/tests/CineGloss.Presentation.Tests/Player/SubtitleLinePresenterTests.cs`
- 允许写入：上述文件；规格中 UX-SUB-15、architecture-player 3.4“换行合并”的标注。
- 禁止写入：`TranslationItems`、`GlossFilter`、`LineBreakRepair`、导出代码、`SourceHash`。

**Interfaces：**

- Produces：`public static string CueText.JoinDisplayLines(string displayText)`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`eeb7f6c`；按用户 2026-11-30 的要求，T02～T06 合在一个分支和一个 PR 里，PR #64 关闭）。

### 实施步骤

- [x] **步骤 1：写测试（`CueTextTests`）**
  - `Join_merges_single_speaker_lines`：`"People used to bet against me\nwhen I fought in the pits."` → `"People used to bet against me when I fought in the pits."`
  - `Join_keeps_dialogue_lines`：`"-Look out!\n-Fire! Fire!"` → 原样；`"-The way ahead\nis clear.\n-We ride."` → `"-The way ahead is clear.\n-We ride."`
  - `Join_single_dash_line_is_not_dialogue`：`"- I know\nwhat you did."` → `"- I know what you did."`（只有一段）
  - `Join_merges_chinese_without_space`：`"人们以前常赌我输，\n那时我在斗技场打斗。"` → `"人们以前常赌我输，那时我在斗技场打斗。"`；`"琼恩\nSnow"` → `"琼恩 Snow"`
  - `Join_trims_and_drops_blank_lines`：`"  a  \n\n  b "` → `"a b"`；空串 → 空串
  - `Join_keeps_word_sequence`：对上面每个英文输入，`CueText.Segment(x)` 与 `CueText.Segment(CueText.JoinDisplayLines(x))` 中 `Kind == Word` 的文本序列相等。
- [x] **步骤 2：写测试（`SubtitleLinePresenterTests`）**：`Original_words_have_no_line_break_for_single_speaker`（`Words` 里没有 `LineBreak` 段）；`Dialogue_keeps_one_line_break`（恰好一个 `LineBreak`）；`Translation_lines_are_joined`（双语模式，译文 `"第一行\n第二行"` → `"第一行第二行"`）。
- [x] **步骤 3：运行确认失败**

```powershell
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CueTextTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~SubtitleLinePresenterTests"
```

- [x] **步骤 4：实现** `JoinDisplayLines`（规则按 architecture-player 3.4：行首尾去空白、去空行；`-` 开头的行开新段；第一行以 `-` 开头且段数 ≥ 2 时段间用 `\n`，否则一段；段内行间：前一行末字符或后一行首字符 `char.IsAscii` 时加一个空格，否则直接相连）；`SubtitleLinePresenter` 原文用 `CueText.Segment(CueText.JoinDisplayLines(CueText.ForDisplay(cue.Text)))`，译文非空时 `CueText.JoinDisplayLines(translation)`。
- [x] **步骤 5：重跑步骤 3 的命令确认通过**；再跑 `--filter "FullyQualifiedName~PlayerSubtitles"`（Presentation）和 `--filter "FullyQualifiedName~Translation"`（Core）确认原有测试不受影响。
- [x] **步骤 6：样片检查**：`New-Item -ItemType Directory -Force tmp/polish-samples`；复制 `tmp/samples/external/clip.mp4` 为 `tmp/polish-samples/clip.mp4`；写 `tmp/polish-samples/clip.srt`（UTF-8）四条：00:00:01,000→00:00:05,000 `People used to bet against me` / `when I fought in the pits.`；00:00:05,500→00:00:09,000 `-Look out!` / `-Fire! Fire!`；00:00:09,500→00:00:13,000 `-The way ahead` / `is clear.` / `-We ride for Winterfell.`；00:00:13,500→00:00:17,000 `I don't want to lead my people into that hell.`。构建，`CINEGLOSS_DATA_DIR=E:\watch\tmp\appdata-polish-t02`，打开 `tmp/polish-samples/clip.mp4`，在 2、7、11 秒暂停截图（`t02-joined`、`t02-dialogue`、`t02-dialogue3`）。判据：第一条一行；第二条两行各以“-”开头；第三条两行，第一行是“-The way ahead is clear.”；有下划线的词，下划线在该词正下方。
- [x] **步骤 7：文档**：删去 `product-design-player.md` 第 2 节标注整行；删去 architecture-player 3.4“换行合并”条目里的“目标规则，尚未实现”。
- [x] **步骤 8：自审、提交 `feat: join manual subtitle line breaks for display`、PR、合并**；`acceptance.md` A02 登记；填“结果”行。

## T03：指向范围、手柄不吸附、按帧读取

**目标与验收：** 鼠标和手柄都按 `WordHitAreas` 找词：同一行的词之间没有空白死区，行内上下覆盖整行；手柄光标完全跟随摇杆，指着的词立即开卡，不吸附、不变色；手柄每帧读取一次。

**依赖与已知事实：** `SubtitleOverlay.HitTest` 现在只比单词矩形宽 1 px；`VirtualCursor.Snap` 和 `GamepadCursor` 的 `snappedIndex` 实现吸附，`X`、`Y` 在吸附时被改成单词中心下方 13 px；`GamepadCursorView` 吸附时变蓝；`GamepadInput` 用 16 ms 的 `DispatcherQueueTimer`。`UpdateLookupHighlight` 读 `gamepadCursor?.Snapped`。

**阅读入口：** `architecture-player.md` 3.5“指向范围”；`architecture-input.md` 第 2、4 节；`source/CineGloss.Core/Input/VirtualCursor.cs`；`source/CineGloss.Presentation/Player/Lookup/GamepadCursor.cs`；`source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml.cs` `HitTest`、`OnLayoutUpdated`；`source/CineGloss.App.Windows/Pages/PlayerPage.Gamepad.cs` `UpdateCursorTargets`、`UpdateLookupHighlight`；`source/CineGloss.App.Windows/Input/GamepadInput.cs`。

**Files：**

- Create：`source/CineGloss.Core/Input/WordHitAreas.cs`；`source/tests/CineGloss.Core.Tests/Input/WordHitAreasTests.cs`
- Modify：`VirtualCursor.cs`（删 `Snap`、`SnapDistance`、`ReleaseDistance`）；`GamepadCursor.cs`；`SubtitleOverlay.xaml.cs`（保存 `HitAreas`，`HitTest` 改用 `WordHitAreas.Find`）；`GamepadCursorView.cs`；`PlayerPage.Gamepad.cs`；`GamepadInput.cs`
- Test：`VirtualCursorTests`（改写两项）；`GamepadCursorTests`（改写含 snap 的 5 项）；`WordHitAreasTests`
- 允许写入：上述文件；architecture-input 第 2、4 节和 architecture-player 3.5“指向范围”、product-design-player UX-DIC-02 的标注。

**Interfaces：**

- Produces：
  - `public static class WordHitAreas { public static IReadOnlyList<CursorBox> Build(IReadOnlyList<CursorBox> words); public static int? Find(double x, double y, IReadOnlyList<CursorBox> areas); }`（`CineGloss.Core.Input`；`Build` 的输出与输入一一对应、顺序相同）。
  - `GamepadCursor.PointedWord`（`WordRef?`，取代 `Snapped`）；`GamepadCursor.SetTargets(IReadOnlyList<CursorTarget> targets, CursorBox? primaryLine)` 签名不变，`CursorTarget.Box` 改为传入指向范围。
  - `SubtitleOverlay.HitAreas`（`IReadOnlyList<(WordRef Word, Rect Area)>`，与 `WordBoxes` 同时更新）。

**失败与回滚：** 纯本地代码任务。若 `CompositionTarget.Rendering` 在没有画面变化时不触发、导致模拟检查里光标不动：改为在 `Rendering` 之外保留 16 ms 定时器作兜底，只在 `Rendering` 超过 50 ms 未触发时由定时器读取，并在“结果”行写明。

**结果：** 完成（`fe248c4`，同一 PR）。

### 实施步骤

- [x] **步骤 1：写测试 `WordHitAreasTests`**
  - `Neighbours_meet_at_gap_midpoint`：同一行两词 `(10,0,50,30)`、`(60,0,100,30)` → 第一个 `Right == 55`，第二个 `Left == 55`。
  - `Line_ends_extend_by_8`：上例第一个 `Left == 2`，第二个 `Right == 108`。
  - `Vertical_spans_whole_line`：同一行 `(10,2,50,28)`、`(60,0,100,30)` → 两个都是 `Top == 0`、`Bottom == 30`。
  - `Separate_lines_do_not_merge`：`Top` 为 0 和 40 的两个词各自成行，互不延伸。
  - `Find_returns_index_or_null`：`Find(55, 15, areas) == 0 或 1`（边界含在内，取第一个），`Find(200, 15, areas) == null`。
- [x] **步骤 2：改写光标测试**：删去 `VirtualCursorTests` 中两项吸附测试（见“全局约束”的例外，由上一步的 `WordHitAreasTests` 取代）。`GamepadCursorTests`：`Snapping_opens_card_immediately` 改名 `Pointing_at_word_opens_card_immediately`（光标坐标落入范围即开卡，且 `X`、`Y` 等于摇杆坐标）；`Closing_card_keeps_it_closed_until_a_new_snap` 改名 `Closing_card_keeps_it_closed_until_another_word`；`Jump_to_first_word_snaps_first_target` 改名 `Jump_to_first_word_points_at_first_target`；`Targets_update_keeps_snap_when_word_still_present` 改名 `Targets_update_keeps_pointed_word_when_still_present`（光标随单词平移的行为保留）；`Targets_without_snapped_word_clear_snap` 改名 `Targets_without_pointed_word_clear_it`。新增 `Near_but_outside_area_points_at_nothing`：离范围 10 px 时 `PointedWord == null`。
- [x] **步骤 3：运行确认失败**

```powershell
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~WordHitAreasTests|FullyQualifiedName~VirtualCursorTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~GamepadCursorTests"
```

- [x] **步骤 4：实现 Core 与 Presentation**：`WordHitAreas` 按 architecture-player 3.5（同一行 = `Top` 相差 < 2 px，行内按 `Left` 排序后两两取空隙中点）；删 `VirtualCursor.Snap` 及两个常量；`GamepadCursor` 删 `snappedIndex`、`SnapOffset`，`X`/`Y` 返回自身坐标，`PointedWord` = `WordHitAreas.Find` 命中的目标，`NotifyIfChanged` 按 `PointedWord` 变化开卡、关卡（逻辑同原吸附）；`JumpToFirstWord` 把坐标放到第一个范围中心。
- [x] **步骤 5：实现 App.Windows**：`SubtitleOverlay.OnLayoutUpdated` 在得到单词矩形后用 `WordHitAreas.Build` 算 `HitAreas`；`HitTest` 改为在 `HitAreas` 上 `Find`；`PlayerPage.UpdateCursorTargets` 传 `HitAreas`；`UpdateLookupHighlight` 改读 `PointedWord`；`GamepadCursorView` 只保留白色填充（`#CCFFFFFF`）加黑色 1 px 描边，删 `snapped` 画刷；`GamepadInput` 把定时器换成订阅 `CompositionTarget.Rendering`（`UpdateTimerState` 里订阅 / 取消，`OnTick` 逻辑不变，Δt 仍用 `clock.Elapsed`）。
- [x] **步骤 6：重跑步骤 3 的命令确认通过**；`dotnet build source/CineGloss.slnx -c Debug` 无警告。
- [x] **步骤 7：模拟检查**：样片同 T02 步骤 6，`CINEGLOSS_GAMEPAD_EMULATION=1`、`CINEGLOSS_DATA_DIR=E:\watch\tmp\appdata-polish-t03`；到第一条字幕时按 X 暂停。① 鼠标：`MoveCursor` 依次到“bet”中心、“bet”与“against”之间的空隙中点、“against”中心，各截图——判据：三张都有卡片，空隙那张卡片仍是“bet”或已换成“against”，没有关闭。② 手柄：`rstick 0.3 0 400`（从行中央向右）后截图——判据：光标白色、位置不在任何词的正下方 13 px 处（即没有被拽过去），指着的词有高亮和卡片。③ `rstick 0 -0.5 300` 把光标移到字幕下方空白处后截图——判据：卡片关闭。
- [x] **步骤 8：文档**：删去 architecture-input 第 2 节“（目标规则，尚未实现；现为……光标移动不匀）”括号整句，第 4 节开头标注整行；architecture-player 3.5“指向范围”条目的标注；product-design-player 第 4 节标注中的“UX-DIC-02”。
- [x] **步骤 9：自审、提交 `feat: point at words by hit areas and drop gamepad cursor snapping`、PR、合并**；`acceptance.md` A03 登记；填“结果”行。

## T04：查词跟手

**目标与验收：** 打开延迟 100 ms，只在没有卡片时使用；卡片开着时换词立即换卡；指着的词在开卡前就有白色 18% 圆角底，卡片打开时 24%；卡片先定位再 100 ms 淡入；字幕位置按 `SubtitleShiftLock` 锁定；鼠标在字幕区域内移动不唤出控制栏。

**依赖与已知事实：** `PlayerLookup` 打开定时器 200 ms、关闭 250 ms；`PointerAt` 在已有卡片时也重新等待；卡片目标是 `(CueIndex, UnitIndex)`，`LookupCard.Span` 是对应的 `WordSpan`。`SubtitleOverlay.SetControlsVisible` 做 200 ms 位移动画；`PlayerPage` 在控制栏可见性变化时调用它和 `EngineSubtitleLift.SetControlsVisible`。`OnPointerActivity` 无条件 `ReportActivity()`。`PlayerViewModelLookupTests.Card_open_keeps_controls_visible` 推进 200 ms 后断言已开卡，改成 100 ms 后仍成立。

**阅读入口：** `architecture-player.md` 3.5“字幕区域与位置锁定”“查词计时”及高亮一条；`product-design-player.md` UX-DIC-01、UX-DIC-03、UX-DIC-09；`architecture-input.md` 第 1.1 节第 3 条；`source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs` `PointerAt`、`OnOpenTick`；`source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs` `OnPointerActivity`、`OnLookupPropertyChanged`、`PositionCard`、控制栏可见性回调；`SubtitleOverlay.RedrawHighlight`；`LookupCardView.Show`。

**Files：**

- Create：`source/CineGloss.Presentation/Player/SubtitleShiftLock.cs`；`source/tests/CineGloss.Presentation.Tests/Player/SubtitleShiftLockTests.cs`
- Modify：`PlayerLookup.cs`；`SubtitleOverlay.xaml.cs`（高亮样式、`InteractionBounds`）；`LookupCardView.xaml.cs`；`PlayerPage.xaml.cs`、`PlayerPage.Gamepad.cs`
- Test：`PlayerLookupTests`（改写 `Opens_after_200ms`，新增两项）；`SubtitleShiftLockTests`
- 允许写入：上述文件；规格中 UX-DIC-01、UX-DIC-03、UX-DIC-09、UX-PLY-03、architecture-player 3.5 三条、architecture-input 1.1 的标注。

**Interfaces：**

- Consumes：T03 的 `SubtitleOverlay.HitAreas`、`GamepadCursor.PointedWord`。
- Produces：
  - `public sealed class SubtitleShiftLock { public SubtitleShiftLock(bool controlsVisible); public bool Raised { get; } public event EventHandler? Changed; public void SetControlsVisible(bool value); public void SetPointerInside(bool value); public void SetCursorInside(bool value); public void SetCardOpen(bool value); }`（`CineGloss.Presentation.Player`）。
  - `PlayerLookup.HoveredSpan`（`WordSpan?`，可观察属性；由 `hoveredTarget` 按与 `Card.Span` 相同的单元换算得到）。
  - `SubtitleOverlay.InteractionBounds`（`Rect?`，字幕层坐标，`LinesHost` 范围四周扩 24 px；没有字幕时 `null`）。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`0105029`，另有 `054c84d` 修正开卡唤出控制栏，见记录“实施中的偏差”）。

### 实施步骤

- [x] **步骤 1：写测试**
  - `PlayerLookupTests.Opens_after_200ms` 改名 `Opens_after_100ms`：99 ms 未开、100 ms 开。新增 `Switches_immediately_while_card_open`：开卡后 `PointerAt` 另一个词，不推进时间，`Card` 已是新词。新增 `Hovered_span_updates_before_card_opens`：`PointerAt` 后立即 `HoveredSpan` 等于该词的 `WordSpan`，`Card` 仍为 `null`；`PointerAt(null)` 后 `HoveredSpan == null`。
  - `SubtitleShiftLockTests`：`Follows_controls_when_unlocked`；`Pointer_inside_freezes_position`（上移状态下 `SetPointerInside(true)`，再 `SetControlsVisible(false)` → 仍 `Raised`；`SetPointerInside(false)` → 变为 `false` 并发 `Changed`）；`Card_open_freezes_lowered_position`（下移状态下开卡后控制栏出现 → 仍不上移）；`Cursor_and_pointer_are_independent`（两个都为真时解除其一仍锁定）；`Changed_fires_only_on_change`。
- [x] **步骤 2：运行确认失败**

```powershell
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerLookupTests|FullyQualifiedName~SubtitleShiftLockTests"
```

- [x] **步骤 3：实现 Presentation**：`PlayerLookup` 打开定时器 100 ms；`PointerAt` 在 `Card is not null` 且新目标非空、不同于当前卡片目标时直接 `OpenCard`（同 `OpenAt` 的路径），否则照旧走定时器；维护 `HoveredSpan`。`SubtitleShiftLock` 按接口实现：锁定条件 = 指针、光标、卡片任一为真；锁定期间记下最新的控制栏状态，解锁时 `Raised` 取它。
- [x] **步骤 4：实现 App.Windows**：
  - `SubtitleOverlay`：`HighlightBrush` 改为白色，`Border` 圆角 7、左右各外扩 5 px、上下同单词矩形；新增 `SetHighlight(WordSpan? span, bool strong)`，`strong` 为真时不透明度 0.24 否则 0.18，新出现时用 100 ms `DoubleAnimation` 从 0 淡入（“减少动画”时直接设）；计算并公开 `InteractionBounds`。
  - `PlayerPage`：高亮 = `displayedCard?.Span`（strong）?? `PointedWord`/`HoveredSpan`（不 strong）；新建 `SubtitleShiftLock`，控制栏可见性变化、卡片开关、指针与光标是否在 `InteractionBounds` 内都喂给它，`Changed` 时用 `Raised` 调 `SubtitlesView.SetControlsVisible` 和 `subtitleLift?.SetControlsVisible`；`OnPointerActivity` 中，指针换算到字幕层坐标后在 `InteractionBounds` 内时不调用 `ReportActivity()`（`PointerPressed` 仍调用）。
  - `LookupCardView`/`PlayerPage.OnLookupPropertyChanged`：卡片从无到有时先 `Opacity = 0` 显示，等 `SizeChanged` 拿到非零高度并 `PositionCard` 后 100 ms 淡入到 1；已开卡换词时直接更新内容和位置，不重放淡入。
- [x] **步骤 5：重跑步骤 2 的命令确认通过**；再跑 `--filter "FullyQualifiedName~PlayerViewModelLookupTests|FullyQualifiedName~GamepadCursorTests"`；`dotnet build source/CineGloss.slnx -c Debug` 无警告。
- [x] **步骤 6：文档**：删去规格中本任务条目的标注：product-design-player 第 1 节标注里的“UX-PLY-03 的‘操作’范围”、第 4 节标注里剩下的 UX-DIC-01、UX-DIC-03、UX-DIC-09（第 4 节标注删空则删整行）；architecture-player 3.5 三条的标注；architecture-input 第 1.1 节标注整行。
- [x] **步骤 7：样片检查**：样片同 T02 步骤 6，`CINEGLOSS_DATA_DIR=E:\watch\tmp\appdata-polish-t04`。① 播放中鼠标移到“bet”上，0.05 秒内截图——判据：有白色圆角底、还没有卡片；0.3 秒后截图——判据：卡片已出现，位置在单词正上方。② 等控制栏淡出（字幕在低位），鼠标从画面中部直接移到字幕上并在字幕上来回移动 5 秒后截图——判据：控制栏没有出现，字幕仍在低位。③ 鼠标先在画面中部移动唤出控制栏（字幕上移），再移到字幕上停 5 秒后截图——判据：控制栏已淡出但字幕仍在高位。④ 把鼠标移到画面顶部，0.5 秒后截图——判据：字幕回到低位。
- [x] **步骤 8：自审、提交 `feat: make word lookup follow the pointer smoothly`、PR、合并**；`acceptance.md` A04 登记；填“结果”行。

## T05：模糊遮挡译文

**目标与验收：** 设置“原文模式下的译文”默认“模糊遮挡”；原文模式下已翻译的句子显示读不出的模糊译文；鼠标或光标指向（范围加 8 px）即变清楚，离开 300 ms 后恢复；T / 手柄 A 切换并保持到句子结束；未翻译的句子不显示模糊行，按键显示状态小字；模糊遮挡时不显示“译”按钮；“按需显示”保持现有行为；“手动暂停时自动显示译文”在两种方式下都生效。

**依赖与已知事实：** `SubtitleLinePresenter.Present(cue, mode, translation, isTranslating, revealed)`；`LineTranslationReveal` 管按键揭开和暂停揭开；`PlayerSubtitles` 构造时读 `settings.Current.Subtitle` 存在 `Style`。`TextShadow.Attach` 用 `DropShadow` + `GetAlphaMask` 给译文画黑色描边。`UpdateRevealButton` 决定“译”按钮。`JsonSettingsStore` 用 `JsonStringEnumConverter(CamelCase)`，并对非法枚举回退默认。设置页“字幕”组已有字号、离底部距离、手动暂停时自动显示译文三类控件。

**阅读入口：** `architecture-player.md` 3.4“模糊遮挡”；`product-design-player.md` 第 2.1 节；`product-design-settings.md` 字幕组；`source/CineGloss.Presentation/Player/Subtitles/SubtitleLinePresenter.cs`；`source/CineGloss.Presentation/Player/Translation/LineTranslationReveal.cs`；`source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml.cs` `Rebuild`、`WrapWithShadow`；`source/CineGloss.App.Windows/Controls/TextShadow.cs`；`PlayerPage.UpdateRevealButton`、`UpdateHover`；`SettingsViewModel.ShowTranslationOnManualPause` 的写法。

**Files：**

- Modify：`AppSettings.cs`（`public enum OriginalModeTranslation { Blur, OnDemand }`；`SubtitleSettings.OriginalModeTranslation` 默认 `Blur`）；`JsonSettingsStore.cs`（非法值回退 `Blur`）；`SettingsViewModel.cs`（`OriginalModeTranslation` 属性和 `OriginalModeTranslationOptions`：“模糊遮挡”“按需显示”）；`SettingsPage.xaml(.cs)`（字幕组 `ComboBox`，说明文字按 product-design-settings；“手动暂停时自动显示译文”加说明）；`SubtitleLinePresenter.cs`（`SubtitleLine` 末尾加 `bool TranslationBlurred = false`；`Present` 加参数 `OriginalModeTranslation originalModeTranslation = OriginalModeTranslation.OnDemand`）；`PlayerSubtitles.cs`（传 `Style.OriginalModeTranslation`）；`SubtitleOverlay.xaml.cs`（模糊层、`TranslationAreas`、`SetTranslationRevealed`）；`TextShadow.cs`（返回可开关的句柄）；`PlayerPage.xaml.cs`（指向揭开、“译”按钮条件）；`PlayerPage.Gamepad.cs`（光标指向揭开）
- Test：`SubtitleLinePresenterTests`、`LineTranslationRevealTests`、`source/tests/CineGloss.Presentation.Tests/Settings/SettingsViewModelTests.cs`、`source/tests/CineGloss.Infrastructure.Tests/Storage/JsonSettingsStoreTests.cs`
- 允许写入：上述文件；规格中 UX-SUB-06、UX-SUB-16～18、5.1 与 5.3 中 A / T 键、settings 字幕组“原文模式下的译文”与“减少动画”说明里“模糊过渡”、architecture-player 3.4“模糊遮挡”的标注。

**Interfaces：**

- Produces：`OriginalModeTranslation`；`SubtitleLine.TranslationBlurred`；`SubtitleOverlay.TranslationAreas`（`IReadOnlyList<(int CueIndex, Rect Area)>`，字幕层坐标，已含 8 px 外扩）；`SubtitleOverlay.SetPointedTranslation(int? cueIndex)`（指向揭开哪一句，`null` 表示都不揭开；离开 300 ms 的延迟由 `PlayerPage` 用一个 `DispatcherQueueTimer` 做）。

**失败与回滚：** 纯本地代码任务。模糊强度预案见步骤 8。

**结果：** 完成（`f3bb4fb`，模糊强度未用预案）。

### 实施步骤

- [x] **步骤 1：写测试**
  - `SubtitleLinePresenterTests`：`Blur_style_blurs_translated_line_in_original_mode`（`Translation` 非空且 `TranslationBlurred`）；`Blur_style_reveals_when_revealed`（`revealed: true` → `TranslationBlurred == false`）；`Blur_style_hides_untranslated_line`（无译文、未揭开 → `Translation == null`、`StatusText == null`）；`Blur_style_shows_status_when_revealed_untranslated`（→ `StatusText == "未翻译"` 或 `"翻译中…"`）；`Bilingual_is_never_blurred`。
  - `JsonSettingsStoreTests.Original_mode_translation_defaults_to_blur_and_round_trips`：新文件默认 `Blur`；写 `OnDemand` 后重读相等；JSON 里写非法字符串时回退 `Blur`。
  - `SettingsViewModelTests.Original_mode_translation_updates_settings`。
  - `LineTranslationRevealTests`：现有测试不变，确认在两种方式下行为一致（不新增）。
- [x] **步骤 2：运行确认失败**

```powershell
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~SubtitleLinePresenterTests|FullyQualifiedName~SettingsViewModelTests|FullyQualifiedName~LineTranslationRevealTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~JsonSettingsStoreTests"
```

- [x] **步骤 3：实现设置与呈现**：按 Files 加枚举、属性、回退、设置行；`Present` 在 `mode == Original && originalModeTranslation == Blur` 时：有译文且未揭开 → `TranslationBlurred = true` 带译文；有译文且揭开 → 清楚的译文；无译文且揭开 → 状态小字；无译文且未揭开 → 只有原文。
- [x] **步骤 4：实现模糊层**：`TextShadow.Attach` 返回 `TextShadowHandle`（`SetVisible(bool)`，切换描边容器的 `Opacity`）。`SubtitleOverlay.Rebuild` 对 `TranslationBlurred` 的行：文字 `Opacity = 0`，描边隐藏，在同一个宿主里加一层 `SpriteVisual`，其 `Shadow` 为 `DropShadow { Mask = text.GetAlphaMask(), Color = #FFE9A8, BlurRadius = 12, Opacity = 0.85, Offset = 0 }`，大小随宿主。揭开（按键揭开走 `TranslationBlurred = false` 重建；指向揭开走 `SetPointedTranslation`）：用合成 `ScalarKeyFrameAnimation` 150 ms 把文字可见度到 1、模糊层 `Opacity` 到 0、描边恢复；恢复模糊反向；“减少动画”时直接设值。按 architecture-player 3.4 计算 `TranslationAreas`。
- [x] **步骤 5：实现指向与按钮**：`PlayerPage.UpdateHover` 和光标变化时，把指针或光标坐标换算到字幕层，在 `TranslationAreas` 内就 `SetPointedTranslation(该句)`，离开后启动 300 ms 定时器再 `SetPointedTranslation(null)`；`UpdateRevealButton` 在 `OriginalModeTranslation == Blur` 时始终隐藏按钮。
- [x] **步骤 6：重跑步骤 2 的命令确认通过**；`dotnet build source/CineGloss.slnx -c Debug` 无警告。
- [x] **步骤 7：文档**：删去规格中本任务条目的标注（product-design-player 第 2.1 节标注整行、第 5.1 节和第 5.3 节标注中 A / T 键部分，删空则删整行；settings 标注中的“原文模式下的译文”和“模糊过渡”；architecture-player 3.4“模糊遮挡”）。
- [x] **步骤 8：真实片源检查（含模糊预案）**：按全局约束复制 `tmp/appdata-polish-t05-real`，打开 S05E02，显示模式为原文，跳到 10:00 附近已翻译的句子并暂停。① 截图 `t05-blur` 后用 `Read` 放大查看译文行——判据：看得出有一行淡黄色，认不出任何汉字，没有黑色轮廓。认得出时依次把 `BlurRadius` 改为 16、20 重试；20 仍认得出时在下层再叠一层同样的 `DropShadow`（两层各 0.6 不透明）重试；仍认得出则按“执行授权”第 3 条停下。② 鼠标移到译文行上截图——判据：译文清楚、原文单词没有高亮或卡片。③ 鼠标从译文行移到原文“下方 30 px 之外”，0.5 秒后截图——判据：恢复模糊。④ 按 T 截图——判据：清楚；按 D（下一句）后截图——判据：新句子模糊。⑤ 鼠标移到原文上——判据：没有“译”按钮。⑥ 设置里改为“按需显示”回到播放页——判据：译文行消失，鼠标移到原文上出现“译”按钮。
- [x] **步骤 9：自审、提交 `feat: blur line translations in original mode by default`、PR、合并**；`acceptance.md` A05 登记；填“结果”行。

## T06：句子条与翻译红点

**目标与验收：** 进度条不再按翻译状态着色；进度条下方显示句子条（UX-PLY-06）；设置“显示句子条”（默认开）和“句子条位置”（默认跟随控制栏）生效；常驻时控制栏淡出后句子条留在底部、字幕在它上方；点击一段跳到该句；翻译停止或结束且有失败批次时翻译按钮显示红点。

**依赖与已知事实：** `PlayerPage.ProgressSegments`（`Canvas`）和 `DrawProgressSegments` 画翻译着色；`TranslationPanelViewModel.Segments` 同时供翻译过程页（`TranslationPanel.DrawSegments`）使用，保留。`ControlDot { None, Running, Done }`。`PlayerViewModel.JumpToCue(int)` 已存在。`PlayerSubtitles.Timeline.Cues` 已按开始时间排序。

**阅读入口：** `architecture-player.md` 3.4“句子条”；`product-design-player.md` UX-PLY-02、UX-PLY-06；`product-design-player-translation.md` UX-TRN-01；`product-design-settings.md` 字幕组；`PlayerPage.xaml` `Controls` 网格；`PlayerPage.xaml.cs` `DrawProgressSegments`、`OnTranslationPanelChanged`（第 300～350 行一带）；`TranslationPanelViewModel` 中 `Dot` 的赋值（第 300～315 行一带）。

**Files：**

- Create：`source/CineGloss.Presentation/Player/Subtitles/CueStripWindow.cs`（含 `CueStripSegment`）；`source/CineGloss.App.Windows/Controls/CueStripView.cs`；`source/tests/CineGloss.Presentation.Tests/Player/CueStripWindowTests.cs`
- Modify：`AppSettings.cs`（`public enum CueStripPlacement { WithControls, Always }`；`SubtitleSettings.ShowCueStrip = true`、`CueStripPlacement = WithControls`）；`JsonSettingsStore.cs`；`SettingsViewModel.cs`；`SettingsPage.xaml(.cs)`（开关和下拉框，开关关时下拉框 `IsEnabled = false`）；`PlayerPage.xaml(.cs)`（删 `ProgressSegments` 及其画法和画刷中只为它用的部分，加 `CueStripView`）；`TranslationPanelViewModel.cs`（`ControlDot.Failed`）；`PlayerPage.xaml.cs` 红点画刷
- Test：`CueStripWindowTests`；`TranslationPanelViewModelTests` 新增一项；`SettingsViewModelTests`、`JsonSettingsStoreTests` 新增
- 允许写入：上述文件；规格中 UX-PLY-02、UX-PLY-06、UX-TRN-01 红点、settings 句子条两行、architecture-player 3.4“句子条”的标注。

**Interfaces：**

- Produces：`public sealed record CueStripSegment(int CueIndex, double Start, double End, bool IsCurrent);` `public static class CueStripWindow { public static readonly TimeSpan HalfSpan; public static IReadOnlyList<CueStripSegment> Build(IReadOnlyList<Cue> cues, TimeSpan now, TimeSpan halfSpan); }`（`HalfSpan` = 30 秒）；`CueStripView.CueClicked`（`event Action<int>?`）、`CueStripView.Update(IReadOnlyList<CueStripSegment> segments)`；`ControlDot.Failed`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`06a796f`）。

### 实施步骤

- [x] **步骤 1：写测试**
  - `CueStripWindowTests`：`Includes_only_cues_intersecting_window`（`now = 60 s`，条目 [20,25)、[29,32)、[59,62)、[89,91)、[95,96) → 返回后四个中的前三个，[20,25) 和 [95,96) 不在内）；`Positions_are_fractions_clipped_to_window`（[29,32) → `Start == 0`、`End == (32−30)/60`；[59,62) → `Start == 29/60`）；`Marks_cue_containing_now_as_current`；`Empty_when_no_cues`。
  - `TranslationPanelViewModelTests.Failed_batches_show_failed_dot`：翻译结束且有失败批次 → `Dot == ControlDot.Failed`；全部成功 → `Done`。
  - `SettingsViewModelTests.Cue_strip_settings_update`；`JsonSettingsStoreTests.Cue_strip_settings_default_and_fallback`（默认 `true` / `WithControls`，非法枚举回退 `WithControls`）。
- [x] **步骤 2：运行确认失败**

```powershell
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~CueStripWindowTests|FullyQualifiedName~TranslationPanelViewModelTests|FullyQualifiedName~SettingsViewModelTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~JsonSettingsStoreTests"
```

- [x] **步骤 3：实现 Presentation 与设置**：`CueStripWindow.Build` 用二分查找找第一个 `End > now − halfSpan` 的条目，向后取到 `Start ≥ now + halfSpan` 为止；`TranslationPanelViewModel` 在原来给 `Done` 或 `None` 的分支里，有失败批次且不在进行中时给 `Failed`；设置三件套照 T05 写法。
- [x] **步骤 4：实现视图**：`CueStripView`（`Canvas`，高 13 px，段高 5 px 垂直居中，圆角 2.5，普通 `#38FFFFFF`、当前 `#D9FFFFFF`、悬停 `#80FFFFFF`，正中 2 px 白色竖线高 13 px；`Update` 复用已有 `Border`，多余的折叠，不足时新建；点击按 `X / 宽度` 找到所在段发 `CueClicked`）。`PlayerPage`：删 `ProgressSegments`；在原位置（`Controls` 第 1 行）放 `CueStripView`；“常驻”时另一个实例放在 `VideoStage` 底部（`VerticalAlignment=Bottom`、`Margin="24,0,24,12"`），只在控制栏隐藏时可见；可见的实例才订阅 `CompositionTarget.Rendering`，每帧用 `CueStripWindow.Build(timeline.Cues, viewModel.Subtitles.Position, CueStripWindow.HalfSpan)` 更新；`CueClicked` → `viewModel.JumpToCue`。没有字幕或 ASS 原样模式时都隐藏。常驻且控制栏隐藏时，`SubtitleOverlay` 的低位底边距加 25 px（让字幕在句子条上方）。红点：`ControlDot.Failed` 用 `#FF6B6B`。
- [x] **步骤 5：重跑步骤 2 的命令确认通过**；`dotnet build source/CineGloss.slnx -c Debug` 无警告。
- [x] **步骤 6：文档**：删去规格中本任务条目的标注（product-design-player 第 1 节标注整行；product-design-player-translation 第 1 节标注整行；settings 标注整行；architecture-player 3.4“句子条”）。
- [x] **步骤 7：真实片源检查**：复制 `tmp/appdata-polish-t06-real`，打开 S05E02，播放中晃动鼠标唤出控制栏。① 截图——判据：进度条为灰色、没有绿色条；下方有句子条，正中竖线落在当前句（较亮的一段）上。② 点句子条右侧某段，截图——判据：字幕换成那一句。③ 设置改“常驻”，回到播放等控制栏淡出后截图——判据：底部仍有句子条，字幕在它上方不重叠。④ 连续播放 60 秒，期间每 20 秒截图一次——判据：句子条各段随时间左移、当前段始终在竖线下；流畅程度记“未验证（T07 用户检查）”。⑤ 设置关闭“显示句子条”——判据：句子条消失，“句子条位置”变灰。
- [x] **步骤 8：自审、提交 `feat: replace translation-colored progress with a cue strip`、PR、合并**；`acceptance.md` A06 登记；填“结果”行。

## T07：用户真机检查与收尾

**目标与验收：** 用户用真鼠标、真手柄在真实片源上完成 `acceptance.md` 的 U01～U05，结果如实登记；规格里本计划相关的“目标规则，尚未实现”全部删除；`status.md` 更新。

**依赖与已知事实：** T01～T06 已合并到 `main`。

**阅读入口：** `acceptance.md`；本计划“规格”所列文档。

**Files：**

- Modify：`docs/tasks/2026-11-30-subtitle-lookup-polish/acceptance.md`、`record.md`（开头写 3～5 行摘要）、`docs/status.md`、本计划
- 允许写入：上述文件。

**Interfaces：** 不适用。

**失败与回滚：** 用户检查不通过的项登记为“失败”并写明现象，在 `status.md`“未完成”里加一条，不在本计划内返工；本计划照常结束。

**结果：** 完成。规格中本计划相关的标注已全部删除；用户检查 U01～U05 全部通过（U01、U02 在控制栏唤出范围改为边缘 16px 后复查）；PR #65 在唤出范围修正之前已被 squash 合并（`2d9b118`），之后的修正和收尾文档改由 PR #66 合并，没有单独推送到 `main`。

### 实施步骤

- [x] **步骤 1：检查标注**：在规格所列文档里搜索“目标规则，尚未实现”，确认与本计划相关的都已删除；遗漏的删除并说明是哪个任务漏的。
- [x] **步骤 2：把 U01～U05 的检查清单发给用户**（清单已写在 `acceptance.md`），等待用户回报；按回报登记“通过 / 失败 / 未验证”和日期。
- [x] **步骤 3：收尾**：`record.md` 开头写 3～5 行摘要；`status.md` 从“进行中任务”移除本任务，失败或未验证项写进“未完成”；提交 `docs: close subtitle and lookup polish task` 直接推送到 `main`；本计划状态改为“已完成（日期，最终 SHA）”，随该提交一起。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。T07 步骤 2 需要用户回报，属于计划内的等待。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态（分支、PR、`main` 上的提交），确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：每个代码任务在自己的 `polish/*` 分支上提交，合并方式见“全局约束”。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 尚未入库的本计划集文件，以及计划要求的状态文档改动，在开始 T01 之前作为一个只改文档的提交直接推送到 `main`。
  - 计划状态补 SHA、勾选复选框这类登记，并进下一个提交，不单独提交；最后一次登记随 T07 的提交。
  - 未列入执行授权的推 tag、发布或部署不执行。
