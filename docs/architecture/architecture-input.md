# 架构：输入

用途：键盘、手柄和虚拟光标的技术方案：统一动作与上下文、控制栏唤出、手柄读取、焦点导航、虚拟光标、下拉框和横排卡片翻页、后台测试输入；字幕命中表和查词卡片见 [architecture-player.md](architecture-player.md) 3.5，总览见 [architecture.md](architecture.md)。
更新：2026-12-13，v1.5（加第 6 节后台测试输入，手柄模拟管道按进程区分并在窗口失活时照常读取；v1.4 记录退出全屏、DropdownBox 的实际接口和横排滚轮处理；v1.3 加第 1.2 节返回顺序里的“退出全屏”、第 5 节下拉框和横排卡片翻页的目标规则；v1.2 `TogglePlay` 和暂停状态不再唤出或锁定控制栏；v1.1 控制栏淡出后鼠标和虚拟光标只在唤出范围里唤出控制栏；v1.0 从 architecture-player.md 第 5 节移出；加控制栏唤出规则，手柄改为按帧读取，虚拟光标去掉吸附）。

## 1. 统一动作与上下文（INP 系列）

- 输入由 `InputCommand(Action, Amount, Direction, Phase)` 携带：跳转的数值为秒数，音量为步长，`SwitchSection` 为 ±1；`Navigate` 带方向；`Phase` 区分按下和松开，只有按住类动作（RT 的 `TemporarySpeedUp`）发出松开。`InputAction` 包含 `Point`、`Confirm`、`Back`、`TogglePlay`、`ShowLineTranslation`、`CycleSubtitleMode`、`PreviousCue`、`NextCue`、`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ReplayCue`、`TemporarySpeedUp`、`PointFirstWord`、`ToggleControls`、`ToggleSidePanel`、`Navigate`、`ToggleFullScreen`、`OpenFile`、`ToggleCueLoop`、`SwitchSection`、`More`、`OpenSettings`。
- 键盘映射 `KeyboardBindings` 不分上下文。手柄映射 `GamepadBindings` 按“上下文 × 按键 → 动作”组织，上下文有 `PlayerWatch`、`PlayerMenu`、`PlayerPanel`、`Browse`。每个绑定标明是否连发、是否按住。默认表按 [product-design-keys.md](../product-design/product-design-keys.md) 第 1～3 节写在代码里。设置里的只读按键表按这张表和产品按键说明展示。INP-05 以后改绑时替换这张表。
- 播放页的手柄上下文由 `PlayerFocus` 区域决定：视频（观看）、控制栏（菜单）、右侧面板（面板）。按 ≡ 在视频或面板与控制栏之间切换。面板打开时进入面板，关闭时回到视频。控制栏获得手柄焦点时暂停自动隐藏，字幕列表获得焦点时暂停自动滚动。

### 1.1 控制栏唤出（UX-PLY-03、product-design-keys.md 第 1 节“唤出控制栏”）

- Core 的 `InputActionTraits.ShowsControls(InputAction action)` 决定一个动作是否唤出控制栏：`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ToggleControls`、`ToggleFullScreen` 返回 `true`，其余（包括 `TogglePlay`）返回 `false`。键盘和手柄共用这一张表。暂停状态本身也不唤出或锁定控制栏。
- `PlayerViewModel.Handle` 只在 `ShowsControls` 为真时调用 `ReportActivity()`；`PlayerPage.OnGamepad` 不再无条件报告活动。观看状态以外（控制栏或面板有焦点）控制栏本来就因焦点保持显示，不受影响。
- 鼠标：点击总是报告活动。移动是否报告由 Presentation 的 `ControlsRevealBands.PointerMoveReveals(controlsVisible, inSubtitles, y, bands)` 决定：在字幕区域内（[architecture-player.md](architecture-player.md) 3.5）不报告，只更新查词和模糊行的指向；控制栏可见时区域外移动都报告；控制栏淡出后只有落在唤出范围里才报告。`RevealBands(HeaderBottom, BottomTop)` 由 `ControlsRevealBands.ForStage(stageTop, stageBottom)` 给出：`VideoStage` 在 `PlayerRoot` 坐标里的上边和下边各向内 16 px（`EdgeHeight`）。低位字幕的字幕区域下边离底约 40 px，与底部那一条之间留有空隙，移向字幕或稍微滑过头都不会唤出控制栏。
- 虚拟光标在视频区移动不报告活动；进入控制栏区域的规则见第 4 节。

### 1.2 返回顺序（INP-01、INP-02、product-design-keys.md 第 1、3 节）

