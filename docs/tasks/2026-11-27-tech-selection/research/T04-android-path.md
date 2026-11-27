# T04 安卓扩展路线调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

推荐 Windows V1 把翻译、校验、缓存规则、查词、字幕模型和输入动作留在平台无关的 `net10.0` 库，让 Windows 与后续的 `.NET for Android` 宿主各自负责播放画面和系统能力。安卓立项时，推荐先用原生 `SurfaceView` 加同容器中的原生字幕与查词视图，优先以 libmpv 验证内嵌 ASS、解码和整轨提取，另用 Media3/ExoPlayer 验证 HDR 输出和远程来源。Android SDK 文档、社区项目和历史样例支持这些验证路线，实际选型取决于真机输出、媒体兼容性和分发条款。（推断） [S1][src-s1] [S2a][src-s2a] [S2b][src-s2b] [S5a][src-s5a] [S5b][src-s5b] [S8a][src-s8a] [S8b][src-s8b] [S9][src-s9] [S10][src-s10]

Windows ① render API 的交换链和 XAML 需要各自留在 Windows 宿主。Windows ② `wid` 的 HWND 及位图叠加也留在 Windows 宿主。安卓的 `wid` 虽然同名，传入的是 Java `android.view.Surface` 引用，原生视图层叠可用 Android 自己的布局与触控方式。共享 `Cue`、播放动作和时间轴即可支撑这两种 Windows 实现及未来安卓方案。（推断） [S5a][src-s5a] [S5b][src-s5b] [S8a][src-s8a] [S8b][src-s8b]

## 选项与取舍

### 播放内核与绑定

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| libmpv，随包分发锁版 `.so` | 保留较接近 Windows 的 libmpv C API、轨道属性及 FFmpeg/libass 功能。`mpv-android` 已提供 Android 应用、NDK 构建脚本、JNI 和 Surface 生命周期示例。 | 上游应用发 APK，README 明确不提供可直接引用的 AAR。需要维护 ABI、链接依赖、Android `Surface` 生命周期与许可清单。 | 优先验证 MKV/MP4、ASS 原样显示、双语字幕以及设备 HDR。整轨提取仍接独立 `ISubtitleSource`。（推断） [S1][src-s1] [S2a][src-s2a] [S2b][src-s2b] [S3][src-s3] [S5a][src-s5a] [S5b][src-s5b] [S9][src-s9] |
| Media3/ExoPlayer，通过现成 .NET Android Java 绑定 | `Xamarin.AndroidX.Media3.ExoPlayer` 有公开 NuGet 包。Media3 有 Android 文件与网络播放能力、`PlayerView` 和基于 `MediaCodec` 的 HDR 路径。 | 与 Windows 使用不同引擎，需另做 `IPlaybackSession` 适配。可播放的编解码组合由 Media3 和设备决定，SSA/ASS 格式受支持的文档条目不能证明与 libass 的字形、特效及附带字体一致。 | 对 HDR 输出、寻址与本地/远程 URI 有对照价值，仍须测目标音轨、原样 ASS、切轨及字幕整轨提取。（推断） [S8a][src-s8a] [S8b][src-s8b] [S9][src-s9] [S11][src-s11] [S12][src-s12] |

`mpv-android` 的 2026-09-17 发布页列出 `arm64-v8a` 等 APK 和所用 `mpv@0b7ed67`。构建脚本用 Meson 交叉编译、`--default-library shared`、`-Dlibmpv=true -Dcplayer=false`。它提供可复用的构建参考，安卓后续版可据此从已锁定源码和依赖构建已有包所需的 `.so`。另有 `media-kit/libmpv-android-video-build` 社区 Android 库构建候选，采用前应查目标版本、可获取的实际产物、ABI、构建开关、依赖和对应源码。（推断） [S1][src-s1] [S2a][src-s2a] [S2b][src-s2b] [S3][src-s3] [S4][src-s4]

