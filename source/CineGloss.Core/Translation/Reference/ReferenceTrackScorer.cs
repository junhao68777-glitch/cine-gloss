using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Reference;

public static class ReferenceTrackScorer
{
    private static readonly string[] BilingualKeywords = ["双语", "雙語", "中英", "简英", "簡英", "繁英", "chs&eng", "cht&eng", "bilingual"];
    private static readonly string[] TraditionalKeywords = ["繁", "cht", "traditional", "big5", "zh-hant", "zh-tw", "zh-hk"];
    private static readonly string[] SimplifiedKeywords = ["简", "簡", "chs", "simplified", "gb", "zh-hans", "zh-cn"];
    private static readonly string[] EffectKeywords = ["特效", "effect", "forced", "sign", "歌词", "歌詞"];

    public static IReadOnlyList<ReferenceCandidate> Candidates(IReadOnlyList<SubtitleTrack> tracks,
        string translationTrackId, IReadOnlyDictionary<string, CueContentStats>? stats)
    {
        var result = new List<ReferenceCandidate>();
        foreach (var track in tracks)
        {
            if (track.Format == SubtitleFormat.Graphic || track.Id == translationTrackId || SubtitleTrackScorer.LooksForced(track))
                continue;

            var content = stats?.GetValueOrDefault(track.Id);
            if (SubtitleLanguage.IsChinese(track.Language) ||
                (SubtitleLanguage.IsUnknown(track.Language) && content?.LooksChinese == true))
                result.Add(new ReferenceCandidate(track, Classify(track, content), content?.CueCount));
        }

        return result;
    }

    public static ReferenceKind Classify(SubtitleTrack track, CueContentStats? stats)
    {
        var title = KeywordText(track);
        if (HasKeyword(title, BilingualKeywords))
            return ReferenceKind.Bilingual;
        if (HasKeyword(title, TraditionalKeywords))
            return ReferenceKind.Traditional;
        if (HasKeyword(title, SimplifiedKeywords) || stats is null)
            return ReferenceKind.Simplified;
        if (5L * stats.MixedCues > 3L * stats.CueCount)
            return ReferenceKind.Bilingual;
        return 2L * stats.TraditionalChars > 3L * stats.SimplifiedChars
            ? ReferenceKind.Traditional
            : ReferenceKind.Simplified;
    }

    public static ReferenceCandidate? AutoSelect(IReadOnlyList<ReferenceCandidate> candidates, int englishCueCount) =>
        candidates.Where(candidate => candidate.CueCount is not null)
            .OrderBy(candidate => candidate.Kind switch
            {
                ReferenceKind.Simplified => 0,
                ReferenceKind.Bilingual => 1,
                _ => 2,
            })
            .ThenBy(candidate => HasKeyword(KeywordText(candidate.Track), EffectKeywords))
            .ThenBy(candidate => Math.Abs((long)candidate.CueCount.GetValueOrDefault() - englishCueCount))
            .FirstOrDefault() ?? candidates.FirstOrDefault();

    private static string KeywordText(SubtitleTrack track) => track.IsExternal ? track.ExternalSuffix : track.Title ?? "";

    private static bool HasKeyword(string text, string[] keywords) =>
        keywords.Any(keyword => text.Contains(keyword, StringComparison.OrdinalIgnoreCase));
}