- `PlayerViewModel.Back(bool isFullScreen)` 每次只做第一项能做的：关闭释义卡片 → 关闭菜单 → 控制栏焦点退回 → 关闭右侧面板 → `isFullScreen` 为真时返回新增的 `PlayerViewAction.ExitFullScreen` → 返回 `ExitPlayer`。
- `PlayerPage` 用 `AppWindow.Presenter.Kind == FullScreen` 作为 `isFullScreen`，键盘 Esc、手柄 B 和打开菜单时的 Esc 都走这里；`ExitFullScreen` 切回 `Overlapped`，不离开播放页。
- 屏幕左上角的返回按钮传 `false`：仍先关卡片、菜单、面板，之后直接退出播放页（全屏时先退出全屏再返回）。鼠标点返回按钮的意思就是离开。

## 2. 手柄读取

- 用 WGI `Gamepad`：只取第一个已连接的手柄；用 `GamepadAdded`、`GamepadRemoved` 维护，事件回到界面线程处理。
- 窗口激活时按帧读取：订阅 `Microsoft.UI.Xaml.Media.CompositionTarget.Rendering`，每帧读一次（16 ms 的 `DispatcherQueueTimer` 实际间隔在 15～31 ms 之间跳动，光标移动不匀，所以不用它）。两次读取的间隔用单调时钟计算。Core 的 `GamepadInterpreter` 把读数转成按下、连发、松开：扳机 ≥ 0.5 按下、< 0.3 松开；左摇杆按主轴转成四个方向，幅度 ≥ 0.5 按下、< 0.3 松开；方向键和左摇杆方向按住 400 ms 后每 100 ms 连发一次，其余按键不连发。连发按时间判断，与读取频率无关。
- 窗口失活、手柄断开、换页时释放持续动作并取消订阅；恢复后以当前读数为基线，按住的键要先松开才会再次触发。
- 不启用 WinUI 的手柄转键盘路由（`GamepadKeyRouting`）。XAML 收不到手柄按键，焦点移动和确认由第 3 节的焦点驱动完成。
- 开发调试：环境变量 `CINEGLOSS_GAMEPAD_EMULATION=1` 时，应用从命名管道 `CineGloss.GamepadEmulation.<进程号>` 读入模拟按键（脚本 `scripts/Send-Gamepad.ps1`），与真实读数合并后走同一条路径；没有真手柄、窗口失活时也照常按帧读取，失活期间只用模拟读数，不读真手柄；未设置时不建管道。用法见第 6 节。

## 3. 焦点导航（UX-NAV-09、UX-VIS-03）

- 方向：`FocusManager.TryMoveFocus`。搜索范围依次为打开的对话框、焦点所在的弹出菜单、页面给出的范围（浏览页为整个外壳，播放页为控制栏或右侧面板）。焦点不在范围内时，第一次按键只放置焦点。移动后焦点为键盘状态，显示双层描边。
- 确认：先交给焦点所在元素链上实现 `IGamepadTarget` 的页面或控件（如字幕列表和最近观看的行）；下拉框按普通弹出菜单处理（第 5.1 节）。其余依次用自动化接口的 Invoke、Toggle、ExpandCollapse、SelectionItem。文本框只获得焦点，输入文字要用键盘。
- 返回：先关对话框、弹出菜单、下拉框，再走页面的返回顺序。弹出菜单由焦点驱动登记，打开时聚焦已勾选项或第一项，关闭后焦点回到打开它的按钮。
- 焦点描边：获得焦点的元素统一设为外层黑色 2 px、内层白色 2 px。
- 键盘：浏览页开启 XAML 自带的方向键焦点导航（`XYFocusKeyboardNavigation`）；播放页的方向键仍是快捷键。

## 4. 虚拟光标（INP-03、UX-DIC-02）

