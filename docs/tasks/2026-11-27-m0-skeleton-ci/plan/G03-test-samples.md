# M0 执行计划 G03：测试样片

> 面向未参与本次会话的实施者。步骤使用 `- [ ]` 跟踪进度；任务做完只填写“结果”行。公共约束、执行授权和交接约定见主计划，本文件只补本组需要的事实和步骤。

**目标：** 用自写台词生成合成样片，轨道清单与期望文件一致，本机和 CI 都能生成。

**规格：** `E:\watch\docs\roadmap.md` 第 3 节 `m0/test-samples` 行；`E:\watch\docs\architecture\architecture.md` 第 7 节；主计划“规格依据”。

**计划形式：** 执行计划。

**执行方式：** 当前会话串行执行（默认）。

**所属主计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`

**计划组编号：** G03

**所含任务编号：** T04

**原项目根：** `E:\watch`

**本计划：** `E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\G03-test-samples.md`

**创建时间：** 2026-11-27 21:51（UTC+08:00）

**计划状态：** 待执行

## 全局约束

引用主计划“全局约束”“执行授权”“执行交接约定”三节（`E:\watch\docs\tasks\2026-11-27-m0-skeleton-ci\plan\master.md`）。本组补充：

- 台词全部自写，不引用任何影视作品（C-02）。样片只生成到 `tmp/samples/`，不入库。
- 生成脚本只清理自己在 `tmp/` 下的输出目录。参数给出的目录不在 `<仓库>/tmp/` 下时，报错退出。
- CI 结果读取方式同 G02 的“全局约束”。

## 任务与依赖

| 任务 | 交付物 | 前置依赖 | 文件／写入边界 |
| --- | --- | --- | --- |
| T04 | 台词、期望轨道清单、样片生成脚本；CI 生成样片 | T03 已合并（`Get-Deps.ps1`、devtool 的 `bin`） | `scripts/samples/`、`scripts/New-TestSamples.ps1`、`ci.yml`、`CLAUDE.local.md` |

## T04：合成测试样片

**目标与验收：**
- `scripts/New-TestSamples.ps1` 生成 6 个文件，ffprobe 得到的轨道清单与 `scripts/samples/expected-tracks.json` 完全一致；
- sample.mkv 恰有一条 zlib 压缩轨并带 `Cues`，sample-nocues.mkv 不带 `Cues`；
- 用两种工具来源各跑一次，`tracks.json` 相同；
- CI 绿灯（CI 也生成样片）。

**依赖与已知事实：**
- mkvmerge 不能为字幕轨生成 header stripping，部分字幕格式默认用 zlib（主计划“规格依据”）。
- 本机 winget 可用；用户的片源目录尚未提供。

**阅读入口：** 主计划“规格依据”的 winget 包和 mkvmerge 能力两条；G02 T03 的 Interfaces（`bin` 值）。

**Files：**
- Create：`scripts/samples/dialogue.txt`、`scripts/samples/expected-tracks.json`、`scripts/New-TestSamples.ps1`
- Modify：
  - `.github/workflows/ci.yml`：构建前生成样片；
  - `E:\watch\CLAUDE.local.md`：用户提供片源目录时才改；
  - `acceptance.md` T04 各行；
  - G02 中 T03 的“结果”行。
- 允许写入：上述文件，以及 `tmp/samples/`、`tmp/samples-check/`
- 禁止写入：`source/`

**Interfaces：**
- Consumes：`Get-Deps.ps1`、`scripts/deps.lock.json` 的 `bin`（T03）
- Produces：
  - 命令：`New-TestSamples.ps1 [-OutDir <path>] [-DepsDir <path>] [-ToolSource auto|deps|path]`，`OutDir` 默认 `tmp/samples`，`DepsDir` 默认 `tmp/deps`，`ToolSource` 默认 `auto`；
  - 样片文件：`sample.mkv`、`sample-nocues.mkv`、`sample.mp4`、`external/clip.mp4`、`external/clip.srt`、`external/clip.ass`；
  - 清单：`tracks.json`；
  - 时间规则：台词第 i 行（从 0 数）的开始时间为 2.0 + 2.5·i 秒，结束时间为开始时间加 2.0 秒。M2 的读取器测试按这个规则断言。

**失败与回滚：**
- 用户不同意用 winget 安装时，跳过步骤 1，步骤 6 两次都用 `-ToolSource deps`，在“结果”行注明。
- 装好后 PATH 里仍找不到工具：先从注册表重载 `Path` 再试（`Machine` 和 `User` 两级拼起来）。mkvtoolnix 的安装程序不加 PATH，脚本会回退到 `$env:ProgramFiles\MKVToolNix\`。
- mkvinfo 的输出格式与步骤 5 的匹配规则不符时，看一次实际输出再改正则，在“结果”行注明。

**结果：** 未完成

### 实施步骤

- [ ] **步骤 1：确认后用 winget 安装**

问用户：“现在用 winget 装 ffmpeg 9.1 和 MKVToolNix 103.0（开发工具，只用于生成测试样片），可以吗？”同意后运行：

```powershell
winget install --id Gyan.FFmpeg --version 9.1 -e --accept-package-agreements --accept-source-agreements
winget install --id MoritzBunkus.MKVToolNix --version 103.0.0 -e --accept-package-agreements --accept-source-agreements
```

判据：`winget list --id Gyan.FFmpeg` 显示 9.1，`winget list --id MoritzBunkus.MKVToolNix` 显示 103.0。

- [ ] **步骤 2：登记片源目录**

拉分支 `git switch -c m0/test-samples`。问用户：“M2 要在你本机的大 mkv 片源上实测字幕提取，片源目录是哪个？”
- 用户给了路径：在 `CLAUDE.local.md` 加一行“本机真实片源目录：`<路径>`（只读，M2 实测字幕提取耗时用，不复制进仓库）”，并在 status.md 的“未完成”里删去这一项（status.md 随 T05 一起提交）。
- 用户暂不提供：保持原样，不停下。

- [ ] **步骤 3：写 `scripts/samples/dialogue.txt`**

格式：
- UTF-8，每个非空行是一条字幕，`#` 开头的是注释；
- 行首为 `!` 表示这条也放进强制字幕轨（写入时去掉 `!`）；
- `|` 表示字幕内换行。

