namespace CineGloss.DictBuilder.Phonetics;

internal readonly record struct Phone(string Symbol, bool IsVowel, int Stress);
