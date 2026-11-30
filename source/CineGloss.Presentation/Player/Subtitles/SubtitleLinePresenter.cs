using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;

namespace CineGloss.Presentation.Player.Subtitles;

public sealed record SubtitleLine(
    int CueIndex,
    IReadOnlyList<TextSegment>? Words,
    string? Translation,
    bool TranslationUsesOriginalSize,
    string? StatusText,
    bool ShowFallbackTag,
    bool TranslationBlurred = false);

public static class SubtitleLinePresenter
{
    public static SubtitleLine Present(
        Cue cue,
        SubtitleDisplayMode mode,
        string? translation,
        bool isTranslating,
        bool revealed = false,
        OriginalModeTranslation originalModeTranslation = OriginalModeTranslation.OnDemand)
    {
        if (!string.IsNullOrEmpty(translation))
            translation = CueText.JoinDisplayLines(translation);
        var hasTranslation = !string.IsNullOrEmpty(translation);
        var blur = originalModeTranslation == OriginalModeTranslation.Blur;
        return mode switch
        {
            SubtitleDisplayMode.Original when blur && !revealed && hasTranslation =>
                new SubtitleLine(cue.Index, WordsOf(cue), translation, false, null, false, TranslationBlurred: true),
            SubtitleDisplayMode.Original when revealed && hasTranslation =>
                new SubtitleLine(cue.Index, WordsOf(cue), translation, false, null, false),
            SubtitleDisplayMode.Original when revealed =>
                new SubtitleLine(cue.Index, WordsOf(cue), null, false, isTranslating ? "翻译中…" : "未翻译", false),
            SubtitleDisplayMode.Original =>
                new SubtitleLine(cue.Index, WordsOf(cue), null, false, null, false),
            SubtitleDisplayMode.Bilingual when hasTranslation =>
                new SubtitleLine(cue.Index, WordsOf(cue), translation, false, null, false),
            SubtitleDisplayMode.Bilingual =>
                new SubtitleLine(cue.Index, WordsOf(cue), null, false, isTranslating ? "翻译中…" : "未翻译", false),
            SubtitleDisplayMode.Translation when hasTranslation =>
                new SubtitleLine(cue.Index, null, translation, true, null, false),
            SubtitleDisplayMode.Translation =>
                new SubtitleLine(cue.Index, WordsOf(cue), null, false, null, true),
            _ => new SubtitleLine(cue.Index, WordsOf(cue), null, false, null, false)
        };
    }

    private static IReadOnlyList<TextSegment> WordsOf(Cue cue) => CueText.Segment(CueText.JoinDisplayLines(CueText.ForDisplay(cue.Text)));
}
