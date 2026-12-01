# 附录：“请求与回复”详情页的视觉与文案规格

用途：[plan.md](E:\watch\docs\tasks\2026-12-01-translation-trace\plan\plan.md) T07、T08 的界面参考资料：原型的尺寸、颜色、字号换算成本项目的画刷和 WinUI 属性，以及固定文案。界面以本附录为准；本附录没写到的地方，照原型的样子做，不自行设计。
更新：2026-12-01。

## 0. 原型

- 详情页原型：`E:\watch\docs\product-design\prototypes\translate-trace.html`，浏览器直接打开。原型用的是示意数据，结构、间距、颜色、字号以它为准。
- “翻译”页原型：`E:\watch\docs\product-design\prototypes\restyle.html` 的“播放 → 翻译按钮”（批次行展开后的样子）。
- 和原型不同、以本附录和规格为准的地方：
  1. 没有“回放”按钮（原型第 494 行），也没有回放逻辑。
  2. 背景不模糊：原型的 `.backdrop` 是模糊的播放画面，应用里换成整窗的压暗层（第 2 节），能透出暂停的画面。剧情背景也不做模糊，改成和“翻译”页一样的“点击显示”占位文字（第 7 节）。
  3. 浮层本身不做磨砂（原型 `backdrop-filter`），用接近不透明的深色。
  4. 原型的数字键 1、2、3 切换分页不做。
  5. 原型“需要注意”把“未发送”算进去；应用按规格只算已修复、不合格、缺失和有被丢弃释义的条目。

## 1. 颜色

主题里已有的画刷（`source/CineGloss.App.Windows/Themes/Theme.xaml`），和原型 CSS 变量一一对应，直接用：

| 原型 | 画刷 | 值 |
| --- | --- | --- |
| `--text` | `CgTextBrush` | #F5F5F7 |
| `--sub` | `CgSubBrush` | 66% 白 |
| `--faint` | `CgFaintBrush` | 40% 白 |
| `--line` | `CgLineBrush` | 9% 白 |
| `--fill` | `CgFill1Brush` | 7% 白 |
| `--fill2` | `CgFill2Brush` | 12% 白 |
| `--fill3` | `CgFill3Brush` | 20% 白 |
| `--accent`、`--accent-soft` | `CgAccentBrush`、`CgAccentSoftBrush` | #5B8CFF |
| `--ok` 及其 14% 底 | `CgSuccessBrush`、`CgSuccessSoftBrush` | #3CCF7F |
| `--warn` 及其 15% 底 | `CgWarningBrush`、`CgWarningSoftBrush` | #F2B040 |
| `--bad` 及其 15% 底 | `CgDangerBrush`、`CgDangerSoftBrush` | #FF6B6B |
| `.zh` 译文 | `CgTranslationTextBrush` | #FFE9A8 |
| 等宽字体 | `CgMonoFontFamily` | |

在 `Theme.xaml` 新增（名字照写）：

| 画刷 | 值 | 用途 |
| --- | --- | --- |
| `CgTraceScrimBrush` | #DB141419 | 整窗压暗层（rgba(20,20,25,.86)） |
| `CgTraceSheetBrush` | #F716161B | 浮层底色 |
| `CgTraceSheetBorderBrush` | #14FFFFFF | 浮层 1px 边框 |
| `CgTraceC1Brush`～`CgTraceC7Brush` | #8B9CFF、#C08BFF、#FF9BD0、#6FD6FF、#3CCF7F、#9BE2C4、#6B6B78 | 组成色带：系统规则、剧集背景、对照表、前文、本批原文、后文、JSON 结构 |
| `CgCodeBgBrush` | #52000000 | 代码区底色 |
| `CgCodePlainBrush` | #D7D7E0 | 代码普通文字 |
| `CgCodeKeyBrush` | #8FB4FF | 键 |
| `CgCodeStringBrush` | #FFD59A | 字符串 |
| `CgCodeNumberBrush` | #9BE2C4 | 数字 |
| `CgCodeLiteralBrush` | #FF9BD0 | `true` `false` `null` |
| `CgCodeHeaderBrush` | #C0C0CC | 请求行、请求头、HTTP 状态行 |
| `CgCodeRedactedBrush` | #1FFFFFFF | 占位 `sk-••••（记录里不保存）` 的底色（文字用 `CgSubBrush`） |
| `CgUnlistedBrush` | #D3B0FF | `unlisted` 小标签文字 |
| `CgUnlistedSoftBrush` | #29C08BFF | `unlisted` 小标签底色 |
| `CgUnlistedLineBrush` | #80C08BFF | 必须解释的释义小标签的 1px 边框 |
| `CgRowFlagBrush` | #0FF2B040 | 逐条对照里“已修复 / 有丢弃”的行底 |
| `CgRowMissBrush` | #12FF6B6B | “缺失”“不合格”的行底 |
| `CgRowHitBrush` | #145B8CFF | 从色带跳过来时高亮的行（2 秒后淡出） |

