# T01 多声道直通与下混调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

- 推荐①render API 和②`wid` 共用同一套音频设置，两条路径的区别在视频输出。Windows 初始化用 `ao=wasapi`，默认关闭直通，设 `audio-spdif=""`、`audio-exclusive=no`、`audio-channels=auto-safe`。明确使用耳机或要强制双声道时设 `audio-channels=stereo`。依据见 [mpv v0.42.0 选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)和 [WASAPI 格式协商](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/out/ao_wasapi_utils.c)。
- 用户选定 HDMI 音频端点并开启直通时，推荐 `audio-device=<audio-device-list 给出的设备名>`、`audio-spdif=ac3,eac3,dts,dts-hd,truehd`，保留 `audio-exclusive=no`。v0.42.0 的 WASAPI 后端对非 PCM 自动走独占，因此包括 TrueHD、DTS-HD MA 在内的五种格式均无需显式打开这个选项，但 Windows 必须允许应用独占该端点。保持 PCM 共享输出有利于直通失败后的回退。PLY-03 需功放实测。依据见 [WASAPI 源码](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/out/ao_wasapi_utils.c)和 [Microsoft 独占流说明](https://learn.microsoft.com/en-us/windows/win32/coreaudio/exclusive-mode-streams)。
- 推荐播放中写入 libmpv 的 `audio-spdif` 属性，关闭时传空字符串，开启时传上述列表。v0.42.0 以 `UPDATE_AD` 触发当前音轨的音频链重建，无需另发 `ao-reload` 或重载媒体。待音频输出稳定后检查实际输出并更新界面。切换可能有短暂停音或重新同步，是否出现可见的进度偏移仍需实测。依据见 [属性注册](https://github.com/mpv-player/mpv/blob/v0.42.0/filters/f_decoder_wrapper.c)、[选项更新回调](https://github.com/mpv-player/mpv/blob/v0.42.0/player/command.c)和 [音频链重建](https://github.com/mpv-player/mpv/blob/v0.42.0/player/audio.c)。

## 选项与取舍

| 音轨 | `audio-spdif` 取值 | 接收端条件 |
| --- | --- | --- |
| AC3 | `ac3` | Dolby Digital |
| E-AC3（含 Atmos） | `eac3` | Dolby Digital Plus，Atmos 样片还需接收端支持 DD+ Atmos |
| DTS | `dts` | DTS core |
| DTS-HD MA（含 DTS:X） | `dts-hd` | DTS-HD MA，DTS:X 样片还需接收端支持 DTS:X |
| TrueHD（含 Atmos） | `truehd` | Dolby TrueHD，Atmos 样片还需接收端支持 TrueHD Atmos |

取值来自 [v0.42.0 选项说明](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。完整压缩轨走直通路径时，mpv 将压缩包交给 FFmpeg 封装为 IEC 61937，供接收端解码。由此推断 E-AC3/TrueHD 内的 Atmos 数据和 DTS-HD 内的 DTS:X 数据会随相应码流传送，无额外 Atmos 或 DTS:X 开关（推断）。TrueHD 会另外封装成 MAT 帧，DTS 走 core 路径时会丢失 HD 扩展。容器中的音轨名称、Windows 的空间音效开关或应用的「已开启直通」都不能证实接收端收到了对象音频。依据见 [mpv 直通封装入口](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/decode/ad_spdif.c)和 [FFmpeg IEC 61937 封装](https://github.com/FFmpeg/FFmpeg/blob/n8.1/libavformat/spdifenc.c)。

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| HDMI 直通，只让非 PCM 自动独占 | 支持传送原压缩格式。WASAPI 拒绝直通格式并导致输出初始化失败时，mpv 会尝试解码为 PCM。 | 依赖显卡、驱动、HDMI 链路和接收端宣告的能力。输出初始化已成功但接收端实际没声时，不能指望自动回退。 | PLY-03 有实现路径。设置保留手动关闭出口。见 [WASAPI 格式协商](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/out/ao_wasapi_utils.c)和 [PCM 回退](https://github.com/mpv-player/mpv/blob/v0.42.0/player/audio.c)。 |
| 关闭直通，PCM 共享 `auto-safe` | 跟随系统布局，没有安全布局时回到立体声。默认耳机端点按系统布局输出。 | HDMI 的系统布局错误时仍需纠正 Windows 扬声器配置。 | 覆盖 PLY-04 的常规路径。见 [声道选项说明](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。 |
| 关闭直通，耳机用 PCM 共享 `stereo` | 给定明确的立体声下混目标。mpv 会在解码器输出布局与 AO 不同的时候尝试插入转换。 | 全局强制立体声也会影响多声道 PCM 扬声器，推荐仅用于耳机配置或排错。 | 为 7.1 耳机验收提供可重复配置。见 [声道与下混选项](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。 |
| 播放中写 `audio-spdif` | `UPDATE_AD` 会重建活动音频链，不重新打开媒体，通常保留播放进度（推断）。 | 属性写入成功只代表接受设置。需要等 `MPV_EVENT_AUDIO_RECONFIG` 后重新读取 `audio-out-params/format`，并处理过渡期无值。 | PLY-08。`ao-reload` 是实验性内部命令，只重载输出并可能重试先前失败的直通，不作为日常开关。见 [输入手册](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)和 [音频链源码](https://github.com/mpv-player/mpv/blob/v0.42.0/player/audio.c)。 |

运行时建议将「用户请求直通」和「当前输出直通」分开显示。输出参数里的 `spdif-*` 格式能说明应用正在向音频 API 写入 IEC 61937，接收是否成功仍以功放输入信息为准。也应区分设备不支持导致的 PCM 回退和当前轨本来就不在允许列表。试切换时记录 `time-pos`、暂停状态和音轨 ID，先观察是否维持，仅在确认偏移时考虑纠正跳转（推断）。依据见 [输出属性](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)和 [音频格式名](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/format.c)。

**已知问题。** 2024 年曾有 FFmpeg 更新后多格式直通卡在起播的回归，mpv [#13809](https://github.com/mpv-player/mpv/pull/13809) 修补封装器输入的媒体类型与采样率，v0.42.0 源码可见相关字段。这个修复与 TrueHD 在无缝分支片源上的掉音是不同的问题。v0.42.0 已在新建 TrueHD 封装器前等待 major sync。FFmpeg `n8.1` 的 `spdifenc.c` 仍会对超阈值的 MAT padding 记 `Unusual frame timing` 并将该段 padding 置零。Plex 论坛讨论的是社区替换 DLL 所带的 FFmpeg 修改或回退，帖子也报告部分接收器仍会掉音。FFmpeg #23542 则提出修复跨分支的 MAT 填充。官方 v0.42.0 资产是否含同等修复见「未核实」。依据见 [历史回归 #13794](https://github.com/mpv-player/mpv/issues/13794)、[v0.42.0 `ad_spdif.c`](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/decode/ad_spdif.c)、[FFmpeg `n8.1` 封装源码](https://github.com/FFmpeg/FFmpeg/blob/n8.1/libavformat/spdifenc.c)、[Plex 社区记录](https://forums.plex.tv/t/dolby-truehd-passthrough-modified-mpv-build/802742)和 [FFmpeg #23542](https://code.ffmpeg.org/FFmpeg/FFmpeg/pulls/23542)。

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| PLY-03 | 部分（静态调研） | 五种格式均有 v0.42.0 的 WASAPI 输出映射，需功放实测。见 [WASAPI 源码](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/out/ao_wasapi_utils.c)。 |
| PLY-04 | 部分（静态调研） | 共享 PCM 的 `auto-safe` 或 `stereo` 有下混路径。7.1 耳机验收尚未运行。见 [声道选项说明](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)。 |
| PLY-08 | 部分（静态调研） | 写入属性触发音频链重建。需验证音频恢复、进度和 UI 状态。见 [选项更新回调](https://github.com/mpv-player/mpv/blob/v0.42.0/player/command.c)。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| libmpv v0.42.0 Windows GPL 构建 | mpv 上游默认 GPL-2.0-or-later。最终成品还受编入依赖条款影响。 | 按实际构建满足兼容许可证、对应源码及声明条件后可分发。整包判断交 T12。 | [mpv Copyright](https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright)、[发布资产](https://github.com/mpv-player/mpv/releases/tag/v0.42.0) |
| WASAPI | Windows 系统 API | 调用系统 API。安装包无需带 WASAPI 系统组件。 | [Microsoft 独占流说明](https://learn.microsoft.com/en-us/windows/win32/coreaudio/exclusive-mode-streams) |

## 待用户决定

1. 音频端点策略可选跟随系统默认或允许显式选 HDMI 设备。推荐保留两项，默认系统端点且关闭直通，只在用户打开开关时尝试，并显示实测输出状态。
2. 若官方构建复现 TrueHD 掉音，可选保留官方包并允许回退 PCM，或在固定样片上验证上游修复后更换构建。推荐以官方包建立基线后再决定。

## 未核实

- **PLY-03 需功放实测。** 当前没有功放。后续接支持全部目标格式的 HDMI 功放，先以电脑直连功放再接显示器建立基线。核对 Windows 端点的独占权限和功放的输入信号信息，避免把升混模式名称当成输入格式。合法自备 AC3 5.1、E-AC3 5.1、E-AC3 Atmos、DTS core 5.1、DTS-HD MA 5.1/7.1、DTS-HD MA DTS:X 和 TrueHD（普通 7.1 与 Atmos）样片。每次明确选中目标轨，排除同片 AC3/core 备用轨，核对功放显示 Dolby Digital、Dolby Digital Plus、DTS、DTS-HD MA、TrueHD 及对应 Atmos/DTS:X 标识，并记录 mpv 版本、端点、输出格式、有无断音及 A/V 同步。再测电脑经电视/eARC 到功放的实际链路。
- **TrueHD 修复覆盖。** 社区报告替换构建可改善 seek 后失声，亦报告无缝分支处仍可能掉音。源码中能确认 v0.42.0 的 major-sync 守卫和 `n8.1` 的 MAT 阈值，未确认官方 Windows 资产内置 FFmpeg 的提交及补丁。后续按发布构建记录对照实际 `spdifenc.c`，用含无缝分支、较高码率的 TrueHD Atmos 样片跑持续播放、断点续播、反复跳转，记录音频回锁时间及 `Unusual frame timing`。依据见 [Plex 社区记录](https://forums.plex.tv/t/dolby-truehd-passthrough-modified-mpv-build/802742)、[mpv #13943](https://github.com/mpv-player/mpv/issues/13943) 和 [FFmpeg #23542](https://code.ffmpeg.org/FFmpeg/FFmpeg/pulls/23542)。
- **PLY-04／08 未运行。** 实现后用耳机播放 7.1 样片，核对左右声道、对白、无报错。用支持及不支持目标格式的端点，分别在播放和暂停时开关直通，记录位置、播放状态、重配置间隙、输出格式、PCM 回退及断开 HDMI 时的结果。

## 来源

- [mpv v0.42.0「选项」](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/options.rst)、[「命令与属性」](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/input.rst)、[发布页](https://github.com/mpv-player/mpv/releases/tag/v0.42.0)（访问 2026-11-27）。
- [WASAPI 输出](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/out/ao_wasapi_utils.c)、[IEC 61937 入口](https://github.com/mpv-player/mpv/blob/v0.42.0/audio/decode/ad_spdif.c)、[解码器 wrapper](https://github.com/mpv-player/mpv/blob/v0.42.0/filters/f_decoder_wrapper.c)、[属性回调](https://github.com/mpv-player/mpv/blob/v0.42.0/player/command.c)、[音频链](https://github.com/mpv-player/mpv/blob/v0.42.0/player/audio.c)（访问 2026-11-27）。
- [Microsoft 独占流说明](https://learn.microsoft.com/en-us/windows/win32/coreaudio/exclusive-mode-streams)、[FFmpeg n8.1 封装器](https://github.com/FFmpeg/FFmpeg/blob/n8.1/libavformat/spdifenc.c)、[FFmpeg #23542](https://code.ffmpeg.org/FFmpeg/FFmpeg/pulls/23542)（访问 2026-11-27）。
- [mpv #13794](https://github.com/mpv-player/mpv/issues/13794)、[mpv #13809](https://github.com/mpv-player/mpv/pull/13809)、[mpv #13943](https://github.com/mpv-player/mpv/issues/13943)、[Plex 社区 TrueHD 帖](https://forums.plex.tv/t/dolby-truehd-passthrough-modified-mpv-build/802742)（访问 2026-11-27）。