`.NET for Android` 可用 `AndroidNativeLibrary` 按 ABI 打包原生共享库。可用 C# P/Invoke 调 `mpv_create`、`mpv_initialize`、`mpv_command`、`mpv_wait_event` 等通用入口，并为 Surface 与 Android 初始化做小型 JNI 桥接。`mpv-android` 源码负责把 Java VM 和 Android 应用上下文交给 FFmpeg，再建立 mpv 实例。可参考它让桥接层保有 Surface 全局引用，在视频输出释放之后清理引用，处理销毁、旋转、前后台恢复及错误退出。`BaseMPVView` 本身对 Surface 分离时可能竞态留有注释。推荐第一个样机只做 `arm64-v8a`，以 `mpv_client_api_version()`、实际加载的 `.so` 和解码日志确认 ABI 与功能，再扩其他架构。（推断） [S2a][src-s2a] [S2b][src-s2b] [S5a][src-s5a] [S5b][src-s5b] [S6a][src-s6a] [S6b][src-s6b] [S7a][src-s7a] [S7b][src-s7b] [S13][src-s13]

已有 C# 先例是 2023 年 Avalonia 社区的 `LibMpv-OpenGL` Android 样例。作者当时报告能跑基础播放，但切换应用会崩溃，跨平台样例在开始播放时也遇到崩溃。现行 `HanumanInstitute.LibMpv` 0.10.1 文档列出的实测平台是 Windows、Linux 和 macOS，NuGet 的 `net10.0-android` 为计算兼容项。这个证据支持把它作为 C API 包装参考，安卓生产可用性仍需单独验证。（推断） [S14a][src-s14a] [S14b][src-s14b] [S14c][src-s14c]

### Android 界面及触控

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| .NET for Android 原生 `View` | 在 `FrameLayout` 内使用 `SurfaceView`，把字幕、释义卡和控制层放在其上方的同级布局。Android 支持这种叠放，可接 `MotionEvent`，通过实际排版矩形完成单词命中。 | 需自行维护安卓页面、视图与播放生命周期。`SurfaceView` 的可见区域由布局决定，叠加透明视图有合成开销，布局后的变换可能使合成错位。 | 首选验证方式（推断）。Media3 原生 HDR 推荐 `SurfaceView`，libmpv 也可按 v0.42.0 文档试 `vo=mediacodec_embed` + `hwdec=mediacodec`，用原生视图画学习字幕和控件。此输出路径应另测 mpv 自带字幕与 OSD。另用 `vo=gpu --gpu-context=android` 做字幕与合成对照，实测亮度和降级。触控用局部点坐标与可点击区域。 [S5a][src-s5a] [S5b][src-s5b] [S8a][src-s8a] [S8b][src-s8b] [S9][src-s9] [S15a][src-s15a] [S15b][src-s15b] |
| .NET MAUI | Android handler 可承载原生 `View`。Toolkit `MediaElement` 默认用 ExoPlayer 和 `SurfaceView`，还可切换 `TextureView`。标准手势与页面组件可复用。 | libmpv 仍需专用 handler。HDR 依赖实际表面和设备，复杂裁剪和叠加需验证，Toolkit 文档有 Android 10/11 的 `Border` 遮住 `SurfaceView` 的实例。 | 若需要共享多端页面，才考虑 MAUI（推断）。将视频和交互字幕放在同一 Android handler 承载的原生容器里，可直接对接视图层叠与触点。需要 `TextureView` 才能完成的布局要接受可能的 HDR 降级。 [S8a][src-s8a] [S8b][src-s8b] [S9][src-s9] [S16a][src-s16a] [S16b][src-s16b] [S16c][src-s16c] |
| Avalonia | 可用 `NativeControlHost` 嵌安卓 `View`。有 Android `PlayerView` 的社区示例，Avalonia 提供触屏指针事件。 | 官方文档指出原生视图覆盖 Avalonia 渲染表面，遮挡上方的 Avalonia 控件。自建 OpenGL 纹理渲染会增加渲染与上下文管理成本，HDR 输出单独验证。 | 若后续要共享桌面和移动 UI，可把 `SurfaceView`、字幕和触控封装在同一安卓原生宿主内。需检查宿主内外的叠层、触摸命中与前后台恢复。（推断） [S17a][src-s17a] [S17b][src-s17b] [S18][src-s18] |

