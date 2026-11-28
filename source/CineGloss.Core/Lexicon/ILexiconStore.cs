namespace CineGloss.Core.Lexicon;

public interface ILexiconStore
{
    WordEntry? FindWord(string word);
    string? FindLemma(string form);
    IReadOnlyList<PhraseEntry> FindPhrases(string key);
}
