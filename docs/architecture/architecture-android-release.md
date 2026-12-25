# CineGloss 安卓版打包、发布和更新检查

用途：说明安卓版的版本编号、签名、打包核对、GitHub 发布流程、随包许可与对应源码、应用内更新检查。Windows 版见 [architecture-release.md](architecture-release.md)。
更新：2026-12-25。

## 1. 版本编号

- 安卓版单独编号：标签 `android-vX.Y.Z`，测试版 `android-vX.Y.Z-test.N`。Windows 版仍用 `vX.Y.Z`。
- `versionName` 就是版本号。`versionCode = 主×1000000 + 次×10000 + 修订×100 + 尾数`，由 `AndroidVersion.targets` 计算，不合规的版本号让构建失败。
  - 正式版尾数 99；`-test.N`、`-dev.N` 尾数为 N（1～98），没写 N 时为 1。
  - 所以 `0.0.0-dev` 是 1，`0.9.0` 是 90099，`1.0.0` 是 1000099。次版本和修订号不超过 99。
- 安卓不允许装 `versionCode` 更低的包。设备上装了正式版以后，再装开发包要在构建时加 `-p:Version=<下一个修订版本>-dev.1`，例如 `1.0.1-dev.1`。

## 2. 签名和密钥

- 发布密钥库和口令文件放在仓库外的工具目录，由 `New-SigningKey.ps1` 生成。CI 从 GitHub Secrets 还原到临时目录，用完删除。签名方式见 [architecture-android.md](architecture-android.md) 第 7 节。
- 发布证书的 SHA-256 是公开值，固定写在 `Build-Package.ps1` 里核对。
- **密钥库和口令必须另有离线备份。**丢失后新包无法覆盖安装旧版，用户只能卸载重装，设置、译文和观看记录都会丢。

## 3. 打包和核对

```powershell
pwsh scripts/android/Build-Package.ps1 -Version 1.0.0 -OutDir tmp/android-out
```

- 全部核对通过后，APK 和 `SHA256SUMS.txt` 才写进输出目录：包名 `com.cinegloss.app`、`versionName`、`versionCode`、只有 `arm64-v8a`、发布证书指纹、组件清单。
- `-AllowDebugKey` 只放开密钥和指纹的要求，给没有密钥的 CI 用。`-VerifyOnly <apk>` 只核对一个现成的包。
- `Test-Components.ps1` 对照 `third-party-components.json`：依赖和原生库都在清单里，许可文件齐全。新增依赖或原生库时要同时改清单和 `licenses/android/`。

## 4. 发布流程

`android-release.yml` 在推送 `android-v*` 标签时运行：

1. 核对标签格式；缺少签名 Secrets 就停止，什么都不发布。
2. 运行 `Test-ReleaseWindow.ps1`（见第 5 节），记下当前的 Latest。
3. 准备依赖和词典（`.github/actions/prepare-android`，与 CI 共用），`Build-Package.ps1` 打包。
4. `New-ReleaseNotes.ps1` 写发布说明：正文取 `docs/releases/<标签>.md`，没有该文件时写明是测试版本；后面附安装方法、SHA-256、许可和源码链接。
5. `gh release create --latest=false`；`-test.N` 标为预发布。
6. 再读一次 Latest，变了就改回去并让任务失败。

## 5. 不影响 Windows 版的更新

两个平台的发布在同一个列表里，有两处可能互相影响：

- Windows 的更新组件只读列表里最前面的 10 个发布。安卓发布不断增加，会把最新的 Windows 版挤出去。所以发布前要求它现在排在前 9 个以内，否则停止发布；这时先发一个新的 Windows 版。
- README 的下载链接和版本徽章指向 GitHub 的 Latest。安卓发布一律不标 Latest。

发布后可用 `dotnet run scripts/Test-WindowsUpdateFeed.cs -- --version <旧版本>` 模拟已安装的 Windows 版检查更新。

## 6. 许可文件和对应源码

- `licenses/android/` 的文本、根目录 `LICENSE`、Apache 2.0 和 Inter 的许可随 APK 打包到 `assets/licenses/`；应用内“设置 → 关于 → 开源许可”按 `index.txt` 的顺序显示，不需要网络。
- FFmpeg（音频扩展）和 `libass.so` 及其静态链接组件的对应源码归档在单独的预发布 `android-native-source-r1`。内容和校验值固定在 `native-source.lock.json`，由 `Get-NativeSource.ps1` 下载并核对。
- 原生库换版本时新建下一个编号的源码发布，并同步改清单、`NOTICES.txt` 和发布说明脚本里的链接。已发布版本对应的源码发布不删除。

## 7. 应用内更新检查

- 只提示和给下载链接，不在应用内下载和安装，因此不申请 `REQUEST_INSTALL_PACKAGES`。“下载更新”用浏览器打开 APK 的下载地址。
- `GitHubReleaseFeed` 读仓库的发布列表（最多 100 条），不带令牌和设备信息，User-Agent 固定为 `CineGloss-Android`，超时 20 秒。
- `AndroidReleaseSelector` 只认 `android-vX.Y.Z` 的正式发布：跳过草稿和预发布，要求有同版本名的 APK、下载地址在本仓库发布路径下，取比当前版本高的最大一个。
- `ReleaseUpdateViewModel`：启动 10 秒后检查一次，每个进程只一次；启动检查失败不提示，手动检查失败在“关于”里写明。开发版 `0.0.0-dev` 启动时不检查，手动检查照常。日志只写 `update check <ok|none|failed> <毫秒>`。
- 提示横幅与“登录已失效”共用一个位置，登录失效优先。界面规则见 [product-design-android.md](../product-design/product-design-android.md)。
- 自检包用 `cg_update=new|latest|fail|real` 换掉发布列表，不发布任何东西就能看到各种提示。
