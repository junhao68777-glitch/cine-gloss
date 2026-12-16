# 架构：总览

用途：技术选型结果、代码怎么组织、模块边界与接口、存储、安全和测试；播放见 [architecture-player.md](architecture-player.md)，输入见 [architecture-input.md](architecture-input.md)，媒体库见 [architecture-library.md](architecture-library.md)，查词见 [architecture-lexicon.md](architecture-lexicon.md)，翻译见 [architecture-translation.md](architecture-translation.md)，翻译缓存见 [architecture-translation-cache.md](architecture-translation-cache.md)，参考译文见 [architecture-translation-reference.md](architecture-translation-reference.md)，构建、发布与更新见 [architecture-release.md](architecture-release.md)，安卓见 [architecture-android.md](architecture-android.md)。不写需求理由（见 [requirements.md](../requirements/requirements.md)）和界面交互（见 [product-design/](../product-design/product-design.md)），不记录进度（见 [status.md](../status.md)）。
更新：2026-12-16，v1.21（安卓改指 architecture-android.md；v1.20 第 4.1 节记录参考选择和缓存字段；v1.19 第 4.1 节更新 media_translation 的按轨主键和字段；v1.18 第 4.1 节加参考选择表和参考译文相关列（TRN-24，目标规则）；v1.17 第 4.1 节删除翻译缓存的规则移到 architecture-translation-cache.md；v1.16 用途行加 architecture-input.md 链接；v1.15 第 4 节数据根目录改为跟着安装位置走、v1.0 数据迁移；第 2 节加安装程序项目；v1.14 写 M7 计划时把第 6、8 节移到 architecture-release.md，补设置的外观项和删除翻译缓存的规则；v1.13 为改写媒体识别与资料接口、媒体库表、TMDB Key 规则）。

选型依据见技术选型任务的 [decisions.md](../tasks/2026-11-27-tech-selection/decisions.md) 和 [research/](../tasks/2026-11-27-tech-selection/research/)。

## 1. 技术栈

已实现（M0～M7）。

| 层 | 选型 | 依据 |
| --- | --- | --- |
| 语言与运行时 | C# / .NET 10，自包含发布 | 核心库由 .NET for Android 复用（NFR-01，T04） |
| 界面 | WinUI 3（Windows App SDK 1.8，非打包、自包含），MVVM 用 CommunityToolkit.Mvvm | T04；运行时随包分发（C-04） |
| 播放内核 | 官方 libmpv v0.42.0 Windows x64 **LGPL** 版，`vo=gpu-next`、`d3d11-output-mode=composition`，交换链放进 `SwapChainPanel` | T12、T14；详见 [architecture-player.md](architecture-player.md) 第 1 节 |
| Win32 / DXGI / 凭据互操作 | Microsoft.Windows.CsWin32（源生成器，只在编译期使用） | 不引入运行时依赖 |
| 本地数据库 | SQLite，`Microsoft.Data.Sqlite`，手写 SQL | T10 |
| 模型调用 | BCL `HttpClient` + 自写 SSE 解析，传输层不重试 | T09、D10、M4 计划 |
| 字幕解析 | 自写 MKV、MP4 读取器和 SRT、ASS 解析 | 见 [architecture-player.md](architecture-player.md) 第 3 节 |
| 词典数据 | ECDICT + Britfone + CMUdict，构建时合成只读 SQLite | T05、T15 |
| 手柄 | Windows.Gaming.Input（WGI），XInput 1.4 为备选 | T03、T14 |
| 安装与更新 | Velopack 安装包 + 便携 ZIP，GitHub Release 作更新源；V1 不签名 | T11、D16 |
| 测试 | xUnit v3，经 Microsoft Testing Platform 由 `dotnet test` 运行；假传输层，不调用真实 API（NFR-04） | T09 |

自有代码使用 MIT 许可证（C-01）。第三方组件清单见 [architecture-release.md](architecture-release.md) 第 8 节。

## 2. 解决方案结构

