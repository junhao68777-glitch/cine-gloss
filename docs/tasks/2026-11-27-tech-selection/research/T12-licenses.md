# T12 许可证矩阵与项目许可证调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

推荐自有代码用 MIT，首选官方 libmpv v0.42.0 Windows x64 LGPL 版，作为用户可替换的 `libmpv-2.dll` 随安装包和 ZIP 分发，并同时提供该二进制的完整对应源码。构建配置表明现代 D3D11、`gpu-next`、libass、D3D11 硬解和 WASAPI 直通链路没有被 LGPL 开关关闭（推断），视频输出、具体编解码器配置及 HDMI 实际表现仍待后续验证。备选是 GPL-3.0-or-later 自有代码配 GPL 版 libmpv，仅在确认 GPL 版能补足需求且 Windows App SDK 的发布方式与 GPLv3 相容后采用。公开二进制前，需核准所锁定的 Windows App SDK 再分发条款、libmpv 完整对应源码和 ECDICT 的实际数据来源。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
| --- | --- | --- | --- |
| MIT + Windows libmpv LGPLv3 | 保留自有代码宽松授权，官方有 x64 资产 | 二进制仍需许可文本、完整对应源码与可更换 DLL；需核对打包和终端条款 | 推荐。源码中移除的 GPL 专属模块未命中首版 Windows 本地播放的必要链路（推断） |
| GPL-3.0-or-later + Windows libmpv GPLv3 | 可用 GPL 专属模块与 GPL FFmpeg 的构建选项 | 应按 GPLv3 分发直接链接的组合及对应源码。需先解决 Windows App SDK 的第三方分发条款，且未见首版需要 GPL 专属功能的证据 | 条件备选。若仅 LGPL 版实测失败，先定位构建配置或渲染路径差异，再决定是否采用 |

### LGPL 版会少哪些能力

