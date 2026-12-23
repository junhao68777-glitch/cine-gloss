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
- **远程 MKV 字幕读取优化**（已实现）：`ServerSubtitleSource.ListTracksAsync` 与 `PlayerHost.ReadOriginAsync` 使用 64 KB 块打开流；`MatroskaSubtitleReader.ReadViaCues` 依赖 `IRangePrefetch` 接口（由 `HttpRangeStream` 实现），按每批 64 个块、4 KB 对齐小块、最多 8 路并发预取。预取模式下 `HttpRangeStream.Read`/`ReadAsync` 命中即返回（允许短读），避免 `EbmlReader` 的 64 KB 缓冲循环回退拉取 1 MB；未命中也只补取 4 KB 并缓存。无 `Cues` 索引时仍走 1 MB 顺序扫描（`ReadViaScan`）。实测 7.4 GB S07E04（3 条英文轨探针）从 **1507 MB → 9.7 MB / 2041 次请求**，内容哈希不变；K70 上全部 6 条英文轨冷读从 **104.4 s → 7.8 s**（Pad 5 为 **9.2 s**），`Withindex`（1.8 GB）从 **18.7 s → 2.0 s**。
- **回退缓冲与转圈防抖**（已实现）：`Media3PlaybackEngine` 保留 Media3 1.11.1 默认总缓冲上限（约 144 MB，不调大），使用 `DynamicBackBufferLoadControl` 包装 `DefaultLoadControl`（`min=30 s`、`max=50 s`、`bufferForPlayback=500 ms`、`bufferForPlaybackAfterRebuffer=2000 ms`），按关键帧保留回退缓冲，时长动态设为 `min(30 s, 48 MB ÷ 平均码率)`（`平均码率 = 文件大小 ÷ 时长`；拿不到时用 `10 s`），避免高码率片源把总缓冲上限占满而堵住前向加载。`PlayerActivity` 对意外缓冲转圈延迟 **400 ms**，对用户主动跳句、双击、进度条和单句循环跳回句首（`LoopSeeking`）延迟 **600 ms** 且每次跳转重置计时。
- **时间起点**（已实现）：MKV 读取器减去首个簇的时间，与 mpv 一致；Media3 1.11.1 的 `MatroskaExtractor` 直接用簇时间加块时间。打开影片时在后台线程（`Task.Run`）调用 `EmbeddedSubtitleReader.ReadStartTimeAsync` 读出首个簇的时间，再通过 `Media3PlaybackEngine.SetTimeOrigin` 统一换算位置、时长、跳转和循环点。实测 `Offsetcue Sample`（12 s 偏移）两台设备 `playback.origin ms=12000`，跳句误差 +2～+18 ms，20 次循环 `late_ms` 0～23 ms。`Offsetmp`（MP4 `mov_text` 偏移）待补测音画同步。
- **没有字幕索引的文件**（已实测）：1.8 GB 10 分钟 25 Mbps MKV 在 K70 上测得：有索引 `Withindex`（`method=cues`）优化后冷读 **2.0 s**（优化前经代理冷读 39.0 s / 直连重读 18.7 s）；无索引 `Noindex`（`method=scan`）冷读 112.2 s，2 分钟播放 `rebuffers=0 dropped=0`。`Media3PlaybackEngine.CanSeek` 判断为假时，`TryJump()` 阻止所有跳转入口并提示“这个视频没有索引，不能跳转”。
- ASS 原样模式：Media3 自带渲染保留置顶和固定位置，样片颜色、斜体、旋转、Georgia 字形和淡入有差异，不采用。libass-android 未能接入，A2b 用一个任务修好桥接，再用 OpenGL 和 `OVERLAY_CANVAS` 两种方式重测样片。仍不满足时首发不做原样模式，菜单里不出现这一项，ASS 轨按学习模式显示和查词（用户于 2026-12-23 确认）。
- HDR 输出：明亮 4K HEVC 片段在两台设备上都输出 `BT2020_ITU_PQ`，约 25 秒采样各掉 0 帧。明暗和颜色还需与系统播放器目测对照。

## 并发读取和运行时

- 原闪退在本次条件下未复现。平板的 default 试验包另有一次无调用栈的 SIGSEGV。正式宿主使用 `MONO_THREADS_SUSPEND=coop`。等 [dotnet/runtime#121818](https://github.com/dotnet/runtime/issues/121818) 修复且宿主升级至含修复的版本后，再复测并评估移除。
- Media3 播放时两台设备各读取 20 次，mpv 对照各 5 次，字幕哈希全部匹配。USB 和校园网 Wi-Fi 的读取结果通过校验，共享读取器沿用原实现。
