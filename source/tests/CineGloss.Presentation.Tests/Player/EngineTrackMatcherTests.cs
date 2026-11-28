using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Subtitles;

namespace CineGloss.Presentation.Tests.Player;

public sealed class EngineTrackMatcherTests
{
    [Fact]
    public void Matches_embedded_and_external_tracks()
    {
        MediaTrack[] engineTracks =
        [
            new("1", MediaTrackKind.Subtitle, "Full", "en", "subrip", null, null, false, false, false, false) { SourceId = 4 },
            new("2", MediaTrackKind.Subtitle, "clip.srt", null, "subrip", null, null, false, false, true, false) { ExternalFileName = @"E:\v\clip.srt" },
        ];

        var embedded = new SubtitleTrack("mkv:4", "en", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4 };
        var external = new SubtitleTrack("file:clip.srt", null, "clip.srt", false, SubtitleFormat.Srt)
        {
            IsExternal = true,
            ExternalPath = @"e:\v\CLIP.SRT"
        };
        var missing = new SubtitleTrack("mkv:9", "en", null, false, SubtitleFormat.Srt) { ContainerTrackNumber = 9 };

        Assert.Equal("1", EngineTrackMatcher.Find(embedded, engineTracks));
        Assert.Equal("2", EngineTrackMatcher.Find(external, engineTracks));
        Assert.Null(EngineTrackMatcher.Find(missing, engineTracks));
    }
}
