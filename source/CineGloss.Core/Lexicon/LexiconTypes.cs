namespace CineGloss.Core.Lexicon;

public static class LexiconSchema
{
    public const int Version = 1;
}

[Flags]
public enum ExamTags
{
    None = 0,
    Zk = 1,
    Gk = 2,
    Cet4 = 4,
    Cet6 = 8,
    Ky = 16,
}

public sealed record WordEntry(
    string Word,
    string Headword,
    IReadOnlyList<string> PhoneticsUk,
    IReadOnlyList<string> PhoneticsUs,
    IReadOnlyList<string> Senses,
    ExamTags Tags,
    string? Lemma)
{
    public bool IsBasic => (Tags & (ExamTags.Zk | ExamTags.Gk)) != 0;
}

public sealed record PhraseEntry(string Phrase, IReadOnlyList<string> Senses);

public sealed record LookupResult(
    WordEntry Entry,
    string Surface,
    string? InflectedFrom,
    IReadOnlyList<string> OwnSenses);

public sealed record LexicalUnit(int FirstWord, int LastWord, string Text, string Key, LookupResult? Lookup);

public sealed record PhraseMatch(int FirstUnit, int LastUnit, PhraseEntry Phrase);

public sealed record SentenceAnalysis(IReadOnlyList<LexicalUnit> Units, IReadOnlyList<PhraseMatch> Phrases)
{
    public static SentenceAnalysis Empty { get; } = new([], []);

    public int? UnitIndexOfWord(int wordIndex)
    {
        for (var i = 0; i < Units.Count; i++)
        {
            var unit = Units[i];
            if (wordIndex >= unit.FirstWord && wordIndex <= unit.LastWord)
                return i;
        }
        return null;
    }

    public PhraseMatch? PhraseOf(int unitIndex)
    {
        PhraseMatch? best = null;
        var bestLength = -1;
        foreach (var match in Phrases)
        {
            if (unitIndex < match.FirstUnit || unitIndex > match.LastUnit)
                continue;
            var length = match.LastUnit - match.FirstUnit + 1;
            if (best is null || length > bestLength || (length == bestLength && match.FirstUnit < best.FirstUnit))
            {
                best = match;
                bestLength = length;
            }
        }
        return best;
    }
}

public enum ExamMark { None, Cet6, Kaoyan }

public enum ExamLabel { Kaoyan, Cet6, Beyond }
