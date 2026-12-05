using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TokenEstimatorTests
{
    [Fact]
    public void Reference_per_cue_formula() => Assert.Equal(24.75, TokenEstimator.ReferencePerCue(12.5));

    [Fact]
    public void Input_tokens_divides_by_4_ceil_plus_10()
    {
        Assert.Equal(10, TokenEstimator.InputTokens(""));
        Assert.Equal(11, TokenEstimator.InputTokens("a"));
        Assert.Equal(11, TokenEstimator.InputTokens("abcd"));
        Assert.Equal(12, TokenEstimator.InputTokens("abcde"));
    }

    [Fact]
    public void Max_tokens_rounds_up_to_128_and_is_capped()
    {
        var limits = new BatchLimits(40, 150, 10, 1_000_000, 393_216, 4096, 92);
        Assert.Equal(128 * (int)Math.Ceiling((1.5 * 40 * 92 + 256 + 4096) / 128), TokenEstimator.MaxTokens(40, limits));
        Assert.Equal(2000, TokenEstimator.MaxTokens(150, limits with { MaxOutputTokens = 2000 }));
    }

    [Fact]
    public void Output_estimator_adapts_by_profile_fingerprint()
    {
        var est = new OutputEstimator();
        Assert.Equal(TokenEstimator.InitialOutputPerCue, est.PerCue("fp1"));

        est.Record("fp1", 10, new ChatUsage(500, 1000, 200, null, null)); // non-reasoning = 800 -> 80/cue -> *1.2 = 96
        Assert.Equal(96.0, est.PerCue("fp1"), precision: 3);
        Assert.Equal(TokenEstimator.InitialOutputPerCue, est.PerCue("fp2"));
    }
}
