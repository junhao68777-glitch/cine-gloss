# 翻译请求记录与“请求与回复”详情页实施记录

用途：记录 TRN-22 实施过程中的规格补充、实测数据、遇到的问题和偏差。
更新：2026-12-01。

## 摘要

在 `feat/translation-trace` 分支完成了 TRN-22 全部实施（T01～T09）：Core 新增 `Translation/Tracing` 收集与脱敏，Infrastructure 新增迁移 `0011_request_trace` 与异步 gzip 落盘存储及级联/Promote/启动清理，Presentation 新增详情页计算与视图模型，App.Windows 完成“翻译”页展开区、设置页“请求记录”小节与 `RequestTraceOverlay` 详情浮层。全量 1,124 项自动测试通过；使用第六季 `S06E03`（613 条字幕）实测 5 批 17 次尝试压缩前 10.15 MB、gzip 后 0.39 MB（3.8%），`RealTraceKeyScan` 扫描 17 份记录未检出 Key，删除这一集后记录行与文件夹均清空。因 Windows 桌面锁屏，界面截图、观感与手柄交互交由用户检查。

## 规格补充决定

规划时对照现有代码发现规格有四处需要补充，实施按以下四条决定，并在 T09 同步回规格文档：

1. **没有进行中任务时也显示缓存行**：当这一集没有任务快照（或快照里没有批次行），而显示的修订（`TranslationDisplay.Revision`）有译文时，按字幕条目顺序把已有译文的连续条目合成“缓存”行（每段一行，编号从 1 起），展开后按规格第 5 节列出找到的记录。从没翻译过的视频仍显示“暂无批次记录”。
2. **按“批次键”而不是 `cue_ids` 找记录**：索引表不存 `cue_ids`，改存 `batch_key`（每次派发一批时生成的 32 位十六进制 GUID）；`first_cue`、`last_cue` 存这一批（`TranslationRow`）的范围而不是本次发出的条目。缓存行找“`revision_id` 相同、范围落在缓存行内、同一 `batch_key` 下有一次结论为成功”的批次，列出该批次键下的全部尝试。
3. **去掉批次行的译文预览**：展开后不再显示预览行，一并删除 `IBatchObserver.Received` 的 `previewLine` 参数、`BatchSnapshot.Preview` 和 `TranslationJob` 里收集预览的代码。
4. **批次来由增加“重试失败的批次”**：主按钮“重试失败的批次”重发时记为 `RetryFailed`（“重试失败的批次”）。

## 真实运行实测数据

- 测试片源：经用户确认替换原计划中已不存在的 S05E04，改用第六季 `Game.of.Thrones.S06E03.Oathbreaker`（613 条英文字幕）。
- 配置：DeepSeek `deepseek-flash`，`reasoning_effort = "none"`，`firstBatchSize = 40`，`batchSize = 150`。
- 记录统计：5 批、17 次尝试（含修补请求与重试），共 17 份 `.json.gz`：
  - 压缩前总大小：10,644,976 字节（10.15 MB）
  - gzip 压缩后总大小：408,629 字节（0.39 MB）
  - 压缩比：3.8%（与数据库 `SUM(bytes)` 一致）
- Key 扫描：`RealTraceKeyScan.Records_do_not_contain_api_key`（xUnit v3 显式测试）解压扫描全部 17 份文件，未发现 API Key。
- 删除验证：调用 `SqliteTranslationCacheMaintenance.Delete` 删除该集后，`request_trace` 总字节从 408,629 归 0，`batches/` 下修订文件夹已删除。

## 偏差与问题

- **桌面锁屏**：T09 启动 CineGloss 验证时 Windows 桌面处于锁屏状态，`Invoke-AppWindow.ps1` 的 `Activate` / `CopyFromScreen` 报错无法截屏和模拟点击。按计划全局约束未阻塞，改由临时驱动跑通真实翻译、Key 扫描、大小实测与删除验证，UI 截图与交互观感转入用户检查清单。
- **改写的已有测试**（按计划记录并在 PR 列出）：
  - `SqliteMigratorTests.Fresh_database_reaches_latest_version`：将硬编码版本号 `10L` 改为从嵌入资源统计迁移脚本数量，并补充断言 `request_trace` 表存在。
  - `TranslationPanelViewModelTests.Reasoning_not_provided_text`：原断言 `DetailText` 含“思考 未提供”随规格删除 `DetailText`，改为断言 `Details[1]` 的 `Label == "tokens"` 且 `Value` 以“输入 ”开头。
- **`architecture.md` 大小**：在第 2.1 节补充 `Tracing` 与 `request_trace` 一句后为 19.7 KB，未超 20 KB 上限。
