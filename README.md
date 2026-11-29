# CineGloss

一个帮你看英文原声影视的 Windows 播放器：平时只显示英文字幕，看不懂时一键显示这句的中文，指向生词即可查释义。

[![最新版本](https://img.shields.io/github/v/release/junhao68777-glitch/cine-gloss)](https://github.com/junhao68777-glitch/cine-gloss/releases/latest)
[![许可证](https://img.shields.io/github/license/junhao68777-glitch/cine-gloss)](LICENSE)

## 功能

- **英文为主，按需看中文**：默认只显示英文字幕；卡住时按 T（手柄 A）显示当前这一句的中文，再按一次隐藏。也可设成手动暂停时自动显示，或切换到双语、只看译文。支持内封和外挂 SRT / ASS 字幕。
- **指词查义**：鼠标或手柄指向单词，即显示音标、释义、词形还原、短语和本句释义，考研 / 六级词有下划线标记；词典离线内置。
- **AI 翻译**：对每个视频手动点“开始翻译”，用你自己的 DeepSeek 或兼容 OpenAI 格式的接口把英文字幕整条译成中文；带上下文分批翻译、失败局部重试、剧集人名术语对照表，译文本地缓存，可导出双语 SRT / ASS。
- **原画质播放**：基于 libmpv 播放本地 MKV / MP4（H.264、HEVC、AV1，1080p / 4K，HDR10 与杜比视界），不降低画质；音轨、字幕轨、倍速切换，按句跳转、单句循环，断点续播；可开启多声道音频直通。
- **手柄操作**：Xbox 协议手柄可完成浏览、播放、查词全部操作，适合电脑接电视时使用。
- **海报墙媒体库**：扫描文件夹，自动识别电影和剧集并分组；可选接入 TMDB 获取海报和资料，未配置时用视频截帧作海报。
- 浅色 / 深色主题，安装版自动检查更新。

## 下载与安装

系统要求：Windows 10 1809 及以上，64 位。

从 [Releases](https://github.com/junhao68777-glitch/cine-gloss/releases/latest) 下载：

| 文件 | 说明 |
| --- | --- |
| `CineGloss.App-win-Setup.exe` | 安装版，装到 `%LOCALAPPDATA%\CineGloss.App\`，自动检查更新 |
| `CineGloss.App-win-Portable.zip` | 便携版，解压即用，不检查更新 |

安装包未做代码签名，Windows SmartScreen 可能提示“未知发布者”，点“更多信息 → 仍要运行”即可。各文件的 SHA-256 见 Release 页面。两种版本的设置、缓存和观看记录都保存在 `%LOCALAPPDATA%\CineGloss\`。

## 开始使用

1. 在“设置 → 媒体库”添加存放视频的文件夹。
2. 要用 AI 翻译：在“设置 → AI 翻译”选择 DeepSeek 或兼容 OpenAI 的接口，填入自己的 API Key 并“测试连接”。Key 保存在 Windows 凭据管理器中。软件不内置任何 Key，翻译费用由你的接口账户承担。
3. 可选：在“设置 → 媒体库”填入 TMDB API Key，获取海报和影视资料。
4. 打开视频，点控制栏的翻译按钮开始翻译；已经翻译完的视频再次打开时直接显示译文。

键盘和手柄按键可在“设置 → 手柄 → 按键表”里查看。

## 从源码构建

需要 Windows 10/11 x64 和 [.NET SDK 10.0.404](global.json) 或更高的补丁版本。在 PowerShell 7 中，从仓库根目录运行：

```powershell
./scripts/Get-Deps.ps1 -Purpose runtime   # 下载并校验 libmpv
./scripts/Build-Dict.ps1                   # 下载词典数据，生成 dict.db
dotnet build source/CineGloss.slnx
./scripts/Start-App.ps1                    # 以 tmp/appdata 作数据目录启动 Debug 构建
```

运行测试前还需要生成测试样片：

```powershell
./scripts/Get-Deps.ps1 -Purpose devtool
./scripts/New-TestSamples.ps1 -ToolSource deps
dotnet test --solution source/CineGloss.slnx
```

依赖下载到 `tmp/deps/`，可用环境变量 `CINEGLOSS_DEPS_DIR` 改到别处。打包和发布流程见 [architecture-release.md](docs/architecture/architecture-release.md)。

## 文档

| 文档 | 内容 |
| --- | --- |
| [requirements.md](docs/requirements.md) | 需求与验收标准 |
| [product-design/](docs/product-design/product-design.md) | 界面与交互、[可点击原型](docs/product-design/prototypes/) |
| [architecture/](docs/architecture/architecture.md) | 技术选型与实现 |
| [roadmap.md](docs/roadmap.md) | 里程碑与开发流程 |
| [status.md](docs/status.md) | 当前状态与未完成事项 |
| [releases/](docs/releases/) | 各版本发布说明 |

技术栈：C# / .NET 10、WinUI 3、libmpv（`gpu-next`）、SQLite、Velopack。

## 许可证

自有代码按 [MIT](LICENSE) 发布。随包的第三方组件及其许可证见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)；libmpv（LGPLv3）的对应源码见 [libmpv-v0.42.0-source](https://github.com/junhao68777-glitch/cine-gloss/releases/tag/libmpv-v0.42.0-source)。

影视资料来自 [TMDB](https://www.themoviedb.org/)；本产品与 TMDB 无隶属关系。词典数据来自 ECDICT、Britfone 和 CMUdict。
