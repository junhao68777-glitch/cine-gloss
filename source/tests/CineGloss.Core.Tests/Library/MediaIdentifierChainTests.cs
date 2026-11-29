using CineGloss.Core.Library;
using Xunit;

namespace CineGloss.Core.Tests.Library;

public sealed class MediaIdentifierChainTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Chain_returns_first_non_null_result()
    {
        var expected = new MediaIdentification(MediaKind.Tv, "Show", null, 1, 2, "tv:show");
        var chain = new MediaIdentifierChain([
            new FakeIdentifier(1, null),
            new FakeIdentifier(1, expected),
            new FakeIdentifier(1, new MediaIdentification(MediaKind.Movie, "Other", 2020, null, null, "movie:other 2020"))
        ]);

        var result = await chain.IdentifyAsync(new MediaFileInfo(@"D:\TV\Show.S01E02.mkv", 100, Timestamp), CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Chain_version_is_sum_of_identifier_versions()
    {
        var chain = new MediaIdentifierChain([
            new FakeIdentifier(1, null),
            new FakeIdentifier(2, null)
        ]);

        Assert.Equal(3, chain.Version);
    }

    [Fact]
    public async Task FileName_identifier_matches_static_rules()
    {
        var identifier = new FileNameMediaIdentifier();
        Assert.Equal(FileNameIdentifier.Version, identifier.Version);

        string[] paths =
        [
            @"D:\TV\Show.Name.S01E02.mkv",
            @"D:\Movies\Some.Movie.2019.1080p.mkv"
        ];

        foreach (var path in paths)
        {
            var actual = await identifier.IdentifyAsync(new MediaFileInfo(path, 123, Timestamp), CancellationToken.None);
            Assert.Equal(FileNameIdentifier.Identify(path), actual);
        }
    }

    private sealed class FakeIdentifier(int version, MediaIdentification? result) : IMediaIdentifier
    {
        public int Version => version;

        public ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct) =>
            ValueTask.FromResult(result);
    }
}
