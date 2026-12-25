# A6 安卓发布实施计划

> 面向未参与本次会话的实施者。写完计划不自动执行；用户要求“按计划执行”后，先读“执行授权”和“执行交接约定”，再从第一个任务连续做到最后一个。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。

**目标：** 在 GitHub 发布安卓版 1.0.0：有独立的版本号和发布流程，启动后能发现新版本，覆盖安装不丢数据，Windows 版的更新和下载链接不受影响。

**架构：** `android-v*` 标签触发单独的工作流，由一个打包脚本构建并核对签名、版本、许可文件和组件，再发布为不标 Latest 的正式版。应用从 GitHub 的发布列表里只挑 `android-v` 正式版，用新的共享视图模型给出横幅和“关于”页的状态，下载交给浏览器。Windows 的更新代码不动。

**技术栈：** .NET SDK 10.0.404 + `android` 工作负载 10.0.405.1；PowerShell 7；GitHub Actions；xUnit。应用不新增依赖。

**规格：** 本计划“规格依据”节（设计在会话中定稿，没有单独的设计文件）；原型 [android.html](../../product-design/prototypes/android.html)（用户已定稿）；[roadmap-android.md](../../roadmap/roadmap-android.md) 的 A6；[requirements-android.md](../../requirements/requirements-android.md) 的 AND-01～AND-09。与旧文档冲突时以“规格依据”为准，T05 同步改写旧文档。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\android-a6`（`tmp/` 已被 Git 忽略）

**任务分支与基线：** `a6/release`；基线：`0d93e8a`

**合并方式：** 检查后合并（改动涉及签名和发布流程）。必查项：T05 步骤 6。合并方法：squash。发布（T06、T07）在合并之后做。

**本计划：** `E:\watch\docs\tasks\2026-12-25-a6-release\plan.md`；执行开始后以执行目录下同一相对路径的文件为准。

**创建时间：** 2026-12-25 18:14（UTC+08:00）

**计划状态：** 已完成（2026-12-25，`24f0910`）

**摘要：** 安卓版 1.0.0 已于 2026-12-25 发布。发布流程、应用内更新检查和开源许可页随 PR #95 合并；用 0.9.0、0.9.1 两个正式测试版实测过发现新版和覆盖安装，两台设备数据都保留，Windows 的更新和下载链接不受影响。首发“必须”项全部通过，平板 4K AV1 丢帧由用户放行。

## 需要用户做的事

| 时间 | 事项 |
| --- | --- |
| T05 步骤 3 前 | 两台设备连上电脑并解锁；在设备上重新登录 Emby |
| T05 步骤 6 | 合并前检查，约 5 分钟 |
| T06 步骤 1 | 确认签名密钥和口令已离线备份；同意发布 0.9.0、0.9.1，并在测完后删除 |
| T06 步骤 4 | 在手机上走一次“下载更新 → 安装”，约 3 分钟 |
| T07 步骤 2 | 同意发布 1.0.0；有“必须”项没通过时，决定是否放行 |

## 规格依据

### A. 已定稿的行为

**版本和发布**

- 安卓单独编号，标签 `android-v<主>.<次>.<修订>`，首个正式版 `android-v1.0.0`；测试包可带 `-test.N`。安装包名 `CineGloss-android-<版本>.apk`。
- `versionCode = 主×1000000 + 次×10000 + 修订×100 + 尾数`。正式版尾数 99；`-test.N`、`-dev.N` 尾数为 N（1～98），没写 N 时为 1。所以 `0.0.0-dev` 是 1，`0.9.0` 是 90099，`1.0.0` 是 1000099。次版本和修订号不超过 99。
- 设备上装了正式版以后，再装开发包要在构建时加 `-p:Version=<下一个修订版本>-dev.1`，例如 `1.0.1-dev.1`；默认的 `0.0.0-dev` 会因版本更低而装不上。
- 发布时缺少签名密钥，或证书指纹不符，立即停止，不退回调试密钥。PR 的 CI 仍可用调试密钥。
- 发布不标为 Latest，附 SHA-256 和安卓专用的下载说明，正文取 `docs/releases/<标签>.md`。
- 发布前检查：如果多一个发布会把 Windows 的最新版挤出发布列表的前 10 条，就停止。
- 安装包体积只记录，不专门优化。

**许可**

- 许可文件打进安装包，“关于 → 开源许可”离线可看。沿用设置子页的样式，是一个文字页。
- 打包时核对安卓的依赖和原生库，有没登记的就停止。
- `libass.so` 里每个组件写明提交号。FFmpeg 和 `libass.so` 的对应源码由本仓库归档。

**更新提示（AND-08）**

- 应用启动 10 秒后检查一次，每次启动只一次；失败不提示。开发版 `0.0.0-dev` 启动时不检查，手动检查照常。
- 只认标签完全符合 `android-v数字.数字.数字`、不是草稿也不是预发布、带有对应 APK 的发布，取其中版本最高的。
- 有新版时，首页、媒体库、最近观看的顶部显示横幅“发现新版本 x.y.z”、按钮“下载更新”和 ×。点 × 后本次运行三页都不再显示，“关于”里仍能看到。播放页、详情页、设置页不显示。
- “登录已失效”的横幅优先，两条不同时出现。
- “关于”组第一行：

  | 状态 | 标题 | 说明 | 按钮 |
  | --- | --- | --- | --- |
  | 没检查 | 检查更新 | 无 | 检查 |
  | 检查中 | 检查更新 | 正在检查更新… | 检查（转圈，不可点） |
  | 没有新版 | 检查更新 | 已是最新版本 | 检查 |
  | 失败 | 检查更新 | 检查更新失败，请检查网络后重试（警告色） | 检查 |
  | 有新版 | 发现新版本 x.y.z | 用浏览器下载安装包，下载后点开安装。设置、译文和观看记录都会保留。 | 下载更新 |

- “下载更新”用浏览器打开 APK 地址，不申请安装权限。没有“自动下载更新”开关。
- “关于”组在设置列表里的说明改为“版本和更新、开源许可、分享日志”。

**横幅位置**

- 媒体库、最近观看：横幅在标题上方，把标题往下推，不盖住标题和按钮。首页、详情页仍叠在剧照上部。
- 首页、最近观看、详情页：横幅随内容一起滚走。海报墙的标题本来就固定不动，横幅和标题一起固定。

**对话框**：底色不透明，后面的内容不透出来。

### B. 规划时核实的事实（2026-12-25，`main` 为 `0d93e8a`）

- **原目录有两个未提交改动**，本计划以它们为前提：`docs/product-design/prototypes/android.html`、`scripts/android/Export-PrototypeShots.ps1`。本计划文件也未入库。
- **重新翻译停下后不能继续的问题已在 A4a 修好**：`TranslationPanelViewModel` 显示可点的“继续重新翻译”，测试 `Stopped_retranslation_can_continue` 覆盖。大图百分比是现有译文的进度，仍是 100%。本计划不改翻译代码。
- 签名证书的 SHA-256（公开信息）：`d4b6ad51426cebb3b1377fd795230e812771d88ca195c298b725dc3c300e1b56`。GitHub Secrets `ANDROID_KEYSTORE_BASE64`、`ANDROID_KEY_PASSWORD` 已存在。没找到密钥已备份的记录。
- 两台设备上现在是正式密钥签名的开发包，`versionCode=1`，可以直接升级到 0.9.0。
- 仓库现有 8 个发布，Latest 是 `v1.5.0`。Windows 版用 Velopack 1.2.161 的 `GithubSource`，只读发布列表的前 10 条，再去掉预发布，没有 `releases.win.json` 的跳过。README 的徽章和下载链接取 Latest。
- `release.yml` 由 `v*` 触发，`android-v*` 不会触发它。
- 本机注册了一份用户的 Windows 安装，所以不在本机运行安装程序，Windows 的更新检查改用 Velopack 的 `TestVelopackLocator` 验证。
- 共享的 `UpdateViewModel` 默认自动下载，还有“立即重启”，不适合安卓。安卓的 `NoAppUpdater` 只供 `AboutViewModel` 使用，保留。
- 现在的安装包约 38.7 MB，里面没有任何许可文件。`libass.so` 编入了 libunibreak，`THIRD-PARTY-NOTICES.md` 没有登记。
- `libass-android` v0.6.0-rc01 的 `libass-cmake` 子模块为 `bb90da1a1b13ed455d13a3d9d72c7ea9c177b34d`，各组件提交：

  | 组件 | 仓库内提交 |
  | --- | --- |
  | libass | `4a05d8127f525943ebf45fdc6497c9e665947f0d` |
  | Expat | `12cf0b1f25f026a022fe728ad8f7e3d017285b80` |
  | Fontconfig | `0f236723a3c26bd9745e32ba2b3ee21e5f809295` |
  | FreeType | `0a0221a1347e2f1e07c395263540026e9a0aa7c7` |
  | FriBidi | `68162babff4f39c4e2dc164a5e825af93bda9983` |
  | HarfBuzz | `36cb489cb02ce4b92099669ba9f9bea348eff93f` |
  | libunibreak | `3ce4bfa3129ff3738046a44a6db533d2ce25af2b` |

- FFmpeg 为 `573f2b81ebd97da81def2ba762e81b0328547004`，Media3 为 `8c6678b657ede1e7883fc164ef73ed483c7796c3`。预发布 `deps-media3-ffmpeg-1.11.1-r1` 有配置、LGPL 2.1 全文和版本号，源码只是链接到上游。
- Xamarin 的绑定包为 `MIT AND Apache-2.0`，包里有 `LICENSE.md` 和 `THIRD-PARTY-NOTICES.txt`。安卓运行时的声明在 SDK 的 `packs/Microsoft.NETCore.App.Runtime.Mono.android-arm64/<版本>/` 和 `packs/Microsoft.Android.Runtime.Mono.36.android-arm64/<版本>/` 的 `THIRD-PARTY-NOTICES.TXT`，约 82 KB 和 145 KB。
- `Dialog`（`Ui/Controls/OverlayControls.cs`）和 `InputDialog` 的卡片用 `Palette.Frosted`（86% 不透明）。原型用 `--panel`（即 `Palette.PanelBackground`）加 1 dp 的 `--line` 边框（即 `Palette.Divider`）。
- `PageHost` 把 `expiredBanner` 作为固定浮层加在 `pages` 上，底色是很淡的半透明；`HomePage`、`RecentPage`、`TitleDetailPage` 是滚动视图，`PosterWallPage` 只有海报列表滚动。

### C. 本计划的细化决定

- 安卓的许可说明单独写成纯文本 `licenses/android/NOTICES.txt`，作为唯一来源；`THIRD-PARTY-NOTICES.md` 第 6 节只留概述和链接。这样应用里直接显示，不会出现表格符号。
- 源码归档放在新的预发布 `android-native-source-r1`。FriBidi 编在 `libass.so` 里，所以连同它的其他组件和构建脚本一起归档，用户才能重新编译。
- 横幅继续由 `PageHost` 持有，滚动时按页面的滚动量移动，不放进各页的内容里。各页重画时不用重新挂载。
- 安卓发布规则写进新文档 `docs/architecture/architecture-android-release.md`：`architecture-release.md` 已有 16.9 KB，加进去会超过 20 KB。

## 全局约束

- 路径都相对执行目录，命令都在执行目录运行。以 `Shell/`、`Pages/`、`Ui/`、`SelfTest/`、`Home/` 开头的路径在 `source/CineGloss.App.Android/` 下；`Core/`、`Infrastructure/`、`Presentation/` 指 `source/CineGloss.Core/` 等项目，`tests/` 指 `source/tests/`。
- 不改 Windows 的行为、`release.yml` 和 `scripts/New-ReleaseNotes.ps1`。不改 `Build-Dict.ps1`、`Core/Lexicon/`、`CueText.cs`、`DictBuilder`（会让词典重新生成）。
- 共享项目不引用安卓 API。日志只写 `update check <ok|none|failed> <毫秒>`，不写网址。更新请求的 User-Agent 固定为 `CineGloss-Android`，不带设备信息。
- 页面只用 `Ui/Theme` 和 `Ui/Controls`；缺颜色或控件时先加进去。界面以原型 CSS 的数值为准（px 对应 dp），文案逐字照抄。可点的控件都有无障碍名称，触摸高度不小于 48 dp（原型写明更小的除外）。
- 签名目录 `E:\tools\cinegloss-android\signing\` 只确认文件是否存在，不读取、复制或输出内容。密钥、口令和 Secrets 不写进日志。
- 发布说明不写“已知限制”“未验证项”。提交、PR 和发布不加 AI 署名。
- 允许写入：执行目录内的 `source/`、`scripts/`、`.github/`、`licenses/`、`docs/`、`README.md`、`THIRD-PARTY-NOTICES.md`、`AGENTS.md`、`tmp/`。仓库外只有 `E:\watch\tmp\deps\`、`E:\watch\tmp\worktrees\android-a1a\tmp\a1a-servers\` 里服务器的运行数据、`E:\tools\cinegloss-android\` 里的 NuGet、Maven 缓存和 `temp\`。
- 禁止：改动原目录和其他 worktree 里的文件（执行授权和交接约定写明的除外）；修改或复制 `D:\迅雷云盘` 里的文件；读取 `*.dpapi` 和口令文件；动用户的鼠标和前台窗口；使用裸 `git stash`；停止不是自己启动的程序。软件、缓存和测试数据不放到 C 盘。
- 手机是用户的个人设备：每次输入或截图前先确认前台是 CineGloss（T06 步骤 4 中浏览器和安装界面由用户操作）。
- 执行目录的不入库输入：
  - 依赖：`$env:CINEGLOSS_DEPS_DIR='E:\watch\tmp\deps'`，运行 `./scripts/Get-Deps.ps1 -Purpose runtime,devtool,android`、`./scripts/Build-Dict.ps1`（预期 `dict: cached`）、`./scripts/android/New-DictAsset.ps1`。
  - 安卓工具链：`$env:CINEGLOSS_ANDROID_TOOLCHAIN='E:\tools\cinegloss-android'`，再点源运行 `. ./scripts/android/Use-AndroidToolchain.ps1`。它会改 `DOTNET_ROOT`、`PATH` 和 NuGet 目录，所以 Windows 的构建和测试放在另一个 PowerShell 进程里运行。
  - Windows 测试样片：`./scripts/New-TestSamples.ps1 -OutDir tmp/samples`。
  - 原型参考图：`./scripts/android/Export-PrototypeShots.ps1 -Phone 411x914 -Tablet 711x1138`，输出到 `tmp/android-ref/`。
- 共用数据目录：无新增。测试服务器在已锁定的 `E:\watch\tmp\worktrees\android-a1a`；在那个目录运行 `./tmp/a1a-servers/t10-switch.ps1 -Target Jellyfin|Emby|StopJellyfin`，占 `localhost:8096`。`-Target Emby` 要求已有防火墙规则“CineGloss test servers 8096”，没有时退出码为 3，这时不新建规则，Emby 项记为未验证。停止 Emby 的办法是切回 Jellyfin，再用 `StopJellyfin`。
- 清理脚本：`C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1`（需要 PowerShell 7）。清理 worktree 只用它，不直接运行 `git worktree remove`：`media-server` 里有指向 `D:\迅雷云盘` 的文件夹链接。
- 磁盘：E 盘规划时约剩 11 GB。构建前少于 8 GB 时，先删执行目录里可重新生成的构建产物，再删 `E:\watch\tmp\a4c\`（A4 补测的构建输出），不删别处的文件。
- 构建命令（都要求 0 警告）：
  - 共享和 Windows：`dotnet build source/CineGloss.slnx -c Release`；按测试类运行 `dotnet test --project source/tests/<项目> -c Release --no-build --filter-class "*<类名>"`。
  - 安卓：`dotnet build source/CineGloss.App.Android -c Release --artifacts-path tmp/a6/official`；自检包加 `-p:CineGlossSelfTest=true` 并改为 `tmp/a6/selftest`。两种包不能共用输出目录。
- 验证强度：个人项目，单人使用；两台设备只覆盖安装，不清数据、不卸载。验证只使用各任务列出的命令与判据；计划外的发现记为建议交用户。各任务只跑编译和本任务列出的检查；全量测试和上机检查集中在 T05，发布相关的检查在 T06、T07。

## 执行授权

用户要求“按计划执行”即授权本节操作，执行中不再逐步确认。发布 0.9.x 和 1.0.0 除外：用户要求这两次在执行前各确认一次。

- 固定操作：按“执行交接约定”建立执行目录和任务分支、`git fetch`、快进本地默认分支、移入本计划文件、交付前变基到最新默认分支；用清理脚本移除已合并的 worktree 及其分支；推送任务分支、开一个 PR、读取 CI 结果、更新 PR 描述，并在用户确认必查项通过后合并这一个 PR。合并到 `main` 不触发发布。
- 原目录的未入库改动：T01 步骤 1 把“规格依据 B”列出的两个文件复制进执行目录。PR 合并后逐个比较原目录的内容和 T01 提交里的内容：完全相同的在原目录用 `git restore -- <路径>` 还原，好让本地 `main` 能快进；有任何不同就保留，并告诉用户。
- 允许的操作：
  - 在全局约束列出的位置读写、删除本计划产生的文件；NuGet、Maven 还原；依赖和词典脚本；切换和停止测试服务器；从 GitHub 下载“规格依据 B”列出的提交的源码包和许可文本。
  - T02：创建预发布 `android-native-source-r1` 并上传源码包、清单和校验值。
  - 合并后，把只含文档的提交直接推到 `main`：T07 的发布说明，以及发布后的 README、状态和计划记录（[roadmap.md](../../roadmap/roadmap.md) 第 2.1 节允许）。
  - 用户在 T06 步骤 1 同意后：推送 `android-v0.9.0`、`android-v0.9.1` 标签触发发布；测完用 `gh release delete <标签> --cleanup-tag --yes` 删除这两个发布和标签。流程失败时可以删除自己刚推的这个标签，修好后重推。
  - 用户在 T07 步骤 2 同意后：推送 `android-v1.0.0` 触发发布；发现严重问题时按 T07“失败与回滚”改为预发布。
  - T06、T07 发现要改代码时：每次修复推送一个 `a6/release-fix-<n>` 分支、开一个 PR，CI 通过后 squash 合并。
  - Latest 被改到安卓版时，用 `gh release edit <原来的 Windows 标签> --latest` 改回。
  - 对两台设备：`adb install --no-incremental -r`、`am start`、`am force-stop`、`adb reverse`、`logcat`、`screencap`、`uiautomator dump`、`dumpsys`、`input`、`cmd connectivity airplane-mode enable|disable`、`settings` 读写 `accelerometer_rotation` 和 `user_rotation`。测完恢复原值；锁屏密码由用户输入。
  - 自检命令 `cg_server=expire|restore`、`cg_update`、`cg_check=privacy`。在应用里播放和删除测试 Jellyfin、Emby 影片的观看记录。
  - 修改完成对应任务所必需的接线文件；原清单外的改动补进该任务的 Files，并在“结果”里说明原因。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。
- 等用户连接设备、登录、检查或确认发布不算停下，先做不需要它的项。
- 其他失败：按“执行交接约定”的“失败处理”办，不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 安卓发布被标成 Latest，或把 Windows 版挤出前 10 条 | Windows 旧版仍能找到新版，README 链接不变 | T02 步骤 5 的发布前检查；T06 步骤 3 |
| 密钥缺失或用错 | 发布停止，不产生安装包 | T02 步骤 4 的两种失败情况 |
| 发布列表里混有 Windows 版、预发布、缺 APK 的安卓版 | 不当成新版本 | T04 测试 `Ignores_other_releases` |
| 自动检查还没结束，用户点了“检查” | 按钮显示检查中，最后给出结果，不卡住 | T04 测试 `Manual_check_joins_startup_check` |
| 覆盖安装后数据丢失 | 设置、译文、观看记录都在 | T06 步骤 2、4 |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `Presentation/Shell/BrowseBanner.cs` | 当前页该显示哪条横幅 | T01、T04 |
| `source/CineGloss.App.Android/AndroidVersion.targets` | 由版本号算 `versionCode`，拒绝不合规的版本号 | T02 |
| `scripts/android/Build-Package.ps1` | 构建安装包，核对签名、版本和组件，输出 APK 和 SHA-256 | T02 |
| `scripts/android/Test-Components.ps1`、`third-party-components.json` | 依赖、原生库、许可文件的核对 | T02 |
| `scripts/android/Test-ReleaseWindow.ps1` | 发布前确认不影响 Windows 更新 | T02 |
| `scripts/android/New-ReleaseNotes.ps1` | 安卓发布页正文 | T02 |
| `scripts/android/Get-NativeSource.ps1`、`native-source.lock.json` | 下载并校验要归档的源码 | T02 |
| `scripts/Test-WindowsUpdateFeed.cs` | 用 Velopack 模拟旧 Windows 版检查更新 | T02 |
| `.github/actions/prepare-android/action.yml` | CI 和发布共用的安卓构建准备 | T02 |
| `.github/workflows/android-release.yml` | `android-v*` 发布 | T02 |
| `licenses/android/` | 安卓的许可说明和许可全文 | T02 |
| `Pages/Settings/LicensesPage.cs` | 离线的开源许可页 | T03 |
| `Core/Updates/`、`Infrastructure/Updates/GitHubReleaseFeed.cs` | 版本比较、挑选新版本、读取发布列表 | T04 |
| `Presentation/Settings/ReleaseUpdateViewModel.cs` | 安卓的更新状态和文案 | T04 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 写入边界 |
| --- | --- | --- | --- |
| T01 | 原型入库；横幅不盖标题；对话框不透明 | 无 | 原型、`Shell/`、`Pages/`、`Ui/`、`Presentation/Shell/` |
| T02 | 安卓打包、核对和发布流程；源码归档 | 无 | `scripts/`、`.github/`、`licenses/`、安卓工程文件、`THIRD-PARTY-NOTICES.md` |
| T03 | 离线的开源许可页 | T02 的许可文件 | `Pages/Settings/`、安卓工程文件 |
| T04 | 更新检查和提示 | T01 的横幅 | Core、Infrastructure、Presentation、`Shell/`、`Pages/Settings/`、`SelfTest/` |
| T05 | 集成检查、文档、合并 | T01～T04 | 文档；检查中发现问题的源码 |
| T06 | 用 0.9.0、0.9.1 实测发布和升级 | T05 已合并 | GitHub 发布、两台设备 |
| T07 | 发布 1.0.0 | T06 | GitHub 发布、README、文档 |

## T01：横幅和对话框

**目标与验收：** “登录已失效”横幅不盖住标题、按钮和段落；对话框后面的内容不透出来。

**阅读入口：** `Shell/PageHost.cs` 的 `PlaceContent`、`RefreshIndicators`、`OnBannerLayoutChanged`；`Ui/Controls/OverlayControls.cs` 的 `Dialog`、`Banner`；`Ui/Controls/InputDialog.cs`；原型的 `.banner` 样式和 `notice()`。

**Files：**

- Create：本计划文件；`Presentation/Shell/BrowseBanner.cs`；`tests/CineGloss.Presentation.Tests/Shell/BrowseBannerTests.cs`
- Modify：“规格依据 B”列出的两个文件；`Shell/PageHost.cs`；`Pages/Home/HomePage.cs`、`Pages/Library/PosterWallPage.cs`、`Pages/Recent/RecentPage.cs`、`Pages/Detail/TitleDetailPage.cs`；`Ui/Controls/OverlayControls.cs`、`Ui/Controls/InputDialog.cs`、`Ui/Theme/Palette.cs`

**Interfaces：**

- Produces：
  - `public enum BannerKind { None, Expired, Update }`
  - `public static BannerKind BrowseBanner.Choose(PageKey page, bool expired, bool update)`
  - `IBrowserPage` 增加 `int ScrollOffset { get; }` 和 `event EventHandler? Scrolled`；海报墙的 `ScrollOffset` 恒为 0。
  - `Banner` 支持图标、底色、白色按钮和可选的关闭按钮 `Close`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`ef4f3ba`）。新横幅样式单独做成 `NoticeBanner`：原 `Banner` 连接页和播放页仍在用圆点样式，保持不变。

### 实施步骤

- [x] **步骤 1：移入未入库的改动**。按“执行交接约定”建好执行目录后，把原目录的 `android.html`、`Export-PrototypeShots.ps1` 和本计划复制到同一相对路径，`git diff --stat` 只应有这两个文件的改动和新增的计划。单独提交。
- [x] **步骤 2：写 `BrowseBannerTests`**：

```csharp
[Theory]
[InlineData(PageKey.Home, true, true, BannerKind.Expired)]
[InlineData(PageKey.Movies, false, true, BannerKind.Update)]
[InlineData(PageKey.Recent, false, true, BannerKind.Update)]
[InlineData(PageKey.Detail, false, true, BannerKind.None)]
[InlineData(PageKey.Detail, true, false, BannerKind.Expired)]
[InlineData(PageKey.Settings, true, true, BannerKind.None)]
public void Chooses_one_banner(PageKey page, bool expired, bool update, BannerKind expected) =>
    Assert.Equal(expected, BrowseBanner.Choose(page, expired, update));
