# 字幕与查词打磨验收

用途：记录本任务的自动检查、开发者检查和用户真机检查结果，检查步骤见[实施计划](plan/plan.md)。
更新：2026-11-30。

## 自动检查与开发者检查

| 编号 | 检查 | 来源 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A01 | 只有改变控制栏内容的动作唤出控制栏 | T01 | 通过 | 2026-11-30 | `InputActionTraitsTests` 18 项、`PlayerViewModel*` 与 `ControlsAutoHideTests` 57 项全部通过（含新增 `Line_translation_does_not_show_controls`、`Seek_shows_controls`）；Debug 构建 0 警告；模拟手柄在样片上：控制栏淡出后按 A 只出现“未翻译”小字、控制栏不出现，按 RB 控制栏出现 |
| A02 | 换行合并、多人对话一人一行 | T02 | 通过 | 2026-11-30 | `CueTextTests` 等 Core 119 项、`SubtitleLinePresenterTests` 与 `PlayerSubtitles*` 46 项全部通过（含 `Join_keeps_word_sequence`）；Debug 构建 0 警告；样片截图：单人两行合成一行，“-Look out! / -Fire! Fire!”两行，“-The way ahead is clear. / -We ride for Winterfell.”两行，“bet”“pits”的下划线在词正下方 |
| A03 | 指向范围、手柄不吸附、按帧读取 | T03 | 通过（第 ③ 条未验证） | 2026-11-30 | `WordHitAreasTests` 6 项、`GamepadCursorTests` 15 项、Core 与 Presentation 全部测试通过；Debug 构建 0 警告；样片模拟手柄：光标白色、停在摇杆位置不被拽走，指着“me”即出卡片和高亮；真实片源 S05E02 鼠标指“lady”“horse”出卡片（模拟鼠标需 6 px 以上的真实位移，1 px 会被系统合并丢弃）。第 ③ 条（光标移到字幕下方后卡片关闭）没有单独截图，只有单元测试覆盖 |
| A04 | 查词计时、白色高亮、卡片淡入、字幕位置锁定 | T04 | 通过 | 2026-11-30 | `PlayerLookupTests`（含 `Opens_after_100ms`、`Switches_immediately_while_card_open`、`Hovered_span_updates_before_card_opens`）、`SubtitleShiftLockTests` 5 项、`ControlsAutoHideTests` 新增 2 项、`PlayerViewModelLookupTests` 新增 1 项通过；真实片源：指向“horse”后立即有白色圆角底、随后卡片出现在词正上方；长字幕样片：控制栏淡出后在字幕上来回移动和开卡，控制栏都不出现、字幕留在低位；控制栏显示时停在字幕区域 5 秒，控制栏淡出而字幕留在高位，离开后回到低位。淡入和跟手的观感见 U02 |
| A05 | 原文模式下的模糊遮挡译文 | T05 | 通过 | 2026-11-30 | `SubtitleLinePresenterTests` 新增 5 项、`JsonSettingsStoreTests`、`SettingsViewModelTests` 新增项通过；真实片源 S05E02 原文模式：模糊行放大后认不出任何汉字、没有黑色轮廓（BlurRadius 12 即可，未用预案）；鼠标指向译文行变清楚且原文没有高亮，移开后恢复模糊；按 T、手柄 A 变清楚；按 D 换句后新句子模糊；模糊模式下没有“译”按钮。亮背景上模糊行较淡，观感见 U03。“按需显示”回到原行为只有单元测试覆盖，未在应用里切换检查 |
| A06 | 句子条、设置与翻译红点 | T06 | 通过（红点未在应用里验证） | 2026-11-30 | `CueStripWindowTests` 4 项、`TranslationPanelViewModelTests.Failed_batches_show_failed_dot` 等通过；真实片源：进度条为灰色、没有绿条，下方句子条正中竖线落在较亮的当前段上；点右侧一段跳到约 23 秒后的那句；“常驻”时控制栏淡出后句子条留在底部；设置页三行默认值与说明正确，关闭“显示句子条”后“句子条位置”变灰并写入设置。红点需要失败批次，检查不调用 AI 接口，只有单元测试覆盖；滚动流畅度见 U04 |

## 用户真机检查（T07）

用真实片源（已翻译的 S05E02 或 S05E03）、真鼠标和真手柄检查。

| 编号 | 检查 | 需求 | 结果 | 日期 | 依据 |
| --- | --- | --- | --- | --- | --- |
| U01 | 手柄：按 A、Y、换句、重听时控制栏不出现；推摇杆时光标不被单词拽走，指到哪个词就查哪个词，移动均匀 | INP-02、INP-03、UX-PLY-03、UX-DIC-02 | 未验证 | | |
| U02 | 鼠标查词跟手：在一行内滑过多个词时卡片连续换词、不闪烁；白色圆角底好看、不突兀；指着字幕时字幕不随控制栏跑开 | UX-DIC-01、UX-DIC-03、UX-DIC-09 | 未验证 | | |
| U03 | 模糊遮挡：默认读不出译文、只看得出长度；鼠标或光标指向、按 T / A 时变清楚，过渡自然；改为“按需显示”后回到原来的行为 | SUB-07、UX-SUB-16～18 | 未验证 | | |
| U04 | 句子条：一句一段，随播放平滑左移；点击跳句；“常驻”时字幕在句子条上方；关闭后消失 | SUB-10、UX-PLY-06 | 未验证 | | |
| U05 | 字幕排版：单人的两行字幕合成一行；快速对话时两人的话分两行、各以“-”开头；查词下划线位置正确 | UX-SUB-15 | 未验证 | | |