项目划分、依赖方向与 2.0～2.2 的类型和接口已实现（M0～M7）。

```text
source/
  CineGloss.slnx
  CineGloss.Core/              net10.0；纯逻辑，不依赖界面、平台和网络库
  CineGloss.Infrastructure/    net10.0；SQLite、HTTP 客户端、libmpv 绑定与 MpvPlaybackEngine、容器字幕读取、词典查询
  CineGloss.Presentation/      net10.0；ViewModel 与页面状态机，只引用 Core 和 CommunityToolkit.Mvvm
  CineGloss.App.Windows/       net10.0-windows；WinUI 3 页面、交换链挂接、DXGI、WGI 手柄、凭据、依赖注入组装
  CineGloss.DictBuilder/       net10.0 控制台；构建时生成 dict.db
  CineGloss.Installer/         net10.0-windows WPF；单文件安装程序，不引用其他项目（architecture-release.md 第 10 节）
  tests/                       每个测试项目随它的第一批测试建立，不建空项目
    CineGloss.Core.Tests/
    CineGloss.Infrastructure.Tests/
    CineGloss.Presentation.Tests/
    CineGloss.DictBuilder.Tests/
    CineGloss.Installer.Tests/
scripts/                       锁定文件、下载并校验外部输入、生成测试样片、打包
```

依赖方向只能向下：

```text
App.Windows → Presentation   → Core
App.Windows → Infrastructure → Core
```

- Core 不引用其他项目；Presentation 不引用 Infrastructure 和任何 WinUI 类型；Infrastructure 不引用任何 Windows 专用 API。用一个测试检查各程序集的引用，违反时测试失败。
- libmpv 的 C API 不是 Windows 专用的，所以 P/Invoke 绑定、事件线程和 `MpvPlaybackEngine` 放在 Infrastructure，按平台加载对应的动态库；只有交换链挂接和 DXGI 留在 App.Windows。
- 安卓宿主复用 Core、Infrastructure 和 Presentation，见 [architecture-android.md](architecture-android.md)。

### 2.0 Presentation 与 App.Windows 的分工

| 项目 | 放什么 |
| --- | --- |
| Presentation | 播放页 ViewModel（当前条目、显示模式、单句译文规则、控制栏淡出、观看 / 菜单状态和返回顺序）；翻译过程面板（主按钮状态、批次筛选）；查词卡片的内容组装；浏览页和设置页的 ViewModel；导航返回栈。另定义 `IUiDispatcher`（后台事件切回界面线程）和 `ITimer`（淡出、悬停延迟），测试里用立即执行的调度器和可手动推进的假时钟 |
| App.Windows | XAML 页面；`SwapChainPanel` 挂接与缩放；DXGI 读 HDR 状态；用 `TextPointer` 生成单词命中表；WGI 读取并转成 `InputAction`；Credential Manager；系统文件选择框；依赖注入组装 |

### 2.1 Core 的模块

| 命名空间 | 职责 | 对应需求 |
| --- | --- | --- |
| `Subtitles` | `Cue`、`SubtitleTrack` 模型，`ISubtitleSource`，选轨评分，当前条目查找，双语字幕导出 | SUB-01～09、TRN-11 |
| `Translation` | 批次规划、请求构造、响应解析与校验、换行修复、重试与拆分、队列、缓存身份、`Tracing` 请求记录（索引表 `request_trace`） | TRN 系列 |
| `SeriesContext` | 剧集背景与对照表的准备流程、`ISearchProvider` | TRN-18 |
| `Lexicon` | 分词、词形还原、短语匹配、基础词判断、`ILexicon`（不叫 `Dictionary`，避免与 `System.Collections.Generic.Dictionary<,>` 冲突） | DIC 系列 |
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
public sealed record SubtitleReadResult(
    IReadOnlyDictionary<string, IReadOnlyList<Cue>> Cues,
    IReadOnlyDictionary<string, string> Failures,
    string Method);
