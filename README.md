<div align="center">

<img src="source/CineGloss.App.Windows/Assets/AppIcon.png" width="112" alt="CineGloss 图标">

# CineGloss

### 看英文原声影视，卡住时才看中文

**英文字幕下面有一行看不清的中文。哪句没听懂，鼠标移过去就能看清；不认识的词，移过去就能查。**<br>
本地播放，不降画质，支持 4K、HDR 和手柄。Windows 版之外，也有安卓手机和平板版。

[![最新版本](https://img.shields.io/github/v/release/junhao68777-glitch/cine-gloss?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=111111)](https://github.com/junhao68777-glitch/cine-gloss/releases/latest)
[![许可证](https://img.shields.io/github/license/junhao68777-glitch/cine-gloss?label=%E8%AE%B8%E5%8F%AF%E8%AF%81&color=111111)](LICENSE)
![Windows](https://img.shields.io/badge/Windows-0078D4?logo=windows&logoColor=white)
![Android](https://img.shields.io/badge/Android-3DDC84?logo=android&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)

<sub>A video player for Windows and Android, for Chinese learners of English: English subtitles by default, AI Chinese translation on demand, word lookup on hover.</sub>

**[下载 Windows 版](https://github.com/junhao68777-glitch/cine-gloss/releases/latest)** &nbsp;·&nbsp; **[下载安卓版](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/android-v1.0.0)** &nbsp;·&nbsp; **[快速开始](#快速开始)** &nbsp;·&nbsp; **[功能](#功能)** &nbsp;·&nbsp; **[隐私与联网](#隐私与联网)** &nbsp;·&nbsp; **[发布说明](docs/releases/)**

<br>

<img src="docs/images/screenshot-player.jpg" width="880" alt="播放页：指向 nightmares 弹出查词卡片，显示英美音标、词形还原、考研和六级标签、本句中的意思“噩梦”和词典释义；英文字幕下方是模糊的中文译文，右侧面板显示翻译进度 100%">

</div>

<br>

## 适合你吗

看英文原声片，一开中文字幕，眼睛就只盯着中文；全关掉，又总有几句听不懂、看不懂。Language Reactor 这类插件只能用在网页里的流媒体上，本地播放器又不能查词。CineGloss 把这几件事放进一个本地播放器：

- **中文默认看不清**：译文模糊地显示在英文下面。鼠标移过去或按 T 才看清，到下一句又变回模糊。
- **生词当场查**：指向单词就弹出卡片，词典离线内置，不用切出去查。
- **整条字幕带上下文翻译**：附带这部剧的人名、地名译名表，同一个名字前后一致；翻一次缓存下来，下次打开直接用。
- **不为学英语牺牲观感**：基于 libmpv 原画质播放 4K、HDR10、杜比视界；电脑接电视时，用手柄就能完成全部操作。

适合用英文原声看本地片源、想顺便提高英语的人，尤其是备考考研、六级的。

这些情况不太适合：

- 只想看中文字幕：直接用片源自带的中文字幕更省事。
- 用 Mac、iPhone，或者在流媒体网站上看：目前只有 Windows 版和安卓版，播放本机文件和 Jellyfin、Emby 服务器上的影片。
- 不想自己准备 AI 接口：翻译要用你自己的 DeepSeek 或兼容 OpenAI 格式的 API Key，费用由你的账户承担。播放和查词不需要 Key。

## 快速开始

**1 · 安装。** 从 **[Releases](https://github.com/junhao68777-glitch/cine-gloss/releases/latest)** 下载 `CineGloss.App-win-Setup.exe` 并运行。

<sub>需要 Windows 10 1809 及以上的 64 位系统。也可以下载便携版 `CineGloss.App-win-Portable.zip`，解压即用，但不自动更新。安装包没有代码签名，SmartScreen 提示“未知发布者”时，点“更多信息 → 仍要运行”；各文件的 SHA-256 见 Release 页面。安装时可以选安装位置（默认选空间最大的非系统盘，如 `D:\CineGloss`）；设置、缓存和观看记录都存在安装目录的 `data` 文件夹里，卸载时一起删除。便携版的数据在解压目录的 `data` 文件夹里。从 v1.0 升级时，原来 `%LOCALAPPDATA%\CineGloss\` 里的数据会移到安装目录。</sub>

安卓版单独下载：需要 Android 13 及以上、64 位 ARM 处理器的手机或平板。用浏览器打开[安卓版 1.0.0](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/android-v1.0.0)，下载 APK 后点开安装（系统可能要求先允许浏览器安装应用）。下面两步在应用的“设置”里同样操作。

**2 · 添加片源。** 在“设置 → 媒体库”添加存放视频的文件夹。可以再填一个 TMDB API Key 来获取海报和资料；不填就用视频截帧作海报。不建媒体库也行，按 Ctrl+O 直接打开单个文件。

**3 · 接上 AI 翻译。** 在“设置 → AI 翻译”选择 DeepSeek 或兼容 OpenAI 的接口，填入自己的 API Key，点“测试连接”。Key 只保存在本机（Windows 凭据管理器，安卓上用系统 Keystore 加密），软件不内置任何 Key。

然后打开一个视频，点控制栏上的翻译按钮。翻译从当前播放位置开始，可以边看边翻，翻好的句子马上就能显示；整部翻完后，下次打开直接显示译文。

常用按键：

| 操作 | 键盘 | 手柄 |
| --- | --- | --- |
| 看清 / 模糊这一句的中文 | T | A |
| 切换显示模式（原文 → 双语 → 译文） | M | Y |
| 上一句 / 下一句 | A / D | LB / RB |
| 重播这一句 | S | LT |
| 快退 / 快进 | ← / →（5 秒） | 方向键 ← / →（10 秒） |
| 播放 / 暂停 | 空格 | X |
| 查词 | 鼠标指向单词 | 右摇杆移动光标 |
| 右侧面板（字幕列表、翻译） | L | ⧉ 视图键 |

完整按键表在软件的“设置 → 键位”。

## 工作原理

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/how-it-works-dark.svg">
  <img src="docs/images/how-it-works-light.svg" width="880" alt="工作原理：本地视频原画质播放；英文字幕分批发给你的 AI 接口翻译，逐条校验后缓存在本机；观看时字幕以英文为主、按需显示中文，指向单词时查离线词典">
</picture>

查词全程离线，不发任何请求；只有翻译，以及你自己打开的联网搜索，才会访问网络（见[隐私与联网](#隐私与联网)）。

## 功能

下面按 Windows 版介绍；安卓版用点按和手势操作。

### 英文为主，按需看中文

<img src="docs/images/demo-lookup.gif" width="880" alt="演示：鼠标指向模糊的中文，“机器人的记忆已同步并锁定！”变清楚；再指向 synced，弹出 sync 的查词卡片">

| 显示模式 | 屏幕上显示 | 适合 |
| --- | --- | --- |
| 只显示原文（默认） | 英文；中文模糊地显示在下方，指向它时变清楚，按 T 则清楚到这一句结束 | 平时观看 |
| 双语 | 英文在上，中文在下 | 生词多、语速快的片子 |
| 只显示译文 | 中文，使用原文字号 | 只想看懂剧情的时候 |

- 不想看到模糊的那一行，可以在设置里把“原文模式下的译文”改成“按需显示”：按 T 或点“译”才出现。
- 还没翻译的句子不会空着：双语模式下注明“翻译中…”或“未翻译”，只显示译文时改为显示原文并加标签说明。
- 控制栏下方的**句子条**按句显示前后约 1 分钟的字幕，点一段就跳到那一句；也可以设成常驻在画面底部。
- 字幕文件里的手动换行在显示时合并成一行，多人对话仍然分行。
- 设置里可以打开“手动暂停时自动显示译文”。
- 字幕列表跟着显示模式走：只显示原文时只列英文，不会提前看到中文。
- 读取内封字幕轨和外挂 SRT / ASS 字幕。有多条英文轨时，自动选完整的对白字幕，不选只有少量画面文字的强制字幕；ASS 特效字幕可以切到原样模式显示。

### 指词查义

鼠标指向原文单词，约 0.1 秒就弹出卡片，移到下一个词时卡片跟着换，查词时自动暂停（可以关掉）；用手柄时，右摇杆移动查词光标，光标不吸附，指到哪个词就查哪个。考研词画橙色下划线，六级词画蓝色下划线，基础词不画。

比如字幕 “I reckoned you'd never come back.” 中指向 reckoned，卡片从上到下是：

| 卡片内容 | 这个例子里 |
| --- | --- |
| 原形和英美音标 | reckon，英 / 美 ˈrekən |
| 词形还原 | reckoned → reckon |
| 考试标签 | 考研、六级 |
| 本句中 | 这个词在这一句里的意思，翻译这一句时由 AI 一起生成 |
| 词典释义 | vt. 计算, 总计, 估计, 认为, 猜想<br>vi. 数, 计算, 估计, 依赖, 料想 |

- 单词属于句中的短语时（如 looked up 对应 look up），先显示短语和它的释义。
- 人名、地名这类词典里没有的词，显示剧集对照表里的译名。
- 词典数据来自 ECDICT、Britfone 和 CMUdict，随软件打包，离线可用。

### AI 翻译

只有对某个视频点了“开始翻译”才会翻译，不会自动消耗你的额度。翻译时会规划整条字幕轨，再分批发给你配置的模型：

| | |
| :-- | :-- |
| **从正在看的地方开始** | 第一批从当前播放位置开始（默认 40 条），之后每批最多 150 条，同一视频最多 2 批同时进行；每翻好一条就显示一条 |
| **带前后文** | 每批前后各带 10 条只作参考的上下文；换行和斜体等样式标记要和原文一致 |
| **剧集对照表** | 一部剧第一次翻译前，根据 TMDB 资料（可选 DeepSeek 联网搜索）生成人名、地名的中文译名表，同一部剧的各集共用 |
| **逐条校验，局部重试** | 逐条检查编号、样式标记和换行，不合格的只重发那几条；回复被截断时把这一批对半拆开；每批最多自动重试 3 次，失败的批次可以手动重试 |
| **本句释义** | 翻译时一并生成句中难词在这一句里的意思，供查词卡片的“本句中”使用 |
| **缓存与导出** | 译文存在本地，再次打开直接用；可以导出双语 SRT / ASS |
| **看得见过程** | 右侧面板的“翻译”页列出每批的状态、经过的步骤、用量（含思考 tokens）和失败原因 |
| **请求与回复** | 每一批都能打开详情页，看这次请求的时间线、逐条的原文、译文和校验结果，以及原始请求和回复；记录只存在本机，不含 API Key |
| **用你的接口** | 内置 DeepSeek 预设，也可以用任何兼容 OpenAI 格式的接口；在“翻译”页里就能切换模型和思考强度，上下文长度、批次大小在设置里调 |

<img src="docs/images/screenshot-trace.jpg" width="880" alt="请求与回复页：第 2 批第 41–76 条，显示模型、用时、输入输出 tokens，这次请求从组装、发出、接收到逐条校验的时间线，以及发出内容的 token 构成">

### 原画质播放

| | |
| :-- | :-- |
| **视频** | MKV / MP4，H.264、HEVC、AV1，1080p / 4K；输出分辨率等于片源分辨率 |
| **HDR** | HDR10 在 HDR 显示器上按 HDR 显示；杜比视界片源可以正常播放 |
| **音频** | 多声道音频正常下混到耳机或音箱；接 HDMI 功放或电视时，可以开启音频直通 |
| **控制** | 切换音轨和字幕轨，倍速 0.75× 到 1.5×；上一句 / 下一句、重播这一句、单句循环 |
| **记录** | 观看历史和断点续播 |

### 手柄

Xbox 协议的手柄可以完成浏览、播放、查词的全部操作：右摇杆移动查词光标，LB / RB 上一句 / 下一句，方向键 ← / → 快退 / 快进 10 秒，按住 RT 临时 2 倍速。电脑接电视、坐在沙发上看时很方便。

### 海报墙媒体库

添加文件夹后，自动扫描并识别电影和剧集，剧集按季、集分组。填了 TMDB Key 时，会获取海报、片名、简介、评分和角色名，角色名也会用于翻译对照表；没填或获取失败时，用视频截帧作海报。识别错了可以手动搜索，改选正确的影片。首页有轮换大图和继续观看；详情页铺满剧照，显示片名 Logo、导演编剧、带头像的演员表和各集简介。

<img src="docs/images/screenshot-home.jpg" width="880" alt="首页：顶部大图是继续观看的《钢铁之泪》，下面是继续观看一行和最近添加的电影海报">

<img src="docs/images/screenshot-detail.jpg" width="880" alt="电影详情页：《环太平洋》的片名 Logo、标语、简介、演员头像，以及导演、编剧、配乐、上映日期等资料">

## 隐私与联网

CineGloss 没有账号，没有遥测，不统计使用情况。只有下面这些情况会访问网络：

| 什么时候 | 发给谁 | 发送什么 |
| --- | --- | --- |
| 你点“开始翻译”后 | 你在设置里填的 AI 接口 | 分批发送的英文字幕原文，以及片名、简介等剧集资料 |
| 一部剧第一次翻译，而且你打开了“联网搜索剧集资料”并在确认框里同意 | DeepSeek 搜索接口（用同一个 Key） | 只有剧名、年份、季号 |
| 填了 TMDB Key 后，扫描媒体库或手动改选资料 | TMDB | 从文件名识别出的片名和年份，或你手动输入的搜索词 |
| Windows 安装版和安卓版检查更新 | GitHub | 只读取发布列表和版本号；Windows 便携版不检查 |

API Key 在 Windows 上存在凭据管理器里；在安卓上用系统 Keystore 加密后存在应用内，不进系统备份。翻译的请求记录只存在本机，保存前去掉 API Key，可以在“设置 → AI 翻译”里一键删除。播放、查词和已经缓存的译文都不需要联网。

## 从源码构建

<details>
<summary>需要 Windows 10/11 x64、PowerShell 7 和 .NET SDK 10.0.404 或更高的补丁版本</summary>

<br>

SDK 版本见 [global.json](global.json)。在 PowerShell 7 中，从仓库根目录运行：

```powershell
./scripts/Get-Deps.ps1 -Purpose runtime   # 下载并校验 libmpv
./scripts/Build-Dict.ps1                   # 下载词典数据，生成 dict.db
dotnet build source/CineGloss.slnx
./scripts/Start-App.ps1                    # 以 tmp/appdata 作数据目录启动 Debug 构建
```

运行测试前还要生成测试样片：

```powershell
./scripts/Get-Deps.ps1 -Purpose devtool
./scripts/New-TestSamples.ps1 -ToolSource deps
dotnet test --solution source/CineGloss.slnx
```

依赖下载到 `tmp/deps/`，可以用环境变量 `CINEGLOSS_DEPS_DIR` 改到别处。打包和发布流程见 [architecture-release.md](docs/architecture/architecture-release.md)。

技术栈：C# / .NET 10、WinUI 3、libmpv（`gpu-next`）、SQLite、Velopack。

</details>

## 反馈与参与

- 遇到问题或有建议，欢迎提 [Issue](https://github.com/junhao68777-glitch/cine-gloss/issues)。报告播放问题时，附上软件版本、片源的视频编码和字幕格式，更容易定位。
- 想贡献代码的话，请先开 Issue 讨论方向，再提 PR。
- 开发文档都在 `docs/`：

| 文档 | 内容 |
| --- | --- |
| [requirements/](docs/requirements/requirements.md) | 需求与验收标准 |
| [product-design/](docs/product-design/product-design.md) | 界面与交互、[可点击原型](docs/product-design/prototypes/) |
| [architecture/](docs/architecture/architecture.md) | 技术选型与实现 |
| [roadmap/](docs/roadmap/roadmap.md) | 里程碑与开发流程 |
| [status.md](docs/status.md) | 当前状态与未完成事项 |
| [releases/](docs/releases/) | 各版本发布说明 |

如果它帮你多听懂了几句，点个 ⭐ 能让更多人找到它。

## 许可证与致谢

自有代码按 [MIT](LICENSE) 发布。随包的第三方组件及其许可证见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)；libmpv（LGPLv3）的对应源码见 [libmpv-v0.42.0-source](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/libmpv-v0.42.0-source)。

安卓版安装包里第三方组件的许可见应用内“设置 → 关于 → 开源许可”和 [licenses/android/NOTICES.txt](licenses/android/NOTICES.txt)；FFmpeg（LGPL）和 libass 的对应源码见 [android-native-source-r1](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/android-native-source-r1)。

影视资料来自 [TMDB](https://www.themoviedb.org/)；本产品与 TMDB 无隶属关系。词典数据来自 ECDICT、Britfone 和 CMUdict。

截图和演示中的影片是 Tears of Steel（© Blender Foundation | [mango.blender.org](https://mango.blender.org/)，[CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)）；海报墙里其他影片的海报、剧照和资料来自 TMDB，版权归各自权利人。