- 径向死区 0.20，输出 `t = clamp((r − 0.20) / 0.80, 0, 1)`。每帧位移 = 方向 × t^1.7 × 速度 × Δt；Δt 用单调时钟，最大取 50 ms。速度（摇杆推满时）：慢 600、中 1000、快 1600 逻辑像素 / 秒。
- 光标坐标用视频区的 XAML 逻辑像素，单词的指向范围换算到同一坐标系。光标不吸附：显示位置始终是摇杆算出的坐标；指着的词 = 坐标落在其指向范围里的那个词（与鼠标共用 [architecture-player.md](architecture-player.md) 3.5 的 `WordHitAreas.Find`），落在空白处为无。`VirtualCursor.Snap` 和吸附距离 28 / 36 px 删除；`GamepadCursor.Snapped` 改名 `PointedWord`，`X`、`Y` 直接返回坐标。
- 第一次出现在当前原文行中央，之后从上次的位置出现；出现那一帧只放置不移动。3 秒没有移动就隐藏，卡片打开期间不隐藏；鼠标移动时立即隐藏。
- 指着的词变化时立即通过 `PlayerLookup.OpenAt` 打开卡片，换词更新卡片，离开所有单词或隐藏光标时关闭由光标打开的卡片。按 B 关闭后，指向新的词才会打开卡片。只在观看状态且词典可用时响应。光标的样子固定为白色圆点加细黑边，不随指着的词变色。
- 光标也参与字幕区域和模糊行的判断（[architecture-player.md](architecture-player.md) 3.4、3.5），规则与鼠标相同。
- 光标通常画在卡片层，控制栏弹出菜单打开后改画在不接收指针输入的上层 `Popup`。按下右摇杆时，光标隐藏则跳到首词，光标可见则在应用内命中当前位置，调用按钮、弹出菜单项或滑块的操作。
- 虚拟光标是否停在控制栏上由 `ControlsRevealBands.CursorOverControls(controlsVisible, inSubtitles, inControlsRect, y, bands)` 判断：落在字幕区域里时不算；控制栏可见时用控制栏的布局矩形；控制栏淡出后只看光标是否进入底部唤出范围（`y >= BottomTop`），从侧面移向低位字幕时不会唤出。光标进入时立即唤出控制栏；离开或隐藏时解除悬停，控制栏恢复约 3 秒的自动隐藏计时。鼠标和虚拟光标的悬停状态各自记录。

## 5. 下拉框和横排卡片翻页（UX-VIS-24、UX-VIS-25）

### 5.1 下拉框

- App.Windows 的 `Controls/DropdownBox`（UserControl）替换全部 `ComboBox`：设置页 10 个（声音输出设备、看完阈值、原文字号、译文字号、字幕底边距、原文模式下的译文、句子条位置、服务商、模型名、光标速度），翻译面板 3 个（字幕轨、模型、思考强度）。
- 框是一个按钮：当前项文字加箭头，不能输入、不会选中文字。点开一个 `Flyout`，常规位置为 `BottomEdgeAlignedLeft`。下方空间不够且上方更宽裕时用 `TopEdgeAlignedLeft`。选项在 `ListView` 中，每项 36 px，最多显示 8 项，超出的选项可滚动。菜单沿用 WinUI 的展开和收起动效，打开时箭头以 150 ms 旋转 180°，框底色为 20%。
- `Items` 接收 `DropdownItem(Label, Aside, Mark, Value)` 列表，`SelectedIndex` 与 `SelectedItem` 表示当前值。用户改选时发出 `SelectionChanged`。`Header` 设置选择块上的小字标题，`CanOpen` 控制触发按钮能否打开菜单。模型菜单通过 `Opening` 触发模型目录查询，`MenuNote` 显示查询结果。`InputPlaceholder` 控制底部输入框和“使用”按钮，回车或点击后发出 `TextSubmitted` 并关闭。
- 手柄与键盘：`FocusDriver.Track(flyout)` 登记；打开时焦点落在当前项；↑↓ 或方向键移动，Enter / A 选中并关闭，Esc / B 关闭，焦点回到框。

### 5.2 横排卡片翻页

- App.Windows 的 `Controls/ShelfPager`（UserControl）：两个 32 px 圆形图标按钮，依赖属性 `Target` 指向这一行的 `ScrollViewer`，放在标题行右侧。按钮 `IsTabStop = false`，不进键盘和手柄焦点；内容放得下时隐藏，到头时按钮禁用（35% 不透明）。用于首页三行、详情页的全部文件、剧集、演员。
- 卡片内容层 `Target.Content` 处理 `PointerWheelChanged`。普通竖向滚轮让外层页面的 `ScrollViewer` 滚动（`ChangeView(null, VerticalOffset − delta, null)`）。Shift + 竖向滚轮让卡片行横滚（`ChangeView(HorizontalOffset − delta, null, null)`）。两者都标记事件已处理并把目标位置限制在可滚动范围内。横向滚轮交给该行的 `ScrollViewer`，触摸板两指横扫走 DirectManipulation。
- 翻页位置由 Presentation 的纯函数 `ShelfPaging` 计算（`ShelfCard(double Start, double Width)` 是卡片在内容里的位置，`margin` 是行两侧留白 56 px）：卡片完整可见指 `Start − margin ≥ offset − 1` 且 `Start + Width + margin ≤ offset + viewport + 1`。
  - `Next(cards, offset, viewport, margin, maxOffset)`：第一张右边超出可见范围的卡片成为第一张，返回 `Start − margin`，不超过 `maxOffset`；
  - `Previous(cards, offset, viewport, margin)`：设当前第一张完整可见的卡片为 j，目标 = `cards[j].Start + cards[j].Width + margin − viewport`，返回第一张 `Start − margin ≥ 目标 − 1` 的卡片的 `Start − margin`，不小于 0；j 因此成为最后一张完整可见的卡片。
  - 滚动用 `ChangeView` 带动画（约 400 ms）；`ViewChanged`、`SizeChanged` 时刷新按钮可用状态（`offset > 1` 可向左，`offset < maxOffset − 1` 可向右）。
