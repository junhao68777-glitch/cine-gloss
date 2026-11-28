using System.Text;
using CineGloss.Core.Lexicon;

namespace CineGloss.DictBuilder.Build;

internal static class PhoneticSample
{
    public const int Seed = 20261128;

    public static void Write(string path, IReadOnlyList<WordEntry> words, int count)
    {
        var pool = words
            .Where(static w => ((w.Tags & (ExamTags.Cet6 | ExamTags.Ky)) != 0) &&
                               w.PhoneticsUk.Count > 0 && w.PhoneticsUs.Count > 0)
            .OrderBy(static w => w.Word, StringComparer.Ordinal)
            .ToList();

        var rng = new Random(Seed);
        var take = Math.Min(count, pool.Count);
        for (var i = 0; i < take; i++)
        {
            var j = rng.Next(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        var selected = pool.Take(take).OrderBy(static w => w.Word, StringComparer.Ordinal);

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
        foreach (var w in selected)
        {
            var uk = string.Join("、", w.PhoneticsUk);
            var us = string.Join("、", w.PhoneticsUs);
            writer.WriteLine($"{w.Word}\t{uk}\t{us}");
        }
    }
}