标点类（`CodeKind.Punct`）用 `CgCodePlainBrush`；注释和时间前缀（`Comment`、`Time`）用 `CgFaintBrush`。

## 2. 浮层整体（原型 `.sheet`）

- 压暗层：盖住整个 `PlayerRoot`（两列都盖，`Grid.ColumnSpan="2"`），`CgTraceScrimBrush`。点压暗层不关闭。
- 浮层：居中，`MaxWidth=1180`、`MaxHeight=860`，四周至少留 16px（`Margin="16"`）；圆角 22；底色 `CgTraceSheetBrush`，1px `CgTraceSheetBorderBrush`；内容裁剪到圆角。
- 竖向五段，从上到下：头部、六格数字、分页条、内容区（唯一会滚动的部分）、底部。
- 出现动画：250ms，透明度 0→1，同时 `Scale` 0.985→1、`TranslationY` 向上 12px→0，缓动 cubic-bezier(.2,.8,.2,1)；分页切换时内容 200ms 淡入。系统关闭动画（`UISettings.AnimationsEnabled` 为假）时不做动画，沿用 `Themes/Motion.cs` 的判断。
- 窗口宽度小于 980px 时：六格变成 3 列两行；“过程”和“原始数据”的左右两栏变成上下；“请求里除了字幕还有什么”四块变成 2 列；头部右侧的尝试切换换到标题下面一行。

## 3. 头部（原型 `.head`）

- 外边距：上 20、左右 22、下 0。左侧两行，右侧尝试切换和关闭按钮，间距 16。
- 标题：22px、ExtraBold（800）、字距 -0.01em；后面 10px 接状态胶囊。
- 第二行：13px、`CgFaintBrush`，上边距 5。
- 状态胶囊（原型 `.st`）：高 22、圆角 11、左右内边距 9、字 11px Bold；配色：ok 绿字绿底，warn 琥珀，bad 红，run 蓝，wait 用 `CgSubBrush` 字和 `CgFill2Brush` 底。照 `TranslationPanel.Chip` 和 `StateBrushes` 的写法（同一组画刷），在浮层里写一个同样的私有方法，不改 `Controls/StatusChip.cs`。
- 尝试切换（原型 `.seg`）：外框 `CgFill1Brush`、圆角 999、内边距 3、项间距 2；每项高 30、左右 14、字 13px SemiBold；未选中 `CgSubBrush`，选中项底 `CgFill3Brush`、字白色。每项内容：7px 圆点（ok 绿、warn 琥珀、bad 红）+ 7px + “第 1 次” + 7px + 小结（`CgFaintBrush`、Normal 字重，如“38 / 39 合格”）。只有一次尝试也显示。剧集背景记录没有小结。
- 关闭按钮：34×34 圆形，`CgFill2Brush` 底，悬停 `CgFill3Brush`，`x` 图标 17px；提示“关闭（Esc）”。

## 4. 六格数字（原型 `.stats`）

- 外边距：上 18、左右 22；6 等分列，间距 10。
- 每格：内边距 12×14，圆角 14，`CgFill1Brush`。三行：标签 11px SemiBold `CgFaintBrush`（下边距 4）；值 16px Bold，数字用等宽数字（`Typography.NumeralAlignment=Tabular`），超长省略号；注释 11px `CgFaintBrush`，上边距 2，超长省略号。

## 5. 分页条（原型 `.tabs`）

- 内边距：上 18、左右 22、下 14；底部 1px `CgLineBrush`。
- 左边分段按钮（样式同第 3 节尝试切换），每项前 15px 图标：过程 `list`、原文与译文 `cols`（剧集背景记录为“生成结果”，同一图标）、原始数据 `code`。
- 右边提示 12px `CgFaintBrush`：
  - 过程：用平常的话说明这一批从发出到写入的每一步
  - 原文与译文：模型实际看到的原文和它的回答，逐条对照校验结果
  - 生成结果：这次生成的剧情背景、人名术语对照表和联网搜索的摘要
  - 原始数据：和服务之间真实往来的数据，Key 已去掉

