using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Player.Subtitles;

public sealed record SubtitleTrackItem(
    string Id, string Label, bool IsSelected, bool IsEnabled, bool IsAss,
    string? Badge, TrackBadgeKind BadgeKind, bool IsDisplayOnly = false)
{
    public string Name { get; init; } = Label;
    public string Detail { get; init; } = string.Empty;
    public bool IsAuto { get; init; }
}