```

- [x] **步骤 3：实现横幅**。
  - 外观照原型：登录失效底色 `#3A2023`、图标 `ic_server`；更新底色 `#26262B`、图标 `ic_info`；圆角 14，字号 13，按钮高 36、白底。两种横幅高度相同（52 dp）。
  - 顶边位置（`topInset` 为状态栏高度）：

    | 页面 | 手机 | 平板 |
    | --- | --- | --- |
    | 媒体库、最近观看 | `topInset + 8` | `topInset + 60` |
    | 首页 | `topInset + 54` | `topInset + 60` |
    | 详情页 | `topInset + 56`（在返回按钮下面） | `topInset + 60` |

  - 媒体库、最近观看的标题顶边：手机在横幅底边下 14 dp，平板在下 22 dp。没有横幅时位置不变。
  - 首页、最近观看、详情页滚动时，横幅的 `TranslationY` 等于负的 `ScrollOffset`；换页时归零再按新页取值。
  - 层次从下到上：页面内容、横幅、顶部导航、返回按钮。这样平板滚动时横幅从顶部导航下面过去。
  - T01 里 `update` 参数固定传 `false`，T04 接上。
- [x] **步骤 4：对话框**。`Dialog` 和 `InputDialog` 的卡片改用 `Palette.PanelBackground`，加 1 dp 的 `Palette.Divider` 边框。其他用 `Frosted` 的地方不动。
- [x] **步骤 5：检查并提交**：解决方案和安卓正式包编译 0 警告；`BrowseBannerTests` 通过。

