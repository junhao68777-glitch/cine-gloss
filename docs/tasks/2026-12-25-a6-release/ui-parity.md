# A6 界面对照

用途：将 A6 的真机截图与 `Export-PrototypeShots.ps1` 导出的原型参考图逐项对照，允许差 1.5 dp。
更新：2026-12-25。

参考尺寸：手机 411 × 914 dp，平板 711 × 1138 dp（横屏互换）。平板截图按 2.25 换算成 dp，手机按 3.5。

| 参考图 | 结论 | 说明 |
| --- | --- | --- |
| `tablet-home-update` | 一致 | 左右边距 40，高 52，按钮 80 × 36，右侧 ×；向上滚动时横幅跟着走 |
| `tablet-lib-update-land` | 一致 | 横幅与参考图同样位于标题上方；横幅下沿到标题中线相差不超过 1.5 |
| `tablet-recent-update` | 一致 | 横幅下沿到标题中线 45，与参考图相同 |
| `tablet-set-about-update` | 一致 | 按钮 92 × 38；版本号写“开发版”、图标是软件图标，参考图是示意内容 |
| `phone-home-update` | 一致 | 边距 20，高 52，按钮 80 × 36；整体下移 9 是状态栏高度不同 |
| `phone-lib-update` | 一致 | 横幅下沿到标题中线 38，参考图 39 |
| `phone-lib-expired` | 一致 | 按界面控件坐标核对：位置和尺寸与新版本提示条相同 |
| `phone-recent-update` | 一致 | 横幅下沿到标题中线相差不超过 1.5 |
| `phone-set-about-{update,checking,latest,failed}` | 一致 | 按钮 92 × 38；页面底部多一行 TMDB 声明（原有） |

本次没有需要修改的差异。
