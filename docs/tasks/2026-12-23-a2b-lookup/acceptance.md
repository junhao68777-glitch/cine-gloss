# A2b 查词验收

用途：记录 A2b（词典随包与后台安装、离线查词、横屏字幕面板、音轨文件顺序、ASS 原样模式、A2a 遗留检查）的验证结果、数字、未验证项与用户检查项。
更新：2026-12-24。

## 摘要

A2b 全部代码、共享测试、Android 双构建（0 警告）、双设备自动化与实机检查已完成；T07 **采用 `libass-android` OpenGL 模式**；`Offsetmp`、《疯狂的麦克斯》TrueHD 7.1 自动选轨与 2 分钟零卡顿、Emby S07E04 字幕冷读与点词全部通过。用户试用后调整了全屏按钮、返回和竖屏画面字幕；两个合并前必查项（手指点词准确度、卡片手感）已由用户确认通过。

## 自动化与构建结果

| 检查项 | 结果 |
| --- | --- |
| `dotnet build source/CineGloss.slnx -c Release` | 0 警告，0 错误 |
| `dotnet test --solution source/CineGloss.slnx -c Release --no-build` | 总计 1479：1471 通过，0 失败，8 跳过（`Core.Tests` 501、`Presentation.Tests` 521、`Infrastructure.Tests` 335、`PackedLexiconInstallerTests` 5/5） |
| `scripts/android/New-DictAsset.ps1` | `dict.bin` 21,392,643 字节（原 `dict.db` 52,629,504 字节），二次运行命中 `dict-asset: cached` |
| Android 双构建（最终 T07） | 正式包与自检包均 0 警告，0 错误 |
| APK 体积变化 | T01 基准 `14,868,765` B → T02 含词典 `35,964,966` B（+21.10 MB ≤25 MB，`assets/dict/dict.bin` 原样未压缩存储）→ T07 含 libass `38,554,119` B（+2.59 MB ≤5 MB） |

## 设备实测（红米 K70 / 小米平板 5）

| 项 | 平板 5 | 红米 K70 |
| --- | --- | --- |
| 词典首次后台解压 | `result=installed ms=968`，`opened ms=15` | `result=installed ms=847`，`opened ms=73` |
| 词典二次启动 | `result=already_installed ms=57`，`opened ms=147` | `result=already_installed ms=53`，`opened ms=89` |
| `cg_dict=slow` 中断恢复 | `started=slow` 后强杀 → 重启 `result=installed ms=1058` | `started=slow` 后强杀 → 重启 `result=installed ms=840`；完整跑约 `9429 ms` |
| 横屏 `cg_player=lookup`（S07E04） | `hit=20 total=20`，`lookup.open ms` 0～11 ms | `hit=20 total=20`，`lookup.open ms` 全 0 ms |
| 竖屏 `cg_player=lookup`（S07E04，含 10 次句间） | `hit=20 total=20`，`lookup.open ms` 0 ms | 两次运行均 `hit=19 total=20`（分别在 `index=11`/`index=9` 出现一次刚跳转平滑滚动未停稳）；`lookup.open ms` 0 ms |
| 横屏实机点 `Loop` 开卡 | — | `lookup.open ms=18`，卡片停在整块字幕上方 10 dp，未遮挡字幕 |
| 面板开合 5 次与控制栏测量 | 零 `playback.open`，`rebuffers=0 dropped=0 underruns=0`；平板控制栏“原文/双语/译文”单行显示无重叠 | 手机打开面板后画面缩至左侧，点空白关闭面板不唤出控制栏；控制栏各按钮互不重叠（`[257..3081]`） |
| T07 ASS OpenGL 模式（9 点对照） | 中心误差 X≤0.31%、Y≤1.46%（Georgia 0.04%/0.07%），淡入 35.25s(`167.3`) vs 37.5s(`319.3`) | 同左；无 SIGABRT |
| T07 稳定性（切换/横竖切/重进各 5 次） | 全部 `toggle_done=5`，无崩溃 | 全部 `toggle_done=5`，无崩溃 |
| T07 S07E04 1 分钟播放 | `first_frame ms=592`，`dropped=0 rebuffers=0` | `first_frame ms=718`，`dropped=0 rebuffers=0` |
| 《疯狂的麦克斯》自动选轨与播放 | 自动选中 `Original` TrueHD 7.1（`channels=8`），菜单顺序 俄语 → TrueHD → AC-3；2 分钟 `rebuffers=0 dropped=0 underruns=0`；`range=pq` | — |
| `Offsetmp`（MP4 `mov_text` 12 s 偏移） | — | `method=mp4`，跳句误差 +2～+18 ms，循环 `late_ms=3 / 9`；00:00:27.250 截图文字与句号一致 |
| Emby S07E04（K70） | — | 6 条英文轨冷读 `6118 ms`（`failed=0 method=cues`），`lookup.taps hit=20 total=20` |

