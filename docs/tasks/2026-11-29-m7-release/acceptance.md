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
| A11 | 测试 tag 生成预发布（NFR-05） | T04 | 未验证 | — | — |
| A12 | CI 安装检查 | T04 | 未验证 | — | — |
| A13 | 本机升级：立即重启 | T05 | 未验证 | — | — |
| A14 | 本机升级：下次启动安装 | T05 | 未验证 | — | — |
| A15 | 便携版不检查更新 | T05 | 未验证 | — | — |
| A16 | GitHub 真实升级 | T06 | 未验证 | — | — |
| A17 | v1.0.0 发布资产与 SHA-256 | T06 | 未验证 | — | — |
| A18 | 仓库扫描（C-02） | T06 | 未验证 | — | — |

## 用户真机检查（T06）

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | 外观与减少动画 | UX-VIS-01、UX-VIS-11 | 未验证 | — | — |
| U02 | 缓存管理 | TRN-15 | 未验证 | — | — |
| U03 | 安装版主流程 | 主流程、INP-02、PLY-03 | 未验证 | — | — |
| U04 | 关于与更新 | UX-SET-06、NFR-05 | 未验证 | — | — |

## 需求逐条结果

（T06 填写。）