## T02：发布流程

**目标与验收：** 推送 `android-v*` 标签就能得到用正式密钥签名、带许可文件和校验值的发布；密钥不对、依赖没登记、会影响 Windows 更新时停止。

**阅读入口：** `.github/workflows/{ci,release}.yml`；`scripts/{New-ReleaseNotes,Test-ThirdPartyComponents,Get-LibmpvSource}.ps1`；`scripts/libmpv-source.lock.json` 的格式；`scripts/android/{Use-AndroidToolchain.ps1,build-media3-ffmpeg.sh}`；[architecture-release.md](../../architecture/architecture-release.md) 第 3～5 节。

**Files：**

- Create：“文件职责”中标为 T02 的文件
- Modify：`source/CineGloss.App.Android/CineGloss.App.Android.csproj`；`.github/workflows/ci.yml` 的 `android` 任务；`THIRD-PARTY-NOTICES.md` 第 6 节
- 禁止写入：`release.yml`、`scripts/New-ReleaseNotes.ps1`

**Interfaces：**

- Produces：
  - `Build-Package.ps1 -Version <版本> -OutDir <目录> [-AllowDebugKey]`：输出 `CineGloss-android-<版本>.apk` 和 `SHA256SUMS.txt`，并打印体积。`-VerifyOnly <APK>` 不构建，只核对给定的 APK。
  - `Test-Components.ps1 -AssetsFile <project.assets.json> -Apk <路径>`
  - `Test-ReleaseWindow.ps1 [-ReleasesJson <文件>]`：不给文件时读 GitHub。
  - `New-ReleaseNotes.ps1 -Tag <标签> -PackageDir <目录> -OutFile <文件>`
  - 安装包内的 `assets/licenses/NOTICES.txt`、`assets/licenses/index.txt`（每行一个文件名，按显示顺序）和各许可全文，供 T03 读取。

