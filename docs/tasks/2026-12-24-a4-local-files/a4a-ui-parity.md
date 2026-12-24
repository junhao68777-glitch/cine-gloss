# A4a 界面对照记录

用途：记录安卓 A4a 实际截图与 `tmp/android-ref/` 原型参考图的逐项对照结果；TMDB 相关部分属 A4b，不在本表范围内。
更新：2026-12-24。

## 对照结果

| 原型参考图 | 对应实拍截图（`tmp/a4a-shots/`） | 结论 | 差异与说明 |
| --- | --- | --- | --- |
| `phone-first.png` | `k70-first.png` | 部分对照 | 三张入口卡片顺序（连接媒体服务器 / 添加文件夹 / 打开文件）、图标、文案与间距符合原型。因测试设备已有过期服务器，自检参数强制拉起时顶部“服务器登录已失效”提示条与“先添加视频”标题重叠；空库正常首次使用无此提示条。 |
| `phone-home-menu.png` | `k70-home-menu.png` | 通过 | 菜单底色、圆角、边框和“打开文件”“添加文件夹”两项布局与原型一致；`...` 图标点略粗于原型，属现有图标库字重差异。 |
| `tablet-home-menu.png` | `tab-home-menu.png` | 通过 | 平板顶栏“更多”菜单位置、尺寸、文案和圆角与原型一致。 |
| `phone-sub-none-file.png` | `k70-sub-none-file-play.png` | 通过 | 居中 CC 图标、标题“没有可用的字幕”、说明文字和“添加字幕文件”按钮与原型一致。 |
| `phone-track-menu-file.png` | `k70-track-menu-file.png`、`k70-track-menu-added.png` | 通过 | 菜单底部“添加字幕文件”和右侧小字“srt、ass”与原型一致；添加后显示 `sub_v1.srt · 自动 · 外挂 SRT · 2 条`。 |
| `phone-set-lib.png` | `k70-set-lib-folder.png`、`k70-set-lib-unavail-cold.png` | 通过 | “文件夹”小节、文件夹名、影片数与扫描时间、红色“无法访问”、白色“重新选择”和“移除”按钮、以及“添加文件夹”行均与原型一致（TMDB 小节属 A4b）。 |
| `phone-set-lib-remove.png` | `k70-set-lib-remove.png` | 通过 | 确认框标题“移除这个文件夹？”、正文、“取消”“移除”按钮样式与位置均与原型一致（截图顶部有系统无关推送横幅）。 |
| `tablet-set-lib.png` | `tab-set-lib-unavail.png` | 通过 | 平板左右分栏与右侧“文件夹”小节、红字“5 部 · 无法访问”、白色“重新选择”和“移除”按钮与原型一致。 |
| `phone-sub-none-file-land.png` | 未截取 | 未对照 | 未在横屏下补拍无字幕空状态。 |
| `phone-track-menu-file-land.png` | 未截取 | 未对照 | 未在横屏下补拍字幕轨菜单。 |
| `tablet-track-menu-file.png` | 未截取 | 未对照 | 未在平板补拍字幕轨菜单。 |
| `phone-recent-repick.png` | 未截取 | 未对照 | 未在真机触发“打开方式”授权失效弹窗后截图。 |
| `tablet-recent-repick.png` | 未截取 | 未对照 | 未在平板触发“打开方式”授权失效弹窗后截图。 |

## 补充验证截图

- `k70-tr-continue-re.png`：T05 重新翻译停下重开后，“翻译”页显示 `● 已翻译`、`100%`、`55 / 55 条` 和底部强调色 `继续重新翻译` 按钮。
- `k70-offline-play.png`：飞行模式下原外挂字幕已删且重开，仍显示模糊译文和 `● 已翻译` 按钮。
- `k70-offsetcue.png`：起点 12 秒样片 `Offsetcue Sample` 在 `00:02` 时字幕对齐 `00:00 Loop cue number 1 back to back.`。
