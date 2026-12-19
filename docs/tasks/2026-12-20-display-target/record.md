# 显示设备类型记录

用途：记录 PLY-12 的决定依据和执行中遇到的问题。
更新：2026-12-20。

## 决定

- 问题来自 Vidda M2 Pro 的近黑阶梯对比：现版本第 5 格（Y21）起可见，绿联播放器（电脑经 HDMI、投影本机）几乎看不到。测试构建证实原因是 `target-colorspace-hint=yes` 让 SDR 目标变成 `gamma2.2`，近黑被多抬一次；关掉 hint、目标 `bt.1886` 后观感与绿联一致。
- 也试过用投影的 16 点伽马校正提亮第 1 点（增益 +10、+15，以及 +10 / +5 / +2 渐变），都会让 11～13 格分不开，是暗部细节和对比度之间的取舍。用户决定对齐专业影院：投影伽马保持 BT.1886、各点增益为 0，软件不加额外的暗部提亮。
- 用户否决了“告诉 mpv 屏幕是 2.2”的做法（不符合标准），选定按屏幕设置类型的方案 A（原型 [display.html](../../product-design/prototypes/display.html)），选电视或投影时弹出“请在设备菜单里手动设置”的提示。

## 执行

- `requirements.md` 和 `architecture-player.md` 接近 20KB：先把需求 4.7 节移到 `requirements-sources.md`，播放架构 1.2 节移到 `architecture-player-display.md`，再增补。`architecture.md` 也接近上限，本次不改它，新文件从 `architecture-player.md` 链接。
- 第一次实机运行把测试用的 `settings.json` 放错了位置（应在数据目录的 `Settings\` 下），投影按默认“电脑显示器”运行，正好得到现版本的基线（`gamma2.2`）。
- 工作区没有测试素材，`tmp/samples` 用目录联接指向主工作区的 `tmp/samples`（只读使用）。