## 6. “过程”页（原型 `.proc`）

- 内容区内边距：上 20、左右 22、下 24。两栏 1.35 : 1，间距 22。
- 小标题（原型 `.h3`）：13px Bold `CgSubBrush`，前面 15px 图标，下边距 12。左栏“这一次请求经过了什么”（`list`），右栏两张卡片的标题见下。
- 时间线每步（原型 `.step`）：两列，22px 圆形标记 + 12px 间距 + 内容，步与步之间 18px；标记之间用 2px `CgLineBrush` 竖线连起来（最后一步没有）。标记底色和图标：ok 绿 16% 底 + 13px `check`；warn 琥珀 16% 底 + `alert`；bad 红 16% 底 + `alert`；plain `CgFill2Brush` 底 + `CgSubBrush` 的 `alert`。
  - 第一行：步骤名 14px Bold；右对齐时间，等宽 11.5px SemiBold `CgFaintBrush`。
  - 说明：13px `CgSubBrush`，行高 21，上边距 4，可换行。文案里的 `` `代码` `` 渲染为等宽 12px、`CgTextBrush` 的 Run；`**粗体**` 渲染为 SemiBold `CgTextBrush`。
  - 接收柱状图（原型 `.arrive`）：高 34，上边距 10，柱间距 2，柱子 `CgAccentBrush` 75% 不透明、顶部圆角 2、最小宽 2，按最大值等比；底部 1px `CgLineBrush`；下方一行三个刻度（左、中、右），等宽 11px `CgFaintBrush`。
- 卡片（原型 `.card`）：圆角 16，`CgFill1Brush`，内边距 16，卡片间距 14。
- 卡片①“发出去的内容由什么组成”（`send` 图标），标题右侧“共 3,912 tokens”（无用量时“约 3,840 tokens（估算）”），Normal 字重 `CgFaintBrush`。
  - 色带：高 14，圆角 7，段间距 2，各段宽度按 tokens 比例，颜色 C1～C7；悬停变亮（不透明度 1 → 0.8 的反向即可）。
  - 图例每项是按钮：三列（10px 圆角 3 的色块、名称和说明、tokens），内边距 7×8，圆角 10，悬停 `CgFill1Brush`；名称 13px SemiBold，说明 11.5px `CgFaintBrush`，tokens 等宽 12px SemiBold `CgSubBrush`。
  - 底部说明（原型 `.note`，12px `CgFaintBrush`，行高 19，上边距 10）：“各部分按字符数估算占比，合计是服务返回的实际输入量。点一项可以看具体内容。”无用量时：“服务没有返回用量，按发请求前的估算分摊。点一项可以看具体内容。”
- 卡片②“用量：估算和实际”（`down` 图标）：三列网格（标签、估算、实际），行距 8、列距 14。表头 11px Bold `CgFaintBrush`：“发请求前估算”“服务返回”。标签 13px `CgSubBrush`；数字等宽 13px SemiBold。输入的实际值下方 5px 高细条（圆角 3，轨道 `CgFill2Brush`），绿色宽度 = 缓存命中 / 输入；输出的实际值下方蓝色细条 = 输出 / 上限；输出的估算后接 Normal 字重 `CgFaintBrush` 的“ / 上限 2,688”。底部说明见第 9 节。

## 7. “原文与译文”页

- 小标题“请求里除了字幕还有什么”（`send`）。四块按钮 4 等分、间距 10、下边距 18（原型 `.part`）：圆角 14，`CgFill1Brush`，内边距 12×14；标题 13px SemiBold，说明 12px `CgFaintBrush`；悬停 `CgFill2Brush`；选中：`CgFill2Brush` 底 + 1.5px `CgAccentBrush` 内描边。再点一次收起。
  - 四块：系统规则“提示词 v1 · 2,140 字符”；剧集背景“整部剧共用 · 防剧透”（没有背景时“这次没有剧集背景”，不可点）；人名术语对照表“14 项”（0 项时“这次没有对照表”，不可点）；请求参数“模型、输出上限、思考强度”。
