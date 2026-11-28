namespace CineGloss.Core.Lexicon;

public static class WordNormalizer
{
    public static string Normalize(string surface) =>
        surface.Replace('’', '\'').ToLowerInvariant();
}