**失败与回滚：** 源码归档上传到一半失败时，用 `gh release upload --clobber` 重传缺的文件；校验值对不上时用 `gh release delete android-native-source-r1 --cleanup-tag --yes` 删除后重建。其余为本地改动，修复后重跑本任务检查。

**结果：** 完成（`a658e7a`）

### 实施步骤

- [x] **步骤 1：版本号**。`AndroidVersion.targets` 按“规格依据 A”的公式设置 `ApplicationVersion`，替换写死的 1；版本号不合规时编译报错。用 `dotnet msbuild source/CineGloss.App.Android -getProperty:ApplicationVersion -p:Version=<版本>` 核对：

  | 版本 | 结果 |
  | --- | --- |
  | `0.0.0-dev` | 1 |
  | `0.9.0` | 90099 |
  | `0.9.1` | 90199 |
  | `1.0.0-test.2` | 1000002 |
  | `1.0.0` | 1000099 |

- [x] **步骤 2：许可文件**。
  - `licenses/android/NOTICES.txt`：纯文本，列出安装包里的全部组件、来源、版权和许可证，包括 .NET 与安卓运行时、AndroidX、Media3、Kotlin 及协程、Guava 等绑定包、SQLite、CommunityToolkit.Mvvm、libass-android、`libass.so` 的八个部分（七个组件和 `libc++_shared.so`，写明提交号，补上 libunibreak 的 zlib 许可）、FFmpeg、词典数据、Inter。写明 FFmpeg 和 FriBidi 按 LGPL 2.1 或更高版本分发、源码在 `android-native-source-r1`。组件的版权声明从各自的许可文件取，不凭记忆写。
  - 许可全文：LGPL 2.1、FreeType License、libass、Fontconfig、Expat、HarfBuzz、libunibreak、libass-android 的许可原文，两份运行时声明，放在 `licenses/android/`。Apache 2.0 用仓库已有的，Inter 的 OFL 用依赖目录里的。
  - 工程文件把它们和根目录 `LICENSE` 作为资源放进 `assets/licenses/`。
  - `THIRD-PARTY-NOTICES.md` 第 6 节改为概述，链接到 `licenses/android/NOTICES.txt`。