- 焦点移到看不全的卡片时的自动滚动不变（UX-VIS-04）。

## 6. 后台测试输入（开发调试）

测试脚本操作应用时不动用户的真实鼠标、键盘焦点和前台窗口，用户可以照常用电脑。只在开发和测试时开启，正式使用不建管道。

- 启动：`scripts/Start-App.ps1 -TestInput` 设置 `CINEGLOSS_TEST_INPUT=1` 和 `CINEGLOSS_GAMEPAD_EMULATION=1`，等窗口出现后把它放到所有窗口最底层（不激活），输出进程号。要拿进程号时在同一个 PowerShell 里用 `& scripts/Start-App.ps1` 调用；另起 `pwsh` 并把输出赋给变量会一直等到应用退出，因为应用继承了输出管道。
- 操作：`scripts/Invoke-AppWindow.ps1 -Action <动作> -ProcessId <进程号>`，同时开着多个 CineGloss 窗口时必须给进程号（并行会话各测各的）。
  - `Screenshot`：`scripts/Capture-Window.cs` 用 Windows.Graphics.Capture 截这个窗口，窗口被遮住也能截到，包括 SwapChainPanel 里的视频，不画鼠标指针；输出灰度均值和标准差。最小化的窗口截不到，脚本先把它不激活地还原到最底层再截。图片必须放在 `tmp/` 下。
  - `Resize`、`SendToBack`：改窗口大小（物理像素）、放到最底层，都不激活窗口。
  - `Click`、`MoveCursor`、`Leave`、`Key`、`Type`、`State`：经命名管道 `CineGloss.TestInput.<进程号>` 发给应用，每行一条命令，应用回一行 `ok …` 或 `error …`，脚本遇到 `error` 抛出异常。坐标是相对窗口左上角的像素，与截图一致。
  - `CursorState`：读系统指针是否显示，只读。
- 应用内实现：`TestInputServer` 负责管道收发，把每行交给界面线程上的 `TestInputDriver` 执行。
  - 按键：先交给当前页面的 `IKeyHandler.HandleKey(key, control)`（`ShellPage`、`PlayerPage` 的真实按键处理也走这个方法），页面不处理时再按焦点元素处理：Tab 和方向键用 `FocusManager.TryMoveFocus`，Enter、Space 走第 3 节的确认，Esc 关闭弹出层。文本框里只模拟 Space、Tab、Esc；Enter 等文本框自己的按键处理不模拟，回复里注明未处理。
  - 输入文字：替换焦点文本框的选中内容；焦点不在文本框时回复 `error`。
  - 点击：`VisualTreeHelper.FindElementsInHostCoordinates` 先查打开的弹出层，再查页面，取最上层的元素，沿父级找第一个能确认（第 3 节的自动化接口）或能获得焦点的元素，先聚焦再确认。点在对话框外不做任何事，点在弹出菜单外关闭它。`PlayerPage` 另外收到一次按下（`ITestPointerHandler`），与真实点击一样报告活动。
  - 指针移动：只有 `PlayerPage` 处理（`ITestPointerHandler`），换算到 `PlayerRoot` 坐标后与真实指针事件走同一个方法（控制栏唤出、字幕悬停查词、模糊行指向）；是否进入控制栏、查词卡片按命中测试判断。其他页面只记一次非手柄输入。`Leave` 等同指针离开播放页。
  - `State` 回复当前页面、焦点元素、打开的弹出层数和缩放比例，不截图也能确认操作结果。
- 局限：管道不经过系统输入，以下仍需真实输入或人工检查：XAML 控件自带的按键行为（文本框里的 Enter、滑块和列表的方向键）、悬停提示和悬停动画、进度条拖动、双击全屏。
