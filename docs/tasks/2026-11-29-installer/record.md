# 记录：安装程序（选择安装位置）

用途：本任务的决定、实现范围、验证结果和遗留问题。
更新：2026-11-29。

## 摘要

- v1.0 的安装包是 Velopack 自带的 Setup.exe：不能选位置、没有安装页面，程序和数据都固定在 C 盘。
- 本任务新增自写的 WPF 安装程序，把 Velopack Setup.exe 内嵌在末尾，由它静默调用。用户可以选位置；程序和数据都放在所选文件夹，卸载时一起删除（NFR-08）。
- App 的数据根目录改为 `<安装目录>\data`，便携版为 `<解压目录>\data`。v1.0 的 `%LOCALAPPDATA%\CineGloss` 由安装程序或 App 首次启动移过来。
- 设计见 [product-design-installer.md](../../product-design/product-design-installer.md)，实现见 [architecture-release.md](../../architecture/architecture-release.md) 第 10 节和 [architecture.md](../../architecture/architecture.md) 第 4 节。
- 用户要求跳过计划直接实现，因此本目录没有计划文件。原型截图在 `screens/`。

## 用户决定

| 问题 | 决定 |
| --- | --- |
| 目标 | 不占 C 盘是主要目标，步骤页面是次要目标 |
| 数据位置 | 跟着安装位置走 |
| 安装给谁 | 只装给当前用户，不需要管理员权限 |
| 选项 | 只有“安装完成后启动”和“创建桌面快捷方式” |
| 代码签名 | 不做 |
| 卸载 | 连数据一起删除 |
| 默认位置 | 可用空间最大的非系统盘下的 `X:\CineGloss`；没有合适的盘时用 `%LOCALAPPDATA%\CineGloss.App` |
| 旧数据 | 设置页显示“把已有数据移到这里”，默认勾选 |
| 便携版数据 | 放在 `<解压目录>\data` |

## 技术取舍

- **安装程序用 WPF**：WinUI 3 单文件启动时报并行配置错误，裁剪时 ILLink 崩溃，NativeAOT 需要本机没装的 C++ 链接器，均已实测。代价是安装包大约多 65 MB：本次本机构建为 245 MB，其中安装程序约 65 MB。
- **Velopack 的限制**：静默模式没有进度，所以“安装程序文件”这一步用不确定进度条。重新安装时，Velopack 会把非空的目标目录整个换掉，所以先把 `data\` 暂存到同级目录再移回。
- **少占 C 盘**：内嵌的 Setup.exe 解到安装目录旁边，不解到 `%TEMP%`。C 盘上仍会留下：WPF 原生 DLL 解压文件（约 8 MB，在 `%TEMP%\.net\`）、安装日志、快捷方式和卸载登记。

## 验证（2026-11-29，本机）

| 检查 | 结果 |
| --- | --- |
| `dotnet build source/CineGloss.slnx -c Release` | 通过，无警告 |
| `CineGloss.Infrastructure.Tests` 中的 `AppDataPathsTests` | 11 个用例通过（原有 3 个测试，新增 6 个，覆盖安装目录、便携版、迁移、迁移失败） |
| `CineGloss.Installer.Tests` | 45 个通过 |
| `Build-Package.ps1 -Version 1.1.0-dev` | 通过；组件清单核对通过 |
| `Test-Installer.ps1`（CI 同款） | 通过：静默安装、启动、数据在 `data\`、卸载后目录和卸载登记都删除 |
| `Test-InstallerScenarios.ps1` | 全部通过：非空文件夹自动加 `\CineGloss`，卸载时保留其他文件；移动旧数据；重新安装保留数据；已安装时换位置被拒；App 使用 `data\`；卸载删除程序和数据 |
| 便携 ZIP 解压后运行 | 数据写在 `<解压目录>\data` |
| 界面（图形界面实装到 `tmp`） | 设置页深色和浅色、根目录自动加 `\CineGloss` 的提示、C 盘提醒、已安装的提示卡片、正在运行的提示、进度页、完成页、自动启动后关闭窗口，均与原型一致；安装中标题栏关闭按钮变灰；卸载后桌面快捷方式被删除 |

实现时按截图修了两处与原型不符的地方：位置框文字缩进多了约 13px（模板重复加了内边距）；已安装时设置页底部按钮被挤出窗口（页脚上边距从 16 改为 8）。

## 未验证

- 跨盘移动旧数据。单元测试强制走了“复制再删除”的路径，但本机的真实安装都在同一个盘上。
- 失败页、“旧数据没移成”页没有在图形界面里实际触发过，逻辑由单元测试覆盖。
- 自动更新（`Update.exe apply`）后 `data\` 是否保留：按 Velopack 源码，更新只替换 `current\`，但没有用两个版本实测。
- 从真实 v1.0 安装升级时 App 的自动迁移：单元测试覆盖了这条逻辑，本机没有 v1.0 安装可测。
