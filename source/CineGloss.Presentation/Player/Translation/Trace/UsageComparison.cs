using System.Globalization;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class UsageComparison
{
    public static IReadOnlyList<UsageRow> For(TraceRecord record, out string note)
    {
        ArgumentNullException.ThrowIfNull(record);

        var est = record.Estimate;
        var usage = record.Response?.Usage;

        var estIn = est is not null ? string.Create(CultureInfo.InvariantCulture, $"{est.EstimatedInput:N0}") : "—";
        var actIn = usage is not null ? string.Create(CultureInfo.InvariantCulture, $"{usage.PromptTokens:N0}") : "未提供";
        double? inMeter = usage is { PromptTokens: > 0, CacheHitTokens: { } hit }
            ? Math.Clamp((double)hit / usage.PromptTokens, 0, 1)
            : null;

        var estOut = est is not null ? string.Create(CultureInfo.InvariantCulture, $"{est.EstimatedOutput:N0}") : "—";
        var estOutSuffix = est is not null ? string.Create(CultureInfo.InvariantCulture, $" / 上限 {est.MaxTokens:N0}") : null;
        var actOut = usage is not null ? string.Create(CultureInfo.InvariantCulture, $"{usage.CompletionTokens:N0}") : "未提供";
        double? outMeter = usage is not null && est is { MaxTokens: > 0 }
            ? Math.Clamp((double)usage.CompletionTokens / est.MaxTokens, 0, 1)
            : null;

        var rows = new List<UsageRow>
        {
            new("输入", estIn, null, actIn, inMeter, "ok"),
            new("输出", estOut, estOutSuffix, actOut, outMeter, "accent")
        };

        var cachePart = usage?.CacheHitTokens is { } cacheHit
            ? string.Create(CultureInfo.InvariantCulture, $"绿色是输入里命中服务端缓存的部分（{cacheHit:N0}），蓝色是输出占上限的比例。")
            : "服务没有返回缓存命中数，蓝色是输出占上限的比例。";

        var perCuePart = est is null
            ? ""
            : est.OutputPerCueIsInitial
                ? string.Create(CultureInfo.InvariantCulture, $"输出估算按每条约 {est.OutputPerCue:0} tokens 计算。")
                : string.Create(CultureInfo.InvariantCulture, $"输出估算按之前几批的实际平均值的 1.2 倍计算（每条约 {est.OutputPerCue:0} tokens）。");

        note = cachePart + perCuePart;
        return rows;
    }
}