## 用户试用后的交互调整（2026-12-24）

规则见 UX-AND-12、UX-AND-16、UX-AND-17、UX-AND-52。

| 项 | 平板 5 | 红米 K70 |
| --- | --- | --- |
| 全屏按钮 | 平板不再提供。原因：平放、自动旋转打开时请求竖屏，系统只在横屏中间显示小窗，并向应用发固定的重力读数 `0, 9.80665, 0`，旧代码随即恢复跟随旋转，表现为“跳到竖屏又跳回横屏” | 移到进度条右边，横屏和竖屏都在同一位置，通过 |
| 返回 | 横屏直接退出播放页，通过 | 横屏先回竖屏、竖屏再退出，通过 |
| 锁定旋转时的全屏 | 不适用 | 锁定后点全屏转为横屏并保持，返回回到竖屏，通过；用户把手机实际横过来，保持横屏，通过 |
| 竖屏画面字幕 | 打开后显示一行原文，通过。已存过设置的设备不受新默认值影响，本次在设置里手动打开 | 在设置里打开后显示一行原文，通过 |
| 记住字幕面板 | 打开后重新进入播放页自动打开；关闭后不再打开，通过 | 不适用 |
| 转屏后的字幕换行 | 竖屏转横屏后按新宽度换行，通过 | 通过 |

`Presentation.Tests` 531 项全部通过；安卓两种构建 0 警告。

## 界面核对

见 [ui-parity.md](ui-parity.md)：6 项均“一致”。

## 偏差与未验证项

- **ASS 回退字体**：`Assprobe` 样片未嵌入 `Arial`，在安卓上回退到默认字体时空格偏窄（如 `Defaulttext`、`Yellowtext`）；内封 `georgia.ttf`（`Georgia text`）显示完整正常。
- **CPM 构建配置**：因 .NET Android SDK 36.1.135 的 `JavaDependencyVerification` 与 CPM 存在兼容问题（读取空 `PackageReference.Version`），`CineGloss.App.Android.csproj` 设置了 `<ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>` 并显式列出版本。
- **S07E04 DV 图层 dataspace**：S07E04 为 Dolby Vision（平板 `UNKNOWN (0)`、K70 `0x10ca0000`）；HDR10 实片《疯狂的麦克斯》已确认 `range=pq`。
- **自动检查未覆盖**：K70 竖屏 `cg_player=lookup` 各出现 1 次平滑滚动中未命中的情况，用户用手指实测已确认通过；未用真实 `input` 脚本完整跑遍“播放中点词→切后台/桌面→回前台不自动播”（`PlayerActivity.OnStop` 已接 `NotifyManualPlayToggle()`，`k70-card-after-home` 因 `PlayerActivity` 非 exported 未能用 `am start` 直接拉回）、三个查词设置开关切换及《疯狂的麦克斯》K70 2 分钟播测。
- **K70 锁屏密码**：待用户自己解锁验证。

## 用户检查（合并前必查 + 合并后检查）

### 合并前必查（2026-12-24 用户确认全部通过）

1. K70 播放 S07E04，用手指横屏、竖屏各点 20 个单词，每种至少 19 个一次点中（AND-02）。
2. 卡片的打开、换词、点空白关闭、竖屏向下划走顺手，卡片内容看得清。

### 合并后检查（未做）

3. K70 打开卡片后锁屏，自己输入密码解锁，卡片还在，关闭后不播放。
4. 《疯狂的麦克斯》自动选中的英语音轨对白清楚、音画同步；打开面板时画面缩放自然。

## 共用目录

- ASS 样片与参考图：`E:\watch\tmp\shared\ass-probe\`
- Jellyfin/Emby 电影库新增：`E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\Assprobe Sample (2026)\Assprobe Sample (2026).mkv`
- PR 合并后 `android-a1a`、`media-server` 保持锁定供 A3 使用。
