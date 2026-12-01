# 架构：输入

用途：键盘、手柄和虚拟光标的技术方案：统一动作与上下文、控制栏唤出、手柄读取、焦点导航、虚拟光标；字幕命中表和查词卡片见 [architecture-player.md](architecture-player.md) 3.5，总览见 [architecture.md](architecture.md)。
更新：2026-12-01，v1.2（`TogglePlay` 和暂停状态不再唤出或锁定控制栏；v1.1 控制栏淡出后鼠标和虚拟光标只在唤出范围里唤出控制栏；v1.0 从 architecture-player.md 第 5 节移出；加控制栏唤出规则，手柄改为按帧读取，虚拟光标去掉吸附）。

## 1. 统一动作与上下文（INP 系列）

- 输入由 `InputCommand(Action, Amount, Direction, Phase)` 携带：跳转的数值为秒数，音量为步长，`SwitchSection` 为 ±1；`Navigate` 带方向；`Phase` 区分按下和松开，只有按住类动作（RT 的 `TemporarySpeedUp`）发出松开。`InputAction` 包含 `Point`、`Confirm`、`Back`、`TogglePlay`、`ShowLineTranslation`、`CycleSubtitleMode`、`PreviousCue`、`NextCue`、`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ReplayCue`、`TemporarySpeedUp`、`PointFirstWord`、`ToggleControls`、`ToggleSidePanel`、`Navigate`、`ToggleFullScreen`、`OpenFile`、`ToggleCueLoop`、`SwitchSection`、`More`、`OpenSettings`。
- 键盘映射 `KeyboardBindings` 不分上下文。手柄映射 `GamepadBindings` 按“上下文 × 按键 → 动作”组织，上下文有 `PlayerWatch`、`PlayerMenu`、`PlayerPanel`、`Browse`。每个绑定标明是否连发、是否按住。默认表按 [product-design-keys.md](../product-design/product-design-keys.md) 第 1～3 节写在代码里。设置里的只读按键表按这张表和产品按键说明展示。INP-05 以后改绑时替换这张表。
- 播放页的手柄上下文由 `PlayerFocus` 区域决定：视频（观看）、控制栏（菜单）、右侧面板（面板）。按 ≡ 在视频或面板与控制栏之间切换。面板打开时进入面板，关闭时回到视频。控制栏获得手柄焦点时暂停自动隐藏，字幕列表获得焦点时暂停自动滚动。

### 1.1 控制栏唤出（UX-PLY-03、product-design-keys.md 第 1 节“唤出控制栏”）

- Core 的 `InputActionTraits.ShowsControls(InputAction action)` 决定一个动作是否唤出控制栏：`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ToggleControls`、`ToggleFullScreen` 返回 `true`，其余（包括 `TogglePlay`）返回 `false`。键盘和手柄共用这一张表。暂停状态本身也不唤出或锁定控制栏。
- `PlayerViewModel.Handle` 只在 `ShowsControls` 为真时调用 `ReportActivity()`；`PlayerPage.OnGamepad` 不再无条件报告活动。观看状态以外（控制栏或面板有焦点）控制栏本来就因焦点保持显示，不受影响。
- 鼠标：点击总是报告活动。移动是否报告由 Presentation 的 `ControlsRevealBands.PointerMoveReveals(controlsVisible, inSubtitles, y, bands)` 决定：在字幕区域内（[architecture-player.md](architecture-player.md) 3.5）不报告，只更新查词和模糊行的指向；控制栏可见时区域外移动都报告；控制栏淡出后只有落在唤出范围里才报告。`RevealBands(HeaderBottom, BottomTop)` 由 `ControlsRevealBands.ForStage(stageTop, stageBottom)` 给出：`VideoStage` 在 `PlayerRoot` 坐标里的上边和下边各向内 16 px（`EdgeHeight`）。低位字幕的字幕区域下边离底约 40 px，与底部那一条之间留有空隙，移向字幕或稍微滑过头都不会唤出控制栏。
- 虚拟光标在视频区移动不报告活动；进入控制栏区域的规则见第 4 节。

## 2. 手柄读取

- 用 WGI `Gamepad`：只取第一个已连接的手柄；用 `GamepadAdded`、`GamepadRemoved` 维护，事件回到界面线程处理。
- 窗口激活时按帧读取：订阅 `Microsoft.UI.Xaml.Media.CompositionTarget.Rendering`，每帧读一次（16 ms 的 `DispatcherQueueTimer` 实际间隔在 15～31 ms 之间跳动，光标移动不匀，所以不用它）。两次读取的间隔用单调时钟计算。Core 的 `GamepadInterpreter` 把读数转成按下、连发、松开：扳机 ≥ 0.5 按下、< 0.3 松开；左摇杆按主轴转成四个方向，幅度 ≥ 0.5 按下、< 0.3 松开；方向键和左摇杆方向按住 400 ms 后每 100 ms 连发一次，其余按键不连发。连发按时间判断，与读取频率无关。
- 窗口失活、手柄断开、换页时释放持续动作并取消订阅；恢复后以当前读数为基线，按住的键要先松开才会再次触发。
- 不启用 WinUI 的手柄转键盘路由（`GamepadKeyRouting`）。XAML 收不到手柄按键，焦点移动和确认由第 3 节的焦点驱动完成。
- 开发调试：环境变量 `CINEGLOSS_GAMEPAD_EMULATION=1` 时，应用从命名管道 `CineGloss.GamepadEmulation` 读入模拟按键（脚本 `scripts/Send-Gamepad.ps1`），与真实读数合并后走同一条路径；没有真手柄时也照常按帧读取；未设置时不建管道。

## 3. 焦点导航（UX-NAV-09、UX-VIS-03）

- 方向：`FocusManager.TryMoveFocus`。搜索范围依次为打开的对话框、焦点所在的弹出菜单、页面给出的范围（浏览页为整个外壳，播放页为控制栏或右侧面板）。焦点不在范围内时，第一次按键只放置焦点。移动后焦点为键盘状态，显示双层描边。
- 确认：先交给焦点所在元素链上实现 `IGamepadTarget` 的页面或控件（如字幕列表和最近观看的行）；下拉框由应用直接打开、选中；其余依次用自动化接口的 Invoke、Toggle、ExpandCollapse、SelectionItem。文本框只获得焦点，输入文字要用键盘。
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
