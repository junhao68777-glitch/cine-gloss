# A5 界面对照

用途：设备截图与原型参考图的对照结论。参考图用 `scripts/android/Export-PrototypeShots.ps1` 导出，尺寸允许差 1.5 dp。
更新：2026-12-25。

| 参考图 | 结果 | 差别和说明 |
| --- | --- | --- |
| `phone-search-empty` | 一致 | |
| `tablet-search` | 一致 | |
| `phone-home-scan` | 一致 | |
| `tablet-home-scan` | 修后剩一处差别 | 浮层行加分隔线、字号改齐。右边距 40 dp（原型 12），沿用现有任务浮层的定位 |
| `phone-recent-clear` | 有差别，保留 | 对话框宽 379 dp（原型 371），沿用现有共享对话框 |
| `tablet-recent-clear` | 有差别，保留 | 对话框宽 520 dp（原型 420），沿用现有共享对话框 |
| `phone-detail-movie-full` | 一致 | 资料两列，多个人名按数据分行 |
| `phone-detail-tv-full` | 一致 | 真实数据带角色名，原型剧集示例没有 |
| `phone-detail-movie-files` | 一致 | |
| `tablet-detail-movie-files` | 一致 | |
| `phone-set-cache` | 有差别，保留 | 行高 58 dp（原型 61），沿用现有 `SettingsGroup` |
| `phone-set-cache-empty` | 未对照 | 手机上有不能删除的译文 |
| `phone-set-cache-delete` | 一致 | |
| `phone-set-cache-delete-run` | 一致 | 带“删除前会先停止翻译”的说明 |
| `tablet-set-cache` | 修后一致 | 汇总行位置和字号改齐；卡片高约 8 dp、行高 58 dp（原型 61）、删除按钮 91×38 dp（原型 80×40），沿用现有控件 |
| `phone-sub-none-file` | 一致 | |
| `phone-sub-none-file-land` | 有差别，保留 | 原型片名下有“单独打开的文件”一行（设计文档没有要求）；翻译按钮禁用时不带圆点，按钮上方多一条句子条的空位，倍速写“1×”（原型“1.0×”），都是现有播放页的写法 |
| `phone-track-menu-file` | 一致 | |
| `phone-track-menu-file-land` | 有差别，保留 | 外框 598×142 dp（原型 598×145），“添加字幕文件”一行高约 6 dp，沿用现有菜单 |
| `phone-recent-repick` | 有差别，保留 | 对话框宽 379 dp（原型 371），沿用现有共享对话框 |

平板同步按钮的图标在文字后面，是改动前就有的写法。
