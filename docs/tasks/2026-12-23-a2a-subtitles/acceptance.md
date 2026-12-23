# A2a 看字幕验收记录

用途：记录 A2a 在红米 K70（`23113RKC6C`）与小米平板 5（`21051182C`）上的自动化构建测试、真机实测结果、未验证项与用户检查清单。
更新：2026-12-23。

## 构建与自动测试

- Windows 全量构建：`dotnet build source/CineGloss.slnx -c Release`（0 警告 0 错误）。
- Windows 全量测试：`dotnet test --solution source/CineGloss.slnx -c Release --no-build`，共 **1450** 项：**1442 通过、0 失败、8 跳过**（其中 Core 485、Presentation 515、Infrastructure 328/跳过 8）。
- 安卓双包构建（正式包与自检包分离 `artifacts-path`）：均 **0 警告 0 错误**。
- 实测中发现并修复：`PlayerHost.ReadOriginAsync` 原先直接调用同步完成的 `remote.OpenReadAsync`，导致 `MatroskaSubtitleReader.Open` 在慢网络下阻塞主线程（冷启动进入播放页达 12.8 s）；改为 `Task.Run` 后 `delaySeconds=10` 下冷启动 **1.8 s** 进入播放页。

## 双机实测结果

| 项目 | 红米 K70（`23113RKC6C`） | 小米平板 5（`21051182C`） |
| --- | --- | --- |
| 慢打开（`delaySeconds=10`） | 冷启动 **1.8 s** 进入播放页，显示“正在打开…”，8 s 后换为“服务器响应较慢，还在等待…”，无重连提示；打开中按返回无 `playback.first_frame` | 未单测（共用同一逻辑） |
| 短断线重连（`Withindex`） | **通过**：`ERROR_CODE_IO_NETWORK_CONNECTION_FAILED` 后 1 s 显示“正在重新连接…”，恢复后 `ping 200` 立即续播（`first_frame 310 ms`） | 未单测 |
| 长断线（`Withindex`） | **通过**：连续 `ping` 失败后弹出“服务器连接中断”，记下位置 `09:50` 并提供“退出播放”“重试” | 未单测 |
| 字幕读取中断与自动重读 | **通过**：断流报 `HttpIOException` 显示“字幕读取失败”及“和服务器的连接中断了…”，视频不停；持续断开时每 5 s 自动重试共 **3 次** 后停止；恢复代理后 **5 s 内** 自动重读并成功（`subtitle.loaded ms=18666 failed=0 method=cues`），未退出播放页 | 未单测 |
| 《权力的游戏》S07E04（7.4 GB 4K） | 冷读 `tracks=34 candidates=6 cached=0 read=6 failed=0 method=cues ms=104383`；播放期间先显示 1%→77% 读取进度；热缓存复开 `cached=6 read=0 ms=263`；自动选中完整英文轨（SDH），非强制轨 | 未单测 |
| `Loopcue`（`cg_player=nav`） | `origin=0 ms`，`subtitle.loaded ms=5400`，9 次跳句误差 **+2～+40 ms**，20 次循环 `late_ms` **0～15 ms** | `origin=0 ms`，`subtitle.loaded ms=5805`，9 次跳句误差 **+2～+40 ms**，20 次循环 `late_ms` **1～29 ms** |
| `Offsetcue`（12 s 偏移，`cg_player=nav`） | `origin=12000 ms`，`subtitle.loaded ms=4577`，9 次跳句误差 **+2～+18 ms**，20 次循环 `late_ms` **0～22 ms** | `origin=12000 ms`，`subtitle.loaded ms=6485`，9 次跳句误差 **+2～+18 ms**，20 次循环 `late_ms` **0～23 ms** |
| `Withindex` vs `Noindex`（1.8 GB 10 min 25 Mbps） | `Withindex`：`method=cues`，冷读 `38963 ms` / 恢复重读 `18666 ms`；`Noindex`：`method=scan`，冷读 `112193 ms`，2 分钟播放 **`rebuffers=0 dropped=0 underruns=0`**；点下一句弹出“这个视频没有索引，不能跳转” | `Noindex` 首帧 `194 ms`（未等完整扫描） |
| `Zhonly` | `subtitle.loaded ms=2663 method=cues`，自动显示中文，模式按钮变暗停在“原文” | 首帧正常（未单等字幕完成） |
| `Extsub`（外挂 ASS） | `subtitle.loaded ms=186 method=file`，ASS 标签（`{\i1}`、`{\c&H00FFFF&}`、`{\pos}`）已清除 | `subtitle.loaded ms=217 method=file` |
| `EAC3`（无字幕） | `subtitle.loaded ms=97 tracks=0 method=none`，显示“没有可用的字幕”，跳句与循环按钮透明度 0.35 | `subtitle.loaded ms=147 tracks=0 method=none` |
| 句子条点击（5 段） | 5 段依次跳转：`00:06 / 00:12 / 00:24 / 00:15 / 00:36` | 5 段点击后停在 `00:36` 第 13 句 |
| 竖屏列表滚动与“回到当前句” | 滚动后显示白底黑字“回到当前句”胶囊 | 滚动后显示白底黑字“回到当前句”胶囊 |
| 连续切换横竖屏 5 次 | `playback.open` 保持 **1 → 1** 不重开 | `playback.open` 保持 **1 → 1** 不重开 |
| 切到桌面再回来 | `playback.pause reason=background position_ms=48446`，保持暂停 | `playback.pause reason=background position_ms=26549`，保持暂停 |
| 设置项（播放 / 字幕） | 两组设置文案与顺序与原型一致；`原文字号` 切换“特大”立即生效并已恢复默认“中” | 平板双栏设置截图与原型一致 |

