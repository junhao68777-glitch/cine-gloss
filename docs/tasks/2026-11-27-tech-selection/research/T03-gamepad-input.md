# T03 手柄接口与输入抽象调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

- Windows V1 推荐先用 `Windows.Gaming.Input.Gamepad`（WGI）。它提供设备增删事件、按钮位和归一化轴，适合首版 Xbox 协议手柄和重新连接。若非打包 WinUI 3 实机在当前 Windows、驱动或 `wid` 焦点场景下失效，优先评估系统自带的 XInput 1.4。将 SDL3 留作扩大第三方手柄覆盖时的候选。（推断） [S1][src-s1] [S2a][src-s2a] [S2b][src-s2b] [S3][src-s3] [S4][src-s4]
- 三类设备先生成统一动作，再由播放器按当前界面状态决定效果。① render API 模式可直接命中 XAML 的字幕与控制层。② `wid` 模式将播放器逻辑坐标转换到实际视频/叠加区域，再查询 T02 建议的同一份字幕排版命中表。两者都使用应用内虚拟光标和同一套动作、焦点状态，分别校验视频子 HWND、菜单和全屏切换对输入的影响。（推断）
- 首版保持 WinUI 的手柄转键盘路由关闭，以应用自己读取的手柄状态作为唯一手柄输入路径。播放器只在自己的应用窗口处于活动状态时消费输入。失焦、断连或关闭窗口时释放 RT 临时倍速等持续动作，恢复时以当前读数建立基线，等按住的按钮释放再允许触发。（推断） [S1][src-s1] [S5][src-s5] [S6][src-s6]

## 选项与取舍

### 读取接口

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| WGI `Gamepad` | 系统接口。启动枚举 `Gamepad.Gamepads`，用 `GamepadAdded` / `GamepadRemoved` 维护设备，`GetCurrentReading()` 取快照。摇杆 `double` `[-1,1]`，扳机 `[0,1]`。 | 官方要求应用有焦点。微软列出 GIP 和 XUSB，普通 HID 手柄能否出现在 `Gamepad` 集合中取决于设备和驱动。 | 适合作为 INP-02 的首选。用 Windows SDK 的 .NET WinRT 投影，选单一活动设备，将设备事件转交输入线程或 UI dispatcher。（推断） [S1][src-s1] [S2a][src-s2a] [S2b][src-s2b] |
| XInput 1.4 | 对系统 `xinput1_4.dll` 做 P/Invoke。摇杆每轴为有符号 16 位 `[-32768,32767]`，扳机无符号 8 位 `[0,255]`。兼容能向系统呈现为 XInput 的设备，包括第三方 Xbox 兼容手柄。 | `XInputGetState` 读取 0～3 槽，靠轮询发现插拔，槽号会复用。空槽可每几秒查询一次。Windows 10 起 `XInputEnable` 已弃用，其文档称系统根据窗口焦点管理输入。 | WGI 实测有阻塞时的备选。DirectInput/HID 设备及 WinUI 失焦、恢复和子窗口表现待测，产品层统一按活动状态门控。（推断） [S3][src-s3] [S4][src-s4] [S7][src-s7] |
| SDL3 + C# 绑定 | 标准化映射并允许添加映射，候选第三方型号更多。用 `SDL_EVENT_GAMEPAD_ADDED` / `REMOVED` / `REMAPPED` 维护设备。摇杆每轴 `[-32768,32767]`，扳机 `[0,32767]`。 | 需要分发对应架构的原生 SDL3 和 C# 绑定，维护主线程事件泵。默认屏蔽后台事件，可用 `SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS=1` 允许。 | 有扩大设备范围的需求时再采用。需验证实际型号，以及 WinUI 不创建 SDL 窗口时的后端与焦点行为。（推断） [S8][src-s8] [S9][src-s9] [S10][src-s10] [S11][src-s11] [S12][src-s12] |

轴数值是 API 范围，实际有效精度取决于硬件和驱动。

### 焦点路由与重复触发

