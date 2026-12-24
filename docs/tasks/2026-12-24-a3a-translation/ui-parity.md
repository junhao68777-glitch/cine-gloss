# A3a 界面对照

用途：对照定稿原型截图核对 A3a 实现的手机/平板“翻译”页、译文显示与“AI 翻译”设置页（截图存于本地 `tmp/`，不入库）。
更新：2026-12-24。

| 页面 / 状态 | 参考图 | 实机截图 | 结果 | 说明 |
| --- | --- | --- | --- | --- |
| 手机竖屏播放页（翻译入口 + 双语） | `phone-play.png` | `k70-player-port.png` | 一致 | 底部栏右侧 `● 已翻译` 胶囊按钮、播放按钮位置与原型一致 |
| 手机竖屏播放页（原文模糊遮挡） | `phone-play.png` | `k70-blur-line.png` | 一致 | 当前句原文下方 6dp `RenderEffect` 模糊遮挡，画面只显示原文 |
| 手机竖屏播放页（只译文） | `phone-sub-zh.png` | `k70-mode-zh.png` | 一致 | 列表与视频叠层均以暖黄色显示译文 |
| 手机横屏播放页（含翻译按钮） | `phone-play-land.png` | `k70-land-bilingual.png` | 一致 | 控制栏单行容纳模式切换、音轨、倍速、句导航、循环、`● 已翻译`、字幕列表，无重叠 |
| 手机竖屏“翻译”页（未配置 + 已翻译） | `phone-tr-done.png` | `k70-tr-done.png` | 一致 | 顶部琥珀色未配置横幅 + “去设置”；摘要卡、百分比、分段条、剧集背景与底部固定按钮层级一致 |
| 手机设置分组列表（含 AI 翻译） | `phone-set.png` | `k70-set-list.png` | 一致 | “AI 翻译”位于“查词”和“媒体库”之间，图标 `ic_spark`，说明“接口和模型、只在 Wi-Fi 下翻译” |
| 手机设置 → AI 翻译（未配置） | `phone-set-ai-nokey.png` | `k70-set-ai-nokey.png` | 一致（已修） | 初检“填写”按钮为白色，已改为强调色蓝 `ButtonTone.Accent` 对齐原型 |
| 手机设置 → AI 翻译（已配置 + 测试成功） | `phone-set-ai-key.png` | `k70-set-ai-key.png`、`k70-test-err.png` | 一致 | 绿点“已配置”、测试连接成功提示“连接成功：slow-chat，57 ms” |
| 手机设置 → 字幕（译文设置） | `phone-set-sub.png` | `k70-set-sub.png`、`k70-sub-dd.png` | 一致 | 含译文字号、原文模式下的译文（模糊遮挡/按需显示）、手动暂停时自动显示译文 |
| 平板横屏播放页（含翻译按钮） | `tablet-play-land.png` | `pad5-play-land.png` | 一致 | `翻译 · 0%` 胶囊按钮位于循环与字幕列表之间 |
| 平板横屏“翻译”面板（未配置） | `tablet-tr-land.png` | `pad5-tr-land-nokey.png` | 一致 | “字幕”“翻译”双标签页、视频左移不被遮挡、未配置横幅与禁用主按钮 |
| 平板横屏“翻译”面板（翻译中） | `tablet-tr-run.png` | `pad5-tr-run.png` | 一致 | 参考译文/模型锁定提示、蓝点闪烁、2 段活跃进度条、红底“停止翻译” |
| 平板横屏“翻译”面板（等待网络） | `phone-tr-net.png` | `pad5-tr-net.png` | 一致 | 琥珀点“等待网络”、“没有网络，翻译已暂停，恢复后自动继续” |
| 平板横屏“翻译”面板（已完成/背景展开/更多） | `tablet-tr-land.png` | `pad5-tr-done.png`、`pad5-tr-ctx.png`、`pad5-tr-more.png` | 一致（已修） | 标题已改为“剧集背景与人名对照表”，“更多”改为 44dp 圆角底按钮；“更多”菜单仅含“重新翻译这条字幕轨”；背景剧情默认模糊 |
| 重新翻译确认弹窗 | `phone-tr-re.png` | `pad5-tr-re-dlg-fixed.png` | 一致（已修） | 初检被侧栏 `Elevation` 遮挡；已为弹窗设置 `Elevation=24dp` 并 `BringToFront()`，复测清晰显示在最上层 |
| 批次展开与“请求与回复” | `phone-tr-batch.png`、`tablet-trace.png` | — | 不适用（A3b） | 属于 A3b 范围 |
| 导出双语字幕、通知栏进度与结果通知 | `phone-lock-run.png` 等 | — | 不适用（A3b） | 属于 A3b 范围 |
