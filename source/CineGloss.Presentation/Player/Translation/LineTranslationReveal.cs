using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;

namespace CineGloss.Presentation.Player.Translation;

public sealed class LineTranslationReveal(ISettingsStore settings)
{
    public const string AlreadyShowingHint = "当前模式已显示译文";

    public int? RevealedCue { get; private set; }

    public string? Toggle(SubtitleDisplayMode mode, int? currentCue)
    {
        if (mode != SubtitleDisplayMode.Original)
            return AlreadyShowingHint;
        if (currentCue is not { } cue)
            return null;
        RevealedCue = RevealedCue == cue ? null : cue;
        return null;
    }

    public void OnManualPause(SubtitleDisplayMode mode, int? currentCue)
    {
        if (mode == SubtitleDisplayMode.Original &&
            settings.Current.Subtitle.ShowTranslationOnManualPause &&
            currentCue is { } cue)
        {
            RevealedCue = cue;
        }
    }

    public void OnCurrentCueChanged(int? currentCue, bool isPaused)
    {
        if (isPaused)
            return;
        if (RevealedCue != currentCue)
            RevealedCue = null;
    }
}