mpv v0.42.0 的 `Copyright` 把默认源码许可写为 GPLv2 或以后版本，无 GPL 专属源码的构建可按 LGPLv2.1 或以后版本。`meson.options` 的 `gpl` 是筛选 GPL 专属实现的开关，最终二进制还受链接库影响。官方 Windows 发布说明标明 GPL 资产为 GPLv3（FFmpeg 用 `--enable-gpl --enable-version3`），LGPL 资产为 LGPLv3（`-Dgpl=false` 并链接 LGPL 版 FFmpeg）。标签内 `LICENSE.GPL` 和 `LICENSE.LGPL` 分别是 GPLv2 和 LGPLv2.1 文本，Windows 构建脚本按变体把这两个文件之一复制进归档。随项目分发官方 Windows DLL 时按发布说明适用的 v3 条款备齐文本，并保留源文件和原归档的适用声明。若实际资产声明不同，向上游核准后再发布。[发布说明](https://github.com/mpv-player/mpv/releases/tag/v0.42.0) · [Copyright](https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright) · [Meson 开关](https://github.com/mpv-player/mpv/blob/v0.42.0/meson.options) · [Windows 构建脚本](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh)

- GPL 专属部分包括 X11/Xv 输出、OSS、VDPAU、JACK、DVD 菜单和 DVD-Audio、CDDA、DVB、CACA、旧 `direct3d` VO 和旧 `vaapi` VO。Windows 构建只在 GPL 变体显式启用 `dvda`、`dvdnav` 和 `rubberband`。使用的文档及示例配置应按文件各自的许可处理。[Copyright](https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright) · [构建脚本](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh)
- 现代 D3D11、硬解和字幕。Windows 脚本在两变体启用现代 `d3d11`；Meson 对 D3D11 输出检查 Windows desktop、shaderc、SPIRV-Cross，对 D3D11 硬解检查 Windows 硬解/D3D11 条件。`libass` 和 `libplacebo` 都是必需依赖，`vo_gpu_next.c` 在通用源文件列表。由此判断 D3D11/D3D11VA、ASS 渲染及满足依赖的 `gpu-next` 可用于 LGPL 路径（推断）。实际硬解还受 GPU 驱动、编解码器和输出路径影响。[Meson 构建](https://github.com/mpv-player/mpv/blob/v0.42.0/meson.build) · [视频输出手册](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/vo.rst)
- HDR10 与杜比视界。① render API 接宿主渲染目标，v0.42.0 的 D3D11 render API 路径由 `vo_libmpv` 调用 GPU 渲染后端，需单独确认 HDR10 的交换链、色彩空间和元数据，以及包括 Dolby Vision Profile 5 在内的片源色彩。② `wid` 嵌入可以评估 `gpu-next` 的 libplacebo 路径，源码传递 Dolby Vision 图像表示与 HDR 元数据，仍受窗口、GPU、样片 profile 和驱动影响。两路径都未见受 GPL 开关直接禁用（推断）。需分别验证解码、色彩映射、HDR10 输出及显示器识别原生 Dolby Vision。[render API 实现](https://github.com/mpv-player/mpv/blob/v0.42.0/video/out/vo_libmpv.c) · [GPU 后端](https://github.com/mpv-player/mpv/blob/v0.42.0/video/out/gpu/libmpv_gpu.c) · [gpu-next 实现](https://github.com/mpv-player/mpv/blob/v0.42.0/video/out/vo_gpu_next.c) · [视频输出手册](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/vo.rst)
- 直通和编码格式。`ad_spdif` 在通用源文件列表，Windows WASAPI 以 `IAudioClient` 为构建条件。FFmpeg n8.0 源码可见 H.264、HEVC、AV1、TrueHD、DCA（含 DTS-HD XLL）解码器及单独的 S/PDIF muxer 构建项。官方脚本继承 BtbN 变体的 `$FF_CONFIGURE`，再克隆 FFmpeg 并禁用 `librav1e`（AV1 编码器）、`librsvg`、`openal`。这些证据表明 LGPL 开关没有直接排除上述解码器或 TrueHD/DTS-HD 直通（推断），实际 DLL 的解码器、muxer 和 HDMI/WASAPI 协商需另测。软件解码、硬解和直通需分别验证。[mpv Meson](https://github.com/mpv-player/mpv/blob/v0.42.0/meson.build) · [FFmpeg 解码器](https://github.com/FFmpeg/FFmpeg/blob/n8.0/libavcodec/Makefile) · [FFmpeg muxer](https://github.com/FFmpeg/FFmpeg/blob/n8.0/libavformat/Makefile) · [mpv 音频手册](https://github.com/mpv-player/mpv/blob/v0.42.0/DOCS/man/ao.rst)

### 两种发布方式的义务

1. **LGPLv3。** 按 §4(d)(1) 使用运行时动态加载的独立 DLL，应能用用户修改的接口兼容版本运行。建议保留 DLL 在可替换的位置，安装、更新和启动不得以签名校验或固定散列阻止替换，T11 的 SHA-256 用于构建输入校验。每份安装包、更新包与 ZIP 都应明显说明使用了 libmpv 及其许可，随附 LGPLv3 和 GPLv3 文本。若程序运行期间展示版权声明，将 libmpv 版权及许可文本入口一起展示。适用于组合的条款应允许修改库及为调试这些修改而进行逆向工程，按 §4(e) 在适用范围提供安装信息。可选择 MIT、Apache-2.0 等自有代码许可，同时履行上述义务。[LGPLv3 §4](https://www.gnu.org/licenses/lgpl-3.0.en.html)
2. **GPLv3。** C# 经 P/Invoke 直接链接 libmpv、共同实现播放器时，发布规划宜将其视为组合程序（推断）。组合须可由接收者按 GPLv3 使用、修改和再分发，保留版权与许可声明，并提供应用、库及所需构建和安装脚本的完整对应源码。动态链接本身不解除这些义务。`GPL-3.0-or-later` 是项目自有代码的条件备选，其他部分是否允许后续版本依各自条款。Windows App SDK 的 §3/§4 不能简单用项目 GPL 文本覆盖。适用分发范围未确认前，不采用该组合公开发包。[GPLv3 §0–§6、§10](https://www.gnu.org/licenses/gpl-3.0.en.html) · [GNU 链接问答](https://www.gnu.org/licenses/gpl-faq.html#GPLStaticVsDynamic) · [Windows App SDK NuGet 条款](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/1.8.260921001/License)
3. **两种资产的源码交付。** 在 GitHub Release 对等提供精确构建版的对应源码及构建说明。至少固定 mpv、FFmpeg 及静态链接依赖的版本与来源、补丁、构建配置、构建脚本和必要生成步骤，保留工具链和基础镜像的版本或 digest。GPLv3 §6(d) 允许在满足对等下载条件时指向第三方服务器，分发者仍应保证说明清楚和源码持续可取。官方脚本从移动分支浅克隆，工作流使用 BtbN `latest` 镜像，因此单一 mpv 标签源码 ZIP 无法证明覆盖整个 DLL（推断）。若上游无法提供完整对应源码，可评估从固定依赖自行构建、重做实际功能验证，并随之发布该构建的源码。[GPLv3 §1、§6](https://www.gnu.org/licenses/gpl-3.0.en.html) · [构建脚本](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh) · [发布构建工作流](https://github.com/mpv-player/mpv/blob/v0.42.0/.github/workflows/build.yml)

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
| --- | --- | --- |
| C-01 | 部分 | 已给出 MIT 推荐和 GPL 条件备选，供用户决定；二进制分发条件待确认。 |
| C-04 | 部分 | 矩阵区分源码许可和再分发权，列出包内声明及对应源码要求。WinUI 3 二进制条款、完整 libmpv 依赖清单、ECDICT 数据及汇总阶段新增依赖未全部核准。 |
| PLY-02、PLY-03、PLY-04、PLY-08、PLY-09 | 部分 | 已按源码说明 HDR、音频、杜比视界和嵌入路径与 LGPL 开关的关系。现有证据未达到画质、音效及设备验收。 |
| DIC-01、NFR-05 | 部分 | 词典数据待 T05，安装包与自动更新包需继承相同声明及源码获取方式。 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
| --- | --- | --- | --- |
| libmpv v0.42.0 Windows x64 LGPL | 官方资产标为 LGPLv3，含对应 LGPL FFmpeg 变体 | 可按 LGPLv3 交付，条件见上文；应用自有代码可用 MIT | [发行说明](https://github.com/mpv-player/mpv/releases/tag/v0.42.0)、[LGPLv3](https://www.gnu.org/licenses/lgpl-3.0.en.html) |
| libmpv v0.42.0 Windows x64 GPL | 官方资产标为 GPLv3，含 GPL FFmpeg 变体 | 直接链接组合按 GPLv3 再分发，须另确认 Windows App SDK 等全部组件条款相容 | [发行说明](https://github.com/mpv-player/mpv/releases/tag/v0.42.0)、[GPLv3](https://www.gnu.org/licenses/gpl-3.0.en.html) |
| DLL 内的 FFmpeg / libass / libplacebo 等 | FFmpeg 按构建参数切换 LGPL/GPL 及版本；libass 上游为 ISC，libplacebo 上游为 LGPL-2.1-or-later | 可按各许可附声明与对应源码。实际 DLL 还静态链接脚本与基础镜像带入的其他库，需按 exact build 清点，矩阵先列已识别的主要组件 | [FFmpeg 许可](https://github.com/FFmpeg/FFmpeg/blob/master/LICENSE.md)、[libass 许可](https://github.com/libass/libass/blob/master/COPYING)、[libplacebo 许可](https://github.com/haasn/libplacebo/blob/v7.351.0/LICENSE)、[Windows 构建脚本](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh) |
| Windows App SDK / WinUI 3 1.8.260921001 | Windows App SDK 公开仓库为 MIT；实际使用的 NuGet 包另附 Microsoft 软件许可 | §3(a) 明确允许再分发 NuGet 放入应用输出的文件，涵盖自包含与框架依赖部署。§3(b) 要求添加显著的主要功能、让分发者与外部用户接受至少同等保护的条款，并承担约定的赔偿责任；§3(c) 限制使 Microsoft 代码被要求披露源码或准许修改的发布方式。保留 Microsoft 与供应商声明，并确认安装包、ZIP 和更新包的条款及交付方式。若 C-04 要求随发的组件本身均可开源，当前 NuGet 资产不能仅凭仓库 MIT 判定满足（推断） | [源码 LICENSE](https://github.com/microsoft/WindowsAppSDK/blob/main/LICENSE)、[对应 NuGet 包许可 §3、§4](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/1.8.260921001/License) |
| .NET 10 Windows x64 运行时 | MIT 和随包第三方声明 | 自包含分发按锁定运行时和实际资产保留许可证及 notices | [运行时 LICENSE](https://github.com/dotnet/runtime/blob/v10.0.10/LICENSE.TXT)、[运行时 notices](https://github.com/dotnet/runtime/blob/v10.0.10/THIRD-PARTY-NOTICES.TXT) |
| Vortice.Direct3D11、Vortice.DXGI、Vortice.DirectX 3.8.3 | MIT | 可，随包保留版权及许可文本 | [Vortice.Windows LICENSE](https://github.com/amerkoleci/Vortice.Windows/blob/main/LICENSE)、[Direct3D11 依赖](https://www.nuget.org/packages/Vortice.Direct3D11/3.8.3)、[DXGI 依赖](https://www.nuget.org/packages/Vortice.DXGI/3.8.3) |
| SharpGen.Runtime、SharpGen.Runtime.COM、Vortice.Mathematics | 候选最低版本 2.4.2-beta / 2.4.2-beta / 2.1.0 的包均标 MIT | 可，随包保留版权及许可文本。发版按 NuGet 锁文件核对最终解析版本 | [DirectX 依赖](https://www.nuget.org/packages/Vortice.DirectX/3.8.3)、[SharpGen.Runtime](https://www.nuget.org/packages/SharpGen.Runtime/2.4.2-beta/License)、[SharpGen.Runtime.COM](https://www.nuget.org/packages/SharpGen.Runtime.COM/2.4.2-beta/License)、[Vortice.Mathematics](https://www.nuget.org/packages/Vortice.Mathematics/2.1.0/License)、[MIT 原文](https://opensource.org/license/mit) |
| T10 `Microsoft.Data.Sqlite` / `.Core` | MIT | 可，随包保留版权及许可文本 | [10.0.10 NuGet](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.10/License)、[EF Core 仓库许可](https://github.com/dotnet/efcore/blob/v10.0.10/LICENSE.txt) |
| T10 SQLitePCLRaw 默认 bundle / provider / 原生包 | 2.1.11 上游 Apache-2.0，原生包内 SQLite 按其声明 | 可，附 Apache-2.0 文本及适用的原版权、NOTICE，按发布资产的额外声明处理 | [SQLitePCLRaw LICENSE](https://github.com/ericsink/SQLitePCL.raw/blob/v2.1.11/LICENSE.TXT)、[原生包](https://www.nuget.org/packages/SQLitePCLRaw.lib.e_sqlite3/2.1.11)、[Apache-2.0 §4](https://www.apache.org/licenses/LICENSE-2.0) |
| T10 SQLite 引擎 | SQLite 为公有领域 | 可分发 SQLite 本身，保留来源声明以便追溯；导入的词典数据需独立核验 | [SQLite 版权声明](https://www.sqlite.org/copyright.html) |
| T10 Windows Credential Manager `CredWrite`/`CredRead`/`CredDelete` | Windows 系统 API，拟直接 P/Invoke，无另装封装依赖 | 使用系统 API；项目安装包不携带系统 DLL | [CredWriteW](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credwritew)、[CredReadW](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credreadw) |
| ECDICT | 上游仓库 LICENSE 为 MIT；准确的词典数据、词表及派生 SQLite 的授权范围待 T05 | 待 T05 核实实际版本、数据源与声明后纳入分发 | [ECDICT LICENSE](https://github.com/skywind3000/ECDICT/blob/master/LICENSE)、[ECDICT 数据说明](https://github.com/skywind3000/ECDICT) |
| T11 Velopack 应用侧运行时、安装器和 `vpk` | MIT | 运行时、安装器和随包更新组件附对应版本版权及许可；`vpk` 构建 CLI 仅用于 CI 时列入构建工具清单 | [Velopack LICENSE](https://github.com/velopack/velopack/blob/develop/LICENSE)、[GitHub 发布文档](https://docs.velopack.io/distributing/github-actions) |
| T11 `actions/checkout`、`actions/setup-dotnet`、`actions/upload-artifact`、`actions/download-artifact`、`gh` | MIT | 推荐用作 CI 工具，不随安装器分发；若另分发则保留版权及许可 | [checkout](https://github.com/actions/checkout/blob/main/LICENSE)、[setup-dotnet](https://github.com/actions/setup-dotnet/blob/main/LICENSE)、[upload-artifact](https://github.com/actions/upload-artifact/blob/main/LICENSE)、[download-artifact](https://github.com/actions/download-artifact/blob/main/LICENSE)、[gh](https://github.com/cli/cli/blob/trunk/LICENSE) |
| T11 GitHub Actions / Releases | 托管服务条款 | 作为构建和发布渠道；软件资产各自遵循上列许可证 | [GitHub 服务条款](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service) |
| TMDB API / 内容 | API 及内容使用条款 | 署名、素材缓存和使用条件交由 T06 核实；本任务只登记范围 | T06 对 TMDB 的条款调研 |

`THIRD_PARTY_NOTICES` 建议随安装器、便携 ZIP 和更新交付。每条登记实际版本或提交、版权人、许可证标识与文本位置、上游地址及分发形态，按发行资产清单维护以下条目：

- libmpv 及其 DLL 内 FFmpeg、libass、libplacebo 和实际链接依赖的版权、适用许可证、完整对应源码与构建说明入口，以及替换接口兼容 DLL 的方法；LGPL 方案同时随附 GPLv3 和 LGPLv3 全文。若额外分发上游归档里的 libbluray JAR、头文件或其他文件，逐项补齐声明和义务。
- Microsoft Windows App SDK/WinUI 3 和各随包 Microsoft 运行时文件的条款、上游 notices，.NET 运行时的许可证与 notices。若有安装包用户条款，把 Windows App SDK 的再分发要求落实在相应流程和文档中，并核对 LGPL 库的替换和调试权限。
- Vortice 及实际跟随的 SharpGen/Vortice.Mathematics 程序集，Microsoft.Data.Sqlite、SQLitePCLRaw 各随包组件与 SQLite 引擎，Velopack 的运行时、安装器和更新组件，各附其实际许可、版权与适用 NOTICE。
- T05 核准后的 ECDICT 及保留的词表数据来源、版权及许可。T06 若确认 TMDB 需署名，将其服务署名与内容条款登记在相应产品和文档位置。仅用于 CI 的工具记录在构建依赖清单，用户包携带的文件才列入其随包软件声明。

## 待用户决定

1. 推荐接受 MIT 自有代码 + 官方 LGPL libmpv。若后续确认只有 GPL 变体能满足必要能力，并解决完整对应源码与 Windows App SDK 条款问题，再考虑 GPL-3.0-or-later。
2. 确认 C-04 允许自包含包随附有独立二进制再分发条款的 Microsoft 文件，并核定分发、更新如何满足 §3。若要求所有随包组件源码都可开源，需要主对话重新评估运行时交付方式。

## 未核实

- 官方 x64 DLL 未解包检验。本次仅查发布说明和构建源码，未取得精确的 FFmpeg/BtbN 提交、静态链接清单或完整对应源码。发布前按对应工作流、二进制配置及上游材料逐项核对，或固定输入自行构建。
- 两变体未做功能对比。后续按 ① render API 和 ② `wid` 各自核实 HDR10、Dolby Vision profile、D3D11VA、ASS 与 H.264/HEVC/AV1，再用实际 HDMI 设备核验 TrueHD/DTS-HD 等格式直通与关闭后的下混。Dolby Vision 偏色判定用 PLY-09 的同源对照样片。
- 尚无发行产物可核对 Windows App SDK 的实际 `binplaced` 文件、终端条款，以及 Velopack/ZIP 中完整的 NuGet 和原生依赖闭包。发版前以锁定的 NuGet 包和发布目录核对随包条款，也验证替换兼容 DLL 后能启动与播放。
- ECDICT 数据权利待 T05，TMDB 条款待 T06，其他组新依赖由主对话集成时补齐。当前矩阵覆盖本组已知与推荐的组件。

## 来源

- [mpv v0.42.0 发布说明](https://github.com/mpv-player/mpv/releases/tag/v0.42.0)、[源码版权说明](https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright)、[Meson 配置](https://github.com/mpv-player/mpv/blob/v0.42.0/meson.build)、[Windows 构建脚本](https://github.com/mpv-player/mpv/blob/v0.42.0/ci/build-mingw64-full.sh)（2026-11-27）
- [GNU GPLv3](https://www.gnu.org/licenses/gpl-3.0.en.html)、[GNU LGPLv3](https://www.gnu.org/licenses/lgpl-3.0.en.html)、[GNU 许可证问答](https://www.gnu.org/licenses/gpl-faq.html)、[OSI MIT](https://opensource.org/license/mit)（2026-11-27）
- [FFmpeg 许可](https://github.com/FFmpeg/FFmpeg/blob/master/LICENSE.md)、[FFmpeg n8.0 解码器构建项](https://github.com/FFmpeg/FFmpeg/blob/n8.0/libavcodec/Makefile)、[FFmpeg n8.0 muxer 构建项](https://github.com/FFmpeg/FFmpeg/blob/n8.0/libavformat/Makefile)（2026-11-27）
- [Windows App SDK 1.8.260921001 再分发条款](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/1.8.260921001/License)、[Windows App SDK 源码许可](https://github.com/microsoft/WindowsAppSDK/blob/main/LICENSE)、[.NET 运行时 notices](https://github.com/dotnet/runtime/blob/v10.0.10/THIRD-PARTY-NOTICES.TXT)（2026-11-27）
- [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw/blob/v2.1.11/LICENSE.TXT)、[SQLite](https://www.sqlite.org/copyright.html)、[ECDICT](https://github.com/skywind3000/ECDICT/blob/master/LICENSE)、[Velopack](https://github.com/velopack/velopack/blob/develop/LICENSE)（2026-11-27）
