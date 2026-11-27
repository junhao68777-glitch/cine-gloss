# 架构：总览

用途：技术选型结果、代码怎么组织、模块边界与接口、存储、安全、打包发布和测试；播放与查词见 [architecture-player.md](architecture-player.md)，翻译见 [architecture-translation.md](architecture-translation.md)。不写需求理由（见 [requirements.md](../requirements.md)）和界面交互（见 [product-design/](../product-design/product-design.md)），不记录进度（见 [status.md](../status.md)）。
更新：2026-11-27，v1.0。

本文各节均为目标规则，尚未实现。选型依据见技术选型任务的 [decisions.md](../tasks/2026-11-27-tech-selection/decisions.md) 和 [research/](../tasks/2026-11-27-tech-selection/research/)。

## 1. 技术栈

| 层 | 选型 | 依据 |
| --- | --- | --- |
| 语言与运行时 | C# / .NET 10，自包含发布 | 核心库可在以后的 .NET for Android 复用（NFR-01，T04） |
| 界面 | WinUI 3（Windows App SDK 1.8，非打包、自包含），MVVM 用 CommunityToolkit.Mvvm | T04；运行时随包分发（C-04） |
| 播放内核 | 官方 libmpv v0.42.0 Windows x64 **LGPL** 版，`vo=gpu-next`、`d3d11-output-mode=composition`，交换链放进 `SwapChainPanel` | T12、T14；详见 [architecture-player.md](architecture-player.md) 第 1 节 |
| Win32 / DXGI / 凭据互操作 | Microsoft.Windows.CsWin32（源生成器，只在编译期使用） | 不引入运行时依赖 |
| 本地数据库 | SQLite，`Microsoft.Data.Sqlite`，手写 SQL | T10 |
| 模型调用 | 官方 `OpenAI` .NET SDK，关闭 SDK 自带重试 | T09、D10 |
| 字幕解析 | 自写 MKV、MP4 文字字幕读取器；SRT/ASS 文本用 `libse`（MIT） | 见 [architecture-player.md](architecture-player.md) 第 3 节 |
| 词典数据 | ECDICT + Britfone + CMUdict，构建时合成只读 SQLite | T05、T15 |
| 手柄 | Windows.Gaming.Input（WGI），XInput 1.4 为备选 | T03、T14 |
| 安装与更新 | Velopack 安装包 + 便携 ZIP，GitHub Release 作更新源；V1 不签名 | T11、D16 |
| 测试 | xUnit，假传输层，不调用真实 API（NFR-04） | T09 |

自有代码使用 MIT 许可证（C-01）。第三方组件清单见第 8 节。

## 2. 解决方案结构

```text
source/
  CineGloss.slnx
  CineGloss.Core/              net10.0；纯逻辑，不依赖界面、平台和网络库
  CineGloss.Infrastructure/    net10.0；SQLite、HTTP 客户端、容器字幕读取、词典查询
  CineGloss.App.Windows/       net10.0-windows；WinUI 3 界面、libmpv 互操作、输入、凭据、DXGI
  CineGloss.DictBuilder/       net10.0 控制台；构建时生成 dict.db
  tests/
    CineGloss.Core.Tests/
    CineGloss.Infrastructure.Tests/
scripts/                       打包、下载并校验 libmpv、生成测试素材
```

依赖方向只能向下：`App.Windows → Infrastructure → Core`。Core 不引用 Infrastructure，Infrastructure 不引用任何 Windows 专用 API。以后的安卓宿主复用 Core 和 Infrastructure，只重写界面、播放引擎适配、输入和凭据（T04）。

### 2.1 Core 的模块

