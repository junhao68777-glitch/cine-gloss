using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;

namespace CineGloss.Core.Tests.Translation.Reference;

public sealed class ReferenceOffsetEstimatorTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(2500)]
    [InlineData(-7000)]
    [InlineData(3000)]
    public void Finds_global_shift(int shiftMs)
    {
        var english = EnglishTrack();
        var shift = TimeSpan.FromMilliseconds(shiftMs);
        var estimate = ReferenceOffsetEstimator.Estimate(english, ReferenceTrack(english).Select(cue => Shift(cue, shift)).ToArray());

        Assert.True(estimate.Usable);
        Assert.InRange((estimate.Offset + shift).TotalMilliseconds, -100, 100);
    }

    [Fact]
    public void Jitter_without_shift_keeps_zero()
    {
        var english = EnglishTrack();
        int[] jitter = [250, -250, 150, -150, 300, -300];
        var reference = ReferenceTrack(english).Select((cue, i) =>
            Shift(cue, TimeSpan.FromMilliseconds(jitter[i % jitter.Length]))).ToArray();
        var estimate = ReferenceOffsetEstimator.Estimate(english, reference);

        Assert.Equal(TimeSpan.Zero, estimate.Offset);
        Assert.True(estimate.Usable);
    }

    [Fact]
    public void Unrelated_timing_is_not_usable()
    {
        var english = EnglishTrack();
        var end = english[^1].End;
        var mirrored = ReferenceTrack(english).Select(cue => cue with { Start = end - cue.End, End = end - cue.Start }).ToArray();

        var estimate = ReferenceOffsetEstimator.Estimate(english, mirrored);
        Assert.False(estimate.Usable, $"Match ratio was {estimate.MatchRatio:P1}.");
    }

    [Fact]
    public void Empty_reference_is_not_usable() =>
        Assert.Equal(new OffsetEstimate(TimeSpan.Zero, 0, false), ReferenceOffsetEstimator.Estimate(EnglishTrack(), []));

    internal static Cue[] EnglishTrack()
    {
        var start = TimeSpan.FromSeconds(10);
        return Enumerable.Range(0, 300).Select(i =>
        {
            start += TimeSpan.FromSeconds(1.6 + (i * 7 % 11) * 0.37);
            var length = TimeSpan.FromSeconds(1.2 + (i * 5 % 7) * 0.25);
            return new Cue(i, start, start + length, $"Line {i}.", null);
        }).ToArray();
    }

    private static IEnumerable<ReferenceCue> ReferenceTrack(IEnumerable<Cue> english) =>
        english.Select(cue => new ReferenceCue(cue.Index, cue.Start, cue.End, $"第 {cue.Index} 句"));

    private static ReferenceCue Shift(ReferenceCue cue, TimeSpan shift) =>
        cue with { Start = cue.Start + shift, End = cue.End + shift };
}
