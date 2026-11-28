namespace CineGloss.Core.Lexicon;

public sealed class MemoryLexiconStore : ILexiconStore
{
    private readonly Dictionary<string, WordEntry> _words = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _lemmas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<PhraseEntry>> _phrases = new(StringComparer.Ordinal);

    public void AddWord(WordEntry entry) => _words[entry.Word] = entry;

    public void AddLemma(string form, string lemma) => _lemmas[form] = lemma;

    public void AddPhrase(string key, PhraseEntry phrase)
    {
        if (!_phrases.TryGetValue(key, out var list))
        {
            list = [];
            _phrases[key] = list;
        }
        list.Add(phrase);
        list.Sort((a, b) => string.CompareOrdinal(a.Phrase, b.Phrase));
    }

    public WordEntry? FindWord(string word) => _words.TryGetValue(word, out var entry) ? entry : null;

    public string? FindLemma(string form) => _lemmas.TryGetValue(form, out var lemma) ? lemma : null;

    public IReadOnlyList<PhraseEntry> FindPhrases(string key) =>
        _phrases.TryGetValue(key, out var list) ? list : [];
}
