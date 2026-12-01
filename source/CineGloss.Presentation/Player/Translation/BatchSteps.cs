using System.Globalization;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Running;

namespace CineGloss.Presentation.Player.Translation;

/// <summary>One chip in a batch's step row (UX-TRN-09). Style is ok, run, warn, bad or plain.</summary>
public sealed record BatchStep(string Text, string Style);

/// <summary>Builds the "组装请求 › 发送 › 接收 › 校验 › 写入" row and the small line under a batch's range.</summary>
public static class BatchSteps
{
    public static IReadOnlyList<BatchStep> For(BatchSnapshot row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Kind == TranslationRowKind.Cached)
            return [new("缓存（以前翻好的）", "ok")];

        var received = string.Create(CultureInfo.InvariantCulture, $"{row.Received}/{row.Total}");
        return row.State switch
        {
            BatchState.Waiting => [new("还没有发出", "plain")],
            BatchState.Requesting => [Ok("组装请求"), Ok("发送"), new($"接收中 {received}", "run")],
            BatchState.Retrying => [Ok("组装请求"), Ok("发送"), new("等待重试", "warn")],
            BatchState.Succeeded => [Ok("组装请求"), Ok("发送"), Ok($"接收 {received}"), Validation(row), Ok("写入")],
            BatchState.Failed => [Ok("组装请求"), Ok("发送"), new("失败", "bad")],
            BatchState.Split => [Ok("组装请求"), Ok("发送"), new("已拆成小批", "warn")],
            BatchState.Cancelled => [new("已取消", "plain")],
            _ => [new("还没有发出", "plain")]
        };
    }

    /// <summary>The small line under "第 a–b 条": duration, received count, retry wait or attempts.</summary>
    public static string SubText(BatchSnapshot row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Kind == TranslationRowKind.Cached)
            return "以前翻好的";
        var seconds = row.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
        return row.State switch
        {
            BatchState.Requesting => $"已收到 {row.Received} 条",
            BatchState.Retrying => row.Failures.LastOrDefault()?.WaitSeconds is { } wait ? $"{wait} 秒后重试" : "等待重试",
            BatchState.Failed => $"尝试 {row.Attempt} 次",
            BatchState.Succeeded => row.Attempt > 1 ? $"{seconds} 秒 · 重试过" : $"{seconds} 秒",
            BatchState.Waiting => "等待",
            _ => ""
        };
    }

    private static BatchStep Ok(string text) => new(text, "ok");

    private static BatchStep Validation(BatchSnapshot row)
    {
        var repaired = row.Failures.Where(f => f.Kind == BatchFailureKind.Validation).Sum(f => f.Cues.Count);
        return repaired > 0 ? new($"校验 · {repaired} 条修补", "warn") : Ok("校验");
    }
}
