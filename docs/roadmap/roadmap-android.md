# 开发路线图：安卓

用途：安卓首发版里程碑 A0～A6 的任务、验收标准、需求覆盖、风险与预案；里程碑总表和开发流程见 [roadmap.md](roadmap.md)，需求见 [requirements-android.md](../requirements/requirements-android.md)，界面见 [product-design-android.md](../product-design/product-design-android.md)，技术方案见 [architecture-android.md](../architecture/architecture-android.md)，不记录进度（见 [status.md](../status.md)）。
更新：2026-12-16，v1.0（首发版拆为 7 个里程碑）。

## 1. 任务

“验收”是该任务合并前必须满足的条件。除特别说明外，界面和播放的验收都在红米 K70 和小米平板 5 上各做一遍。

几条排序的理由：

- 两个可能推翻方案的问题（边播边读字幕的闪退、DTS 和 TrueHD 能否出声）放在 A0，查清后才往上做功能。
- 先接服务器再做本机文件：服务器走 HTTP，试做已经跑通；本机文件要改共享的扫描和字幕读取代码，会牵动 Windows 版，放到主流程稳定之后。
- 竖屏字幕列表和横屏字幕一起在 A2 做，两种布局共用同一份字幕状态，分开做要返工。

设置页每个里程碑只加自己用到的项，A5 补齐其余。

### A0 骨架与技术定案

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a0/app-skeleton | 新建 `source/CineGloss.App.Android`，引用三个共享项目；依赖注入组装、主线程调度和计时器、数据目录、日志、空白首页（[architecture-android.md](../architecture/architecture-android.md) 第 2、3 节）。试做代码只作参考，不合并 | 两台设备能安装、启动；依赖方向测试覆盖新项目；没装 `android` 工作负载的电脑上，Windows 端照常构建和测试 |
| a0/ci | CI 加一个单独的任务，构建安卓应用并保存调试安装包 | PR 上两端都是绿灯；安卓任务失败时 Windows 任务照常给出结果 |
| a0/subtitle-read | 用 Media3 复现边播边读内封字幕，再用 libmpv 对照，查明闪退原因（第 6.1 节）；在无线网络下实测读完一集字幕的耗时 | Media3 播放时经 HTTP 完整读取字幕，每台连续 20 次不闪退；原因写进架构文档，查不出时写明复现条件和绕开的做法；记录两台设备的耗时，并决定是否优化共享的读取器 |
| a0/audio-formats | 用 AC3、E-AC3、DTS、DTS-HD MA、TrueHD 样片测 Media3 能否出声，按第 4.2 节的表定下播放内核 | 每种格式在每台设备上都有“能出声 / 不能出声”的结果；第 4.2 节改写成结论 |
| a0/hdr-ass | 用明亮的 HDR 片源和系统播放器对照观感；测 Media3 显示 ASS 的还原程度，定原样模式怎么做（SUB-04） | 用户确认 HDR 观感；ASS 样片的位置、颜色、字体与 Windows 版对照，结论写进第 6 节 |

A0 收尾时，[architecture-android.md](../architecture/architecture-android.md) 第 9 节前两项不再待定。如果 Media3 行不通，先停下来和用户定后备方案，不进入 A1。

### A1 连接服务器与播放

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a1/server-connect | 密钥存储；连接媒体服务器的三步流程、服务器列表、选择媒体库、断开、登录失效（UX-AND-06、[product-design-sources.md](../product-design/product-design-sources.md) 第 1 节）；允许 HTTP 地址 | 连上一台 Jellyfin 和一台 Emby；凭证在设置文件、数据库、日志里都搜不到（TRN-02） |
| a1/library-basic | 手机底部导航和平板顶部导航的骨架、返回规则、海报墙、详情页（能选集播放）、离线标记（UX-AND-01～UX-AND-05 的基本部分、UX-SRC-18、UX-SRC-19） | 能浏览服务器上的电影和按季分组的剧集；关掉服务器后有离线提示，不闪退 |
| a1/playback-engine | 用 Media3 实现 `IPlaybackEngine`：认证头、跳转、倍速、音轨选择、断网重连（第 4.3 节、UX-SRC-22） | 播放两台服务器上的 4K HDR 影片；自动选中英语音轨而不是配音；PLY-04、PLY-05 |
| a1/player-page | 全屏和画面比例；横屏控制栏、竖屏上半部分；横竖切换时不重建播放器（第 5 节、UX-AND-12～UX-AND-14） | AND-03 中连续切换 5 次的部分；21:9 和 4:3 片源不拉伸、不被系统栏遮挡 |
| a1/pause-rules | 锁屏、切走、来电、耳机断开时暂停；播放时不熄屏；断点续播、观看历史、把进度写回服务器（UX-AND-36、PLY-10、PLY-11、UX-SRC-24） | AND-04；K70 连续解锁 5 次不闪黑、不重新加载 |
| a1/screen-gestures | 显示和隐藏控制栏、双击中间、左右滑调进度、上下滑调亮度和音量、按住 2 倍速（UX-AND-23、UX-AND-25～UX-AND-29） | 手势判定规则有测试；用户在两台设备上确认手感，不和系统返回手势冲突 |
| a1/mobile-data | 用移动数据播放前询问（UX-AND-11） | AND-07 的播放部分 |

