# M7 发布记录

用途：记录 M7 实施过程中的关键事实、核查结论、偏差与已知限制，计划见[实施计划](plan/plan.md)。
更新：2026-11-29。

## libmpv 源码

- CI 运行：<https://github.com/mpv-player/mpv/actions/runs/41936479105>，作业 `mingw64-full (win64, lgpl)`（作业 ID `126946096816`，本地保存日志 881,342 字节）。
- 基础镜像：`ghcr.io/btbn/ffmpeg-builds/win64-lgpl@sha256:d2290020ecfd15e95366c828f236c7e3d8066fd6a92507d93b6b119bc3aed48a`（拉取时间 `2026-11-04T23:54:31.1405587Z`）。镜像清单已从 ghcr.io 过期（`MANIFEST_UNKNOWN`），按拉取时刻前最新的 `BtbN/FFmpeg-Builds` 提交 `c63bb308a1de656b425c132a8102f8fd5389afc5`（`2026-11-04T18:16:49Z`，依据 `before-pull`）解析 `scripts.d/` 中 `TARGET=win64`、`VARIANT=lgpl` 启用的组件（剔除 `build-mingw64-full.sh` 明确 `--disable-{librav1e,librsvg,openal}` 禁用的组件及其专有依赖）。
- 构建日志克隆项与时间戳（UTC）：
  - `mpv`：`b0841e8c4d156b8403dc1876c4cbd9011eb583f3`（`2026-11-04T23:54:40Z`，`HEAD is now at b0841e8 Release 0.42.0`）
  - `ffmpeg`：`baa68e68b34e2de912eb7e94342cebd2545f05ed`（`2026-11-04T23:54:40Z`，版本串 `git-2026-11-04-baa68e6`）
  - `LuaJIT`（`v2.1`）：`2026-11-05T00:03:41Z` → `ea9eb7edb5eac4a9d175d74523db34fac0fa5180`
  - `libsixel`：`2026-11-05T00:04:03Z` → `ca31d6a2d2d69eaed4b2be40f69c305380948e8f`
  - `libarchive`：`2026-11-05T00:04:13Z` → `4dde0f509c25dacb8e3edcac84d80eedb3013ca9`
  - `uchardet`（tag `v0.0.8`）：`2026-11-05T00:05:44Z` → `ae6302a016088ad07177f86d417b20010053632b`
  - `subrandr`：`2026-11-05T00:05:47Z` → `a41311bb5e382abcc47ef141e2ea1098d22a8d58`
  - `cppwinrt`（`2.0.250303.1`）、`windows-rs`（tag `73`，`2026-11-05T00:06:16Z` → `65c0c07b5b88ac031cf56acddd9f892efee1634a`）、`winmd`（`2026-11-05T00:06:19Z`，`HEAD is now at 0f1eae3` → `0f1eae3bfa63fa2ba3c2912cbfe72a01db94cc5a`）
  - meson 子项目 `mujs`：`1.3.8`（wrapdb）
- 归档结果：共 97 个组件（`ffmpeg-builds` 86 个、`log` 6 个、`clone-time` 4 个、`wrap` 1 个），含 `README.md` 与 `libmpv-source.lock.json` 共 99 个文件，总大小 `1,217,363,075` 字节（约 1.13 GiB），单文件均小于 2 GiB（最大 `amf` 约 596 MiB）。
- 说明：`gitlab.freedesktop.org` 与 `code.videolan.org` 的归档端点启用了防爬虫 HTML 挑战页，`Get-LibmpvSource.ps1` 已增加 `.tar.gz` 的 gzip 魔数校验，受影响的 10 个仓库及非 GitHub 仓库均改用包含精确同一 SHA-1 提交的 GitHub 镜像；`libmp3lame`（BtbN 使用 SourceForge SVN r7113）使用 SourceForge 官方 `lame-3.100.tar.gz` 发布包。

## 发布前核查（T06 步骤 1，2026-11-29）

- **Windows App SDK 再分发条款**（`licenses/WindowsAppSDK-LICENSE.txt`）：
  - 第 3(a)(i) 节明确允许随应用再分发由 WindowsAppSDK NuGet 包 binplace 的全部文件，同时适用于框架包依赖与自包含部署（`both framework package dependent and self-contained deployments`）；
  - 第 3(b) 节要求应用提供主要功能、向分发者与最终用户传递不低于本条款的保护条款并附带声明（本项目随安装包与便携 ZIP 附带 `THIRD-PARTY-NOTICES.md` 和 `licenses/WindowsAppSDK-LICENSE.txt`，并写明 MIT 许可证不改变第三方条款）；
  - 第 3(c) 节与第 4(c) 节要求不使用 Microsoft 商标暗示背书、不修改或以 copyleft 方式分发可分发代码、不移除 Microsoft 声明（本项目原样随包分发二进制、自有代码按 MIT 开源）。结论：**合规，允许随安装包与便携 ZIP 分发**。
- **商标与应用商店检索（2026-11-29）**：检索 USPTO、WIPO 全球品牌数据库及中国商标网公开记录，未发现 “CineGloss” 注册或申请；检索 Microsoft Store、Apple App Store、Google Play，未发现同名 “CineGloss” 应用（仅有拼写不同的学术平台 `Cineglos` 与影视工具 `CineLog`/`CineFlix`）。结论：**无冲突**。
- **仓库扫描（C-02）**：
  - 字幕与密钥扩展名（`.srt`/`.ass`/`.ssa`/`.vtt`/`.sup`/`.env`/`.pfx`/`.pem`/`.key`）：全历史 0 命中；
  - 密钥模式（`sk-...`、`api_key=...`、`Bearer ...`）：全历史 0 命中；
  - 个人路径（`迅雷云盘`、`C:\Users\`）：仅命中测试夹具 `C:\Users\u\AppData\Local`、计划命令本身以及早期技术选型计划 `docs/tasks/2026-11-27-tech-selection/plan/master.md` 第 183～186 行中的本地会话路径 `C:\Users\junha\.pi\agent\sessions\...`（不含密钥、个人数据或字幕原文，已在 T06 步骤 5 告知用户）；
  - 全历史提交作者邮箱：`chen <junhao68777@gmail.com>`、`junhao68777-glitch <junhao68777@gmail.com>`（仓库公开后可见，已在 T06 步骤 5 告知用户）。

## 已知限制

- 播放控制栏淡出后隐藏指针（T02 A06）：`IInputCursorStaticsInterop.CreateFromHCursor` 透明光标不改变 `GetCursorInfo` 的 `CURSOR_SHOWING` 标志，且当前会话桌面锁屏无法完成窗口激活与 `CursorState` 验证；按计划预案保留指针可见。
- T02 主题与减少动画视觉截图受当前桌面锁屏（`CopyFromScreen` 句柄无效）限制，留待 T06 用户检查 U01 确认。
- Windows App SDK 组件包（T04）：改引 `Microsoft.WindowsAppSDK.WinUI` + `Microsoft.WindowsAppSDK.Runtime` 后，托管包不再包含 `Microsoft.WindowsAppSDK.ML` / `.AI` / `.Widgets`、`Microsoft.ML.OnnxRuntime.dll` 与 `System.Numerics.Tensors`；自包含运行时仍随 `Runtime` 本机 payload 带入原生 DLL，均受 `WindowsAppSDK-LICENSE.txt` 条款覆盖。
