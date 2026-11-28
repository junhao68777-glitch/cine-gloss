using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class CueTimeAlignerTests
{
    private static readonly Cue[] SampleCues =
    [
        new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "First line", null),
        new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "Second line", null),
        new(2, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(9), "Third line", null),
        new(3, TimeSpan.FromSeconds(9.5), TimeSpan.FromSeconds(11.5), "Fourth line", null),
    ];

    [Fact]
    public void Decides_after_three_distinct_cues()
    {
        var aligner = new CueTimeAligner(SampleCues);
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(2.2), "First line"));
        Assert.Null(aligner.Offset);
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(4.7), "Second line"));
        Assert.Null(aligner.Offset);
        Assert.True(aligner.Observe(TimeSpan.FromSeconds(7.2), "Third line"));
        Assert.Equal(TimeSpan.FromMilliseconds(200), aligner.Offset);
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(9.7), "Fourth line"));
    }

    [Fact]
    public void Same_cue_counts_once()
    {
        var aligner = new CueTimeAligner(SampleCues);
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(2.2), "First line"));
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(2.2), "First line"));
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(2.2), "First line"));
        Assert.Null(aligner.Offset);
    }

    [Fact]
    public void Ignores_unmatched_or_far_text()
    {
        var aligner = new CueTimeAligner(SampleCues);
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(2.2), "Unknown text"));
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(20), "First line"));
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(2.2), "First line"));
        Assert.False(aligner.Observe(TimeSpan.FromSeconds(4.7), "Second line"));
        Assert.Null(aligner.Offset);
    }

    [Fact]
    public void Shift_moves_start_and_end()
    {
        var shifted = CueTimeAligner.Shift(SampleCues, TimeSpan.FromMilliseconds(-300));
        Assert.Equal(TimeSpan.FromMilliseconds(1700), shifted[0].Start);
        Assert.Equal(TimeSpan.FromMilliseconds(3700), shifted[0].End);
        Assert.Equal(0, shifted[0].Index);
        Assert.Equal("First line", shifted[0].Text);
    }
}
