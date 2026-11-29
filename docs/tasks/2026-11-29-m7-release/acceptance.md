# M7 发布验收

用途：记录 M7 的自动检查、开发者检查、用户真机检查以及 v1.0.0 需求逐条验收结果，检查步骤见[实施计划](plan/plan.md)。
更新：2026-11-29。

## 自动检查与开发者检查

| 编号 | 检查 | 来源 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A01 | libmpv 源码覆盖 FFmpeg 配置串 | T01 | 通过 | 2026-11-29 | `Get-LibmpvSource.ps1 -Dll tmp/deps/libmpv/extracted/libmpv-2.dll` 核对通过：62 项启用、5 项忽略、57 项全覆盖 |
| A02 | libmpv 源码下载校验 | T01 | 通过 | 2026-11-29 | 97 个组件全部下载并经大小、gzip 头与 SHA-256 校验，二次运行全部跳过；含 `README.md` 与锁定文件共 99 个文件、1,217,363,075 字节 |
| A03 | 浅色、深色、跟随系统截图 | T02 | 未验证（T06 用户检查） | 2026-11-29 | `light`/`dark`/`system` 三种主题配置均正常启动存活 3 秒无崩溃；当前 Windows 会话锁屏导致 `CopyFromScreen` 句柄无效，视觉留 T06 U01 用户检查 |
| A04 | 浏览页颜色测试 | T02 | 通过 | 2026-11-29 | `BrowseColorTests` 1 项、`JsonSettingsStoreTests` 19 项、`SettingsViewModelTests` 21 项全部通过，Debug 构建 0 警告 |
| A05 | 减少动画 | T02 | 未验证（T06 用户检查） | 2026-11-29 | `Motion` 已接入 `ShellPage`、`PageNavigator`、`PlayerPage.UpdateVisibility`、`SubtitleOverlay.SetControlsVisible`，`reduceMotion=true` 启动正常；锁屏无法截图，动效与手感留 T06 U01 |
| A06 | 播放页隐藏指针 | T02 | 失败（按预案保留可见） | 2026-11-29 | 透明 `HCURSOR` 方案不改变 `GetCursorInfo` 的 `CURSOR_SHOWING` 标志且当前锁屏无法激活窗口测 `CursorState`，按预案保留可见并记录于 `record.md` |
| A07 | 删除缓存后显示未翻译（TRN-15） | T03 | 通过（界面交互留 U02） | 2026-11-29 | `SqliteTranslationCacheMaintenanceTests.Delete_removes_revisions_results_and_links_for_source`、`CacheSettingsViewModelTests`（5 项）、`TranslationQueueTests`（20 项）全通过；数据副本启动正常，锁屏下界面操作留 T06 U02 |
| A08 | 共用字幕与对照表规则 | T03 | 通过 | 2026-11-29 | `SqliteTranslationCacheMaintenanceTests`（5 项）与 `CacheSettingsViewModelTests` 覆盖共用字幕联删、对照表保留/可选删除、停止等待与超时不删，全部通过 |
| A09 | 关于页 | T03 | 通过（截图留 U04） | 2026-11-29 | `AboutViewModelTests` 通过，Debug 输出含 `LICENSE` 与 `THIRD-PARTY-NOTICES.md`，`ProductVersion` 为 `0.0.0-dev+...`，`BrowseColorTests` 扫描通过；界面截图留 T06 U04 |
| A10 | 组件清单核对与反例 | T04 | 通过 | 2026-11-29 | `0.7.0-local.1` 打包通过，`licenses/` 7 个文件齐全，`Test-ThirdPartyComponents.ps1` 核对 14 包/13 组件通过；删 Velopack 与增 OpenAI 行两个反例均退出 1 并指出原因；`Test-AppStarts` 10s 通过，样片启动存活 |
| A11 | 测试 tag 生成预发布（NFR-05） | T04 | 通过 | 2026-11-29 | `v0.7.0-test.1` 触发 `release.yml`（run `46250651382`，3m54s）生成预发布，`pre=true`，含 Setup/Portable/nupkg/`releases.win.json`/`SHA256SUMS.txt` 等 7 项资产且 SHA-256 一致，验证后已清理 |
| A12 | CI 安装检查 | T04 | 通过 | 2026-11-29 | PR #58 `package-smoke`（job `141306571460`）与 `release.yml`（job `141307885300`）的 `Install check` 均通过 |
| A13 | 本机升级：立即重启 | T05 | 未验证（锁屏无法点击，后台检查通过） | 2026-11-29 | `0.8.0-local.1`～`.3` 打包与 `.1` 安装通过；`.1` 指向 `v2` 10s 后日志 `update check ok 34`；锁屏无法点击提示条按钮，完整重启升级与状态机由 `UpdateViewModelTests`（10 项）覆盖，真机点击留 T06 |
| A14 | 本机升级：下次启动安装 | T05 | 未验证（锁屏无法点击） | 2026-11-29 | `VelopackApp.Build().Run()` 默认开启启动安装，`UpdateViewModelTests` 验证下载后保留待安装状态；锁屏无法点击提示条按钮，真机点击留 T06 |
| A15 | 便携版不检查更新 | T05 | 通过（截图留 U04） | 2026-11-29 | `0.8.0-local.1` 便携版带 `-UpdateSource v3` 启动 15 秒无任何 `update check` 日志；`AboutViewModelTests` 验证便携版文案与按钮 |
| A16 | GitHub 真实升级 | T06 | 通过（后台检查通过，锁屏未测点击重启） | 2026-11-29 | 仓库公开后推送 `v0.9.0`（run `46264969549`）与 `v0.9.1`（run `46265208522`），安装 `v0.9.0` 不带 `-UpdateSource` 启动，20 秒内日志 `update check ok 6206`（成功跳过 `libmpv-v0.42.0-source` 预发布并命中 `v0.9.1`）；当前桌面锁屏未点击重启，已删除 `v0.9.0`/`v0.9.1` 并卸载 |
| A17 | v1.0.0 发布资产与 SHA-256 | T06 | 通过 | 2026-11-29 | `v1.0.0` `release.yml`（run `46265720468`，job `141355120567`）通过；`isPrerelease=false`、`Latest`、7 项资产齐全，`releases.win.json` SHA-256（`6b0a3f0d...da6342d`）与 `SHA256SUMS.txt` 一致，正文以 `docs/releases/v1.0.0.md` 开头并含源码预发布链接 |
| A18 | 仓库扫描（C-02） | T06 | 通过 | 2026-11-29 | 全历史无字幕/密钥文件与密钥模式；仅早期选型记录含本地会话路径（无敏感数据），作者邮箱已列入用户告知项 |

