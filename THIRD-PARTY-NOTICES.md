# 第三方组件许可说明（Third-Party Notices）

用途：随安装包、更新包和便携 ZIP 分发的第三方组件许可声明；组件清单与 [architecture.md](docs/architecture/architecture.md) 第 8 节一致。
更新：2026-12-01。

CineGloss 自有代码按 [MIT 许可证](LICENSE) 发布。安装包和便携 ZIP 中还包含下列第三方软件和数据，它们各自按原许可证授权，CineGloss 的 MIT 许可证不改变这些条款。

篇幅较长的许可证文本不在本文重复，随包放在 `licenses/` 目录：

| 文件 | 内容 |
| --- | --- |
| `licenses/LGPL-3.0.txt` | GNU Lesser General Public License v3 |
| `licenses/GPL-3.0.txt` | GNU General Public License v3（LGPLv3 引用其条款） |
| `licenses/Apache-2.0.txt` | Apache License 2.0 |
| `licenses/WindowsAppSDK-LICENSE.txt` | Windows App SDK NuGet 包附带的 Microsoft 软件许可条款 |
| `licenses/WebView2-LICENSE.txt` | Microsoft.Web.WebView2 NuGet 包附带的许可条款 |
| `licenses/dotnet-THIRD-PARTY-NOTICES.txt` | .NET 运行时自带的第三方声明 |
| `licenses/libmpv/` | 官方 libmpv 压缩包内的原始许可文件 |
| `licenses/fonts/` | 随包字体的 SIL Open Font License 1.1 全文（含各自的版权声明） |

## 1. 运行时与框架

### .NET 运行时、Microsoft.Extensions.DependencyInjection

- 来源：<https://github.com/dotnet/runtime>
- 版权：Copyright (c) .NET Foundation and Contributors
- 许可证：MIT（全文见第 6 节）。运行时内含组件的声明见 `licenses/dotnet-THIRD-PARTY-NOTICES.txt`。

### Windows App SDK（WinUI 3）

- 来源：<https://github.com/microsoft/WindowsAppSDK>，NuGet 包 `Microsoft.WindowsAppSDK.WinUI`、`Microsoft.WindowsAppSDK.Runtime`
- 版权：Copyright (c) Microsoft Corporation
- 许可证：随包运行时文件按该 NuGet 包附带的 Microsoft 软件许可条款再分发，全文见 `licenses/WindowsAppSDK-LICENSE.txt`。

### WPF（.NET 桌面运行时）

- 来源：<https://github.com/dotnet/wpf>、<https://github.com/dotnet/windowsdesktop>
- 版权：Copyright (c) .NET Foundation and Contributors
- 许可证：MIT（全文见第 6 节）。只打包在安装程序 `CineGloss.App-win-Setup.exe` 里，不装进安装目录；安装程序同时内含的 .NET 运行时见上一项。

## 2. 播放内核

### libmpv（mpv v0.42.0，官方 Windows x64 LGPL 构建）

- 来源：<https://github.com/mpv-player/mpv>，发布资产 `libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip`
- 版权：mpv、mplayer2 和 MPlayer 的各位贡献者；逐文件的版权与许可见上游 [`Copyright`](https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright) 文件。
- 许可证：mpv 自身代码为 LGPLv2.1 或更高版本（原始许可文件保留在 `licenses/libmpv/LICENSE.LGPL`）；官方 LGPL 构建链接按 `--enable-version3` 配置的 FFmpeg 等库，整体按 LGPLv3 分发（全文见 `licenses/LGPL-3.0.txt` 和 `licenses/GPL-3.0.txt`）。
- 该 DLL 静态包含 FFmpeg（LGPL 构建）、libass、libplacebo 等库，这些库的许可证随 libmpv 一并适用。
- `libmpv-2.dll` 是独立文件，可以替换为兼容的自建版本。对应源码见 <https://github.com/junhao68777-glitch/cine-gloss/releases/tag/libmpv-v0.42.0-source>，清单见仓库 `scripts/libmpv-source.lock.json`。

## 3. NuGet 程序库

| 组件 | 来源 | 版权 | 许可证 |
| --- | --- | --- | --- |
| Microsoft.Web.WebView2 | <https://developer.microsoft.com/microsoft-edge/webview2/> | Copyright (c) Microsoft Corporation | BSD 式，全文见 `licenses/WebView2-LICENSE.txt` |
| CommunityToolkit.Mvvm | <https://github.com/CommunityToolkit/dotnet> | Copyright © .NET Foundation and Contributors | MIT |
| Microsoft.Data.Sqlite | <https://github.com/dotnet/efcore> | Copyright (c) .NET Foundation and Contributors | MIT |
| SQLitePCLRaw | <https://github.com/ericsink/SQLitePCL.raw> | 见上游仓库 | Apache-2.0，全文见 `licenses/Apache-2.0.txt` |
| SQLite | <https://www.sqlite.org/copyright.html> | 作者已将代码贡献到公有领域 | 公有领域 |
| Velopack | <https://github.com/velopack/velopack> | Copyright © 2021 Caelan Sayler；Copyright © 2024 Velopack Ltd. | MIT |

