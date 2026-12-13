namespace CineGloss.Presentation.Recent;

public sealed record RecentItem(
    string MediaId,
    string Path,
    string Title,
    string Detail,
    double Progress,
    bool IsSourceMissing,
    string TranslationText = "未翻译",
    string? ImagePath = null)
{
    public string? ServerName { get; init; }
    public bool IsOffline { get; init; }
}
