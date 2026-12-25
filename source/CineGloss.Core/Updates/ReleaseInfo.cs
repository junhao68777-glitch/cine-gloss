namespace CineGloss.Core.Updates;

public sealed record ReleaseAsset(string Name, string DownloadUrl);

public sealed record ReleaseInfo(string Tag, bool IsDraft, bool IsPrerelease, IReadOnlyList<ReleaseAsset> Assets);