内容：恰好 20 条，全部自写，内容是一段普通的日常对话。其中要有：
- 至少 2 条带换行；
- 至少 3 个缩写（如 don't、I'm、we'll）；
- 短语动词 “give up” 和 “look into” 各出现一次；
- 至少 1 个连字符词；
- 至少 1 个数字；
- 恰好 3 条带 `!`。

- [ ] **步骤 4：写 `scripts/samples/expected-tracks.json`**

结构：一个数组，每项为 `{ "file", "streams": [...] }`，`file` 用相对 `OutDir` 的正斜杠路径。每个流的字段按类型固定顺序，缺少的标签写 `null`：
- video：`type`、`codec`；
- audio：`type`、`codec`、`channels`、`language`、`title`；
- subtitle：`type`、`codec`、`language`、`title`、`forced`（布尔）。

每个文件的流：
- `sample.mkv`：
  - video `h264`；
  - audio `ac3`，6 声道，`eng`，标题 `5.1`；
  - audio `flac`，8 声道，`eng`，标题 `7.1`；
  - subtitle `subrip`，`eng`，标题 `Full`，forced `false`；
  - subtitle `ass`，`eng`，标题 `Styled`，forced `false`；
  - subtitle `subrip`，`eng`，标题 `Forced`，forced `true`；
  - subtitle `subrip`，`eng`，标题 `Zlib`，forced `false`。
- `sample-nocues.mkv`：与 `sample.mkv` 相同。
- `sample.mp4`：video `h264`；audio `aac`，2 声道，`eng`，标题 `null`；subtitle `mov_text`，`eng`，标题 `null`，forced `false`。
- `external/clip.mp4`：video `h264`；audio `aac`，2 声道，`eng`，标题 `null`。
- `external/clip.srt`：一条 subtitle `subrip`，语言和标题为 `null`，forced `false`。
- `external/clip.ass`：一条 subtitle `ass`，语言和标题为 `null`，forced `false`。

- [ ] **步骤 5：写 `scripts/New-TestSamples.ps1`**

