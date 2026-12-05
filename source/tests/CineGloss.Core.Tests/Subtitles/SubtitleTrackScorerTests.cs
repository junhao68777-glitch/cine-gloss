using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class SubtitleTrackScorerTests
{
    private static SubtitleTrack Track(string id, string? title, string? lang = "eng", bool forced = false,
        SubtitleFormat format = SubtitleFormat.Srt) => new(id, lang, title, forced, format);

    [Fact]
    public void Picks_full_dialogue_over_forced()
    {
        SubtitleTrack[] tracks = [Track("1", "English (Forced)"), Track("2", "English")];
        var counts = new Dictionary<string, int> { ["1"] = 30, ["2"] = 900 };
        Assert.Equal("2", SubtitleTrackScorer.Choose(tracks, counts));
    }

    [Fact]
    public void Prefers_plain_track_within_ten_percent()
    {
        SubtitleTrack[] tracks = [Track("1", "English"), Track("2", "English SDH")];
        var counts = new Dictionary<string, int> { ["1"] = 900, ["2"] = 950 };
        Assert.Equal("1", SubtitleTrackScorer.Choose(tracks, counts));
    }

    [Fact]
    public void Picks_larger_track_beyond_ten_percent()
    {
        SubtitleTrack[] tracks = [Track("1", "English"), Track("2", "English SDH")];
        var counts = new Dictionary<string, int> { ["1"] = 400, ["2"] = 900 };
        Assert.Equal("2", SubtitleTrackScorer.Choose(tracks, counts));
    }

    [Fact]
    public void Full_title_is_not_plain()
    {
        SubtitleTrack[] tracks =
        [
            Track("mkv:4", "Full"),
            Track("mkv:5", "Styled", format: SubtitleFormat.Ass),
            Track("mkv:6", "Forced", forced: true),
            Track("mkv:7", "Zlib"),
        ];
        var counts = new Dictionary<string, int> { ["mkv:4"] = 20, ["mkv:5"] = 20, ["mkv:6"] = 3, ["mkv:7"] = 20 };
        Assert.Equal("mkv:5", SubtitleTrackScorer.Choose(tracks, counts));
    }

    [Fact]
    public void Excludes_forced_flag_graphic_and_other_languages()
    {
        SubtitleTrack[] tracks =
        [
            Track("1", "Forced", forced: true),
            Track("2", "PGS", format: SubtitleFormat.Graphic),
            Track("3", "Chinese", lang: "chi"),
            Track("4", "English"),
        ];
        var counts = new Dictionary<string, int> { ["1"] = 900, ["3"] = 900, ["4"] = 100 };
        Assert.Equal("4", SubtitleTrackScorer.Choose(tracks, counts));
    }

    [Fact]
    public void Unknown_counts_use_titles_then_order()
    {
        SubtitleTrack[] tracks = [Track("1", "English SDH"), Track("2", "English"), Track("3", "Commentary")];
        Assert.Equal("2", SubtitleTrackScorer.Choose(tracks, null));
    }

    [Fact]
    public void Ignores_tracks_without_cues_when_counts_known()
    {
        SubtitleTrack[] tracks = [Track("1", "English"), Track("2", "Other")];
        var counts = new Dictionary<string, int> { ["1"] = 0, ["2"] = 50 };
        Assert.Equal("2", SubtitleTrackScorer.Choose(tracks, counts));
    }

    [Fact]
    public void Returns_null_without_candidates()
    {
        SubtitleTrack[] tracks = [Track("1", "Chinese", lang: "chi")];
        Assert.Null(SubtitleTrackScorer.Choose(tracks, new Dictionary<string, int> { ["1"] = 100 }));
    }

    [Fact]
    public void Choose_skips_unlabeled_track_that_is_chinese_by_content()
    {
        SubtitleTrack[] tracks = [Track("1", "English"), Track("2", null, lang: null)];
        var counts = new Dictionary<string, int> { ["1"] = 100, ["2"] = 150 };
        var stats = new Dictionary<string, CueContentStats> { ["2"] = new(150, 150, 150, 0, 0, 0, 1) };

        Assert.Equal("2", SubtitleTrackScorer.Choose(tracks, counts));
        Assert.Equal("1", SubtitleTrackScorer.Choose(tracks, counts, stats));
    }
}