### A2 字幕与查词

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a2/subtitle-load | 打开视频后边播边读字幕，显示进度；自动选轨、字幕轨菜单、中文字幕轨只显示、字幕缓存（UX-AND-20、SUB-01、SUB-08） | AND-09；同一视频第二次打开直接用缓存 |
| a2/subtitle-view | 横屏字幕叠层、三种显示模式并记住选择、字号、控制栏出现时上移、ASS 原样模式（UX-AND-19、SUB-03、SUB-04） | SUB-03；显示模式切换即时生效；字幕和控制栏不互相遮挡 |
| a2/portrait-list | 竖屏字幕列表、自动滚动和“回到当前句”、竖屏画面上的字幕开关、句子条（UX-AND-15、UX-AND-16、UX-AND-30、SUB-10） | AND-03 全部；滚动列表后不被自动滚动拉走；点任意一句跳到该句 |
| a2/cue-navigation | 上一句、下一句、双击左右两侧和它的设置、单句循环（UX-AND-24、PLY-06、PLY-07） | 跳转后位置等于该句开始时间 |
| a2/side-panel | 横屏右侧面板和“字幕”标签页（UX-AND-17） | 打开面板时画面缩到左边，播放不中断 |
| a2/lookup | 词典随包和首次启动复制（第 7 节）；点词判定、释义卡、自动暂停、考研和六级下划线（UX-AND-21、UX-AND-31～UX-AND-33、DIC-01～DIC-05） | AND-02；点词判定有测试；断网时能查；NFR-03 |

译文相关的位置在 A2 先统一显示“未翻译”，译文、模糊遮挡和本句释义在 A3 接入。

### A3 翻译

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a3/ai-settings | 设置“AI 翻译”组：接口、Key、模型、思考强度、批次、测试连接、剧集背景联网搜索开关 | TRN-01；Key 在设置文件、数据库、日志里都搜不到，也不进系统备份（TRN-02） |
| a3/translation-display | 双语和只显示译文；模糊遮挡和按需显示；手动暂停时自动显示译文；释义卡里的本句释义（UX-AND-22、UX-AND-34、UX-AND-35、SUB-02、SUB-07、DIC-07） | 点模糊译文变清楚，换句后恢复；横屏和竖屏一致 |
| a3/translate-panel | 横屏和竖屏的“翻译”页：开始、停止、继续、重新翻译、字幕轨、参考译文、批次列表、“请求与回复”、导出（UX-AND-18、UX-TRN-01～UX-TRN-20） | TRN-09、TRN-13、TRN-14、TRN-16、TRN-22～TRN-24 |
| a3/background-translation | 后台继续翻译、通知和停止按钮、通知权限、只在 Wi-Fi 下翻译、浏览页的任务标记（UX-AND-37～UX-AND-39） | AND-05 在两台设备上锁屏 10 分钟通过；AND-07 的翻译部分；从最近任务里划掉后不再发请求 |

A3 收尾时，用户在手机上完整翻译一集并看完一段，检查整条流程和耗电。翻译规则已由共享代码的测试覆盖，不在安卓上重复测。

### A4 本机文件

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a4/local-source | 定下本机文件怎么读取：共享代码现在按路径扫描、打开和找外挂字幕，安卓只能拿到 URI。给共享代码加与平台无关的入口，Windows 的行为不变；先写方案进架构文档再改 | 从 URI 播放、跳转、读取内封字幕都正常；Windows 端相关测试全部通过，用本地文件走一遍主流程 |
| a4/folders | 添加文件夹、扫描、增量更新、外挂字幕、和服务器影片合并、失去权限后的提示（UX-AND-08、UX-AND-09、LIB-01） | AND-06 的文件夹部分；收回权限后写“无法访问”，重新选择后恢复 |
| a4/open-file | 首次使用的三张卡片、单独打开文件、手动添加字幕文件（UX-AND-07、UX-AND-10、LIB-04） | AND-06 的单个文件部分；重启手机后能从最近观看继续播放 |
| a4/frames-tmdb | 用系统接口截帧和读取技术信息；TMDB Key、资料和重新匹配（LIB-02、LIB-03） | 不填 TMDB Key 时没有请求，海报用截帧；HDR 片源的截帧不发灰 |

