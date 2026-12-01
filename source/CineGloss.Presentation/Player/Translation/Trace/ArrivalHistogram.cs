using System.Globalization;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class ArrivalHistogram
{
    private const int BaseBucketMs = 250;
    private const int MaxBuckets = 80;

    public static ArrivalChart? For(TraceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var events = record.Response?.Events;
        if (events is null || events.Count == 0)
            return null;

        var sb = new StringBuilder();
        var hits = new List<(long Ms, int Count)>();
        long? firstContentMs = null;
        long lastContentMs = 0;

        foreach (var ev in events)
        {
            var chunk = ExtractDeltaContent(ev.Data);
            if (string.IsNullOrEmpty(chunk))
                continue;

            firstContentMs ??= ev.Ms;
            lastContentMs = ev.Ms;

            var prevLen = sb.Length;
            sb.Append(chunk);
            var added = IdMarkers.CountNew(sb, prevLen);
            if (added > 0)
                hits.Add((ev.Ms, added));
        }

        if (hits.Count == 0 || !firstContentMs.HasValue)
            return null;

        var startMs = firstContentMs.Value;
        var endMs = Math.Max(startMs, lastContentMs);
        var span = endMs - startMs;

        var bucketMs = BaseBucketMs;
        var bucketCount = (int)(span / bucketMs) + 1;
        if (bucketCount > MaxBuckets)
        {
            var mult = (int)Math.Ceiling((double)bucketCount / MaxBuckets);
            bucketMs = BaseBucketMs * mult;
            bucketCount = (int)(span / bucketMs) + 1;
        }

        var buckets = new int[bucketCount];
        foreach (var (ms, count) in hits)
        {
            var idx = (int)Math.Clamp((ms - startMs) / bucketMs, 0, bucketCount - 1);
            buckets[idx] += count;
        }

        var startLabel = FormatSec(startMs);
        var middleLabel = FormatSec((startMs + endMs) / 2.0);
        var endLabel = FormatSec(endMs);
        return new ArrivalChart(buckets, startLabel, middleLabel, endLabel);
    }

    private static string FormatSec(double ms)
    {
        var sec = Math.Round(ms / 1000.0, 1, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{sec:0.0} 秒");
    }

    private static string? ExtractDeltaContent(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            if (!doc.RootElement.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array ||
                choices.GetArrayLength() == 0)
            {
                return null;
            }
            var first = choices[0];
            if (first.ValueKind != JsonValueKind.Object ||
                !first.TryGetProperty("delta", out var delta) ||
                delta.ValueKind != JsonValueKind.Object ||
                !delta.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            return content.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
