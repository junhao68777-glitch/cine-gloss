using System.Globalization;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Queue;

namespace CineGloss.Presentation.Player.Translation;

public sealed record BatchDetail(string Label, string Value);

public sealed record TraceLink(string Text, IReadOnlyList<long> AttemptIds);

public static class BatchRowDetails
{
    public static IReadOnlyList<BatchDetail> For(BatchSnapshot row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Kind == TranslationRowKind.Cached || row.State == BatchState.Waiting || row.Usage.Count == 0)
            return [];

        var totalSeconds = row.Usage.Sum(u => u.Elapsed.TotalSeconds);
        var elapsedText = FormattableString.Invariant($"{totalSeconds:0.0} 秒");
        if (row.Usage.Count > 1)
            elapsedText = FormattableString.Invariant($"{elapsedText}（重试过，含 {row.Usage.Count} 次尝试）");

        string tokensText;
        var hasUsage = false;
        long inSum = 0;
        long outSum = 0;
        long hitSum = 0;
        var hasCacheHit = false;
        foreach (var u in row.Usage)
        {
            if (u.Usage is not { } usage)
                continue;
            hasUsage = true;
            inSum += usage.PromptTokens;
            outSum += usage.CompletionTokens;
            if (usage.CacheHitTokens is { } hit)
            {
                hasCacheHit = true;
                hitSum += hit;
            }
        }

        if (!hasUsage)
        {
            tokensText = "服务没有返回用量";
        }
        else if (hasCacheHit && inSum > 0)
        {
            var pct = (int)Math.Round(hitSum * 100.0 / inSum, MidpointRounding.AwayFromZero);
            tokensText = string.Create(
                CultureInfo.InvariantCulture,
                $"输入 {inSum:N0}（缓存命中 {pct}%）· 输出 {outSum:N0}");
        }
        else
        {
            tokensText = string.Create(
                CultureInfo.InvariantCulture,
                $"输入 {inSum:N0} · 输出 {outSum:N0}");
        }

        var repairs = row.Usage.Count(u => u.IsRepair);
        var attemptsText = repairs > 0
            ? FormattableString.Invariant($"{row.Usage.Count} 次，其中修补 {repairs} 次")
            : FormattableString.Invariant($"{row.Usage.Count} 次");

        return
        [
            new BatchDetail("耗时", elapsedText),
            new BatchDetail("tokens", tokensText),
            new BatchDetail("尝试次数", attemptsText)
        ];
    }
}
