namespace CineGloss.Presentation.Player.Subtitles;

public sealed record SubtitleListItem(int CueIndex, string StartText, SubtitleLine Line)
{
    public string? OriginalText => Line.Words is { Count: > 0 } words
        ? string.Concat(words.Select(w => w.Text))
        : null;
}
