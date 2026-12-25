# 开发路线图

用途：两端共用的入口：Windows 和安卓各有哪些里程碑，以及每个任务的开发流程。各里程碑的任务、验收、需求覆盖和风险见 [roadmap-windows.md](roadmap-windows.md)、[roadmap-android.md](roadmap-android.md)（A0～A3 在 [roadmap-android-a0-a3.md](roadmap-android-a0-a3.md)）；不写需求理由（见 [requirements.md](../requirements/requirements.md)）、界面（见 [product-design/](../product-design/product-design.md)）和技术方案（见 [architecture/](../architecture/architecture.md)），不记录进度（见 [status.md](../status.md)）。
更新：2026-12-25（安卓 A0～A3 的任务移到 roadmap-android-a0-a3.md；A5 的内容按定稿的设计改写）。

## 1. 里程碑

按可用功能纵向切片：每个里程碑做完，软件都比上一个多一项能用、能演示的功能。风险最大的事放在最前面。每一端的里程碑按编号顺序进行，后一个依赖前一个；两端互不依赖。

### 1.1 Windows（M0～M7）

任务和验收见 [roadmap-windows.md](roadmap-windows.md)。v1.0 之后的功能按单个任务管理，不再编里程碑。

| 里程碑 | 目标 | 做完后能做什么 |
| --- | --- | --- |
| M0 骨架与 CI | 仓库、解决方案、CI、锁定的外部输入、测试样片、打包试跑 | CI 绿灯，能打出空壳安装包 |
| M1 播放 | libmpv 嵌入、HDR、控制栏、键盘、音频与直通、观看历史与断点续播 | 当普通播放器用 |
| M2 字幕 | 字幕提取、自动选轨、学习 / 原样模式、显示模式、逐句跳转、字幕列表 | 看英文字幕、逐句跳转 |
| M3 查词 | dict.db、分词与词形还原、短语、释义卡片、考试词标记 | 指向单词查释义 |
| M4 翻译 | 模型配置、批次、校验、重试、缓存、队列、剧集背景、翻译过程面板、双语显示、导出 | 代替旧的网页工作流（P1） |
| M5 手柄 | WGI、虚拟光标、焦点导航 | 只用手柄全程操作 |
| M6 媒体库 | 扫描、识别、TMDB、截帧、浏览页 | 海报墙 |
| M7 发布 | 余下设置、自动更新、发布流程、整体验收 | 发布 v1.0 |

### 1.2 安卓（A0～A6）

任务和验收见 [roadmap-android-a0-a3.md](roadmap-android-a0-a3.md)（A0～A3）和 [roadmap-android.md](roadmap-android.md)（A4～A6），需求覆盖和风险见 [roadmap-android-coverage.md](roadmap-android-coverage.md)。

| 里程碑 | 目标 | 做完后能做什么 |
| --- | --- | --- |
| A0 骨架与技术定案 | 应用骨架、CI、查明边播边读字幕的闪退、定下播放内核 | 空壳应用能装到两台设备上，播放内核不再待定 |
| A1 连接服务器与播放 | 连接 Jellyfin / Emby、海报墙和详情页、横竖屏播放页、画面手势、锁屏暂停、断点续播 | 当 NAS 播放器用 |
| A2 字幕与查词 | 边播边读字幕、三种显示模式、竖屏字幕列表、逐句跳转、点词 | 看英文字幕、点单词查释义 |
| A3 翻译 | AI 接口设置、译文显示和模糊遮挡、“翻译”页、后台翻译和通知 | 在手机上完整走完“播放 → 翻译 → 学习” |
| A4 本机文件 | 文件夹授权和扫描、单独打开文件、添加字幕、截帧、TMDB 资料 | 没有网络时看手机里的视频 |
| A5 浏览与设置补齐 | 搜索、删除观看记录、详情页其余部分、返回和旋转时保持位置、缓存管理 | 找片、清理记录和译文，全部页面与产品设计一致 |
| A6 发布 | 签名、安装包、更新提示、逐条验收 | 发布安卓首发版 |

## 2. 开发流程

### 2.1 任务、分支与 PR

