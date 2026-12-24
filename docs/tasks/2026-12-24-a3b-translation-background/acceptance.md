# A3b 翻译过程、通知与浏览页状态验收

用途：记录安卓 A3b（批次展开与重试、“请求与回复”页、双语字幕导出、进度与结果通知、`dataSync` 系统时限、通知深链、浏览页状态与任务浮层）的构建、自动测试、双设备验证结果、遗留问题与用户检查项。
更新：2026-12-24（U01 合并前必查通过；补记并修复用户视频发现的“句间空白时段点译文闪回模糊”问题）。

> 摘要：A3b 全部功能（T01～T06）与 T07 集成修复（`3a7ce0f`）已在双设备（K70 Android 16、平板 5 Android 13）及 Windows 端完成验证。解决方案编译 0 警告，1521/1521 项非显式测试通过（8 项显式跳过）；安卓双包 0 警告；K70 真实 `dataSync` 60 秒系统时限、`http500` 单批重试、`http401`/`http402` 后台结果通知、UX-AND-39“等待 Wi-Fi”、平板“等待网络”、离线看记录、双语导出（含 UTF-8 BOM 修复）与 Windows 端加载播放均通过。待用户在 K70 上用真实 Key 执行合并前必查。

## 1. 结论

| 类别 | 结果 | 关键证据 |
| --- | --- | --- |
| 基线与全量构建 | 通过 | 变基至 `4423caf`（`origin/main`）；`CineGloss.slnx` Release 0 警告 0 错误 |
| 自动测试 | 通过 | `dotnet test --solution source/CineGloss.slnx -c Release --no-build`：1529 总计 / 1521 通过 / 8 显式跳过 / 0 失败（含新增 `VideoNameTextTests`、`TranslationNoticesTests`、`TranslationResultNotifierTests`、`TranslationStatusCacheTests`、`Wifi_wait_uses_mobile_data_description`、`Queue_row_shows_network_wait`、`Uses_the_supplied_video_name`） |
| 安卓打包 | 通过 | 正式包与自检包（`tmp/a3b/official`、`tmp/a3b/selftest`）均 0 警告 0 错误（含 `3a7ce0f` 修复后重编） |
| 隐私扫描 | 通过 | K70 `cg_check=privacy`：`private_token=0 log_address=0 zip_token=0 zip_address=0 tested_tokens=3` |
| 真实 Key 备份与还原 | 通过 | K70 `cg_ai=set` 日志 `key_backup=1`；`cg_ai=restore` 日志 `key_restored=1 revisions=13`，设置页确认恢复为真实服务与“已配置”且“只在 Wi-Fi 下翻译”已关；平板 5 `key_restored=0 revisions=3` |
| 恢复设备状态 | 通过 | 两台已覆盖安装正式包，`POST_NOTIFICATIONS` 恢复 `granted=false`，`cg_notify=reset`，旋转/Wi-Fi 还原，K70 `data_sync_fgs_timeout_duration=null`；Jellyfin 与 `Slow-Chat.cs` 已停止（8096、8099 端口已关闭） |

## 2. 功能与真机检查明细

### 2.1 批次展开、单批重试与“请求与回复”

- **批次失败（`http500`）与单批重试**：K70 上 `S07E04`（371 条）在第 1 批成功后切 `http500`，`#5～#10` 均尝试 4 次失败并停在 `completedwithfailures done=160 total=371`。展开 `#5` 可见步骤标签（绿“组装请求”、绿“发送”、红“失败”）、耗时/tokens/尝试次数和 4 行 `HTTP 500 服务端错误`；恢复 `ok` 后点“重试此批”，假服务请求数从 67 变为 68（仅重发第 5 批 40 条），日志 `batch=5 status=200`、`done=200 total=371`。
- **“请求与回复”页**：两台均能从批次展开卡和剧集背景打开；播放中打开暂停、关闭恢复，原有暂停保持暂停；三分页（过程 / 原文与译文 / 原始数据）、`user 展开 / 原样（字符串）` 与 `合并后的 JSON / 原始流` 切换、复制（`已复制` 提示浮在遮罩之上）、平板横竖屏切换保持打开并重排六格数字（横屏一行、竖屏三列）均通过。
- **离线看记录**：平板 5 关闭 Wi-Fi、`am force-stop` 重开 `Extsub`，仍可展开 `#1` 并完整打开“请求与回复”。
- **修复记录（`3a7ce0f`）**：平板 5 横屏“原始数据”分页原因 `HorizontalScrollView` 嵌套 `RecyclerView` 导致长行文字溢出左栏边界；改为去除外层横滑并在卡片内自动换行后复验无溢出。同时将顶部 `过程 / 原文与译文 / 原始数据` 分段控件设为铺满宽度（`fillWidth: true`），与原型一致。

