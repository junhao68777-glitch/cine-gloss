namespace CineGloss.Core.Updates;

public sealed record AndroidRelease(string Version, string DownloadUrl);

/// <summary>Picks the Android update out of a release list that also holds the Windows releases.</summary>
public static class AndroidReleaseSelector
{
    private const string TagPrefix = "android-v";
    private const string DownloadPrefix = "https://github.com/junhao68777-glitch/cine-gloss/releases/download/";

    public static AndroidRelease? FindNewer(string currentVersion, IEnumerable<ReleaseInfo> releases)
    {
        if (!ReleaseVersion.TryParse(currentVersion, out var newest))
            return null;

        AndroidRelease? found = null;
        foreach (var release in releases)
        {
            if (release.IsDraft || release.IsPrerelease || !release.Tag.StartsWith(TagPrefix, StringComparison.Ordinal))
                continue;
            var text = release.Tag[TagPrefix.Length..];
            if (!ReleaseVersion.TryParse(text, out var version) || version.IsPrerelease || version.CompareTo(newest) <= 0)
                continue;
            var name = $"CineGloss-android-{text}.apk";
            var asset = release.Assets.FirstOrDefault(candidate => candidate.Name == name &&
                candidate.DownloadUrl.StartsWith(DownloadPrefix, StringComparison.Ordinal));
            if (asset is null)
                continue;
            newest = version;
            found = new AndroidRelease(text, asset.DownloadUrl);
        }
        return found;
    }
}