- [x] **步骤 3：组件核对**。`Test-Components.ps1` 照 Windows 版的写法，任一项不符就列出并以非 0 退出：
  - `project.assets.json` 的 `net10.0-android/android-arm64` 目标里，每个 `package` 都被清单覆盖，清单的每个模式至少匹配一个包；只在构建时使用的（如 `Microsoft.NET.ILLink.Tasks`）在清单里注明。
  - 工程里的每个 `AndroidMavenLibrary` 和 `AndroidLibrary` 都在清单里。
  - APK 的 `lib/arm64-v8a/` 里，除 `libaot-*.so` 外的每个 `.so` 都在清单里。
  - 清单每个组件的名称出现在 `NOTICES.txt`，列出的许可文件在 APK 里。
  - 仓库里的两份运行时声明与当前 SDK `packs/` 中 10.0 和 36 的最高版本一致（忽略换行符差别）。
- [x] **步骤 4：打包脚本**。`Build-Package.ps1` 构建后核对，任何一项不符就停止：包名 `com.cinegloss.app`、`versionName`、`versionCode`、只有 `arm64-v8a`、证书指纹等于“规格依据 B”的值、组件核对通过。`apksigner` 和 `aapt2` 取 SDK 里最新的 build-tools。`-AllowDebugKey` 只跳过密钥和指纹的要求。检查：
  - 本机打出 `0.9.0` 的包，全部通过。
  - 清空两个签名变量后运行，以非 0 退出，并说明缺少正式密钥，输出目录里没有 APK。
  - 不带签名变量、加 `-AllowDebugKey` 打一个包，再用 `-VerifyOnly` 核对它，以非 0 退出，并说明指纹不符。
- [x] **步骤 5：发布前检查**。`Test-ReleaseWindow.ps1` 读取 `releases?per_page=9` 和 `releases/latest`：Latest 的标签符合 `^v\d+\.\d+\.\d+$`，并且在这 9 条里，才通过。用两份自造的 JSON 各跑一次：Windows 版在第 9 条时通过，在第 10 条时不通过。再对真实仓库运行一次，应通过。
- [x] **步骤 6：Windows 更新模拟**。`scripts/Test-WindowsUpdateFeed.cs` 是单文件 C# 程序，引用 `Velopack` 1.2.161，用 `UpdateManager(GithubSource(仓库, null, false), null, TestVelopackLocator("CineGloss.App", <版本>, <临时目录>, null))` 检查更新，只打印找到的版本。对当前仓库运行 `--version 1.4.0`，应输出 `1.5.0`。`TestVelopackLocator` 用不了时，改用 `GithubSource.GetReleaseFeed` 取列表并输出最高版本。
- [x] **步骤 7：工作流**。
  - 把 `ci.yml` 里安装工作负载、取依赖、生成词典的步骤移进 `prepare-android`，两个工作流共用。`ci.yml` 改用 `Build-Package.ps1 -AllowDebugKey`，工件名不变。
  - `android-release.yml`：推送 `android-v*` 时在 `ubuntu-latest` 运行，权限 `contents: write`。标签必须符合 `^android-v(\d+)\.(\d+)\.(\d+)(-test\.\d+)?$`。顺序：缺 Secrets 就停止 → 步骤 5 的检查 → 还原密钥 → 打包（不带 `-AllowDebugKey`）→ 无论成败都删除密钥 → 生成说明 → `gh release create <标签> <APK> SHA256SUMS.txt --verify-tag --latest=false`，标题 `CineGloss 安卓版 <版本>`，带后缀时加 `--prerelease` → 确认 Latest 仍是原来的 Windows 标签，不是就改回并让流程失败。
  - 发布说明：正文取 `docs/releases/<标签>.md`，去掉“用途”“更新”两行；没有时写“测试版本，仅用于验证发布流程。”后面固定附：需要 Android 13 或更高版本、64 位 ARM 手机或平板；用浏览器下载后点开安装，系统可能要求允许浏览器安装应用；SHA-256 表；许可和源码链接。
- [x] **步骤 8：源码归档**。`native-source.lock.json` 列出“规格依据 B”的各提交：FFmpeg、Media3、libass-android、libass-cmake 和七个组件，字段与 `libmpv-source.lock.json` 的 `components` 相同。`Get-NativeSource.ps1` 下载、校验，并生成 `README.md`（各组件的提交、许可和编译方法：FFmpeg 用 `build-media3-ffmpeg.sh`，`libass.so` 用 libass-android 的 Gradle 工程，把源码放回子模块位置）和 `SHA256SUMS.txt`。创建预发布 `android-native-source-r1`（`--prerelease --latest=false`），上传后重新下载一遍核对校验值，并确认 Latest 仍是 `v1.5.0`。
- [x] **步骤 9：检查并提交**：解决方案和安卓正式包编译 0 警告；步骤 1、4、5、6 的结果符合预期。

## T03：开源许可页

**目标与验收：** 飞行模式下，“关于 → 开源许可”能看到全部许可文字，滚动不卡，返回回到“关于”。

**Files：**

- Create：`Pages/Settings/LicensesPage.cs`
- Modify：`Pages/Settings/AboutSection.cs`、`Pages/Settings/SettingsPage.cs`

**Interfaces：**

- Consumes：T02 的 `assets/licenses/index.txt` 和其中的文件。
- Produces：`AboutSection` 的构造函数增加 `Action openLicenses`。

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`b044a6a`）

### 实施步骤

- [x] **步骤 1：文字页**。后台读取资源，按段落放进 `RecyclerView`（全文 300 KB 左右，不能放进一个文本框）；每个文件前显示它的名称作小标题。文字可以选择复制。读取失败时写“无法读取许可文件”。
- [x] **步骤 2：接进设置**。标题“开源许可”，左边是返回按钮，手机和平板都有；平板只替换右栏。这一页不套 `ScrollView`。返回键、返回按钮都回到“关于”；`HasBackAction` 随之更新；横竖屏切换后仍在这一页。“开源许可”这一行不再打开网页。
- [x] **步骤 3：检查并提交**：安卓正式包和自检包编译 0 警告。

