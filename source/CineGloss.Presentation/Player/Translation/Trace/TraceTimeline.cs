using System.Globalization;
using System.Text;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class TraceTimeline
{
    public static IReadOnlyList<TraceStep> For(TraceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record.Kind == TraceKind.Series ? BuildSeries(record) : BuildBatch(record);
    }

    private static IReadOnlyList<TraceStep> BuildBatch(TraceRecord record)
    {
        var steps = new List<TraceStep>(8);
        var resp = record.Response;
        var res = record.Result;

        steps.Add(new TraceStep("ok", record.IsRepair ? "组装修补请求" : "组装请求", "0.00 秒", BuildAssembleText(record), false));
        steps.Add(new TraceStep("ok", "发出请求", "0.00 秒", BuildSendText(record), false));

        var hasHttpOrTransportError = res.TransportError.HasValue || (resp?.Status is { } st && st >= 400);
        if (hasHttpOrTransportError && res.Outcome != TraceOutcome.Cancelled)
        {
            var errText = BuildFailureText(record);
            steps.Add(new TraceStep("bad", "请求失败", FormatSec(resp?.TotalMs ?? 0), errText, false));
            return steps;
        }

        if (resp?.FirstDataMs is { } firstMs)
        {
            var hitText = resp.Usage?.CacheHitTokens is { } hit && resp.Usage.PromptTokens > 0
                ? string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(hit * 100.0 / resp.Usage.PromptTokens, MidpointRounding.AwayFromZero)}% 的输入命中了服务端缓存。")
                : "服务没有返回缓存命中数。";
            steps.Add(new TraceStep(
                "ok",
                "收到第一段数据",
                FormatSec(firstMs),
                string.Create(CultureInfo.InvariantCulture, $"等了 {firstMs / 1000.0:0.0} 秒；{hitText}"),
                false));
        }

        if (resp is { Events.Count: > 0 } && !string.IsNullOrEmpty(resp.Content))
        {
            var sb = new StringBuilder(resp.Content);
            var idCount = IdMarkers.CountNew(sb, 0);
            var startMs = resp.FirstDataMs ?? resp.Events[0].Ms;
            var endMs = resp.Events[^1].Ms;
            var rangeTime = FormatRange(startMs, endMs);
            steps.Add(new TraceStep(
                "ok",
                "接收译文",
                rangeTime,
                string.Create(CultureInfo.InvariantCulture, $"边收边数 `\"id\":`，共收到 {idCount} 条。下图是每 0.25 秒收到的条数："),
                ShowArrivals: true));
        }

        if (res.Outcome == TraceOutcome.Cancelled)
        {
            steps.Add(new TraceStep(
                "plain",
                "已取消",
                FormatSec(resp?.TotalMs ?? 0),
                "这次请求被停止或软件关闭取消，只记录了已收到的部分。",
                false));
            return steps;
        }

        if (!string.IsNullOrEmpty(resp?.FinishReason))
        {
            var finish = resp.FinishReason;
            var (finishStyle, finishDesc) = finish switch
            {
                "stop" => ("ok", "正常结束，不是被截断"),
                "length" => ("warn", "输出达到上限，被截断"),
                _ => ("bad", finish)
            };
            var usageDesc = resp.Usage is not null ? "服务返回了用量" : "服务没有返回用量";
            steps.Add(new TraceStep(
                finishStyle,
                "结束",
                FormatSec(resp.TotalMs),
                $"`finish_reason = {finish}`（{finishDesc}），{usageDesc}。",
                false));
        }

        if (res.Outcome == TraceOutcome.Split)
        {
            steps.Add(new TraceStep(
                "warn",
                "截断并拆分",
                FormatSec(resp?.TotalMs ?? 0),
                "输出被截断，这一批拆成两小批重新请求。",
                false));
            return steps;
        }

        if (res.Parsed is false)
        {
            var len = resp?.Content.Length ?? 0;
            var tail = res.Outcome == TraceOutcome.RetryNext
                ? "整批重试"
                : string.Create(CultureInfo.InvariantCulture, $"已重试 {BatchRunner.MaxRetries} 次，标为失败");
            steps.Add(new TraceStep(
                "bad",
                "解析",
                FormatSec(resp?.TotalMs ?? 0),
                string.Create(CultureInfo.InvariantCulture, $"不是完整的 JSON（{len:N0} 字符），{tail}。"),
                false));
            return steps;
        }

        if (res.Parsed is true)
        {
            steps.Add(new TraceStep(
                "ok",
                "解析",
                FormatSec(resp?.TotalMs ?? 0),
                string.Create(CultureInfo.InvariantCulture, $"是一个完整的 JSON 对象，`items` 里有 {res.ItemCount ?? 0} 条。"),
                false));

            var validateStep = BuildValidationStep(res, resp?.TotalMs ?? 0);
            steps.Add(validateStep);

            var writeStep = BuildWriteStep(record, resp?.TotalMs ?? 0);
            steps.Add(writeStep);
        }
        else if (res.Outcome == TraceOutcome.Failed || res.Outcome == TraceOutcome.RetryNext)
        {
            var label = res.FailureKind switch
            {
                BatchFailureKind.Empty => "回复为空。",
                BatchFailureKind.TruncatedSingle => "单条输出被截断。",
                BatchFailureKind.ContentFilter => "触发内容过滤。",
                BatchFailureKind.ToolCalls => "模型返回了工具调用而非译文。",
                BatchFailureKind.UnknownFinish => "模型以未知原因结束。",
                _ => "请求未完成。"
            };
            steps.Add(new TraceStep("bad", "请求失败", FormatSec(resp?.TotalMs ?? 0), label, false));
        }

        return steps;
    }

    private static IReadOnlyList<TraceStep> BuildSeries(TraceRecord record)
    {
        var steps = new List<TraceStep>(6);
        var resp = record.Response;
        var res = record.Result;
        var series = record.Series;

        if (series is { Searches.Count: > 0 })
        {
            var totalHits = series.Searches.Sum(s => s.Results);
            var failedCount = series.Searches.Count(s => s.Failed);
            var failPart = failedCount > 0 ? string.Create(CultureInfo.InvariantCulture, $"，其中 {failedCount} 次失败") : "";
            steps.Add(new TraceStep(
                failedCount == series.Searches.Count ? "warn" : "ok",
                "联网搜索",
                FormatSec(series.Searches.Sum(s => s.Ms)),
                string.Create(CultureInfo.InvariantCulture, $"搜索 {series.Searches.Count} 次，共 {totalHits} 条结果{failPart}。"),
                false));
        }

        steps.Add(new TraceStep("ok", "发出请求", "0.00 秒", BuildSeriesSendText(record), false));

        if (res.TransportError.HasValue || (resp?.Status is { } st && st >= 400))
        {
            steps.Add(new TraceStep("bad", "请求失败", FormatSec(resp?.TotalMs ?? 0), BuildFailureText(record), false));
            return steps;
        }

        if (resp?.FirstDataMs is { } firstMs)
        {
            steps.Add(new TraceStep(
                "ok",
                "收到第一段数据",
                FormatSec(firstMs),
                string.Create(CultureInfo.InvariantCulture, $"等了 {firstMs / 1000.0:0.0} 秒。"),
                false));
        }

        if (res.Outcome == TraceOutcome.Cancelled)
        {
            steps.Add(new TraceStep(
                "plain",
                "已取消",
                FormatSec(resp?.TotalMs ?? 0),
                "这次请求被停止、超时或软件关闭取消，只记录了已收到的部分。",
                false));
            return steps;
        }

        if (!string.IsNullOrEmpty(resp?.FinishReason))
        {
            var finish = resp.FinishReason;
            var style = finish == "stop" ? "ok" : (finish == "length" ? "warn" : "bad");
            var desc = finish == "stop" ? "正常结束，不是被截断" : (finish == "length" ? "输出达到上限，被截断" : finish);
            var usageDesc = resp.Usage is not null ? "服务返回了用量" : "服务没有返回用量";
            steps.Add(new TraceStep(style, "结束", FormatSec(resp.TotalMs), $"`finish_reason = {finish}`（{desc}），{usageDesc}。", false));
        }

        if (series?.ParseError is { } parseError)
        {
            steps.Add(new TraceStep("bad", "解析", FormatSec(resp?.TotalMs ?? 0), $"解析失败：{parseError}", false));
            return steps;
        }

        if (res.Outcome == TraceOutcome.Succeeded && series is not null)
        {
            var bgLen = series.Background?.Length ?? 0;
            var glossCount = series.Glossary?.Count ?? 0;
            steps.Add(new TraceStep(
                "ok",
                "解析",
                FormatSec(resp?.TotalMs ?? 0),
                string.Create(CultureInfo.InvariantCulture, $"剧情背景 {bgLen} 字，对照表 {glossCount} 项。"),
                false));
            if (series.GlossaryRevision is { } rev)
            {
                steps.Add(new TraceStep(
                    "ok",
                    "保存",
                    FormatSec(resp?.TotalMs ?? 0),
                    string.Create(CultureInfo.InvariantCulture, $"保存为第 {rev} 版对照表，之后这部剧的各集共用。"),
                    false));
            }
        }

        return steps;
    }

    private static string BuildAssembleText(TraceRecord record)
    {
        if (record.IsRepair)
        {
            var repairNums = FormatCueNumbers(record.Result.Cues.Select(c => c.CueIndex));
            if (string.IsNullOrEmpty(repairNums) && record.Estimate is { } est)
                repairNums = string.Create(CultureInfo.InvariantCulture, $"{est.CueCount} 条");
            else
                repairNums = $"第 {repairNums} 条";
            return $"只翻{repairNums}；前文、后文只供理解。系统规则、剧集背景、对照表和第 1 次相同。";
        }

        var parts = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"系统规则（提示词 v{record.Config.PromptVersion}）")
        };

        if (record.Composition is { } comp)
        {
            foreach (var p in comp.Parts)
            {
                if (p.Count <= 0)
                    continue;
                var piece = p.Name switch
                {
                    TracePartName.SeriesBackground => "剧集背景",
                    TracePartName.Glossary => string.Create(CultureInfo.InvariantCulture, $"对照表 {p.Count} 项"),
                    TracePartName.ContextBefore => string.Create(CultureInfo.InvariantCulture, $"前文 {p.Count} 条"),
                    TracePartName.Items => string.Create(CultureInfo.InvariantCulture, $"**本批 {p.Count} 条**"),
                    TracePartName.ContextAfter => string.Create(CultureInfo.InvariantCulture, $"后文 {p.Count} 条"),
                    _ => ""
                };
                if (!string.IsNullOrEmpty(piece))
                    parts.Add(piece);
            }
        }

        var sb = new StringBuilder();
        sb.Append(string.Join("＋", parts));
        sb.Append('。');

        var noLetters = record.Composition?.NotSent
            .Where(n => n.Reason == NotSentReason.NoLetters)
            .Select(n => n.CueIndex)
            .ToArray() ?? [];
        if (noLetters.Length > 0)
        {
            sb.Append($"第 {FormatCueNumbers(noLetters)} 条不含字母，不发给模型，直接用原文。");
        }

        return sb.ToString();
    }

    private static string BuildSendText(TraceRecord record)
    {
        var path = ExtractHostAndPath(record);
        if (record.Estimate is not { } est)
            return $"`POST {path}`，流式返回。";

        var reservePart = est.ReasoningReserve > 0
            ? string.Create(CultureInfo.InvariantCulture, $"＋思考预留 {est.ReasoningReserve:N0}")
            : "";
        var cappedPart = est.CappedByLimit
            ? string.Create(CultureInfo.InvariantCulture, $"，被上限 {est.MaxOutputLimit:N0} 截住")
            : "";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"`POST {path}`，流式返回，最多输出 `{est.MaxTokens:N0}` tokens（{est.CueCount} 条 × 每条约 {est.OutputPerCue:0} × 1.5 ＋ 256{reservePart}，向上取整到 128 的倍数{cappedPart}）。");
    }

    private static string BuildSeriesSendText(TraceRecord record)
    {
        var path = ExtractHostAndPath(record);
        return $"`POST {path}`，流式返回。";
    }

    private static string ExtractHostAndPath(TraceRecord record)
    {
        if (record.Request is { Url.Length: > 0 } req && Uri.TryCreate(req.Url, UriKind.Absolute, out var uri))
            return $"{uri.Host}{uri.AbsolutePath}";
        return $"{record.Config.Host}/chat/completions";
    }

    private static string BuildFailureText(TraceRecord record)
    {
        var status = record.Response?.Status;
        var kind = record.Result.TransportError ?? ChatErrorKind.BadRequest;
        var msg = TranslationText.Failure(kind, status);
        return status.HasValue ? string.Create(CultureInfo.InvariantCulture, $"HTTP {status.Value}：{msg}") : msg;
    }

    private const int InlineDetailLimit = 5;

    private static TraceStep BuildValidationStep(TraceResult res, long totalMs)
    {
        var cues = res.Cues;
        var direct = cues.Count(c => c.Outcome == CueOutcome.Accepted);
        var repaired = cues.Where(c => c.Outcome == CueOutcome.Repaired).ToArray();
        var missing = cues.Where(c => c.Outcome == CueOutcome.Missing).ToArray();
        var invalid = cues.Where(c => c.Outcome == CueOutcome.Invalid).ToArray();
        var droppedCues = cues.Where(c => c.Dropped.Count > 0).ToArray();

        if (repaired.Length == 0 && missing.Length == 0 && invalid.Length == 0 && droppedCues.Length == 0)
        {
            return new TraceStep(
                "ok",
                "逐条校验",
                FormatSec(totalMs),
                string.Create(CultureInfo.InvariantCulture, $"全部 {cues.Count} 条合格。"),
                false);
        }

        var parts = new List<string>();
        var details = new List<TraceStepDetail>();

        if (direct > 0)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{direct} 条直接合格"));

        if (repaired.Length > 0)
        {
            if (repaired.Length <= InlineDetailLimit)
            {
                foreach (var r in repaired)
                    parts.Add(string.Create(CultureInfo.InvariantCulture, $"第 {r.CueIndex + 1} 条换行不一致，已自动修复后合格"));
            }
            else
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{repaired.Length} 条换行不一致，已自动修复后合格"));
                details.Add(new TraceStepDetail(
                    string.Create(CultureInfo.InvariantCulture, $"已自动修复明细（{repaired.Length} 条）"),
                    repaired.Select(r => string.Create(CultureInfo.InvariantCulture, $"第 {r.CueIndex + 1} 条换行不一致，已自动修复后合格")).ToArray()));
            }
        }

        if (droppedCues.Length > 0)
        {
            if (droppedCues.Length <= InlineDetailLimit)
            {
                foreach (var d in droppedCues)
                    parts.Add(string.Create(CultureInfo.InvariantCulture, $"第 {d.CueIndex + 1} 条的释义丢弃 {d.Dropped.Count} 项"));
            }
            else
            {
                var totalDropped = droppedCues.Sum(d => d.Dropped.Count);
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{droppedCues.Length} 条的释义共丢弃 {totalDropped} 项"));
                details.Add(new TraceStepDetail(
                    string.Create(CultureInfo.InvariantCulture, $"释义丢弃明细（{droppedCues.Length} 条）"),
                    droppedCues.Select(d => string.Create(CultureInfo.InvariantCulture, $"第 {d.CueIndex + 1} 条的释义丢弃 {d.Dropped.Count} 项")).ToArray()));
            }
        }

        if (missing.Length > 0)
        {
            parts.Add($"**第 {FormatCueNumbers(missing.Select(m => m.CueIndex))} 条缺失**");
            if (missing.Length > InlineDetailLimit)
            {
                details.Add(new TraceStepDetail(
                    string.Create(CultureInfo.InvariantCulture, $"缺失条目明细（{missing.Length} 条）"),
                    missing.Select(m => string.Create(CultureInfo.InvariantCulture, $"第 {m.CueIndex + 1} 条缺失")).ToArray()));
            }
        }

        if (invalid.Length > 0)
        {
            if (invalid.Length <= InlineDetailLimit)
            {
                foreach (var inv in invalid)
                    parts.Add(string.Create(CultureInfo.InvariantCulture, $"第 {inv.CueIndex + 1} 条{InvalidReasonText(inv.FailureReason)}"));
            }
            else
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"**{invalid.Length} 条校验未通过**"));
                details.Add(new TraceStepDetail(
                    string.Create(CultureInfo.InvariantCulture, $"未通过条目明细（{invalid.Length} 条）"),
                    invalid.Select(inv => string.Create(CultureInfo.InvariantCulture, $"第 {inv.CueIndex + 1} 条{InvalidReasonText(inv.FailureReason)}")).ToArray()));
            }
        }

        var style = missing.Length > 0 || invalid.Length > 0 || repaired.Length > 0 || droppedCues.Length > 0
            ? "warn"
            : "ok";
        return new TraceStep(
            style,
            "逐条校验",
            FormatSec(totalMs),
            string.Join("；", parts) + "。",
            false,
            details.Count > 0 ? details : null);
    }

    private static TraceStep BuildWriteStep(TraceRecord record, long totalMs)
    {
        var res = record.Result;
        var acceptedCount = res.Cues.Count(c => c.Outcome is CueOutcome.Accepted or CueOutcome.Repaired);
        var noLetters = record.Composition?.NotSent
            .Where(n => n.Reason == NotSentReason.NoLetters)
            .Select(n => n.CueIndex)
            .ToArray() ?? [];
        var noLettersPart = noLetters.Length > 0
            ? $"和第 {FormatCueNumbers(noLetters)} 条（不含字母）"
            : "";

        var sb = new StringBuilder();
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"{acceptedCount} 条译文{noLettersPart}一起写入，字幕里立即可见。"));

        string style;
        switch (res.Outcome)
        {
            case TraceOutcome.RepairNext:
                var failedNums = FormatCueNumbers(res.Cues
                    .Where(c => c.Outcome is CueOutcome.Missing or CueOutcome.Invalid)
                    .Select(c => c.CueIndex));
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"第 {failedNums} 条马上发修补请求（第 {record.Attempt + 1} 次尝试）。"));
                style = "warn";
                break;
            case TraceOutcome.Succeeded:
                sb.Append("本批全部完成。");
                style = "ok";
                break;
            default:
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"已重试 {BatchRunner.MaxRetries} 次，剩下的条目标为失败。"));
                style = "bad";
                break;
        }

        return new TraceStep(style, "写入缓存", FormatSec(totalMs), sb.ToString(), false);
    }

    internal static string InvalidReasonText(CueFailureReason? reason) => reason switch
    {
        CueFailureReason.Duplicate => "回复里出现了两次",
        CueFailureReason.EmptyTranslation => "译文为空",
        CueFailureReason.MarkupMismatch => "格式标签和原文不一致",
        CueFailureReason.LineBreakMismatch => "换行和原文对不上，无法自动修复",
        CueFailureReason.InvalidGlosses => "释义格式不对",
        _ => "校验未通过"
    };

    internal static string DropReasonText(GlossDropReason reason) => reason switch
    {
        GlossDropReason.NotInCue => "不在这一句里",
        GlossDropReason.BasicWord => "基础词",
        GlossDropReason.OverCap => "超过 8 项",
        _ => ""
    };

    private static string FormatCueNumbers(IEnumerable<int> cueIndices)
    {
        var list = cueIndices.Select(i => (i + 1).ToString(CultureInfo.InvariantCulture)).ToArray();
        if (list.Length == 0)
            return "";
        if (list.Length <= 5)
            return string.Join("、", list);
        return string.Create(CultureInfo.InvariantCulture, $"{string.Join("、", list.Take(5))} 等 {list.Length} 条");
    }

    private static string FormatSec(long ms) =>
        string.Create(CultureInfo.InvariantCulture, $"{ms / 1000.0:0.00} 秒");

    private static string FormatRange(long startMs, long endMs) =>
        string.Create(CultureInfo.InvariantCulture, $"{startMs / 1000.0:0.00} – {endMs / 1000.0:0.00} 秒");
}
