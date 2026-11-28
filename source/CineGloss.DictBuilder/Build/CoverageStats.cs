using CineGloss.Core.Lexicon;

namespace CineGloss.DictBuilder.Build;

internal sealed record CoverageLine(string Set, int Count, double Uk, double Us, double Both);

internal static class CoverageStats
{
    public static IReadOnlyList<CoverageLine> Compute(IReadOnlyList<WordEntry> words) =>
    [
        ComputeSet("basic", words, static w => w.IsBasic),
        ComputeSet("cet6", words, static w => (w.Tags & ExamTags.Cet6) != 0),
        ComputeSet("ky", words, static w => (w.Tags & ExamTags.Ky) != 0),
    ];

    private static CoverageLine ComputeSet(string set, IReadOnlyList<WordEntry> words, Func<WordEntry, bool> match)
    {
        var count = 0;
        var uk = 0;
        var us = 0;
        var both = 0;

        foreach (var w in words)
        {
            if (!match(w))
                continue;
            count++;
            var hasUk = w.PhoneticsUk.Count > 0;
            var hasUs = w.PhoneticsUs.Count > 0;
            if (hasUk) uk++;
            if (hasUs) us++;
            if (hasUk && hasUs) both++;
        }

        if (count == 0)
            return new CoverageLine(set, 0, 0, 0, 0);

        return new CoverageLine(
            set,
            count,
            uk * 100.0 / count,
            us * 100.0 / count,
            both * 100.0 / count);
    }
}
