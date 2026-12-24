# A3a 验收记录

用途：记录 A3a（安卓翻译与两端 TRN-25 断网等待）的自动化测试、真机集成验证、已知修正和用户检查项。
更新：2026-12-24。

## 1. 构建与自动化测试

- 解决方案：`dotnet build source/CineGloss.slnx -c Release -p:DepsDir=...` 0 警告 0 错误。
- 单元测试：`dotnet test --solution source/CineGloss.slnx -c Release --no-build` 共 1508 项：1500 通过、0 失败、8 跳过（需外部夹具）。
  - 含 `TranslationQueueTests` 新增 2 项（`StopAll`、`SaveResults` 异常释放任务）、`TranslationNetworkWaitTests` 11 项、`TranslationPanelViewModelTests` / `TranslationTasksViewModelTests` 等待态 2 项、`PlayerSubtitlesTranslationTests` 新增 2 项。
- 安卓包：自检包与正式包（`CineGloss.App.Android.csproj`）均 0 警告 0 错误（注意正式包必须使用独立的 `--artifacts-path tmp/a3a/official`，不可与自检包共用 `obj/`，否则会触发 `Compressed assembly` 启动中止）。

## 2. 真机集成验证（红米 K70、小米平板 5）

- **T01 后台运行与锁屏试验**：
  - 亮屏翻译 S07E04（572 条）两台各跑两次均 `completed`，唤醒锁释放、服务停止。
  - 小米平板 5（Android 13）模拟深度休眠下两批 240 秒请求均 `status=200` 完成。
  - 红米 K70（Android 16 / HyperOS 3）锁屏 1 分钟后被小米 `GreezeManager`（`fz_timeout=5000`）冻结导致请求中断；解锁不崩溃（同 PID），已完成的 272 条保留，续翻仅请求剩余 6 批（300 条）并完成至 572/572。用户决定不改省电策略、不做引导、不换后台方案。
- **T06 并发缺陷根因复现与修复**：
  - 在平板上边播边开始翻译复现 `SQLite Error 21` 崩溃，定位为 `SqliteLexiconStore` 在 UI 线程查词与后台翻译线程之间无锁共用 `SqliteConnection` 与预编译 `SqliteCommand`（同时解释了 T01 平板并发完成时的 `SqliteException`）。已在 `SqliteLexiconStore` 加锁保护全部查询与释放，复测 `Infrastructure.Tests`（335/343，8 跳过）与平板全流程零异常、零崩溃。
- **T06 翻译流程（`Slow-Chat.cs`）**：
  - 无 Key 时主按钮禁用、顶部显示未配置横幅；点“去设置”打开独立 `AiSettingsActivity`，返回后停留在“翻译”页且未重新打开视频（`player.activity_created` 仍为 1）。
  - 开始翻译 < 200ms 入队并启动前台服务与唤醒锁；停止（472/572）→ 继续仅请求第 5 批（跳过已完成 472 条）；`http500` 重试 3 次（共 4 次）进入 `completedwithfailures` → 恢复并点击“重试失败的批次”完成至 572/572，唤醒锁释放、服务停止。
  - 重新翻译确认弹窗正常显示在侧栏上方（修复 `Elevation` 层级）；退出播放页后翻译继续（第 1、2 批在后台返回 `200`）；强杀进程后请求立即归零（11→11），重启不自动继续。
- **T06 断网与 Wi-Fi 等待（经电脑有线网 `8099`）**：
  - 两台设备断网 2 分钟：10 秒内进入 `translation.wait reason=network` 并释放唤醒锁；平板界面显示琥珀色“等待网络”；恢复 Wi-Fi 后无操作自动续传（`reason=none` → 唤醒锁重新持有），两台均 `completed done=572/572`、0 失败批次、0 重复已完成批次（假服务 15/15 `outcome=ok`）。
  - 断网状态下直接开始翻译：2ms 进入 `reason=network` 且零请求；等待中停止立即进入 `stopped` 并停止服务。
  - K70 开启“只在 Wi-Fi 下翻译”并切换至移动数据：立即进入 `reason=wifi` 并释放唤醒锁。