- WinUI 3 早期存在手柄焦点导航缺口。2026-09 合并到 `microsoft-ui-xaml` 主线的 #11853 描述了可选变更 `GamepadKeyRouting`，默认关闭。在支持该 API 的 Windows 11 24H2（UniversalApiContract 19）上启用时，进程收到键盘虚拟键，方向键走 XY 焦点，Enter/Space 可触发控件，Esc 可关闭控件。这可能和应用读取 A、B、方向键形成两次响应。合并记录只能证明主线状态。锁定的 Windows App SDK 1.8 发行说明未列该功能，仍须用实际包检查是否出现按键路由。（推断） [S5][src-s5] [S6][src-s6] [S13][src-s13]
- 升级到提供该可选变更的版本时，保持项目与启动代码未启用该项。如果进程曾主动启用且系统支持，可用进程级 `Windows.UI.Input.GamepadKeyRoutingConfiguration.TrySetKeyRoutingEnabled(false)`。`XYFocusKeyboardNavigation=Disabled` 控制箭头键在对应范围内的 XY 焦点导航，无法单独消除 A 键变成 Enter/Space 的行为，而且会影响真实键盘。仅在能可靠判明来源时，才考虑在 `PreviewKeyDown` 处理已经消费的键。① 在 XAML 内切换子焦点核对单次触发。② 还要验证 `wid` 子 HWND 获得 Win32 焦点时，主窗口仍能更新输入，并检查 Alt+Tab、全屏和弹层返回。（推断） [S5][src-s5] [S14][src-s14] [S15][src-s15]

### 虚拟光标

- 读数按径向死区处理。初始可用半径 `0.20`、曲线指数 `1.7`，均为待调经验值。设摇杆原始幅度 `r`，输出 `t = clamp((r - deadzone) / (1 - deadzone), 0, 1)`，方向取归一化原始向量。每帧位移取 `方向 × t^1.7 × 用户速度 × Δt`，用单调时钟并限制 UI 卡顿后的 `Δt`。扳机单独设进入/退出阈值，避免边缘抖动。手柄处理可从约 60 Hz 的前台循环起步，轴持续积分、按钮用按下和松开边沿，菜单重复由业务层独立设定。（推断） [S2a][src-s2a] [S2b][src-s2b] [S7][src-s7] [S9][src-s9]
- 保留连续的虚拟坐标，显示与确认从当前可见字幕的命中表选最近单词，同步更新高亮。产品设计给出约 28 px 的吸附半径和 3 秒无移动后隐藏。实现时按设计逻辑像素换算 DPI，优先直接落入词矩形的候选，再按到矩形的距离选词。可加退出半径滞回以抑制来回跳动，换字幕或隐藏时清除吸附。按 R3 指向当前句第一个可查询词。用户调的是光标速度，死区可由后续实机调校。（推断）（出处：`E:/watch/docs/product-design/product-design-player.md` 第 6 节，`E:/watch/docs/requirements.md` INP-01～INP-05、NFR-01）

### 动作与配置草案

下列枚举与分派是建议接口（推断）。`InputAction` 可包含 `Point`、`Confirm`、`Back`、`TogglePlay`、`ShowLineTranslation`、`CycleSubtitleMode`、`PreviousCue`、`NextCue`、`RaiseVolume`、`LowerVolume`、`SeekBack`、`SeekForward`、`ReplayCue`、`TemporarySpeedUp`、`PointFirstWord`、`ToggleControls`、`ToggleSidePanel`、`Navigate`。动作事件携带 `Pressed` / `Released` / `Changed` 及必要的方向或点坐标。原始设备键名和 WinUI 元素不进入播放器业务动作。按键含义依产品设计。（出处：`E:/watch/docs/product-design/product-design-player.md` 第 6 节，`E:/watch/docs/requirements.md` INP-01～INP-05、NFR-01）

