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
| A08 | SUB-08 截图检查（菜单选轨、改选记住、真实片源菜单） | T03 步骤 6 | 通过 | 2026-11-28 | 收尾补测：字幕部分灰字标题和 4 项，`Styled · ASS · 20 条 · 自动选择` 选中，`Forced · SRT · 强制 · 3 条`；点 `Zlib` 提示“字幕：Zlib”，重开仍选中 `Zlib`；S05E09 只有“英语 · SRT · 415 条 · 自动选择”且选中。另发现音轨项失去选中圆点，经 PR #22 修复后复测，音轨和字幕两组都有选中圆点，见[记录](record.md#音轨失去选中圆点) |
| A09 | T04 测试通过 | T04 步骤 2、4、8 | 通过 | 2026-11-28 | 本地 Core 84 项、Infrastructure 92 项（1 项显式跳过）、Presentation 93 项全部通过；应用 5 秒实机冒烟无崩溃；[PR #19 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46123215724/job/140912004136) 通过 |
| A10 | SUB-03 截图检查（模式、记住、未翻译提示） | T04 步骤 6 | 通过 | 2026-11-28 | 收尾补测：学习模式白字带描边阴影、在控制栏上方；双语提示“字幕：双语”、原文下方灰底“未翻译”；译文模式原文右侧橙色“未翻译，显示原文”；重开后模式按钮为“原文” |
| A11 | 字幕下移、字号设置截图 | T04 步骤 6 | 通过 | 2026-11-28 | 收尾补测：控制栏淡出后字幕下沿下移 71 px（判据 60～84）；“特大”字高 40 px，原为 28 px（1.43 倍），“更高”上移 96 px |
| A12 | SUB-04 原样模式与真实片源截图 | T04 步骤 6、7 | 通过 | 2026-11-28 | 收尾补测：提示“字幕：原样样式”，应用字幕层隐藏，第 8 句在顶部、第 12 句黄色（mpv 渲染）；重开仍为原样模式，关掉后提示“字幕：学习模式”并恢复应用排版；S05E09 约 50% 处字幕清晰、居中、在控制栏上方。参考播放器对比见 U01 |
| A13 | T05 测试通过（含 `CueJumpTests` ≤ 1 ms、循环范围） | T05 步骤 2、3、5、7 | 通过 | 2026-11-28 | 本地 Core 92 项、Presentation 100 项、Infrastructure 94 项（1 项显式跳过）全部通过，含 5 秒 `ab-loop` 与 ≤ 1 ms 跳转；[PR #20 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46123696732/job/140913508350) 通过 |
| A14 | PLY-06、PLY-07 截图检查 | T05 步骤 6 | 通过 | 2026-11-28 | 收尾补测：D、D、A、S 依次为 `00:02`、`00:04`、`00:02`、`00:02`；R 后提示“单句循环：开”，播放 5 秒只出现 `00:02`、`00:03`；→ 提示“单句循环：关”并到 `00:08`；“下一句”按钮 `00:23`→`00:24`；无字幕的 `h264-1080p.mkv` 两个按钮不可用，D 提示“没有可用的字幕” |
| A15 | T06 测试通过 | T06 步骤 2、5 | 通过 | 2026-11-28 | 本地 Presentation 107 项测试全部通过（含 `PlayerSubtitlesListTests` 5 项、`PlayerViewModelPanelTests` 3 项）；[PR #21 CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46124183236/job/140914974911) 通过 |
| A16 | SUB-09 截图检查 | T06 步骤 4 | 通过 | 2026-11-28 | 首次补测失败：列表行为空白、无高亮，见[记录](record.md#字幕列表行为空白)。经 `m2/fix-subtitle-ui`（[PR #22](https://github.com/junhao68777-glitch/cine-gloss/pull/22)，CI 通过）修复后复测：面板约 400 px、视频变窄不变形；20 行显示开始时间和原文；D 两次后 `00:04` 行高亮；点 `00:24` 行跳转并高亮；双语下各行有灰字“未翻译”；“翻译过程”显示“尚未接入翻译”；Esc 先关面板再回首页；S05E09 打开面板即把当前行滚到中部，播放中跟随 |
| A17 | 字幕列表换句时平滑滚到中部 | U03 发现，`m2/fix-list-scroll` | 通过 | 2026-11-28 | S05E09 加临时滚动日志（提交前删除）：连按 D 时每次从原位置单向滚到中部，约 170 ms，无回跳；拖到 26:03、关面板跳 8 句后重开，当前行都在中部；[PR #23](https://github.com/junhao68777-glitch/cine-gloss/pull/23)，[CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46129305567/job/140930763915) 通过 |
| A18 | ASS 原样模式字幕在控制栏显示时让开进度条 | 收尾时发现，`m2/fix-ass-overlap` | 通过 | 2026-11-28 | `MpvSubtitlePositionTests` 5 项、Infrastructure 99 项通过（1 项显式跳过）；`sample.mkv` 原样模式：控制栏显示时底部字幕下沿约 y=860，进度条在 946；淡出后回到约 950；顶部第 8 句与 T04 截图位置相同；[PR #26](https://github.com/junhao68777-glitch/cine-gloss/pull/26)，[CI](https://github.com/junhao68777-glitch/cine-gloss/actions/runs/46130228604/job/140933523298) 通过 |

## 用户真机检查（T07）

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | ASS 原样模式与参考播放器一致 | SUB-04 | 通过 | 2026-11-28 | 用户报告通过 |
| U02 | 真实 4K 片源的学习模式字幕观感 | SUB-03、SUB-09 | 通过 | 2026-11-28 | 用户报告通过，并提供 S05E09 播放中打开字幕列表的截图 |
| U03 | 真实片源上的逐句操作 | PLY-06、PLY-07 | 通过 | 2026-11-28 | 用户报告通过；另指出字幕列表换句时滑动生硬，近似没有滑动，经 `m2/fix-list-scroll` 修复，见 A17 |
