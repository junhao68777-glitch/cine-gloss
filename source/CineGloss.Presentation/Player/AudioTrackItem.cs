namespace CineGloss.Presentation.Player;

public sealed record AudioTrackItem(string Id, string Label, bool IsSelected)
{
    public string Name { get; init; } = Label;
    public string Detail { get; init; } = string.Empty;
}
