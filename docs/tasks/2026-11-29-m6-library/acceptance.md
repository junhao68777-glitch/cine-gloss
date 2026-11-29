# M6 媒体库验收

用途：记录 M6 的自动检查、开发者检查与用户真机检查结果，检查步骤见[实施计划](plan/plan.md)。
更新：2026-11-29。

## 自动检查与开发者检查

| 编号 | 检查 | 来源 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A01 | 扫描与识别测试（LIB-01、LIB-05 结构） | T01 步骤 2～9 | 通过 | 2026-11-29 | `MediaIdentifierChainTests` 3 项、`SqliteLibraryRepositoryTests` 8 项、`SqliteMigratorTests` 6 项、`LibraryScannerTests` 6 项、`LibraryServiceTests` 4 项全部通过 |
| A02 | 设置“媒体库”组与首页空状态检查 | T01 步骤 10～11 | 通过（截图受限） | 2026-11-29 | `LibrarySettingsViewModelTests` 4 项通过，Debug 构建零警告；开发构建实测首次扫描 `6/0/0/0`、运行中监视新增 `1/0/0/0`、重启扫描 `1/0/0/1` 及模拟手柄管道均通过；当前会话锁屏导致 `CopyFromScreen` 无法截屏，视觉由 T07 真机检查覆盖 |
| A03 | 探测与截帧测试（LIB-02） | T02 步骤 2～6 | 通过 | 2026-11-29 | `New-TestSamples.ps1` 含 `hdr10.mkv` 两次校验通过；`MpvMediaProberTests` 3 项、`MediaProbeWorkerTests` 3 项、`SqliteLibraryRepositoryTests` 9 项、`SqliteMigratorTests` 6 项、`AppDataPathsTests` 4 项全通过，Debug 构建零警告 |
| A04 | HDR 色调映射对照实验结论与截帧检查 | T02 步骤 1、7 | 通过 | 2026-11-29 | 真实 4K HDR10 片源对比 C1 优于 C2（C2 明显偏暗），选定 `scale=640:-2` 记入 `record.md`；开发构建 1 秒内写出 6 张样片 JPEG 到 `tmp/appdata-m6-t02/Cache/frames/`，读图确认对应 10% 处画面 |
| A05 | TMDB 客户端与资料服务测试（LIB-02、LIB-03） | T03 步骤 1～2、8 | 通过 | 2026-11-29 | `TmdbMetadataProviderTests`、`MetadataServiceTests`、`SqliteLibraryRepositoryTests`、`SqliteMediaItemRepositoryTests`、`SqliteMigratorTests`、`SecretLeakTests` 共 43 项全部通过 |
| A06 | 剧集背景回退与 TMDB 接入测试（TRN-18） | T03 步骤 3、7～8 | 通过 | 2026-11-29 | `SeriesRequestsTests`、`SeriesContextPreparerTests`、`TranslationQueueTests` 共 32 项全部通过 |
| A07 | 设置 TMDB 部分与无 Key 不发请求检查（TRN-02、LIB-02） | T03 步骤 9～10、12 | 通过（真实 TMDB 留 T07 U02） | 2026-11-29 | `LibrarySettingsViewModelTests` 与 `TranslationPanelViewModelTests` 共 30 项通过，Debug 构建零警告；隔离凭据运行开发构建 8 秒日志含 0 条 `tmdb` 记录；本机无 `CineGloss/tmdb/default` 凭据，真实 TMDB 请求记为未验证（T07 U02） |
| A08 | 海报墙、首页、详情与导航 ViewModel 测试 | T04 步骤 1～3 | 通过 | 2026-11-29 | `TitleStatusTests`、`PosterWallViewModelTests`、`HomeViewModelTests`、`ReloadThrottleTests`、`TitleDetailViewModelTests`、`NavigationStackTests`、`RecentViewModelTests`、`PlaybackLauncherTests` 共 36 项全通过 |
| A09 | 海报墙、首页与基本详情页开发者检查（LIB-01） | T04 步骤 6 | 通过（截图受限） | 2026-11-29 | Debug 构建零警告，`ShellPage.xaml.cs` 235 行（≤ 400）；开发构建扫描 6 个样片并生成 6 张截帧，模拟手柄走通全部 5 个导航页、进详情与返回无崩溃；桌面锁屏未抓屏，视觉留 T07 真机检查 |
| A10 | 完整详情页与重新匹配测试和检查（LIB-03） | T05 步骤 1～5 | 通过（截图受限） | 2026-11-29 | `MediaTechTextTests`、`TitleDetailViewModelTests`、`RematchViewModelTests`、`GamepadKeyTableTests` 共 39 项全通过，Debug 构建零警告；开发构建模拟手柄进电视剧详情、RB/LB 切季、X 打开重新匹配对话框、B 关闭无崩溃；桌面锁屏未抓屏，视觉留 T07 真机检查 |
| A11 | 搜索测试与开发者检查（LIB-01、UX-BRW-10） | T06 步骤 1～5 | 通过（截图受限） | 2026-11-29 | `SqliteLibraryRepositoryTests` 15 项、`SearchViewModelTests` + `GamepadKeyTableTests` 9 项、Core Input 62 项全通过，Debug 构建零警告；开发构建模拟手柄 Y 打开搜索浮层、B 关闭无崩溃；桌面锁屏未抓屏，视觉留 T07 真机检查 |

## 用户真机检查（T07）

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | 真实文件夹添加、识别与重启保留 | LIB-01 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `4682f43` 构建 |
| U02 | TMDB 连接、抓取海报/资料/集名与重新匹配 | LIB-02、LIB-03 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `4682f43` 构建 |
| U03 | 4K HDR 片源截帧观感 | LIB-02 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `4682f43` 构建 |
| U04 | 只用手柄走遍浏览、详情、切季、重新匹配、搜索、设置 | INP-02、UX-NAV-09 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `4682f43` 构建 |
| U05 | 绑定 TMDB 后剧集背景沿用旧对照表 | TRN-18 | 通过 | 2026-11-29 | 用户真机检查通过，基于 `4682f43` 构建 |
