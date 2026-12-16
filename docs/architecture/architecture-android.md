# 架构：安卓

用途：安卓版（S3）的技术路线、复用边界、播放内核、播放页生命周期、字幕叠层、打包和测试方法；各模块共用的规则见 [architecture.md](architecture.md) 和各专题文档，这里只写安卓不同的部分。不写需求理由（见 [requirements-android.md](../requirements/requirements-android.md)）和界面交互（见 [product-design-android.md](../product-design/product-design-android.md)），不记录进度（见 [status.md](../status.md)）。
更新：2026-12-16，v1.1（手势、竖屏布局和锁屏行为已由产品设计定下；v1.0 按试做结果定路线 A，播放内核先按 Media3 做，音轨测试后定案）。

本文全部为目标规则，尚未实现。依据是两台真机上的[试做记录](../tasks/2026-12-14-android-spike/record.md)（红米 K70、小米平板 5），试做代码不合并。

## 1. 路线

**C# / .NET for Android + 安卓原生控件**，复用 Core、Infrastructure、Presentation。用户于 2026-12-16 确认。

| 路线 | 结论 | 理由 |
| --- | --- | --- |
| .NET for Android + 原生控件 | 采用 | 三个共享项目在两台设备上一行未改就能运行，英文字幕的 `source_hash` 与 Windows 一致；字幕叠层不增加掉帧；翻译、查词、字幕规则只维护一份 |
| Kotlin + Compose 重写 | 不采用 | 核心代码和测试要重写，以后每次改规则两端各改一遍、各验收一遍 |
| Avalonia / MAUI 共用界面 | 不采用 | 原生视频视图会盖住上层控件，而字幕叠在画面上是核心 |
| Kotlin 界面 + C# 核心编成库 | 不采用 | 不是成熟做法 |

## 2. 技术栈

| 项 | 选型 |
| --- | --- |
| 运行时 | .NET 10，`net10.0-android`，只打 `arm64-v8a` |
| 系统 | 最低 Android 13（API 33） |
| 界面 | 安卓原生控件（Activity + View），不用 Compose、MAUI |
| 视频画面 | `SurfaceView` |
| 播放内核 | 先按 Media3 ExoPlayer 做，NuGet 绑定包 `Xamarin.AndroidX.Media3.ExoPlayer`（试做用 1.11.1）；定案条件见第 4 节 |
| 数据库、网络、词典 | 与 Windows 相同，直接用 Infrastructure |
| 密钥 | `ISecretStore` 的安卓实现，用 Android Keystore |
| 分发 | GitHub Release 发 APK，自行安装，不上商店 |
| 构建工具 | `android` 工作负载、Android SDK、Microsoft OpenJDK 21 |

先做手机和平板，以后做电视（遥控器焦点、功放直通到时再定）。

## 3. 项目结构

```text
source/
  CineGloss.App.Android/       net10.0-android；Activity、View、Media3 适配、触屏输入、Keystore、依赖注入组装
```

```text
App.Android → Presentation   → Core
App.Android → Infrastructure → Core
```

- 与 App.Windows 平级，两个宿主互不引用。
- 安卓专用代码只放在 App.Android；共享项目不引用任何安卓 API，也不为安卓加条件编译。确实要扩展共享接口时，加平台无关的成员，并跑 Windows 的相关测试。
- 安卓宿主要自己实现：页面、`IPlaybackEngine`（Media3 适配）、触屏输入、`ISecretStore`、`IUiDispatcher` 和 `ITimer`（切到安卓主线程）、数据根目录。
- 数据放应用私有目录，内部结构沿用 [architecture.md](architecture.md) 第 4 节；每台设备各翻各的，不同步翻译缓存。

## 4. 播放内核

### 4.1 试做结果

| 项 | Media3 | libmpv `embed` | libmpv `gpu-next` |
| --- | --- | --- | --- |
| 4K HEVC 连续播放 5 分钟 | 两台掉帧计数 0 | 两台进度正常，拿不到掉帧计数 | 两台掉帧计数 0 |
| HDR | 选中杜比视界轨；两台视频层均为 PQ | 两台视频层均为 PQ | 两台报告输出伽马 `bt.1886`，即转成 SDR |
| E-AC3 5.1 | 用系统的杜比解码器 | FFmpeg 解码为双声道 | 同左 |
| ASS 样式 | 未测 | 不显示 | libass 显示，字形和字距与 Windows 有差异 |
| 随包大小 | 已含在约 2.8 MB 的 dex 里 | 约 14.5 MB 动态库 | 同左 |

libmpv 在安卓上的两种输出不能同时做到 HDR 和 ASS 样式。Media3 兼顾 HDR、系统硬解和包体积，所以优先。

### 4.2 定案条件

Media3 默认只用系统解码器。试做只测了 E-AC3，DTS、DTS-HD、TrueHD 能否出声未知。定案前在两台设备上各测一遍，再按结果选：

| 结果 | 做法 |
| --- | --- |
| 系统能解 | 只用 Media3 |
| 系统不能解 | 先评估 Media3 的 FFmpeg 音频扩展：支持 DTS（`dca`）和 TrueHD，但不在 Maven 上发布，要自行编译并自写绑定，许可证按 C-01 的要求选 LGPL 配置 |
| 扩展行不通 | libmpv 作后备内核，只在音轨无法解码时使用 |

