namespace CineGloss.Core.Translation;

public sealed record Gloss(string Term, string Meaning);

public sealed record CueResult(int CueIndex, string Translation, IReadOnlyList<Gloss> Glosses);

public sealed record GlossaryEntry(string Source, string Target, string? Note);

public sealed record SeriesGlossary(string Background, IReadOnlyList<GlossaryEntry> Entries);

public sealed record TranslationItem(int Id, string Text, IReadOnlyList<string> Unlisted);
