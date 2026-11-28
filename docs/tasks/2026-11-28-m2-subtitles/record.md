# M2 字幕记录

用途：记录 M2 的设计决定、实测结论与偏差。
更新：2026-11-28。

## 规划时的决定

- 后台一次读取所有英语和未标注语言的文字轨，按条目数复核自动选轨。
- 自写 SRT 和 ASS 解析器，沿用已有工具生成样片和参考输出。
- 单句循环使用 mpv 的 AB 区间，逐句操作独立交付。
- ASS 样式对比和真实 4K 字幕观感集中在 T07 检查。

具体规则见[计划的规格依据](plan/plan.md#规格依据)。

## 真实片源提取实测

- T01（`RealSource_paths_agree`，S05E09，2160p MKV）：打开头部 4 ms；英文轨（415 条）Cues 路径 197 ms，顺序扫描 9286 ms，两种路径逐条一致（`equal=True`）。
- T02（应用实测，S05E09）：首次打开 `subtitle.loaded ms=82 tracks=27 candidates=1 cached=0 read=1 method=cues`，`playback.started ms=391`；第二次打开 `subtitle.loaded ms=37 cached=1 read=0 method=none`，`playback.started ms=421`（与 M1 基线约 400 ms 持平）。
- 偏差记录：`sample.mkv` 由 mkvmerge 103.0 写入了 `LanguageBCP47=en`，读取器按规格优先 `LanguageBCP47` 返回 `"en"`（无 `Language`/`LanguageBCP47` 时默认 `"eng"`），`Lists_subtitle_tracks` 据此断言 `"en"`。
- 偏差记录（T03 截图检查）：执行时本机桌面不可见/锁定，`Invoke-AppWindow.ps1 -Action Activate` 重试 3 次仍无法获取前台且 `CopyFromScreen` 报“句柄无效”，按 T03 回滚预案如实记为未验证，待用户可见桌面时补测。
