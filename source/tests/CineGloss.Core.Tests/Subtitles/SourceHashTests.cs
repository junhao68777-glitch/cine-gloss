using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class SourceHashTests
{
    [Fact]
    public void Matches_known_vector()
    {
        Cue[] cues =
        [
            new(0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "Hello", null),
            new(1, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(4), "World", null),
        ];
        Assert.Equal("05cb9122dd5e99fedf05a44b1afb3acc68409c754dc42ba6db09117379a66e67", SourceHash.Compute(cues));
        Assert.Equal("9a271f2a916b0b6ee6cecb2426f0b3206ef074578be55d9bc94f6f3fe3ab86aa", SourceHash.Compute([]));
    }

    [Fact]
    public void Ignores_times()
    {
        Cue[] a = [new(0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "Hello", null)];
        Cue[] b = [new(0, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), "Hello", null)];
        Assert.Equal(SourceHash.Compute(a), SourceHash.Compute(b));
    }
}
