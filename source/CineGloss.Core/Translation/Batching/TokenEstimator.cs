using CineGloss.Core.Translation.Chat;

namespace CineGloss.Core.Translation.Batching;

public sealed record BatchLimits(
    int FirstBatchSize,
    int BatchSize,
    int ContextCues,
    int ContextTokens,
    int MaxOutputTokens,
    int ThinkingReserve,
    double OutputPerCue)
{
    public double ReferencePerCue { get; init; }
}

public static class TokenEstimator
{
    public const double InitialOutputPerCue = 40;

    public static double ReferencePerCue(double charsPerCue) => charsPerCue * 0.7 + 16;

    public static int InputTokens(string text)
    {
        var len = text?.Length ?? 0;
        return (len + 3) / 4 + 10;
    }

    public static int MaxTokens(int cueCount, BatchLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        var raw = 1.5 * Math.Max(1, cueCount) * limits.OutputPerCue + 256 + limits.ThinkingReserve;
        var rounded = 128 * (int)Math.Ceiling(raw / 128.0);
        return Math.Clamp(rounded, 1, limits.MaxOutputTokens);
    }
}

public sealed class OutputEstimator
{
    private readonly object gate = new();
    private readonly Dictionary<string, (long NonReasoningTokens, long CueCount)> samples = new(StringComparer.Ordinal);

    public double PerCue(string profileFingerprint)
    {
        lock (gate)
        {
            if (samples.TryGetValue(profileFingerprint, out var sample) && sample.CueCount > 0)
            {
                var avg = (double)sample.NonReasoningTokens / sample.CueCount;
                return Math.Max(1.0, avg * 1.2);
            }
            return TokenEstimator.InitialOutputPerCue;
        }
    }

    public void Record(string profileFingerprint, int cueCount, ChatUsage usage)
    {
        if (cueCount <= 0 || usage is null)
            return;
        var nonReasoning = usage.ReasoningTokens.HasValue
            ? Math.Max(0, usage.CompletionTokens - usage.ReasoningTokens.Value)
            : Math.Max(0, usage.CompletionTokens);
        if (nonReasoning <= 0)
            return;

        lock (gate)
        {
            samples.TryGetValue(profileFingerprint, out var current);
            samples[profileFingerprint] = (current.NonReasoningTokens + nonReasoning, current.CueCount + cueCount);
        }
    }
}