| 来源与状态 | 默认映射 |
| --- | --- |
| 鼠标和键盘 | 鼠标移动发 `Point`，点击词或当前控件发 `Confirm`。键盘 `T` 直接发 `ShowLineTranslation`，播放键或快捷键接 `TogglePlay`。文本输入框编辑时按作用域屏蔽播放器快捷键。 |
| 手柄观看 | 右摇杆积分后发 `Point`，R3 发 `PointFirstWord`，A 发 `Confirm`（吸到词则查词，否则显示当前句译文），B 发 `Back`（按释义卡、菜单、右面板、离开观看顺序处理）。X 播停，Y 切换字幕，方向左右换句、上下调音量，LB/RB 后退或前进 10 秒，LT 重播当前句，RT 按下临时 2×、松开恢复原速度。Menu 切控制栏，View 切右面板，左摇杆在观看态禁用，Xbox 键留给系统。 |
| 手柄菜单与右面板 | 左摇杆和方向键发 `Navigate`，A 确认、B 返回。字幕列表内 A 跳到所选 cue，B 关面板。上下文切换清理积压动作与重复计时。 |
| 未来触屏 | Android 适配器用触点命中生成 `Point` / `Confirm`，用控件或系统返回生成同一业务 `Back`。Windows 的键名、焦点路由和手柄 SDK 留在宿主。 |

绑定配置按 `输入设备类别 × 上下文 × 物理控件（含轴方向）→ 动作和触发方式` 保存，带版本、恢复默认、同上下文冲突检查，并分别持久化光标速度。预留重绑时暂缓常规分派，保留退出和恢复默认入口。RT 绑定需成对产生按下/松开，失焦或更换绑定时释放旧动作。多后端调试时仅选一路产生业务动作，避免同一实体手柄被 WGI 与 XInput 重复读取。（推断）

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| INP-01 | 部分（方案） | 键鼠动作对应规格，`T` 直接显示当前句译文。保留真实键盘焦点行为，文本编辑按作用域屏蔽播放器快捷键。 |
| INP-02 | 部分（方案） | Xbox 协议手柄优先用 WGI，XInput 为兼容候选。播放、换句、字幕模式、音量和 A 键译文统一交给动作层，待全流程实测。 |
| INP-03 | 部分（方案） | 应用内右摇杆光标，按帧计算位移、速度可调、吸附词边界并按设计自动隐藏。 |
| INP-04 | 不涉及 V1 实现 | 后续触屏可复用 `Point`、`Confirm` 和 `Back` 等动作。 |
| INP-05 | 部分（方案） | 动作绑定可替换、检查冲突并恢复默认，独立保存每种上下文的手柄绑定。 |
| NFR-01 | 部分（方案） | WinUI 和设备 API 适配留在宿主，纯 .NET 动作与状态可供未来触屏接入。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| WGI、XInput 1.4 | Windows 自带 API | 调用系统 DLL 和使用 Windows SDK 的类型投影即可。 | [S1][src-s1] [S3][src-s3] |
| SDL3、`ppy.SDL3-CS` 2026.1002.1 | 分别为 zlib、MIT | 可用，按实际选定的原生包、绑定和映射数据核对随包通知。 | [S16][src-s16] [S17][src-s17] |

## 待用户决定

1. 根据主对话的 Windows 手柄实测，决定 V1 保持 WGI 首选、切换至 XInput，或因目标设备清单引入 SDL3。保留 `wid` 和 render API 两种输入验证条件。
2. 首次设备试用后确认默认速度与死区，决定 INP-05 的完整按键改绑在哪个版本开放。推荐先预留统一动作和配置格式。（推断）

## 未核实

- 本轮未运行试验程序，WinUI 3 1.8 非打包环境的 WGI/XInput 读数、焦点/热插拔、按住 RT 时切焦点以及 A/B/方向键是否重复触发，等待主对话按实机结果确认。建议分别在 ① 与 ② 下记录输入快照、顶层激活事件、XAML 键事件和业务动作次数。
- SDL3 C# 绑定只核对公开包资料。若成为候选，需用实际 WinUI 宿主测试只初始化手柄模块时的 SDL 事件泵和前后台行为，并验证目标手柄的有线、蓝牙和接收器模式。手柄实际有效精度、光标速度和长期漂移也待设备测量。