- 展开区（原型 `.part-body`）：圆角 14，底 #40000000，1px `CgLineBrush`，内边距 14×16，上边距 -6、下边距 18。
  - 系统规则：等宽 12px、行高 20、`CgSubBrush`，自动换行。
  - 剧集背景：13px 行高 22，防剧透做法和“翻译”页剧集背景一致（`TranslationPanel.RenderSpoiler`）：默认显示 `CgFaintBrush` 的“剧情背景（可能剧透，点击显示）”，点击后换成正文（`CgSubBrush`），再点隐藏；下面说明“由“剧集背景”请求生成，整部剧共用；可能含剧情，点击才显示。”
  - 对照表：小标签换行排列，间距 6；每个标签内边距 5×10，圆角 8，`CgFill1Brush`，12px；原文 `CgFaintBrush` 右边距 6，后接译名。下面说明“模型遇到这些原文时使用对照的译名。”
  - 请求参数：两列键值，行距 6、列距 18；键 13px SemiBold `CgFaintBrush`，值等宽 12px。
- 表格工具条：左边小标题“逐条对照”（`cols`），右边小号分段按钮（每项高 26、左右 10、12px）：“全部”“需要注意 n”“有本句释义”。
- 表格（原型 `table`）：表头 11px Bold `CgFaintBrush`，内边距 6×12：“序号”“原文”“译文 · 本句释义”“结果”。行间距 2；每行单元格底 `CgFill1Brush`，内边距 10×12，行高 20；整行左右两端圆角 10（实现为一个圆角 10 的 `Border` 包四列）。列宽：序号 56（等宽 12px SemiBold `CgFaintBrush`）、原文和译文各占剩余一半、结果 240。
  - 分组行（“本批 · 39 条要翻译（第 308 条未发送）”）：无底色，内边距上 14、下 6，11px Bold 字距 0.06em `CgFaintBrush`。
  - 前文、后文折叠行：按钮，`chevR`/`chevD` 13px + “前文 271–280（10 条） · 只供模型理解上下文，不翻译”，11px Bold `CgFaintBrush`，悬停 `CgFill1Brush`、文字变 `CgSubBrush`；展开后每条一行，无底色、文字 `CgFaintBrush`，结果列写“只供理解”。
  - 原文列：13px；有 `unlisted` 时后面接小标签“unlisted: Ada”（10.5px Bold，内边距 1×6，圆角 5，`CgUnlistedSoftBrush` 底 `CgUnlistedBrush` 字，左边距 6），提示“本地词典查不到，要求模型必须解释”。
  - 译文列：`CgTranslationTextBrush`；已修复时先显示模型给的译文，下面 `CgFaintBrush` 的“修复后：”接修复后的译文；缺失时 `CgFaintBrush` 的“（没有收到）”；未发送时 `CgFaintBrush` 显示原文。释义小标签在译文下方 6px，换行排列间距 5：内边距 2×8，圆角 6，`CgFill2Brush`，11.5px `CgSubBrush`，词用 SemiBold `CgTextBrush` 右边距 4；被丢弃的加删除线、整体 55% 不透明；必须解释的词加 1px `CgUnlistedLineBrush` 边框。
  - 结果列：竖排，间距 4。状态胶囊（合格 ok，带 11px `check`；已修复 warn；缺失、不合格 bad；未发送 wait），下面说明 11.5px `CgFaintBrush` 行高 17。
  - 行底：已修复、有丢弃释义 `CgRowFlagBrush`；缺失、不合格 `CgRowMissBrush`。
  - “显示其余 n 条”：整宽，高 36，圆角 10，1px 虚线 `CgLineBrush`（WinUI 没有虚线边框时用实线），无底色，12px `CgSubBrush`，上边距 6。
  - 表格下说明：“紫色边框的释义是本地词典查不到、要求模型必须给出的词；划线的释义按规则丢弃（基础词、不在这一句里，或超过 8 项）。”
- 剧集背景记录的“生成结果”页：依次为“剧情背景”（模糊，同上）、“人名术语对照表”（小标签，同上，全部列出）、“联网搜索”（每次一行，13px `CgSubBrush`：““权力的游戏 2011 中文译名” · 5 条结果 · 1.2 秒”，失败写“ · 失败”；没有搜索时写“这次没有联网搜索”）。解析失败时顶部一行 bad 胶囊“解析失败”加原因，正文在“原始数据”页。

## 8. “原始数据”页