| 命名空间 | 职责 | 对应需求 |
| --- | --- | --- |
| `Subtitles` | `Cue`、`SubtitleTrack` 模型，`ISubtitleSource`，选轨评分，当前条目查找，双语字幕导出 | SUB-01～09、TRN-11 |
| `Translation` | 批次规划、请求构造、响应解析与校验、换行修复、重试与拆分、队列、缓存身份 | TRN 系列 |
| `SeriesContext` | 剧集背景与对照表的准备流程、`ISearchProvider` | TRN-18 |
| `Dictionary` | 分词、词形还原、短语匹配、基础词判断、`IDictionary` | DIC 系列 |
| `Library` | 媒体项模型、`IMediaIdentifier`、文件名识别规则、`IMetadataProvider` | LIB 系列 |
| `Playback` | `IPlaybackEngine`、观看历史和断点续播规则 | PLY-05～11 |
| `Input` | `InputAction`、虚拟光标、吸附与命中、按键映射 | INP 系列 |
| `Abstractions` | `ISecretStore`、`IClock`、仓储接口、设置模型 | TRN-02 |

### 2.2 跨模块接口

以下名称在实现中保持一致，参数可以在开发时细化，但职责不变。

```csharp
// Subtitles
public sealed record Cue(int Index, TimeSpan Start, TimeSpan End, string Text, string? RawAss);
public sealed record SubtitleTrack(string Id, string? Language, string? Title, bool IsForced, SubtitleFormat Format);
public interface ISubtitleSource {
    ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct);
    IAsyncEnumerable<Cue> ReadCuesAsync(string trackId, CancellationToken ct);
}

// 视频来源（NFR-07）：V1 只有 LocalFileVideoSource
public interface IVideoSource {
    string PlaybackUri { get; }                       // 交给播放引擎
    ValueTask<Stream> OpenReadAsync(CancellationToken ct); // 交给容器字幕读取器
    VideoIdentity Identity { get; }                   // 路径、大小、修改时间
}

// 播放引擎：Windows 由 libmpv 实现；Core 只依赖接口
public interface IPlaybackEngine : IAsyncDisposable {
    ValueTask OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct);
    void SetPaused(bool paused); void Seek(TimeSpan position); void SetSpeed(double speed);
    void SelectAudioTrack(string id); void SetEngineSubtitle(string? trackId); // 原样模式才用
    IObservable<PlaybackState> State { get; }         // 位置、时长、暂停、轨道列表、结束
}

// 媒体识别（LIB-05）：V1 只有 FileNameIdentifier；以后加 AI 搜索刮削不改扫描和展示
public interface IMediaIdentifier {
    ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct);
}
public interface IMetadataProvider {   // V1：TMDB；没有 Key 时不注册
    ValueTask<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaIdentification id, CancellationToken ct);
    ValueTask<MediaMetadata> GetAsync(MetadataCandidate candidate, CancellationToken ct);
}

// 模型调用：一次调用就是一次 HTTP 请求，重试只由 Translation 计数
public interface IChatTransport {
    IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, CancellationToken ct);
}
public interface ISearchProvider {     // V1：DeepSeek Search API
    Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct);
}
public sealed record SearchHit(string Title, string Url, string Snippet);

public interface IDictionary {
    LookupResult? Lookup(string surfaceWord);           // 含词形还原、音标、标签、释义
    IReadOnlyList<PhraseMatch> MatchPhrases(IReadOnlyList<Token> sentence);
    bool IsBasicWord(string lemma);
}

public interface ISecretStore {
    string? Read(string key); void Write(string key, string secret); void Delete(string key);
}
```

`ChatRequest`、`ChatStreamUpdate`、批次相关类型见 [architecture-translation.md](architecture-translation.md)。

## 3. 运行时结构

- **界面线程**：WinUI 的调度线程，只做绑定和轻量计算。
- **mpv 事件线程**：一条专用线程循环 `mpv_wait_event`，把属性变化转成 `PlaybackState` 推给界面线程。
- **后台任务**：字幕提取、媒体库扫描、翻译队列、剧集背景准备都是 `Task`，带 `CancellationToken`。
- **翻译队列**：进程内单例。关闭软件时取消全部请求，下次启动不自动继续（TRN-19）。
- **手柄读取**：应用激活时，界面线程上的 60 Hz 定时器读 WGI；失焦时停止并释放持续动作（T03）。

依赖注入用 `Microsoft.Extensions.DependencyInjection`，在 `App.Windows` 启动时组装。没配置 TMDB Key 或搜索服务时不注册对应实现，调用方据此跳过请求（LIB-02、TRN-18）。

