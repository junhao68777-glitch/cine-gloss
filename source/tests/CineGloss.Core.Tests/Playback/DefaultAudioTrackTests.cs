using CineGloss.Core.Playback;
using Xunit;

namespace CineGloss.Core.Tests.Playback;

public sealed class DefaultAudioTrackTests
{
    [Fact]
    public void Prefers_first_english_over_default_dub() =>
        Assert.Equal("truehd", DefaultAudioTrack.Choose([
            Audio("dub", "rus", isDefault: true),
            Audio("truehd", "eng"),
            Audio("ac3", "en")
        ]));

    [Fact]
    public void Falls_back_to_default_then_first()
    {
        Assert.Equal("dub", DefaultAudioTrack.Choose([Audio("first", null), Audio("dub", "rus", isDefault: true)]));
        Assert.Equal("first", DefaultAudioTrack.Choose([Audio("first", null), Audio("dub", "rus")]));
        Assert.Null(DefaultAudioTrack.Choose([Audio("video", "eng") with { Kind = MediaTrackKind.Video }]));
        Assert.Null(DefaultAudioTrack.Choose([]));
    }

    [Fact]
    public void Language_match_ignores_case() =>
        Assert.Equal("english", DefaultAudioTrack.Choose([Audio("dub", "rus", true), Audio("english", "ENG")]));

    private static MediaTrack Audio(string id, string? language, bool isDefault = false) =>
        new(id, MediaTrackKind.Audio, null, language, null, null, null, isDefault, false, false, false);
}
