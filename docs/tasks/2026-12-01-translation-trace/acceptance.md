# 翻译请求记录与“请求与回复”详情页验收

用途：记录 TRN-22（翻译请求记录与“请求与回复”详情页）的自动检查结果、真实运行验证与用户检查清单。
更新：2026-12-01。

## 自动与真实运行检查

| 编号 | 对应任务 | 检查项 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A01 | T01 | `BuildUserWithParts` 字符位置、`GlossFilter.FilterDetailed`、`BatchResponseValidator.Reports` | 通过 | 2026-12-01 | `bd7f25f`，构建 0 警告，Core 定向 41/41 通过 |
| A02 | T02 | `TraceRedaction`、`TraceRecorder`、`HttpChatTransport` 报告（不含 Key） | 通过 | 2026-12-01 | `412447a`，构建 0 警告，Core 4/4 + Infrastructure 40/40 通过 |
| A03 | T03 | `BatchRunner`、`TranslationJob`、`SeriesContextPreparer` 产出记录，去预览 | 通过 | 2026-12-01 | `d4d6f53`，构建 0 警告，Core 362/362 + Presentation 定向 27/27 通过 |
| A04 | T04 | 迁移 `0011`、`SqliteRequestTraceStore` 落盘/查询/删除/清理、缓存管理联动、DI 接入 | 通过 | 2026-12-01 | `1d94a22`，构建 0 警告，Storage 96/96 通过 |
| A05 | T05 | `BatchRowDetails`、缓存行记录列表、无任务缓存行、设置页记录大小 | 通过 | 2026-12-01 | `c725c84`，构建 0 警告，Presentation 定向 37/37 通过 |
| A06 | T06 | 详情页 12 个计算类与 `RequestTraceViewModel` | 通过 | 2026-12-01 | `9e8aa7e`，构建 0 警告，`Player.Trace` 14/14 通过 |
| A07 | T07 | “翻译”页批次展开区、剧集背景入口、设置页“请求记录”小节、6 个新图标 | 通过 | 2026-12-01 | `d982cc0`，全量构建 0 警告（界面观感交用户检查） |
| A08 | T08 | `RequestTraceOverlay` 浮层、暂停恢复与播放页键盘/手柄接线 | 通过 | 2026-12-01 | `7c4ef77`，全量构建 0 警告，`PlayerViewModel` 47/47 通过；全量测试 1,124 通过、0 失败 |
| A09 | T09 | 真实翻译 S06E03（613 条，DeepSeek `deepseek-flash` `reasoning_effort=none`）、Key 扫描、大小实测与删除验证 | 部分通过（UI 截图未验证） | 2026-12-01 | 5 批 17 次尝试：压缩前 10.15 MB、gzip 后 0.39 MB（3.8%）；`RealTraceKeyScan` 1/1 通过（17 份均不含 Key）；删除后 `request_trace` 总字节归 0 且 `batches/` 文件夹清空。因本机 Windows 桌面锁屏无法 `CopyFromScreen` 与模拟点击，应用界面截图项交由用户检查 |

## 用户检查

以下项需用户在亮屏桌面和手柄环境下确认：

1. **断网查看**（TRN-22）：断网后打开任意一批的“查看请求与回复”，“过程”“原文与译文”“原始数据”三个分页都能正常查看。
2. **隐私核对**：在设置 → AI 翻译 → 请求记录点“打开文件夹”，解压任意一份 `.json.gz` 用记事本搜索自己的 API Key，搜不到。
3. **手柄操作**：浮层打开时手柄 B 关闭；方向键只在浮层内移动；关闭后焦点回到打开它的按钮。
4. **界面观感与长流滚动**：详情页的间距、颜色、字号、三行批次详情与原型一致；原始流很长时横向/纵向滚动顺畅。
5. **播放暂停恢复**：播放中打开详情页会暂停，关闭后继续播放；暂停时打开，关闭后仍保持暂停。
