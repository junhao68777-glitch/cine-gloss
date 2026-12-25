# A4b 界面对照

用途：对照原型 `docs/product-design/prototypes/android.html`（手机 411×914 dp，平板 711×1138 dp）与两台设备实机截图，记录差异与修复。
更新：2026-12-25。

| 画面 | 对应原型 | 实机结论 | 差异与修复 |
| --- | --- | --- | --- |
| 手机设置 → 媒体库“影视资料” | `phone-set-lib` | 通过 | 标题、说明、蓝底“填写”按钮、绿点“已配置”、灰色“测试”按钮、底部 TMDB 归属小字均与原型一致 |
| 平板设置 → 媒体库“影视资料” | `tablet-set-lib` | 通过 | 分栏与“影视资料”卡片行高、按钮与文案均与原型一致；测试成功显示绿色“可用”，失败显示黄色“无法连接 TMDB” |
| 手机 TMDB API Key 输入框 | `phone-set-tmdb-key` | 受系统限制未截图 | 弹窗打开时受小米安全键盘 `FLAG_SECURE` 保护，截屏被系统置黑（仅见密码管理浮条）；复用已验证的 `InputDialog` |
| 手机重新匹配（无 Key） | `phone-match-nokey` | 通过（修复 1 轮） | 首轮截图发现顶部状态栏透出背后详情页画面；在 `PageHost.PlaceContent` 为 `overlay` 铺满背景色并在 `OverlayPanel` 移除重复背景色后复核通过 |
| 平板重新匹配（无 Key / 有结果） | `tablet-match` | 通过（修复 1 轮） | 520 dp 居中圆角 22 dp 对话框、标题与右上关闭按钮、输入框、候选行 46×69 圆角 8 dp 缩略图与原型一致；修复顶部状态栏遮罩与 `Fake-Tmdb.cs` 占位 JPEG 缺少 `FF D9` 后，复核遮罩均匀且缩略图正常渲染 |
| 手机详情页按钮行 | `phone-detail-movie` | 通过 | `1080p` `AAC 2.0` `英文字幕 2 条` 规格标签、“从头播放”“未翻译”“手动匹配资料”并排对齐；仅服务器影片无重新匹配按钮且显示来源说明 |
| 手机连接服务器第 1 步 | `phone-connect-1` | 通过 | 迁移到 `OverlayPanel` 后标题栏、进度条、输入框、底部“取消 / 下一步”按钮位置尺寸未变 |
| 平板连接服务器第 2 步 | `tablet-connect-1` | 通过 | `OverlayPanel` 居中对话框尺寸、进度条、输入框与按钮正常 |
| 手机关于页数据源说明 | `phone-set-about` | 通过 | 底部正常显示 `影视资料来自 TMDB；本产品与 TMDB 无隶属关系` |
| A4a 遗留横屏与重新选择弹窗 | `phone-sub-none-file-land`、`phone-track-menu-file-land`、`tablet-track-menu-file`、`phone-recent-repick`、`tablet-recent-repick` | 未截图 | 本轮未进入文件管理器“打开方式”与重新选择流程，留待后续补截 |

## 发现的已有问题（建议，不在 A4b 改动范围）

- 存在“登录已失效”横幅时，手机与平板的 `PosterWallPage` 顶部标题和筛选条会与 `expiredBanner` 重叠（A1/A4a 已有布局现象，建议单独任务调整 `PosterWallPage` 顶部偏移）。