## 4. 本地存储

根目录为 `%LOCALAPPDATA%\CineGloss\`，不放安装目录，卸载和更新都不影响它（D15）。

| 路径 | 内容 |
| --- | --- |
| `Data\cinegloss.db` | 主数据库（WAL 模式） |
| `Settings\settings.json` | 非秘密设置：显示模式、字号、手柄速度、模型配置（不含 Key）等 |
| `Cache\posters\`、`Cache\frames\` | TMDB 海报和本地截帧 |
| `Logs\` | 最小诊断日志，按天滚动，保留 7 天 |

词典 `dict.db` 随安装包放在程序目录，只读，随版本更新整体替换。

### 4.1 主数据库

迁移用 `PRAGMA user_version` 加内嵌的顺序 SQL 脚本，启动时在一个事务里升级。主要表如下；字段在开发时按需补充，但表的职责不变。

| 表 | 内容 |
| --- | --- |
| `library_root` | 用户添加的文件夹 |
| `media_item` | 媒体 ID（应用生成）、路径、大小、修改时间、类型、片名、年份、季、集、`series_key`、TMDB ID、海报路径、识别来源 |
| `watch_history` | 媒体 ID、最近观看时间、播放位置、是否看完（PLY-10、PLY-11） |
| `subtitle_track_cache` | 媒体 ID + 轨道 ID → 提取版本、`source_hash`、压缩后的条目 JSON；避免每次打开都扫描整个文件 |
| `media_subtitle_choice` | 每个视频选定的翻译轨和显示设置 |
| `translation_revision` | 修订 ID、`source_hash`、`profile_fingerprint`、`cache_key`、状态（`building`/`ready`/`superseded`）、创建时间 |
| `cue_result` | 修订 ID + 条目序号 → 译文、本句释义 JSON |
| `series_context` | `series_key` + 修订号 → 背景、对照表 JSON、来源、状态 |

缓存身份、修订切换、部分缓存的规则见 [architecture-translation.md](architecture-translation.md) 第 5 节。翻译缓存长期保留，不自动清理（TRN-07）；用户在缓存管理里按视频删除（TRN-15）。清空观看历史只删 `watch_history`。

## 5. 密钥与日志

- 所有 Key（AI、TMDB、搜索）通过 `ISecretStore` 存取。Windows 实现用 Credential Manager：`CRED_TYPE_GENERIC`、`CRED_PERSIST_LOCAL_MACHINE`，`TargetName` 为 `CineGloss/<服务>/<配置 ID>`（T10、D15）。
- Key 只在发请求时读取，不放进设置文件、数据库、日志和异常信息（TRN-02）。
- 日志只写白名单字段：服务名、HTTP 状态码、耗时、错误分类、批次编号和条目序号。不写请求头、请求正文、响应正文、带凭据的 URL 和完整异常对象。`HttpClient` 关闭默认的请求日志。
- 不收集崩溃转储。未处理异常只记录类型名、经过清洗的消息和调用栈。
- TMDB 用 Read Access Token，放在 `Authorization` 头里，不放进 URL（T06）。

## 6. 构建、打包与发布

- **CI**（GitHub Actions，`windows-latest`）：
  - 每次推送和 PR：构建全部项目，运行全部测试。
  - 推送 `v*` tag：执行发布流程（NFR-05）。
- **固定的外部输入**：版本和 SHA-256 写在 `scripts/` 下的锁定文件里，任何一项校验失败都中止构建。
  - libmpv：官方 v0.42.0 `libmpv-v0.42.0-x86_64-w64-mingw32-lgpl.zip`，只取 `libmpv-2.dll` 和压缩包内的许可文件，不带 libbluray 的 JAR。
  - 词典数据：ECDICT 提交 `39cfb9672c0906b63569e0453c2e6abfb9ab182a` 的 `ecdict.csv`、Britfone 3.0.1、CMUdict 固定提交；由 `CineGloss.DictBuilder` 生成 `dict.db`。
- **发布流程**：
  1. `dotnet publish` 自包含 win-x64；
  2. 把 `libmpv-2.dll`、`dict.db`、`LICENSE`、`THIRD-PARTY-NOTICES.md` 及其引用的 `licenses/` 目录（LGPLv3、GPLv3、Apache-2.0 全文，Windows App SDK 条款，.NET 运行时声明，libmpv 原始许可文件）放进发布目录；
  3. `vpk pack` 生成安装包和更新包，另打一个便携 ZIP；
  4. 上传到 GitHub Release，附各资产的 SHA-256。
- **自动更新**：启动后台检查 GitHub Release；“关于”页可手动检查。有新版时提示，用户确认后下载并在重启时安装（D16）。
- **便携版**：同一发布目录的 ZIP，不带更新功能，数据仍在 `%LOCALAPPDATA%\CineGloss\`。
- **libmpv 的 LGPL 义务**：`libmpv-2.dll` 保持独立、可替换。Release 里附该 DLL 的对应源码获取方式；准备源码属于发布前事项，见 [status.md](../status.md)。

## 7. 测试策略

| 层 | 做法 |
| --- | --- |
| Core | 单元测试覆盖批次规划、校验、换行修复、重试与拆分、缓存身份、文件名识别、选轨评分、分词与短语匹配、光标吸附。模型响应用固定 JSON 夹具，经假 `IChatTransport` 返回，包括截断、缺 ID、乱序、429 等情形。 |
| Infrastructure | SQLite 用临时文件库测迁移和仓储；MKV、MP4 读取器用 `scripts/` 生成的合成样片（自写台词，不含影视字幕原文，C-02）；HTTP 客户端用假 `HttpMessageHandler`。 |
| App.Windows | 不做界面自动化。每次涉及播放、HDR、手柄的改动，按手动检查清单在真机验证；清单在开发阶段写进 `docs/tasks/`。 |

测试不调用任何真实 API，也不需要 Key（NFR-04）。

## 8. 第三方组件

每一项都已写进根目录的 [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)，附许可证全文或随包全文的位置（C-04）。

| 组件 | 许可证 | 分发方式 |
| --- | --- | --- |
| .NET 运行时 | MIT | 随自包含发布 |
| Windows App SDK 运行时 | Microsoft 再分发条款 | 随包；发布前核准条款 |
| libmpv v0.42.0 LGPL 版（含 FFmpeg、libass、libplacebo 等） | LGPLv3 | 独立 DLL，附对应源码获取方式 |
| CommunityToolkit.Mvvm、Microsoft.Extensions.DependencyInjection | MIT | NuGet |
| Microsoft.Data.Sqlite / SQLitePCLRaw / SQLite | MIT / Apache-2.0 / 公有领域 | NuGet |
| OpenAI .NET SDK | MIT | NuGet |
| libse | MIT | NuGet |
| Velopack | MIT | NuGet + 安装器 |
| ECDICT | MIT（数据来源按 T05 注明） | 合成进 `dict.db` |
| Britfone | MIT | 合成进 `dict.db` |
| CMUdict | BSD 式 | 合成进 `dict.db` |
| xUnit | Apache-2.0 | 只用于测试，不分发 |

新增依赖前先确认许可证允许随 MIT 项目分发，再补进本表。

## 9. 为以后预留的扩展点

| 扩展 | 接入位置 | V1 状态 |
| --- | --- | --- |
| OCR、语音识别字幕（SUB-05、SUB-06） | 新的 `ISubtitleSource` 实现，输出同样的 `Cue` | 只有接口 |
| 远程视频来源（SRC-01、NFR-07） | 新的 `IVideoSource` 实现 | 只有本地文件 |
| AI 搜索刮削（LIB-05） | 新的 `IMediaIdentifier`，排在 `FileNameIdentifier` 之后 | 只有接口 |
| 第二家搜索服务 | 新的 `ISearchProvider` | 只有 DeepSeek |
| 安卓（S3） | 复用 Core、Infrastructure，新写宿主和 `IPlaybackEngine` 适配 | 安卓立项时选播放内核（T04） |
| 多端同步（SYN-01） | 以 `cache_key` 和媒体身份为同步单位 | 不做 |
