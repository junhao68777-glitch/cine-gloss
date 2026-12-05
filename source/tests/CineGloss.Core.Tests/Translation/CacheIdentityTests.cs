using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class CacheIdentityTests
{
    private const string LegacyCacheKey = "d53d6b91af7caf8fe3d8021f116270137c0079d579a1e16965da80c2ed138ffb";

    [Fact]
    public void Cache_key_without_reference_matches_fixture() =>
        Assert.Equal(LegacyCacheKey, CacheIdentity.CacheKey("abc", "def", ""));

    [Fact]
    public void Reference_fingerprint_changes_cache_key()
    {
        var first = CacheIdentity.CacheKey("abc", "def", "r1");
        var second = CacheIdentity.CacheKey("abc", "def", "r2");

        Assert.NotEqual(first, second);
        Assert.NotEqual(LegacyCacheKey, first);
        Assert.NotEqual(LegacyCacheKey, second);
    }

    private static ModelProfile Profile(
        string url = "https://api.deepseek.com",
        string model = "deepseek-flash",
        int ctx = 1_000_000,
        int maxOut = 393_216,
        string? effort = "low") =>
        new(ChatProvider.DeepSeek, new Uri(url), model, ctx, maxOut, effort);

    [Fact]
    public void Non_fingerprint_settings_keep_key()
    {
        var fp1 = CacheIdentity.Fingerprint(Profile(ctx: 1_000_000, maxOut: 393_216, effort: "low"), 1);
        var fp2 = CacheIdentity.Fingerprint(Profile(ctx: 128_000, maxOut: 8_192, effort: "high"), 1);
        Assert.Equal(fp1, fp2);
        Assert.Equal(CacheIdentity.CacheKey("src1", fp1, ""), CacheIdentity.CacheKey("src1", fp2, ""));
    }

    [Fact]
    public void Model_host_and_versions_change_key()
    {
        var baseFp = CacheIdentity.Fingerprint(Profile(), 1);
        var diffModel = CacheIdentity.Fingerprint(Profile(model: "deepseek-v4-pro"), 1);
        var diffHost = CacheIdentity.Fingerprint(Profile(url: "https://other.example.com"), 1);
        var diffBasicVer = CacheIdentity.Fingerprint(Profile(), 2);

        Assert.NotEqual(baseFp, diffModel);
        Assert.NotEqual(baseFp, diffHost);
        Assert.NotEqual(baseFp, diffBasicVer);
        Assert.NotEqual(CacheIdentity.CacheKey("src1", baseFp, ""), CacheIdentity.CacheKey("src2", baseFp, ""));
    }

    [Fact]
    public void Host_case_is_ignored()
    {
        var fp1 = CacheIdentity.Fingerprint(Profile(url: "https://API.DeepSeek.COM/v1"), 1);
        var fp2 = CacheIdentity.Fingerprint(Profile(url: "https://api.deepseek.com"), 1);
        Assert.Equal(fp1, fp2);
    }
}