## 来源

- **P1** 原项目 `E:/watch/docs/product-design/product-design-player.md` 第 6 节；`E:/watch/docs/requirements.md` INP-01～INP-05、NFR-01。
- **S1** [Windows.Gaming.Input 命名空间与焦点限制][src-s1]（访问 2026-11-27）。
- **S2** [Gamepad 类型][src-s2a]、[读数、设备增删及兼容协议][src-s2b]（访问 2026-11-27）。
- **S3** [XInput 槽位与轮询建议][src-s3]（访问 2026-11-27）。
- **S4** [`XInputEnable` 弃用及焦点][src-s4]（访问 2026-11-27）。
- **S5** [WinUI 上游 PR #11853，手柄转键盘的默认值、支持版本与进程级关闭方式][src-s5]（访问 2026-11-27）。
- **S6** [Windows App SDK 1.8 发行说明][src-s6]（访问 2026-11-27）。
- **S7** [XInput 原始轴范围与死区常量][src-s7]（访问 2026-11-27）。
- **S8** [SDL3 后台 joystick/gamepad 事件][src-s8]（访问 2026-11-27）。
- **S9** [SDL3 轴读数范围][src-s9]（访问 2026-11-27）。
- **S10** [SDL3 手柄增删和重映射事件][src-s10]（访问 2026-11-27）。
- **S11** [SDL3 自定义兼容映射][src-s11]（访问 2026-11-27）。
- **S12** [SDL3 泵事件及线程要求][src-s12]（访问 2026-11-27）。
- **S13** [WinUI 上游 issue #6891，WinUI 3 的历史手柄焦点差异][src-s13]（访问 2026-11-27）。
- **S14** [WinUI `XYFocusKeyboardNavigation` 的适用范围][src-s14]（访问 2026-11-27）。
- **S15** [WinUI `PreviewKeyDown` 的隧道路由][src-s15]（访问 2026-11-27）。
- **S16** [SDL 许可证][src-s16]（访问 2026-11-27）。
- **S17** [NuGet ppy.SDL3-CS 包和许可证元数据][src-s17]（访问 2026-11-27）。

[src-s1]: https://learn.microsoft.com/en-us/uwp/api/windows.gaming.input?view=winrt-28000
[src-s2a]: https://learn.microsoft.com/en-us/uwp/api/windows.gaming.input.gamepad
[src-s2b]: https://learn.microsoft.com/en-us/windows/uwp/gaming/gamepad-and-vibration
[src-s3]: https://learn.microsoft.com/en-us/windows/win32/xinput/getting-started-with-xinput
[src-s4]: https://learn.microsoft.com/en-us/windows/win32/api/xinput/nf-xinput-xinputenable
[src-s5]: https://github.com/microsoft/microsoft-ui-xaml/pull/11853
[src-s6]: https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-1-8
[src-s7]: https://learn.microsoft.com/en-us/windows/win32/api/xinput/ns-xinput-xinput_gamepad
[src-s8]: https://wiki.libsdl.org/SDL3/SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS
[src-s9]: https://wiki.libsdl.org/SDL3/SDL_GetGamepadAxis
[src-s10]: https://wiki.libsdl.org/SDL3/SDL_GamepadDeviceEvent
[src-s11]: https://wiki.libsdl.org/SDL3/SDL_AddGamepadMapping
[src-s12]: https://wiki.libsdl.org/SDL3/SDL_PumpEvents
[src-s13]: https://github.com/microsoft/microsoft-ui-xaml/issues/6891
[src-s14]: https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.uielement.xyfocuskeyboardnavigation
[src-s15]: https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.uielement.previewkeydown
[src-s16]: https://github.com/libsdl-org/SDL/blob/main/LICENSE.txt
[src-s17]: https://www.nuget.org/packages/ppy.SDL3-CS/2026.1002.1