public interface ISubtitleSource {
    ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct);
    ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct);
}
public interface ISubtitleSourceFactory {
    ISubtitleSource Create(IVideoSource video);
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
    void SetVolume(double volume);
    void SelectAudioTrack(string id);
    void SetEngineSubtitle(string? trackId, bool visible);
    void AddSubtitleFile(string path);
    void SetLoop(TimeSpan? start, TimeSpan? end);
    IObservable<PlaybackState> State { get; }         // 位置、时长、暂停、轨道列表、结束
}

// 媒体识别（LIB-05）：V1 只有 FileNameMediaIdentifier；以后加 AI 搜索刮削不改扫描和展示
public interface IMediaIdentifier {
    int Version { get; }
    ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct);
}
public interface IMetadataProvider {   // V1：TMDB；没有 Key 时不发请求。其余成员见 architecture-library.md 第 5 节
    Task<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaKind kind, string query, int? year, CancellationToken ct);
    Task<MediaMetadata> GetAsync(MediaKind kind, int tmdbId, CancellationToken ct);
}

// 模型调用：一次调用就是一次 HTTP 请求，重试只由 Translation 计数
public interface IChatTransport {
    IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, CancellationToken ct);
}
public interface ISearchProvider {     // V1：DeepSeek Search API
    Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct);
}
public sealed record SearchHit(string Title, string Url, string Snippet);

public interface ILexicon {                            // 类型与规则见 architecture-lexicon.md
    LookupResult? Lookup(string surfaceWord);           // 含词形还原、音标、标签、释义；null = 未收录
    SentenceAnalysis Analyze(IReadOnlyList<TextSegment> segments);  // 一句的单元和短语
    bool IsBasicWord(string lemma);
}