- 两栏等宽，间距 14，高度占满内容区（这一页内容区自身不滚，代码区各自滚）。
- 代码区（原型 `.code`）：圆角 16，`CgCodeBgBrush`，1px `CgLineBrush`。
  - 头部：内边距 10×12，底部 1px `CgLineBrush`；标题 13px Bold（“请求”“回复”），后接 12px `CgFaintBrush` 的大小（“10.2 KB”）或“1,640 tokens · 8.4 秒”；右侧小号分段按钮和复制按钮（34×34 圆形，`copy` 15px，提示“复制”）。
  - 正文：可虚拟化的行列表（`ItemsRepeater` + `StackLayout`，放在横竖都能滚的 `ScrollViewer` 里），内边距 14×16，等宽 12px，行高 20，不换行；每行一个 `TextBlock`，按 `CodeSpan` 拆成带颜色的 Run（第 1 节颜色）；`Redacted` 用一个圆角 4、左右内边距 4 的 `Border`（`CgCodeRedactedBrush`）包住，需要时这一行改用横排 `StackPanel`。
- 复制后在浮层底部中央显示 1.5 秒的小提示“已复制”（原型 `.toast`：高约 36，圆角 999，底 #E61E1E24，13px SemiBold）。

## 9. 底部和固定文案

- 底部（原型 `.foot`）：内边距 12×22，顶部 1px `CgLineBrush`，12px `CgFaintBrush`，元素间距 10。左：15px `shield` 图标 +“记录只存在本机，不含 API Key；删除这一集的译文时一起删除。”；右：文件路径（等宽 11.5px `CgSubBrush`，`CgFill1Brush` 底，内边距 3×7，圆角 6，最宽 520，过长省略中间）+ 透明底按钮“打开所在文件夹”（`folder` 15px，悬停 `CgFill1Brush`）。
- 用量卡片底部说明：“绿色是输入里命中服务端缓存的部分（2,880），蓝色是输出占上限的比例。输出估算按每条约 40 tokens 计算。”`OutputPerCueIsInitial` 为假时最后一句改为“输出估算按之前几批的实际平均值的 1.2 倍计算（每条约 52 tokens）。”服务没返回缓存命中数时去掉第一句的括号部分并写“服务没有返回缓存命中数”。
- 剧集背景记录头部：标题“剧集背景 · <剧名>”，第二行“生成时间 2026-11-30 21:13:40 · 来源：TMDB 资料、模型知识、联网搜索”（按实际来源列出）。

## 10. 新增图标

加进 `source/CineGloss.App.Windows/Controls/IconData.cs` 的 `Markup`（取自原型第 210～222 行，语法按该文件现有写法，`fill="currentColor"` 写成 `fill="1"`）：

| 名称 | 路径 |
| --- | --- |
| `list` | `<path d="M9 6h11M9 12h11M9 18h11"/><circle cx="4.5" cy="6" r="1" fill="1"/><circle cx="4.5" cy="12" r="1" fill="1"/><circle cx="4.5" cy="18" r="1" fill="1"/>` |
| `cols` | `<rect x="3" y="4" width="18" height="16" rx="2.5"/><path d="M12 4v16"/>` |
| `shield` | `<path d="M12 3 5 6v5c0 4.5 3 8.3 7 10 4-1.7 7-5.5 7-10V6z"/>` |
| `copy` | `<rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h2"/>` |
| `send` | `<path d="M4 12 20 4l-6 16-3-7z"/>` |
| `down` | `<path d="M12 4v13M6 11l6 6 6-6M5 20h14"/>` |

`x`、`code`、`folder`、`chevR`、`chevD`、`check`、`alert` 已有。

## 11. “翻译”页批次行展开（UX-TRN-09）

照 `restyle.html` 的样子，在现有 `TranslationPanel.BuildBatchBody` 上改：

- 步骤小标签行不变。
- 去掉原来那一行说明文字（`DetailText`）和译文预览行。
- 三行“标签 + 值”：两列网格，列距 12、行距 4；标签 12px `CgFaintBrush`，宽 56；值 12px `CgSubBrush`，可换行。
- 失败记录行不变（12px `CgDangerBrush`）。
- 按钮行：横排间距 8。“查看请求与回复”用 `CgSmallButtonStyle`，前面 14px `code` 图标；失败批次另有“重试此批”。缓存行的每个记录各占一行按钮，文字“#3 第 281–320 条 · 查看请求与回复”，按钮左对齐、竖排间距 4。
- 剧集背景展开区最下面同样一个“查看请求与回复”按钮。
