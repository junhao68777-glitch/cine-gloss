using CineGloss.Core.Lexicon;
using CineGloss.DictBuilder.Build;

namespace CineGloss.DictBuilder.Tests.Build;

public sealed class CoverageStatsTests
{
    [Fact]
    public void Counts_sets()
    {
        IReadOnlyList<WordEntry> words =
        [
            new("a", "a", ["ə"], ["ə"], ["art. 一个"], ExamTags.Zk, null),
            new("b", "b", ["biː"], [], ["n. 乙"], ExamTags.Cet6, null),
            new("c", "c", [], [], ["n. 丙"], ExamTags.Ky, null),
        ];

        var stats = CoverageStats.Compute(words);
        Assert.Equal(3, stats.Count);

        Assert.Equal("basic", stats[0].Set);
        Assert.Equal(1, stats[0].Count);
        Assert.Equal(100.0, stats[0].Uk);
        Assert.Equal(100.0, stats[0].Us);
        Assert.Equal(100.0, stats[0].Both);

        Assert.Equal("cet6", stats[1].Set);
        Assert.Equal(1, stats[1].Count);
        Assert.Equal(100.0, stats[1].Uk);
        Assert.Equal(0.0, stats[1].Us);
        Assert.Equal(0.0, stats[1].Both);

        Assert.Equal("ky", stats[2].Set);
        Assert.Equal(1, stats[2].Count);
        Assert.Equal(0.0, stats[2].Uk);
        Assert.Equal(0.0, stats[2].Us);
        Assert.Equal(0.0, stats[2].Both);
    }
}