Android 官方推荐在支持的设备上以 `SurfaceView` 输出 HDR，`TextureView` 的 HDR 支持有限，Android 13 起其 HDR 播放可能转 SDR。Media3 可处理部分容器内的 HDR，但解码器、显示设备和片源配置必须匹配。mpv-android #874 提供了 `gpu-next`/Vulkan HDR 的设备个案，里面也有 tone mapping 和硬解限制的报告。安卓样机需以设备报告的 HDR 类型、解码配置和实际输出状态判定，Android 截图会把 HDR 映射成 SDR。触屏字幕使用布局后的字形或字符范围做命中，横竖屏、平板分栏和边缘返回手势都需要实际操作验证。（推断） [S8a][src-s8a] [S8b][src-s8b] [S9][src-s9] [S15a][src-s15a] [S15b][src-s15b] [S19][src-s19]

### 现在预留的模块边界（推断）

- `WatchLingo.Core` 目标 `net10.0`，供 Windows 应用和未来 `net10.0-android` 宿主引用。核心持有字幕 `Cue`、时间轴、缓存键与数据版本、翻译和查词流程，以及 `Point`、`Confirm`、`Back` 等动作。WinUI、Android UI、原生句柄、`SynchronizationContext` 和 P/Invoke 都由宿主提供或管理。核心测试用普通 .NET 替身跑，平台层负责 UI 线程调度。 [S20][src-s20]
- **媒体取得。** `IMediaSource.OpenAsync(MediaId, CancellationToken)` 在 V1 由本地文件提供者实现。用来源标识、显示信息、稳定身份和可读/可寻址能力描述媒体。让引擎和字幕读取器各取一个读句柄，不共享同一个有当前位置的流。句柄适配器负责提供受控的文件、流或 URI 和生命周期，平台解析器也负责权限、认证和暂存。Android 的 SAF `content://` URI 由 `ContentResolver` 打开并核对读取及持久授权。来源不可随机访问时，按能力返回等待、暂存或不支持，且要避免无条件复制整部 4K 视频。 [S21][src-s21]
- **播放与整轨字幕。** `IPlaybackSession` 暴露装载、播放、暂停、跳转、播放时钟和轨道状态。Windows 和 Android 在各自宿主附着原生表面。`ISubtitleSource` 按 T02 提供整轨枚举及 `Cue` 流，可以换平台提取工具而保持预翻译、字幕列表、查词及 OCR/ASR 的下游调用方式。Linux/Windows 的 ffmpeg 可执行文件不能直接作为 Android 的部署方案。Android 阶段根据原生封装、Media3 与自有解析能力另选字幕读取适配器。 [S1][src-s1] [S7a][src-s7a] [S7b][src-s7b] [S12][src-s12]
- **系统能力。** 通过依赖注入提供 `ISecretStore`、文件访问、缓存存储及 `IInputSource`。Android 密钥可由 Android Keystore 内密钥保护，用受保护存储保存用户凭据，业务层仅接所需密钥值。Windows 键鼠/WGI 和 Android 触控适配都生成同一套动作，视图负责坐标、焦点与命中计算。远程提供者和同步是独立的后续功能。 [S15a][src-s15a] [S15b][src-s15b] [S21][src-s21] [S22][src-s22]

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| NFR-01 | 部分（结构建议） | 核心用 `net10.0`。平台输入、原生播放表面、密钥和文件访问留给宿主，`Cue`、动作与业务流程可复用。 |
| NFR-07 | 部分（结构建议） | 播放和字幕消费同一来源契约。V1 只实现本地文件，后续加远程提供者。须在 Android 验证 URI、读取和 seek 能力。 |
| INP-04、S3 | 不涉及 V1 实现 | Android 版让触屏复用业务动作，其他设备上的视频由后续选定的来源提供。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| libmpv v0.42.0、Android 原生构建 | 默认 GPL-2.0-or-later。排除 GPL-only 代码可构建 LGPL-2.1-or-later 版本，最终还取决于 FFmpeg 等依赖及其编译开关。 | 按实际构建判断兼容性，满足对应源码、构建、声明和重新链接等适用条件后分发。`mpv-android` 应用代码的 MIT 条款与其 APK 内原生组件的条款分别审核。 | [S2a][src-s2a] [S2b][src-s2b] [S3][src-s3] [S23a][src-s23a] [S23b][src-s23b] |
| AndroidX Media3 | AndroidX Media3 上游 Apache-2.0。.NET Java 绑定的条款与所带的依赖也需按实际包看。 | 保留许可证及适用通知，可随开源项目使用。另按实际发布包核对编解码扩展。 | [S11][src-s11] [S24][src-s24] |
| .NET MAUI、Avalonia、HanumanInstitute.LibMpv | MIT，原生依赖另计。 | 可随开源项目使用并保留版权与条款。 | [S14a][src-s14a] [S14b][src-s14b] [S14c][src-s14c] [S25a][src-s25a] [S25b][src-s25b] |

