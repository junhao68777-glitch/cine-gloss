using CineGloss.Core.Updates;

namespace CineGloss.Core.Tests.Updates;

public sealed class AndroidReleaseSelectorTests
{
    private const string Downloads = "https://github.com/junhao68777-glitch/cine-gloss/releases/download/";

    [Fact]
    public void Picks_highest_version()
    {
        var found = AndroidReleaseSelector.FindNewer("1.0.0", [Android("1.2.0"), Android("1.10.0"), Android("1.9.0")]);

        Assert.Equal(new AndroidRelease("1.10.0", Downloads + "android-v1.10.0/CineGloss-android-1.10.0.apk"), found);
    }

    [Fact]
    public void Ignores_other_releases()
    {
        ReleaseInfo[] releases =
        [
            Release("v9.0.0", "9.0.0"),
            Release("android-v2.0.0-test.1", "2.0.0-test.1"),
            Android("2.0.0") with { IsPrerelease = true },
            Android("2.0.0") with { IsDraft = true },
            Release("android-v2.0.0", "1.9.0"),
            new("android-native-source-r1", IsDraft: false, IsPrerelease: false, [])
        ];

        Assert.Null(AndroidReleaseSelector.FindNewer("1.0.0", releases));
    }

    [Theory]
    [InlineData("https://example.com/CineGloss-android-2.0.0.apk")]
    [InlineData("http://github.com/junhao68777-glitch/cine-gloss/releases/download/android-v2.0.0/CineGloss-android-2.0.0.apk")]
    [InlineData("https://github.com/someone/cine-gloss/releases/download/android-v2.0.0/CineGloss-android-2.0.0.apk")]
    public void Rejects_foreign_download_url(string url)
    {
        var release = Android("2.0.0") with { Assets = [new("CineGloss-android-2.0.0.apk", url)] };

        Assert.Null(AndroidReleaseSelector.FindNewer("1.0.0", [release]));
    }

    [Fact]
    public void Development_build_is_older_than_release()
    {
        Assert.Equal("1.0.1", AndroidReleaseSelector.FindNewer("1.0.1-dev.1", [Android("1.0.1")])?.Version);
        Assert.Null(AndroidReleaseSelector.FindNewer("1.0.1-dev.1", [Android("1.0.0")]));
    }

    private static ReleaseInfo Android(string version) => Release($"android-v{version}", version);

    private static ReleaseInfo Release(string tag, string assetVersion) =>
        new(tag, IsDraft: false, IsPrerelease: false,
            [new($"CineGloss-android-{assetVersion}.apk", $"{Downloads}{tag}/CineGloss-android-{assetVersion}.apk")]);
}
