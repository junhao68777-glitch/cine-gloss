# 架构：安卓字幕与查词

用途：安卓版（S3）的字幕读取与显示、时间起点、字幕重读、无索引文件、点词和 ASS 原样模式；共用字幕与查词规则见 [architecture-lexicon.md](architecture-lexicon.md)、[architecture-player.md](architecture-player.md)，总览见 [architecture-android.md](architecture-android.md)。不记录进度（见 [status.md](../status.md)）。
更新：2026-12-23（从 architecture-android.md 第 6 节拆出，补入 A2a 实测结果）。

- 学习模式的字幕由叠在 `SurfaceView` 上方的原生 `OutlinedTextView`（3 dp 宽、85% 黑色圆角描边）绘制，放在 `SubtitleOverlay` 中、手势层下方，不拦截触摸；数据来自共享的字幕读取器，不用播放内核的字幕输出。英文在上，译文在下。
- 竖屏列表用 `RecyclerView`（`PortraitSubtitleList`），底部留 260 dp 空白，当前句保持在顶部下方 72 dp；跟随滚动仅由代码触发，通过 `ScrollStateDragging` 识别手指拖动并停止跟随。
- 句子条（`CueStripView`）复用 `CueStripWindow.Build`，占 24 dp 空位，仅在可见且播放时逐帧重绘，点击整高可跳句。
- 点词（A2b 待接入）：用 `Layout` 的行和字符位置换算出点中的字符，再对应到 `CueText.Segment` 的单词段；释义卡内容来自 `ILexicon`。
- 模糊译文（A3 待接入）：用 `RenderEffect`，点按后显示，换句后恢复。
- 播放手势已接入，交互规则见 [product-design-android-player.md](../product-design/product-design-android-player.md) 第 2、3 节。手势分类放在 Presentation 并写单元测试，坐标一律用 dp；App.Android 只把 `MotionEvent` 换算成 dp 交给它，再把结果转成播放命令、窗口亮度和系统音量。
- 直接复用 Presentation 的 `PlayerSubtitles` 和 `PlayerLookup`。点词用 `PlayerLookup.OpenAt`，不走为鼠标准备的 `PointerAt`（有停留和移开计时）。
- **句间点词**（A2b 待接入）：`PlayerLookup` 只在 `CurrentLines` 里找单词，两句之间它是空的，竖屏列表里保持高亮的上一句就查不了。计划给共享代码加“当前参考句”的行（取自 `CueTimeline.ReferenceIndex`），由安卓竖屏交给查词；Windows 仍用 `CurrentLines`，行为不变。
- **字幕重读**（已实现）：`PlayerSubtitles` 提供 `FailureReason`（`None`、`Read`、`Content`）与 `Retry()`；`SubtitleAutoRetry` 在 `Read` 类失败时每 5 秒 ping 一次，连上后自动重读，连续最多 3 次；用户点“重试”、播放重连成功、从后台回到播放页时调用 `RetryNow()` 清零计数并立即重读。`ServerSubtitleSource.ListTracksAsync` 在上次有失败时清空外挂缓存并重试下载。`SubtitleClock` 在 `IsBuffering` 为真时按暂停处理。
- **时间起点**（已实现）：MKV 读取器减去首个簇的时间，与 mpv 一致；Media3 1.11.1 的 `MatroskaExtractor` 直接用簇时间加块时间。打开影片时在后台线程（`Task.Run`）调用 `EmbeddedSubtitleReader.ReadStartTimeAsync` 读出首个簇的时间，再通过 `Media3PlaybackEngine.SetTimeOrigin` 统一换算位置、时长、跳转和循环点。实测 `Offsetcue Sample`（12 s 偏移）两台设备 `playback.origin ms=12000`，跳句误差 +2～+18 ms，20 次循环 `late_ms` 0～23 ms。`Offsetmp`（MP4 `mov_text` 偏移）待补测音画同步。
- **没有字幕索引的文件**（已实测）：1.8 GB 10 分钟 25 Mbps MKV 在 K70 上经代理测得：有索引 `Withindex`（`method=cues`）冷读 39.0 s / 恢复重读 18.7 s；无索引 `Noindex`（`method=scan`）冷读 112.2 s，2 分钟播放 `rebuffers=0 dropped=0`。`Media3PlaybackEngine.CanSeek` 判断为假时，`TryJump()` 阻止所有跳转入口并提示“这个视频没有索引，不能跳转”。
- ASS 原样模式：Media3 自带渲染保留置顶和固定位置，样片颜色、斜体、旋转、Georgia 字形和淡入有差异，不采用。libass-android 未能接入，A2b 用一个任务修好桥接，再用 OpenGL 和 `OVERLAY_CANVAS` 两种方式重测样片。仍不满足时首发不做原样模式，菜单里不出现这一项，ASS 轨按学习模式显示和查词（用户于 2026-12-23 确认）。
- HDR 输出：明亮 4K HEVC 片段在两台设备上都输出 `BT2020_ITU_PQ`，约 25 秒采样各掉 0 帧。明暗和颜色还需与系统播放器目测对照。

## 并发读取和运行时

- 原闪退在本次条件下未复现。平板的 default 试验包另有一次无调用栈的 SIGSEGV。正式宿主使用 `MONO_THREADS_SUSPEND=coop`。等 [dotnet/runtime#121818](https://github.com/dotnet/runtime/issues/121818) 修复且宿主升级至含修复的版本后，再复测并评估移除。
- Media3 播放时两台设备各读取 20 次，mpv 对照各 5 次，字幕哈希全部匹配。USB 和校园网 Wi-Fi 的读取结果通过校验，共享读取器沿用原实现。