## 待用户决定

1. 安卓立项时选择播放内核。推荐以 libmpv＋原生视图验证 ASS 和格式覆盖，以 Media3＋原生视图作为 HDR 与 URI 播放的对照。两套都测后决定正式内核，再评估是否有足够页面可共享，值得引入 MAUI 或 Avalonia。
2. 确定第一批安卓设备、目标 Android 版本、必须支持的 HDR 格式、是否要求 ASS 原样渲染，以及 S3 首个媒体来源。V1 只据现有需求预留接口。

## 未核实

- 本轮只查公开资料。尚未构建 APK、运行 `.so`、验证 C# 桥接，或测平板与手机。安卓立项后用真实 ARM64 设备覆盖冷启、后台恢复、旋转、Surface 销毁重建、音画同步、硬解退回和长时间播放；记录软件/硬件解码与设备实际 HDR 输出。
- 未确认社区 `media-kit` 构建的具体可锁定产物、依赖清单和许可组合。采用前对照发布资产、目标 ABI、构建日志和对应源码，确认第三方条款及适用的商店或 GitHub 分发要求。
- libmpv 不同 VO 路径的 HDR/ASS/双语叠加，Media3 对内嵌 ASS、字体和常用音轨的支持，以及 Android 原生视图与 MAUI/Avalonia 对叠加和触点的处理，都需目标片源和设备验证。S3 的真实来源、授权、seek 与缓存标识要等用户决定具体协议后验证。

## 来源