public interface ISecretStore {
    string? Read(string key); void Write(string key, string secret); void Delete(string key);
}
```

`ChatRequest`、`ChatStreamUpdate`、批次相关类型见 [architecture-translation.md](architecture-translation.md)。

## 3. 运行时结构

已实现（M0～M7）。

- **界面线程**：WinUI 的调度线程，只做绑定和轻量计算。
- **mpv 事件线程**：一条专用线程循环 `mpv_wait_event`，把属性变化转成 `PlaybackState` 推给界面线程。
- **后台任务**：字幕提取、媒体库扫描、翻译队列、剧集背景准备都是 `Task`，带 `CancellationToken`。
- **翻译队列**：进程内单例。关闭软件时取消全部请求，下次启动不自动继续（TRN-19）。
- **手柄读取**：应用激活时，界面线程上的 60 Hz 定时器读 WGI；失焦时停止并释放持续动作（T03）。

依赖注入用 `Microsoft.Extensions.DependencyInjection`，在 `App.Windows` 启动时组装。没配置 TMDB Key 时 TMDB 实现不发请求（LIB-02）；搜索由背景准备按设置判断（TRN-18）。

## 4. 本地存储

根目录、主数据库迁移、全部主表、`Cache\posters\`、`Cache\frames\`、`settings.json`、日志已实现（M1～M6）。

根目录跟着安装位置走（NFR-08，取代 D15 的“数据与安装目录分开”）：`AppDataPaths.ResolveAndMigrate` 依次取环境变量 `CINEGLOSS_DATA_DIR`（开发和测试用，如 `<仓库>\tmp\appdata\`）、Velopack 根目录下的 `data\`（安装版为安装目录，便携版为解压目录；由 `App.Windows` 的 `VelopackInstallRoot` 读 `VelopackLocator`）、`%LOCALAPPDATA%\CineGloss\`（未经 Velopack 安装的开发构建，也是 v1.0 的数据位置）。更新只替换 `current\`，不动 `data\`；卸载删除整个安装目录，数据一起删除。

v1.0 升级：安装版启动时 `data\` 不存在而 `%LOCALAPPDATA%\CineGloss\` 有文件，就把整个文件夹移成 `data\`（同盘一次改名），日志记 `data.migrate result=moved`；移动失败（跨盘或文件被占用）时本次继续用旧位置并记 `result=failed`，下次启动再试。便携版不迁移。新安装由安装程序处理旧数据（[architecture-release.md](architecture-release.md) 第 10 节）：选了“把已有数据移到这里”就移入 `data\`，否则建空的 `data\`，App 因此不再迁移。

| 路径 | 内容 |
| --- | --- |
| `Data\cinegloss.db` | 主数据库（WAL 模式） |
| `Settings\settings.json` | 非秘密设置：主题、减少动画、显示模式、字号、手柄速度、模型配置（不含 Key）等 |
| `Cache\posters\`、`Cache\frames\` | TMDB 海报和本地截帧 |
| `Logs\` | 最小诊断日志，按天滚动，保留 7 天 |

词典 `dict.db` 随安装包放在程序目录，只读，随版本更新整体替换；表结构见 [architecture-lexicon.md](architecture-lexicon.md) 第 7 节。

### 4.1 主数据库

迁移用 `PRAGMA user_version` 加内嵌的顺序 SQL 脚本，启动时在一个事务里升级。主要表如下；字段在开发时按需补充，但表的职责不变。

| 表 | 内容 |
| --- | --- |
| `library_root`、`library_title`、`library_episode_name` | 文件夹、作品（TMDB 绑定与资料）、集名，见 [architecture-library.md](architecture-library.md) 第 1 节 |
| `media_item` | 媒体 ID（应用生成）、完整路径、大小、修改时间、标题、创建时间、识别结果、`series_key`、所属文件夹、作品、是否缺失、截帧与技术信息 |
| `watch_history` | 媒体 ID、最近观看时间、播放位置、是否看完（PLY-10、PLY-11） |
| `subtitle_track_cache` | 媒体 ID + 轨道 ID → 提取版本、`source_hash`、压缩后的条目 JSON；避免每次打开都扫描整个文件 |
| `media_subtitle_choice` | 每个视频选定的翻译轨和显示设置 |
| `media_reference_choice` | 每个视频选定的参考译文轨或“不使用参考”；没有记录时自动选择（见 [architecture-translation-reference.md](architecture-translation-reference.md) 第 5 节） |
| `media_translation` | 媒体 ID + 轨道 ID → `source_hash`、字幕轨简称、链接时间。按它查视频和字幕轨的翻译状态。另存最近一次开始翻译时的参考指纹（TRN-24） |
| `translation_revision` | 修订 ID、`source_hash`、`profile_fingerprint`、`cache_key`、锁定的对照表修订（`series_key` + 修订号，可为空）、状态（`building`/`ready`/`superseded`）、创建时间、参考指纹和参考轨标签（不带参考为空） |
| `cue_result` | 修订 ID + 条目序号 → 译文、本句释义 JSON和 `source`（沿用官方或自己翻，不带参考为空） |
| `series_context` | `series_key` + 修订号 → 背景、对照表 JSON、来源、状态 |

缓存身份、修订切换、部分缓存的规则见 [architecture-translation-cache.md](architecture-translation-cache.md) 第 1、2 节。翻译缓存长期保留，不自动清理（TRN-07）；清空观看历史只删 `watch_history`。

按视频删除翻译缓存（TRN-15）和按字幕轨分别翻译（TRN-23）的规则见 [architecture-translation-cache.md](architecture-translation-cache.md) 第 3、4 节。

## 5. 密钥与日志

- 所有 Key（AI、TMDB、搜索）通过 `ISecretStore` 存取。Windows 实现用 Credential Manager：`CRED_TYPE_GENERIC`、`CRED_PERSIST_LOCAL_MACHINE`，`TargetName` 为 `CineGloss/<服务>/<配置 ID>`（T10、D15）；DeepSeek 搜索复用 `CineGloss/ai/default`。
- Key 只在发请求时读取，不放进设置文件、数据库、日志和异常信息（TRN-02）。
- 日志只写白名单字段：服务名、HTTP 状态码、耗时、错误分类、批次编号和条目序号。不写请求头、请求正文、响应正文、带凭据的 URL 和完整异常对象。`HttpClient` 关闭默认的请求日志。
- 不收集崩溃转储。未处理异常只记录类型名、经过清洗的消息和调用栈。
- TMDB 的 v4 读访问令牌放 `Authorization` 头；v3 API Key 只能放查询参数 `api_key`，所以 TMDB 请求的 URL 和请求头都不写日志（M6 规划时改定）。

## 6. 构建、打包与发布

CI、锁定的外部输入、发布流程、随包许可文件、libmpv 对应源码、自动更新、安装位置和便携版见 [architecture-release.md](architecture-release.md)。

## 7. 测试策略

已实现（M0～M7）。

| 层 | 做法 |
| --- | --- |
| Core | 单元测试覆盖批次规划、校验、换行修复、重试与拆分、缓存身份、文件名识别、选轨评分、分词与短语匹配、光标吸附。模型响应用固定 JSON 夹具，经假 `IChatTransport` 返回，包括截断、缺 ID、乱序、429 等情形。另有一个测试检查第 2 节的项目依赖方向。 |
| Infrastructure | SQLite 用临时文件库测迁移和仓储；MKV、MP4 读取器用 `scripts/` 生成的合成样片（自写台词，不含影视字幕原文，C-02）；HTTP 客户端用假 `HttpMessageHandler`（含不带 `Cues` 的副本）；header stripping 压缩用测试里构造的 EBML 块覆盖；`MpvPlaybackEngine` 用合成样片在 `vo=null`、`ao=null` 下做集成测试（打开、时长、轨道、跳转、切轨、倍速）。 |
| Presentation | 用立即执行的 `IUiDispatcher` 和假 `ITimer` 测 ViewModel 与页面状态机：显示模式、单句译文、控制栏淡出、返回顺序、翻译主按钮状态、查词卡片内容。 |
| DictBuilder | 测音标转换与重音位置、英式拼写转美式、读取、合并与写库；全量词典的覆盖率和耗时用显式测试。 |
| Installer | 用假磁盘、假 Velopack 安装器和临时目录测位置规则、内嵌数据读取、暂存与恢复数据、移动旧数据；真实安装、重装、卸载由 `scripts/Test-InstallerScenarios.ps1` 在本机验证。 |
| App.Windows | 不做界面自动化。每次涉及播放、HDR、手柄的改动，按手动检查清单在真机验证；清单写进各里程碑的 `docs/tasks/<日期>-m<N>-<名称>/acceptance.md`（见 [roadmap.md](../roadmap/roadmap.md)）。 |

测试不调用任何真实 API，也不需要 Key（NFR-04）。

## 8. 第三方组件

清单、许可证和分发方式见 [architecture-release.md](architecture-release.md) 第 8 节。

## 9. 为以后预留的扩展点

已实现（M0～M7）。

| 扩展 | 接入位置 | V1 状态 |
| --- | --- | --- |
| OCR、语音识别字幕（SUB-05、SUB-06） | 新的 `ISubtitleSource` 实现，输出同样的 `Cue` | 只有接口 |
| 远程视频来源（SRC-01、NFR-07） | `ServerVideoSource`，见 [媒体服务器](architecture-sources.md)、[媒体服务器同步与进度](architecture-sources-sync.md) | 已接入 Jellyfin、Emby |
| AI 搜索刮削（LIB-05） | 新的 `IMediaIdentifier`，排在 `FileNameIdentifier` 之后 | 只有接口 |
| 第二家搜索服务 | 新的 `ISearchProvider` | 只有 DeepSeek |
| 安卓（S3） | 新宿主 `CineGloss.App.Android`，见 [architecture-android.md](architecture-android.md) | 目标规则，尚未实现 |
| 多端同步（SYN-01） | 以 `cache_key` 和媒体身份为同步单位 | 不做 |
