# A2b 界面核对

用途：对比 A2b 实机截图（`tmp/ui-check/`）与原型参考图（`tmp/android-ref/`，手机 411×914 dp、平板 711×1138 dp）；尺寸允许差 1.5 dp。
更新：2026-12-23。

| 界面项 | 参考图 | 实机截图 | 结论 | 说明 |
| --- | --- | --- | --- | --- |
| 横屏释义卡 | `phone-card-land.png` / `tablet-card-land.png` | `k70-card-land.png` | 一致 | 宽 340、圆角 18、半透明磨砂底与细边框；底边停在整块字幕顶边上方 10 dp，不遮挡字幕；单词/音标/考研六级标签/本句中/最多 3 条释义顺序与 UX-DIC-04 一致。 |
| 竖屏释义卡 | `phone-card.png` / `tablet-card.png` | `k70-card-port.png` | 一致 | 占满宽度、上圆角 22、`#1A1A20` 背景、顶部 36×4 把手；当前句完整可见，高亮底圆角与间距清晰。 |
| 横屏字幕面板 | `phone-panel-land.png` / `tablet-panel-land.png` | `k70-panel-land.png` / `tablet-panel-land.png` | 一致 | 离右/上/下 10 dp，宽手机 342/平板 380 dp，圆角 20；标题“字幕”+ 关闭按钮（A3 前无标签页）；固定 15/14、无下划线与点词；画面一次缩到左侧比例正确。 |
| 面板打开时的控制栏 | `tablet-panel-land.png` | `tablet-panel-bar-land.png` | 一致 | 平板保留“原文/双语/译文”单行显示（较原型换行更清晰）、音轨、倍速、上一句/播放/下一句、循环与选中态列表按钮，均在控制栏内无重叠。 |
| 查词设置组 | `phone-set-dict.png` / `tablet-set-dict.png` | `tablet-set-dict.png` | 一致 | 位于“字幕”与“媒体库”之间，图标 `ic_book`，三个开关文字与默认值完全匹配原型与规划。 |
| 菜单里的“ASS 字幕样式” | `phone-track-menu-land.png` | `k70-ass-menu-ok.png` | 一致 | 仅在选中内封 ASS 轨时出现，位于字幕栏最下方，右侧分段按钮“学习 / 原样”，选中态清晰。 |

注：上述截图与参考图均位于本地 `tmp/`（不入库）。未将“不适用”项混入。
