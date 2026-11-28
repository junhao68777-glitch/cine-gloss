using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Playback;

public sealed record PlayerSession(string MediaId, string Title, IVideoSource Source, TimeSpan? StartAt)
{
    public bool OpenTranslationPanel { get; init; }
}
