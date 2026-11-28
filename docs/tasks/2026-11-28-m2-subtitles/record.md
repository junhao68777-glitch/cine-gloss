# M2 字幕记录

用途：记录 M2 的设计决定、实测结论与偏差。
更新：2026-11-28。

- T01～T06（PR #16～#21）已合并，覆盖字幕提取与缓存、自动选轨、学习模式与显示模式、逐句操作和字幕列表面板。
- 真实片源 S05E09 英文轨：Cues 路径读取 197 ms，顺序扫描 9286 ms；应用首次打开字幕就绪 82 ms，开播约 0.4 秒，与 M1 持平。
- ASS 原样模式下控制栏显示时字幕被进度条压住，经 `m2/fix-ass-overlap`（PR #26）改为随控制栏上移。
- 遗留：ASS 原样模式下字幕贴底，控制栏显示时会被进度条压住，记入 `status.md` 未完成。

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

## 收尾补测截图检查（2026-11-28）

桌面可见后补跑 T03～T06 的截图检查，`Activate` 一次成功。A08、A10～A12、A14 通过，A16 失败。补测中的操作经验：

- `SetCursorPos` 不会让 WinUI 收到指针移动，点菜单项前要先移到旁边再移到目标；控制栏淡出后也不能靠移动指针唤出，改为按 Space 暂停让控制栏常驻。
- 两句之间的空档里没有字幕，量下移距离时要选有字幕的截图。

### 音轨失去选中圆点

“音轨和字幕”菜单里，两条音轨都没有选中圆点；M1 时当前音轨有圆点。`PlayerPage.OnFlyoutOpening` 用对象初始化器创建 `RadioMenuFlyoutItem`，`IsChecked = …` 写在 `GroupName = …` 之前。推测选中项先登记到空名组，字幕选中项登记时又把同在空名组的音轨项取消了。M1 菜单里只有音轨一组，所以没有暴露。`m2/fix-subtitle-ui`（PR #22）把四处单选菜单都改为先设 `GroupName`，复测时音轨和字幕两组都有选中圆点，推测得到证实。

### 字幕列表行为空白

右侧面板的 `ListView` 有 20 行，UI 自动化能读到每行的数据和 40 px 高度，但每行里只有一个空的 `TextBlock`，`BuildRow` 生成的内容不在界面树上，当前行也没有高亮底色。`SubtitleListPanel` 没设 `ItemTemplate`，只在 `ContainerContentChanging` 里替换 `container.Content`。推测没有模板时走的是默认显示路径，这个处理没起作用。

`m2/fix-subtitle-ui`（PR #22）的修复：

- 加了根元素为 `Border` 的 `ItemTemplate`，行内容放进 `Border` 后正常显示。
- 高亮原先设在 `ListViewItem.Background` 上，临时日志显示已经设上，但默认模板不绘制它，所以改设在 `Border` 上。
- 在真实片源上又发现：刚打开面板时，列表停在几分钟之外的位置。原因有两个：一是 `ScrollToCenter` 在 `ScrollIntoView` 生效前就测量了容器位置；二是面板变为可见时不触发滚动。修复后先调用 `UpdateLayout()` 再测量，面板可见时也滚到当前句。

复测时 S05E09 打开面板即把当前行置于中部，播放中一直跟随。

## 用户真机检查（2026-11-28）

U01～U03 通过。另有两点：

- **列表换句滑动生硬**：用户在 U03 中指出，换句时列表看起来没有滑动。原因是 `ScrollToCenter` 每次都先用 `ScrollIntoView(Leading)` 把当前行瞬间顶到最上方，再滚回中部。`m2/fix-list-scroll`（PR #23）改为：当前行已经生成时，从原位置直接动画滚到中部；跳得很远或面板刚打开时，仍先跳过去再居中，不加动画。
- **ASS 原样模式字幕被进度条压住**：截图补测时看到，原样模式由 mpv 按 ASS 样式渲染，底部字幕贴近画面下沿，控制栏显示时会被进度条压住。用户要求一并修复。学习模式的 72 单位上移不作用于 mpv 渲染的字幕；`m2/fix-ass-overlap`（PR #26）在控制栏显示时按“控制栏盖住画面的高度 ÷ 画面高度”设 mpv 的 `sub-pos`，淡出后回到 100。libass 只移动底部对齐、未显式定位的行，顶部第 8 句不动。
