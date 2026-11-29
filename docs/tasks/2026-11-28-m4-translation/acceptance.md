# M4 翻译验收

用途：记录 M4 的自动检查、开发者检查与用户真机检查结果，检查步骤见[实施计划](plan/plan.md)。
更新：2026-11-29。

## 自动检查与开发者检查

表中日期为检查日期，PR 链接指向各任务的测试和实测记录。

| 编号 | 检查 | 来源 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A01 | 传输层夹具与错误分类（TRN-01、TRN-21、D10） | T01 步骤 2～7 | 通过 | 2026-11-28 | [PR #32](https://github.com/junhao68777-glitch/cine-gloss/pull/32) 的 SSE 夹具、错误分类和配置测试通过。 |
| A02 | 设置页 AI 翻译组、测试连接（TRN-01、TRN-20、TRN-21） | T02 步骤 1～6 | 通过 | 2026-11-28 | [PR #33](https://github.com/junhao68777-glitch/cine-gloss/pull/33) 记录设置页截图、预设切换、假 Key 返回 HTTP 401 和清除凭据检查。 |
| A03 | Key 不进设置、数据库、日志（TRN-02） | T02 `SecretLeakTests`、步骤 6 | 通过 | 2026-11-28 | [PR #33](https://github.com/junhao68777-glitch/cine-gloss/pull/33) 的 `SecretLeakTests` 与测试凭据写入后的数据目录扫描通过。 |
| A04 | 校验与换行修复、释义过滤（TRN-06、TRN-17） | T03 | 通过 | 2026-11-28 | [PR #34](https://github.com/junhao68777-glitch/cine-gloss/pull/34) 的响应校验、换行修复和释义过滤测试通过。 |
| A05 | 改小最大输出后每批条数减少（TRN-20） | T03 `Smaller_max_output_means_smaller_batches` | 通过 | 2026-11-28 | [PR #34](https://github.com/junhao68777-glitch/cine-gloss/pull/34) 的 `Smaller_max_output_means_smaller_batches` 通过。 |
| A06 | 缓存身份、显示规则、旧配置回退（TRN-07、TRN-08） | T04 | 通过 | 2026-11-28 | [PR #35](https://github.com/junhao68777-glitch/cine-gloss/pull/35) 的缓存身份、显示规则、旧配置回退及 SQLite 测试通过。 |
| A07 | 1500 条与截断拆分、缺 2 条只补 2 条（TRN-04、TRN-05） | T05 | 通过 | 2026-11-28 | [PR #36](https://github.com/junhao68777-glitch/cine-gloss/pull/36) 的 `BatchRunnerTests` 通过，包括 1500 条遇截断和仅补缺失的 2 条。 |
| A08 | 队列：1 秒内首批、2 批在途、跳转重排、停止与继续、排队、关闭取消（TRN-10、TRN-13、TRN-14、TRN-19） | T06 | 通过 | 2026-11-28 | [PR #37](https://github.com/junhao68777-glitch/cine-gloss/pull/37) 的 `TranslationQueueTests` 使用替身检查队列行为。真实接口首请求用时见 A13。 |
| A09 | 重新翻译失败不覆盖旧译文（TRN-08、TRN-16） | T06、T09 步骤 6 | 通过 | 2026-11-29 | [PR #37](https://github.com/junhao68777-glitch/cine-gloss/pull/37) 的队列测试与 [PR #40](https://github.com/junhao68777-glitch/cine-gloss/pull/40) 的错误模型名实测均确认旧译文保留。 |
| A10 | 真实接口试验与参数决定 | T07 | 通过 | 2026-11-28 | [PR #38](https://github.com/junhao68777-glitch/cine-gloss/pull/38) 的四组真实接口试验均达标。默认采用 Flash `none`，见 [T07 试验记录](record.md#t07-真实接口试验)。 |
| A11 | 显示与单句译文、查词“本句中”的 ViewModel 测试（SUB-02、SUB-07、DIC-07） | T08 | 通过 | 2026-11-29 | [PR #39](https://github.com/junhao68777-glitch/cine-gloss/pull/39) 的释义匹配与播放页定向测试通过。 |
| A12 | 面板、任务标记、最近观看的 ViewModel 测试（TRN-09、UX-BRW-08） | T09 步骤 1～5 | 通过 | 2026-11-29 | [PR #40](https://github.com/junhao68777-glitch/cine-gloss/pull/40) 的面板与任务标记测试通过，最近观看状态另有 WinUI 检查。 |
| A13 | 真实接口截图检查：首批 ≤ 1 秒、面板、双语、单句译文、本句中、确认框、失败原因、后台继续、重启不续（TRN-09、TRN-13、TRN-14、TRN-16、TRN-19、SUB-02、SUB-07、DIC-07） | T09 步骤 6 | 通过 | 2026-11-29 | [PR #40](https://github.com/junhao68777-glitch/cine-gloss/pull/40) 用合成样片调用真实 DeepSeek，入队到首请求 52 ms。面板、双语与单句显示、本句释义、重译确认与配置错误、停止与继续、后台完成与重启检查均通过。 |
| A14 | 文件名识别与 `series_key`（LIB-05 的识别部分） | T10 | 通过 | 2026-11-29 | [PR #41](https://github.com/junhao68777-glitch/cine-gloss/pull/41) 的文件名识别语料和 SQLite 迁移回填测试通过。 |
| A15 | 背景复用、不配置搜索时无搜索请求、失败照常翻译（TRN-18） | T10 | 通过 | 2026-11-29 | [PR #41](https://github.com/junhao68777-glitch/cine-gloss/pull/41) 用替身检查关闭搜索时无请求、背景失败后继续翻译。T12 第 3 集实测复用同一版本，搜索 0 次。 |
| A16 | 真实片源背景生成与对照表 | T10 步骤 7 | 通过 | 2026-11-29 | [PR #41](https://github.com/junhao68777-glitch/cine-gloss/pull/41) 用真实片源确认搜索弹框，3 次搜索成功，生成 150 条对照并缓存首批 40 条。 |
| A17 | 导出 SRT、ASS，mpv 显示两行（TRN-11） | T11 | 通过 | 2026-11-29 | [PR #42](https://github.com/junhao68777-glitch/cine-gloss/pull/42) 的 SRT、ASS 均在 WinUI 导出成功，libmpv 回读测试验证双语显示。 |
| A18 | 真实片源两集完整翻译：费用、耗时、失败率 | T12 步骤 1 | 通过 | 2026-11-29 | 第 2、3 集分别完成 615 / 615、649 / 649 条，最终失败批次均为 0。费用和失败日志统计见 [T12 整集翻译](record.md#t12-整集翻译)。 |

## 用户真机检查（T12）

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | 译文与本句释义质量 | TRN-03、TRN-17、DIC-07 | 通过 | 2026-11-29 | 用户在 T12 真机检查后回复“u01-u03都通过”。 |
| U02 | 两集人名一致、对照表合理 | TRN-18 | 通过 | 2026-11-29 | 用户在 T12 真机检查后回复“u01-u03都通过”。 |
| U03 | 翻译按钮、面板、单句译文、任务标记、导出文件在其他播放器显示 | TRN-09、SUB-07、TRN-11、TRN-19 | 通过 | 2026-11-29 | 用户在 T12 真机检查后回复“u01-u03都通过”。 |
