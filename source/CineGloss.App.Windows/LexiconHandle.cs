using CineGloss.Core.Lexicon;

namespace CineGloss.App.Windows;

internal sealed class LexiconHandle(ILexicon? lexicon, IDisposable? store) : IDisposable
{
    public ILexicon? Lexicon { get; } = lexicon;

    public void Dispose() => store?.Dispose();
}
