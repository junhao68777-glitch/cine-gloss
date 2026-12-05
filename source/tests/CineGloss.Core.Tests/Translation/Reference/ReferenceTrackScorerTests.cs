using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;

namespace CineGloss.Core.Tests.Translation.Reference;

public sealed class ReferenceTrackScorerTests
{
    [Fact]
    public void Candidates_take_chinese_labels_and_chinese_content()
    {
        SubtitleTrack[] tracks =
        [
            Track("mkv:2", "eng"),
            Track("mkv:3", " CHI ", "Simplified"),
            Track("mkv:4", "chi", "Forced"),
            Track("mkv:5", "chi") with { Format = SubtitleFormat.Graphic },
            Track("file:a.zh.srt") with { IsExternal = true },
            Track("file:a.srt") with { IsExternal = true },
        ];
        var stats = new Dictionary<string, CueContentStats>
        {
            ["file:a.zh.srt"] = new(100, 100, 100, 0, 0, 0, 0),
            ["file:a.srt"] = new(100, 100, 0, 100, 0, 0, 0),
        };

        Assert.Equal(["mkv:3", "file:a.zh.srt"],
            ReferenceTrackScorer.Candidates(tracks, "mkv:2", stats).Select(candidate => candidate.Track.Id));
    }

    [Fact]
    public void Unlabeled_track_needs_thirty_percent_chinese_lines()
    {
        SubtitleTrack[] tracks = [Track("29"), Track("30")];
        var stats = new Dictionary<string, CueContentStats>
        {
            ["29"] = new(100, 100, 29, 71, 0, 0, 0),
            ["30"] = new(100, 100, 30, 70, 0, 0, 0),
        };

        Assert.Equal("30", Assert.Single(ReferenceTrackScorer.Candidates(tracks, "eng", stats)).Track.Id);
    }

    [Fact]
    public void Classify_uses_title_then_content()
    {
        var simplifiedStats = new CueContentStats(100, 100, 100, 0, 0, 30, 20);
        var traditionalStats = simplifiedStats with { TraditionalChars = 31 };
        var bilingualStats = traditionalStats with { MixedCues = 61 };

        Assert.Equal(ReferenceKind.Bilingual, ReferenceTrackScorer.Classify(Track("1", "chi", "中英双语"), null));
        Assert.Equal(ReferenceKind.Traditional, ReferenceTrackScorer.Classify(Track("2", "chi", "繁體中文 CHT"), null));
        Assert.Equal(ReferenceKind.Simplified, ReferenceTrackScorer.Classify(Track("3", "chi", "chs"), traditionalStats));
        Assert.Equal(ReferenceKind.Bilingual, ReferenceTrackScorer.Classify(
            Track("4", title: "Traditional.chs&eng.ass") with { IsExternal = true, ExternalSuffix = ".chs&eng.ass" }, null));
        Assert.Equal(ReferenceKind.Bilingual, ReferenceTrackScorer.Classify(Track("5"), bilingualStats));
        Assert.Equal(ReferenceKind.Traditional, ReferenceTrackScorer.Classify(Track("6"), traditionalStats));
        Assert.Equal(ReferenceKind.Simplified, ReferenceTrackScorer.Classify(Track("7"), simplifiedStats));
    }

    [Fact]
    public void AutoSelect_prefers_simplified_then_bilingual_then_traditional()
    {
        var traditional = Candidate("繁体中文", ReferenceKind.Traditional, 810);
        var bilingual = Candidate("中英双语", ReferenceKind.Bilingual, 800);
        var simplified = Candidate("简体中文", ReferenceKind.Simplified, 1200);

        Assert.Same(simplified, ReferenceTrackScorer.AutoSelect([traditional, bilingual, simplified], 810));
        Assert.Same(bilingual, ReferenceTrackScorer.AutoSelect([traditional, bilingual], 810));
    }

    [Fact]
    public void AutoSelect_puts_effect_tracks_last_and_prefers_close_count()
    {
        var effect = Candidate("简体中文 特效", ReferenceKind.Simplified, 805);
        var far = Candidate("简体中文", ReferenceKind.Simplified, 1402);
        var close = Candidate("简体", ReferenceKind.Simplified, 790);

        Assert.Same(far, ReferenceTrackScorer.AutoSelect([effect, far], 810));
        Assert.Same(close, ReferenceTrackScorer.AutoSelect([far, close], 810));
    }

    [Fact]
    public void AutoSelect_skips_unread_tracks()
    {
        var unread = Candidate("简体", ReferenceKind.Simplified, null);
        var traditional = Candidate("繁体", ReferenceKind.Traditional, 810);

        Assert.Same(traditional, ReferenceTrackScorer.AutoSelect([unread, traditional], 810));
        Assert.Same(unread, ReferenceTrackScorer.AutoSelect([unread, traditional with { CueCount = null }], 810));
    }

    private static SubtitleTrack Track(string id, string? language = null, string? title = null) =>
        new(id, language, title, false, SubtitleFormat.Srt);

    private static ReferenceCandidate Candidate(string title, ReferenceKind kind, int? count) =>
        new(Track(title, "chi", title), kind, count);
}
