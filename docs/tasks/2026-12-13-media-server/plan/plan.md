# 接入 Jellyfin、Emby 媒体服务器实施计划

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪实施进度，完成一步即勾选；每个任务做完只填写其“结果”行。计划记录决定和结论，不记录执行过程：命令输出、测试清单、逐轮经过留在 git 提交和日志文件里，计划只引用路径。写完计划不自动执行；用户要求“按计划执行”后，本计划“执行授权”节列出的操作视为已授权，执行者从第一个任务连续做到最后一个。计划不授予子代理或授权清单以外的外部操作权限。

**目标：** 在设置里连接局域网里的 Jellyfin 或 Emby 服务器（自动发现或手动输入地址，用户名密码登录，选媒体库）。服务器上的电影和剧集与本地影片合在一起出现在浏览页、搜索和最近观看里，同一个 TMDB 条目合成一张卡片。播放服务器上的原始文件，不转码；内封和外挂字幕都能翻译、查词，字幕相同时与本地共用译文。播放进度和“已看”与服务器双向同步，离线时保留条目并标“离线”，恢复后补写进度。

**架构：** Core 新增命名空间 `MediaServers`：服务器与条目的数据类型、客户端接口、服务器状态表，以及三段纯逻辑（作品归属 `TitleMergePlanner`、进度冲突 `ProgressConflictResolver`、选哪一份播放 `PlaybackCopyPicker`）。Infrastructure 新增手写的 HTTP 客户端，两家共用基类，路由和认证头分开；还有可定位的 `HttpRangeStream`、`ServerVideoSource`、`ServerSubtitleSource`、同步服务和播放上报。服务器条目写进现有的 `media_item`，`path` 为 `cinegloss-server://<服务器 Id>/<条目 ID>`。所以观看历史、字幕缓存、翻译链接的代码都不改，现有的 MKV/MP4 读取器通过 HTTP 分段读内封字幕。同步排进媒体库扫描的串行队列，共用顶栏扫描标记。Presentation 和 App.Windows 加设置页的服务器小节、连接对话框、详情页来源行、离线标记、重连和提示条。

**技术栈：** .NET SDK 10.0.404；WinUI 3（`Microsoft.WindowsAppSDK.WinUI` 1.8.260803003）；`CommunityToolkit.Mvvm` 8.4.2；`Microsoft.Data.Sqlite`；测试用 `xunit.v3` 4.0.3（版本见 `source/Directory.Packages.props`）。HTTP 用 BCL 的 `HttpClient` 和 `System.Text.Json` 源生成。**不新增 NuGet 包。**

**规格：**

- 需求：`docs/requirements.md` 第 4.7 节 SRC-01（验收标准）、场景 S4。
- 界面：`docs/product-design/product-design-sources.md` UX-SRC-01～25；原型 `docs/product-design/prototypes/sources.html`；首页空状态 `product-design.md` UX-NAV-10；扫描标记 UX-BRW-14。
- 技术方案：`docs/architecture/architecture-sources.md`（以下简称“方案”）。T01 按本计划“规格依据”的几处细化改写方案，并把它拆成两份。
- 翻译缓存按字幕文本共用：`docs/architecture/architecture-translation-cache.md` 第 2 节。
- 以上路径都相对执行目录。需求、产品设计、技术方案三份规格还没有进 `main`，只在任务分支的两个文档提交里（提交标题 `docs: design Jellyfin and Emby media server sources` 和 `docs: add media server technical design`）；执行开始时怎样把它们带进执行目录，见“执行交接约定”的“开始执行”。

**计划形式：** 单文件计划，无附录。

**执行方式：** 当前会话串行执行（默认）。T02～T09 依次依赖前面任务定义的接口；T05、T06、T07 写入边界大体分开，但都要改依赖注入组装（`AppServices.cs`）和 `IMediaServerClient`，而且每个任务的工作量与并行的冷启动开销相当，所以不并行。

**原项目根：** `E:\watch`

**执行目录：** `E:\watch\tmp\worktrees\media-server`（原项目根下已被 Git 忽略的 `tmp/`，与项目里其他 worktree 同处；建立方式见“执行交接约定”）

**任务分支与基线：** `feat/media-server`；初始基线 `74245b6`，交付基线 `62f8094`。

**本计划：** 规划时写在 `E:\watch-sources\docs\tasks\2026-12-13-media-server\plan\plan.md`（规划用的 worktree，任务分支 `feat/media-server`）；执行开始后以执行目录下同一相对路径 `docs\tasks\2026-12-13-media-server\plan\plan.md` 为准

**创建时间：** 2026-12-13 17:20（UTC+08:00）