## T04：更新检查

**目标与验收：** “规格依据 A”的“更新提示”全部实现。

**阅读入口：** `Presentation/Settings/UpdateViewModel.cs`（检查、日志和线程的写法，不沿用下载部分）及其测试；`Infrastructure/Metadata/TmdbMetadataProvider.cs`（`HttpClient` 的写法）；`SelfTest/TmdbSelfTest.cs`；`Home/MainActivity.cs`。

**Files：**

- Create：`Core/Updates/{ReleaseVersion,ReleaseInfo,AndroidReleaseSelector}.cs`；`Core/Abstractions/IReleaseFeed.cs`；`Infrastructure/Updates/GitHubReleaseFeed.cs`；`Presentation/Settings/ReleaseUpdateViewModel.cs`；`SelfTest/UpdateSelfTest.cs`
- Modify：`AppServices.cs`、`Home/MainActivity.cs`、`Shell/PageHost.cs`、`Pages/Settings/{AboutSection,SettingsPage}.cs`、`Ui/Controls/SettingsControls.cs`、`ExternalLinks.cs`（新建）
- Test：`tests/CineGloss.Core.Tests/Updates/AndroidReleaseSelectorTests.cs`、`tests/CineGloss.Presentation.Tests/Settings/ReleaseUpdateViewModelTests.cs`

**Interfaces：**

```csharp
public readonly record struct ReleaseVersion(int Major, int Minor, int Patch, bool IsPrerelease) : IComparable<ReleaseVersion>
{
    public static bool TryParse(string text, out ReleaseVersion version);
}
public sealed record ReleaseAsset(string Name, string DownloadUrl);
public sealed record ReleaseInfo(string Tag, bool IsDraft, bool IsPrerelease, IReadOnlyList<ReleaseAsset> Assets);
public sealed record AndroidRelease(string Version, string DownloadUrl);
public static class AndroidReleaseSelector
{
    public static AndroidRelease? FindNewer(string currentVersion, IEnumerable<ReleaseInfo> releases);
}
public interface IReleaseFeed { Task<IReadOnlyList<ReleaseInfo>> GetAsync(CancellationToken ct); }

public enum ReleaseUpdateStage { Idle, Checking, UpToDate, Available, Failed }
public sealed class ReleaseUpdateViewModel : ObservableObject
{
    public ReleaseUpdateViewModel(string currentVersion, IReleaseFeed feed, IUiDispatcher dispatcher, IDelay delay, IAppLog log);
    public ReleaseUpdateStage Stage { get; }
    public string Title { get; }
    public string? Description { get; }
    public string? DownloadUrl { get; }
    public bool IsBannerVisible { get; }
    public Task CheckOnStartupAsync(CancellationToken ct);
    public Task CheckAsync(CancellationToken ct);
    public void DismissBanner();
}
```

**失败与回滚：** 纯本地代码任务，修复后重跑本任务检查。

**结果：** 完成（`f226780`）。另改 `SettingsControls.cs`，新建 `ExternalLinks.cs`；视图模型多一个只给自检用的 `CheckQuietlyAsync`。解决方案和安卓两种包 0 警告，`AndroidReleaseSelectorTests` 6 项、`ReleaseUpdateViewModelTests` 4 项通过。

### 实施步骤

- [x] **步骤 1：写测试**。`AndroidReleaseSelectorTests`：
  - `Picks_highest_version`：当前 `1.0.0`，列表顺序为 `android-v1.2.0`、`android-v1.10.0`、`android-v1.9.0`，结果 `1.10.0`。
  - `Ignores_other_releases`：`v9.0.0`、`android-v2.0.0-test.1`、标为预发布的 `android-v2.0.0`、草稿、没有 `CineGloss-android-2.0.0.apk` 的 `android-v2.0.0`、`android-native-source-r1`，结果为 `null`。
  - `Rejects_foreign_download_url`：APK 地址不以 `https://github.com/junhao68777-glitch/cine-gloss/releases/download/` 开头时忽略这个发布。
  - `Development_build_is_older_than_release`：当前 `1.0.1-dev.1`，有 `android-v1.0.1` 时返回它，只有 `android-v1.0.0` 时返回 `null`。

  `ReleaseUpdateViewModelTests`：
  - `Startup_failure_is_silent`：阶段回到 `Idle`，没有说明文字；手动失败则是 `Failed`。
  - `Dismiss_hides_banner_but_keeps_available`：关闭后 `IsBannerVisible` 为假，`Stage` 仍为 `Available`。
  - `Manual_check_joins_startup_check`：启动检查进行中点“检查”，立即变为 `Checking`；检查没找到新版后为 `UpToDate`，只请求了一次。
  - `Startup_runs_once`：调用两次只请求一次；当前版本为 `0.0.0-dev` 时一次也不请求。
- [x] **步骤 2：共享代码**。`GitHubReleaseFeed` 请求 `https://api.github.com/repos/junhao68777-glitch/cine-gloss/releases?per_page=100`，超时 20 秒，不带令牌。文案逐字照“规格依据 A”。10 秒等待用 `IDelay`。
- [x] **步骤 3：界面**。
  - `MainActivity.OnCreate` 启动检查，由视图模型保证每个进程只检查一次。
  - `PageHost` 用 `BrowseBanner.Choose` 决定显示哪条，更新横幅的按钮文字“下载更新”，× 的无障碍名称“关闭”。
  - “关于”第一行按状态表显示，按钮高 38。检查中离开设置页不崩溃。
  - 两处“下载更新”都用 `Intent.ActionView` 打开地址；没有浏览器时提示“找不到可以打开链接的应用”。
  - 设置列表里“关于”的说明按规格改。
- [x] **步骤 4：自检入口**。`cg_update=new|latest|fail|real`：前三个让 `IReleaseFeed` 返回假数据（新版本固定为 `1.1.0`）并立即按启动检查的方式运行一次，`real` 恢复真实来源。只编入自检包。
- [x] **步骤 5：检查并提交**：解决方案和安卓两种包编译 0 警告；两个测试类通过；正式包的清单里没有 `REQUEST_INSTALL_PACKAGES`。

## T05：集成检查、文档和合并

**目标与验收：** 全部改动在最新 `main` 之上通过检查，“必须”需求都有结论，用户必查项通过后合并。

**Files：**

- Create：`docs/tasks/2026-12-25-a6-release/{acceptance,ui-parity}.md`；`docs/architecture/architecture-android-release.md`
- Modify：步骤 5 列出的文档；检查中发现问题的源码

**失败与回滚：** 失败时回到对应任务修复，只重跑失败的项。测试服务器起不来时重试一次，仍不行就把相关项记为未验证并继续。中途结束时也要恢复设备的旋转和网络。

**结果：** 步骤 1～5、7 完成；Emby 只在手机上补测（用户决定），跨设备保留进度未验证。用户检查通过，两台已装回 `0.0.0-dev` 正式包；用户接受平板 4K AV1 丢帧。见[验收](acceptance.md)。

### 实施步骤

