namespace CineGloss.Presentation.Recent;

public sealed record RecentItem(string MediaId, string Path, string Title, string Detail, double Progress, bool IsSourceMissing);