**工具解析**：要找的是 `ffmpeg`、`ffprobe`、`mkvmerge`、`mkvinfo`。
- `deps`：只在 `<DepsDir>/<name>/extracted/<bin>/` 里找，`bin` 取自锁定文件；
- `path`：先找 `Get-Command`，mkvtoolnix 的工具再回退到 `$env:ProgramFiles\MKVToolNix\`；
- `auto`：先 `deps`，再 `path`；
- 找不到时报 `<tool> not found; run scripts/Get-Deps.ps1 -Purpose devtool or install with winget`，退出码 1。
- 开头打印工具路径、`ffmpeg -version` 的第一行和 `mkvmerge --version`。

**准备**：删掉并重建 `OutDir`，中间文件放 `<OutDir>/work/`，脚本结束时删除。

**生成文字字幕**：由 dialogue.txt 生成 `full.srt`、`forced.srt`、`styled.ass`。
- 时间按 Interfaces 的规则；`forced.srt` 里的条目保留原时间，序号从 1 重新数。
- SRT 时间格式为 `HH:MM:SS,mmm`，换行就是普通换行。
- ASS 的时间格式为 `H:MM:SS.cc`，换行写 `\N`，第 5 条（i = 4）整句包在 `{\i1}…{\i0}` 里。ASS 头部：
  - `[Script Info]`：`ScriptType: v4.00+`、`PlayResX: 640`、`PlayResY: 360`；
  - `[V4+ Styles]`：标准 `Format:` 行，加一条 `Style: Default,Arial,24,&H00FFFFFF,&H000000FF,&H00000000,&H64000000,0,0,0,0,100,100,0,0,1,2,0,2,20,20,20,1`；
  - `[Events]`：标准 `Format:` 行，每条台词一行 `Dialogue: 0,<开始>,<结束>,Default,,0,0,0,,<文本>`。

**生成视频和音频**：ffmpeg 每次都加 `-y -v error`。
- 视频：`-f lavfi -i testsrc2=size=640x360:rate=24 -t 60 -c:v libx264 -preset veryfast -pix_fmt yuv420p -an`，输出 `video.mp4`。
- 5.1：`-f lavfi -i "aevalsrc=<6 个 0.1*sin(2*PI*f*t) 用 | 连接>:c=5.1:s=48000:d=60" -c:a ac3 -b:a 384k`，输出 `a51.ac3`。
- 7.1：同样用 8 个表达式，`c=7.1`，`-c:a flac`，输出 `a71.flac`。
- 立体声：2 个表达式，`c=stereo`，`-c:a aac -b:a 128k`，输出 `stereo.m4a`。
- 每个声道用不同的频率，取 110 到 880 之间的值。

**封装 mkv**：
- `sample.mkv` 的输入依次为：
  - `video.mp4`；
  - `--language 0:eng --track-name 0:5.1 a51.ac3`；
  - `--language 0:eng --track-name 0:7.1 a71.flac`；
  - `--language 0:eng --track-name 0:Full --compression 0:none --cues 0:all full.srt`；
  - `--language 0:eng --track-name 0:Styled --compression 0:none --cues 0:all styled.ass`；
  - `--language 0:eng --track-name 0:Forced --forced-display-flag 0:yes --compression 0:none --cues 0:all forced.srt`；
  - `--language 0:eng --track-name 0:Zlib --compression 0:zlib --cues 0:all full.srt`。
- `sample-nocues.mkv`：输入相同但不带 `--cues`，并加全局选项 `--no-cues`。

**封装 mp4**：
- `sample.mp4`：
  - 输入：`-i video.mp4 -i stereo.m4a -i full.srt`；
  - 映射与编码：`-map 0:v -map 1:a -map 2:s -c:v copy -c:a copy -c:s mov_text`；
  - 语言：`-metadata:s:a:0 language=eng -metadata:s:s:0 language=eng`。
- `external/clip.mp4`：同上，但去掉字幕输入和字幕映射。
- `external/clip.srt`、`external/clip.ass`：复制 `full.srt` 和 `styled.ass`。

**核对**：
- 对 expected 里的每个文件运行 `ffprobe -v error -show_entries "stream=codec_type,codec_name,channels:stream_tags=language,title:stream_disposition=forced" -of json`，按步骤 4 的字段顺序组成有序对象，写入 `<OutDir>/tracks.json`；
- 把它和 expected 都序列化为 `ConvertTo-Json -Depth 6 -Compress` 后比较字符串，不同就打印两份并以退出码 1 结束；
- `mkvinfo sample.mkv` 输出里匹配 `zlib`（不区分大小写）的行恰好 1 行，且有匹配 `\+ Cues` 的行；`mkvinfo sample-nocues.mkv` 没有匹配 `\+ Cues` 的行。不满足时报具体哪一项，退出码 1。

- [ ] **步骤 6：两种工具来源各跑一次**

```powershell
pwsh scripts/New-TestSamples.ps1 -ToolSource path -OutDir tmp/samples-check; "exit=$LASTEXITCODE"
pwsh scripts/New-TestSamples.ps1 -ToolSource deps; "exit=$LASTEXITCODE"
(Get-FileHash tmp/samples-check/tracks.json).Hash -eq (Get-FileHash tmp/samples/tracks.json).Hash
```

判据：两次都输出 `exit=0`，最后一行输出 `True`。

- [ ] **步骤 7：CI 生成样片**

在 `ci.yml` 的 `Get runtime deps` 之后、`Build` 之前插入三步：
- `actions/cache@v6`：`path` 为 `tmp/deps/ffmpeg` 和 `tmp/deps/mkvtoolnix` 两行，`key: deps-devtool-${{ hashFiles('scripts/deps.lock.json') }}`；
- `Get dev tools`：`./scripts/Get-Deps.ps1 -Purpose devtool`；
- `Generate test samples`：`./scripts/New-TestSamples.ps1 -ToolSource deps`。

两步命令的 shell 都是 `pwsh`。

- [ ] **步骤 8：登记、提交、开 PR**

- 填 `acceptance.md` 的 T04 各行。
- 提交信息为 `test: generate synthetic subtitle and audio samples (T04)`。
- 运行 `gh pr checks <号>`，判据：`build-test` 为 `pass`，且该次运行的日志里 `Generate test samples` 一步成功。
- 停下等用户说“合并”，然后执行授权第 3 项，把结果写进本任务“结果”行，继续 G04 的 T05。
