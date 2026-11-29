# M5 手柄实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 只用 Xbox 协议手柄就能操作全部已有界面：播放页观看状态的快捷键（INP-02）、菜单状态与右侧面板（含从手柄开始翻译）、右摇杆虚拟光标查词（INP-03）、首页 / 最近观看 / 设置页的方向焦点导航与焦点描边（UX-NAV-09、UX-VIS-03）；浏览页的键盘方向键导航（INP-01 的键盘部分）；设置页加“手柄”组（只读按键表、光标速度）。

**架构：** Core `CineGloss.Core.Input` 放平台无关的纯逻辑：扩展后的 `InputCommand`、手柄读数与按键边沿（`GamepadInterpreter`）、“上下文 × 按键 → 动作”映射表（`GamepadBindings`）、虚拟光标算法（`VirtualCursor`）。Presentation 放可测的状态：播放页焦点区域（`PlayerFocus`）、光标与吸附（`GamepadCursor`）、只读按键表（`GamepadKeyTable`）。App.Windows 用 WGI 读手柄（`GamepadInput`，含开发用的模拟管道），把边沿事件按页面路由（`IGamepadHandler`），用 `FocusDriver` 在 XAML 里移动焦点和“按下”控件。

**技术栈：** .NET SDK 10.0.404；WinUI 3 `Microsoft.WindowsAppSDK` 1.8.260921001（App.Windows 目标 `net10.0-windows10.0.19041.0`，WGI 来自 Windows SDK 投影）；`CommunityToolkit.Mvvm` 8.4.2；测试 `xunit.v3` 4.0.3。**M5 不新增 NuGet 包。**

**规格：**

- 输入方案：`E:\watch\docs\architecture\architecture-player.md` 第 5 节（v1.17，本计划规划时改写）；
- 按键与交互：`E:\watch\docs\product-design\product-design-player.md` 第 3 节 UX-SUB-14、第 4 节 UX-DIC-02、第 6 节（v1.4，本计划规划时改写）；`E:\watch\docs\product-design\product-design.md` 第 1.3 节 UX-NAV-07、UX-NAV-09，第 2.4 节 UX-VIS-03，第 4 节“手柄”组（v1.3）；
- 需求：`E:\watch\docs\requirements.md` INP-01～INP-03、NFR-01；
- 调研：`E:\watch\docs\tasks\2026-11-27-tech-selection\research\T03-gamepad-input.md`、`T14-embedding-test.md`；
- 本计划“规格依据”节记录会话中定下、规格里没写的决定。

**计划形式：** 单文件计划。

**执行方式：** 当前会话串行执行（默认）。T02～T04 都依赖 T01 的接口，T03 依赖 T02 的 `FocusDriver`，并且多个任务改同一批文件（`PlayerPage`、`PlayerViewModel`、`SettingsPage`、`AppSettings.cs`）；每个任务的 PR 合并后才开始下一个。T05 需要用户用真手柄检查。

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-29-m5-gamepad\plan\plan.md`

**创建时间：** 2026-11-29 11:20（UTC+08:00）

**计划状态：** 已完成（2026-11-29，最终 SHA a9e63d5）

## 规格依据

### 会话中定下的决定（2026-11-29，用户：“全部按建议”）

1. **右侧面板用手柄操作**：面板打开后焦点进入当前标签页；方向键和左摇杆在面板内按方向移动焦点，A 确认，B 关闭面板，LB / RB 切换“字幕列表”“翻译过程”两个标签页（面板里 LB / RB 不再快退快进）。从控制栏的翻译按钮打开时，焦点落在翻译过程页的主按钮上。
2. **文本框**：手柄可以把焦点移到接口地址、Key、模型名和数字框上，开关、下拉、展开都能用手柄操作；输入文字需要键盘，不做屏幕键盘。
3. **观看状态的快捷键唤出控制栏**：手柄按键和键盘一样调用 `ReportActivity()`，控制栏短暂出现；右摇杆移动光标不算活动，不唤出控制栏。
4. **查词光标**：第一次出现在当前原文行中央，之后记住上次位置，范围限制在视频区内；A 立即打开卡片，不等 0.2 秒；卡片已打开且吸附的词没变时再按 A 关闭卡片；吸附的词变化或不再吸附时关闭由光标打开的卡片；卡片打开期间光标不自动隐藏；鼠标一动就隐藏手柄光标。
5. **菜单状态**：按 ≡ 后焦点落在“播放 / 暂停”；再按 ≡ 也退出菜单状态；进度条和音量按钮不参与手柄焦点；菜单状态下只有方向键、左摇杆、A、B 改变含义，X / Y / LB / RB / LT / RT / ⧉ 仍是快捷键。
6. **连发与 RT**：方向键和左摇杆方向按住 400 ms 后每 100 ms 连发一次，只用于焦点移动和音量；换句、快进、切换显示模式不连发。RT 固定 2.0×，按住期间顶部提示 `2× 播放中`。
7. **焦点路线**：应用自己驱动焦点。方向用 `FocusManager.TryMoveFocus`，A 用自动化接口（Invoke、Toggle、ExpandCollapse、SelectionItem），B 先关弹出层再走返回；不注入键盘事件，不开启 `GamepadKeyRouting`。T02 开头先在设置页逐项试验，个别控件类型不行时按 T02 的预案表改为直接处理。
8. **接口**：`InputCommand` 加方向和按下 / 松开；手柄映射按“上下文 × 按键 → 动作”组织并写在代码里；设置里的只读按键表从映射表生成并由测试保证一致。
9. **拆分 `PlayerPage`**：手柄路由放 `PlayerPage.Gamepad.cs`，光标绘制放 `GamepadCursorView`，焦点逻辑放 `FocusDriver`，判断逻辑放 Presentation；M5 结束时 `PlayerPage.xaml.cs` 不超过 960 行（规划时 921 行）。
10. **任务拆分**：roadmap 的 `m5/focus-nav` 拆成浏览页焦点（`m5/focus-nav`）和播放页菜单与面板（`m5/player-menu`）两个任务，光标任务放最后，和用户调手感合并。
11. **浏览页 6.2 的范围**：M5 做方向键 / 左摇杆、A、B、LB / RB 切换左侧导航、≡ 打开设置、最近观看里按 X 弹出“删除这条记录”；Y 搜索和详情页切季随 M6 的页面实现。

### 规划时补定的细节（规格没写，按此执行）

| 项 | 决定 |
| --- | --- |
| 读取频率 | `DispatcherQueueTimer`，间隔 16 ms，界面线程；只在窗口激活且有手柄（或开启模拟）时运行。每帧 Δt 用 `Stopwatch`，光标算法内部最大取 50 ms |
| 选哪个手柄 | 启动时取 `Gamepad.Gamepads` 的第一个；`GamepadAdded` 时没有当前手柄就用新的；当前手柄 `GamepadRemoved` 时释放持续动作、改用列表里剩下的第一个或无。WGI 事件在后台线程，经 `DispatcherQueue.TryEnqueue` 回界面线程 |
| 扳机与左摇杆 | 扳机 ≥ 0.5 按下、< 0.3 松开。左摇杆幅度 `r = hypot(x, y)`：`r ≥ 0.5` 时按主轴（`|x| ≥ |y|` 取左右，否则取上下；WGI 的 Y 向上为正）得到方向；保持到 `r < 0.3` 才松开；按住期间主轴方向改变且 `r ≥ 0.5` 时先松开旧方向再按下新方向 |
| 连发 | 只有 `DPadUp/Down/Left/Right`、`LeftStickUp/Down/Left/Right` 会产生 `Repeated`：按下后 400 ms 第一次，之后每 100 ms；一次 `Update` 最多发一个 `Repeated`，不补发 |
| 事件顺序 | 一次 `Update` 先发所有 `Released`，再发 `Pressed`，最后 `Repeated`；同类按 `GamepadControl` 枚举顺序 |
| 基线 | `Reset()` 后的下一次 `Update`：当时处于按下的控件全部记为“压住”，不发事件；它们松开时也不发事件；松开后再按才发 `Pressed` |
| 释放时机 | 窗口失活、当前手柄断开、`MainWindow.RootFrame` 换页时：对当前处理者调用 `ReleaseGamepad()`，再 `interpreter.Reset()`。重新激活时也 `Reset()` |
| 路由 | `MainWindow` 持有唯一的 `GamepadInput`，把事件交给 `RootFrame.Content`（`PlayerPage` 或 `ShellPage`），二者实现 `IGamepadHandler`。右摇杆读数每帧经 `OnGamepadFrame` 交给处理者 |
| RT 临时倍速 | 按下：记住当前倍速，`engine.SetSpeed(2.0)`，`Toast = "2× 播放中"` 且不启动提示计时器；松开或 `ReleaseHeldInput()`：恢复记住的倍速，提示仍是 `2× 播放中` 时清空。已在按住状态时再次按下不重复记录 |
| A（观看状态） | 映射为 `Confirm`。`PlayerViewModel` 先交给 `GamepadCursor.Confirm()`（T04），返回 false 时按 `ShowLineTranslation` 处理 |
| 播放页焦点区域 | `PlayerFocusArea`：`Video`（观看，上下文 `PlayerWatch`）、`Controls`（菜单，`PlayerMenu`）、`Panel`（面板，`PlayerPanel`）。≡：`Video` / `Panel` → `Controls`；`Controls` → 面板开着时 `Panel`，否则 `Video`。面板打开（任何方式）→ `Panel`；面板关闭 → `Video`（在 `Controls` 时保持 `Controls`）。`Controls` 期间控制栏不淡出 |
| B 的顺序（播放页） | 先由 `FocusDriver.ClosePopup` 关对话框、弹出菜单、下拉框；然后 `PlayerViewModel.Back()`：卡片 → 控制栏的弹出菜单（`menuOpen`）→ 离开 `Controls` → 关闭面板 → 退出播放页 |
| XAML 焦点跟随区域 | 区域变化且最近一次输入来自手柄时：`Controls` → `PlayButton.Focus(Keyboard)`；`Panel` → `SidePanel.FocusCurrentTab()`；`Video` → `PlayerRoot.Focus(Programmatic)`。键盘或鼠标输入后把“最近输入来自手柄”清掉 |
| 菜单状态的焦点范围 | `TryMoveFocus` 的 `SearchRoot` 为控制栏 `Controls`；`Progress` 和音量按钮设 `IsTabStop="False"`，从而不进入手柄焦点（鼠标照常使用） |
| 弹出菜单 | `FocusDriver.Track(FlyoutBase)` 登记播放页 4 个菜单、翻译面板“更多”、标题栏任务 Flyout、最近观看的“更多操作”菜单。打开时若最近输入来自手柄：`MenuFlyout` 聚焦已勾选的 `RadioMenuFlyoutItem`，没有则第一个可用项；`Flyout` 聚焦内容里第一个可聚焦元素。关闭后若最近输入来自手柄，焦点回到 `flyout.Target` |
| 下拉框 | A 在关闭的 `ComboBox` 上：`IsDropDownOpen = true`，聚焦 `ContainerFromIndex(max(SelectedIndex, 0))`。打开时上下键聚焦前后一项（不循环），左右键不动；A 设 `SelectedIndex` 为该项并关闭，焦点回到下拉框；B 只关闭、不改选择 |
| 浏览页无焦点时 | 方向键或 A 到来时，若焦点不在外壳范围内（或为空，或在外壳根上）：只放置焦点、不移动——内容区第一个可聚焦元素（`FocusManager.FindFirstFocusableElement(ContentFrame)`），没有时为当前页的导航按钮 |
| LB / RB（浏览页） | 导航顺序：首页、最近观看、设置；到两端不循环；切换后把焦点放到新页内容区第一个可聚焦元素（`DispatcherQueue` 低优先级入队，等页面加载） |
| X（最近观看） | 焦点在某一行（行本身或行里的“删除”按钮）时，在该行弹出 `MenuFlyout`，唯一一项 `删除这条记录`，效果同“删除”按钮；其他位置无反应 |
| 对话框 | `ContentDialog` 打开时它就是焦点范围；B 调 `Hide()`，结果等同“取消 / 关闭”按钮 |
| 焦点描边 | `FocusVisuals.Attach()`：订阅 `FocusManager.GotFocus`，对获得焦点的 `FrameworkElement` 设 `FocusVisualPrimaryBrush` 黑色、`FocusVisualSecondaryBrush` 白色、两个厚度都为 2；`App` 构造时 `FocusVisualKind = FocusVisualKind.HighVisibility`。手柄移动后焦点状态必须是 `Keyboard`（不是时补一次 `Focus(FocusState.Keyboard)`） |
| 浏览页键盘 | `ShellPage` 根 `Grid` 设 `XYFocusKeyboardNavigation="Enabled"`，方向键走 XAML 自带的方向导航；Enter / Space 由控件自己处理；Esc 返回已有 |
| 字幕列表自动滚动 | 焦点在 `CueList` 内时和鼠标停在列表上一样，暂停自动滚到当前句 |
| 光标速度 | `GamepadCursorSpeed`：慢 600、中 1000、快 1600（逻辑像素 / 秒，摇杆推满时）；默认中。T05 按用户手感可改这三个数，改动同步到 architecture-player 5.4 |
| 光标显示 | 直径 18 px 的圆，未吸附时白色 80% 不透明、1 px 黑色描边；吸附时蓝色 `#4C7DFF`，圆心在单词矩形下边缘下方 13 px、水平居中。未吸附时画在逻辑位置。吸附的单词用已有的高亮（`SetHighlight`），卡片打开时高亮卡片的范围 |
| 光标首次位置 | 当前原文行（`SubtitleOverlay.PrimaryOriginalBounds()`，换算到视频区）中心；没有原文行时为视频区宽度一半、高度 80% 处。光标出现（第一次或隐藏后再次出现）的那一帧只放置、不移动，从下一帧开始移动 |
| 光标可用条件 | 只在 `PlayerWatch` 上下文且 `PlayerLookup.IsAvailable` 时响应右摇杆和按下右摇杆；按下右摇杆时没有可查的词则无反应 |
| 手柄模拟（开发用） | 环境变量 `CINEGLOSS_GAMEPAD_EMULATION=1` 时，`GamepadEmulationServer` 在命名管道 `CineGloss.GamepadEmulation` 上逐行读取 UTF-8 命令：`down <控件>`、`up <控件>`（控件名同 `GamepadControl` 的按钮项，扳机按下为 1.0、松开为 0.0）、`rstick <x> <y>`、`lstick <x> <y>`（WGI 方向约定）。模拟状态与真实读数合并（按钮取或，摇杆和扳机取绝对值较大者），同样只在窗口激活时生效，并让读取定时器在没有真手柄时也运行。脚本 `scripts/Send-Gamepad.ps1 -Commands <字符串数组>` 支持 `press <控件>`（down，80 ms，up）、`hold <控件> <毫秒>`、`rstick <x> <y> <毫秒>`、`lstick <x> <y> <毫秒>`（到时回 0 0）、`wait <毫秒>`，每条命令之间间隔 60 ms。未设环境变量时不建管道 |
| 系统文件选择框 | 首页“打开文件”弹出的系统对话框不能用手柄操作（不是 XAML）；记进 record.md 作为已知限制，S2 场景靠 M6 的媒体库 |