## 方案 A 优化与回归（字幕预取 + 固定 10 s 回退缓冲 + 转圈防抖）

- **改动要点**：
  - 新增 `IRangePrefetch` 接口，`MatroskaSubtitleReader.ReadViaCues` 经该接口按每批 64 块、4 KB 对齐小块、8 路并发预取（不再直接强转 `HttpRangeStream`）；`HttpRangeStream.Read`/`ReadAsync` 在预取模式下命中即返回（允许短读），未命中按 4 KB 补取并缓存；`ListTracksAsync` 与 `ReadOriginAsync` 改用 64 KB 块打开流。
  - `Media3PlaybackEngine` 直接使用 `DefaultLoadControl`（不调大默认 ~144 MB 总缓冲上限），参数 `min=30 s`、`max=50 s`、`bufferForPlayback=500 ms`、`bufferForPlaybackAfterRebuffer=2000 ms`，按关键帧保留固定 **10 s** 回退缓冲（`SetBackBuffer(10_000, true)`；Media3 1.11.1 的 `ExoPlayerImplInternal` 只在构造时读取一次 `getBackBufferDurationUs`，不支持运行时动态修改，已删除无效的 `DynamicBackBufferLoadControl`）。
  - `PlayerActivity` 对意外缓冲延迟 **400 ms**、对用户跳转与单句循环跳回句首（`LoopSeeking`）延迟 **600 ms** 并重置计时。
- **自动化测试与字节数验证**：
  - `CineGloss.Infrastructure.Tests` 全量：**338 项，330 通过、0 失败、8 跳过**（含新增 `Cues_over_http_range_stream_uses_small_reads_and_matches_direct_read` 与更新后的 `Prefetch_small_blocks_deduplicates_short_reads_and_misses_use_small_block`）。
  - 真实 S07E04（7.4 GB，3 条英文轨，1325 句）探针：**`1507 MB → 9.7 MB`、`req=2041`、`big_req=2`、`hash=307BAF2E28C5`**；`Withindex`（1.8 GB，1 轨，200 句）：`total_MB=2.6`、`req=408`、`big_req=1`。
  - 安卓 `selftest` 和 `official` 双包均 **0 警告 0 错误** 构建。
