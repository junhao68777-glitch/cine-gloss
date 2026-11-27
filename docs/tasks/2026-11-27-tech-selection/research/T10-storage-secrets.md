# T10 本地存储与密钥存放调研结论

用途：技术选型调研结论，供主对话与用户决策；不是定稿架构。
更新：2026-11-27。

## 结论

推荐用 SQLite 本地数据库，优先 `Microsoft.Data.Sqlite` + 手写/轻量数据访问；若查询关系及迁移复杂度显著增加，再评估 EF Core SQLite。SQLite 单文件、事务与关系查询适合媒体项、观看历史、字幕/翻译批次、缓存元数据和剧集对照表；不建议 LiteDB 作为首选，避免把 SQL 生态和安卓复用可能性换成文档库便利（推断）。数据库、设置及日志根目录建议为 `%LOCALAPPDATA%\WatchLingo\`，用 `Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)` 拼接产品目录；具体子目录分开，数据库不放安装目录。翻译缓存键建议为规范化字幕轨内容哈希 + 翻译配置/提示词/输出 schema 版本 + 模型标识及对照表版本；路径、媒体标题及 UI 偏好不参与。视频身份优先用路径作为快速定位，文件大小、时长/修改时间作变更提示；对移动/改名后的可靠关联需局部内容指纹候选并由用户确认，不以路径或易变时间戳单独断定同一文件（推断）。Key 推荐通过 `ISecretStore` 抽象接 Windows Credential Manager (`CredWrite`/`CredRead`) 存储；DPAPI 可作为自行管理加密文件密钥的备选，不把密文误当作免保护的配置。Microsoft 文档支持桌面应用使用 `PasswordVault`，但目标机型尚未实测且凭据可能漫游。日志建议采用字段白名单，HTTP 头与正文不进入日志，生产崩溃报告不采集进程转储。

## 选项与取舍

| 选项 | 优点 | 缺点 | 对需求的影响 |
|---|---|---|---|
| Microsoft.Data.Sqlite | 轻量 ADO.NET，能精确控制 SQL 和 schema | 查询与迁移需自行维护。10.0.10 顶层包约 29.5 KB，另外包含 provider 和 SQLitePCLRaw 依赖 | 推荐用于 LIB-01、PLY-10、TRN-07。NuGet 与默认原生 bundle 提供 Android 适用目标和库，需验证将来使用的 ABI 与裁剪设置 |
| EF Core + SQLite | LINQ、迁移和关系建模方便 | 10.0.10 顶层包约 29.2 KB，但仅 EF Core 基础包就约 1.36 MB，且仍使用 SQLite 依赖 | 可跨平台，Android 的裁剪和 AOT 需验证。关系映射复杂时再评估（推断） |
| LiteDB | 单文件文档库，5.0.21 NuGet 约 759 KB，无 SQLite 原生库 | 媒体、历史和批次之间的关联要自行建模，需独立维护迁移和索引 | `.NET Standard 2.0` 目标可供 Android 的 .NET 项目评估，文件锁与 AOT 待实测（推断） |
| `%LOCALAPPDATA%\WatchLingo\` | 每用户可写，非打包桌面应用标准本地数据目录，卸载/安装路径不影响数据 | 不随用户漫游；清理用户配置会丢数据 | 用于本机数据库与配置；密钥另存系统凭据库 |
| Windows Credential Manager | 非打包桌面程序可用 Win32 Cred*。`CRED_TYPE_GENERIC` 配 `CRED_PERSIST_LOCAL_MACHINE` 可将凭据留在本机同一用户的凭据集，跨登录会话可读 | 需封装读写、删除、错误码和 `CredFree`。同用户进程与内存转储仍需纳入威胁模型 | Windows `ISecretStore` 推荐直接 P/Invoke，服务商和配置 ID 组成 `TargetName` |
| DPAPI / ProtectedData | Windows 桌面可用。`CurrentUser` 作用域保护自管的密文 | 应用仍要记录、清除、备份密文及处理解密失败。`LocalMachine` 不适合本需求的用户隔离 | 可作为实现备选，须确认自管密文是否符合 TRN-02 的系统安全存储要求 |
| PasswordVault | Microsoft 明列 WinUI、WPF、WinForms 桌面支持，凭据存系统 Credential Locker | 每应用 20 个凭据，可能随 Microsoft 帐号漫游。存在 Windows App SDK 兼容性报告 | 可作为候选，非打包自包含的实际组合需验证，首选本机 Cred* |

NuGet 包大小是下载体积。SQLitePCLRaw 2.1.11 原生包约 20.01 MB，包含多个平台的资产，win-x64 实际增量要看发布目录。Android 建议复用 repository 和 schema，`ISecretStore` 使用 Android Keystore 管理加密密钥并存放加密后的 Key，可参考 MAUI SecureStorage 的做法。

### 数据与缓存设计建议

- `Data/` 放 SQLite 数据库、WAL 和迁移，`Settings/` 放非秘密设置，`Logs/` 放最小诊断日志。`LibraryRoot`、`MediaItem` 和 `WatchHistory` 用应用生成的媒体 ID 关联。媒体资料、观看历史、翻译批次、剧集背景和对照表各自持久化。词典作为可单独替换的只读 SQLite 文件。清空历史只删除历史和断点。
- 缓存主键草案：`SHA256(canonicalSubtitleTrack) + model/provider identifier + translation prompt version + output/schema version + glossary revision`。规范化需定义文本编码、换行、空白/样式标签策略；轨道条目时间戳或 ID 是否进入哈希需与翻译提示语义一致（推断）。批次边界版本及上下文构造策略如改变结果语义，也应纳入版本键。
- 改变字幕文本、模型/服务端模型版本（若可识别）、提示词、译文/释义格式、对照表内容、批次上下文算法版本应使对应缓存失效。主题/UI、窗口大小、播放进度、源视频路径和单纯重命名不应使翻译缓存失效。服务端同名模型静默升级无法可靠检测，记为待核实。
- PLY-10 按既定交互实现。打开失效记录时显示“找不到源文件”，可确认关闭或删除记录。路径定位最快，改名即失效。大小加修改时间适合扫描过滤，复制可能改变时间戳，同样大小也可能是另一集。建议保留媒体 ID 和局部指纹作为以后找回候选，例如大小加首、中、尾分段哈希。发生多匹配或必须确认同一文件时用全文件哈希或由用户确认（推断）。
- 缓存键按批次区分条目，另存当前有效版本及完成批次；打开完整版本直接读取，部分版本只补缺批。配置变化会切换键，旧缓存仍长期保留，不因改版或失效判定自动清理。若两个视频共用译文结果，按视频删除先解除关联，再只删除无其他引用的结果。删除剧集对照表须另行确认，其余集的旧译文仍可保留（推断）。
- 日志和崩溃报告只记录服务商、状态码、耗时、非秘密错误分类等白名单字段。禁止记录头、正文、带凭据的 URL 和完整异常对象，显式配置 `HttpClientFactory` 头脱敏。密钥仅在发请求时读取，避免在 Debug HTTP tracing 和转储中出现。生产报告默认只含经过清洗的诊断字段，不收集进程内存转储。测试时用无效占位值验证失败路径。

## 需求对照

| 需求 ID | 满足／部分／不满足／不涉及 | 依据 |
|---|---|---|
| PLY-10 | 满足 | 历史可单删或清空，失效路径出提示并保留记录直到用户删除。候选重关联属于另行确认的增强。 |
| PLY-11 | 满足 | WatchHistory 可记录断点与接近片尾完成状态；阈值需产品实现决定 |
| TRN-02 | 满足 | Credential Manager/`ISecretStore`；配置、日志、缓存、崩溃报告隔离并脱敏 |
| TRN-07 | 满足 | 缓存键包含字幕与翻译配置语义版本，可长期保存及按视频删除 |
| TRN-08 | 满足 | 建议新翻译版本写入 staging/新版本记录，成功后切换，不覆盖旧有效缓存 |
| TRN-15 | 满足 | 数据库按 MediaItem 查删翻译数据；删除剧集缓存时可单独确认是否删除 ShowGlossary |
| TRN-18 | 满足 | 对照表作为剧集级实体，版本进入缓存键；TMDB/Search Key 使用同一安全存储 |
| LIB-01 | 满足 | 媒体库根目录与媒体元数据可持久化；扫描状态入库 |
| LIB-02 | 部分 | TMDB Key 走 `ISecretStore`，无 Key 时读本地媒体记录和回退海报。服务条款与接口由 T06 处理。 |
| LIB-03 | 满足 | 媒体识别/海报元数据与翻译缓存、历史分离，改选不改后二者 |
| LIB-04 | 满足 | MediaItem 可标记直接打开来源，不依赖已登记媒体库 |
| NFR-01 | 部分 | Repository 与 `ISecretStore` 可隔离平台；数据库 provider 与 Android 原生 SQLite 绑定仍需未来实测 |

## 许可证与条款

| 组件或服务 | 许可证或条款 | 能否随开源项目分发／使用 | 出处 |
|---|---|---|---|
| Microsoft.Data.Sqlite + 默认 SQLitePCLRaw bundle + SQLite | 分别为 MIT、Apache-2.0、公有领域 | 可随包分发。以锁定的 RID 发布资产为准核对声明 | [NuGet](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.10)、[SQLitePCLRaw 2.1.11](https://github.com/ericsink/SQLitePCL.raw/blob/v2.1.11/LICENSE.TXT)、[SQLite 版权](https://www.sqlite.org/copyright.html) |
| EF Core | MIT | 可，保留许可与版权声明 | [EF Core GitHub](https://github.com/dotnet/efcore/blob/main/LICENSE.txt) |
| LiteDB | MIT | 可，保留声明 | [LiteDB GitHub](https://github.com/mbdavid/LiteDB/blob/master/LICENSE) |
| Windows Credential Manager / DPAPI | Windows 系统 API，不是随包分发的第三方库 | 可调用；封装代码另核许可证 | [CredWrite](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credwritew)；[DPAPI](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata) |

## 待用户决定

1. 推荐 SQLite + Microsoft.Data.Sqlite 作为默认持久化方案；若希望以迁移/ORM便利优先，可选 EF Core SQLite。
2. 推荐 Windows Credential Manager，安卓未来实现独立的 Keystore-backed `ISecretStore`；是否需要额外的 DPAPI 加密文件备选待决定。
3. 推荐首版保留已定的缺失文件提示，是否增加「找回文件」和指纹候选确认可单独决定。

## 未核实

- Microsoft.Data.Sqlite 在未来 Android 目标框架上的具体 provider/native SQLite 组合、裁剪及发布体积：当前仅据库能力判断可移植；建 Android 原型时按目标 RID 构建测试。
- `Microsoft.Data.Sqlite` 实际闭包体积及本项目 EF Core 增量体积：随版本、RID、裁剪方式变化；选型后用锁定依赖的 `dotnet publish` 测量。
- `ProtectedData` 在指定 .NET 10 Windows target 的引用/运行行为及 WinUI unpackaged 部署验证：部署时做定向试验；不影响首选 Credential Manager。
- `PasswordVault` 在目标非打包、自包含版本的读写持久化和实际漫游行为未验证。实现前用无效凭据在目标环境登录、重启后验证。
- 后端同名模型静默升级无法用模型名称辨别。有稳定模型修订号时纳入配置键，否则用户可手动重新翻译，旧版本仍按 TRN-07 长期保留。

## 来源

- [Microsoft：非打包应用的数据存储与状态管理](https://learn.microsoft.com/en-us/windows/apps/develop/data/store-and-retrieve-app-data)（2026-11-27）
- [Microsoft：管理应用状态，非打包建议使用 LocalApplicationData](https://learn.microsoft.com/en-us/windows/apps/develop/performance/state-management)（2026-11-27）
- [Environment.SpecialFolder](https://learn.microsoft.com/en-us/dotnet/api/system.environment.specialfolder)（2026-11-27）
- [Microsoft.Data.Sqlite 10.0.10](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.10)、[SQLitePCLRaw 原生包 2.1.11](https://www.nuget.org/packages/SQLitePCLRaw.lib.e_sqlite3/2.1.11)（2026-11-27）
- [EF Core SQLite 10.0.10](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Sqlite/10.0.10)、[EF Core 10.0.10](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore/10.0.10)、[LiteDB 5.0.21](https://www.nuget.org/packages/LiteDB/5.0.21)（2026-11-27）
- [Microsoft：WinUI 连接数据库](https://learn.microsoft.com/en-us/windows/apps/get-started/line-of-business/connect-to-a-database)（2026-11-27）
- [Microsoft：WinUI/Maui 安全存储](https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/storage/secure-storage?view=net-maui-10.0)（2026-11-27）
- [PasswordVault 在 WinUI 3 的兼容问题](https://github.com/microsoft/WindowsAppSDK/issues/4393)（2026-11-27）
- [Microsoft：Credential Locker 桌面支持与漫游](https://learn.microsoft.com/en-us/windows/apps/develop/security/credential-locker)（2026-11-27）
- [Windows Credential Manager CredWrite](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credwritew)、[CredRead](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credreadw)、[CREDENTIALW](https://learn.microsoft.com/en-us/windows/win32/api/wincred/ns-wincred-credentialw)（2026-11-27）
- [Microsoft：HttpClientFactory 请求头脱敏](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/9.0/redact-headers)、[Android Keystore](https://developer.android.com/privacy-and-security/keystore)（2026-11-27）
- [ProtectedData 类](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata)（2026-11-27）
- [LiteDB](https://github.com/mbdavid/LiteDB)（2026-11-27）
- [SQLite版权](https://www.sqlite.org/copyright.html)（2026-11-27）
