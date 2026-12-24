# 安卓路线图：需求覆盖与风险

用途：安卓首发版各条需求由哪个里程碑实现、主要风险与预案；任务和验收见 [roadmap-android.md](roadmap-android.md)，不记录进度（见 [status.md](../status.md)）。
更新：2026-12-24，v1.0（从 roadmap-android.md 拆出；加 TRN-25，改写后台运行的预案）。

## 1. 需求覆盖

| 需求 | 里程碑 |
| --- | --- |
| PLY-01、PLY-02、PLY-04、PLY-05、PLY-09～PLY-11，SRC-01，AND-04 | A1（PLY-01、PLY-02、PLY-04、PLY-09 的技术结论在 A0） |
| PLY-06、PLY-07，SUB-01、SUB-03、SUB-04、SUB-08～SUB-10，DIC-01～DIC-05，NFR-03，AND-02、AND-03、AND-09 | A2（AND-03 的横竖切换在 A1） |
| SUB-02、SUB-07，DIC-07，TRN-01～TRN-11、TRN-13、TRN-14、TRN-16～TRN-25，AND-05 | A3（TRN-02 的密钥存储在 A1；TRN-22 的“删除译文时一起删除记录”在 A5） |
| AND-07 | A1（播放）、A3（翻译） |
| LIB-01～LIB-04，AND-06 | A4 |
| TRN-15 | A5 |
| AND-01 | 每个界面任务都遵守，A6 走完整流程 |
| AND-08，C-01、C-04 | A6（A0 选定的组件当时就要核对许可证） |
| NFR-01、NFR-04、NFR-07、SUB-05、LIB-05 | 全程：由共享项目保证，安卓宿主不重复实现 |
| NFR-02、NFR-06 | NFR-02 在 A1 实测并记录；NFR-06 每个界面任务都遵守 |

首发不做：WebDAV（SRC-02）、电视版，以及 Windows 版也没有做的 TRN-12、SUB-06、DIC-06、SYN-01。PLY-03、PLY-08、INP-02、INP-03、INP-05、SRC-03 不适用；INP-01、INP-04 由 AND-01 代替，NFR-05、NFR-08、NFR-09 由 AND-08 代替。理由见 [requirements-android.md](../requirements/requirements-android.md) 第 2、3 节。

## 2. 主要风险与预案

| 风险 | 预案 |
| --- | --- |
| 边播边读字幕的闪退查不出原因，或 Media3 也会出现 | 播放中暂不读取，改为打开前先读完并显示进度；这会违反 AND-09，要和用户确认后再改需求 |
| 系统解不了 DTS 或 TrueHD | 按 [architecture-android.md](../architecture/architecture-android.md) 第 4.2 节，先评估 FFmpeg 音频扩展，再考虑 libmpv 后备；都不行时在音轨菜单里写明不支持 |
| 无线网络下读完一集字幕要几分钟，开始翻译前等太久 | A0 先实测。太慢时优化共享的读取器，或改用媒体服务器的字幕接口；改用接口时要保证和 Windows 版得到相同的字幕内容。A0 实测有索引的文件不需要优化；没有索引的文件在 a2/subtitle-load 实测 |
| libass 在安卓上仍接不进去 | 首发不做 ASS 原样模式（用户已确认），ASS 轨按学习模式显示和查词 |
| 小米系统限制后台运行，锁屏后翻译被中断 | A3 的第一个任务先在两台设备上试；仍被中断时先告诉用户结果，再决定加第二种后台方案，还是在“翻译”页说明怎样放开省电限制。已完成的批次保留，由用户点“继续翻译”，不自动继续 |
| 本机文件只能按 URI 读取，改共享代码影响 Windows 版 | 放在 A4 单独一个任务，先写方案；Windows 的路径用法保持不变，用现有测试把关 |
| 两端的发布放在同一个仓库，互相影响更新检查 | A6 用测试 tag 实测两端的更新检查，通过后才发正式版 |
