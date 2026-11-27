# M0 骨架与 CI：记录

用途：M0 过程中的决定和问题；里程碑完成后在开头写 3～5 行摘要，之后不再修改。
更新：2026-11-27（规划；同日按新版规划规则改为单文件计划）。

## 规划时的决定（2026-11-27）

以下几处规格没写或与工具实际能力不符，规划时定下，已同步到 [roadmap.md](../../roadmap.md) v1.1 和 [architecture.md](../../architecture/architecture.md) v1.2：

- **Velopack packId 用 `CineGloss.App`。** Velopack 装到 `%LOCALAPPDATA%\<packId>\`，卸载时整个删除；如果 packId 是 `CineGloss`，会和数据目录 `%LOCALAPPDATA%\CineGloss\` 重合，卸载就会删掉用户数据，与 D15 冲突。packId 发布后不能再改，所以在 M0 定下。显示名仍是 CineGloss。
- **样片不含 header stripping 字幕轨。** mkvmerge 的 `--compression` 只接受 `none`、`zlib`、`mpeg4_p2`，而 header removal 只用于 MPEG-4 Part 2 视频。这种压缩改由 M2 `mkv-reader` 在测试里构造 EBML 块覆盖。样片另加一份不带 `Cues` 的 mkv，用来对比两种读取路径。
- **测试项目随第一批测试建立。** xunit.v3 4.x 默认走 Microsoft Testing Platform，测试项目里没有测试时以退出码 8 失败。所以 M0 只建 `CineGloss.Core.Tests`（放依赖方向测试），其余三个等第一批测试再建。
- **CI 触发范围。** CI 只在推送到 `main` 和 PR 提交时运行；没开 PR 的分支推送不触发，避免同一提交跑两次。对 PR 来说，`paths-ignore` 比较的是整个 PR 的差异，所以“只改文档跳过”由收尾时推到 `main` 的纯文档提交来验证。
- **打包工作流也在 PR 上运行。** `workflow_dispatch` 要先在默认分支上才能触发，所以打包工作流也在改到打包文件的 PR 上运行。
- **版本选择。**
  - Windows App SDK 用 1.8.260921001：NuGet 已有 2.x，但 architecture 定的是 1.8，不在 M0 换代。
  - mkvtoolnix 用 103.0，与 winget 一致，没用 104.0。
  - ffmpeg 在 CI 用 9.1 essentials，本机 winget 装 9.1 full，两者的 ffprobe 版本相同。
- **外部输入的哈希。** 6 项的 SHA-256 在规划时核实，来源和数值见 [plan/plan.md](plan/plan.md)“规格依据”。词典三项是用本机副本计算的，并与上游固定提交的 git blob 核对一致。

- **外部输入目录可覆盖**（用户补充）。环境变量 `CINEGLOSS_DEPS_DIR` 有值时，`Get-Deps.ps1`、样片脚本和 MSBuild 属性 `DepsDir` 都改用它，例如让多个 git worktree 共用一份下载；未设置时用 `tmp/deps/`。已写进 architecture v1.3 第 6 节。
- **计划改为单文件，执行不再中途停下**（按新版 portable-solution-planning，2026-11-27 22:23）。
  - 串行计划只有一份 [plan/plan.md](plan/plan.md)，原来的主计划加 G01～G04 合并进来；AGENTS.md 已改为计划不受 20KB 限制。
  - 用户决定：写进计划“执行授权”的操作（建私有仓库、winget 安装），“按计划执行”即视为确认；PR 在验收满足、CI 绿灯后由执行者自行 squash 合并。已改 roadmap v1.2 的 2.1、2.6 节。
  - 执行时不再为片源目录停下询问：用户已给出就登记，否则保留 status.md 的待办，M0 收尾时提醒。
  - Velopack 安装和卸载都加 `--silent`（1.2.161 的 `Setup.exe`、`Update.exe` 都支持），本机安装测试不用人点确认框。

## 执行中的决定和问题

（执行时追加。）