- 一个改代码的任务是能单独验收的最小交付，在分支上单独提交一次。一份计划（或一组相关任务）对应一个分支和一个 PR：全部任务做完、统一检查后再开 PR，不按任务分别开 PR、等 CI。分支从最新的 `main` 拉出，命名用里程碑编号加简短英文名：Windows `m<N>/…`，例如 `m2/mkv-reader`；安卓 `a<N>/…`，例如 `a1/pause-rules`。
- 提交信息用英文，带类型前缀：`feat:`、`fix:`、`test:`、`docs:`、`ci:`、`chore:`。
- PR 描述写：做了什么、对应的需求 ID、实际验证了什么、哪些未验证。开 PR 前开发者先自审 diff。
- 验收满足、PR 最新提交的 CI 绿灯后，开发者自行 squash 合并，`main` 上一份计划一个提交；各任务的提交在 PR 页面查看。用户可以随时在 GitHub 上审阅，发现问题另开任务修复。
- 用户检查默认不阻塞合并，未做的项记入 [status.md](../status.md)。不通过就要返工的项（例如核心手感、真机播放）在计划里标为“合并前必查”：先开草稿 PR，用户确认通过后再由开发者合并。
- 只改文档的提交（计划、验收登记、记录、status、里程碑收尾）不开分支和 PR，开发者自审 diff 后直接提交并推送到 `main`；CI 对这类提交本来就跳过。计划状态补 SHA、勾选复选框这类登记，并进下一个提交，不单独提交。
- 文档随代码在同一个 PR 里改：实现了哪一节，就删掉那一节开头的“目标规则，尚未实现”；方案需要调整时，直接改写 architecture 对应小节。

### 2.2 CI

GitHub Actions 的 `ci.yml` 在推送到 `main` 或更新 PR 时运行。只改文档的提交跳过，同一分支的新提交取消旧运行。

- `build-test` 在 `windows-latest` 构建 Windows 解决方案并运行全部常规测试。`android` 在 `ubuntu-latest` 构建安卓应用并上传 arm64 APK。
- 手动触发的打包试跑（M0）；`v*` tag 触发发布流程（M7，见 [architecture-release.md](../architecture/architecture-release.md)）。

### 2.3 测试与真机检查

- Core、Infrastructure、Presentation、DictBuilder 中有规则或边界的逻辑在同一个任务里写测试，一条规则测一两个关键情况；接线、设置读写往返、单纯转发的属性和界面代码不写单元测试。测试不调用真实 API（NFR-04）。
- 每个任务本地只跑编译和受影响的测试；启动应用、截图检查和一条相关主流程在一份计划的全部任务做完后统一做一轮；CI 跑全部测试。
- 测试项目随它的第一批测试一起建立，不建空测试项目：测试平台（Microsoft Testing Platform）遇到零个测试时返回失败。
- 安卓应用的播放页改动在红米 K70 和小米平板 5 上都要检查，方法见 [architecture-android.md](../architecture/architecture-android.md) 第 9 节。
- 真机检查分两类：需要用户的眼睛或设备的（HDR 画面、手柄手感、功放直通），由开发者写清单、用户执行；其余由开发者启动应用并截图检查。

### 2.4 里程碑文档

每个里程碑开始时建 `docs/tasks/<开始日期>-m<N>-<名称>/`，安卓为 `docs/tasks/<开始日期>-a<N>-<名称>/`：

```text
plan/          用 portable-solution-planning 写的详细计划（串行执行为单个 plan.md，参考资料过长时另放 appendix-<主题>.md；只有标注并行执行时才拆成 master.md + G01-….md）
acceptance.md  自动测试与真机检查结果，每项标“通过 / 失败 / 未验证”和日期
record.md      过程中的决定和问题；里程碑完成后在开头写 3～5 行摘要，之后不再修改
```

里程碑开始和完成时更新 [status.md](../status.md) 的“阶段”和“进行中任务”。

### 2.5 完成标准

- **任务**：验收标准满足；测试已加；CI 绿灯；文档已同步；PR 写明未验证项。
- **里程碑**：所有任务已合并；`acceptance.md` 走完一遍；`status.md` 已更新。

### 2.6 需要用户确认的操作

建 GitHub 仓库（私有）、用 winget 安装开发工具、改用 FFmpeg 命令行提取字幕、推测试 tag、仓库改为公开、发布 v1.0.0。安卓另有：安装 `android` 工作负载、Android SDK 和 OpenJDK（装到 C 盘以外），生成签名密钥，自行编译 FFmpeg 音频扩展，改用 libmpv 作后备内核，发布安装包。写进里程碑计划“执行授权”节的，用户说“按计划执行”即视为确认；没写进计划的，执行前逐项询问。