- [x] **步骤 1：变基和全量检查**。`git fetch` 后变基到 `origin/main`。解决方案编译 0 警告，`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 没有失败；安卓两种包 0 警告；`Build-Package.ps1 -Version 0.9.0` 通过。
- [x] **步骤 2：整理需求证据**。`acceptance.md` 逐条列出 [requirements-android.md](../../requirements/requirements-android.md) 里首发要做的“必须”项。已有验收记录的写链接和结论；没有证据的，列进步骤 4 补测。AND-08 的升级部分留给 T06。
- [x] **步骤 3：更新和界面检查**（两台，自检包）。
  - `cg_update=new`：首页、媒体库、最近观看有横幅；详情页、设置页、播放页没有；点 × 后三页都没有，“关于”仍显示新版本。`latest`、`fail` 核对“关于”的文案。
  - 飞行模式下启动，等 20 秒，没有任何提示。
  - `cg_server=expire` 同时有新版本：只显示登录失效。海报墙的标题和四种排序都能点；最近观看、详情页滚动后横幅跟着滚走，不盖住标题。测完 `restore`。
  - “全部清空”确认框和一个输入框截图：后面的内容不透出来。
  - 飞行模式下打开“开源许可”，从头滚到尾，返回回到“关于”。
  - 对照参考图：`phone-home-update`、`phone-lib-update`、`phone-lib-expired`、`phone-recent-update`、`phone-set-about-{update,checking,latest,failed}`、`tablet-home-update`、`tablet-lib-update-land`、`tablet-recent-update`、`tablet-set-about-update`。填 `ui-parity.md`，尺寸允许差 1.5 dp，每项最多改两轮。
- [x] **步骤 4：补测遗留项**。
  - Emby：平板看一段后删除记录，同步两次都不出现；手机同步后仍有这部的进度。
  - 字幕设为按需显示时，点“译”显示当前句译文（A3b 遗留）。
  - AND-01：手机上只用触屏走完“连接服务器 → 播放 → 查词 → 看译文 → 开始翻译 → 退出”。连接用测试 Jellyfin 已有的登录，密码由用户输入。
  - 步骤 2 找出的缺项。缺设备的（存储卡、U 盘）记为未验证。
  - `cg_check=privacy` 两台都是 0。最后恢复旋转和网络，停止测试服务器，两台装回 `0.0.0-dev` 的正式包。
- [x] **步骤 5：文档登记**（更新日期行，相对链接能打开，非计划文档不超过 20 KB，超过时按主题拆分）：
  - `architecture-android-release.md`：编号和 `versionCode`、开发包的装法、打包和核对、发布流程、保护 Windows 更新的检查、许可和源码归档、更新检查的实现、密钥备份的要求。`architecture-release.md` 只加链接；`architecture-android.md` 第 7 节改为指向它；`AGENTS.md` 的“构建与发布”一行加上它。
  - `product-design-android.md`：UX-AND-43 改写横幅的位置规则；新增更新提示一条；设置表“关于”一行按状态表改写。
  - `roadmap-android.md` 的 A6：改成三个任务——发布流程、更新检查（含横幅和对话框的修复）、发布 1.0.0；去掉“安装包减小体积”；“推测试 tag 生成预发布”改为“用两个正式的测试版本实测升级”；“所有必须项有结果”改为“全部通过，没通过的由用户决定是否放行”；加“写计划前先补原型”。
  - `roadmap-android-coverage.md`：发布互相影响的预案改为“发布前自动检查，再用两个正式的测试版本实测”；新增风险：谷歌计划 2027 年起在全球要求开发者验证，未验证的应用在认证设备上安装会更麻烦，到时再决定。
  - `architecture-testing.md`：`cg_update`。`status.md`：A6 已实现、等待发布，去掉有结论的项。
- [x] **步骤 6：用户检查**（约 5 分钟）。**合并前必查**，手机和平板各看一次：用 `cg_update=new` 显示横幅，上下滚动首页和最近观看，点 ×；打开一次“全部清空”确认框，点取消；翻一下“开源许可”。
- [x] **步骤 7：交付**。勾选本步并提交，推送分支，开草稿 PR；描述写做了什么、对应的需求编号、实际验证了什么、哪些未验证。用户还没检查时先做步骤 5、7。
- **步骤 8：合并**（不设复选框，以 PR 状态为准）：必查项通过后按“执行交接约定”的“合并”处理，再按“执行授权”还原原目录的两个文件并快进本地 `main`。**不清理执行目录**，T06、T07 还要用。

## T06：实测发布和升级

**目标与验收：** 用两个真实的正式版走通“发布 → 发现新版 → 下载 → 覆盖安装”，数据都在，Windows 不受影响。

**依赖与已知事实：** T05 已合并。预发布两端都会跳过，测不出问题，所以 0.9.0、0.9.1 按正式版发布。

**Interfaces：** Consumes：T02 的工作流、`Test-WindowsUpdateFeed.cs`。

**失败与回滚：** 发布流程失败时，删除刚推的标签和可能已建的发布，按下面的方式修复后重推，最多两次。Latest 变了立即用 `gh release edit v1.5.0 --latest` 改回。升级后数据不对时停止发布，不覆盖安装另一台，保留现场并告诉用户。需要改代码时，从 `origin/main` 另建 `a6/release-fix-<n>` 分支开 PR，CI 通过后合并。

**结果：** 完成。两个测试版发布和升级通过，0.9.0 首次运行因依赖下载 429 失败、重跑通过。见[验收](acceptance.md) 3.4 节。

### 实施步骤

- [x] **步骤 1：等用户确认**。一次问清两件事：签名密钥和口令是否已离线备份（只问，不看内容）；是否同意公开发布 0.9.0 和 0.9.1，测完删除。没有备份时先请用户备份，不发布。
- [x] **步骤 2：发布 0.9.0**。
  - 在 `origin/main` 的合并提交上打 `android-v0.9.0` 并推送，等工作流结束。发布里有 APK 和 `SHA256SUMS.txt`，没有标 Latest，日志里没有密钥内容。
  - 用 `gh release download` 取回 APK，核对 SHA-256。记录体积。
  - 升级前两台各记下：设置里改过的几项、“缓存”组的译文数量、最近观看的前五条和进度。
  - `adb install -r` 装到两台，核对版本 0.9.0，上面三项都不变。
- [x] **步骤 3：发布 0.9.1**。在同一个提交上打标签，等工作流结束。检查 Windows：
  - `Test-WindowsUpdateFeed.cs --version 1.4.0` 输出 `1.5.0`，`--version 1.5.0` 输出没有更新。
  - `releases/latest` 是 `v1.5.0`；README 的徽章显示 v1.5.0，下载链接打开的是 Windows 版。
- [x] **步骤 4：升级到 0.9.1**。两台重新打开应用，约 10 秒后出现“发现新版本 0.9.1”；“关于”里也是。GitHub 的列表有短暂缓存，没出现时等两分钟再重开。手机由用户点“下载更新”，在浏览器下载后安装。平板由执行者确认点按后打开的是浏览器，再用 `adb install -r` 安装。两台的版本、设置、译文、观看记录都正确，横幅不再出现。
- [x] **步骤 5：登记**。结论写进 `acceptance.md`，随 T07 提交。0.9.0、0.9.1 留到 T07 步骤 3 删除：先删会让设备在这段时间里找不到更新。

## T07：发布 1.0.0

**目标与验收：** `android-v1.0.0` 已发布，两台设备能升级到它，README 有安卓版说明，测试版本已删除，文档与实际一致。

**失败与回滚：** 同 T06。1.0.0 发布后才发现严重问题时，不替换已发布的文件：用 `gh release edit android-v1.0.0 --prerelease` 让应用不再提示，告诉用户，再决定是否发 1.0.1。

**结果：** 完成。1.0.0 已发布，两台升级通过，测试版本已删除。见[验收](acceptance.md) 3.5 节。

### 实施步骤

- [x] **步骤 1：发布说明**。在执行目录从 `origin/main` 建 `a6/release-docs` 分支。`docs/releases/android-v1.0.0.md` 按 `v1.5.0.md` 的写法写首个安卓版的功能和系统要求，开头保留用途和更新两行。提交后推到 `main`。
- [x] **步骤 2：等用户确认**。给出“必须”项的结论表，没通过的单独列出，请用户决定是否放行；同时确认发布 1.0.0。
- [x] **步骤 3：发布**。在步骤 1 的提交上打 `android-v1.0.0` 并推送，等工作流结束，核对 SHA-256、正文和 Latest。删除 0.9.1、0.9.0 的发布和标签（含本地标签）。再跑一次 T06 步骤 3 的 Windows 检查。
- [x] **步骤 4：升级设备**。两台从 0.9.1 发现并升级到 1.0.0（执行者用 `adb install -r` 安装），数据都在，“关于”显示“已是最新版本”。
- [x] **步骤 5：README**。
  - 开头和“快速开始”加安卓版：需要 Android 13 或更高版本、64 位 ARM；下载链接直接指向 `releases/tag/android-v1.0.0`，因为 `releases/latest` 是 Windows 版。
  - “这些情况不太适合”里去掉安卓，并把“只播放本地文件”改成实际情况：也能播放 Jellyfin、Emby 上的影片。
  - “隐私与联网”的更新检查一行加上安卓版：只读取 GitHub 的发布列表。安卓的 API Key 保存方式按 [architecture-android.md](../../architecture/architecture-android.md) 写。
  - “许可证与致谢”加上安卓的许可说明和 `android-native-source-r1`。
- [x] **步骤 6：收尾登记**。`status.md`：安卓 1.0.0 已发布，附链接；仍缺设备的项和各里程碑的“合并后检查”留在“未完成”。`acceptance.md` 补上最终结论和安装包体积。本文件开头加 3～5 行摘要，“计划状态”改为已完成。提交并推到 `main`。
- **步骤 7：清理**（不设复选框）：按“执行交接约定”的“合并后清理”处理执行目录，把结果和没做的“合并后检查”告诉用户，并提醒以后装开发包要带 `-p:Version`。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：由本计划的改动引起、且没有影响原有系统和数据的，在授权范围内修复重试，最多 2 次；仍失败，或已影响原有系统和数据的，按任务“失败与回滚”只回滚受影响的部分。与本次操作无关的变化不触发回滚。在失败任务的“结果”行如实登记，不依赖它的任务继续做，不顺手扩大修改。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态，确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续；T01～T05 都已勾选而 PR 还没合并时，从“合并”继续；已合并时从 T06 继续，先用 `gh release list` 核对哪些发布已经存在。原项目根下找不到本计划时，到 `git worktree list` 里本任务分支的执行目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在独立执行目录的一个任务分支上实施，原目录不切换分支、不暂存、不提交。默认每完成一个任务提交一次；T01～T05 完成后再开一个 PR，按“合并方式”合并一次；T06、T07 在合并后继续，不按任务分别开 PR、等 CI。非 Git 项目在原项目根实施，忽略本条中的 git 操作。
  - 同步本地默认分支（有远程时）：开始执行时和合并后各做一次。`git fetch` 后，原目录处在默认分支就运行 `git merge --ff-only origin/main`；处在其他分支或命令被拒绝时跳过并说明，不 stash、不强制。
  - 清理旧目录：`git fetch`（有远程时）后，在原项目根运行 `pwsh -NoProfile -File C:\Users\junha\.claude\skills\portable-solution-planning\scripts\clean-merged-worktrees.ps1 -Repo E:\watch -Base main -Within E:\watch\tmp\worktrees -Apply`，把输出的“清理”和“保留”两部分告诉用户，然后继续。被保留的不手动补删。脚本或 PowerShell 7 不可用、脚本报错时跳过清理，说明原因后继续，不改用 `git worktree remove`。
  - 开始执行：从 `origin/main`（没有远程时用本地默认分支）在文件头的执行目录建 worktree 和任务分支，把实际基线短 SHA 填进文件头；按全局约束准备不入库输入。本计划文件已入库时 worktree 里自带；未入库时复制到执行目录的同一相对路径，再删除原目录的这一份。之后只更新执行目录里的计划。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于任务分支、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。
  - 未入库的本计划文件随第一个任务一起提交。多条任务线都会改的公共文件（状态文档、变更日志、版本号、文档的更新日期行、索引或进行中列表）只在 T05 变基之后改一次，T01～T04 只改本任务负责的内容；T06、T07 只更新发布后变化的事实。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次，使执行目录不留本计划的未提交改动。
  - 未列入执行授权的 push、合并、发布或部署不执行。已推送后再次变基时，若执行授权含 push，只对本任务分支用 `git push --force-with-lease`。
  - 合并：“自动合并”在开 PR 后直接进行；“检查后合并”等用户明确说必查项通过，再把草稿转为正式后进行，不通过就在同一分支返工、重跑受影响的检查并更新 PR；“用户合并”跳过本条。
    - 条件，须全部满足：T01～T05 完成，没有影响验收的未验证项；PR 最新提交的 CI 检查全部结束并通过；PR 没有冲突。
    - 等 CI：用所在环境的 PR 状态工具；没有时运行一次 `gh pr checks <号> --watch`。查不到任何检查时，先核对 CI 配置：本次改动确实会被跳过，或项目没有 CI，才视为满足；否则等检查出现。
    - 命令：`gh pr merge <号> --squash --match-head-commit <已通过检查的完整 SHA>`，项目规定了其他合并方法时替换 `--squash`。不加 `--admin` 绕过保护规则；不加 `--delete-branch`，本地分支由清理脚本删除。
    - CI 失败：由本计划的改动引起时，修复、推送后重新等待；与本计划无关，或修复两次仍不通过时，不合并。
    - 不满足条件或合并被拒绝：保留 PR 和执行目录，说明原因后结束。
  - 合并后清理：**在 T07 步骤 6 之后做**。确认 PR 已是合并状态（“用户合并”则等用户说已合并）后，`git fetch`，再在原项目根运行同一脚本并加 `-Only E:\watch\tmp\worktrees\android-a6`。脚本自行核对合并状态，拒绝时把原因告诉用户，不强行删除。执行目录里有后续任务还要用的数据时，先移到共用数据目录；暂时移不走就运行 `git worktree lock --reason "<用途>" E:\watch\tmp\worktrees\android-a6`，并告诉用户。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，除 T01 步骤 1 的复制、“执行授权”写明的还原和“同步本地默认分支”外，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 该分支已有本计划的执行目录，或提交都带本计划的任务编号时，按“中断恢复”继续；否则改用 `<分支名>-2`（依次递增），同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T05 开头变基一次；交付时 PR 显示冲突就再变基一次，重跑集成检查的构建和测试，推送后重新等 CI；没有冲突就不再变基 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天，版本号在对方版本上再递增；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