## 用户真机检查（T06）

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | 外观与减少动画 | UX-VIS-01、UX-VIS-11 | 通过 | 2026-11-29 | 用户真机检查通过（首轮发现深色与播放页标题栏按钮不可见，经 PR #60 `94f1d1c` 修复后在 `1.0.0-rc.2` 复测通过） |
| U02 | 缓存管理 | TRN-15 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `1.0.0-rc.1` / `1.0.0-rc.2` |
| U03 | 安装版主流程 | 主流程、INP-02、PLY-03 | 通过（PLY-03 缺功放未验证） | 2026-11-29 | 用户真机检查通过，基于 `1.0.0-rc.1` / `1.0.0-rc.2`；功放直通缺设备跳过 |
| U04 | 关于与更新 | UX-SET-06、NFR-05 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `1.0.0-rc.1` / `1.0.0-rc.2` |

## 需求逐条结果

| ID | 优先级 | 结果 | 依据 |
| --- | --- | --- | --- |
| PLY-01 | 必须 | 通过 | M1 A01、U01、U03；M7 U03 |
| PLY-02 | 必须 | 通过 | M1 A01、U01、U02（HDR10 复测通过）；M7 U03 |
| PLY-03 | 必须 | 未验证 | 缺少 HDMI 功放设备（M1 U06 跳过），写入发布说明 |
| PLY-04 | 必须 | 通过 | M1 A13、U05 |
| PLY-05 | 必须 | 通过 | M1 A08、U03；M2 A06 |
| PLY-06 | 必须 | 通过 | M2 A08、U01 |
| PLY-07 | 应当 | 通过 | M2 A08、U01 |
| PLY-08 | 必须 | 通过 | M1 A13、A14、U05 |
| PLY-09 | 应当 | 通过 | M1 U02（杜比视界 P5 复测通过） |
| PLY-10 | 必须 | 通过 | M1 A11、U04；M6 A08 |
| PLY-11 | 必须 | 通过 | M1 A12、U04 |
| SUB-01 | 必须 | 通过 | M2 A01、A03、U01 |
| SUB-02 | 必须 | 通过 | M2 A05、U01；M4 U02 |
| SUB-03 | 必须 | 通过 | M2 A05、U01 |
| SUB-04 | 应当 | 通过 | M2 A05、U02 |
| SUB-05 | 必须（只做结构） | 通过 | `ISubtitleSource` 独立接口（M2 A01、架构评审） |
| SUB-07 | 必须 | 通过 | M2 A05、U01；M4 U02；M5 U02 |
| SUB-08 | 必须 | 通过 | M2 A06、U01 |
| SUB-09 | 应当 | 通过 | M2 A07、U01 |
| TRN-01 | 必须 | 通过 | M4 A01、U01 |
| TRN-02 | 必须 | 通过 | M4 A02；M6 A05、A07；M7 A18 |
| TRN-03 | 必须 | 通过 | M4 A03、U02 |
| TRN-04 | 必须 | 通过 | M4 A03、A04、U02 |
| TRN-05 | 必须 | 通过 | M4 A04 |
| TRN-06 | 必须 | 通过 | M4 A03、A04 |
| TRN-07 | 必须 | 通过 | M4 A05、U02；M7 U03 |
| TRN-08 | 必须 | 通过 | M4 A05、A08 |
| TRN-09 | 必须 | 通过 | M4 A08、U02 |
| TRN-10 | 应当 | 通过 | M4 A06、U02 |
| TRN-11 | 应当 | 通过 | M4 A09、U03 |
| TRN-13 | 必须 | 通过 | M4 A06、U02 |
| TRN-14 | 必须 | 通过 | M4 A06、U02 |
| TRN-15 | 应当 | 通过 | M7 A07、A08、U02 |
| TRN-16 | 应当 | 通过 | M4 A08、U02 |
| TRN-17 | 必须 | 通过 | M4 A03、A05、U02 |
| TRN-18 | 应当 | 通过 | M4 A07、U02；M6 A06、U05 |
| TRN-19 | 应当 | 通过 | M4 A06、A08、U02 |
| TRN-20 | 必须 | 通过 | M4 A01、A03 |
| TRN-21 | 应当 | 通过 | M4 A01、A08、U02 |
| DIC-01 | 必须 | 通过 | M3 A01～A04、U01、U02 |
| DIC-02 | 必须 | 通过 | M3 A02、U01 |
| DIC-03 | 必须 | 通过 | M3 A03、U02 |
| DIC-04 | 应当 | 通过 | M3 A02、U01 |
| DIC-05 | 应当 | 通过 | M3 A04、U02 |
| DIC-07 | 必须 | 通过 | M4 A05、U02 |
| INP-01 | 必须 | 通过 | M1～M6 全流程键鼠验收 |
| INP-02 | 必须 | 通过 | M5 A01～A05、U01～U05；M6 U04；M7 U03 |
| INP-03 | 必须 | 通过 | M5 A03、A04、U03 |
| LIB-01 | 应当 | 通过 | M6 A01、A02、A09、A11、U01 |
| LIB-02 | 应当 | 通过 | M6 A03～A05、A07、U02、U03；M7 A09 |
| LIB-03 | 应当 | 通过 | M6 A10、U02 |
| LIB-04 | 必须 | 通过 | M1 A05、U03；M6 A08 |
| LIB-05 | 必须（只做结构） | 通过 | `IMediaIdentifier` 独立接口（M6 A01） |
| NFR-01 | 必须 | 通过 | `ProjectDependencyTests`（M0～M7 全绿） |
| NFR-02 | 必须 | 通过 | M1 合成 4K 中位数 321 ms、真实 4K HDR 约 0.4 s（M1 record） |
| NFR-03 | 必须 | 通过 | M3 A02、U01（< 100 ms） |
| NFR-04 | 必须 | 通过 | M0～M7 全部 CI `build-test` 通过且不调真实 API |
| NFR-05 | 必须 | 通过 | M7 A11、A12、A17 |
| NFR-06 | 应当 | 通过 | M1～M7 全部界面均为简体中文 |
| NFR-07 | 必须（只做结构） | 通过 | `IVideoSourceFactory` 独立接口（M1 架构） |
| C-01 | 约束 | 通过 | `LICENSE`（MIT）+ 独立 `libmpv-2.dll` + M7 A01、A02；已上传 `libmpv-v0.42.0-source`（99 个文件） |
| C-02 | 约束 | 通过 | M7 A18 |
| C-04 | 约束 | 通过 | M7 A10 + T06 步骤 1 Windows App SDK 条款核查 |
| C-05 | 约束 | 通过 | 自研架构与源码，未复制旧项目代码 |
| C-06 | 约束 | 通过 | 软件名 CineGloss、仓库名 `cine-gloss`，T06 步骤 1 商标与商店检索无冲突 |