### A5 浏览与设置补齐

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a5/home-detail | 首页大图和三行内容；手机单列详情页的其余部分：演员、文件和来源、剧集列表（UX-AND-04、UX-AND-05） | 手机和平板截图与产品设计一致 |
| a5/search-recent | 搜索、最近观看的删除和清空、扫描标记和它的浮层 | 按片名和文件名都能搜到；PLY-10 |
| a5/tablet | 平板浏览页的横竖屏布局、顶部导航（UX-AND-02） | 平板 5 横竖切换时停留在原来的位置 |
| a5/settings | 余下的设置项：播放、字幕、查词、缓存管理、关于和许可证、减少动画（产品设计第 7 节、TRN-15） | 每一项改动后生效，重启后保留 |

### A6 发布

| 任务 | 内容 | 验收 |
| --- | --- | --- |
| a6/release-pipeline | 签名、安装包、随包许可文件、安卓专用的 tag 和发布流程；安装包减小体积；更新日志。规则写进 [architecture-release.md](../architecture/architecture-release.md) | 推测试 tag 生成预发布；签名密钥不进仓库和日志；Windows 旧版检查更新、README 的“最新版本”和下载链接都仍指向 Windows 版 |
| a6/update-check | 启动后检查新版本并提示，由用户下载安装（AND-08） | 从上一个测试版覆盖安装，设置、译文、观看记录都在；安卓版不把 Windows 的发布当成新版本 |
| a6/v1-release | 逐条验收 AND-01～AND-09、用户检查、README 加安卓版说明、发布 | 所有“必须”项有结果；发布按 [roadmap.md](roadmap.md) 2.6 节确认 |

## 2. 需求覆盖

| 需求 | 里程碑 |
| --- | --- |
| PLY-01、PLY-02、PLY-04、PLY-05、PLY-09～PLY-11，SRC-01，AND-04 | A1（PLY-01、PLY-02、PLY-04、PLY-09 的技术结论在 A0） |
| PLY-06、PLY-07，SUB-01、SUB-03、SUB-04、SUB-08～SUB-10，DIC-01～DIC-05，NFR-03，AND-02、AND-03、AND-09 | A2（AND-03 的横竖切换在 A1） |
| SUB-02、SUB-07，DIC-07，TRN-01～TRN-11、TRN-13、TRN-14、TRN-16～TRN-24，AND-05 | A3（TRN-02 的密钥存储在 A1） |
| AND-07 | A1（播放）、A3（翻译） |
| LIB-01～LIB-04，AND-06 | A4 |
| TRN-15 | A5 |
| AND-01 | 每个界面任务都遵守，A6 走完整流程 |
| AND-08，C-01、C-04 | A6（A0 选定的组件当时就要核对许可证） |
| NFR-01、NFR-04、NFR-07、SUB-05、LIB-05 | 全程：由共享项目保证，安卓宿主不重复实现 |
| NFR-02、NFR-06 | NFR-02 在 A1 实测并记录；NFR-06 每个界面任务都遵守 |

首发不做：WebDAV（SRC-02）、电视版，以及 Windows 版也没有做的 TRN-12、SUB-06、DIC-06、SYN-01。PLY-03、PLY-08、INP-02、INP-03、INP-05、SRC-03 不适用；INP-01、INP-04 由 AND-01 代替，NFR-05、NFR-08、NFR-09 由 AND-08 代替。理由见 [requirements-android.md](../requirements/requirements-android.md) 第 2、3 节。

## 3. 主要风险与预案

| 风险 | 预案 |
| --- | --- |
| 边播边读字幕的闪退查不出原因，或 Media3 也会出现 | 播放中暂不读取，改为打开前先读完并显示进度；这会违反 AND-09，要和用户确认后再改需求 |
| 系统解不了 DTS 或 TrueHD | 按 [architecture-android.md](../architecture/architecture-android.md) 第 4.2 节，先评估 FFmpeg 音频扩展，再考虑 libmpv 后备；都不行时在音轨菜单里写明不支持 |
| 无线网络下读完一集字幕要几分钟，开始翻译前等太久 | A0 先实测。太慢时优化共享的读取器，或改用媒体服务器的字幕接口；改用接口时要保证和 Windows 版得到相同的字幕内容 |
| 小米系统限制后台运行，锁屏后翻译被中断 | A3 开头先在两台设备上试；仍被中断时保留已完成的批次，回到应用后自动继续，并在“翻译”页说明怎样允许后台运行 |
| 本机文件只能按 URI 读取，改共享代码影响 Windows 版 | 放在 A4 单独一个任务，先写方案；Windows 的路径用法保持不变，用现有测试把关 |
| 两端的发布放在同一个仓库，互相影响更新检查 | A6 用测试 tag 实测两端的更新检查，通过后才发正式版 |