- **真机实测结果**：
  - **S07E04（7.4 GB 4K DV，`cg_subcache=off`）**：K70 **`7,816 ms`**（原 `104,383 ms`，提速 13.4×），Pad 5 **`9,239 ms`**，均 `tracks=34 candidates=6 read=6 failed=0 method=cues`。
  - **S07E04 `cg_player=nav`**（K70，固定 10 s 回退缓冲回归）：热缓存 `subtitle.loaded ms=473`；9 次跳句误差 **0～+30 ms**，11 次循环 `late_ms` **0～14 ms**，`playback.stats` 为 `rebuffers=19 rebuffer_ms=5775 dropped=0 underruns=0 bandwidth_kbps=130051`。（注：`f624ed3` 中 `rebuffers=16 rebuffer_ms=4703` 那次实测因 `ExoPlayerImplInternal` 只读构造时值，实际也一直是 **10 s** 回退缓冲。）
  - **《疯狂的麦克斯：狂暴之路》REMUX（45.79 GB，50.7 Mbps，4K HEVC HDR10 PQ）**：通过硬链接 `D:\CineGloss-test\Mad Max Fury Road (2015)\` + 目录联接 `a1-movies\Mad Max Fury Road (2015)` 接入（电影库 `SaveLocalMetadata=false`、`MetadataSavers` 为空、`SaveSubtitlesWithMedia=false`，目录内仅保留 mkv 硬链接，测后保留供 A2b 复用）。
    - **K70**：首帧 **457 ms**，`c2.qti.hevc.decoder` + `c2.dolby.eac3.decoder.ac3`（6 声道）；字幕冷读 **`5,578 ms`**（`tracks=3 candidates=1 read=1 failed=0 method=cues`）。2 分钟连续播放 4 次 30 s 采样全部 **`rebuffers=0 rebuffer_ms=0 dropped=0 underruns=0`**，无转圈、无重连。`cg_player=nav` 热缓存 `432 ms`，9 次跳句误差 **+2～+119 ms**，19 次循环 `late_ms` **0～10 ms**，`rebuffers=24 rebuffer_ms=4775 dropped=0 underruns=0 bandwidth_kbps=96378`。
    - **Pad 5**：首帧 **558 ms**，`OMX.qcom.video.decoder.hevc` + `OMX.dolby.ac3.decoder`（6 声道）；字幕冷读 **`7,497 ms`**（`method=cues`）。2 分钟连续播放 4 次 30 s 采样全部 **`rebuffers=0 rebuffer_ms=0 dropped=0 underruns=0`**，无转圈、无重连。`cg_player=nav` 热缓存 `656 ms`，9 次跳句误差 **+2～+63 ms**，17 次循环 `late_ms` **0～15 ms**，`rebuffers=23 rebuffer_ms=4596 dropped=0 underruns=0 bandwidth_kbps=78114`。
    - 观察：该片含俄语 AC-3 5.1（默认）、英语 TrueHD 7.1（Original）、英语 AC-3 5.1；本次两台设备均走 AC-3 6 声道硬解，TrueHD 7.1 未单独强切验证。
  - **`Withindex`（1.8 GB，`cg_subcache=off`）**：K70 **`2,028 ms`**（原直连重读 `18,666 ms` / 限速冷读 `38,963 ms`），`method=cues failed=0`。
  - **字幕中断复测**（K70，`Withindex`，代理 `boundedRangeKbps=250`）：开播 2.2 s 读取途中打断报 `HttpIOException`，恢复代理后不退出播放页自动重读成功（`subtitle.loaded ms=3261 failed=0 method=cues`）。
  - **`Loopcue` 回归**（`cg_player=nav`）：Pad 5 跳句误差 +2～+89 ms，循环 `late_ms` 0～8 ms（首次紧跟 `JumpToCue` 触发一次 `-3000` 属脚本同帧 `SetLoop`+`Seek` 时序，后续全部正常）。

## 界面对照

逐项对照见 [ui-parity.md](ui-parity.md)。

## 未验证项与观察

- **锁屏再点亮**：K70 启用了锁屏密码，无法自动验证解锁后的播放页状态；Pad 5 无法通过 shell 确认无密码状态，未执行按电源键锁屏测试。两台均已验证“切到桌面再回来”。
- **`Offsetmp`（MP4 `mov_text` 12 s 偏移）**：样片已生成（`start_time=11.979000`），音画/字幕同步未实测。
- **Emby 字幕检查**：防火墙规则确认启用，但直接以 `EmbyServer.exe` 后台启动未能在 8096 就绪，本次未完成 Emby 上机验证。
- **《疯狂的麦克斯》TrueHD 7.1**：两台设备实测均自动走 AC-3 6 声道硬解，未单独强切验证 TrueHD 7.1。
- **K70 横屏双栏音轨菜单帧、四档字号全档 dp 测量、竖屏画面字幕开启态**：Pad 5 双栏菜单、K70 竖屏抽屉菜单及“特大”字号已核对；其余留待后续或用户顺带确认。
- **观察建议（不属本次回归）**：长断线对话框 `Dialog` 的磨砂背景在白色字幕之上略显偏透，顶部离线提示条在高亮测试彩条上对比度偏低，后续可按需微调背景不透明度。

## 用户检查结果（2026-12-23，通过）

两台设备覆盖安装基于 `6523c2b` 构建的正式包，`adb reverse` 指向 `tcp:8096 tcp:8096`：

1. **横屏字幕**：`Game of Thrones` S07E04 横屏字幕在亮、暗画面上清楚、大小合适——**通过**。
2. **竖屏列表**：滚动平稳、当前句位置舒服、手动滚动后不被拉回——**通过**。
3. **操作手感**：初测反馈上一句、下一句、单句循环会短暂转圈；完成方案 A 字幕预取、固定 10 s 回退缓冲与 400/600 ms 转圈防抖（`f624ed3`、`6523c2b`）并装回正式包复测后——**通过**（“没问题”）。

## 样片位置

A2 样片保留在 `E:\watch\tmp\worktrees\media-server\tmp\servers\a1-movies\` 下（`Loopcue`、`Offsetcue`、`Offsetmp`、`Noindex`、`Withindex`、`Zhonly`、`Extsub` 七个同名子目录），供后续 A2b 复用。