### 2.2 双语字幕导出

- K70 与平板 5 导出 `Extsub.zh-en.srt` 和 `Extsub.zh-en.ass`，文件名无多余扩展名；在保存界面取消时日志 `subtitle.export result=cancelled ext=srt`，未残留文件。
- 首轮检查发现 `new UTF8Encoding(true).GetBytes(str)` 未输出 UTF-8 BOM；在 `SubtitleExport.cs` 补上 `encoding.GetPreamble()`（`3a7ce0f`）后于平板 5 复验 `pad-Extsub.zh-en.srt`（312 字节，含 BOM）。
- 本机 `ffmpeg` 转码两份文件均退出码 0、4 条双语字幕完整；在 Windows 端（隔离 `CINEGLOSS_CREDENTIAL_SCOPE=a3b-test`、`tmp/appdata`、无内封字幕的 `Extsub.mkv` 副本）分别加载 `.zh-en.srt` 与 `.zh-en.ass`，截图确认中英文均正常显示（`Fourth external ASS cue. 译文3-1`、`Third external ASS cue. 译文2-1`）。

### 2.3 通知、权限、打开入口与系统时限

- **通知权限（UX-AND-38）**：两台首次点开始翻译均弹出系统权限框，同时翻译立即在后台启动；K70 拒绝后任务照常完成（4/4），再次开始不再询问。
- **进行中通知（UX-AND-37）**：双任务时显示 `CineGloss · 正在翻译`、`Extsub · 0%`、`subText=还有 1 个在排队`、`actions=1`、静音渠道 `translation_progress`；第一项完成后队列自动推进到 `Game of Thrones 第 7 季 第 4 集 · 53%`。
- **结果通知（UX-AND-54）**：K70 均已实测——前台观看中完成不发；后台完成发 `翻译完成 / Extsub / 已存入缓存，断网也能看`（两条结果通知并存互不覆盖）；后台 `http401` 发 `翻译已停止 / API Key 无效`；后台 `http402` 发 `翻译已停止 / 余额不足`。
- **等待网络与等待 Wi-Fi（UX-AND-39）**：`NetworkGate` 对回环地址 `127.0.0.1` 刻意跳过网络限制；改用非回环不可达地址后：
  - K70（打开“只在 Wi-Fi 下翻译”、Wi-Fi 关、5G 开）：通知 `CineGloss · 等待 Wi-Fi`，面板显示 `正在使用移动数据，翻译已暂停，连上 Wi-Fi 后自动继续`，假服务 0 请求。
  - 平板 5（关闭 Wi-Fi）：面板显示 `等待网络 / 没有网络，翻译已暂停，恢复后自动继续`，假服务 0 请求。
- **从通知打开（UX-AND-53）**：
  - 进程被 `am kill` 结束后点 `翻译完成`：冷启动进入播放页暂停在“翻译”页，通知自动消失。
  - 正在看 `S07E04` 时点 `Extsub` 通知：先保存旧进度（`playing.progress 204`、`position_ms=38775`），再切换到 `Extsub` 暂停在“翻译”页。
  - 正在看 `S07E04` 时点同视频通知：`player.activity_created` 保持 1 未重建。
- **系统 `dataSync` 60 秒时限（K70，Android 16）**：临时将 `activity_manager data_sync_fgs_timeout_duration` 设为 `60000`（原值 `null`），启动 10 批慢速重翻（每批 30 秒）后立即按桌面键。60 秒后日志 `translation.service timeout type=1`、`ActivityManager: Stop FGS timeout`，进程号前后均为 `27570` 未崩溃，已完成 80/371 保留，留下 `翻译已暂停 / 系统限制了后台运行时间，点开后可以继续` 通知；随后再次触发重翻直接从 `done=80`（`batch=2`）开始，未重发前 80 条。测完立即删除该设置并核对恢复为 `null`。
- **从最近任务划掉**：K70 上竖滑移除 CineGloss 卡片后，进行中通知消失、无结果通知，假服务请求数停在 84 未再增长。

### 2.4 浏览页状态、任务标记与性能

