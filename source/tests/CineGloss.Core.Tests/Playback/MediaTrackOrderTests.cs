using CineGloss.Core.Playback;

namespace CineGloss.Core.Tests.Playback;

public sealed class MediaTrackOrderTests
{
    private static MediaTrack Audio(string id, int? sourceId, string? language, bool isDefault = false) =>
        new(id, MediaTrackKind.Audio, null, language, null, null, null, isDefault, false, false, false)
        {
            SourceId = sourceId
        };

    [Theory]
    [InlineData("2", 2)]
    [InlineData("1/256", 256)]
    [InlineData("0:3", 3)]
    [InlineData("audio:eng", null)]
    [InlineData(null, null)]
    public void Parses_trailing_number(string? id, int? expected) =>
        Assert.Equal(expected, MediaTrackOrder.ParseSourceId(id));

    [Fact]
    public void Main_track_comes_before_compatibility_track()
    {
        // Media3 lists tracks by renderer: AC-3 (1, 3) first, TrueHD (2) last.
        var ordered = MediaTrackOrder.AudioInFileOrder([Audio("0:0", 1, "ru", isDefault: true), Audio("1:0", 3, "en"), Audio("2:0", 2, "en")]);
        Assert.Equal(["0:0", "2:0", "1:0"], ordered.Select(track => track.Id));
        Assert.Equal("2:0", DefaultAudioTrack.Choose(ordered));
    }

    [Fact]
    public void Missing_number_keeps_original_order()
    {
        var tracks = new[] { Audio("0:0", 3, "en"), Audio("1:0", null, "en"), Audio("2:0", 1, "en") };
        Assert.Equal(tracks, MediaTrackOrder.AudioInFileOrder(tracks));
    }
}