- **S1** [mpv-android README][src-s1]（访问 2026-11-27）。
- **S2** [mpv-android 2026-09-17 发行页][src-s2a]、[mpv.sh][src-s2b]（访问 2026-11-27）。
- **S3** [mpv-android 应用代码许可证][src-s3]（访问 2026-11-27）。
- **S4** [media-kit Android 库构建仓库][src-s4]（访问 2026-11-27）。
- **S5** [mpv v0.42.0 选项手册中的 Android `wid` 与 MediaCodec][src-s5a]、[C API][src-s5b]（访问 2026-11-27）。
- **S6** [mpv-android BaseMPVView][src-s6a]、[JNI 初始化][src-s6b]（访问 2026-11-27）。
- **S7** [Microsoft AndroidNativeLibrary 构建项][src-s7a]、[Android JNI 使用说明][src-s7b]（访问 2026-11-27）。
- **S8** [Android Media3 输出表面][src-s8a]、[Android SurfaceView 叠放行为][src-s8b]（访问 2026-11-27）。
- **S9** [Android HDR 播放指南][src-s9]（访问 2026-11-27）。
- **S10** [mpv-android 字幕、硬解和网络播放特性][src-s10]（访问 2026-11-27）。
- **S11** [Xamarin.AndroidX.Media3.ExoPlayer 1.11.1][src-s11]（访问 2026-11-27）。
- **S12** [Media3 格式和 HDR 支持][src-s12]（访问 2026-11-27）。
- **S13** [mpv-android 的 C/Java API 边界 MPVLib.kt][src-s13]（访问 2026-11-27）。
- **S14** [Avalonia 社区 Android 样例讨论][src-s14a]、[LibMpv-OpenGL 仓库][src-s14b]、[HanumanInstitute.LibMpv 0.10.1][src-s14c]（访问 2026-11-27）。
- **S15** [Android View 触摸与监听][src-s15a]、[Android 大屏自适应布局][src-s15b]（访问 2026-11-27）。
- **S16** [MAUI 自定义 handler][src-s16a]、[MAUI Toolkit MediaElement][src-s16b]、[MAUI 手势识别][src-s16c]（访问 2026-11-27）。
- **S17** [Avalonia 原生互操作及叠放限制][src-s17a]、[Avalonia 指针输入][src-s17b]（访问 2026-11-27）。
- **S18** [Avalonia Android 嵌入 ExoPlayer 的社区示例][src-s18]（访问 2026-11-27）。
- **S19** [mpv-android #874 原生 HDR 讨论][src-s19]（访问 2026-11-27）。
- **S20** [Microsoft .NET TFM 与平台限定 TFM][src-s20]（访问 2026-11-27）。
- **S21** [Android Storage Access Framework][src-s21]（访问 2026-11-27）。
- **S22** [Android Keystore][src-s22]（访问 2026-11-27）。
- **S23** [mpv v0.42.0 Copyright][src-s23a]、[Meson 选项][src-s23b]（访问 2026-11-27）。
- **S24** [AndroidX Media3 LICENSE][src-s24]（访问 2026-11-27）。
- **S25** [MAUI 包许可][src-s25a]、[Avalonia 许可证][src-s25b]（访问 2026-11-27）。
- 原项目 `E:/watch/docs/requirements.md` 第 3 节、S3、NFR-01、NFR-07 和 INP-04。

[src-s1]: https://github.com/mpv-android/mpv-android
[src-s2a]: https://github.com/mpv-android/mpv-android/releases/tag/2026-09-17
[src-s2b]: https://github.com/mpv-android/mpv-android/blob/master/buildscripts/scripts/mpv.sh
[src-s3]: https://github.com/mpv-android/mpv-android/blob/master/LICENSE
[src-s4]: https://github.com/media-kit/libmpv-android-video-build
[src-s5a]: https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst
[src-s5b]: https://github.com/mpv-player/mpv/blob/v0.42.0/include/mpv/client.h
[src-s6a]: https://github.com/mpv-android/mpv-android/blob/master/app/src/main/java/is/xyz/mpv/BaseMPVView.kt
[src-s6b]: https://github.com/mpv-android/mpv-android/blob/master/app/src/main/jni/main.cpp
[src-s7a]: https://learn.microsoft.com/en-us/dotnet/android/building-apps/build-items#androidnativelibrary
[src-s7b]: https://developer.android.com/ndk/guides/jni-tips
[src-s8a]: https://developer.android.com/media/media3/ui/surface
[src-s8b]: https://developer.android.com/reference/android/view/SurfaceView
[src-s9]: https://developer.android.com/media/grow/hdr-playback
[src-s10]: https://github.com/mpv-android/mpv-android#features
[src-s11]: https://www.nuget.org/packages/Xamarin.AndroidX.Media3.ExoPlayer/1.11.1
[src-s12]: https://developer.android.com/media/media3/exoplayer/supported-formats
[src-s13]: https://github.com/mpv-android/mpv-android/blob/master/app/src/main/java/is/xyz/mpv/MPVLib.kt
[src-s14a]: https://github.com/AvaloniaUI/Avalonia/discussions/11847
[src-s14b]: https://github.com/mysteryx93/LibMpv-OpenGL
[src-s14c]: https://www.nuget.org/packages/HanumanInstitute.LibMpv/0.10.1
[src-s15a]: https://developer.android.com/guide/topics/ui/ui-events
[src-s15b]: https://developer.android.com/guide/topics/large-screens/support-different-screen-sizes
[src-s16a]: https://learn.microsoft.com/en-us/dotnet/maui/user-interface/handlers/create?view=net-maui-10.0
[src-s16b]: https://learn.microsoft.com/en-us/dotnet/communitytoolkit/maui/views/mediaelement
[src-s16c]: https://learn.microsoft.com/en-us/dotnet/maui/fundamentals/gestures/
[src-s17a]: https://docs.avaloniaui.net/docs/app-development/native-interop
[src-s17b]: https://docs.avaloniaui.net/docs/input-interaction/pointer
[src-s18]: https://monsalma.net/avalonia-ui-native-video-playback-featuring-libvlcsharp-and-exoplayer/
[src-s19]: https://github.com/mpv-android/mpv-android/issues/874
[src-s20]: https://learn.microsoft.com/en-us/dotnet/standard/frameworks
[src-s21]: https://developer.android.com/training/data-storage/shared/documents-files
[src-s22]: https://developer.android.com/privacy-and-security/keystore
[src-s23a]: https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright
[src-s23b]: https://github.com/mpv-player/mpv/blob/v0.42.0/meson.options
[src-s24]: https://github.com/androidx/media/blob/release/LICENSE
[src-s25a]: https://www.nuget.org/packages/Microsoft.Maui.Controls/10.0.70
[src-s25b]: https://github.com/AvaloniaUI/Avalonia/blob/main/licence.md
