using CineGloss.Core.Lexicon;

namespace CineGloss.DictBuilder.Build;

internal sealed record DictData(
    IReadOnlyList<WordEntry> Words,
    IReadOnlyDictionary<string, string> Lemmas,
    IReadOnlyList<(string Key, PhraseEntry Phrase)> Phrases);