libmpv 若随包发布，必须使用 LGPL 构建（C-01）；试做用的 mpv-android 动态库是 GPL 构建，不能分发。

### 4.3 适配规则

- 用 `IPlaybackEngine` 包住 ExoPlayer，ViewModel 不接触 Media3 类型。
- ExoPlayer 只能在创建它的线程上访问，统一用主线程；其他线程的调用经 `IUiDispatcher` 转过去。
- 服务器影片用 `DefaultHttpDataSource`，认证信息取 `IVideoSource.HttpHeaders` 放进请求头，不放进 URL。
- 释放播放器前先移除监听器。试做中没有移除，重新打开视频时回调到已释放的对象而闪退。
- 片源默认音轨可能是国语配音，必须按 PLY 的选轨规则显式选轨，不依赖 Media3 的默认选择。

## 5. 播放页

- **全屏**：播放页使用无标题栏主题，隐藏系统栏。Android 15 起内容默认延伸到系统栏下面，试做应用保留了标题栏，K70 横屏时画面顶部和置顶字幕被它盖住。
- **画面比例**：`SurfaceView` 的大小由视频宽高比和容器算出，居中留黑边。直接铺满时，Media3 和 libmpv `embed` 会把画面拉伸到屏幕比例。
- **播放器不跟着页面销毁**：播放器由比 Activity 活得久的对象持有；播放页自行处理方向和屏幕尺寸变化，不让系统重建页面。试做中日志显示 K70 解锁时页面重建、视频重新打开，解锁后的短闪很可能由此而来，按本条实现后复测。
- **画面交接**：`Surface` 销毁的回调返回前，播放器必须已经放开它；重新创建后再接上，位置不变。若用 libmpv，顺序是 `vo=null`、`force-window=no`、`wid=0`，最后删除 JNI 全局引用。
- 锁屏、切到后台、来电和耳机断开时暂停（AND-04）；试做没有处理，锁屏后会继续出声。

## 6. 字幕与查词

- 学习模式的字幕由叠在 `SurfaceView` 上方的原生 `TextView` 绘制，数据来自共享的字幕读取器，不用播放内核的字幕输出。英文在上，译文在下。
- 点词：用 `Layout` 的行和字符位置换算出点中的字符，再对应到 `CueText.Segment` 的单词段；释义卡内容来自 `ILexicon`。
- 模糊译文用 `RenderEffect`，点按后显示，换句后恢复。
- 手势和点词的判定规则见 [product-design-android.md](../product-design/product-design-android.md) 第 4、5 节。手势识别放在 App.Android，识别结果转成共享的播放和查词命令。
- ASS 样式：Media3 官方列出支持 SSA/ASS，特效还原程度未测。原样模式怎么显示 ASS，与内核一起定。

### 6.1 先要解决的问题

- **边播边读字幕时闪退**：平板 5 上一边播放（libmpv `embed`）一边经 HTTP 读内封字幕时，主线程被 .NET 运行时中止，信息为 `Cannot transition thread … from RUNNING with DONE_BLOCKING`。只出现过一次，原因未知；试做改为播放前读完来绕开。正式版必须能边播边读，所以 A0 先用 Media3 和 libmpv 分别尝试复现，查明原因后再往上做功能。
- **字幕读取慢**：经 USB 转发从 8.6 GB 的文件读中英两条轨，平板 5 用了 145 秒，K70 用了 111 秒。读取代码与 Windows 相同，要读遍分散在整个文件里的字幕块。无线网络下的耗时要实测，再决定是否优化共享的读取器。

## 7. 打包

- `dict.db` 约 52.6 MB，占试做 APK（75 MB）的大部分。SQLite 不能直接打开 APK 里的文件，首次启动时复制到应用私有目录，版本变化时替换，所以安装后占两份空间。能否压缩后随包，开发时再定。
- 签名密钥由用户保管，不入库；更新时签名必须一致，否则无法覆盖安装。
- 家用服务器多为 HTTP 地址，需要允许明文 HTTP。
- 应用内更新、CI 构建和随包许可文件在发布里程碑里定，写进 [architecture-release.md](architecture-release.md)。

## 8. 测试

- 共享项目的规则继续由现有测试覆盖，不为安卓重复写。
- 安卓宿主在红米 K70 和小米平板 5 上按清单验证，两台的系统版本、屏幕类型和宽高比不同，播放页改动两台都要测。
- 设备经 USB 用 `adb reverse` 访问电脑上的 Jellyfin，不需要局域网，也不改防火墙。
- 小米系统默认不允许 `adb` 注入点按，自动检查由应用内的调试入口触发；调试入口不进正式版。
- HDR 观感用明亮的 HDR 片源与系统播放器对比；试做用的片段太暗，不适合判断。

## 9. 待定

| 项 | 什么时候定 |
| --- | --- |
| Media3 能否覆盖 DTS、TrueHD（第 4.2 节） | A0（[roadmap-android.md](../roadmap/roadmap-android.md)） |
| 边播边读字幕的闪退原因（第 6.1 节） | A0 |
| 本机文件怎么读取（AND-06：系统文件选择器返回的是 URI，不是路径；共享的扫描和字幕读取器按路径工作）、后台翻译怎么保活（AND-05） | 本机文件在 A4 开头，后台翻译在 A3 开头 |
| WebDAV（两端共用） | 单独立项 |