- 首页、海报墙、最近观看、详情页四处状态与进度一致；平板 5 海报墙顶栏同时出现“同步中”与 `● 翻译中 1` 徽标（`pad-tv-tasks.png`）；详情页点击 `● 本季 1 / 1 集已翻译` 按钮直接打开 `S07E04` 并停在“翻译”页。
- **平板 5 海报墙滚动掉帧（`dumpsys gfxinfo com.cinegloss.app`）**：
  - 空闲 20 次滑动：渲染 1081 帧，掉帧 8（**0.74%**），P50 14 ms / P90 17 ms / P95 17 ms。
  - 真实翻译中（`done=400/572`）20 次滑动：渲染 865 帧，掉帧 31（**3.58%**），P50 6 ms / P90 9 ms / P95 11 ms。
  - 差值 **+2.84 个百分点**，满足 ≤ 5 个百分点要求。
- **A3a 遗留**：平板 5 在 `http401` 下点设置里“测试连接”显示 `连接失败：配置错误：API Key 无效（HTTP 401）`。

## 3. 未验证项与观察到的问题

- **通知栏“停止翻译”按钮实际点击**：`dumpsys notification` 已确认 `actions=1` 且 `PendingIntent.GetService` 已绑定单任务停止；但 HyperOS 通知栏折叠分组时 `uiautomator` 无法直接读取动作按钮节点，改由用户在合并前必查中实操确认。
- **A3a 遗留“译”按需显示按钮**：本轮 K70 竖屏点击坐标偏离了模糊译文行，未完成切换验证，继续记为未验证。
- **平板 5 复测范围**：`http500` 单批重试、后台 `http401`/`http402`、划掉停止均在 K70 验证；平板 5 验证了离线记录、“等待网络”、导出、横竖屏切换、详情状态按钮和翻译态 `gfxinfo`，未重复跑上述故障注入。
- **重翻途中停止后的主按钮行为（既有共享代码行为）**：对“已翻译”视频发起“重新翻译”并在 2/10 批时停止（如 K70 系统时限测试后），页面正确显示 `已停止` 与 `2 / 10` 批，但因旧版本 371/371 译文被保留，大图百分比仍显示 `100%` 且主按钮保持不可点的 `已翻译`（未翻译视频会显示 `继续翻译`）。建议后续单独评估是否优化重翻中断文案。
- **登录失效提示条遮挡（既有 A1/A2 问题，超出 A3b 范围）**：手机海报墙/最近观看/详情页及平板电视剧海报墙顶部，`服务器 'CHEN' 的登录已失效` 提示条会与页面标题或数量胶囊重叠，建议后续单独修复。

- **测试清理残留提示（已核实）**：T07 拒绝通知权限测试在 K70 上留下了 `POST_NOTIFICATIONS` 的 `USER_SET|USER_FIXED` 标记，收尾仅执行 `pm revoke` 恢复 `granted=false` 而未清掉该标记，导致用户开始必查时系统按 UX-AND-38 静默拦截弹窗且隐藏通知（前台服务本身 `isForeground=true` 正常运行）。用户打开系统通知权限后已正常看到进度与结果通知。
- **句间空白时段点击模糊译文闪回（已修复）**：用户在必查录屏中发现：两句字幕之间的空白时段播放时，竖屏列表高亮上一句（`28:33 I'll try not to.`），点击模糊译文后 `我尽量。` 仅清晰显示约 1 帧即变回模糊。根因为 `PlayerSubtitles.RefreshCurrentLines` 在空白时段把 `activeCue`（`null`）传给 `LineTranslationReveal.OnCurrentCueChanged`，在下一次播放刷新（~250 ms）清空了 `RevealedCue`。已改为 `activeCue ?? listCue`（保留空白时段当前高亮句对应的 `RevealedCue`，切到下一句时再重新模糊），并新增回归测试 `Toggling_current_list_cue_in_gap_stays_revealed_until_next_cue`（`CineGloss.Presentation.Tests` 557/557 通过），已重编正式包并覆盖安装至双设备。

## 4. 用户检查

| 编号 | 时机 | 内容 | 结果 |
| --- | --- | --- | --- |
| U01 | **合并前必查**（约 8 分钟） | 在 K70 上用真实 Key 翻译一集未翻过的（没有就用“重新翻译”），开始后回到桌面下拉通知栏看进度；再翻一集点一次“停止翻译”；翻完后点结果通知回到视频，确认样子、文字和操作顺手 | **通过**（用户反馈三项均无问题；另附录屏反馈句间模糊译文闪回小问题，已于 `2002c58` 修复重装并经用户复验通过） |
| U02 | 合并后检查 | 日常使用一两天，查看系统电量统计里 CineGloss 后台耗电是否正常 | 待用户确认 |
| U03 | 合并后检查 | 在任意一台上看一次“请求与回复”页，确认内容易读 | 待用户确认 |
