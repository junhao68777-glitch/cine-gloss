using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Lexicon;

public interface ILexicon
{
    LookupResult? Lookup(string surfaceWord);
    SentenceAnalysis Analyze(IReadOnlyList<TextSegment> segments);
    bool IsBasicWord(string lemma);
}
