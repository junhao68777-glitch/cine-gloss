# M2 字幕验收

用途：记录 M2 的自动检查、开发者检查与用户真机检查结果。检查步骤见[实施计划](plan/plan.md)。
更新：2026-11-28。

## 自动检查与开发者检查

| 编号 | 检查 | 来源 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A01 | Core 和 Infrastructure 字幕测试 | T01 步骤 3、4、8、11 | 通过 | 2026-11-28 | 本地 Core 45 项、Infrastructure 74 项通过（1 项显式跳过）；[PR #16 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46120545706/job/140903872865) 通过 |
| A02 | 真实片源的 Cues 与顺序扫描结果一致 | T01 步骤 9 | 通过 | 2026-11-28 | `RealSource_paths_agree` 通过：`open_ms=4 cues_ms=197 scan_ms=9286 tracks=1 cues=415 equal=True` |
| A03 | T02 新测试本地通过 | T02 步骤 2、4、6、11 | 通过 | 2026-11-28 | 本地 Core 71 项、Infrastructure 88 项（1 项显式跳过）、Presentation 64 项全部通过；[PR #17 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46121953510/job/140908183981) 通过 |
| A04 | SUB-01 列出并读出合成样片全部文字轨 | T02 步骤 9 | 通过 | 2026-11-28 | 日志：`sample.mkv` `candidates=4 cached=0 read=4 method=cues`；`sample-nocues.mkv` `method=scan`；`clip.mp4` `candidates=2 read=2 method=file`；MKV 对齐 `offset_ms=0 applied=false` |
| A05 | `SubtitleTimingTests` ≤ 50 ms | T02 步骤 3、4 | 通过 | 2026-11-28 | `sample.mkv`（`mkv:4`、`mkv:5`）与 `sample.mp4`（`mp4:3`）在 0/5/19 条与 mpv `sub-start` 偏差均 ≤ 50 ms |
| A06 | 缓存命中与真实片源开播耗时 | T02 步骤 9、10 | 通过 | 2026-11-28 | `sample.mkv` 第二次 `cached=4 read=0 method=none`；S05E09 首次 `subtitle.loaded ms=82 method=cues`、`playback.started ms=391`，二次 `cached=1 ms=37`、`playback.started ms=421`（M1 基线约 400 ms） |
| A07 | 评分、标签、仓储、选轨测试通过 | T03 步骤 2、3、4、7 | 通过 | 2026-11-28 | 本地 Core 79 项、Infrastructure 90 项（1 项显式跳过）、Presentation 71 项全部通过；[PR #18 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46122579819/job/140910091583) 通过 |
| A08 | SUB-08 截图检查（菜单选轨、改选记住、真实片源菜单） | T03 步骤 6 | 未验证 | 2026-11-28 | 当前会话无交互式桌面（`Activate` 3 次重试失败、`CopyFromScreen` 报句柄无效），待用户解锁桌面后补测 |
| A09 | T04 测试通过 | T04 步骤 2、4、8 | 通过 | 2026-11-28 | 本地 Core 84 项、Infrastructure 92 项（1 项显式跳过）、Presentation 93 项全部通过；应用 5 秒实机冒烟无崩溃；[PR #19 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46123215724/job/140912004136) 通过 |
| A10 | SUB-03 截图检查（模式、记住、未翻译提示） | T04 步骤 6 | 未验证 | 2026-11-28 | 当前会话无交互式桌面无法截图，待用户解锁桌面后补测 |
| A11 | 字幕下移、字号设置截图 | T04 步骤 6 | 未验证 | 2026-11-28 | 当前会话无交互式桌面无法截图，待用户解锁桌面后补测 |
| A12 | SUB-04 原样模式与真实片源截图 | T04 步骤 6、7 | 未验证 | 2026-11-28 | 当前会话无交互式桌面无法截图；参考播放器对比未验证（T07 U01） |
| A13 | T05 测试通过（含 `CueJumpTests` ≤ 1 ms、循环范围） | T05 步骤 2、3、5、7 | 通过 | 2026-11-28 | 本地 Core 92 项、Presentation 100 项、Infrastructure 94 项（1 项显式跳过）全部通过，含 5 秒 `ab-loop` 与 ≤ 1 ms 跳转；[PR #20 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46123696732/job/140913508350) 通过 |
| A14 | PLY-06、PLY-07 截图检查 | T05 步骤 6 | 未验证 | 2026-11-28 | 当前会话无交互式桌面无法截图，待用户解锁桌面后或 T07 U03 补测 |
| A15 | T06 测试通过 | T06 步骤 2、5 | 通过（待补 CI 链接） | 2026-11-28 | 本地 Presentation 107 项测试全部通过（含 `PlayerSubtitlesListTests` 5 项、`PlayerViewModelPanelTests` 3 项） |
| A16 | SUB-09 截图检查 | T06 步骤 4 | 未验证 | 2026-11-28 | 当前会话无交互式桌面无法截图，待用户解锁桌面后或 T07 U03 补测 |

## 用户真机检查（T07）

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | ASS 原样模式与参考播放器一致 | SUB-04 | 未验证 | — | — |
| U02 | 真实 4K 片源的学习模式字幕观感 | SUB-03、SUB-09 | 未验证 | — | — |
| U03 | 真实片源上的逐句操作 | PLY-06、PLY-07 | 未验证 | — | — |