**计划状态：** 已完成（2026-12-13，T10 提交 `2aa9b86`），[草稿 PR #77](https://github.com/junhao68777-glitch/cine-gloss/pull/77)。

## 规格依据

方案和产品设计已经写清的规则不在这里重复，各任务按章节引用。本节只记录写计划时核实的事实，以及对方案的几处细化（T01 写回方案）。

### A. 核实的事实（2026-12-13）

- **规格的位置**：见文件头“规格”最后一条。规划时这两个提交在 `origin/main` 的 v1.4.0 之上。
- **执行目录的不入库输入**：worktree 只含入库文件，`tmp/` 为空。构建要依赖目录（`source/Directory.Build.props` 读环境变量 `CINEGLOSS_DEPS_DIR`），测试要样片（`TestPaths.SamplesDir` 是 `<仓库>/tmp/samples`，仓库根按 `source/CineGloss.slnx` 向上找）。获取方式见“全局约束”。
- **现有接口**：
  - `IVideoSource { string PlaybackUri; ValueTask<Stream> OpenReadAsync(ct); VideoIdentity Identity }`，`IVideoSourceFactory.TryCreate(string path)`，实现是 `LocalFileVideoSourceFactory`（`AppServices.cs` 注册）。
  - `PlaybackLauncher.Prepare(path, fromStart)` 只返回 `Ready` 或 `MissingFile`。`App.OpenPathAsync` 在 `MissingFile` 时弹“找不到源文件”。
  - `LocalSubtitleSource` 按 `Identity.Path` 的扩展名选 MKV 或 MP4 读取器，外挂字幕由 `ExternalSubtitleFinder.Find` 找。`PlayerSubtitles.SyncEngine` 对外挂轨调用 `engine.AddSubtitleFile(track.ExternalPath)`（ASS 原样模式需要本地文件路径）。
  - `MatroskaSubtitleReader.Read` 是同步方法，在传入的 `Stream` 上按 `Cues` 定位。
  - `WatchProgressTracker` 在暂停、结束、`Stop()` 和每 5 秒保存进度，由 `PlayerPage.xaml.cs` 构造。
  - `LibraryService` 用 `Queue<long>`（文件夹 ID）串行扫描，`LibraryScanStatus(IsScanning, Roots, Added, Missing)` 驱动 `ScanIndicatorViewModel`。
  - 海报墙、详情、搜索、元数据队列的 SQL 都用 `m.root_id IS NOT NULL AND m.is_missing = 0` 判断“在库”（`SqliteLibraryRepository.cs` 中十余处）。`ListProbePending` 还包括有观看历史的非在库条目。
  - 本地作品的 `group_key` 等于识别出的 `SeriesKey`（`movie:<规范化片名> <年份>` 或 `tv:<规范化剧名>`），匹配 TMDB 后 `library_title.tmdb_id` 才有值。所以同一 TMDB ID 可能对应多个本地作品。
  - `HomeViewModel`、`RecentViewModel` 用注入的 `Func<string, bool> fileExists` 判断源文件在不在。
  - `PlaybackState` 没有缓冲和网络错误字段。`MpvPlaybackEngine` 只在打开阶段处理 `EndFile` 的错误。
  - 迁移序号到 `0014_translation_reference.sql`。
  - 凭据 `CredentialSecretStore`（`ISecretStore`），键形如 `CineGloss/tmdb/default`。
- **Jellyfin**（GitHub `jellyfin/jellyfin` 主分支源码，最新发布 v12.4，2026-10-26）：`BaseItemDto` 没有修改时间字段，只有 `DateCreated`、`DateLastMediaAdded`。海报在 `ImageTags`（字典，键 `Primary`、`Logo`），背景在 `BackdropImageTags`（数组）。`MediaSourceInfo` 有 `Id`、`Path`、`Container`、`Size`。Windows 免安装包：`https://repo.jellyfin.org/files/server/windows/latest-stable/amd64/jellyfin_12.4-amd64.zip`。
- **Emby**：GitHub `MediaBrowser/Emby.Releases` 最新 4.10.3.0（2026-12-04），Windows 免安装包 `embyserver-win-x64-4.10.3.0.7z`（126 MB）。
- **本机工具**：`D:\Docker` 装了 Docker Desktop，但守护进程未运行；本计划不用 Docker。`D:\Docker\7zr.exe` 可解压 `.7z`。

### B. 对方案的细化（T01 写回方案）

1. **请求头不经 `OpenAsync` 参数传递**：`IVideoSource` 增加默认接口成员 `IReadOnlyList<KeyValuePair<string, string>> HttpHeaders => [];`。`MpvPlaybackEngine.OpenAsync` 在 `loadfile` 之前执行 `change-list http-header-fields clr ""`，再对每个头执行 `change-list http-header-fields append "<名>: <值>"`。`append` 把整个值当作一项，所以值里可以有逗号，Jellyfin 播放时就能带完整的 `Authorization: MediaBrowser Client=…, Token=…`。
2. **身份的修改时间**：`media_item.last_write_utc` 取条目的 `DateCreated`（服务器 DTO 没有修改时间），`size` 取媒体源的 `Size`。
3. **按作品记住播放哪一份**：方案的 `library_title.preferred_media_id` 改为 `preferred_source TEXT`，取值为空（默认规则）、`local` 或服务器行 ID 的十进制字符串。这样剧集的每一集都按同一个偏好选。
4. **服务器外挂字幕下载到缓存文件**：下载到 `Cache\server-subtitles\<服务器行 ID>-<条目 ID>-<流序号>.<格式>`，`SubtitleTrack.ExternalPath` 指向它。读条目和 ASS 原样模式（`AddSubtitleFile`）都沿用本地文件的路径，不另写网络读取。
5. **可用性统一判断**：Core 新增 `IMediaAvailability.Check(string path)`，返回 `MediaAvailability`（`Available`、`MissingFile`、`ServerOffline`、`ServerExpired`，后两种带服务器名）。`PlaybackLauncher`、`HomeViewModel`、`RecentViewModel`、`TitleDetailViewModel` 用它代替 `Func<string, bool> fileExists`。
6. **服务器状态的内存表**：Core `MediaServerStates` 保存每台服务器的名称、类型、状态，启动时从数据库载入，由同步和上报更新，变化时发 `Changed`。界面和可用性判断都读它，不每次查库。
7. **剧集键**：服务器上的单集，`media_item.series_key` 取 `FileNameIdentifier.SeriesKeyFor(MediaKind.Tv, 剧名, null)`，与本地识别同一规则（这个方法由 T02 从现有私有逻辑公开出来），剧集背景（series context）因此与本地同名剧共用。
8. **测试服务器**：T10 在 `E:\watch\tmp\worktrees\media-server\tmp\servers\` 下解压运行 Jellyfin 12.4 和 Emby 4.10.3.0 的免安装包，轮流占用 `localhost:8096`。管理员账号 `cgtest`，密码为空（避免在任何地方输入或保存密码）。
9. **方案拆分**：`architecture-sources.md` 已有 19.2KB，加上细化会超过 20KB。T01 把第 4 节（同步）和第 7 节（进度同步）移到新文件 `architecture-sources-sync.md`，主文件留接口、连接、数据模型、播放、字幕、代码位置和测试。

## 全局约束

- 全部任务在执行目录 `E:\watch\tmp\worktrees\media-server` 的任务分支 `feat/media-server` 上实施，每个任务提交一次，T10 通过后开一个 PR（细则见“执行交接约定”）。
  - 提交信息英文、带类型前缀和任务编号（如 `feat(media-server): T03 store servers and server items`）。不加 `Co-Authored-By` 或“Generated with”之类的署名行。
  - PR 描述写做了什么、需求 ID、实际验证了什么、哪些未验证，也不署名。
- 执行目录的不入库输入：
  - 依赖目录：共用原目录的 `E:\watch\tmp\deps`，每次开新终端先设 `$env:CINEGLOSS_DEPS_DIR = 'E:\watch\tmp\deps'`，只读。
  - 测试样片：T01 复制 `E:\watch\tmp\samples` 到 `E:\watch\tmp\worktrees\media-server\tmp\samples`；原目录没有样片时改为在执行目录运行 `scripts/New-TestSamples.ps1 -DepsDir E:\watch\tmp\deps` 生成。
  - 测试数据目录：T10 复制 `E:\watch\tmp\appdata-reference` 到 `E:\watch\tmp\worktrees\media-server\tmp\appdata-server`（里面有已保存的翻译设置、Key 和 S05E02、S05E03 的译文缓存）。
  - 真实片源：`D:\迅雷云盘\` 下权力的游戏第五季目录，只读，用 `Get-ChildItem 'D:\迅雷云盘' -Directory -Filter '*第五季*'` 取路径，不复制。
  - 测试服务器安装包：T10 下载（见“执行授权”）。
  - 阅读索引 `E:\watch\AGENTS.md`：被 Git 忽略，只在原目录有；T10 直接改原目录这一个文件。
  - `E:\watch` 下除了上面列出的只读复制、读依赖和改 `AGENTS.md` 一行，不做任何改动。
- 文档用中文，代码标识符英文。现状文档每份开头保留用途和更新日期两行，单份不超过 20KB，超过时按主题拆分，不删减仍有效的内容。已定稿未实现的规则标“目标规则，尚未实现”，实现后删除标注。
- **凭据与日志**（方案第 2 节、第 8 节）：
  - 令牌只经 `ISecretStore` 以 `CineGloss/mediaserver/<服务器 Id>` 存取，不进设置文件、数据库、日志和 URL。
  - 密码只在登录请求里出现一次。
  - 日志只写服务器类型、接口名、状态码、耗时和错误分类，不写地址、请求头、正文和令牌。
- **界面文案**一律照抄 `product-design-sources.md` 的原文（引号内的文字）。本计划只在产品设计没写到的地方给出文案。
- 写入范围：
  - `source/` 下本计划“文件职责”表列出的文件；
  - `docs/` 下本计划列出的文档；
  - `E:\watch\tmp\worktrees\media-server\tmp\`（样片、测试服务器、测试数据、截图）；
  - `E:\watch\AGENTS.md` 的索引行（不入库，T10）。
  - 片源目录 `D:\迅雷云盘\…` 只读。
- 不包含：WebDAV（SRC-02）；Quick Connect、多账号、单独的同步间隔或开关（UX-SRC-10）；一个条目的多个媒体源（只取第一个）；服务器转码播放；安卓宿主。
- `git push` 超时时改用 `git -c http.proxy=http://127.0.0.1:10808 -c https.proxy=http://127.0.0.1:10808 push …`。CI 失败时读 `gh run view <id> --log-failed`，修代码后推送到同一分支，不放宽检查。
- **验证强度**：单人桌面应用，本地改动可随时用 git 撤回；测试服务器只在 `tmp/` 下运行，用完按进程 ID 结束。
  - 各任务只跑编译和受影响的定向测试；全量测试、启动应用、真实服务器、截图集中在 T10，只跑一轮。
  - 手柄操作和观感写进用户检查清单。
  - 本次“足够”的标准：单人桌面应用，Debug 构建 0 警告、受影响测试通过、T10 两台本机服务器各走一遍 SRC-01 验收；失败按任务的回滚或预案处理。
  - 验证只使用各任务列出的命令与判据；计划外的发现记为建议交给用户。

## 执行授权

用户要求“按计划执行”即授权本节全部操作，执行中不再逐步确认。

- 固定操作：按“执行交接约定”建立执行目录和任务分支（含把规划用的 worktree 移到执行目录、找回规格提交）、`git fetch`、移入本计划文件、开始时和 T10 开头变基到最新 `origin/main`。
- 允许的操作：
  - 在执行目录的 `feat/media-server` 上提交；`git push -u origin feat/media-server`（T10 之后再次变基时只对本分支用 `git push --force-with-lease`）；用 `gh pr create` 对 `main` 开一个 PR；读取 CI 日志并把修复推送到同一分支。
  - 复制 `E:\watch\tmp\samples` 到 `E:\watch\tmp\worktrees\media-server\tmp\samples`；在 `E:\watch\AGENTS.md` 的阅读索引里加或改一行。
  - 下载 `jellyfin_12.4-amd64.zip`（repo.jellyfin.org）和 `embyserver-win-x64-4.10.3.0.7z`（`gh release download -R MediaBrowser/Emby.Releases`）到 `E:\watch\tmp\worktrees\media-server\tmp\servers\`，解压并在本机运行，数据目录都放在 `tmp\servers\` 下。
  - 在这两台本机测试服务器上建空密码的管理员 `cgtest`、建媒体库、触发扫描、用“识别”指定 TMDB 条目。Jellyfin 用其启动接口，Emby 用内置浏览器打开 `http://localhost:8096` 的启动向导。
  - Jellyfin 的剧集库只读挂载 `D:\迅雷云盘\【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季…`（建库前确认“把图片和 NFO 保存到媒体文件夹”都是关闭的）。电影库和 Emby 的库挂载 `tmp\servers\media\` 下复制的合成样片。
  - 测试服务器为识别影片联网访问 TMDB。
  - 应用用测试数据目录里已保存的翻译设置和 Key，翻译合成样片 `Sample.Show` S01E01 的英文字幕（几十句，T10 步骤 4）。
  - 复制 `E:\watch\tmp\appdata-reference` 到 `E:\watch\tmp\worktrees\media-server\tmp\appdata-server` 作测试数据目录；应用把 GoT 第五季目录（只读）加为本地媒体库，并用测试数据里已保存的 TMDB Key 匹配资料；用 `scripts/Start-App.ps1` 启动本地构建的应用；用 `scripts/Invoke-AppWindow.ps1` 截图、点击、输入（输入只限服务器地址和用户名 `cgtest`）。
  - 按进程 ID 结束本次启动的应用和测试服务器。
- 必须停下的情况，仅限：
  1. 需要执行本清单以外的操作，或超出写入范围；
  2. 无备份即不可挽回、或改变真实业务状态的操作，且本清单未单独授权（例如合并 PR、发布版本）；
  3. 现场状态与计划前提不符，且对应任务和“执行交接约定”的并行现场预案都没有覆盖。例如找不到两个规格提交；Emby 启动向导不允许空密码；Windows 防火墙弹窗要求选择（这一步交给用户决定，建议不允许外部访问，本机访问不受影响）。
- 其他失败：按该任务“失败与回滚”处理，处理完继续后续任务或结束，并在该任务“结果”行如实写一句；不停下来询问是否继续。

## 重点风险

| 输入／失败条件 | 规格支持的预期行为 | 负责的任务及检查入口 |
| --- | --- | --- |
| 服务器不支持分段请求（返回 200 而不是 206），或 MKV 没有 `Cues` | 前者：`HttpRangeStream` 抛 `IOException`，字幕加载显示失败，不会把整个文件读进内存；后者：顺序读，有进度、可取消（方案第 6 节） | T06 `HttpRangeStreamTests.Rejects_full_response_to_range_request`；T10 步骤 5 读 GoT 实片（有 `Cues`） |
| 令牌、地址出现在日志或 URL 里 | 一律不写（全局约束） | T04 `MediaServerClientTests.Log_lines_contain_no_token_or_address`；T06 `ServerVideoSourceTests.Playback_uri_has_no_token` |
| 服务器和电脑的时钟不一致，造成“本机写上去的进度”被当成别处的更新 | 服务器 `LastPlayedDate` 比 `pushed_utc` 晚 1 分钟以上才算别处（方案第 7.2 节） | T02 `ProgressConflictResolverTests.Ignores_own_push_within_one_minute` |
| 同步进行中播放同一个服务器条目，或同步时服务器掉线 | 同步只按 `path` 更新媒体记录，媒体 ID 不变，播放不受影响；掉线时这一轮停止，状态记 `Offline`，已有数据保留 | T05 `MediaServerSyncServiceTests.Keeps_items_when_server_goes_offline_mid_sync` |
| 本地作品后来匹配到与服务器作品相同的 TMDB 条目 | 同一事务内把服务器作品的媒体记录挪到本地作品下，删掉服务器作品（方案第 3.3 节） | T02 `TitleMergePlannerTests.Local_match_absorbs_server_title`；T03 `SqliteMediaServerRepositoryTests.Save_metadata_merges_server_title` |

## 文件职责

| 文件 | 职责 | 所属任务 |
| --- | --- | --- |
| `docs/architecture/architecture-sources.md`、新建 `architecture-sources-sync.md` | 方案细化与拆分 | T01、T10 |
| `docs/architecture/architecture.md`（第 9 节索引行）、`docs/status.md`、`E:\watch\AGENTS.md`（不入库） | 索引与状态（公共文件，变基后改一次） | T10 |
| `docs/tasks/2026-12-13-media-server/{plan/plan.md,acceptance.md,record.md}` | 本任务计划、验收、记录 | T01、T10 |
| `source/CineGloss.Core/MediaServers/MediaServerTypes.cs` | `ServerKind`、`ServerState`、`MediaServerInfo`、`ServerLibrary`、`ServerEndpoint`、`DiscoveredServer`、`ServerConnection`、`ServerItem` 等记录 | T02 |
| `source/CineGloss.Core/MediaServers/IMediaServerClient.cs` | `IServerProbe`、`IMediaServerClient`、`IMediaServerClients`、`MediaServerException` | T02 |
| `source/CineGloss.Core/MediaServers/IMediaServerRepository.cs` | 服务器、媒体库、同步写入、待补写进度的存取接口 | T02 |
| `source/CineGloss.Core/MediaServers/ServerItemPath.cs` | `cinegloss-server://` 路径的生成与解析 | T02 |
| `source/CineGloss.Core/MediaServers/TitleMergePlanner.cs` | 作品归属规则 | T02 |
| `source/CineGloss.Core/MediaServers/ProgressConflictResolver.cs` | 读回进度与离线补写的取舍 | T02 |
| `source/CineGloss.Core/MediaServers/PlaybackCopyPicker.cs` | 多份副本中选哪一份播放 | T02 |
| `source/CineGloss.Core/MediaServers/ServerTechMapper.cs` | 由媒体流算出 `MediaTechInfo` | T02 |
| `source/CineGloss.Core/MediaServers/MediaServerStates.cs`、`MediaAvailability.cs` | 服务器状态内存表、可用性判断接口与结果 | T02 |
| `source/CineGloss.Core/MediaServers/IPlaybackReporter.cs` | 播放上报接口 | T02 |
| `source/CineGloss.Core/Library/MediaIdentification.cs` | 公开 `FileNameIdentifier.SeriesKeyFor` | T02 |
| `source/CineGloss.Core/Library/MediaItem.cs`、`LibraryTypes.cs`、`LibraryScanStatus.cs`、`ILibraryService.cs` | `MediaItem.ServerId`；`LibraryFileEntry.ServerId/IsMissing`；`LibraryTitleSummary` 与详情的来源字段；`ServerSyncState`；`SyncServers` | T02（类型）、T03、T05 |
| `source/CineGloss.Core/Abstractions/AppSettings.cs` | `MediaServerSettings.DeviceId` | T04 |
| `source/CineGloss.Infrastructure/Storage/Migrations/0015_media_server.sql` | 新表新列 | T03 |
| `source/CineGloss.Infrastructure/Storage/SqliteMediaServerRepository.cs` | `IMediaServerRepository` 实现 | T03 |
| `source/CineGloss.Infrastructure/Storage/SqliteLibraryRepository.cs`、`SqliteWatchHistoryRepository.cs`、`SqliteMediaItemRepository.cs` | 在库判断含服务器条目、探测与元数据跳过服务器条目、本地匹配时合并、读写新列 | T03 |
| `source/CineGloss.Infrastructure/MediaServers/Http/*.cs` | DTO 与源生成上下文、`MediaBrowserClient` 基类、`JellyfinClient`、`EmbyClient`、`ServerTypeProbe`、`UdpServerDiscovery`、`MediaServerHttp`（共享 `HttpClient`） | T04 |
| `source/CineGloss.Infrastructure/MediaServers/MediaServerSyncService.cs`、`ServerImageCache.cs` | 同步、图片缓存 | T05 |
| `source/CineGloss.Infrastructure/Library/LibraryService.cs` | 队列项改为文件夹或服务器 | T05 |
| `source/CineGloss.Infrastructure/MediaServers/HttpRangeStream.cs`、`ServerVideoSource.cs`、`MediaVideoSourceFactory.cs`、`MediaAvailabilityService.cs` | 分段读流、服务器视频来源、按路径选来源的工厂、可用性判断 | T06 |
| `source/CineGloss.Infrastructure/Subtitles/EmbeddedSubtitleReader.cs`、`ExternalSubtitleFile.cs`、`LocalSubtitleSource.cs`、`ServerSubtitleSource.cs`、`MediaSubtitleSourceFactory.cs` | 字幕读取拆分与服务器字幕来源 | T06 |
| `source/CineGloss.Core/Playback/IVideoSource.cs`、`PlaybackState.cs`；`source/CineGloss.Infrastructure/Mpv/MpvPlaybackEngine.cs` | `HttpHeaders`；`IsBuffering`、`StreamFailed`；请求头与缓冲状态 | T06 |
| `source/CineGloss.Infrastructure/MediaServers/ServerPlaybackReporter.cs` | 播放上报、离线补写 | T07 |
| `source/CineGloss.Presentation/Player/WatchProgressTracker.cs` | 调用 `IPlaybackReporter` | T07 |
| `source/CineGloss.Presentation/Playback/PlaybackLauncher.cs` | `LaunchResult.Unavailable` | T06 |
| `source/CineGloss.Presentation/MediaServers/*.cs` | 服务器行、连接对话框状态机、选择媒体库、状态文案 | T08 |
| `source/CineGloss.Presentation/Settings/LibrarySettingsViewModel.cs`、`Library/HomeViewModel.cs` | 服务器小节、空状态第三张卡片 | T08 |
| `source/CineGloss.Presentation/Library/*.cs`、`Recent/*.cs`、`Shell/ScanIndicatorViewModel.cs`、`Shell/ServerNoticeViewModel.cs`、`Player/ServerReconnectMonitor.cs`、`Player/PlayerViewModel.cs`、`Player/Subtitles/*` | 离线标记、来源行、最近观看、扫描浮层服务器行、提示条、重连、字幕页“来源” | T09 |
| `source/CineGloss.App.Windows/AppServices.cs` | 依赖注入组装 | T04～T09 |
| `source/CineGloss.App.Windows/Controls/ConnectServerDialog.xaml(.cs)`、`Pages/SettingsPage.xaml(.cs)`、`Pages/HomePage.xaml(.cs)`、`Pages/TitleDetailPage.xaml(.cs)`、`Pages/RecentPage.xaml(.cs)`、`Pages/LibraryWallPage.xaml(.cs)`、`Pages/ShellPage.xaml(.cs)`、`Pages/PlayerPage.xaml(.cs)`、`App.xaml.cs`、`Controls/` 下卡片控件 | 界面 | T08、T09 |
| `source/tests/**` 下各任务列出的测试文件，`source/tests/CineGloss.Infrastructure.Tests/MediaServers/Fixtures/*.json` | 测试与虚构的 JSON 夹具 | T02～T09 |

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T01 | 方案细化与拆分、执行目录的样片与构建 | 无 | 两份方案、`tmp/samples` |
| T02 | Core 类型、接口与四段纯逻辑及测试 | 无 | `source/CineGloss.Core/MediaServers/`、上表 T02 行、Core 测试 |
| T03 | 迁移、服务器仓储、媒体库查询改造及测试 | T02 的类型与 `IMediaServerRepository` | 上表 T03 行、Infrastructure 存储测试 |
| T04 | 两家 HTTP 客户端、类型判断、局域网发现及测试 | T02 的 `IServerProbe`、`IMediaServerClient` | `Infrastructure/MediaServers/Http/`、`AppSettings.cs` |
| T05 | 同步服务、图片缓存、扫描队列接入及测试 | T03、T04 | 上表 T05 行 |
| T06 | 分段读流、服务器视频与字幕来源、请求头、可用性、启动器及测试 | T03、T04 | 上表 T06 行 |
| T07 | 播放上报、离线补写及测试 | T05（补写挂在同步里）、T06 | 上表 T07 行 |
| T08 | 设置页服务器小节、连接对话框、空状态第三张卡片 | T05 | 上表 T08 行 |
| T09 | 浏览页、详情页、最近观看、扫描浮层、提示条、播放页重连与字幕页“来源” | T06、T07、T08 | 上表 T09 行 |
| T10 | 变基、全量测试、两台真实服务器的集成检查、文档登记（含公共文件）、PR | T01～T09 | `docs/`、`tmp/`、`E:\watch\AGENTS.md` |

## T01：方案细化与准备

**目标与验收：** 方案按“规格依据 B”改写并拆成两份，每份不超过 20KB，链接有效；执行目录有样片，能构建。

**依赖与已知事实：** 见“规格依据 A”。索引和状态（`architecture.md` 第 9 节、`status.md`、`E:\watch\AGENTS.md`）是公共文件，留到 T10 变基后改。

**阅读入口：** `docs/architecture/architecture-sources.md` 全文；`AGENTS.md` 的“文档维护”节。

**Files：**

- Create：`docs/architecture/architecture-sources-sync.md`（用途、更新两行；内容为原第 4 节、第 7 节，节号改为 1、2，全文标“目标规则，尚未实现”）
- Modify：`docs/architecture/architecture-sources.md`：删去移走的两节，在原位置各留一句指向新文件；写入细化 B1～B8；更新行写 v1.1。
- 随本任务提交：本计划、`docs/tasks/2026-12-13-media-server/acceptance.md`、`record.md`（规划时建的骨架），如果执行开始时它们还没有入库。
- 允许写入：上述文件；`E:\watch\tmp\worktrees\media-server\tmp\samples\`。
- 禁止写入：`status.md`、`architecture.md`、`E:\watch\AGENTS.md`（T10 改）。

**Interfaces：** 不适用。

**失败与回滚：** 文档改错时 `git checkout -- <文件>` 后重写。复制样片失败时改为运行 `scripts/New-TestSamples.ps1 -DepsDir E:\watch\tmp\deps`。

**结果：** 已完成，提交 `4f36f82`

### 实施步骤

- [x] **步骤 1：准备样片并构建**（目录 `E:\watch\tmp\worktrees\media-server`）：`$env:CINEGLOSS_DEPS_DIR = 'E:\watch\tmp\deps'; Copy-Item -Recurse E:\watch\tmp\samples tmp\samples`，然后 `dotnet build source/CineGloss.slnx -c Debug`。判据：0 错误。
- [x] **步骤 2：改写方案**。B3 改第 3.1 节的列；B2 改第 3.2 节；B1 改第 5 节；B4 改第 6 节；B5、B6 加进第 8 节的 Core 行；B7 加进第 3.2 节；B8 加进第 9 节“真实服务器”一行；移走第 4、7 节。
- [x] **步骤 3：检查并提交**。`wc -c` 两份方案都不超过 20480 字节；用相对链接检查脚本（逐个解析 `](...)` 并判断目标存在）检查两份方案，0 个断链。按“执行交接约定”提交 `docs(media-server): T01 refine media server design`，暂存两份方案（以及尚未入库的本计划、验收、记录）。

## T02：Core 类型、接口与纯逻辑

**目标与验收：** 后续任务用到的类型和接口都在 Core 定义好；四段纯逻辑的测试通过；依赖方向测试仍通过（Core 不引用网络库）。

**阅读入口：** 方案第 1～3、5、7 节；`source/CineGloss.Core/Library/MediaIdentification.cs`（`Normalize`、两处 `SeriesKey` 拼接）；`source/CineGloss.Core/Playback/ResumePolicy.cs`；`source/CineGloss.Core/Subtitles/SubtitleLanguage.cs`。

**Files：**

- Create：上表 T02 行的 `MediaServers/*.cs`。
- Modify：
  - `Library/MediaIdentification.cs`：加 `public static string SeriesKeyFor(MediaKind kind, string title, int? year)`，`Identify` 里现有的两处拼接改调它，结果不变。
  - `Library/MediaItem.cs`：`MediaItem` 加 `public long? ServerId { get; init; }`。
  - `Library/LibraryTypes.cs`：`LibraryFileEntry` 加 `long? ServerId`、`bool IsMissing`、`string? ServerAddress`、`string? ServerLibraryName`（init）。
  - `Library/LibraryScanStatus.cs`：加 `ServerSyncState`、`SyncPhase`，`LibraryScanStatus` 加 `Servers` 参数。
- Test：
  - `source/tests/CineGloss.Core.Tests/MediaServers/TitleMergePlannerTests.cs`
  - `ProgressConflictResolverTests.cs`
  - `PlaybackCopyPickerTests.cs`
  - `ServerTechMapperTests.cs`
  - `ServerItemPathTests.cs`
  - 现有 `FileNameIdentifierTests`（回归）
- 禁止写入：Infrastructure、Presentation、App.Windows。

**Interfaces：**

- Consumes：不适用。
- Produces（命名空间 `CineGloss.Core.MediaServers`，后续任务照此使用）：

```csharp
public enum ServerKind { Jellyfin, Emby }
public enum ServerState { Online, Offline, Expired }
public enum ServerItemType { Movie, Series, Episode }

public sealed record MediaServerInfo(long Id, ServerKind Kind, string ServerId, string Name, string Address,
    string UserId, string UserName, DateTimeOffset AddedUtc)
{
    public DateTimeOffset? LastSyncUtc { get; init; }
    public ServerState State { get; init; } = ServerState.Online;
    public DateTimeOffset? StateUtc { get; init; }
    public int ItemCount { get; init; }        // in-library, not missing
    public int SelectedLibraryCount { get; init; }
}
public sealed record ServerLibrary(string Id, string Name, MediaKind Kind, int ItemCount, bool IsSelected);
public sealed record ServerEndpoint(ServerKind Kind, string Address, string ServerId, string Name, string Version);
public sealed record DiscoveredServer(ServerKind Kind, string ServerId, string Name, string Address);
public sealed record ServerConnection(ServerKind Kind, string Address, string UserId, string AccessToken);
public sealed record ServerSession(ServerEndpoint Endpoint, string UserId, string UserName, string AccessToken);

public sealed record ServerMediaStream(int Index, string Type, string? Codec, string? Language, string? Title,
    bool IsExternal, bool IsForced, int? Width, int? Height, string? VideoRange, string? VideoRangeType,
    int? Channels, string? Path);
public sealed record ServerMediaSource(string Id, string? Container, long? Size, IReadOnlyList<ServerMediaStream> Streams);
public sealed record ServerUserData(long PlaybackPositionTicks, bool Played, DateTimeOffset? LastPlayedDate);
public sealed record ServerImageTags(string? Primary, string? Backdrop, string? Logo);
public sealed record ServerItem(string Id, ServerItemType Type, string Name)
{
    public string? OriginalTitle { get; init; }  public string? Overview { get; init; }
    public int? ProductionYear { get; init; }     public DateTimeOffset? PremiereDate { get; init; }
    public double? CommunityRating { get; init; } public IReadOnlyList<string> Genres { get; init; } = [];
    public string? Tagline { get; init; }         public long? RunTimeTicks { get; init; }
    public int? TmdbId { get; init; }             public string? SeriesId { get; init; }
    public string? SeriesName { get; init; }      public int? SeasonNumber { get; init; }
    public int? EpisodeNumber { get; init; }      public DateTimeOffset? DateCreated { get; init; }
    public IReadOnlyList<string> Cast { get; init; } = [];   // first 10 actor names
    public ServerImageTags Images { get; init; } = new(null, null, null);
    public ServerMediaSource? MediaSource { get; init; }     // first media source only
    public ServerUserData? UserData { get; init; }
}
public sealed record ServerItemQuery(string LibraryId, ServerItemType Type, int StartIndex, int Limit);
public sealed record ServerItemPage(IReadOnlyList<ServerItem> Items, int TotalCount);
public enum PlaybackEvent { Started, Progress, Stopped }
public sealed record PlaybackReport(PlaybackEvent Event, string ItemId, string MediaSourceId, long PositionTicks,
    bool IsPaused, string PlaySessionId);

public enum MediaServerError { Unreachable, NotMediaServer, TooOld, BadCredentials, Unauthorized, Failed }
public sealed class MediaServerException(MediaServerError error, string? detail = null) : Exception(detail ?? error.ToString())
{ public MediaServerError Error { get; } = error; }

public interface IServerProbe
{
    Task<ServerEndpoint> ProbeAsync(string address, CancellationToken ct);          // throws MediaServerException
    Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan window, CancellationToken ct);
}
public interface IMediaServerClient
{
    ServerKind Kind { get; }
    Task<ServerSession> LoginAsync(ServerEndpoint endpoint, string userName, string password, CancellationToken ct);
    Task LogoutAsync(ServerConnection c, CancellationToken ct);
    Task<IReadOnlyList<ServerLibrary>> GetLibrariesAsync(ServerConnection c, CancellationToken ct); // movies/tvshows only, IsSelected=true
    Task<ServerItemPage> GetItemsAsync(ServerConnection c, ServerItemQuery query, CancellationToken ct);
    Task<ServerItem?> GetItemAsync(ServerConnection c, string itemId, CancellationToken ct);
    Task<ServerUserData?> GetUserDataAsync(ServerConnection c, string itemId, CancellationToken ct);
    Task ReportAsync(ServerConnection c, PlaybackReport report, CancellationToken ct);
    Task MarkPlayedAsync(ServerConnection c, string itemId, CancellationToken ct);
    Task PingAsync(ServerConnection c, CancellationToken ct);
    Uri StreamUri(ServerConnection c, string itemId, string mediaSourceId);
    Uri SubtitleUri(ServerConnection c, string itemId, string mediaSourceId, int streamIndex, string format);
    Uri ImageUri(ServerConnection c, string itemId, string imageType, string tag, int maxWidth);
    IReadOnlyList<KeyValuePair<string, string>> AuthHeaders(ServerConnection c);
    Task<Stream> DownloadAsync(ServerConnection c, Uri uri, CancellationToken ct);
}
public interface IMediaServerClients { IMediaServerClient Get(ServerKind kind); }

public static class MediaServerSecrets { public static string TokenKey(string serverId) => $"CineGloss/mediaserver/{serverId}"; }

public static class ServerItemPath
{
    public const string Scheme = "cinegloss-server";
    public static string Format(string serverId, string itemId);            // cinegloss-server://<serverId>/<itemId>
    public static bool TryParse(string path, out string serverId, out string itemId);
}

public sealed record ServerStatus(long Id, string ServerId, string Name, ServerKind Kind, ServerState State);
public sealed class MediaServerStates
{
    public event EventHandler? Changed;
    public IReadOnlyList<ServerStatus> All { get; }
    public ServerStatus? Find(long id);
    public ServerStatus? FindByServerId(string serverId);
    public void Load(IEnumerable<ServerStatus> statuses);  // replaces all, raises Changed
    public void Set(ServerStatus status);                   // raises Changed only when different
    public void Remove(long id);
}
public enum AvailabilityKind { Available, MissingFile, ServerOffline, ServerExpired }
public sealed record MediaAvailability(AvailabilityKind Kind, string? ServerName = null)
{ public static MediaAvailability Available { get; } = new(AvailabilityKind.Available); }
public interface IMediaAvailability { MediaAvailability Check(string path); }

public interface IPlaybackReporter
{
    event EventHandler<ServerNotice>? Notice;
    void Started(string mediaId, TimeSpan position);
    void Progress(string mediaId, TimeSpan position, bool paused);
    void Stopped(string mediaId, TimeSpan position, bool completed);
}
public enum ServerNoticeKind { ProgressDeferred, LoginExpired }
public sealed record ServerNotice(long ServerRowId, string ServerName, ServerNoticeKind Kind);
```

`IMediaServerRepository`（同一命名空间）：

```csharp
public sealed record ServerTitleWrite(ServerItem Item, MediaKind Kind);                 // Movie or Series
public sealed record ServerMediaWrite(ServerItem Item, string? SeriesItemId, string LibraryId);  // Movie or Episode
public sealed record ServerSyncBatch(IReadOnlyList<ServerTitleWrite> Titles, IReadOnlyList<ServerMediaWrite> Media);
public sealed record ServerSyncApplied(int Added, int Updated, int Missing,
    IReadOnlyList<ServerTitleImages> ImagesToFetch, IReadOnlyList<RemoteProgress> Progress);
public sealed record ServerTitleImages(long TitleId, string ItemId, ServerImageTags Tags);
public sealed record RemoteProgress(string MediaId, ServerUserData UserData, TimeSpan? Duration);
public sealed record PendingProgress(string MediaId, string ItemId, string MediaSourceId, TimeSpan Position,
    bool Completed, DateTimeOffset RecordedUtc);

public interface IMediaServerRepository
{
    IReadOnlyList<MediaServerInfo> List();
    MediaServerInfo? Find(long id);
    MediaServerInfo Upsert(ServerSession session, DateTimeOffset utc);        // keyed by ServerId; keeps libraries
    void Remove(long id);                                                       // section 3.4 of the design
    IReadOnlyList<ServerLibrary> ListLibraries(long serverRowId);
    void SaveLibraries(long serverRowId, IReadOnlyList<ServerLibrary> libraries);  // replaces names/kinds/selection
    void SetState(long serverRowId, ServerState state, DateTimeOffset utc);
    ServerSyncApplied ApplySync(long serverRowId, ServerSyncBatch batch, DateTimeOffset utc);
    void SaveTitleImages(long titleId, string? posterFile, string? backdropFile, string? logoFile, string tagsSignature);
    string? GetTitleImageSignature(long titleId);
    void ApplyRemoteProgress(string mediaId, WatchRecord record);              // sets from_other_device = 1
    DateTimeOffset? GetPushedUtc(string mediaId);
    void MarkPushed(string mediaId, DateTimeOffset utc);
    void SavePending(PendingProgress pending);                                  // one row per media id
    IReadOnlyList<PendingProgress> ListPending(long serverRowId);
    void DeletePending(string mediaId);
    ServerMediaRef? FindMedia(string path);
    ServerMediaRef? FindMediaById(string mediaId);
}
public sealed record ServerMediaRef(string MediaId, long ServerRowId, string ItemId, string MediaSourceId,
    string? Container, long Size, DateTimeOffset Created);
```

纯逻辑：

```csharp
public sealed record TitleCandidate(long TitleId, bool IsServerSource);
public static class TitleMergePlanner
{
    public static string ServerGroupKey(MediaKind kind, int? tmdbId, string serverId, string itemId);
    // tmdb:movie:<id> | tmdb:tv:<id> | srv:<serverId>:<itemId>
    public static long? ChooseExisting(IReadOnlyList<TitleCandidate> sameKindSameTmdb);
    // local source first (lowest id), else server source (lowest id), else null
    public static IReadOnlyList<long> TitlesToAbsorb(long localTitleId, IReadOnlyList<TitleCandidate> sameKindSameTmdb);
    // server-source titles to merge into a local title after it matched TMDB
}
public enum RemoteDecision { KeepLocal, TakeRemote }
public enum PendingDecision { Replay, Discard }
public static class ProgressConflictResolver
{
    public static readonly TimeSpan OwnPushWindow = TimeSpan.FromMinutes(1);
    public static RemoteDecision Resolve(WatchRecord? local, DateTimeOffset? pushedUtc, ServerUserData remote);
    public static WatchRecord ToRecord(string mediaId, ServerUserData remote, TimeSpan? duration);
    public static PendingDecision ResolvePending(PendingProgress pending, ServerUserData? remote);
}
public sealed record PlaybackCopy(string MediaId, string Path, long? ServerRowId, bool IsMissing);
public sealed record CopyChoice(PlaybackCopy? Copy, MediaAvailability Reason, bool LocalFellBack);
public static class PlaybackCopyPicker
{
    public static CopyChoice Pick(IReadOnlyList<PlaybackCopy> copies, string? preferredSource,
        Func<string, bool> fileExists, Func<long, ServerStatus?> server);
}
public static class ServerTechMapper
{
    public static MediaTechInfo ToTech(ServerMediaSource source, long? runTimeTicks);
    public static VideoDynamicRange ToRange(string? videoRange, string? videoRangeType);
}
```

**规则（测试依据）：**

- `ServerGroupKey`：
  - 有 TMDB ID 时为 `tmdb:movie:<id>` 或 `tmdb:tv:<id>`；
  - 否则为 `srv:<服务器 Id>:<条目 ID>`（剧集用剧的条目 ID）。
- `ChooseExisting` 和 `TitlesToAbsorb`：
  - 优先本地作品（`IsServerSource = false`），多个时取 ID 最小的；
  - 没有本地作品时取服务器作品中 ID 最小的；
  - `TitlesToAbsorb` 返回全部服务器作品的 ID，不含本地作品自己。
- `Resolve`：同时满足下面三条时 `TakeRemote`，否则 `KeepLocal`。
  - `remote.LastPlayedDate` 有值；
  - 本机没有记录，或 `LastPlayedDate > local.LastWatchedUtc`；
  - `pushedUtc` 为空，或 `LastPlayedDate - pushedUtc > OwnPushWindow`。
- `ToRecord`：位置 = `PlaybackPositionTicks`，已看 = `Played`，时间 = `LastPlayedDate`，时长 = 传入值。
- `ResolvePending`：服务器的 `LastPlayedDate` 有值且晚于 `RecordedUtc` 时 `Discard`，其余 `Replay`（包括 `remote` 为空）。
- `Pick`：
  - 可用的定义：本地副本为 `!IsMissing && fileExists(Path)`；服务器副本为状态 `Online`。
  - 选择顺序：先看偏好的那一份可用就选它（`preferredSource` 为 `local` 或服务器行 ID）。再选可用的本地副本；没有就选可用的服务器副本中服务器行 ID 最小的。
  - 本地副本存在但不可用、改选了服务器副本时，`LocalFellBack = true`。
  - 都不可用时 `Copy = null`，`Reason` 依次取第一个服务器副本的 `ServerExpired` 或 `ServerOffline`（带名称）；没有服务器副本时为 `MissingFile`。
- `ToTech`：
  - 第一条视频流给出宽、高和动态范围；
  - 第一条音频流给出编码和声道（取 `IsDefault` 优先的规则不做，只取第一条）；
  - 英文字幕条数：类型 `Subtitle`、`SubtitleLanguage.IsEnglish(Language)`、编码不是 `pgssub`、`dvdsub`、`dvbsub`、`dvd_subtitle`、`hdmv_pgs_subtitle`；
  - 时长 = `RunTimeTicks`。
- `ToRange`：两段文字拼起来，转小写、去空格后判断：含 `dovi` 或 `dolbyvision` → `DolbyVision`；含 `hlg` → `Hlg`；含 `hdr` → `Hdr10`；其他 → `Sdr`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成，提交 `68811fb`，39 项定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试**。每条规则测一两个关键情况，至少包括：
  - `TitleMergePlannerTests`：`Prefers_local_title_with_same_tmdb`、`Falls_back_to_lowest_server_title`、`Group_key_without_tmdb_uses_server_and_item`、`Local_match_absorbs_server_title`（输入一个本地 5、服务器 3 和 7，返回 `[3, 7]`）。
  - `ProgressConflictResolverTests`：`Takes_newer_remote_progress`、`Keeps_newer_local_progress`、`Ignores_own_push_within_one_minute`（`pushedUtc = T`，`LastPlayedDate = T + 30s`，本机 `T - 1h` → `KeepLocal`）、`Discards_pending_when_watched_elsewhere`、`Replays_pending_when_remote_unknown`。
  - `PlaybackCopyPickerTests`：`Prefers_local_by_default`、`Uses_preferred_server_copy`、`Falls_back_to_server_when_local_missing`（`LocalFellBack` 为真）、`Reports_offline_server_name`、`Reports_missing_file_without_server_copy`。
  - `ServerTechMapperTests`：`Maps_jellyfin_dovi_and_eac3`（`VideoRangeType = "DOVIWithHDR10"`，音频 `eac3` 6 声道）、`Maps_emby_hdr10_text`（`VideoRange = "HDR 10"`）、`Counts_english_text_subtitles_only`（英文 srt 1、英文 pgssub 1、中文 srt 1 → 1）。
  - `ServerItemPathTests`：往返、拒绝 `D:\a.mkv` 和缺段的路径。
- [x] **步骤 2：实现**上述类型和函数；`MediaServerStates` 用锁保护字典，事件在锁外触发。
- [x] **步骤 3：运行**（目录为执行目录）：

```powershell
dotnet test source/tests/CineGloss.Core.Tests/CineGloss.Core.Tests.csproj --filter "FullyQualifiedName~CineGloss.Core.Tests.MediaServers|FullyQualifiedName~FileNameIdentifierTests|FullyQualifiedName~ProjectDependencyTests"
```

预期：全部通过。提交 `feat(media-server): T02 core media server types and rules`。

## T03：存储

**目标与验收：** 迁移 `0015` 建好方案第 3.1 节（按 B3 细化）的表和列。`SqliteMediaServerRepository` 实现全部接口方法。媒体库的查询把服务器条目算作在库：服务器条目不做探测、不进 TMDB 队列，本地作品匹配到 TMDB 时吸收同 ID 的服务器作品。断开时按方案第 3.4 节处理。

**阅读入口：** 方案第 3 节；`SqliteLibraryRepository.cs`（`ListTitles`、`GetTitle`、`Search`、`ListMetadataPending`、`ListProbePending`、`SaveMetadata`、行 640～760 的截帧与季查询）；`SqliteWatchHistoryRepository.cs`；`SqliteMediaItemRepository.cs`；`SqliteMigrator.cs`；迁移 `0001`、`0002`、`0007`、`0009`。

**Files：**

- Create：`source/CineGloss.Infrastructure/Storage/Migrations/0015_media_server.sql`、`SqliteMediaServerRepository.cs`。
- Modify：`SqliteLibraryRepository.cs`、`SqliteWatchHistoryRepository.cs`、`SqliteMediaItemRepository.cs`、`Core/Library/LibraryTypes.cs`（`LibraryTitleSummary` 加 `bool IsServerOnly`、`string? ServerName`；`LibraryTitleDetail` 加 `string? PreferredSource`、`string? ServerName`、`bool IsServerSource`）、`Core/Abstractions/ILibraryRepository.cs`（加 `void SetPreferredSource(long titleId, string? source)`）。
- Test：
  - 新建 `source/tests/CineGloss.Infrastructure.Tests/Storage/SqliteMediaServerRepositoryTests.cs`；
  - 回归：现有 `SqliteLibraryRepositoryTests`、`SqliteWatchHistoryRepositoryTests`、`SqliteMigratorTests`（以实际文件名为准，用 `--filter "FullyQualifiedName~Storage"` 一并跑）。

**迁移内容：**

```sql
CREATE TABLE media_server (
  id INTEGER PRIMARY KEY, kind TEXT NOT NULL CHECK (kind IN ('jellyfin','emby')),
  server_id TEXT NOT NULL UNIQUE, name TEXT NOT NULL, address TEXT NOT NULL,
  user_id TEXT NOT NULL, user_name TEXT NOT NULL, added_utc INTEGER NOT NULL,
  last_sync_utc INTEGER, state TEXT NOT NULL DEFAULT 'online' CHECK (state IN ('online','offline','expired')),
  state_utc INTEGER);
CREATE TABLE media_server_library (
  server_row_id INTEGER NOT NULL REFERENCES media_server(id) ON DELETE CASCADE,
  library_id TEXT NOT NULL, name TEXT NOT NULL, kind TEXT NOT NULL CHECK (kind IN ('movie','tv')),
  item_count INTEGER NOT NULL DEFAULT 0, is_selected INTEGER NOT NULL DEFAULT 1,
  PRIMARY KEY (server_row_id, library_id));
ALTER TABLE media_item ADD COLUMN server_id INTEGER REFERENCES media_server(id) ON DELETE SET NULL;
ALTER TABLE media_item ADD COLUMN server_item_id TEXT;
ALTER TABLE media_item ADD COLUMN media_source_id TEXT;
ALTER TABLE media_item ADD COLUMN container TEXT;
ALTER TABLE media_item ADD COLUMN server_library_id TEXT;
CREATE INDEX ix_media_item_server ON media_item(server_id);
ALTER TABLE library_title ADD COLUMN source TEXT NOT NULL DEFAULT 'local' CHECK (source IN ('local','server'));
ALTER TABLE library_title ADD COLUMN preferred_source TEXT;
ALTER TABLE library_title ADD COLUMN image_signature TEXT;
ALTER TABLE watch_history ADD COLUMN from_other_device INTEGER NOT NULL DEFAULT 0;
ALTER TABLE watch_history ADD COLUMN pushed_utc INTEGER;
CREATE TABLE server_pending_progress (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  position_ms INTEGER NOT NULL, is_completed INTEGER NOT NULL, recorded_utc INTEGER NOT NULL);
```

时间列沿用现有表的存法（先读 `0002_watch_history.sql` 和 `SqliteWatchHistoryRepository` 确认单位，与之一致）。

**规则：**

- **在库**：所有 `m.root_id IS NOT NULL AND m.is_missing = 0` 改为 `(m.root_id IS NOT NULL OR m.server_id IS NOT NULL) AND m.is_missing = 0`。在类里定义一个常量 SQL 片段统一引用。
- `ListProbePending` 加 `AND m.server_id IS NULL`，且只对 `server_item_id IS NULL` 的记录用观看历史那一支。
- `ListMetadataPending` 加 `AND t.source = 'local'`。
- `GetTitle`：
  - 文件列表带上 `ServerId`，服务器条目另带 `ServerAddress`（`media_server.address`）和 `ServerLibraryName`（按 `server_library_id` 关联 `media_server_library.name`）；
  - 作品下同时有服务器条目时，也带上 `is_missing = 1` 的本地条目（`IsMissing = true`），供来源卡片显示“找不到源文件”；
  - 带回 `PreferredSource`、`IsServerSource`（`source = 'server'`）；
  - 只在一台服务器上时带回 `ServerName`。
- `ListTitles`、`Search`：
  - `IsServerOnly` = 作品下的在库条目全是服务器条目；
  - `ServerName` 取其中服务器行 ID 最小的那台的名称。
- `SaveMetadata`：
  - 在同一事务里，按 `TitleMergePlanner.TitlesToAbsorb` 把同类型、同 `tmdb_id`、`source = 'server'` 的作品下的媒体记录改挂到本作品（`UPDATE media_item SET title_id = $local WHERE title_id IN (...)`），再删掉那些作品；
  - 对方 `preferred_source` 非空而本作品为空时继承它。
- `ApplySync`：一个事务，按下面顺序执行。
  1. **作品**：对每个 `ServerTitleWrite`，有 TMDB ID 时用 `ChooseExisting` 找同类型同 ID 的作品，找到就用它；找不到就按 `ServerGroupKey` 插入或取 `source = 'server'` 的作品。资料只写到 `source = 'server'` 的作品上（标题、原名、简介、评分、类型、年份、时长、标语、演员、`tmdb_id`），`metadata_state = 'matched'`。剧集的集名、集简介写进 `library_episode_name`（只对 `source = 'server'` 的作品写）。
  2. **媒体**：对每个 `ServerMediaWrite`，`path = ServerItemPath.Format(server_id, item.Id)`。存在就更新；不存在就插入，媒体 ID 用 `SqliteMediaItemRepository` 现有的生成方式。写入的列：
     - `size`、`last_write_utc`（`DateCreated`）；
     - `title`（电影为片名，单集为“剧名 S01E03”）；
     - `kind`、`identified_title`（电影名或剧名）、`year`、`season`、`episode`、`series_key`（B7）、`title_id`；
     - `server_id`、`server_item_id`、`media_source_id`、`container`、`server_library_id`；
     - 技术信息（`ServerTechMapper`）、`is_missing = 0`。
  3. 这台服务器上本轮未写到的 `media_item` 标 `is_missing = 1`。
  4. 返回计数。`ImagesToFetch` 为 `source = 'server'`、且 `image_signature` 与本轮标签拼成的签名不同的作品。`Progress` 为带 `UserData` 的条目。
- `Remove`：
  - 先 `DELETE FROM watch_history WHERE media_id IN (这台服务器的媒体)`；
  - 再把这些媒体标 `is_missing = 1`；
  - 再删 `media_server` 行（外键使 `server_id` 置空、库级联删除、待补写行保留到媒体被删）；
  - 同一事务。
- `ListPending` 关联 `media_item` 取 `server_item_id`、`media_source_id`，只返回这台服务器的行。
- `Upsert` 按 `server_id` 更新名称、地址、用户，状态置 `online`。重新连接时，同步按 `path` 找回原记录，并把 `server_id` 写回新行 ID（`ApplySync` 按 `path` 匹配，不看 `server_id`）。
- `SqliteMediaItemRepository`：读出 `server_id` 填进 `MediaItem.ServerId`。
- `SqliteWatchHistoryRepository.Save`：清 `from_other_device`（本机播放写入）。`List` 返回的 `MediaItem` 带 `ServerId`；`WatchHistoryEntry` 加 `bool FromOtherDevice`。

**Interfaces：** Consumes T02 的 `IMediaServerRepository` 及记录。Produces：上述 Core 记录的新属性、`ILibraryRepository.SetPreferredSource`、`WatchHistoryEntry.FromOtherDevice`。

**失败与回滚：** 修复后重跑本任务检查。迁移一经提交不再改写已有内容，改错时在同一任务内直接修 `0015`（尚未发布）。

**结果：** 已完成，提交 `4e736eb`，115 项存储测试通过。

### 实施步骤

- [x] **步骤 1：写测试** `SqliteMediaServerRepositoryTests`（临时目录里的新数据库）：
  - `Apply_sync_attaches_to_local_title_with_same_tmdb`：本地作品 `tmdb_id = 1399`，服务器剧 TMDB 1399 → 单集挂在本地作品下，没有新建作品。
  - `Apply_sync_creates_server_title_without_tmdb`：`group_key` 为 `srv:...`，`source = 'server'`。
  - `Apply_sync_marks_unseen_items_missing`。
  - `Save_metadata_merges_server_title`：先有服务器作品 TMDB 603，本地作品 `SaveMetadata` 匹配 603 → 服务器媒体挂到本地作品，服务器作品被删。
  - `Remove_deletes_history_and_keeps_media`。
  - `Reconnect_restores_items_by_path`。
  - `Server_items_are_listed_but_not_probed_or_queued`：`ListTitles` 有，`ListProbePending`、`ListMetadataPending` 没有。
  - `Pending_progress_keeps_latest_per_media`。
- [x] **步骤 2：实现**迁移和仓储改动。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~Storage"
```

预期：全部通过（含既有存储测试）。提交 `feat(media-server): T03 store servers and server items`。

## T04：HTTP 客户端、类型判断与局域网发现

**目标与验收：** `JellyfinClient`、`EmbyClient` 按方案第 1.1 节的路由和认证头工作；`ServerTypeProbe` 按方案第 1.2 节判断类型和版本；`UdpServerDiscovery` 能解析回复；日志不含令牌和地址。全部用假 `HttpMessageHandler` 和虚构 JSON 夹具测试。

**阅读入口：** 方案第 1、2 节；`tmp/src-research` 不入库，Jellyfin 字段以本计划“规格依据 A”和下表为准；现有 HTTP 用法参考 `Infrastructure/Metadata/TmdbMetadataProvider.cs`（`SocketsHttpHandler`、源生成 JSON、重试与日志写法）。

**Files：**

- Create：`source/CineGloss.Infrastructure/MediaServers/Http/`
  - `MediaServerJson.cs`：DTO 和 `JsonSerializerContext`，属性名大小写不敏感；
  - `MediaServerHttp.cs`：共享 `HttpClient` 的工厂，`ConnectTimeout` 10 秒，请求超时 30 秒，自动解压；
  - `MediaBrowserClient.cs`、`JellyfinClient.cs`、`EmbyClient.cs`、`MediaServerClients.cs`、`ServerTypeProbe.cs`、`UdpServerDiscovery.cs`。
- Modify：`Core/Abstractions/AppSettings.cs`：加 `MediaServerSettings { string? DeviceId }`，`AppSettings.MediaServer`。
- Test：`source/tests/CineGloss.Infrastructure.Tests/MediaServers/`
  - `MediaServerClientTests.cs`、`ServerTypeProbeTests.cs`、`UdpServerDiscoveryTests.cs`；
  - `Fixtures/` 下的 JSON：`jellyfin-public-info.json`、`emby-public-info.json`、`auth.json`、`views.json`、`items-movies.json`、`items-episodes.json`、`item-detail.json`。片名全部虚构，例如“Harbor Lights”“Night Ferry”。

**请求约定：**

| 项 | Jellyfin | Emby |
| --- | --- | --- |
| 基础地址 | `{Address}` | `{Address}/emby` |
| 登录前的头 | `Authorization: MediaBrowser Client="CineGloss", Device="<设备名>", DeviceId="<设备 ID>", Version="<版本>"` | `X-Emby-Authorization: Emby Client="CineGloss", Device="<设备名>", DeviceId="<设备 ID>", Version="<版本>"` |
| 登录后的头 | 上一行末尾加 `, Token="<令牌>"` | 上一行，另加 `X-Emby-Token: <令牌>` |
| 媒体库 | `GET /UserViews?userId={u}` | `GET /Users/{u}/Views` |
| 条目页 | `GET /Items?userId={u}&parentId={lib}&includeItemTypes={Movie\|Series\|Episode}&recursive=true&fields={F}&startIndex={s}&limit={n}&enableUserData=true&enableImageTypes=Primary,Backdrop,Logo&imageTypeLimit=1` | `GET /Users/{u}/Items?ParentId=…&IncludeItemTypes=…&Recursive=true&Fields={F}&StartIndex=…&Limit=…&EnableUserData=true&EnableImageTypes=Primary,Backdrop,Logo&ImageTypeLimit=1` |
| 单个条目 | `GET /Items/{id}?userId={u}&fields=MediaSources` | `GET /Users/{u}/Items/{id}?Fields=MediaSources` |
| 用户数据 | `GET /UserItems/{id}/UserData?userId={u}` | 单个条目里的 `UserData` |
| 标为已看 | `POST /UserPlayedItems/{id}?userId={u}` | `POST /Users/{u}/PlayedItems/{id}` |
| 库内条目数 | 条目页带 `limit=0`，取 `TotalRecordCount` | 同左 |

- `{F}` = `ProviderIds,Overview,Genres,DateCreated,MediaSources,Taglines,People,OriginalTitle`。
- **两家相同的接口**（前面加基础地址）：
  - `GET /System/Info/Public`
  - `POST /Users/AuthenticateByName`（正文 `{"Username":…,"Pw":…}`，取 `AccessToken`、`User.Id`、`User.Name`）
  - `POST /Sessions/Logout`
  - `POST /Sessions/Playing`、`/Sessions/Playing/Progress`、`/Sessions/Playing/Stopped`（正文 `ItemId`、`MediaSourceId`、`PositionTicks`、`IsPaused`、`PlayMethod: "DirectPlay"`、`PlaySessionId`、`CanSeek: true`）
  - `GET /Videos/{id}/stream?static=true&mediaSourceId={ms}`
  - `GET /Videos/{id}/{ms}/Subtitles/{index}/Stream.{fmt}`
  - `GET /Items/{id}/Images/{Primary|Logo}?tag=…&maxWidth=…`，背景为 `/Images/Backdrop/0?tag=…&maxWidth=…`
  - Ping 用 `GET /System/Info/Public`，带认证头。
- 头里的值经 `Uri.EscapeDataString` 处理（设备名可能含中文）。设备名为 `Environment.MachineName`，版本取应用的 `AppVersion.Informational`：由 App.Windows 组装时传入 `MediaBrowserClientOptions(string DeviceName, string Version, Func<string> deviceId)`。设备 ID 首次用到时生成 GUID（`N` 格式）写进 `AppSettings.MediaServer.DeviceId`。
- **DTO 映射**：
  - `Type` 为 `Movie`、`Series`、`Episode`；
  - `ProviderIds.Tmdb`（键大小写不敏感）解析为整数；
  - `ParentIndexNumber` 对应季，`IndexNumber` 对应集；
  - `Taglines[0]` 对应标语；
  - `People` 里 `Type = Actor` 的前 10 个名字为演员；
  - `ImageTags.Primary`、`ImageTags.Logo`、`BackdropImageTags[0]` 为图片标签；
  - `MediaSources[0]` 映射为 `ServerMediaSource`，其中 `MediaStreams` 的 `Index`、`Type`、`Codec`、`Language`、`DisplayTitle`（或 `Title`）、`IsExternal`、`IsForced`、`Width`、`Height`、`VideoRange`、`VideoRangeType`、`Channels`、`Path`；
  - `UserData` 的三个字段。
  - 库的 `CollectionType` 为 `movies` 或 `tvshows` 才保留。
- **错误分类**：
  - 连接失败、超时 → `Unreachable`；
  - 登录返回 401 → `BadCredentials`；
  - 其他请求返回 401 → `Unauthorized`；
  - 其他非 2xx → `Failed`。
- **类型判断**：
  - 地址去掉末尾 `/`；只填了主机时补 `http://` 和 `:8096`。
  - 先请求 `{a}/System/Info/Public`：`ProductName` 含 `Jellyfin` → Jellyfin。
  - 否则请求 `{a}/emby/System/Info/Public`：有 `Id` 和 `Version` → Emby。
  - 都不是 → `NotMediaServer`。
  - 版本下限 Jellyfin 10.9、Emby 4.8，低于下限 → `TooOld`。
- **发现**：
  - 绑定任意端口的 UDP 套接字，开启广播；
  - 向 `255.255.255.255:7359` 和每个状态为 Up 的 IPv4 网卡的广播地址，各发 `who is JellyfinServer?` 和 `who is EmbyServer?`；
  - 收集窗口内的回复，JSON 字段 `Address`、`Id`、`Name`；
  - 类型按回复对应的探测决定，回复不能对应探测时，用 `ServerTypeProbe` 判断；按 `Id` 去重。
  - 解析写成可单测的静态方法 `UdpServerDiscovery.ParseReply(byte[] data, ServerKind probeKind)`。
- **日志**：每个请求写一行 `mediaserver`，内容为 `<kind> <接口名> <状态码> <毫秒>`，接口名取自固定的枚举字符串（如 `items`、`playing.stopped`）。

**Interfaces：** Consumes T02 的 `IServerProbe`、`IMediaServerClient`、`IMediaServerClients` 和记录。Produces：`MediaServerClients`（实现 `IMediaServerClients`）、`ServerTypeProbe`（实现 `IServerProbe`），以及 `MediaBrowserClientOptions`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成，提交 `0a6eb73`，10 项替身测试通过，Debug 构建 0 警告、0 错误。

### 实施步骤

- [x] **步骤 1：写测试**。假 handler 记录每个请求的方法、URL、头、正文，按路径返回夹具。至少包括：
  - `Jellyfin_login_sends_authorization_header_and_parses_token`；
  - `Emby_login_uses_emby_prefix_and_x_emby_authorization`；
  - `Jellyfin_items_use_new_routes`（URL 以 `/Items?userId=` 开头，不含 `/Users/`）；
  - `Emby_items_use_user_routes`；
  - `Items_map_tmdb_season_episode_streams_and_userdata`；
  - `Libraries_keep_movies_and_tvshows_only`；
  - `Unauthorized_maps_to_error`；
  - `Login_401_maps_to_bad_credentials`；
  - `Stream_uri_has_no_token`；
  - `Log_lines_contain_no_token_or_address`；
  - `Probe_detects_jellyfin_by_product_name`；
  - `Probe_falls_back_to_emby_prefix`；
  - `Probe_rejects_old_version`；
  - `Probe_normalizes_bare_host`（`192.168.1.10` → `http://192.168.1.10:8096`）；
  - `Parse_reply_reads_address_id_name`。
- [x] **步骤 2：实现**，并在 `AppServices.cs` 注册 `MediaServerHttp`、`IMediaServerClients`、`IServerProbe`。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~MediaServers"
dotnet build source/CineGloss.slnx -c Debug
```

预期：测试全部通过，构建 0 警告。提交 `feat(media-server): T04 Jellyfin and Emby clients`。

## T05：同步与扫描队列

**目标与验收：** 同步按方案第 4 节（拆分后在 `architecture-sources-sync.md` 第 1 节）读取、写入、下载图片、读入进度，并和文件夹扫描排在同一个串行队列里。扫描状态带服务器行；服务器掉线时这一轮停止，已有数据保留。

**阅读入口：** 拆分后的同步方案；`LibraryService.cs`（`Enqueue`、`ProcessQueueAsync`、`SetRootStatus`）；`MetadataService.cs` 的图片下载（并发 4、临时文件改名）；`AppDataPaths.cs` 的海报目录。

**Files：**

- Create：`source/CineGloss.Core/MediaServers/IServerSyncRunner.cs`（`IServerSyncRunner`、`ServerSyncResult`、`IPendingProgressReplayer`）、`source/CineGloss.Infrastructure/MediaServers/MediaServerSyncService.cs`、`ServerImageCache.cs`。
- Modify：
  - `LibraryService.cs`：队列项改为 `private abstract record LibraryJob`，含 `RootJob(long RootId)` 和 `ServerJob(long ServerRowId)`；
  - `Core/Library/ILibraryService.cs`：加 `void SyncServers(IReadOnlyCollection<long>? serverRowIds = null)`；
  - `Core/Library/LibraryScanStatus.cs`：确认 T02 的 `Servers`；
  - `AppServices.cs`。
- Test：`source/tests/CineGloss.Infrastructure.Tests/MediaServers/MediaServerSyncServiceTests.cs`（假 `IMediaServerClient` 加真实 SQLite 仓储）；回归 `LibraryServiceTests`。

**接口：**

```csharp
public sealed record ServerSyncResult(ServerState State, int Added, int Updated, int Missing);
public interface IServerSyncRunner
{
    Task<ServerSyncResult> SyncAsync(long serverRowId, IProgress<int> readItems, CancellationToken ct);
}
// Core.Library
public enum SyncPhase { Waiting, Syncing, Done, Offline, Expired }
public sealed record ServerSyncState(long ServerRowId, string Name, ServerKind Kind, SyncPhase Phase, int ReadItems);
public sealed record LibraryScanStatus(bool IsScanning, IReadOnlyList<RootScanState> Roots, int Added, int Missing,
    IReadOnlyList<ServerSyncState> Servers);
```

`IServerSyncRunner` 放 Core `MediaServers`，`MediaServerSyncService` 实现它。`LibraryService` 构造时多一个 `IServerSyncRunner? servers` 和 `IMediaServerRepository? serverRepository` 参数（测试可传空）。

**同步流程（`SyncAsync`）：**

1. 取服务器行和令牌（`MediaServerSecrets.TokenKey`）。没有令牌 → 状态 `Expired`，返回。
2. `GetLibrariesAsync`：与已存的库合并。已有的保留 `IsSelected`，新出现的设为不选中，消失的删去。更新库内条目数，写回。
3. 对每个选中的库，按 500 条分页读：电影库读 `Movie`，剧集库先读 `Series` 再读 `Episode`。每读一页报告累计条数。单集的 `SeriesId` 不在本库的 `Series` 里时跳过。
4. `ApplySync` 写入。
5. 对 `ImagesToFetch` 用 `ServerImageCache` 下载：海报 342、背景 1280、Logo 800。文件名 `srv-<服务器 Id>-<条目 ID>-<poster|backdrop|logo>-<tag>.jpg`，放进现有海报目录。最多 4 个同时下载，先写 `.tmp` 再改名；成功后 `SaveTitleImages`，签名为三个标签用 `|` 连起来。
6. 对 `Progress` 逐条执行：`ProgressConflictResolver.Resolve`（本机记录取 `IWatchHistoryRepository.Find`，`pushedUtc` 取 `GetPushedUtc`），`TakeRemote` 时调用 `ApplyRemoteProgress`。
7. 调用 `IPendingProgressReplayer.ReplayAsync(serverRowId, ct)`。这个接口由 T07 实现，T05 先在 Core 定义，空实现注册。
8. 状态 `Online`、`last_sync_utc`，更新 `MediaServerStates`。
9. **错误处理**：
   - `MediaServerException(Unreachable)` 或 `HttpRequestException` → `Offline`；
   - `Unauthorized` → `Expired`；
   - 其他异常 → `Offline` 并写日志错误分类。
   - 都不抛出，返回 `ServerSyncResult`；已写入的不回滚。

**队列：**

- `RescanAll()` 把所有文件夹和所有 `online`、`offline` 的服务器入队，`expired` 的不入队。
- `Start()` 时同样入队服务器。`SyncServers(ids)` 只入队指定服务器。
- 服务器任务的阶段对应到 `ServerSyncState`；`Added`、`Missing` 计入总数；有变化时 `changes.Notify()`。

**Interfaces：** Consumes T02、T03、T04。Produces `IServerSyncRunner`、`IPendingProgressReplayer { Task ReplayAsync(long serverRowId, CancellationToken ct); }`、`ILibraryService.SyncServers`、`LibraryScanStatus.Servers`。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成，提交 `648d12a`，19 项定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `Sync_pages_movies_and_episodes_and_applies`（两页电影、一部剧三集，计数正确，`readItems` 报告递增）；
  - `Sync_adds_new_libraries_unselected`；
  - `Sync_skips_unchanged_images`（第二轮签名相同不下载）；
  - `Sync_takes_newer_remote_progress`；
  - `Keeps_items_when_server_goes_offline_mid_sync`（第二页抛 `Unreachable` → 结果 `Offline`，第一轮已有的条目仍在库）；
  - `Unauthorized_marks_expired`；
  - `LibraryServiceTests.Rescan_queues_roots_and_online_servers`（假 runner，检查 `ScanStatus.Servers` 的阶段从 `Waiting` 到 `Done`）。
- [x] **步骤 2：实现**并注册（`MediaServerSyncService`、`ServerImageCache`、空的 `IPendingProgressReplayer`、`MediaServerStates` 单例启动时 `Load`）。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~MediaServers|FullyQualifiedName~LibraryServiceTests"
```

预期：全部通过。提交 `feat(media-server): T05 sync servers through the scan queue`。

## T06：播放与字幕读取

**目标与验收：**

- 服务器条目能通过 `PlaybackLauncher` 准备播放，mpv 带认证头打开，URL 不含令牌；
- 离线或登录失效时启动器返回原因，不进播放页；
- 内封字幕通过 `HttpRangeStream` 用现有读取器读出，与本地读同一文件时条目和 `source_hash` 相同；
- 外挂字幕下载到缓存文件后照常读取；
- `PlaybackState` 能反映缓冲和网络中断。

**阅读入口：** 方案第 5、6 节和细化 B1、B4、B5；`LocalSubtitleSource.cs`、`ExternalSubtitleFinder.cs`；`MatroskaSubtitleReader`、`Mp4SubtitleReader` 的 `Open`、`Read`；`MpvPlaybackEngine.cs`（`OpenAsync`、`UpdateProperty`、`EndFile`、构造函数里的属性观察列表）；`PlaybackLauncher.cs`；`App.xaml.cs` 的 `OpenPathAsync`；`source/CineGloss.Core/Subtitles/SourceHash.cs`（`SourceHash.Compute`）。

**Files：**

- Create：
  - `source/CineGloss.Infrastructure/MediaServers/HttpRangeStream.cs`、`ServerVideoSource.cs`、`MediaVideoSourceFactory.cs`、`MediaAvailabilityService.cs`；
  - `source/CineGloss.Infrastructure/Subtitles/EmbeddedSubtitleReader.cs`、`ExternalSubtitleFile.cs`、`ServerSubtitleSource.cs`、`MediaSubtitleSourceFactory.cs`。
- Modify：
  - `Core/Playback/IVideoSource.cs`：`HttpHeaders` 默认成员；
  - `Core/Playback/PlaybackState.cs`：`public bool IsBuffering { get; init; }`、`public bool StreamFailed { get; init; }`；
  - `Core/Subtitles/SubtitleTrack.cs`：`public bool IsServerFile { get; init; }`；
  - `Infrastructure/Subtitles/LocalSubtitleSource.cs`：改为组合 `EmbeddedSubtitleReader` 和 `ExternalSubtitleFile`，行为不变；
  - `Infrastructure/Mpv/MpvPlaybackEngine.cs`；
  - `Presentation/Playback/PlaybackLauncher.cs`；
  - `App.Windows/App.xaml.cs`；
  - `AppServices.cs`：`IVideoSourceFactory` 改为 `MediaVideoSourceFactory`，`ISubtitleSourceFactory` 改为 `MediaSubtitleSourceFactory`，注册 `IMediaAvailability`。
- Test：
  - `source/tests/CineGloss.Infrastructure.Tests/MediaServers/HttpRangeStreamTests.cs`、`ServerVideoSourceTests.cs`；
  - `source/tests/CineGloss.Infrastructure.Tests/Subtitles/ServerSubtitleSourceTests.cs`；
  - 回归：`LocalSubtitleSourceTests`、`MatroskaSubtitleReaderTests`、`Mp4SubtitleReaderTests`、`ExternalSubtitleFinderTests`；
  - `source/tests/CineGloss.Presentation.Tests/Playback/PlaybackLauncherTests.cs`（已有则加用例）。

**接口与规则：**

```csharp
public sealed class HttpRangeStream(HttpMessageInvoker http, Uri uri,
    IReadOnlyList<KeyValuePair<string, string>> headers, long length,
    int blockSize = 1 << 20, int cachedBlocks = 16) : Stream
// CanRead/CanSeek true, CanWrite false; Read(Span<byte>) and ReadAsync both supported;
// each miss sends GET with Range: bytes=a-b aligned to blockSize (sync path uses HttpMessageInvoker.Send);
// 206 required: 200 or other status -> IOException("range request not honoured"); 401 -> MediaServerException(Unauthorized);
// LRU cache of cachedBlocks blocks; reading past Length returns 0.

public sealed class ServerVideoSource : IVideoSource
{
    // PlaybackUri = client.StreamUri(...).ToString(); HttpHeaders = client.AuthHeaders(connection);
    // OpenReadAsync -> new HttpRangeStream(..., length = ref.Size); Identity = (path, size, created)
    public ServerMediaRef Media { get; }
    public ServerConnection Connection { get; }
    public IMediaServerClient Client { get; }
}

public sealed class MediaVideoSourceFactory(LocalFileVideoSourceFactory local, IMediaServerRepository servers,
    MediaServerStates states, IMediaServerClients clients, ISecretStore secrets, MediaServerHttp http) : IVideoSourceFactory
// TryCreate: ServerItemPath.TryParse -> FindMedia(path) -> server Online + token present -> ServerVideoSource; else null.
// Non-server paths go to local.

public sealed class MediaAvailabilityService(IMediaServerRepository servers, MediaServerStates states,
    Func<string, bool> fileExists) : IMediaAvailability
// server path: unknown media or server row missing -> MissingFile; Offline/Expired -> with name; local path -> fileExists.

public enum EmbeddedContainer { None, Matroska, Mp4 }
public static class EmbeddedSubtitleReader
{
    public static EmbeddedContainer FromExtension(string extension);       // existing .mkv/.mka/.webm, .mp4/.m4v/.mov
    public static EmbeddedContainer FromServerContainer(string? container); // contains mkv|matroska|webm -> Matroska; mp4|mov|m4v -> Mp4
    public static ValueTask<IReadOnlyList<SubtitleTrack>> ListAsync(Func<CancellationToken, ValueTask<Stream>> open,
        EmbeddedContainer container, CancellationToken ct);
    public static ValueTask<SubtitleReadResult> ReadAsync(Func<CancellationToken, ValueTask<Stream>> open,
        EmbeddedContainer container, IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct);
}
public static class ExternalSubtitleFile
{
    public static Task<IReadOnlyList<Cue>> ReadAsync(SubtitleTrack track, CancellationToken ct); // decode + Srt/Ass parse + Cues.Build
}
```

- **`ServerSubtitleSource(ServerVideoSource video, string cacheDirectory)`**：
  - 列轨：内封轨按 `FromServerContainer(Media.Container)` 读；外挂轨先 `GetItemAsync` 取流列表，选 `Type = Subtitle`、`IsExternal`、编码为 `srt`、`subrip`、`ass`、`ssa` 的流，按原格式（`subrip` 记作 `srt`，`ssa` 记作 `ass`）下载到 `<cacheDirectory>\<服务器行 ID>-<条目 ID>-<Index>.<srt|ass>`（已存在且非空就不重下）。
  - 每条外挂轨：ID 为 `file:<Path 的文件名>`（`Path` 可读时）或 `ext:<Index>`；`IsExternal`、`IsServerFile = true`；`ExternalPath` 指向缓存文件；`ExtractorVersion` 同本地（`srt-2` 或 `ass-2`）；语言、标题、强制取自流。
  - 读条目时外挂轨走 `ExternalSubtitleFile.ReadAsync`。
  - 下载失败的轨记入 `Failures`（`ex.GetType().Name`），不影响其他轨。
- **`MediaSubtitleSourceFactory.Create(video)`**：`ServerVideoSource` → `ServerSubtitleSource`（缓存目录 `AppDataPaths` 下的 `Cache\server-subtitles`），其余 → `LocalSubtitleSource`。
- **`MpvPlaybackEngine`**：
  - `OpenAsync` 在 `loadfile` 前清空并逐个追加 `http-header-fields`（B1）；本地文件只清空。
  - 观察 `paused-for-cache`（flag），映射到 `IsBuffering`。
  - 文件已打开后收到 `EndFile` 且 `Error < 0` 时，`StreamFailed = true`（打开阶段的错误仍走 `FinishOpen`）；下一次 `OpenAsync` 成功后清除。
- **`PlaybackLauncher(IVideoSourceFactory, IMediaItemRepository, IWatchHistoryRepository, IMediaAvailability)`**：先 `Check(path)`。不是 `Available` 时，`MissingFile` 返回原来的 `LaunchResult.MissingFile`，其他返回新的 `LaunchResult.Unavailable(MediaAvailability Availability)`。
- **`App.OpenPathAsync`** 收到 `Unavailable`：
  - `ServerOffline` 弹对话框，标题“服务器离线”，正文为 UX-SRC-19 的“服务器‘名称’现在连不上”，按钮“确定”；
  - `ServerExpired` 弹同样的对话框，标题“登录已失效”，正文“服务器‘名称’的登录已失效”，主按钮“去重新登录”，点了打开设置的媒体库。

**Interfaces：** Consumes T02～T04。Produces：`HttpRangeStream`、`ServerVideoSource`（T07 用 `Media`、`Connection`、`Client`）、`PlaybackState.IsBuffering/StreamFailed`（T09 用）、`LaunchResult.Unavailable`、`SubtitleTrack.IsServerFile`（T09 用）。

**失败与回滚：** 修复后重跑本任务检查。拆分 `LocalSubtitleSource` 后若既有字幕测试失败，以既有测试为准修改新代码，不改既有测试的断言。

**结果：** 已完成，提交 `0437eef`，58 项基础设施测试、6 项启动器测试通过，显式测试 1 项跳过，Debug 构建 0 警告、0 错误。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `HttpRangeStreamTests`：用内存字节数组的假 handler，按 `Range` 头返回 206。包括 `Reads_across_block_boundaries`、`Seeks_and_reuses_cached_blocks`（同一块只请求一次）、`Rejects_full_response_to_range_request`、`Returns_zero_past_end`、`Maps_401_to_unauthorized`。
  - `ServerSubtitleSourceTests.Embedded_tracks_match_local_read`：用 `tmp/samples/sample.mkv` 和 `sample.mp4` 的字节作假服务器，经 `ServerSubtitleSource` 读出的轨和条目，与 `LocalSubtitleSource` 读同一文件逐条相等，并比较两边的 `SourceHash.Compute(cues)`（`source/CineGloss.Core/Subtitles/SourceHash.cs`）相等。
  - `ServerSubtitleSourceTests.External_srt_downloads_to_cache_and_reads`：假服务器返回 `tmp/samples/external/clip.srt`，`ExternalPath` 在缓存目录，条目与本地读该文件相同。
  - `ServerSubtitleSourceTests.Failed_download_reports_failure_only_for_that_track`。
  - `ServerVideoSourceTests.Playback_uri_has_no_token`。
  - `PlaybackLauncherTests.Offline_server_returns_unavailable_with_name`。
- [x] **步骤 2：实现**以上改动和注册。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~MediaServers|FullyQualifiedName~Subtitles"
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~PlaybackLauncher"
dotnet build source/CineGloss.slnx -c Debug
```

预期：全部通过，构建 0 警告。提交 `feat(media-server): T06 play server files and read their subtitles`。

## T07：进度上报与离线补写

**目标与验收：**

- 播放服务器条目时按方案第 7.1 节上报：开始、暂停、每 30 秒、结束和退出；
- 达到阈值时标为已看；成功后写 `pushed_utc`；
- 失败时写待补写表并发 `ProgressDeferred` 通知（每次播放只发一次），遇 401 时发 `LoginExpired`；
- 同步时按方案第 7.3 节补写；
- 本地文件不触发任何网络请求。

**阅读入口：** 拆分后的同步方案第 2 节；`WatchProgressTracker.cs`；`PlayerPage.xaml.cs` 第 190～215 行（构造 tracker）；T06 的 `ServerVideoSource`。

**Files：**

- Create：`source/CineGloss.Infrastructure/MediaServers/ServerPlaybackReporter.cs`（同时实现 `IPlaybackReporter` 和 T05 的 `IPendingProgressReplayer`）。
- Modify：`Presentation/Player/WatchProgressTracker.cs`（构造函数加 `IPlaybackReporter reporter`）、`App.Windows/Pages/PlayerPage.xaml.cs`、`AppServices.cs`（替换 T05 的空实现）。
- Test：`source/tests/CineGloss.Presentation.Tests/Player/WatchProgressTrackerTests.cs`（已有则加用例）、`source/tests/CineGloss.Infrastructure.Tests/MediaServers/ServerPlaybackReporterTests.cs`。

**规则：**

- **`WatchProgressTracker`**：
  - 第一次收到 `IsLoaded && HasStarted` 时调用 `Started(mediaId, Position)`；
  - 每次因暂停保存时调用 `Progress(..., paused: true)`；
  - 定时保存时，距上次上报满 30 秒（用 `IClock`）就调用 `Progress(..., paused: false)`；
  - 结束或 `Stop()` 时调用 `Stopped(mediaId, Position, completed)`，`completed` 与写入本机的值相同。
- **`ServerPlaybackReporter(IMediaServerRepository, IMediaServerClients, ISecretStore, MediaServerStates, IClock, IAppLog)`**：
  - 用 `FindMediaById(mediaId)` 取服务器条目；取不到（本地文件）直接返回，不发请求。
  - 每台服务器一个串行发送队列（`Channel<Func<Task>>`），调用方不等待。
  - 每次 `Started` 生成新的 `PlaySessionId`（GUID `N`），存在内存里，之后的 `Progress`、`Stopped` 共用。
  - `Stopped` 带 `completed` 时另发 `MarkPlayedAsync`。
  - 成功后 `MarkPushed(mediaId, now)`。
  - 发送失败（`Unreachable` 或超时）时 `SavePending`（位置、完成、本机时间），把状态记为 `Offline`，并对这次播放发一次 `ProgressDeferred`。
  - `Unauthorized` 时状态记为 `Expired`，发 `LoginExpired`，不写待补写行。
- **`ReplayAsync(serverRowId)`**：对 `ListPending` 的每一行执行下面的步骤；遇到网络错误时停止，保留剩余行。
  1. 取 `GetUserDataAsync`；
  2. `ProgressConflictResolver.ResolvePending` 为 `Discard` 时删行；
  3. 为 `Replay` 时发 `Started` 加 `Stopped`（同一个新会话 ID），完成的另发标为已看，然后 `MarkPushed` 并删行。
- **`PlayerPage`** 订阅 `Notice`，交给 T09 的提示条；本任务只把事件接到 `PlayerViewModel` 的一个 `ServerNotice? Notice` 属性上。

**Interfaces：** Consumes T02、T03、T05 的 `IPendingProgressReplayer`、T06 的 `ServerVideoSource`。Produces：`PlayerViewModel.Notice`（T09 显示）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成，提交 `846adf4`，8 项 Presentation 和 9 项 Infrastructure 定向测试通过。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `WatchProgressTrackerTests.Reports_start_pause_and_stop`；
  - `WatchProgressTrackerTests.Reports_progress_every_thirty_seconds`（假时钟加假定时器，35 秒内只报一次进度）；
  - `ServerPlaybackReporterTests.Local_media_sends_nothing`；
  - `Stopped_completed_marks_played_and_records_push`；
  - `Network_failure_saves_pending_and_notifies_once`；
  - `Unauthorized_marks_expired_and_notifies`；
  - `Replay_discards_when_watched_elsewhere`；
  - `Replay_sends_start_and_stop_then_deletes`。
- [x] **步骤 2：实现**并注册。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~WatchProgressTracker"
dotnet test source/tests/CineGloss.Infrastructure.Tests/CineGloss.Infrastructure.Tests.csproj --filter "FullyQualifiedName~ServerPlaybackReporter|FullyQualifiedName~MediaServerSyncService"
```

预期：全部通过。提交 `feat(media-server): T07 report playback progress to servers`。

## T08：设置页服务器小节与连接对话框

**目标与验收：** 设置 → 媒体库分成“文件夹”和“媒体服务器”两个小节，服务器行按 UX-SRC-02 显示四种状态和按钮。连接对话框按 UX-SRC-03～07 走三步和结果页；“选择媒体库”“断开”“重新登录”按 UX-SRC-07、08、02 工作。媒体库为空时首页显示第三张卡片（UX-SRC-01）。连接对话框的状态机有单元测试。

**阅读入口：**

- 产品设计 UX-SRC-01～10、原型 `sources.html` 的“设置”“连接服务器”两个场景；
- 现有设置页 `SettingsPage.xaml` 的媒体库部分和 `LibrarySettingsViewModel.cs`；
- 现有对话框写法：`RematchViewModel` 和对应 XAML，以及 `App.xaml.cs` 的 `ContentDialog`；
- 手柄 B 键的处理：`product-design-keys.md` 和 `architecture-input.md` 中对话框返回键一节；
- 首页空状态：`HomeViewModel.cs`、`HomePage.xaml`。

**Files：**

- Create：`source/CineGloss.Presentation/MediaServers/`
  - `MediaServerListViewModel.cs`（服务器行集合，订阅 `MediaServerStates.Changed` 和 `ILibraryService.ScanStatusChanged`）；
  - `MediaServerRowItem.cs`；
  - `ServerStatusText.cs`（状态行文案，纯函数）；
  - `ConnectServerViewModel.cs`（状态机）；
  - `ServerLibraryItem.cs`；
  - `source/CineGloss.Presentation/Text/RelativeTimeText.cs`；
  - 另建 `source/CineGloss.App.Windows/Controls/ConnectServerDialog.xaml(.cs)`。
- Modify：`LibrarySettingsViewModel.cs`、`SettingsPage.xaml(.cs)`、`HomeViewModel.cs`、`HomePage.xaml(.cs)`、`AppServices.cs`。
- Test：`source/tests/CineGloss.Presentation.Tests/MediaServers/ConnectServerViewModelTests.cs`、`ServerStatusTextTests.cs`；`source/tests/CineGloss.Presentation.Tests/Text/RelativeTimeTextTests.cs`。

**状态机（`ConnectServerViewModel`）：**

```csharp
public enum ConnectStep { Find, Login, Libraries, Done }
public sealed partial class ConnectServerViewModel(IServerProbe probe, IMediaServerClients clients,
    IMediaServerRepository servers, ISecretStore secrets, ILibraryService library, MediaServerStates states, IClock clock)
{
    public ConnectStep Step { get; }                       // observable
    public IReadOnlyList<DiscoveredServer> Discovered { get; }
    public DiscoveredServer? SelectedDiscovered { get; set; }
    public string Address { get; set; }                    // setting it clears SelectedDiscovered
    public string? AddressError { get; }
    public ServerEndpoint? Endpoint { get; }
    public string UserName { get; set; }
    public string? PasswordError { get; }
    public IReadOnlyList<ServerLibraryItem> Libraries { get; }
    public bool CanFinish { get; }                         // at least one selected
    public bool IsBusy { get; }
    public string DoneText { get; }                        // "正在同步 n 部影片，顶栏的扫描标记会显示进度。同步时浏览页照常可用。"
    public Task StartAsync(CancellationToken ct);                       // discovery for 2 s
    public Task NextAsync(CancellationToken ct);                        // Find -> probe -> Login
    public Task LoginAsync(string password, CancellationToken ct);      // Login -> Libraries
    public Task FinishAsync(CancellationToken ct);                      // Libraries -> Done: save + SyncServers
    public bool Back();                                                 // Login->Find, Libraries->Login; Find returns false (close)
    public bool ShowsProgress { get; }                                  // false when started by StartLibrariesAsync
    public Task StartReloginAsync(MediaServerInfo server, CancellationToken ct);   // Step = Login, Endpoint from stored row; Back closes
    public Task StartLibrariesAsync(MediaServerInfo server, CancellationToken ct); // Step = Libraries, stored selection; Finish saves, syncs, closes
}
```

- **错误文案**（照抄 UX-SRC-04、05）：
  - `Unreachable` 和 `TooOld` 以外的连接错误 → “连不上这个地址。检查地址和端口，以及电脑和服务器是否在同一个网络。”
  - `NotMediaServer` → “这个地址上不是 Jellyfin 或 Emby 服务器。”
  - `TooOld` → “服务器版本过旧，需要 Jellyfin 10.9 或 Emby 4.8 以上。”（产品设计未写，本计划给出）
  - `BadCredentials` → “用户名或密码错误。”
- **登录成功**：
  - `servers.Upsert(session, clock.UtcNow)`（同一服务器 Id 视为重新登录）；
  - `secrets.Write(TokenKey(serverId), token)`；
  - 密码字符串不保存在任何字段里（XAML 用 `PasswordBox`，只在点“登录”时取值传入）；
  - `GetLibrariesAsync` 填列表，默认全选，显示“电影库 · n 部”或“剧集库 · n 部”。
- **完成**：`SaveLibraries`，`MediaServerStates.Set(Online)`，`library.SyncServers([id])`，`DoneText` 里的 n 为选中库的条目数之和。
- **断开**（`MediaServerListViewModel.DisconnectAsync(row)`）：
  - 确认框文案照抄 UX-SRC-08，n 为 `MediaServerInfo.ItemCount`；
  - 确认后依次执行：`LogoutAsync`（失败忽略）、`secrets.Delete`、`servers.Remove`、`states.Remove`、`LibraryChanges.Notify()`。
- **服务器行**：`ServerStatusText.Format(MediaServerInfo info, ServerSyncState? sync, DateTimeOffset now)` 返回 `(string Text, StatusTone Tone)`，文案和颜色照抄 UX-SRC-02。“x 分钟前”用新建的 `Presentation/Text/RelativeTimeText.Format(DateTimeOffset then, DateTimeOffset now)`（项目里还没有相对时间格式化）：不到 1 分钟写“刚刚”，不到 60 分钟写“n 分钟前”，不到 24 小时写“n 小时前”，否则写“M月d日”。最近观看（UX-SRC-17 的“1 小时前”）也用它。
- **首页**：没有文件夹也没有服务器时显示三张卡片；第三张的标题、说明照抄 UX-SRC-01，点击打开连接对话框。

**Interfaces：** Consumes T02～T05。Produces：`ConnectServerViewModel.StartReloginAsync`（服务器行的“重新登录”按钮调用；T09 的提示条“去重新登录”只导航到设置的媒体库）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成，提交 `eae3368`，31 项定向测试通过，Debug 构建 0 警告、0 错误。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `ConnectServerViewModelTests`：
    - `Typing_address_clears_discovered_selection`；
    - `Probe_errors_map_to_spec_text`（`Unreachable`、`NotMediaServer` 两种）；
    - `Login_failure_sets_password_error`；
    - `Login_saves_token_and_lists_libraries_all_selected`；
    - `Finish_disabled_when_nothing_selected`；
    - `Finish_saves_libraries_and_queues_sync`；
    - `Back_walks_steps_and_closes_on_first`；
    - `Relogin_starts_at_login_and_updates_existing_server`；
    - `Libraries_mode_keeps_stored_selection_and_hides_progress`。
  - `ServerStatusTextTests`：四种状态各一条，检查文字。
  - `RelativeTimeTextTests`：30 秒、5 分钟、3 小时、2 天各一条。
- [x] **步骤 2：实现** ViewModel、XAML 和注册。对话框宽约 520px、三段进度条、底部左侧的手柄 B 提示，照原型。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj --filter "FullyQualifiedName~MediaServers|FullyQualifiedName~LibrarySettings|FullyQualifiedName~HomeViewModel|FullyQualifiedName~RelativeTimeText"
dotnet build source/CineGloss.slnx -c Debug
```

预期：全部通过，构建 0 警告。提交 `feat(media-server): T08 connect and manage servers in settings`。

## T09：浏览、详情、最近观看与播放页

**目标与验收：** UX-SRC-09、11～25 的界面部分全部实现：

- 扫描浮层有服务器行；
- 只在离线服务器上的卡片变暗并标“离线”；
- 详情页有“来源”行，可以选择播放哪一份并按作品记住；本地丢失时自动改放服务器，并显示提示；
- 服务器作品不显示“重新匹配”；
- 最近观看和“继续观看”显示服务器名和“在其他设备上观看”；
- 播放页能断网重连，有离线和登录失效提示条，字幕页有“来源”小节，外挂轨写“外挂 · 服务器上的 .srt”。

**阅读入口：**

- 产品设计 UX-SRC-09、11～25 和原型 `sources.html` 的“首页”“详情页”“播放页”“最近观看”场景；
- `ScanIndicatorViewModel.cs`；
- `PosterCardItem.cs`、`PosterWallViewModel.cs`、`HomeViewModel.cs`、`TitleDetailViewModel.cs`（`Reload`、`Primary`、`FromStart`、`RematchLabel`、`Files`）、`TitleFacts.cs`；
- `RecentViewModel.cs`、`RecentItem.cs`；
- `PlayerViewModel.cs`；
- `Player/Subtitles/`（字幕页轨道列表的标签 `SubtitleTrackLabel`、面板 ViewModel）；
- 对应 XAML 页面和卡片控件。

**Files：**

- Create：`source/CineGloss.Presentation/Player/ServerReconnectMonitor.cs`、`source/CineGloss.Presentation/Shell/ServerNoticeViewModel.cs`、`source/CineGloss.Presentation/Library/SourceCardItem.cs`。
- Modify：上表 T09 行列出的 Presentation 文件和 App.Windows 页面与控件；`HomeViewModel`、`RecentViewModel`、`TitleDetailViewModel` 的 `Func<string, bool> fileExists` 改为 `IMediaAvailability`（`TitleDetailViewModel` 另外仍需 `fileExists` 给 `PlaybackCopyPicker`）。
- Test：
  - `source/tests/CineGloss.Presentation.Tests/Player/ServerReconnectMonitorTests.cs`；
  - `Library/TitleDetailViewModelTests.cs`（加用例）；
  - `Recent/RecentViewModelTests.cs`（加用例）；
  - 回归：受影响的既有 Presentation 测试（构造参数改动后修正测试的组装代码，不改断言）。

**规则：**

- **扫描浮层**：`ScanFolderRow` 改为 `ScanSourceRow(string Icon, string Label, string Status)`。文件夹行的标签为路径；服务器行的标签为“名称 · 类型”。服务器行状态：`Waiting` 为“等待同步”，`Syncing` 为“正在同步 · 已读取 n 部”，`Done` 为“已完成”，`Offline` 和 `Expired` 为“无法连接，下次启动时再试”。
- **卡片离线**：`LibraryTitleSummary.IsServerOnly`，且这台服务器在 `MediaServerStates` 里是 `Offline` 或 `Expired` 时，`PosterCardItem.IsOffline = true`。卡片变灰变暗，左上角写“离线”，代替翻译状态；“剩 xx 分钟”换成“服务器离线”。`MediaServerStates.Changed` 触发重新加载（经现有的 `ReloadThrottle`）。
- **详情页**：
  - 来源卡片按来源分组：本地一张，每台服务器一张。
  - 文字照 UX-SRC-14：服务器卡片的路径处写“地址 · 媒体库名”。规格取该来源下第一条在库条目的技术信息，用 `MediaTechText` 格式化。
  - 将要播放的那一份由 `PlaybackCopyPicker` 决定，加白色描边并写“将播放这一份”。电影取唯一的一组副本；剧集用当前季第一集未看完的那组副本。
  - 点另一张卡片：`ILibraryRepository.SetPreferredSource(titleId, "local" 或服务器行 ID)` 后重新加载。离线的服务器卡片规格写红字“服务器离线”，不能选；本地丢失的写红字“找不到源文件”。
  - `LocalFellBack` 时来源行上方显示“本地文件找不到了，改放服务器上的这一份”。
  - 剧集的集列表按（季、集）去重，每集用 `PlaybackCopyPicker` 选出的那一份，`Primary`、`FromStart` 播放选中的路径。
  - 选不出可用副本时，播放按钮显示不可点的“服务器离线”（`ServerOffline`、`ServerExpired`）。
  - `IsServerSource` 时隐藏“重新匹配”，显示“资料来自服务器‘名称’；要修改请在服务器上重新识别”。
- **最近观看**：
  - 服务器条目的信息行前面加服务器图标和名称；
  - `FromOtherDevice` 时末尾写“在其他设备上观看”；
  - 离线时整行变暗，末尾加黄字“服务器离线”。
  - 首页“继续观看”的下方：来自其他设备时写“剩 xx 分钟 · 在其他设备上看到这里”；离线时写“服务器离线”；点离线卡片走 `OpenPathAsync` 的 `Unavailable` 提示（T06）。
- **重连（`ServerReconnectMonitor`）**：

```csharp
public enum ReconnectPhase { Connected, Reconnecting, ConnectionLost }
public sealed class ServerReconnectMonitor(Func<CancellationToken, Task> ping, ITimerFactory timers, IClock clock)
{
    public ReconnectPhase Phase { get; }
    public event EventHandler? PhaseChanged;
    public event EventHandler? ReopenRequested;     // raised when ping succeeds after StreamFailed
    public void Update(PlaybackState state);        // IsBuffering for 5 s continuously, or StreamFailed -> Reconnecting
    public void Retry();                            // ConnectionLost -> Reconnecting, restarts the 15 s window
}
```

- **重连规则**：
  - 进入 `Reconnecting` 时暂停播放，每 3 秒 ping 一次。
  - ping 成功时：缓冲已结束就回到 `Connected`；属于 `StreamFailed` 的发 `ReopenRequested`，`PlayerViewModel` 用最后的位置重新 `OpenAsync`，成功后回到 `Connected`。
  - 进入 `Reconnecting` 15 秒后仍未成功 → `ConnectionLost`。
  - 只给服务器条目创建监视器。
  - 界面文案照抄 UX-SRC-22，对话框里的 mm:ss 为最后的位置。“退出播放”走现有退出流程（进度照常保存和上报）。
- **提示条**：
  - `ServerNoticeViewModel` 汇总 `MediaServerStates` 中 `Expired` 的服务器，以及播放页的 `ProgressDeferred` 通知。
  - 播放页顶部：`ProgressDeferred` 时显示 UX-SRC-24 的“服务器离线，播放进度先记在本机，恢复后自动写回”。
  - Shell 页和播放页顶部：有 `Expired` 服务器时显示 UX-SRC-25 的“服务器‘名称’的登录已失效”和主按钮“去重新登录”，点了导航到设置的媒体库。
- **字幕页**：
  - 面板底部加“来源”小节（只对服务器条目）：一行写“名称 · 类型”，另一行写“原始文件 · 不转码 · <分辨率> <HDR> · <音轨格式>”，用 `MediaTechText` 格式化 `media_item` 的技术信息。
  - 轨道列表中 `IsServerFile` 的轨，说明写“外挂 · 服务器上的 .srt”（按格式写 `.srt` 或 `.ass`），并带现有的“外挂”标签。

**Interfaces：** Consumes T02～T08。Produces：不适用（末端界面）。

**失败与回滚：** 修复后重跑本任务检查。

**结果：** 已完成，提交 `013d521`，479 项 Presentation 测试通过，Debug 构建 0 警告、0 错误。

### 实施步骤

- [x] **步骤 1：写测试**：
  - `ServerReconnectMonitorTests`：
    - `Buffering_for_five_seconds_starts_reconnecting`；
    - `Short_buffering_is_ignored`；
    - `Ping_success_after_stream_failure_requests_reopen`；
    - `Fifteen_seconds_without_success_loses_connection`；
    - `Retry_restarts_window`。
  - `TitleDetailViewModelTests`：
    - `Merged_title_plays_local_by_default_and_shows_two_sources`；
    - `Choosing_server_source_is_remembered`；
    - `Missing_local_falls_back_with_hint`；
    - `Server_only_title_hides_rematch`；
    - `Offline_server_disables_play`。
  - `RecentViewModelTests.Server_item_shows_server_name_and_other_device`。
- [x] **步骤 2：实现**以上改动。
- [x] **步骤 3：运行**：

```powershell
dotnet test source/tests/CineGloss.Presentation.Tests/CineGloss.Presentation.Tests.csproj
dotnet build source/CineGloss.slnx -c Debug
```

预期：Presentation 测试全部通过，构建 0 警告。提交 `feat(media-server): T09 show server sources in browse and player`。

## T10：集成检查、文档登记与 PR

**目标与验收：** 任务分支变基到最新 `origin/main` 后全量测试通过；在本机的 Jellyfin 12.4 和 Emby 4.10.3.0 上按 SRC-01 验收标准各走一遍，确认方案中标“待实测”的 Emby 行为；规格去掉“尚未实现”；登记验收、索引和状态；开一个 PR，把用户检查清单交给用户。

**结果：** 已变基并重跑全量构建和测试，1,342 项通过、8 项显式跳过。Jellyfin 12.4.0 使用用户授权只读的第六季及临时测试密码，验证合并、字幕、续播和断线补写。Emby 4.10.3.0 使用合成剧集，验证字幕接口、进度和翻译复用。HDR 输出等用户检查项详见 [验收表](../acceptance.md)。

### 实施步骤

- [x] **步骤 0：变基**：`git fetch origin` 后 `git rebase origin/main`，冲突按“执行交接约定”的并行现场预案处理。
- [x] **步骤 1：全量构建和测试**（目录为执行目录）：`dotnet build source/CineGloss.slnx -c Debug` 0 警告；`dotnet test source/CineGloss.slnx` 全部通过（显式测试除外）。失败时回到对应任务修复，只重跑失败项。
- [x] **步骤 2：准备测试服务器**（全部在 `E:\watch\tmp\worktrees\media-server\tmp\servers\`）：
  - 下载与解压：
    - Jellyfin：`curl -L -o jellyfin.zip https://repo.jellyfin.org/files/server/windows/latest-stable/amd64/jellyfin_12.4-amd64.zip`，然后 `Expand-Archive jellyfin.zip jellyfin`。
    - Emby：`gh release download 4.10.3.0 -R MediaBrowser/Emby.Releases -p "embyserver-win-x64-4.10.3.0.7z"`，然后 `D:\Docker\7zr.exe x embyserver-win-x64-4.10.3.0.7z -oemby`。
  - 媒体：`Copy-Item -Recurse E:\watch\tmp\samples\library media`（合成样片）。
  - 判据：两个程序目录里各能找到 `jellyfin.exe` 和 `EmbyServer.exe`（路径以实际解压结果为准）。
  - 预案：下载超时时给 `curl` 和 `gh` 走 `127.0.0.1:10808` 代理重试；`jellyfin.exe` 旁没有 `ffmpeg.exe` 时，启动参数加 `--ffmpeg E:\watch\tmp\deps\ffmpeg\…\ffmpeg.exe`（用 `Get-ChildItem -Recurse -Filter ffmpeg.exe` 取路径）。
- [x] **步骤 3：Jellyfin 检查**。
  - **替代片源**：按用户确认，只读使用 `D:\迅雷云盘` 中的《权力的游戏》第六季。用 S06E03 的已有译文验证缓存复用，用 S06E04 复测断线补写。实测结果见 [验收表](../acceptance.md)。
  - **启动**：后台运行 `jellyfin.exe --datadir tmp\servers\jf-data --cachedir tmp\servers\jf-cache --logdir tmp\servers\jf-log`，记下进程 ID。`http://localhost:8096/System/Info/Public` 返回 200 后继续。
  - **启动向导**：用 `Invoke-RestMethod` 依次请求：
    - `POST /Startup/Configuration`，正文 `{"UICulture":"zh-CN","MetadataCountryCode":"CN","PreferredMetadataLanguage":"zh"}`；
    - `GET /Startup/User`；
    - `POST /Startup/User`，正文 `{"Name":"cgtest","Password":""}`；
    - `POST /Startup/RemoteAccess`，正文 `{"EnableRemoteAccess":false,"EnableAutomaticPortMapping":false}`；
    - `POST /Startup/Complete`。
  - **建库**：用 `POST /Users/AuthenticateByName` 取管理员令牌，然后：
    - `POST /Library/VirtualFolders?name=Shows&collectionType=tvshows&refreshLibrary=true`，指向 GoT 片源目录；
    - `POST /Library/VirtualFolders?name=Movies&collectionType=movies&refreshLibrary=true`，指向 `tmp\servers\media\Movies`；
    - 两者的正文都带 `LibraryOptions` 的 `PathInfos`、`SaveLocalMetadata: false`、`MetadataSavers: []`。
    - 等扫描结束（`GET /Library/VirtualFolders` 的刷新状态为空闲）。
    - GoT 没有 TMDB ID 时，用 `POST /Items/RemoteSearch/Apply/{剧的条目 ID}` 指定 TMDB 1399。
    - 完成后检查片源目录没有新增文件：`Get-ChildItem` 对比建库前的文件列表。
  - **应用**：复制 `E:\watch\tmp\appdata-reference` 到 `tmp\appdata-server`，设 `$env:CINEGLOSS_DATA_DIR = 'E:\watch\tmp\worktrees\media-server\tmp\appdata-server'`，`scripts/Start-App.ps1 -Library '<GoT 第五季目录>'`（后台；目录名用 `Get-ChildItem 'D:\迅雷云盘' -Directory -Filter '*第五季*'` 取）。这份测试数据没有媒体库，但有 S05E02、S05E03 的译文缓存。等扫描和 TMDB 匹配结束：权力的游戏是一部剧、有 TMDB 海报（截图 `local-got`）。预案：没有匹配上 TMDB（测试数据里没有 TMDB Key）时，下面的“合并”一项记“未验证”，其余照常。截图存 `tmp\server-shots\<名字>.png`。判据：
    - 设置 → 媒体库有两个小节（截图 `settings-empty-server`）。
    - **连接**：对话框第 1 步，列表里出现局域网发现到的 Jellyfin，或手动输入 `http://localhost:8096`。第 2 步写“已找到‘…’，是 Jellyfin 服务器”，输入用户名 `cgtest`、密码留空，登录。第 3 步列出 Shows 和 Movies 两个库（截图 `connect-libraries`）。完成后扫描标记出现服务器行，结束后服务器行状态为“在线 · n 部 · 上次同步：…”（截图 `settings-online`）。发现列表为空时记“局域网发现未验证”，继续手动输入。
    - **合并**：同步后权力的游戏仍是一张卡片；详情页“来源”行有“本地”和“Jellyfin · …”两张，默认播放本地（截图 `detail-merged`）；集列表不重复。
    - **只在服务器上的电影**：Movies 里的合成样片作为独立卡片出现，没有“重新匹配”，显示“资料来自服务器…”。
    - **播放服务器那一份**：点服务器来源卡片，播放 S05E02（本地已有译文缓存的一集）。画面出现；字幕页列出内封的英文和中文字幕轨，“来源”小节写“原始文件 · 不转码 · 2160p HDR10 · …”。翻译按钮显示与本地同一集一致的已翻译状态（缓存共用，UX-SRC-23）（截图 `play-server`）。
    - **画质**（SRC-01 验收）：应用日志里这次播放的 `playback.started` 行为 `width=3840 height=2160`，紧随的目标输出行（`LogTarget` 写的 `start`）与本地播放同一集时的 HDR 输出一致（对比 `tmp\appdata-server\Logs\` 里先前本地播放的同类行）。
    - 应用日志 `tmp\appdata-server\Logs\` 中没有 `Token=`、`X-Emby-Token`、`localhost:8096` 字样：`Select-String` 计数为 0。
    - **进度同步**：播到 1 分钟后暂停并退出，`GET /UserItems/{集 ID}/UserData?userId=` 的 `PlaybackPositionTicks` 约为 1 分钟（误差 35 秒内）。在 Jellyfin 端用 `POST /UserPlayedItems/{另一集 ID}?userId=` 标已看，点“立即重新扫描”后，应用的最近观看出现那一集，写“在其他设备上观看”。
    - **离线和补写**：播放服务器上的一集时结束 Jellyfin 进程。约 15 秒内出现“正在重新连接…”，之后出现“服务器连接中断”对话框（截图 `reconnect-lost`）；退出播放后卡片标“离线”（截图 `card-offline`）。此时打开测试数据里的一部本地影片，照常播放（SRC-01 验收：本地媒体库照常可用）。重启 Jellyfin，点“立即重新扫描”，卡片恢复，`UserData` 位置更新为离线时记下的位置。
    - 结束应用和 Jellyfin，都按进程 ID 结束。
- [x] **步骤 4：Emby 检查**。
  - **启动**：后台运行 `EmbyServer.exe -programdata E:\watch\tmp\worktrees\media-server\tmp\servers\emby-data`（可执行文件在解压目录的 `system\` 下），等 `http://localhost:8096/emby/System/Info/Public` 返回 200。
  - **启动向导**：用内置浏览器打开 `http://localhost:8096`，完成向导：用户 `cgtest`、密码留空、不开启远程访问；电影库指向 `tmp\servers\media\Movies`，剧集库指向 `tmp\servers\media\Shows`。预案：向导要求填写密码时，按“执行授权”第 3 类停下。
  - **应用判据**：
    - 连接时第 2 步写“是 Emby 服务器”，能登录；
    - 同步出合成样片的电影和剧集；
    - 播放 `Sample.Show` S01E01 能出画面，字幕页列出内封轨和外挂轨。外挂轨来自 `media` 下的样片，没有就跳过这一项并记“未验证”；
    - 暂停后 Emby 的 `GET /emby/Users/{u}/Items/{id}` 的 `UserData.PlaybackPositionTicks` 已更新；
    - **翻译**（SRC-01 验收）：对 `Sample.Show` S01E01 的英文字幕开始翻译，完成后关掉应用重开同一集，直接显示译文（截图 `emby-translated`）；
    - 结束应用和 Emby。
  - **记录方案中标“待实测”的四项**：
    - 不带 `/emby` 前缀时 `GET {地址}/System/Info/Public` 是否返回 200；
    - 外挂字幕按原格式请求时，返回的是不是原文件（与样片的 `clip.srt` 逐字节比较）；
    - 类型判断走的是哪条分支；
    - Sessions 上报后位置是否正确。
- [x] **步骤 5：文档登记**：
  - 删去产品设计 `product-design-sources.md`、方案两份、`product-design-settings.md`、`product-design.md`（UX-NAV-10）中本次实现的“目标规则，尚未实现”标注，按实现改写为现状；“待实测”按步骤 4 的结果改写为事实。
  - `acceptance.md` 逐项写“通过 / 失败 / 未验证”和日期，截图只写文件名（不链接 `tmp/`），写明两台服务器的版本。
  - `record.md` 写过程中的决定和问题，开头写 3～5 行摘要。
  - 公共文件（变基之后才改）：
    - `docs/architecture/architecture.md` 第 9 节“远程视频来源”一行链接两份方案；
    - `E:\watch\AGENTS.md` 阅读索引的媒体服务器一行链接两份方案；
    - `status.md`：“进行中任务”加一行指向本计划和验收，写“等用户检查”；“下一步”改写；“未完成”加用户检查项；更新行写当天日期。
  - `requirements.md` 的 SRC-01 不改（验收结果写在 `acceptance.md`）。
  - 本计划“计划状态”改为“已完成（日期，最终 SHA）”。
- [x] **步骤 6：交付**：
  - 提交文档 `docs(media-server): T10 record acceptance`（暂存改过的文档，不含 `AGENTS.md`）；`git push -u origin feat/media-server`；`gh pr create --base main`。PR 描述写需求 ID（SRC-01）、实际验证项、未验证项，不署名。CI 失败按全局约束处理。
  - 把用户检查清单交给用户：
    - 在自己的 NAS 或另一台电脑上的 Jellyfin 或 Emby 上连一遍，确认局域网发现和跨设备的进度同步；
    - 用手柄走连接对话框（B 键返回上一步）和详情页的来源选择；
    - 离线卡片、提示条、重连提示的观感；
    - 大剧集库（几千集）的同步耗时。
  - 告诉用户执行目录路径；合并后可用 `git -C E:\watch worktree remove E:\watch\tmp\worktrees\media-server` 删除。

## 执行交接约定

### 串行执行

- 执行入口：用户要求“按计划执行”后，由当前会话直接实施，不调用子代理、执行技能或审核流程。
- 连续性：从首个未完成任务开始依序做到最后一个。任务之间不询问是否继续，不在中途结束回复；只有“执行授权”节列出的三类情况才停下，并说明事实与需要的决定。
- 失败处理：按任务“失败与回滚”自动处理，登记结果后继续或结束，不另行扩大修改或追加检查。
- 登记：开始执行时把“计划状态”改为“执行中”；每完成一步勾选，每完成一个任务填写其“结果”行；全部完成后把“计划状态”改为“已完成（日期，最终 SHA）”。不另写执行日志。
- 中断恢复：中断后以复选框和“结果”行为断点，先只读核对现场实际状态，确认哪些步骤已完成；已完成的跳过，从第一个未勾选步骤继续。在 `E:\watch` 找不到执行目录时，到 `git -C E:\watch worktree list` 里 `feat/media-server` 所在的目录找。
- 汇报依据：说某项“已完成”“正在运行”“已恢复”必须有本轮实际工具结果；没有依据时写“未知”。
- 目录与版本：用户可能同时用其他会话在同一仓库开发，所以全部任务在执行目录 `E:\watch\tmp\worktrees\media-server` 的任务分支 `feat/media-server` 上实施；原目录 `E:\watch` 不切换分支、不暂存、不提交。每完成一个任务提交一次；全部任务和集成检查完成后开一个 PR，不按任务分别开 PR。
  - 开始执行：`git -C E:\watch fetch origin`，然后按 `git -C E:\watch worktree list` 和 `git -C E:\watch branch --list feat/media-server` 的结果建立执行目录：
    - 若 `feat/media-server` 已检出在另一个目录（例如规划用的 `E:\watch-sources`）：`git -C E:\watch worktree move <该目录> E:\watch\tmp\worktrees\media-server`。移动失败（目录被占用）时就用原目录作执行目录，把实际路径写进文件头，下文的执行目录都指它。
    - 若分支存在但没有检出：`git -C E:\watch worktree add E:\watch\tmp\worktrees\media-server feat/media-server`。
    - 若分支不存在：`git -C E:\watch worktree add -b feat/media-server E:\watch\tmp\worktrees\media-server origin/main`，再用 `git -C E:\watch log --all --format="%h %s"` 找到文件头“规格”最后一条的两个提交，按时间先后 `git cherry-pick`。找不到时按第 3 类停下。
    - 分支上只有规格和计划的文档提交、还没有带任务编号的提交时，`git rebase origin/main`；已有带任务编号的提交时按“中断恢复”继续，不在此处变基。
    - 把此时的 `HEAD` 短 SHA 填进文件头的基线；准备不入库输入（见“全局约束”）。本计划、验收、记录不在执行目录时，从 `E:\watch-sources` 的同一相对路径复制过来；之后只更新执行目录里的计划。
  - 只显式暂存本任务改动的路径，不用 `git add -A` 或 `git add .`。
  - 提交前在同一条命令里核对当前分支等于 `feat/media-server`、`HEAD` 等于上一次提交的短 SHA（首个任务为基线）；一致时不输出，不一致就不提交，按第 3 类停下。例：`if ((git branch --show-current) -ne 'feat/media-server' -or (git rev-parse --short HEAD) -ne '<上次 SHA>') { throw 'branch head mismatch' }; git commit -m '...'`。
  - 未入库的本计划文件随 T01 一起提交。公共文件（`status.md`、`architecture.md` 第 9 节索引行、`E:\watch\AGENTS.md`）只在 T10 变基之后改一次，中间任务只改本任务负责的内容。
  - 提交信息写明任务编号。先提交，再把短 SHA 填进该任务“结果”行；这次计划更新随下一个任务提交。“计划状态”的最终 SHA 写最后一个任务的提交，之后把计划记录单独提交一次，使执行目录不留本计划的未提交改动。
  - 未列入执行授权的合并、发布或部署不执行。已推送后再次变基时，只对本分支用 `git push --force-with-lease`。
- 并行现场预案：下列情况按表处理，不停下询问。

  | 现场 | 处理 |
  | --- | --- |
  | 原目录有未提交改动、处在其他分支，或有其他会话在工作 | 与本计划无关，不读、不改、不 stash；只在执行目录工作 |
  | 任务分支名已存在 | 按“开始执行”的分支情况处理；该分支上有不属于本计划的提交（既不是两个规格提交、也不是本计划的计划或任务提交）时，改用 `feat/media-server-2`（依次递增）从 `origin/main` 新建并找回规格提交，同步改执行目录名，写进文件头 |
  | 默认分支在执行期间前进 | 中途不合并，只在 T10 开头变基一次；交付时 PR 显示冲突就再变基一次并重跑 T10 步骤 1 |
  | 变基冲突只在公共文件的更新日期行、版本号，或列表、表格的增补条目 | 保留双方内容；日期取当天；继续变基 |
  | 变基冲突涉及代码，或双方对同一段规则文字改法不同 | 属第 3 类：`git rebase --abort` 回到变基前，列出冲突文件后停下 |
