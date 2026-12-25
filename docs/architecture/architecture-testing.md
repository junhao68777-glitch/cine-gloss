# 架构：测试策略

用途：各项目的自动测试、测试夹具和真机检查范围。模块边界见[架构总览](architecture.md)。
更新：2026-12-25（App.Android 补上 `cg_update`；此前App.Android 补上直接打开缓存设置的 `cg_page=settings-cache`；此前补上 `cg_probe`、`cg_tmdb` 和 `scripts/android/Fake-Tmdb.cs`；此前补上 `cg_local=release|age`、`Slow-Chat.cs` 的 `http401`/`http402` 模式以及 `cg_ai` 备份还原、`cg_translate=retryfailed|timelimit`、`cg_notify=reset`）。

| 项目 | 做法 |
| --- | --- |
| Core | 单元测试覆盖批次规划、校验、换行修复、重试与拆分、缓存身份、文件名识别、选轨评分、分词与短语匹配、光标吸附。模型响应用固定 JSON 夹具，经假 `IChatTransport` 返回，包括截断、缺 ID、乱序、429 等情形。另有一个测试检查[架构总览](architecture.md)第 2 节的项目依赖方向。 |
| Infrastructure | SQLite 用临时文件库测迁移和仓储。MKV、MP4 读取器用 `scripts/` 生成的合成样片，台词自写，符合 C-02。HTTP 客户端用假 `HttpMessageHandler`，夹具含不带 `Cues` 的副本。Header stripping 压缩用测试里构造的 EBML 块覆盖。`MpvPlaybackEngine` 用合成样片在 `vo=null`、`ao=null` 下做打开、时长、轨道、跳转、切轨和倍速的集成测试。 |
| Presentation | 用立即执行的 `IUiDispatcher` 和假 `ITimer` 测显示模式、单句译文、控制栏淡出、返回顺序、翻译主按钮状态、查词卡片内容。 |
| DictBuilder | 测音标转换与重音位置、英式拼写转美式、读取、合并和写库。全量词典的覆盖率和耗时用显式测试。 |
| Installer | 用假磁盘、假 Velopack 安装器和临时目录测位置规则、内嵌数据读取、暂存与恢复数据、移动旧数据。真实安装、重装、卸载由 `scripts/Test-InstallerScenarios.ps1` 验证。 |
| App.Windows | 用里程碑验收清单在真机检查播放、HDR 和手柄。验收清单放在 `docs/tasks/<日期>-m<N>-<名称>/acceptance.md`，见[路线图](../roadmap/roadmap.md)。 |
| App.Android | 独立构建任务生成 APK。真机自检验证主线程调度、计时、设置、SQLite、日志、运行时挂起模式、自动跳转/循环与自动点词（`cg_player=nav`、`cg_player=lookup`）；翻译集成测试使用 `scripts/android/Slow-Chat.cs` 假流式服务（支持运行时控制文件切换 `ok`/`http500`/`http401`/`http402` 和每批耗时）配合 `cg_ai=set|restore`（支持已有真实 Key 自动备份与恢复并清理测试指纹修订）、`cg_translate=start|retranslate|retryfailed|stop|stopall|status|timelimit`、`cg_notify=reset`、`cg_page=settings-media|settings-cache`（直接打开这两组设置）、`cg_local=release|age`（释放测试文件夹长期授权模拟权限收回、将上次扫描完成时间回拨 11 分钟）、`cg_probe=reset|export|resume`（仅操作 `CgA4b` 文件夹，重置探测、导出截帧与复读时间点）、`scripts/android/Fake-Tmdb.cs` 假 TMDB 服务（端口 8098，已知词返回测试数据、其他词返回 503 以免污染用户作品）配合 `cg_tmdb=set|restore`（自动备份/还原真实 Key 并重置 `[selftest]` 写入的资料与海报）、`cg_update=new|latest|fail|real`（换掉发布列表看新版本提示，`real` 换回真实接口）、`cg_check=privacy`（含 `TranslationSecrets.ApiKey`、`MetadataSecrets.TmdbKey`、`cinegloss-local://`、`content://` 隐私扫描）。播放和字幕的设备检查见[安卓架构](architecture-android.md)第 9 节。 |

自动测试使用夹具和替身，运行时无需 API Key（NFR-04）。