标为 MIT 的组件，许可证全文见第 6 节。

## 4. 词典与音标数据

`dict.db` 由下列三份数据在构建时合并生成。合并只改变存储格式，各数据仍按原许可证授权。

### ECDICT

- 来源：<https://github.com/skywind3000/ECDICT>，提交 `39cfb9672c0906b63569e0453c2e6abfb9ab182a`
- 版权：Copyright (c) 2025 Linwei
- 许可证：MIT（全文见第 6 节）
- 数据来源：据 ECDICT 的 README 和 Wiki，其内容整理自 EDictAZ、多份考试词表、网上采集的音标、cdict、WordNet、Wiktionary、diaosi 等。

### Britfone 3.0.1

- 来源：<https://github.com/JoseLlarena/Britfone>
- 版权：Copyright (c) by 2017 Jose Llarena
- 许可证：MIT（全文见第 6 节）

### CMUdict

- 来源：<https://github.com/cmusphinx/cmudict>，提交 `74790861f652b15e4ac49015a90074ad62a27690`
- CineGloss 构建时把其中的 ARPAbet 记音转成 IPA。下面是上游许可原文：

```text
Copyright (C) 1993-2015 Carnegie Mellon University. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

1. Redistributions of source code must retain the above copyright
   notice, this list of conditions and the following disclaimer.
   The contents of this file are deemed to be source code.

2. Redistributions in binary form must reproduce the above copyright
   notice, this list of conditions and the following disclaimer in
   the documentation and/or other materials provided with the
   distribution.

This work was supported in part by funding from the Defense Advanced
Research Projects Agency, the Office of Naval Research and the National
Science Foundation of the United States of America, and by member
companies of the Carnegie Mellon Sphinx Speech Consortium. We acknowledge
the contributions of many volunteers to the expansion and improvement of
this dictionary.

THIS SOFTWARE IS PROVIDED BY CARNEGIE MELLON UNIVERSITY ``AS IS'' AND
ANY EXPRESSED OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO,
THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR
PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL CARNEGIE MELLON UNIVERSITY
NOR ITS EMPLOYEES BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## 5. 字体

界面文字使用下列两款字体，字体文件放在安装目录的 `Assets/Fonts/`，未作修改。

### Inter

- 来源：<https://github.com/rsms/inter>，发布 v4.1（`Inter-4.1.zip` 中的 `InterVariable.ttf`）
- 版权：Copyright (c) 2016 The Inter Project Authors
- 许可证：SIL Open Font License 1.1，全文见 `licenses/fonts/Inter-OFL.txt`

### Noto Sans SC

- 来源：<https://github.com/google/fonts>，提交 `a85815a42757630ce188fdad368c2dfc444d4773` 的 `ofl/notosanssc/NotoSansSC[wght].ttf`（随包改名为 `NotoSansSC-Variable.ttf`，内容未改）
- 版权：Copyright 2014-2021 Adobe，保留字体名 'Source'
- 许可证：SIL Open Font License 1.1，全文见 `licenses/fonts/NotoSansSC-OFL.txt`

## 6. 安卓版

- Media3 1.11.1、Media3 FFmpeg 解码模块和其他 AndroidX 程序库采用 Apache License 2.0。许可证见 [AndroidX Media3 源码](https://github.com/androidx/media/blob/8c6678b657ede1e7883fc164ef73ed483c7796c3/LICENSE)。
- Media3 FFmpeg 解码模块中的 FFmpeg 固定在提交 [573f2b81ebd97da81def2ba762e81b0328547004](https://github.com/FFmpeg/FFmpeg/tree/573f2b81ebd97da81def2ba762e81b0328547004)，启用 DTS 和 TrueHD 解码，采用 LGPL 2.1 或更高版本。构建配置、许可全文和对应源码见 [安卓音频扩展预发布版本](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/deps-media3-ffmpeg-1.11.1-r1)。
- libass-android（`io.github.peerless2012:ass-media`、`io.github.peerless2012:ass-kt` 0.6.0-rc01）：<https://github.com/peerless2012/libass-android>，采用 MIT 许可证（全文见第 7 节）。其随附的原生库 `libass.so`（动态链接形式）包含以下组件：
  - libass：ISC 许可证
  - FreeType：FreeType License（FTL）
  - FriBidi：LGPL 2.1 或更高版本
  - HarfBuzz：MIT 许可证
  - Fontconfig：MIT / X11 式许可证
  - Expat：MIT 许可证
  - Android NDK `libc++_shared.so`：Apache-2.0（含 LLVM 例外）

## 7. MIT 许可证全文

本文标为 MIT 的组件都按下面的条款授权，适用的版权声明见各组件条目。

```text
Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