### 规划时核实的事实（2026-11-29，main `b7a34c3`，工作区干净）

- **输入代码**：`InputAction`（21 项）和 `InputCommand(Action, Amount)` 在 `source/CineGloss.Core/Input/InputAction.cs`；`KeyboardBindings.Default` 是 `FrozenDictionary<KeyChord, InputCommand>`，测试 `KeyboardBindingsTests` 用 `new InputCommand(action, amount)` 比较，新增参数带默认值后不受影响。
- **播放页**：`PlayerPage.xaml.cs` 921 行。`OnPreviewKeyDown` 把键盘转成命令交给 `PlayerViewModel.Handle(InputCommand) → PlayerViewAction`，再 `ApplyAction`；`PlayerViewAction` 只有 `None、CloseMenu、ExitPlayer、ToggleFullScreen`。`PlayerViewModel.Back()` 顺序：卡片 → `menuOpen` → 面板 → 退出。`Handle` 开头调 `ReportActivity()`；`Handle` 还没处理 `Confirm`、`TemporarySpeedUp`、`ToggleControls`、`PointFirstWord`。弹出菜单 `ModeMenu`、`AudioMenu`、`SpeedMenu`（`MenuFlyout`，打开时在 `OnFlyoutOpening` 里重建项目）和 `VolumeFlyout`（`Flyout` 内竖向 `Slider`）；`OnFlyoutClosed` 把焦点交回 `PlayerRoot`。`OnRootLosingFocus` 防止焦点落到页面外。控制栏按钮：`PlayButton`、`PrevCueButton`、`NextCueButton`、音量（无名字）、`ModeButton`、`AudioButton`、倍速（无名字）、`TranslateButton`、`PanelButton`、`FullscreenButton`；`Progress` 是 `Slider`。卡片层 `CardLayer` 是 `VideoStage` 里最后一个子元素（最上层 `Canvas`）。
- **控制栏淡出**：`ControlsAutoHide` 有 `paused、menuOpen、pointerOverControls、cardOpen` 四个抑制条件，`ReportActivity()` 显示并重新计时。
- **字幕层**：`SubtitleOverlay` 私有字段 `wordBoxes: IReadOnlyList<(WordRef Word, Rect Bounds)>`，坐标在 `WordRoot` 内；有 `HitTest`、`BoundsOf(WordSpan)`、`PrimaryOriginalBounds()`、`SetHighlight(WordSpan?)` 和 `WordBoxesChanged`、`Shifted` 事件。`WordRef(CueIndex, WordIndex)`、`WordSpan(CueIndex, FirstWord, LastWord)` 在 Presentation `Player/Lookup/LookupCard.cs`。
- **查词**：`PlayerLookup.PointerAt(WordRef?)` 走 0.2 秒打开、0.25 秒关闭计时；`OnOpenTick` 里组装卡片、按 `PausesPlayback && autoPause && !isPaused` 自动暂停；`CloseCard()` 恢复播放；`IsAvailable` = 有词典。
- **面板**：`SubtitleListPanel` 用 `SelectorBar`（`ListTab`、`TranslationTab`）和 `ListView CueList`（`IsItemClickEnabled`，`ItemClick` → `CueClicked(int)`）；自动滚动在 `pointerOver` 为真时暂停。`TranslationPanel` 有 `MainActionButton`、`MoreButton`（`MenuFlyout MoreMenu`，含 `MenuFlyoutSubItem` 导出）、`Expander ContextSection`、若干 `ToggleButton`。
- **外壳与浏览页**：`ShellPage`（`NavigationCacheMode=Required`，`PreviewKeyDown` 处理 Esc 返回和 Ctrl+O）含 `HomeButton`、`RecentButton`、`SettingsButton`、`TasksButton`（`Flyout TasksFlyout`）和 `Frame ContentFrame`；`current: PageKey?`。`PageNavigator.Navigate(PageKey, fromNavigationMenu)`、`GoBack()`。首页只有一个“打开文件”按钮；最近观看是 `ListView Rows`（`ItemClick` 打开、行内“删除”按钮、顶部“全部清空”+ `ContentDialog`）。设置页左栏 4 个按钮（播放、字幕、查词、AI 翻译）+ 右侧 `ScrollViewer` 里 4 个 `StackPanel` 分组，控件有 `ComboBox`（含可编辑的 `ModelBox`）、`ToggleSwitch`、`NumberBox`、`TextBox`、`PasswordBox`、`Expander`。
- **窗口**：`MainWindow` 有 `RootFrame`、`Navigator`，没有处理 `Activated`。`App.xaml` 只合并 `XamlControlsResources`。
- **设置**：`AppSettings` 有 `Playback、Subtitle、Lookup、Translation` 四组；`JsonSettingsStore.Normalize` 对缺失的组补默认值；`SettingsViewModel` 用 `SettingOption<T>(Value, Label)` 给下拉框。
- **测试替身**：`FakePlaybackEngine.Calls` 记录 `SetSpeed` 等调用；`ManualTimerFactory.Advance`；`MemorySettings`；`PlayerViewModelLookupTests.CreateAsync` 是建 `PlayerSubtitles` + `PlayerLookup` + `PlayerViewModel` 的现成写法；`LexiconFixture`、`StoreLexicon` 在 `tests/Shared/`。
- **脚本**：`scripts/Start-App.ps1`（默认数据目录 `tmp/appdata`，透传环境变量）；`scripts/Invoke-AppWindow.ps1 -Action Activate|Screenshot|Key|Click|MoveCursor…`；构建环境 `tmp/m1-env.sh`。合成样片在 `tmp/samples/`，词典在 `tmp/deps/dict/dict.db`（按 M3、M4 的开发启动方式使用）。

### 规划时改动的文档

- `docs/architecture/architecture-player.md` v1.17：第 5 节改写为 5.1 统一动作与上下文、5.2 手柄读取、5.3 焦点导航、5.4 虚拟光标，各小节开头标“目标规则，尚未实现”。
- `docs/product-design/product-design-player.md` v1.4：UX-SUB-14 改写；UX-DIC-02 补光标细节；6.1 改写观看状态的 A、RT、≡ 行，加“菜单状态”“右侧面板”两张表。
- `docs/product-design/product-design.md` v1.3：UX-NAV-09 补文本框规则。
- `docs/roadmap.md` v1.8：M5 任务表改为 4 个任务。
- `docs/status.md`：M5 进行中，“进行中任务”列出本任务目录。
- 本任务目录：`plan/plan.md`、`acceptance.md`、`record.md`。

以上都是文档改动，按 roadmap 2.1 自审后直接提交并推送到 `main`；执行开始时若还没提交，T01 步骤 1 先这样提交。

## 全局约束

- 遵守 `E:\watch\AGENTS.md`、`E:\watch\CLAUDE.md`、`E:\watch\CLAUDE.local.md`。代码标识符和提交信息用英文，文档和界面文字用中文。
- 构建环境：每个 shell 先 `source tmp/m1-env.sh`（Git Bash）或设置同样的环境变量（NuGet 缓存、`TEMP` 在 E 盘，代理 `127.0.0.1:10808`）。解决方案路径 `source/CineGloss.slnx`。
- 流程（roadmap 2.1）：
  - 改代码的任务（T01～T04）一个分支 `m5/<名称>` 和一个 PR，分支从最新的 `main` 拉出；名称见“任务与依赖”；
  - 提交信息带类型前缀和任务编号（如 `feat: read the gamepad and drive the watch state (T01)`），末尾加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；
  - PR 描述写做了什么、对应的 roadmap 任务和需求 ID、实际验证了什么、哪些未验证，末尾加 `🤖 Generated with [Claude Code](https://claude.com/claude-code)`；描述先写到 `tmp/pr-body.md`，用 `--body-file` 传入；
  - 开 PR 前自审 `git diff main`，只对照本任务目标、验收和写入边界；
  - 合并条件：本任务验收满足，且 PR 最新提交的检查全部结束并为 `pass`。等 CI 用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`；有 `pending` 时不合并；
  - 合并用 `gh pr merge <号> --squash --delete-branch`，再 `git switch main`、`git pull --ff-only`；
  - 只改文档的提交（规划文档、T05 收尾、计划登记）不开分支和 PR，自审后直接提交到 `main` 并推送；计划复选框和结果行的登记并进下一个提交；
  - `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。
- CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- 暂存时只显式列出本任务的路径，不用 `git add -A` 或 `git add .`。
- C# 代码：可空引用开启，警告视为错误；不写占位类型；接口只加本计划用到的成员。App.Windows 引用 `Windows.*` 时用文件顶部 `using` 或 `global::Windows.`。
- 依赖方向（`ProjectDependencyTests`）：Core 不加包、不引用 WGI 和 WinUI；Presentation 只引用 Core 和 `CommunityToolkit.Mvvm`；WGI、`FocusManager`、自动化接口只在 App.Windows。
- 已有测试不删除、不放宽；改动接口时同步更新受影响的测试替身。键盘行为（`KeyboardBindings`、`OnPreviewKeyDown`）保持不变。
- 开发启动一律用 `scripts/Start-App.ps1`，需要模拟手柄时先设 `CINEGLOSS_GAMEPAD_EMULATION=1`；数据目录用 `tmp/appdata-m5-<任务>`。启动和截图放后台运行；检查完按进程 ID 结束本次启动的 CineGloss 进程，不结束其他进程。截图前先 `scripts/Invoke-AppWindow.ps1 -Action Activate`。
- 开发者检查不调用 AI 接口：不按“开始 / 继续翻译”“测试连接”“重新翻译”（只检查焦点能到达它们）。
- 允许写入：`E:\watch` 下的 `source/`、`scripts/Send-Gamepad.ps1`（新建）、本计划集文件夹 `docs/tasks/2026-11-29-m5-gamepad/`、`docs/status.md`、`docs/roadmap.md`、`docs/architecture/architecture-player.md`（第 5 节）、`docs/product-design/product-design-player.md`（第 3、4、6 节）、`docs/product-design/product-design.md`（第 1.3 节、第 4 节“手柄”行）、`E:\watch\tmp\` 下的临时目录。
- 禁止：新增 NuGet 包；改 `.github/workflows/`；安装软件（包括虚拟手柄驱动）；在 C 盘写测试或开发数据；复制真实片源或其字幕进项目。
- 验证强度：单人开发，以“本地定向检查加 CI 绿灯”为准。本地只跑各任务列出的构建、定向测试和一条用手柄模拟走通的主流程；CI 跑全部测试。界面检查用截图并读图，判据写在各步骤里。手感、真手柄逐键、热插拔记为“未验证（T05 用户检查）”，不记为通过。计划外的发现记为建议交用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 允许的操作：
  - 每个代码任务推送 `m5/*` 分支、开 PR、CI 通过后 squash 合并并删除远端分支；
  - 只改文档的提交直接推送到 `main`；
  - 在本机启动、关闭 CineGloss 开发构建（含 `CINEGLOSS_GAMEPAD_EMULATION=1`），通过 `scripts/Send-Gamepad.ps1` 和 `scripts/Invoke-AppWindow.ps1` 操作它；只读打开合成样片；T01 步骤 9 为让应用失活打开一个记事本进程，检查后按进程 ID 关闭。
- 不做：安装软件、推 tag、改仓库设置或系统设置、调用 AI 或搜索接口。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围（例如必须新增 NuGet 包、必须装虚拟手柄驱动）；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务没有预案。包括：T02 试验表第 1 项（`TryMoveFocus` 在设置页移动焦点）或第 2 项（按钮的 Invoke）连预案也失败——这意味着整条焦点路线不成立，需要用户决定是否改用注入键盘事件。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 按住 RT 时窗口失焦、手柄断开或离开播放页 | 立即恢复原倍速；重新激活后按住的键要先松开才再触发 | T01 `PlayerViewModelGamepadTests.Release_held_input_restores_speed`、`GamepadInterpreterTests.Reset_suppresses_held_controls_until_released`；T01 步骤 9 模拟检查；T05 U04 |
| 第一次用手柄时焦点不在当前页（在外壳根、视频上或为空） | 第一个方向键或 A 只放置焦点，不移动、不触发 | T02 步骤 7 模拟检查第 1 条；T03 步骤 7 第 8 条 |
| 鼠标打开的菜单、下拉框或对话框还开着时按手柄 B | 先关弹出层，不返回上一页 | T02 步骤 7 第 5、9 条；T03 步骤 7 第 3 条 |
| 控制栏出现使字幕上移，光标正吸附在某个词上 | 单词仍在：保持吸附并跟着单词移动；单词不在：清除吸附 | T04 `GamepadCursorTests.Targets_update_keeps_snap_when_word_still_present`、`Targets_without_snapped_word_clear_snap` |
| 字幕列表自动滚动把手柄焦点所在行滚出视野 | 焦点在列表内时暂停自动滚动 | T03 步骤 5、步骤 7 第 5 条 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `source/CineGloss.Core/Input/InputAction.cs` | 动作、方向、阶段、`InputCommand` | T01 |
| `source/CineGloss.Core/Input/GamepadTypes.cs` | 读数、按钮位、控件、边沿事件、上下文 | T01 |
| `source/CineGloss.Core/Input/GamepadInterpreter.cs` | 读数 → 按键边沿、阈值、连发、基线 | T01 |
| `source/CineGloss.Core/Input/GamepadBindings.cs` | 上下文 × 按键 → 动作的默认表与解析 | T01 |
| `source/CineGloss.Core/Input/VirtualCursor.cs` | 光标移动、吸附、速度 | T04 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | `GamepadSettings`、`GamepadCursorSpeed` | T04 |
| `source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs` | `Gamepad` 组的校正 | T04 |
| `source/CineGloss.Presentation/Player/PlayerViewModel.cs` | `Confirm`、`TemporarySpeedUp`、`ReleaseHeldInput`（T01）；焦点区域与返回顺序（T03）；光标确认与跳到第一个词（T04） | T01、T03、T04 |
| `source/CineGloss.Presentation/Player/PlayerFocus.cs` | 播放页焦点区域与上下文 | T03 |
| `source/CineGloss.Presentation/Player/ControlsAutoHide.cs` | `Controls` 区域时不淡出 | T03 |
| `source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs` | `OpenAt`、`IsCardFor` | T04 |
| `source/CineGloss.Presentation/Player/Lookup/GamepadCursor.cs` | 光标状态、吸附、隐藏、确认 | T04 |
| `source/CineGloss.Presentation/Settings/GamepadKeyTable.cs` | 只读按键表 | T02 |
| `source/CineGloss.Presentation/Settings/SettingsViewModel.cs` | 光标速度 | T04 |
| `source/CineGloss.App.Windows/Input/IGamepadHandler.cs` | 页面接收手柄输入的接口 | T01 |
| `source/CineGloss.App.Windows/Input/GamepadInput.cs` | WGI、定时器、激活、释放、合并模拟 | T01 |
| `source/CineGloss.App.Windows/Input/GamepadEmulationServer.cs` | 开发用命名管道 | T01 |
| `source/CineGloss.App.Windows/Input/FocusDriver.cs` | 方向移动、确认、关闭弹出层、跟踪弹出菜单 | T02 |
| `source/CineGloss.App.Windows/Input/IGamepadTarget.cs` | 页面或控件自己处理确认、更多操作 | T02 |
| `source/CineGloss.App.Windows/Input/FocusVisuals.cs` | 双层焦点描边 | T02 |
| `source/CineGloss.App.Windows/MainWindow.xaml.cs` | 建 `GamepadInput`、激活事件、路由与换页释放 | T01 |
| `source/CineGloss.App.Windows/App.xaml.cs` | `FocusVisualKind`、`FocusVisuals.Attach()` | T02 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.Gamepad.cs` | 播放页的 `IGamepadHandler` | T01、T03、T04 |
| `source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)` | 接线、`IsTabStop`、菜单关闭后的焦点、光标视图 | T01、T03、T04 |
| `source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)` | 浏览页的 `IGamepadHandler`、键盘方向导航 | T02 |
| `source/CineGloss.App.Windows/Pages/RecentPage.xaml.cs` | 行的确认与“更多操作” | T02 |
| `source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)` | “手柄”组：按键表（T02）、光标速度（T04） | T02、T04 |
| `source/CineGloss.App.Windows/Controls/SubtitleListPanel.xaml.cs` | 切换标签、聚焦当前页、列表行确认、焦点期间暂停自动滚动 | T03 |
| `source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs` | `FocusMainAction()`、登记“更多”菜单 | T03 |
| `source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml.cs` | 公开 `WordBoxes` | T04 |
| `source/CineGloss.App.Windows/Controls/GamepadCursorView.cs` | 光标圆点的绘制 | T04 |
| `scripts/Send-Gamepad.ps1` | 向模拟管道发命令 | T01 |
| `source/tests/CineGloss.Core.Tests/Input/*.cs` | 解释器、映射表、光标算法测试 | T01、T04 |
| `source/tests/CineGloss.Presentation.Tests/Player/PlayerViewModelGamepadTests.cs`、`PlayerFocusTests.cs`、`GamepadCursorTests.cs`、`PlayerLookupTests.cs`、`ControlsAutoHideTests.cs` | ViewModel 测试 | T01、T03、T04 |
| `source/tests/CineGloss.Presentation.Tests/Settings/GamepadKeyTableTests.cs`、`SettingsViewModelTests.cs` | 按键表、速度设置 | T02、T04 |
| `source/tests/CineGloss.Infrastructure.Tests/Storage/JsonSettingsStoreTests.cs` | `Gamepad` 组默认值与校正 | T04 |
| `docs/tasks/2026-11-29-m5-gamepad/acceptance.md`、`record.md` | 验收与记录 | 各任务、T05 |

### 共享接口

以下名称在各任务间保持一致；签名由首次出现的任务定义，后续任务只扩展标明的成员。

**Core.Input（T01）**

```csharp
public enum InputAction
{
    Point, Confirm, Back, TogglePlay, ShowLineTranslation, CycleSubtitleMode, PreviousCue, NextCue,
    RaiseVolume, LowerVolume, SeekBack, SeekForward, ReplayCue, TemporarySpeedUp, PointFirstWord,
    ToggleControls, ToggleSidePanel, Navigate, ToggleFullScreen, OpenFile, ToggleCueLoop,
    SwitchSection, More, OpenSettings
}
public enum InputDirection { None, Left, Right, Up, Down }
public enum InputPhase { Pressed, Released }
public readonly record struct InputCommand(InputAction Action, int Amount = 0,
    InputDirection Direction = InputDirection.None, InputPhase Phase = InputPhase.Pressed);

[Flags] public enum GamepadButtons : uint   // 数值与 Windows.Gaming.Input.GamepadButtons 相同，App.Windows 直接转换
{
    None = 0, Menu = 1, View = 2, A = 4, B = 8, X = 16, Y = 32, DPadUp = 64, DPadDown = 128, DPadLeft = 256,
    DPadRight = 512, LeftShoulder = 1024, RightShoulder = 2048, LeftThumbstick = 4096, RightThumbstick = 8192
}
public readonly record struct GamepadReading(GamepadButtons Buttons, double LeftX, double LeftY,
    double RightX, double RightY, double LeftTrigger, double RightTrigger);   // 摇杆 [-1,1]，Y 向上为正；扳机 [0,1]
public enum GamepadControl
{
    A, B, X, Y, DPadUp, DPadDown, DPadLeft, DPadRight, LeftShoulder, RightShoulder, LeftTrigger, RightTrigger,
    LeftThumb, RightThumb, Menu, View, LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight
}
public enum GamepadEdge { Pressed, Repeated, Released }
public readonly record struct GamepadEvent(GamepadControl Control, GamepadEdge Edge);
public enum InputContext { PlayerWatch, PlayerMenu, PlayerPanel, Browse }

public sealed class GamepadInterpreter
{
    public const double TriggerPress = 0.5, TriggerRelease = 0.3, StickPress = 0.5, StickRelease = 0.3;
    public static readonly TimeSpan RepeatDelay = TimeSpan.FromMilliseconds(400), RepeatInterval = TimeSpan.FromMilliseconds(100);
    public IReadOnlyList<GamepadEvent> Update(GamepadReading reading, TimeSpan now);   // now 为单调时钟
    public void Reset();
}

public sealed record GamepadBinding(InputCommand Command, bool Repeats = false, bool Hold = false);
public static class GamepadBindings
{
    public static IReadOnlyDictionary<(InputContext Context, GamepadControl Control), GamepadBinding> Default { get; }
    // Pressed → Command；Repeated → Repeats 时 Command，否则 null；Released → Hold 时 Command with Phase=Released，否则 null；未绑定 → null
    public static InputCommand? Resolve(InputContext context, GamepadEvent gamepadEvent);
}
```

默认表（`GamepadBindings.Default`，与 product-design-player 6.1、6.2 一致）：

| 控件 | `PlayerWatch` | `PlayerMenu` | `PlayerPanel` | `Browse` |
| --- | --- | --- | --- | --- |
| A | `Confirm` | `Confirm` | `Confirm` | `Confirm` |
| B | `Back` | `Back` | `Back` | `Back` |
| X | `TogglePlay` | 同观看 | 同观看 | `More` |
| Y | `CycleSubtitleMode` | 同观看 | 同观看 | 不绑定 |
| DPadLeft / DPadRight | `PreviousCue` / `NextCue` | `Navigate` Left / Right，连发 | 同菜单 | 同菜单 |
| DPadUp / DPadDown | `RaiseVolume` 5 / `LowerVolume` 5，连发 | `Navigate` Up / Down，连发 | 同菜单 | 同菜单 |
| LeftStick 四个方向 | 不绑定 | `Navigate` 对应方向，连发 | 同菜单 | 同菜单 |
| LeftShoulder / RightShoulder | `SeekBack` 10 / `SeekForward` 10 | 同观看 | `SwitchSection` -1 / +1 | `SwitchSection` -1 / +1 |
| LeftTrigger | `ReplayCue` | 同观看 | 同观看 | 不绑定 |
| RightTrigger | `TemporarySpeedUp`，按住 | 同观看 | 同观看 | 不绑定 |
| RightThumb | `PointFirstWord` | 不绑定 | 不绑定 | 不绑定 |
| Menu | `ToggleControls` | `ToggleControls` | `ToggleControls` | `OpenSettings` |
| View | `ToggleSidePanel` | 同观看 | 同观看 | 不绑定 |
| LeftThumb | 不绑定 | 不绑定 | 不绑定 | 不绑定 |

**App.Windows.Input（T01、T02）**

```csharp
internal interface IGamepadHandler
{
    void OnGamepad(GamepadEvent gamepadEvent);
    void OnGamepadFrame(double rightX, double rightY, TimeSpan elapsed);   // 每帧一次，Y 为 WGI 约定
    void ReleaseGamepad();
}
internal sealed class GamepadInput : IDisposable   // T01
{
    public GamepadInput(Window window, DispatcherQueue queue, Func<IGamepadHandler?> currentHandler, bool emulation);
    public bool LastInputWasGamepad { get; }   // 收到任何手柄事件置真；外部键盘、鼠标处理处调用 MarkOtherInput() 清掉
    public void MarkOtherInput();
    public void ReleaseCurrent();             // 换页时由 MainWindow 调用
}
internal interface IGamepadTarget   // T02
{
    bool TryConfirm(DependencyObject focused);
    bool TryMore(DependencyObject focused);
}
internal static class FocusDriver   // T02
{
    public static Func<bool> IsGamepadInput { get; set; } = () => false;   // MainWindow 设为 () => Gamepad.LastInputWasGamepad
    public static void Track(FlyoutBase flyout);
    public static bool EnsureFocusIn(XamlRoot root, DependencyObject scope, Action placeFocus); // 焦点已在范围内（含范围内打开的弹出层）返回 false；否则调用 placeFocus 并返回 true
    public static bool Move(XamlRoot root, InputDirection direction, DependencyObject scope, Action placeFocus);
    public static bool Confirm(XamlRoot root);
    public static bool More(XamlRoot root);
    public static bool ClosePopup(XamlRoot root);
}
```

**Presentation（T01、T03、T04）**

```csharp
// PlayerViewModel（T01 加）
public void ReleaseHeldInput();                      // RT 按住中则恢复倍速
public const string TemporarySpeedToast = "2× 播放中";
// PlayerViewModel（T03 加）
public PlayerFocus Focus { get; }
public InputContext InputContext => Focus.Context;
// PlayerViewModel（T04 加）：构造函数末尾加可选参数 GamepadCursor? cursor = null；public GamepadCursor? Cursor { get; }

public enum PlayerFocusArea { Video, Controls, Panel }      // T03
public sealed partial class PlayerFocus : ObservableObject  // T03
{
    [ObservableProperty] public partial PlayerFocusArea Area { get; private set; }
    public InputContext Context { get; }                    // Video→PlayerWatch，Controls→PlayerMenu，Panel→PlayerPanel
    public void ToggleControls(bool panelOpen);
    public bool LeaveControls(bool panelOpen);              // 在 Controls 时离开并返回 true
    public void PanelOpened();
    public void PanelClosed();
}

public sealed record GamepadKeyRow(IReadOnlyList<GamepadControl> Controls, string Keys, string Action);   // T02
public sealed record GamepadKeySection(string Title, string? Note, IReadOnlyList<GamepadKeyRow> Rows);
public static class GamepadKeyTable { public static IReadOnlyList<GamepadKeySection> Sections { get; } }

public sealed record CursorTarget(WordRef Word, CursorBox Box);                                         // T04
public sealed class GamepadCursor                                                                      // T04
{
    public GamepadCursor(PlayerLookup lookup, ISettingsStore settings, Func<TimeSpan> clock);
    public bool IsVisible { get; }
    public double X { get; }  public double Y { get; }     // 显示用的圆心，视频区逻辑像素
    public WordRef? Snapped { get; }
    public event EventHandler? Changed;
    public void SetArea(double width, double height);
    public void SetTargets(IReadOnlyList<CursorTarget> targets, CursorBox? primaryLine);
    public void Update(double stickX, double stickY, TimeSpan elapsed);
    public void JumpToFirstWord();
    public bool Confirm();
    public void Hide();
}
// PlayerLookup（T04 加）
public bool OpenAt(WordRef word);      // 立即打开该词所在单元的卡片，自动暂停规则同鼠标；无法解析时返回 false
public bool IsCardFor(WordRef word);
```

**Core（T04）**

```csharp
public enum GamepadCursorSpeed { Slow, Medium, Fast }                                  // Core.Abstractions
public sealed record GamepadSettings { public GamepadCursorSpeed CursorSpeed { get; init; } = GamepadCursorSpeed.Medium; }
// AppSettings 加：public GamepadSettings Gamepad { get; init; } = new();

public readonly record struct CursorBox(double Left, double Top, double Right, double Bottom)   // Core.Input
{ public double CenterX => (Left + Right) / 2; public double CenterY => (Top + Bottom) / 2; }
public static class VirtualCursor
{
    public const double DeadZone = 0.20, Exponent = 1.7, SnapDistance = 28, ReleaseDistance = 36;
    public static readonly TimeSpan MaxStep = TimeSpan.FromMilliseconds(50), HideAfter = TimeSpan.FromSeconds(3);
    public static bool IsActive(double stickX, double stickY);                       // 幅度 > DeadZone
    public static (double X, double Y) Move(double x, double y, double stickX, double stickY,
        double pixelsPerSecond, TimeSpan elapsed, double width, double height);
    public static double Distance(double x, double y, CursorBox box);                // 点在框内为 0
    public static int? Snap(double x, double y, IReadOnlyList<CursorBox> boxes, int? current);
    public static double PixelsPerSecond(GamepadCursorSpeed speed);                  // 600 / 1000 / 1600
}
```

`Move`：`r = hypot(sx, sy)`，`t = clamp((r − 0.20) / 0.80, 0, 1)`；`t = 0` 时原样返回；方向 `(sx / r, −sy / r)`；位移 `t^1.7 × pixelsPerSecond × min(elapsed, 50 ms) 秒`；结果夹到 `[0, width] × [0, height]`。`Snap`：有框包含该点时返回第一个这样的框；否则 `current` 有效且距离 ≤ 36 时保持；否则距离最小的框距离 < 28 时返回它；否则 null。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 分支 / 写入边界 |
| --- | --- | --- | --- |
| T01 | 手柄读取与播放页观看状态 | 无 | `m5/gamepad`：Core `Input/`；Presentation `PlayerViewModel`；App.Windows `Input/`、`MainWindow`、`PlayerPage.Gamepad.cs`、`PlayerPage.xaml.cs` 接线；`scripts/Send-Gamepad.ps1`；测试；architecture-player 5.1、5.2 标注 |
| T02 | 焦点驱动与浏览页 | T01 | `m5/focus-nav`：App.Windows `Input/FocusDriver.cs`、`IGamepadTarget.cs`、`FocusVisuals.cs`、`App.xaml.cs`、`ShellPage`、`RecentPage`、`SettingsPage`；Presentation `Settings/GamepadKeyTable.cs`；测试；architecture-player 5.3 标注 |
| T03 | 播放页菜单状态与右侧面板 | T02 | `m5/player-menu`：Presentation `PlayerFocus`、`PlayerViewModel`、`ControlsAutoHide`；App.Windows `PlayerPage`、`SubtitleListPanel`、`TranslationPanel`；测试 |
| T04 | 虚拟光标查词与速度设置 | T03 | `m5/virtual-cursor`：Core `VirtualCursor.cs`、`AppSettings.cs`；Infrastructure `JsonSettingsStore.cs`；Presentation `GamepadCursor`、`PlayerLookup`、`PlayerViewModel`、`SettingsViewModel`；App.Windows `SubtitleOverlay`、`GamepadCursorView`、`PlayerPage`、`SettingsPage`；测试；architecture-player 5.4 标注 |
| T05 | 用户检查与 M5 收尾 | T04，用户检查结果 | 只改文档，直接提交到 `main` |

## T01：手柄读取与播放页观看状态

**目标与验收：** 用 WGI 读取第一个手柄，把读数转成按键边沿，按上下文映射成 `InputCommand`，播放页观看状态的全部按键生效（roadmap `m5/gamepad`，INP-02）。验收：

- `GamepadInterpreterTests`、`GamepadBindingsTests`、`PlayerViewModelGamepadTests` 通过，已有 `KeyboardBindingsTests` 不变且通过；
- 用模拟管道在播放页依次按 X、Y、方向键四向、LB、RB、LT、按住 RT、A、B，每项的效果与 product-design-player 6.1 观看状态一致（步骤 9 的判据）；
- 失焦时按住的 RT 立即恢复倍速；
- 未设 `CINEGLOSS_GAMEPAD_EMULATION` 时不创建管道（步骤 9 用 `[System.IO.Directory]::GetFiles('\\.\pipe\')` 检查）。

**依赖与已知事实：** 见“规划时核实的事实”的输入代码、播放页、窗口。`PlayerViewModel.Handle` 对未处理的动作直接返回 `None`。

**阅读入口：** 本计划“共享接口”的 Core.Input、App.Windows.Input（T01 部分）、默认表；“规划时补定的细节”的读取频率、选哪个手柄、扳机与左摇杆、连发、事件顺序、基线、释放时机、路由、RT、A、手柄模拟；architecture-player 5.1、5.2；`PlayerPage.xaml.cs` 的 `OnPreviewKeyDown`、`ApplyAction`、`OnPointerActivity`、`CloseCoreAsync`。

**Files：**

- Create：`source/CineGloss.Core/Input/GamepadTypes.cs`、`GamepadInterpreter.cs`、`GamepadBindings.cs`；`source/CineGloss.App.Windows/Input/IGamepadHandler.cs`、`GamepadInput.cs`、`GamepadEmulationServer.cs`；`source/CineGloss.App.Windows/Pages/PlayerPage.Gamepad.cs`；`scripts/Send-Gamepad.ps1`
- Modify：`source/CineGloss.Core/Input/InputAction.cs`；`source/CineGloss.Presentation/Player/PlayerViewModel.cs`（`Confirm`、`TemporarySpeedUp`、`ReleaseHeldInput`、忽略其他动作的 `Released`）；`source/CineGloss.App.Windows/MainWindow.xaml.cs`；`source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs`（`partial` 接线：`OnPreviewKeyDown` 与 `OnPointerActivity` 调 `MarkOtherInput()`）；`docs/architecture/architecture-player.md`（删 5.1、5.2 的“目标规则，尚未实现”）
- Test：`source/tests/CineGloss.Core.Tests/Input/GamepadInterpreterTests.cs`、`GamepadBindingsTests.cs`；`source/tests/CineGloss.Presentation.Tests/Player/PlayerViewModelGamepadTests.cs`
- 允许写入：上述文件。
- 禁止写入：`ShellPage`（T02）、焦点区域（T03）、光标（T04）；`KeyboardBindings.cs`。

**Interfaces：**

- Consumes：不适用。
- Produces：“共享接口”的 Core.Input 全部类型、`IGamepadHandler`、`GamepadInput`、`PlayerViewModel.ReleaseHeldInput()` 与 `TemporarySpeedToast`。`MainWindow` 公开 `internal GamepadInput Gamepad { get; }` 供页面调用 `MarkOtherInput()`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已合并至 `main`（`130f750`，PR #43）。

### 实施步骤

- [x] **步骤 1：提交规划文档并建分支**

若 `git log --oneline -1 -- docs/tasks/2026-11-29-m5-gamepad/plan/plan.md` 为空：按“规划时改动的文档”逐个 `git add` 这些路径，提交 `docs: plan M5 gamepad`（带 Co-Authored-By），推送 `main`。然后 `git switch -c m5/gamepad`。

- [x] **步骤 2：写 Core 测试**

`GamepadInterpreterTests`（辅助：`R(GamepadButtons b = 0, double lx = 0, double ly = 0, double lt = 0, double rt = 0)` 造读数，`Ms(int)` 造时间）：

```csharp
[Fact] public void Button_press_and_release_emit_edges()
{
    var g = new GamepadInterpreter();
    Assert.Equal([new GamepadEvent(GamepadControl.A, GamepadEdge.Pressed)], g.Update(R(GamepadButtons.A), Ms(0)));
    Assert.Empty(g.Update(R(GamepadButtons.A), Ms(16)));
    Assert.Equal([new GamepadEvent(GamepadControl.A, GamepadEdge.Released)], g.Update(R(), Ms(32)));
}
[Fact] public void Trigger_uses_enter_and_exit_thresholds()
{
    var g = new GamepadInterpreter();
    Assert.Empty(g.Update(R(rt: 0.49), Ms(0)));
    Assert.Equal(GamepadEdge.Pressed, g.Update(R(rt: 0.5), Ms(16)).Single().Edge);
    Assert.Empty(g.Update(R(rt: 0.35), Ms(32)));
    Assert.Equal(new GamepadEvent(GamepadControl.RightTrigger, GamepadEdge.Released), g.Update(R(rt: 0.29), Ms(48)).Single());
}
[Fact] public void Left_stick_maps_dominant_axis_with_hysteresis()
{
    var g = new GamepadInterpreter();
    Assert.Equal(new GamepadEvent(GamepadControl.LeftStickRight, GamepadEdge.Pressed), g.Update(R(lx: 0.6, ly: 0.2), Ms(0)).Single());
    Assert.Empty(g.Update(R(lx: 0.35), Ms(16)));
    Assert.Equal(GamepadEdge.Released, g.Update(R(lx: 0.2), Ms(32)).Single().Edge);
    Assert.Equal(new GamepadEvent(GamepadControl.LeftStickUp, GamepadEdge.Pressed), g.Update(R(lx: 0.2, ly: 0.7), Ms(48)).Single());
}
[Fact] public void Left_stick_direction_change_releases_old_first()
{
    var g = new GamepadInterpreter();
    g.Update(R(lx: 0.8), Ms(0));
    Assert.Equal([new GamepadEvent(GamepadControl.LeftStickRight, GamepadEdge.Released), new GamepadEvent(GamepadControl.LeftStickDown, GamepadEdge.Pressed)],
        g.Update(R(lx: 0.1, ly: -0.8), Ms(16)));
}
[Fact] public void Dpad_repeats_after_400ms_then_every_100ms()
{
    var g = new GamepadInterpreter();
    g.Update(R(GamepadButtons.DPadUp), Ms(0));
    Assert.Empty(g.Update(R(GamepadButtons.DPadUp), Ms(399)));
    Assert.Equal(GamepadEdge.Repeated, g.Update(R(GamepadButtons.DPadUp), Ms(400)).Single().Edge);
    Assert.Empty(g.Update(R(GamepadButtons.DPadUp), Ms(450)));
    Assert.Equal(GamepadEdge.Repeated, g.Update(R(GamepadButtons.DPadUp), Ms(500)).Single().Edge);
    Assert.Single(g.Update(R(GamepadButtons.DPadUp), Ms(900)));   // 不补发
}
[Fact] public void Face_buttons_and_triggers_do_not_repeat() { /* 按住 A 和 RT 到 2000 ms，除首个 Pressed 外无事件 */ }
[Fact] public void Reset_suppresses_held_controls_until_released()
{
    var g = new GamepadInterpreter();
    g.Update(R(GamepadButtons.A), Ms(0));
    g.Reset();
    Assert.Empty(g.Update(R(GamepadButtons.A), Ms(16)));
    Assert.Empty(g.Update(R(), Ms(32)));
    Assert.Equal(GamepadEdge.Pressed, g.Update(R(GamepadButtons.A), Ms(48)).Single().Edge);
}
[Fact] public void Releases_come_before_presses() { /* A 按住时同一帧松 A 按 B → [A Released, B Pressed] */ }
```

`GamepadBindingsTests`：

- `Watch_table`：`[Theory]` 覆盖默认表 `PlayerWatch` 列的每个绑定（控件、动作、数值），用 `Resolve(PlayerWatch, new(control, Pressed))` 断言；
- `Rt_is_hold_and_emits_release_phase`：`Resolve(PlayerWatch, new(RightTrigger, Released))` 等于 `new InputCommand(InputAction.TemporarySpeedUp, Phase: InputPhase.Released)`；`A` 的 `Released` 为 null；
- `Volume_repeats_but_cue_jump_does_not`：`Repeated` 的 `DPadUp` → `RaiseVolume` 5；`Repeated` 的 `DPadLeft` → null；
- `Menu_and_panel_directions_navigate`：`PlayerMenu` 的 `DPadLeft` → `Navigate` `Left`；`PlayerPanel` 的 `LeftStickUp` `Repeated` → `Navigate` `Up`；
- `Panel_and_browse_shoulders_switch_sections`：`PlayerPanel` 和 `Browse` 的 `LeftShoulder` → `SwitchSection` -1，`RightShoulder` → +1；
- `Browse_table`：`Menu` → `OpenSettings`，`X` → `More`，`Y`、`View`、`RightTrigger` 未绑定；
- `Shared_player_keys_match_watch`：`X、Y、LeftTrigger、RightTrigger、View` 在三种播放页上下文结果相同；`PlayerMenu` 的 `LeftShoulder` 仍是 `SeekBack` 10；
- `Left_stick_and_left_thumb_unbound_in_watch`。

- [x] **步骤 3：写 ViewModel 测试**

`PlayerViewModelGamepadTests` 照 `PlayerViewModelLookupTests.CreateAsync` 的写法建 `PlayerViewModel`（有字幕，`lookup` 传 null 即可），推一次 `PlaybackState`（`Speed = 1.25`）后：

- `Temporary_speed_up_sets_2x_and_restores`：`Handle(new(InputAction.TemporarySpeedUp))` 后 `engine.Calls` 末项为 `("SetSpeed", 2.0)`、`vm.Toast == PlayerViewModel.TemporarySpeedToast`；推进 `ManualTimerFactory` 3 秒后提示仍在；`Handle(new(InputAction.TemporarySpeedUp, Phase: InputPhase.Released))` 后末项为 `("SetSpeed", 1.25)`、`Toast` 为 null；
- `Second_press_while_held_keeps_original_speed`：按下两次再松开，恢复 1.25；
- `Release_held_input_restores_speed`：按下后 `ReleaseHeldInput()` → 恢复 1.25；没按住时调用不产生 `SetSpeed`；
- `Released_phase_of_other_actions_is_ignored`：`Handle(new(InputAction.TogglePlay, Phase: InputPhase.Released))` 不产生 `SetPaused`；
- `Confirm_in_watch_acts_as_line_translation`：切到双语模式后 `Handle(new(InputAction.Confirm))`，`Toast == LineTranslationReveal.AlreadyShowingHint`。

- [x] **步骤 4：运行测试，确认因目标类型尚未实现而失败**

运行目录 `E:\watch`：

```bash
source tmp/m1-env.sh
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~Input"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerViewModelGamepadTests"
```

预期：编译失败（缺 `GamepadInterpreter`、`InputPhase` 等）。

- [x] **步骤 5：实现 Core**

按“共享接口”写 `InputAction.cs`、`GamepadTypes.cs`、`GamepadInterpreter.cs`、`GamepadBindings.cs`。解释器按“规划时补定的细节”的扳机与左摇杆、连发、事件顺序、基线实现；按钮位到控件的对应：`Menu→Menu、View→View、A、B、X、Y、DPad*、LeftShoulder、RightShoulder、LeftThumbstick→LeftThumb、RightThumbstick→RightThumb`。默认表用一个 `Dictionary` 建好后 `ToFrozenDictionary()`。

- [x] **步骤 6：实现 ViewModel**

`PlayerViewModel.Handle`：`command.Phase == Released` 且动作不是 `TemporarySpeedUp` 时直接返回 `None`（仍先 `ReportActivity()`）；`Confirm` 走 `ShowLineTranslation` 分支；`TemporarySpeedUp` 与 `ReleaseHeldInput()` 按“规划时补定的细节”的 RT 实现（按住期间显示提示用一个私有方法：停计时器、设 `Toast`，不启动计时器）。

- [x] **步骤 7：重跑步骤 4 的命令，确认通过**

预期：新测试和 `KeyboardBindingsTests` 全部通过，0 失败。

- [x] **步骤 8：实现 App.Windows 读取、模拟与路由**

- `GamepadInput`：构造时订阅 `Gamepad.GamepadAdded`、`GamepadRemoved`（经 `queue.TryEnqueue` 回界面线程），按“选哪个手柄”维护当前手柄；订阅 `window.Activated`：`Deactivated` 时停定时器、`currentHandler()?.ReleaseGamepad()`、`interpreter.Reset()`；激活时 `Reset()` 并在“有手柄或 `emulation`”时启动 16 ms 定时器。每次 Tick：读数（`(GamepadButtons)(uint)reading.Buttons`、6 个轴）与模拟状态合并，`interpreter.Update(reading, Stopwatch 经过时间)`，逐个事件 `handler.OnGamepad`（有事件时 `LastInputWasGamepad = true`），然后 `handler.OnGamepadFrame(rightX, rightY, 本帧间隔)`。当前手柄被移除时 `ReleaseGamepad()` + `Reset()`。
- `GamepadEmulationServer`：`emulation` 为真时后台循环 `NamedPipeServerStream("CineGloss.GamepadEmulation", PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous)`，逐行解析“手柄模拟”节的命令，更新一个线程安全的模拟状态（`lock`）；无法解析的行忽略；`Dispose` 取消循环。
- `MainWindow`：构造时建 `Gamepad = new GamepadInput(this, DispatcherQueue, () => RootFrame.Content as IGamepadHandler, Environment.GetEnvironmentVariable("CINEGLOSS_GAMEPAD_EMULATION") == "1")`；`RootFrame.Navigated` 时对上一页调用 `ReleaseCurrent()`（实现：记住上次的处理者，换页时对它调用 `ReleaseGamepad()` 并 `Reset()`）；`Closed` 时 `Dispose()`。
- `PlayerPage.Gamepad.cs`（`public sealed partial class PlayerPage : IGamepadHandler`）：`OnGamepad`：`GamepadBindings.Resolve(InputContext.PlayerWatch, e)` 为 null 时返回；其余 `ApplyAction(viewModel.Handle(command))`。`OnGamepadFrame` 本任务为空。`ReleaseGamepad` → `viewModel?.ReleaseHeldInput()`。`PlayerPage.xaml.cs` 的 `OnPreviewKeyDown`、`OnPointerActivity` 开头调用 `HostWindow.Gamepad.MarkOtherInput()`。
- `scripts/Send-Gamepad.ps1`：`param([Parameter(Mandatory)][string[]] $Commands)`；用 `System.IO.Pipes.NamedPipeClientStream('.', 'CineGloss.GamepadEmulation', 'Out')`，`Connect(3000)`；按“手柄模拟”节展开 `press`、`hold`、`rstick`、`lstick`、`wait`，写 UTF-8 行并 `Flush`。连接失败时抛出 `Gamepad emulation pipe not found. Start the app with CINEGLOSS_GAMEPAD_EMULATION=1.`。

- [x] **步骤 9：构建并用模拟手柄检查观看状态**

```bash
dotnet build source/CineGloss.slnx -c Debug
```

预期无警告。然后 PowerShell：`$env:CINEGLOSS_GAMEPAD_EMULATION='1'; $env:CINEGLOSS_DATA_DIR='E:\watch\tmp\appdata-m5-t01'`，用 `scripts/Start-App.ps1` 打开 `tmp/samples/` 里带 SRT 的 mkv（命令行传路径），`Invoke-AppWindow -Action Activate`，逐条 `scripts/Send-Gamepad.ps1 -Commands '<命令>'` 后截图到 `tmp/m5-t01/`：

1. `press X`：暂停；再 `press X` 恢复；
2. `press Y`：顶部提示 `字幕：双语`；
3. `press DPadRight`、`press DPadLeft`：跳到下一句 / 上一句（字幕文字变化）；
4. 记下当前音量提示后 `hold DPadDown 900`：提示的音量比开始时至少低 30（按下 1 次加 400 ms 后连发 6 次，每次 5）；再 `press DPadUp` 加回 5；
5. `press LeftShoulder`、`press RightShoulder`：时间 −10 / +10 秒；`press LeftTrigger`：回到当前句开头；
6. `hold RightTrigger 1500` 期间截图：提示 `2× 播放中`；结束后提示消失；
7. `down RightTrigger` 后用 `Start-Process notepad -PassThru` 打开记事本使应用失活，截图：提示 `2× 播放中` 已消失；关闭该记事本进程，`Invoke-AppWindow -Action Activate`，`up RightTrigger`，打开倍速菜单：勾选项是原倍速；
8. 双语模式下 `press A`：提示 `当前模式已显示译文`；
9. `press B`：退出播放页回到首页。

再不设 `CINEGLOSS_GAMEPAD_EMULATION` 启动一次，`[System.IO.Directory]::GetFiles('\\.\pipe\') -match 'CineGloss.GamepadEmulation'` 为空。结束本次启动的进程。

- [x] **步骤 10：同步文档、自审、开 PR、合并**

删除 architecture-player 5.1、5.2 开头的“目标规则，尚未实现。”；在 `acceptance.md` 登记 A01～A03。按“全局约束”的流程开 PR（INP-02），CI 通过后合并。

- [x] **步骤 11：填写结果并继续下一个任务**

## T02：焦点驱动与浏览页

**目标与验收：** 实现 `FocusDriver`，让首页、最近观看、设置页可以只用手柄走通；焦点描边符合 UX-VIS-03；浏览页的键盘方向键可以移动焦点；设置页加“手柄”组和只读按键表（roadmap `m5/focus-nav`，INP-01 的键盘部分、UX-NAV-09、UX-VIS-03、6.2）。验收：

- 试验表（步骤 2）每项结果写进 record.md，失败项按预案改完并复测通过；
- `GamepadKeyTableTests` 通过；
- 模拟手柄走通步骤 7 的 9 条，键盘走通步骤 8；截图里焦点描边为内白外黑、各 2 px，鼠标悬停没有描边。

**依赖与已知事实：** T01 已合并；`FocusDriver` 是新文件。`ShellPage` 的 `current` 字段记着当前内容页。设置页控件类型见“规划时核实的事实”。

**阅读入口：** “共享接口”的 App.Windows.Input（T02）、`GamepadKeyTable`；“规划时补定的细节”的弹出菜单、下拉框、浏览页无焦点时、LB / RB、X、对话框、焦点描边、浏览页键盘；architecture-player 5.3；product-design-player 6.1、6.2；`ShellPage.xaml(.cs)`、`RecentPage.xaml(.cs)`、`SettingsPage.xaml(.cs)`。

**Files：**

- Create：`source/CineGloss.App.Windows/Input/FocusDriver.cs`、`IGamepadTarget.cs`、`FocusVisuals.cs`；`source/CineGloss.Presentation/Settings/GamepadKeyTable.cs`
- Modify：`source/CineGloss.App.Windows/App.xaml.cs`；`source/CineGloss.App.Windows/MainWindow.xaml.cs`（设 `FocusDriver.IsGamepadInput`）；`source/CineGloss.App.Windows/Pages/ShellPage.xaml(.cs)`（`IGamepadHandler`、`XYFocusKeyboardNavigation`、登记 `TasksFlyout`、按键和鼠标调用 `MarkOtherInput()`）；`source/CineGloss.App.Windows/Pages/RecentPage.xaml.cs`（`IGamepadTarget`）；`source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)`（左栏“手柄”按钮和 `GamepadSection`）；`docs/architecture/architecture-player.md`（删 5.3 的标注；试验预案若被采用，改写 5.3 对应句）
- Test：`source/tests/CineGloss.Presentation.Tests/Settings/GamepadKeyTableTests.cs`
- 允许写入：上述文件；`record.md` 的“T02 焦点试验”节。
- 禁止写入：`PlayerPage`、面板控件（T03）。

**Interfaces：**

- Consumes：T01 的 `GamepadBindings.Resolve`、`IGamepadHandler`、`GamepadInput.MarkOtherInput()`、`InputDirection`。
- Produces：“共享接口”的 `IGamepadTarget`、`FocusDriver`、`FocusVisuals.Attach()`、`GamepadKeyTable`。

**失败与回滚：** 纯本地代码任务。试验项失败时按步骤 2 的预案修改并复测；第 1、2 项连预案也失败时按“执行授权”停下。

**结果：** 已合并至 `main`（`e3cfd81`，PR #44）。

### 实施步骤

- [x] **步骤 1：建分支并实现 `FocusDriver`、`FocusVisuals` 和外壳路由**

`git switch -c m5/focus-nav`。

- `FocusDriver.Move`：`EnsureFocusIn` 已放置焦点时直接返回；范围依次取：打开的 `ContentDialog`（`VisualTreeHelper.GetOpenPopupsForXamlRoot(root)` 中 `Child is ContentDialog`）、焦点元素向上第一个 `MenuFlyoutPresenter` / `FlyoutPresenter`、参数 `scope`；焦点在打开的下拉框的 `ComboBoxItem` 上时按“下拉框”规则只处理上下。调用 `FocusManager.TryMoveFocus(方向, new FindNextElementOptions { SearchRoot = 范围 })`；成功后焦点元素是 `Control` 且 `FocusState != Keyboard` 时补 `Focus(FocusState.Keyboard)`。
- `Confirm`：焦点元素向上找 `IGamepadTarget`，`TryConfirm` 为真即结束；下拉项、关闭的下拉框按“下拉框”规则；否则取 `FrameworkElementAutomationPeer.FromElement(元素) ?? CreatePeerForElement(元素)`，依次试 `IInvokeProvider.Invoke()`、`IToggleProvider.Toggle()`、`IExpandCollapseProvider`（展开↔折叠）、`ISelectionItemProvider.Select()`；都没有时返回 false。
- `More`：向上找 `IGamepadTarget.TryMore`。
- `ClosePopup`：依次关闭打开的 `ContentDialog`（`Hide()`）、`Track` 栈顶的弹出菜单（`Hide()`）、焦点所在的打开的下拉框；任一处理返回 true。
- `Track`：订阅 `Opened`（入栈，按“弹出菜单”规则放焦点）与 `Closed`（出栈，按规则把焦点还给 `Target`）。
- `FocusVisuals.Attach()`、`App` 构造里设 `FocusVisualKind`；`MainWindow` 设 `FocusDriver.IsGamepadInput = () => Gamepad.LastInputWasGamepad`。
- `ShellPage : IGamepadHandler`：`Resolve(InputContext.Browse, e)`；`Navigate` → `FocusDriver.Move(XamlRoot, 方向, 根 Grid)`（放置焦点回调按“浏览页无焦点时”）；`Confirm` → 先 `EnsureFocusIn`，再 `FocusDriver.Confirm`；`Back` → `ClosePopup` 否则 `Navigator.GoBack()`；`SwitchSection` / `OpenSettings` 按“LB / RB”规则调用 `Navigator.Navigate(page, true)`；`More` → `FocusDriver.More`。`OnGamepadFrame`、`ReleaseGamepad` 为空。根 `Grid` 加 `x:Name="ShellRoot"`、`XYFocusKeyboardNavigation="Enabled"`；`OnKeyDown` 开头 `MarkOtherInput()`；`FocusDriver.Track(TasksFlyout)`。

- [x] **步骤 2：在设置页做焦点试验并按预案修正**

构建后以 `CINEGLOSS_GAMEPAD_EMULATION=1`、`CINEGLOSS_DATA_DIR=E:\watch\tmp\appdata-m5-t02` 启动，进入设置页，逐项用 `Send-Gamepad.ps1` 操作并截图到 `tmp/m5-t02/`，结果写进 record.md“T02 焦点试验”：

| 项 | 操作与通过判据 | 失败时的预案 |
| --- | --- | --- |
| 1 | `press DPadDown` 若干次：焦点在左栏按钮和右侧控件间按方向移动，`ScrollViewer` 随焦点滚动，焦点有双层描边 | 改用 `FocusManager.FindNextElement(方向, 选项)` 取目标后 `Focus(FocusState.Keyboard)`；仍不行则停下（执行授权第 3 类） |
| 2 | 焦点在“播放”左栏按钮上 `press A`：右侧滚到“播放”组 | 对 `ButtonBase` 改用 `ButtonAutomationPeer` 显式构造后 `Invoke()`；仍不行则停下 |
| 3 | `ToggleSwitch`（音频直通）`press A`：开关切换，再按切回 | 对 `ToggleSwitch` 直接取反 `IsOn` |
| 4 | “播到多少算看完” `ComboBox`：`press A` 打开并聚焦当前项，`press DPadDown`、`press A` 选中下一项并关闭；再打开后 `press B` 关闭且选择不变 | 打开后焦点没进下拉项时，在 `DropDownOpened` 里入队聚焦 `ContainerFromIndex` |
| 5 | “AI 翻译”组的“高级” `Expander`：`press A` 展开，再按折叠 | 对 `Expander` 直接取反 `IsExpanded` |
| 6 | 文本框（接口地址）：焦点能停在上面，`press DPadDown` 能离开；`press A` 无副作用 | 焦点停住不走时，范围改用 `XamlRoot.Content` 并在 `TextBox` 上忽略 A |

鼠标移到某个按钮上悬停时截图：没有描边。

- [x] **步骤 3：实现最近观看的行操作**

`RecentPage : IGamepadTarget`：`TryConfirm`：焦点元素在 `Rows` 的某个 `ListViewItem` 内（且不在行内“删除”按钮上）时，取该项的数据，走与 `OnRowClicked` 相同的打开逻辑，返回 true；`TryMore`：焦点在某行内时，在该行容器上 `ShowAt` 一个 `MenuFlyout`（唯一一项 `删除这条记录`，点击调用 `Delete(mediaId)`），该菜单在创建时 `FocusDriver.Track`，返回 true。

- [x] **步骤 4：写按键表测试**

`GamepadKeyTableTests`：

- `Watch_section_covers_every_watch_binding`：第一节标题为 `播放页：观看状态`，所有行的 `Controls` 之并集等于默认表 `PlayerWatch` 已绑定的控件集合；
- `Other_sections_list_their_keys`：`播放页：菜单状态（按 ≡ 后）` 一节的控件并集等于 {四个方向键、四个左摇杆方向、A、B、Menu}；`播放页：右侧面板` 一节等于 {四个方向键、四个左摇杆方向、A、B、LeftShoulder、RightShoulder}；`浏览页` 一节等于 `Browse` 的全部绑定控件；
- `Sections_cover_every_changed_binding`：对 `PlayerMenu`、`PlayerPanel` 中已绑定且 `Resolve` 结果与 `PlayerWatch` 不同的每个控件，对应一节里都有包含它的行；
- `Rows_use_design_wording`：观看状态 A 行的 `Action` 为 `显示 / 隐藏当前句译文；查词光标吸附在单词上时改为查词`；RT 行为 `按住时 2 倍速，松开恢复原倍速`；
- `Right_stick_row_has_no_controls`：观看状态里 `Keys == "右摇杆"` 的行 `Controls` 为空（摇杆是模拟量，不进集合比较）。

运行 `dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~GamepadKeyTableTests"`，预期因缺 `GamepadKeyTable` 而编译失败。

- [x] **步骤 5：实现 `GamepadKeyTable` 并重跑测试**

四节的行与文字照 product-design-player 6.1（观看状态表、菜单状态表、右侧面板表）和 6.2；菜单和面板两节的说明写 `其余按键同观看状态；右摇杆只在观看状态可用。`，浏览页一节只列已绑定的按键（Y 搜索随 M6）。说明放在 `GamepadKeySection.Note`。重跑步骤 4 的命令，预期通过。

- [x] **步骤 6：设置页“手柄”组**

左栏在“AI 翻译”后加 `GamepadNav` 按钮“手柄”，右侧加 `GamepadSection`：标题“手柄”；说明 `按键暂时只能查看，修改放到以后的版本。`；按 `GamepadKeyTable.Sections` 生成，每节一个小标题、有 `Note` 时其下一行灰色说明、每行左边按键、右边作用（`TextBlock`，不可聚焦）。

- [x] **步骤 7：模拟手柄走通浏览页**

构建无警告后以模拟模式启动（数据目录同步骤 2，先用 T01 的方法播放一次样片以产生一条最近观看），截图到 `tmp/m5-t02/`：

1. 启动后（焦点不在内容区）`press DPadDown`：焦点出现在首页“打开文件”按钮上，没有移动到别处；
2. `press RightShoulder`：切到最近观看，焦点在内容区第一个可聚焦元素上；再 `press RightShoulder` 到设置；`press RightShoulder` 不再变化；`press LeftShoulder` 两次回到首页；
3. 最近观看：`press A` 在行上：开始播放该条；`press B` 回到最近观看；
4. 最近观看：`press X` 弹出“删除这条记录”且焦点在该项上；`press B` 关闭菜单、页面不变；再 `press X`、`press A`：该条被删除；
5. “全部清空”按钮 `press A` 打开确认框，`press DPadLeft` / `press DPadRight` 在两个按钮间移动，`press B` 关闭确认框且记录仍在；
6. `press Menu`：打开设置页；
7. 设置页标题栏任务按钮不可见时跳过；可见时 `press A` 打开 Flyout、`press B` 关闭；
8. 首页 `press B`：没有上一层时无变化，不报错；
9. 在设置页用 `Invoke-AppWindow -Action Click` 点开“播到多少算看完”下拉框后 `press B`：下拉框关闭，仍在设置页。

- [x] **步骤 8：键盘走通浏览页**

不设模拟，用 `Invoke-AppWindow -Action Key -Keys Down|Up|Left|Right|Enter|Escape` 在首页、最近观看、设置页移动焦点和确认：方向键能在左侧导航与内容区之间移动，Enter 触发按钮，Esc 返回；截图焦点描边。

- [x] **步骤 9：同步文档、自审、开 PR、合并**

删除 architecture-player 5.3 开头的标注；试验采用了预案的，改写 5.3 对应的句子；`acceptance.md` 登记 A04～A07。开 PR（INP-01、INP-02、UX-NAV-09、UX-VIS-03），CI 通过后合并。

- [x] **步骤 10：填写结果并继续下一个任务**

## T03：播放页菜单状态与右侧面板

**目标与验收：** 播放页按 ≡ 进入菜单状态，在控制栏按钮和三个弹出菜单里用手柄操作；按 ⧉ 或从翻译按钮打开右侧面板后，用手柄在字幕列表跳句、在翻译过程页到达主按钮和“更多”菜单；B 按规定顺序返回（roadmap `m5/player-menu`，UX-SUB-14、6.1）。验收：

- `PlayerFocusTests`、`ControlsAutoHideTests` 新用例、`PlayerViewModelNavigationTests` 新用例通过；
- 模拟手柄走通步骤 7 的 8 条；
- 鼠标仍能拖动进度条跳转、点开音量菜单；
- `PlayerPage.xaml.cs` 不超过 960 行。

**依赖与已知事实：** T02 已合并。`OnFlyoutClosed` 目前把焦点交回 `PlayerRoot`；`OnTranslateButtonClick` 先 `OpenSidePanel()` 再 `ShowTranslationTab()`。

**阅读入口：** “共享接口”的 `PlayerFocus`、`PlayerViewModel`（T03）、`FocusDriver`；“规划时补定的细节”的播放页焦点区域、B 的顺序、XAML 焦点跟随区域、菜单状态的焦点范围、弹出菜单、字幕列表自动滚动；product-design-player 6.1 菜单状态与右侧面板表、UX-SUB-14；`PlayerViewModel.Back()`、`ControlsAutoHide`、`SubtitleListPanel.xaml.cs`、`TranslationPanel.xaml.cs`。

**Files：**

- Create：`source/CineGloss.Presentation/Player/PlayerFocus.cs`
- Modify：`source/CineGloss.Presentation/Player/PlayerViewModel.cs`（`Focus`、`InputContext`、`ToggleControls`、面板开关通知焦点、`Back` 顺序）；`source/CineGloss.Presentation/Player/ControlsAutoHide.cs`（`SetControlsFocused(bool)` 抑制条件）；`source/CineGloss.App.Windows/Pages/PlayerPage.Gamepad.cs`（按上下文分派）；`source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)`（`Progress`、音量按钮 `x:Name="VolumeButton"` 并设 `IsTabStop="False"`；登记 4 个弹出菜单；`OnFlyoutClosed` 在 `Controls` 区域时不抢焦点；`OnTranslateButtonClick` 先切标签再打开面板；订阅 `Focus.PropertyChanged` 应用 XAML 焦点）；`source/CineGloss.App.Windows/Controls/SubtitleListPanel.xaml.cs`（`IGamepadTarget`、`SwitchTab(int)`、`FocusCurrentTab()`、焦点期间暂停自动滚动）；`source/CineGloss.App.Windows/Controls/TranslationPanel.xaml.cs`（`FocusMainAction()`、`FocusDriver.Track(MoreMenu)`）
- Test：`source/tests/CineGloss.Presentation.Tests/Player/PlayerFocusTests.cs`；`ControlsAutoHideTests.cs`、`PlayerViewModelNavigationTests.cs`（加用例）
- 允许写入：上述文件。
- 禁止写入：光标（T04）、外壳与浏览页。

**Interfaces：**

- Consumes：T01 的 `GamepadBindings`、`InputContext`、`ReleaseHeldInput`；T02 的 `FocusDriver`、`IGamepadTarget`。
- Produces：“共享接口”的 `PlayerFocusArea`、`PlayerFocus`、`PlayerViewModel.Focus`、`InputContext`；`ControlsAutoHide.SetControlsFocused(bool)`；`SubtitleListPanel.SwitchTab(int delta)`、`FocusCurrentTab()`；`TranslationPanel.FocusMainAction()`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。`IsTabStop="False"` 使鼠标无法拖动进度条时，改为在 `Progress.GettingFocus` 里当 `FocusDriver` 正在移动焦点时取消（`args.TryCancel()`），并恢复 `IsTabStop`。

**结果：** 已合并至 `main`（`7a806ad`，PR #45）。

### 实施步骤

- [x] **步骤 1：写测试**

`PlayerFocusTests`：

```csharp
[Fact] public void Toggle_controls_from_video_enters_menu_and_back()
{
    var f = new PlayerFocus();
    f.ToggleControls(panelOpen: false);
    Assert.Equal((PlayerFocusArea.Controls, InputContext.PlayerMenu), (f.Area, f.Context));
    f.ToggleControls(panelOpen: false);
    Assert.Equal((PlayerFocusArea.Video, InputContext.PlayerWatch), (f.Area, f.Context));
}
[Fact] public void Leaving_controls_with_panel_open_returns_to_panel() { /* PanelOpened → ToggleControls(true) → LeaveControls(true) 为 true 且 Area == Panel */ }
[Fact] public void Panel_open_and_close_move_area() { /* PanelOpened → Panel；PanelClosed → Video */ }
[Fact] public void Closing_panel_while_in_controls_keeps_controls() { /* PanelOpened → ToggleControls(true) → PanelClosed → Area == Controls */ }
[Fact] public void Leave_controls_outside_controls_returns_false() { }
```

`ControlsAutoHideTests` 加 `Controls_focused_keeps_controls_visible`：`SetControlsFocused(true)` 后推进 5 秒仍可见；`SetControlsFocused(false)` 后 3 秒隐藏。

`PlayerViewModelNavigationTests` 加：

- `Toggle_controls_enters_menu_context`：`Handle(new(InputAction.ToggleControls))` 后 `InputContext == PlayerMenu` 且 `AreControlsVisible`；
- `Side_panel_toggle_moves_focus_area`：`Handle(new(InputAction.ToggleSidePanel))` 后 `Focus.Area == Panel`；再按一次回到 `Video`；
- `Back_order_menu_controls_panel_exit`：打开面板、进入 `Controls`、`SetMenuOpen(true)` 后连续 `Back()`：依次 `CloseMenu`（先 `SetMenuOpen(false)` 模拟菜单关闭）、`None` 且 `Area == Panel`、`None` 且面板关闭、`ExitPlayer`。

运行：

```bash
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlayerFocusTests|FullyQualifiedName~ControlsAutoHideTests|FullyQualifiedName~PlayerViewModelNavigationTests"
```

预期：因缺 `PlayerFocus`、`SetControlsFocused` 编译失败。

- [x] **步骤 2：实现 Presentation**

按“共享接口”和“播放页焦点区域”“B 的顺序”实现 `PlayerFocus`；`PlayerViewModel` 持有 `Focus`，`ToggleControls` 调 `Focus.ToggleControls(IsSidePanelOpen)` 并 `controls.SetControlsFocused(Focus.Area == Controls)`；`IsSidePanelOpen` 变化时调 `PanelOpened` / `PanelClosed`（含 `ToggleSidePanel`、`OpenSidePanel`、`Back` 关面板）；`Back()` 在 `menuOpen` 之后、关面板之前插入 `Focus.LeaveControls(IsSidePanelOpen)`。重跑步骤 1 的命令，预期通过；已有 `PlayerViewModel*Tests` 全部通过。

- [x] **步骤 3：播放页按上下文分派**

`PlayerPage.Gamepad.cs` 的 `OnGamepad`：上下文取 `viewModel.InputContext`；`Back` → `FocusDriver.ClosePopup(XamlRoot)` 否则 `ApplyAction(viewModel.Back())`；上下文不是 `PlayerWatch` 时：`Navigate` → `FocusDriver.Move(XamlRoot, 方向, 菜单时 Controls / 面板时 SidePanel)`（放置焦点回调：菜单时 `PlayButton.Focus(FocusState.Keyboard)`，面板时 `SidePanel.FocusCurrentTab()`）、`Confirm` → 先 `EnsureFocusIn` 再 `FocusDriver.Confirm(XamlRoot)`；面板时 `SwitchSection` → `SidePanel.SwitchTab(Amount)` 后 `FocusCurrentTab()`；其余动作 `ApplyAction(viewModel.Handle(command))`。`Focus.PropertyChanged(Area)` 时按“XAML 焦点跟随区域”处理（只在 `HostWindow.Gamepad.LastInputWasGamepad` 时）。

- [x] **步骤 4：控制栏与弹出菜单**

XAML：`Progress` 加 `IsTabStop="False"`；音量按钮命名 `VolumeButton` 并加 `IsTabStop="False"`。构造函数里 `FocusDriver.Track` 四个菜单（`ModeMenu`、`AudioMenu`、`SpeedMenu`、`VolumeFlyout`）。`OnFlyoutClosed`：`Focus.Area == Controls` 时不再 `PlayerRoot.Focus`（焦点由 `FocusDriver` 交还给按钮）。`OnTranslateButtonClick` 改为先 `SidePanel.ShowTranslationTab()` 再 `viewModel.OpenSidePanel()`。`CloseCoreAsync` 里取消 `Focus.PropertyChanged` 订阅。

- [x] **步骤 5：面板**

`SubtitleListPanel`：`SwitchTab(int delta)`：-1 选 `ListTab`，+1 选 `TranslationTab`；`FocusCurrentTab()`：列表页时把当前句（无当前句取第一项）`ScrollIntoView` 后入队聚焦其容器（`Focus(FocusState.Keyboard)`），翻译页时 `TranslationView.FocusMainAction()`；`TryConfirm`：焦点在 `CueList` 的 `ListViewItem` 内时 `CueClicked?.Invoke(CueList.IndexFromContainer(容器))` 并返回 true；`TryMore` 返回 false；`CueList` 的 `GotFocus` / `LostFocus` 维护 `focusWithin`，与 `pointerOver` 一样暂停自动滚动。`TranslationPanel.FocusMainAction()`：`MainActionButton` 可见且可用时聚焦它，否则聚焦 `FocusManager.FindFirstFocusableElement(this)`；构造时 `FocusDriver.Track(MoreMenu)`。

- [x] **步骤 6：构建**

`dotnet build source/CineGloss.slnx -c Debug` 无警告；`(Get-Content source/CineGloss.App.Windows/Pages/PlayerPage.xaml.cs).Count` ≤ 960。

- [x] **步骤 7：模拟手柄走通播放页菜单与面板**

数据目录 `tmp/appdata-m5-t03`，模拟模式打开带 SRT 的样片，截图到 `tmp/m5-t03/`：

1. `press Menu`：控制栏出现，焦点描边在“暂停 / 播放”上；等 5 秒控制栏不淡出；
2. `press DPadRight` 数次：焦点依次经过上一句、下一句、显示模式……，跳过音量按钮；`press DPadUp`：焦点不跑到进度条；
3. 焦点到显示模式 `press A`：菜单打开，焦点在已勾选项；`press DPadDown`、`press A`：切到双语，菜单关闭，焦点回到显示模式按钮；再打开后 `press B`：只关闭菜单；
4. `press B`：退出菜单状态（焦点回视频），3 秒后控制栏淡出；`press DPadRight`：跳到下一句（观看状态）；
5. `press View`：面板打开，焦点在当前句那一行；`press DPadDown` 两次、`press A`：跳到那一句；列表此时不自动滚走焦点行；
6. `press RightShoulder`：切到“翻译过程”，焦点在主按钮（不按 A）；`press DPadRight`：焦点到“更多”，`press A` 打开菜单，`press B` 关闭；`press LeftShoulder` 回到字幕列表；
7. `press B`：面板关闭；再 `press Menu` 进入菜单，焦点移到翻译按钮 `press A`：面板打开在“翻译过程”页、焦点在主按钮；`press B` 关面板回视频，再 `press B` 退出播放页；另从已打开的面板按 ≡ 进入菜单，验证 B 先回面板、再关面板；
8. 重新打开样片，用 `Invoke-AppWindow -Action Key -Keys L` 打开面板（焦点仍在视频上），`press DPadDown`：焦点只放到当前句那一行，不再往下移动。

另用 `Invoke-AppWindow -Action Click` 在进度条中部点击：播放位置跳到中部；点击音量按钮：音量菜单打开。

- [x] **步骤 8：自审、开 PR、合并**

`acceptance.md` 登记 A08～A09。开 PR（INP-02、UX-SUB-14），CI 通过后合并。

- [x] **步骤 9：填写结果并继续下一个任务**

## T04：虚拟光标查词与速度设置

**目标与验收：** 观看状态下推右摇杆出现光标，靠近单词吸附并高亮，按 A 立即查词，按下右摇杆跳到第一个词，3 秒不动隐藏；设置“手柄”组加光标速度（roadmap `m5/virtual-cursor`，INP-03、UX-DIC-02）。验收：

- `VirtualCursorTests`、`GamepadCursorTests`、`PlayerLookupTests` 新用例、`JsonSettingsStoreTests` 新用例、`SettingsViewModelTests` 新用例通过；
- 模拟手柄走通步骤 9 的 6 条；
- 手感与三档速度记为“未验证（T05 U02）”。

**依赖与已知事实：** T03 已合并。`SubtitleOverlay.wordBoxes` 是私有字段（`WordRoot` 坐标）；`CardLayer` 是 `VideoStage` 里最上层的 `Canvas`；卡片位置也按 `WordRoot → VideoStage` 换算。

**阅读入口：** “共享接口”的 Core（T04）、`GamepadCursor`、`PlayerLookup`（T04）；“规划时补定的细节”的光标速度、光标显示、光标首次位置、光标可用条件；会话决定第 4 条；architecture-player 5.4；product-design-player UX-DIC-02；`PlayerLookup.cs` 的 `OnOpenTick`、`ResolveTarget`；`PlayerPage.xaml.cs` 的 `OnLookupPropertyChanged`、`PositionCard`、`OnPointerActivity`。

**Files：**

- Create：`source/CineGloss.Core/Input/VirtualCursor.cs`；`source/CineGloss.Presentation/Player/Lookup/GamepadCursor.cs`；`source/CineGloss.App.Windows/Controls/GamepadCursorView.cs`（继承 `Grid` 或直接管理一个 `Ellipse`，`Update(GamepadCursor)` 设置位置、颜色、可见性）
- Modify：`source/CineGloss.Core/Abstractions/AppSettings.cs`；`source/CineGloss.Infrastructure/Storage/JsonSettingsStore.cs`（`Gamepad` 组缺失时补默认，未定义的枚举值改为 `Medium`）；`source/CineGloss.Presentation/Player/Lookup/PlayerLookup.cs`（`OpenAt`、`IsCardFor`，把 `OnOpenTick` 的打开逻辑抽成共用的私有方法）；`source/CineGloss.Presentation/Player/PlayerViewModel.cs`（可选参数 `cursor`、`Confirm` 先问光标、`PointFirstWord`）；`source/CineGloss.Presentation/Settings/SettingsViewModel.cs`（`CursorSpeedOptions`、`CursorSpeed`）；`source/CineGloss.App.Windows/Controls/SubtitleOverlay.xaml.cs`（`public IReadOnlyList<(WordRef Word, Rect Bounds)> WordBoxes => wordBoxes;`）；`source/CineGloss.App.Windows/Pages/PlayerPage.xaml(.cs)`、`PlayerPage.Gamepad.cs`；`source/CineGloss.App.Windows/Pages/SettingsPage.xaml(.cs)`（“手柄”组顶部加“虚拟光标速度”下拉框）；`docs/architecture/architecture-player.md`（删 5.4 标注）
- Test：`source/tests/CineGloss.Core.Tests/Input/VirtualCursorTests.cs`；`source/tests/CineGloss.Presentation.Tests/Player/GamepadCursorTests.cs`、`PlayerLookupTests.cs`（加用例）；`source/tests/CineGloss.Presentation.Tests/Settings/SettingsViewModelTests.cs`（加用例，没有该文件时新建）；`source/tests/CineGloss.Infrastructure.Tests/Storage/JsonSettingsStoreTests.cs`（加用例）
- 允许写入：上述文件。
- 禁止写入：焦点驱动、外壳与浏览页。

**Interfaces：**

- Consumes：T01 的 `GamepadBindings`、`IGamepadHandler.OnGamepadFrame`；T03 的 `PlayerViewModel.InputContext`。
- Produces：“共享接口”的 Core（T04）、`CursorTarget`、`GamepadCursor`、`PlayerLookup.OpenAt` / `IsCardFor`、`PlayerViewModel.Cursor`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 已合并至 `main`（`3c8cce7`，PR #46）。

### 实施步骤

- [x] **步骤 1：写 Core 与设置测试**

`VirtualCursorTests`：

```csharp
[Fact] public void Inside_dead_zone_does_not_move() =>
    Assert.Equal((100.0, 100.0), VirtualCursor.Move(100, 100, 0.19, 0, 1000, TimeSpan.FromMilliseconds(16), 800, 600));
[Fact] public void Full_right_moves_speed_times_dt()
{
    var (x, y) = VirtualCursor.Move(100, 100, 1, 0, 1000, TimeSpan.FromMilliseconds(16), 800, 600);
    Assert.Equal(116, x, 6); Assert.Equal(100, y, 6);
}
[Fact] public void Stick_up_moves_up_on_screen() => Assert.True(VirtualCursor.Move(100, 100, 0, 1, 1000, TimeSpan.FromMilliseconds(16), 800, 600).Y < 100);
[Fact] public void Curve_uses_exponent_1_7()   // r = 0.6 → t = 0.5
    => Assert.Equal(100 + Math.Pow(0.5, 1.7) * 1000 * 0.05, VirtualCursor.Move(100, 100, 0.6, 0, 1000, TimeSpan.FromMilliseconds(50), 800, 600).X, 6);
[Fact] public void Elapsed_is_capped_at_50ms() => Assert.Equal(150, VirtualCursor.Move(100, 100, 1, 0, 1000, TimeSpan.FromMilliseconds(200), 800, 600).X, 6);
[Fact] public void Result_is_clamped_to_area() => Assert.Equal((800.0, 0.0), VirtualCursor.Move(790, 5, 1, 1, 100000, TimeSpan.FromMilliseconds(50), 800, 600));
[Fact] public void Snaps_within_28_and_releases_beyond_36()
{
    CursorBox[] boxes = [new(100, 100, 140, 120)];
    Assert.Null(VirtualCursor.Snap(170, 110, boxes, null));     // 30 px
    Assert.Equal(0, VirtualCursor.Snap(167, 110, boxes, null));  // 27 px
    Assert.Equal(0, VirtualCursor.Snap(175, 110, boxes, 0));     // 35 px，保持
    Assert.Null(VirtualCursor.Snap(177, 110, boxes, 0));         // 37 px，解除
}
[Fact] public void Containing_box_wins_over_current()
{
    CursorBox[] boxes = [new(100, 100, 140, 120), new(150, 100, 190, 120)];
    Assert.Equal(1, VirtualCursor.Snap(160, 110, boxes, 0));
}
[Theory, InlineData(GamepadCursorSpeed.Slow, 600), InlineData(GamepadCursorSpeed.Medium, 1000), InlineData(GamepadCursorSpeed.Fast, 1600)]
public void Speed_values(GamepadCursorSpeed speed, double pps) => Assert.Equal(pps, VirtualCursor.PixelsPerSecond(speed));
```

`JsonSettingsStoreTests` 加 `Gamepad_defaults_when_missing`（旧设置文件无 `gamepad` 组 → `Medium`）、`Gamepad_unknown_speed_becomes_medium`（写入数值 9 → `Medium`）。`SettingsViewModelTests` 加 `Cursor_speed_options_and_save`：选项标签依次 `慢`、`中`、`快`；设 `CursorSpeed = Fast` 后 `settings.Current.Gamepad.CursorSpeed == Fast`。

- [x] **步骤 2：写 Presentation 测试**

`PlayerLookupTests` 加：`OpenAt_opens_card_immediately_and_pauses`（不推进计时器，`OpenAt(new WordRef(0, 3))` 后 `Card` 非空、`engine.Calls` 含 `("SetPaused", true)`）、`OpenAt_unresolvable_word_returns_false`、`IsCardFor_matches_opened_word`。

`GamepadCursorTests`（用 `LexiconFixture` 建 `PlayerLookup`，让 `OnLinesChanged` 收到一行原文；目标框手工给：`(0,0)` 号词 `[100,400,140,420]`、`(0,1)` 号 `[150,400,200,420]`；区域 800 × 600；手工时钟）：

- `Appears_at_primary_line_center_on_first_push`：`SetTargets([], primaryLine: new(100,400,200,420))`，`Update(0.5, 0, 16ms)` 后 `IsVisible`、`(X, Y) == (150, 410)`、`Snapped` 为 null；
- `Without_primary_line_appears_at_80_percent_height`：`SetTargets([], null)` 后同样操作，`(X, Y) == (400, 480)`；
- `Remembers_position_after_hide`：移动后 `Hide()`，再推摇杆时从隐藏前的逻辑位置继续；
- `Hides_after_3s_without_movement`：时钟推进 2.9 秒仍可见，3.0 秒后的 `Update(0,0,…)` 不可见，`Snapped` 为 null；
- `Does_not_hide_while_card_open`：`Confirm()` 打开卡片后推进 10 秒仍可见；
- `Confirm_opens_card_and_second_confirm_closes`：吸附到 `(0,0)` 后 `Confirm()` 为 true 且 `lookup.Card` 非空；再 `Confirm()` 为 true 且 `Card` 为 null；
- `Snap_change_closes_card_opened_by_cursor`：打开后把光标移到 `(0,1)`，`Card` 为 null；
- `Confirm_without_snap_returns_false`；
- `Jump_to_first_word_snaps_first_target`：`JumpToFirstWord()` 后 `IsVisible`、`Snapped == (0,0)`、显示 `Y == 420 + 13`；
- `Targets_update_keeps_snap_when_word_still_present`：吸附后 `SetTargets` 给出同一词上移 40 px 的框 → 仍吸附、`Y` 跟着变；
- `Targets_without_snapped_word_clear_snap`；
- `Unavailable_lookup_never_shows_cursor`（`lexicon: null`）；
- `Uses_speed_setting`：`Slow` 时，出现后的下一帧 `Update(1, 0, 16ms)` 使 `X` 增加 9.6（无目标框）。

运行：

```bash
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~VirtualCursorTests"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~GamepadCursorTests|FullyQualifiedName~PlayerLookupTests|FullyQualifiedName~SettingsViewModelTests"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~JsonSettingsStoreTests"
```

预期：因缺 `VirtualCursor`、`GamepadCursor`、`GamepadSettings` 等编译失败。

- [x] **步骤 3：实现 Core 与设置**

按“共享接口”和其后的 `Move`、`Snap` 规则写 `VirtualCursor.cs`；`AppSettings` 加 `Gamepad`；`JsonSettingsStore.Normalize` 补 `Gamepad` 组和枚举校正；`SettingsViewModel` 加 `CursorSpeedOptions`（`SettingOption<GamepadCursorSpeed>`：慢、中、快）和读写 `settings.Current.Gamepad.CursorSpeed` 的 `CursorSpeed` 属性。

- [x] **步骤 4：实现 `PlayerLookup.OpenAt`、`IsCardFor` 与 `GamepadCursor`**

`OpenAt`：`ResolveTarget(word)` 为 null 返回 false；停打开计时器、清 `pendingTarget`，`hoveredTarget = target`，调用与 `OnOpenTick` 共用的打开方法（时间戳 `Stopwatch.GetTimestamp()`），返回 true。`GamepadCursor` 按会话决定第 4 条和“光标显示”“光标首次位置”“光标可用条件”实现：保存逻辑位置和“是否出现过”；`Update` 在 `VirtualCursor.IsActive` 时显示、移动、记录最后移动时间并重新吸附，否则在可见、`lookup.Card` 为 null 且超过 `HideAfter` 时 `Hide()`；吸附变化且卡片由光标打开时 `lookup.CloseCard()`；每次状态变化触发 `Changed`。`PlayerViewModel`：`Confirm` 先 `cursor?.Confirm()`；`PointFirstWord` → `cursor?.JumpToFirstWord()`。

- [x] **步骤 5：重跑步骤 1、2 的命令，确认通过**

预期：新测试全部通过，已有 `PlayerLookupTests`、`PlayerViewModel*Tests` 通过。

- [x] **步骤 6：接到播放页**

- `PlayerPage` 在 `StartIfReady` 建 `GamepadCursor(lookup, settingsStore, () => Stopwatch.GetElapsedTime(启动时间戳))` 传给 `PlayerViewModel`；`CardLayer` 里加 `GamepadCursorView`（在 `CardView` 之后，最上层）；
- `OnWordBoxesChanged`、`OnSubtitlesShifted` 时把 `SubtitlesView.WordBoxes` 经 `WordRoot.TransformToVisual(VideoStage).TransformBounds` 换算成 `CursorTarget` 列表，连同换算后的 `PrimaryOriginalBounds()` 交给 `cursor.SetTargets`；`OnVideoStageSizeChanged` 调 `SetArea`；
- `cursor.Changed` → `GamepadCursorView.Update(cursor)`，并把高亮设为 `card?.Span ?? 吸附词的 WordSpan(词, 词)`（`OnLookupPropertyChanged` 里同样取这个合并结果）；
- `PlayerPage.Gamepad.cs`：`OnGamepadFrame` 在 `InputContext == PlayerWatch` 时 `cursor.Update(rightX, rightY, elapsed)`；
- `OnPointerActivity` 开头 `cursor?.Hide()`（仅在可见时）；`CloseCoreAsync` 取消订阅。

- [x] **步骤 7：设置页速度**

“手柄”组顶部加一行：名称“虚拟光标速度”、说明“推满右摇杆时光标移动的快慢”、`ComboBox`（`DisplayMemberPath="Label"`，选项来自 `CursorSpeedOptions`）。

- [x] **步骤 8：构建**

`dotnet build source/CineGloss.slnx -c Debug` 无警告；`PlayerPage.xaml.cs` ≤ 960 行。

- [x] **步骤 9：模拟手柄检查光标**

数据目录 `tmp/appdata-m5-t04`，模拟模式打开带 SRT 的样片，暂停在有字幕的位置（`press X`），截图到 `tmp/m5-t04/`：

1. `rstick 0.6 0 300`：光标出现在原文行中央附近并向右移动；控制栏没有出现；
2. 继续小幅移动直到吸附：光标变蓝、位于单词下方，该词高亮；
3. `press A`：卡片立即出现在该词上方；`press A`：卡片关闭；
4. `press A` 打开后 `rstick 0.8 0 200` 移到别的词：原卡片关闭；
5. `press RightThumb`：光标跳到当前字幕第一个词并吸附；
6. 不动等 3.5 秒：光标消失；再推摇杆时从消失前的位置出现；用 `Invoke-AppWindow -Action MoveCursor` 移动鼠标：手柄光标立即消失。

- [x] **步骤 10：同步文档、自审、开 PR、合并**

删除 architecture-player 5.4 标注；`acceptance.md` 登记 A10～A11。开 PR（INP-03、UX-DIC-02），CI 通过后合并。

- [x] **步骤 11：填写结果并继续下一个任务**

## T05：用户检查与 M5 收尾

**目标与验收：** 用户用真手柄完成需要设备和手感的检查；按反馈调整光标交互或速度；验收表走完一遍；记录写摘要；`status.md` 标 M5 完成；计划状态标已完成。只改文档，直接提交到 `main`；光标交互改动走 `m5/cursor-interaction` 分支和 PR；若需改速度数值，走 `m5/cursor-tuning`。

**依赖与已知事实：** T04 已合并。用户有 Xbox 协议手柄和真实片源（路径只在 `CLAUDE.local.md`）。

**阅读入口：** `acceptance.md`、`record.md`；`docs/status.md`；roadmap 2.5。

**Files：**

- Modify：`docs/tasks/2026-11-29-m5-gamepad/acceptance.md`、`record.md`、`plan/plan.md`（结果行、计划状态）；`docs/status.md`；速度调整时另改 `VirtualCursor.cs`、`VirtualCursorTests.cs`、architecture-player 5.4、本计划“光标速度”行
- Interfaces：不适用。

**失败与回滚：** 某项不通过时照实记“失败”，在 `status.md`“未完成”写一条并向用户提出修复任务；M5 只在失败项修复并复测通过后才标完成，否则 `status.md` 写“M5 进行中：等待 <修复任务>”。

**结果：** 用户检查 U01～U05 通过；光标交互改动合并为 `9234bc7`（PR #47）、`a9e63d5`（PR #48），速度未调整。

### 实施步骤

- [x] **步骤 1：交给用户检查**

在回复里给出启动命令（PowerShell：`$env:CINEGLOSS_DATA_DIR='E:\watch\tmp\appdata'` 后运行 `scripts/Start-App.ps1`，播放用户的真实片源）和检查单，等用户给出结果：

- **U01 逐键（INP-02）**：观看状态按 product-design-player 6.1 逐个按键试一遍，重点 A（显示 / 隐藏译文）、RT 按住 2×、方向键上下连发调音量、B 的返回顺序；
- **U02 光标手感（INP-03）**：右摇杆移动是否连续、吸附是否好用；设置里慢 / 中 / 快各试一次，说出合适的一档或希望更快 / 更慢；
- **U03 只用手柄全程**：首页 → 最近观看 → 播放 → ≡ 菜单切到双语 → ⧉ 面板从列表跳句 → RB 到翻译过程按主按钮开始或继续翻译（会产生少量费用，可选）→ 光标查词 → B 返回 → ≡ 打开设置，走完各组；
- **U04 异常情况**：播放中拔掉或关闭手柄再接上后 A 仍有效；按住 RT 时切到别的窗口，回来后倍速已恢复、仍按着的键不会误触发。

- [x] **步骤 2：按反馈调整光标并复测**

保留原速度。用户确认 U01～U04 通过，并要求吸附后立即显示释义，以及光标可见时按下右摇杆执行左键单击。同步 INP-03、UX-DIC-02、按键表与架构说明。代码走 `m5/cursor-interaction` 分支和 PR，CI 通过后合并。后续反馈补充底部控制栏悬停唤出，走 `m5/cursor-controls` 分支和 PR。请用户一并复测 U05。

- [x] **步骤 3：登记验收、记录和状态**

`acceptance.md` 每项写“通过 / 失败 / 未验证”和日期；`record.md` 开头写 3～5 行摘要，并保留“已知限制”节（系统文件选择框不能用手柄操作）；`status.md`：阶段表写 M5 完成及链接，“进行中任务”改为“无”，下一步写 M6 媒体库计划；计划状态改为 `已完成（<日期>，最终 SHA <最后一个代码任务的 SHA>）`。

- [x] **步骤 4：自审并提交推送到 `main`**

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到 T05 步骤 1，再在步骤 1 等用户的检查结果；任务之间不询问是否继续，不在中途结束回复。
- 必须停下的情况：只限“执行授权”节列出的三类。停下时说明事实、证据路径和需要的决定。
- 失败处理：按任务“失败与回滚”处理，在该任务“结果”行如实写一句，然后继续，不另行扩大修改或追加检查。
- 登记：
  - 开始执行时把“计划状态”改为“执行中”，随 T01 的 PR 提交；
  - 每完成一步勾选；每个任务合并后，把 squash 提交的短 SHA 写进它的“结果”行，这次计划更新随下一个任务的 PR 提交；
  - T04 的结果和 T05 的收尾随 T05 的提交；
  - 不另写执行日志。
- 中断恢复：以复选框和“结果”行为断点，先只读核对现场（`git status`、`git branch -a`、`gh pr list --state all`），已完成的跳过，从第一个未勾选步骤继续。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：在 `E:\watch` 实施，不用 worktree。每个代码任务在自己的 `m5/*` 分支上提交，PR 合并后回到 `main`。
  - 只显式暂存本任务改动的路径；执行前已有的、与本计划无关的用户改动不提交，也不 stash 或还原。
  - 规划时改动的文档若执行开始时还没提交，按 T01 步骤 1 直接提交到 `main`。
  - 未列入“执行授权”的 push、发布或部署不执行。