- **T06 显示、设置、隐私与回归**：
  - 双语、原文模糊遮挡、只译文三种显示模式截图确认正常；字幕设置与 AI 设置（含测试连接成功提示）均正常。
  - K70 隐私扫描 `CGSELFTEST`: `privacy private_token=0 log_address=0 zip_token=0 zip_address=0 tested_tokens=3`，全部自检项 `done failed=0`。
  - K70 横竖屏连续旋转 5 次，`player.activity_created` 计数为 1（不重新打开）。
  - K70 与平板均已执行 `cg_ai=restore` 并覆盖安装正式包；旋转、Wi-Fi、移动数据均已恢复。
- **Windows 验证**：
  - 在 `CINEGLOSS_CREDENTIAL_SCOPE='a3a-test'` 下后台启动 Release 版播放 `sample.mkv`，确认显示“还没有配置 AI 接口，无法翻译”（凭据隔离生效），控制栏与翻译面板截图正常。

## 3. 界面对照

见 [ui-parity.md](ui-parity.md)。已修复 3 处差异：弹窗被侧栏遮挡（补 `Elevation=24dp`）、标题改为“剧集背景与人名对照表”、“更多”圆角按钮与强调色蓝主按钮/“填写”按钮。

## 4. 未验证项与用户检查

- **合并前必查 1（已通过 + 3 项反馈已修）**：用户使用真实 API Key 完成体验并反馈“没太大问题”，同时提出 3 处小问题并已在本分支修复、干净重编正式包并覆盖安装两台设备实机验证：
  1. 双击左右侧区域由 `1/3 - 1/3 - 1/3` 调整为 **左 20% / 中 60% / 右 20%**（`PlayerGestureClassifier` + `PlayerGestureClassifierTests` 537/537 通过）。
  2. 双击暂停、上一句、下一句（含双击快退/快进）不再唤出隐藏的控制栏；控制栏本来可见时仅重置自动隐藏计时。
  3. 修复竖屏打开影片时横屏控制栏叠在“正在打开…”上闪现的问题（竖屏或打开中直接取消动画并隐藏 `landscapeControls` 与 `bottomShade`），已实机截图确认（`k70-open-fix.png`）。
- **合并前必查 2（已通过）**：在 Windows 测试窗口（隔离凭据范围 `a3a-test`，每批 90 秒）翻译途中拔掉电脑网线约 46 秒再插回，日志精准记录：
  - `17:26:58.437 network.state value=none` → `17:26:58.441 translation.wait reason=network`（4 ms 暂停）；
  - `17:27:44.559 network.state value=other` → `17:27:44.561 translation.wait reason=none`（2 ms 自动恢复，两批仍为 `attempt=1`）；
  - `17:29:14.607` / `17:29:15.147` 两批均 `status=200 finish=stop` → `17:29:15.171 state=completed done=20 total=20`，0 失败。
  - 已清除测试凭据 `CineGloss/test/a3a-test/ai/default`，已停止假服务与 Jellyfin，已通过 UAC 删除临时防火墙规则 `CineGloss Slow-Chat test`（`Get-NetFirewallRule` 确认无残留）。
- **用户补充优化（已合入）**：再次点击当前正在显示释义卡的同一单词（或短语内任一词）时关闭卡片并恢复播放（`fc76c11`，UX-AND-32）。
- **合并后检查**：在另一台设备上看一段双语字幕，确认字号与行距观感合适。
- **本轮未逐项截图复测**：`http401` 测试连接错误文案（`Slow-Chat` 切换期间恰逢前一次 `ok` 返回）、按需“译”按钮实机点击录像、20 次连续点词统计（A2b 已通过）。
