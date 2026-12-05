# 架构：参考译文的请求、缓存与记录

用途：记录 TRN-24 的参考窗口、请求和输出协议、批次估算、缓存以及请求记录。候选轨、偏移和参考准备见 [architecture-translation-reference.md](architecture-translation-reference.md)。
更新：2026-12-05，v1.0（从参考译文架构文档移出第 7～9 节，按实现更新）。

## 7. 请求

### 7.1 用户消息

`TranslationRequestBuilder.BuildUserWithParts` 加参数 `ReferenceWindow? reference`。有参考时在 `glossary` 之后、`context_before` 之前写 `reference`。`items` 中的 `ref` 写在 `text` 之后、`unlisted` 之前；没有时这两个字段都不写：

```json
{
  "series_background": "…",
  "glossary": [ … ],
  "reference": [{"rid": 31, "text": "天黑前我们得赶到灯塔"}, {"rid": 32, "text": "小心礁石"}],
  "context_before": [ … ],
  "items": [{"id": 120, "text": "We have to get to", "ref": [31]},
            {"id": 121, "text": "the lighthouse before dark.", "ref": [31]}],
  "context_after": [ … ]
}
```

`ReferenceWindow.Select(PreparedReference reference, IReadOnlyList<Cue> items) -> ReferenceWindow`（`items` 是本次要翻的条目，修补请求时只是那几条）：

- **窗口**：从本次第一条的开始时间前 5 秒，到最后一条的结束时间后 5 秒，取时间上与窗口有重叠的参考条目，按 `Rid` 排序。
- **对应提示**：每条英文的 `ref` 是与它时间重叠不少于 200 毫秒的参考条目的 `Rid`，按 `Rid` 排序；没有时不写。上下文条目不写 `ref`。
- **数量上限**：参考条目最多为本次条目数的 3 倍（至少 10 条）。超出时先保留被某个 `ref` 引用的，其余按到窗口中心的时间距离从近到远保留。
- 窗口里一条参考都没有时，`ReferenceWindow` 为空，这一次请求按不带参考处理（不写字段，也不加参考规则）。

### 7.2 系统消息

`TranslationPrompt` 加 `ReferenceRules`（英文写，带版本号 `ReferencePromptVersion = 1`）。只在本次请求带了参考时接在原系统消息后面，内容：

1. `reference` 是同一段视频的官方中文字幕，时间上大致对应，但不保证逐句对应；`ref` 是按时间算出的提示，可以不按它来。
2. 参考句和这条英文意思一致时，沿用参考的说法；一句参考对应多条英文时，按英文拆开；一条英文对应多句参考时，合起来用。换行跟英文条目走，不照搬参考句的换行。
3. 参考缺失或明显不是这条英文的意思时，自己翻；不能把属于别的英文条目的内容放进这一条。
4. 参考可能是繁体，或含港台用词；输出一律用简体中文和大陆用法。
5. 人名、地名在参考和 `glossary` 里写法不同时，以参考为准。
6. 本句释义和这一条的译文一致：词或短语在译文里有对应说法时，释义用这个说法；没有时，给出它在这一句里的意思。
7. 每个输出元素紧跟在 `"id"` 后面加 `"source"`：沿用或改写了参考句时为 `"official"`，自己翻的为 `"own"`。示例写成 `{"id":120,"source":"official","translation":"……","glosses":[]}`。

`source` 的位置是小试验定下的：放在 `glosses` 后面时，带参考的回复 3 次里 3 次在输出到九成左右时 JSON 结构出错（`glosses` 数组提前闭合或释义重复一遍），整批无法解析；放在 `id` 后面后 3 次都完整通过校验。

### 7.3 输出与校验

- 输出格式在 [architecture-translation.md](architecture-translation.md) 第 3.2 节的基础上，每个元素可在 `id` 后带 `"source": "official" | "own"`；解析不依赖字段顺序。
- 逐条校验见 [architecture-translation.md](architecture-translation.md) 第 6.2 节。`source` 缺失、不是这两个值时，这一条照常判定，`source` 记为未标注；不重试、不修补。
- `cue_result` 加列 `source`（`official`、`own` 或空串），与译文一起写入。不带参考的条目为空串。显示译文不读它；请求记录和以后的统计用。

### 7.4 批次大小

[architecture-translation.md](architecture-translation.md) 第 4.1 节“上下文长度能容纳的条数”的输入估算里，每条加 `q_ref` = 本集平均每条英文对应的参考字符数 × 0.7 + 16（汉字按约 0.7 token 每字估算，16 是 `rid`、`ref` 和参考条目 JSON 结构的开销；小试验里 100 条英文带 125 句参考，输入多了约 2,800 tokens，扣掉参考规则约 330 tokens 后每条约 24 tokens，其中参考字符约 12.5 字）；准备参考时，取第一条发送的英文开始前 5 秒到最后一条发送的英文结束后 5 秒之间与窗口重叠的参考条目。将其文本字符数（不含 `\n`）之和除以会发送的英文条数，记作 `PreparedReference.CharsPerCue`，供 `q_ref` 使用。输出侧每条多几个 token，由第 4.2 节按实际 `usage` 修正的 `q_out` 吸收，不另设。

## 8. 缓存

- 带参考时缓存键加上参考指纹：`cache_key` = SHA-256（`source_hash` + `profile_fingerprint` + `reference.Fingerprint`）；不带参考时公式不变。细则和显示规则见 [architecture-translation-cache.md](architecture-translation-cache.md) 第 1 节。
- `translation_revision` 加列 `reference_fingerprint`（不带参考为空串）和 `reference_track_label`（开始时参考轨的标签，供“来自旧配置”的说明和请求记录用）。
- `media_translation` 加列 `reference_fingerprint`：这条字幕轨最近一次开始翻译时用的参考指纹。海报等处计算部分缓存的状态时用它拼出缓存键，不用为了显示状态去提取参考轨（[architecture-translation-cache.md](architecture-translation-cache.md) 第 3.3 节）。
- 迁移 `0014_translation_reference` 加以上各列和第 7.3 节的 `cue_result.source`，默认空串，已有数据都算不带参考。

## 9. 请求记录

- `TracePartName` 加 `Reference`，`BuildUserWithParts` 记下 `reference` 字段的起止位置和条数；“请求组成”色带多一段参考译文（[architecture-translation-trace.md](architecture-translation-trace.md) 第 2 节）。
- 带参考的每次尝试记录参考轨标签、偏移、参考指纹和本次窗口的参考条目。逐条结果记录 `ref` 和 `source`。参考窗口没有条目时，记为 `EmptyWindow`，这个原因只用于请求记录。详情页的显示见 [product-design-player-translation-trace.md](../product-design/product-design-player-translation-trace.md) UX-TRN-18a。
- 参考句是字幕文本，和英文原文一样保存在本机记录里，随这一集的译文一起删除。
