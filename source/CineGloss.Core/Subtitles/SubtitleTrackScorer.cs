using System.Text.RegularExpressions;

namespace CineGloss.Core.Subtitles;

public static partial class SubtitleTrackScorer
{
    [GeneratedRegex(@"\b(?:SDH|Full)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NonPlainTitle();

    public static bool LooksForced(SubtitleTrack track) =>
        track.IsForced || (track.Title?.Contains("forced", StringComparison.OrdinalIgnoreCase) ?? false);

    public static bool IsDisplayOnlyCandidate(SubtitleTrack track, CueContentStats? stats) =>
        track.Format != SubtitleFormat.Graphic &&
        (SubtitleLanguage.IsChinese(track.Language) ||
            (SubtitleLanguage.IsUnknown(track.Language) && stats?.LooksChinese == true));

    public static string? ChooseDisplayOnly(IReadOnlyList<SubtitleTrack> tracks, IReadOnlyDictionary<string, int> cueCounts,
        IReadOnlyDictionary<string, CueContentStats>? stats)
    {
        string? bestTrackId = null;
        var bestCount = 0;
        foreach (var track in tracks)
        {
            var count = cueCounts.GetValueOrDefault(track.Id);
            if (count <= bestCount || LooksForced(track) || !IsDisplayOnlyCandidate(track, stats?.GetValueOrDefault(track.Id)))
                continue;
            bestTrackId = track.Id;
            bestCount = count;
        }
        return bestTrackId;
    }

    public static string? Choose(IReadOnlyList<SubtitleTrack> tracks, IReadOnlyDictionary<string, int>? cueCounts,
        IReadOnlyDictionary<string, CueContentStats>? stats = null)
    {
        var candidates = new List<(SubtitleTrack Track, int Order, int Count)>();
        for (var i = 0; i < tracks.Count; i++)
        {
            var track = tracks[i];
            if (track.Format == SubtitleFormat.Graphic || !SubtitleLanguage.IsEnglishOrUnknown(track.Language) || LooksForced(track))
                continue;
            if (SubtitleLanguage.IsUnknown(track.Language) && stats?.GetValueOrDefault(track.Id)?.LooksChinese == true)
                continue;
            if (cueCounts is not null)
            {
                if (!cueCounts.TryGetValue(track.Id, out var count) || count <= 0)
                    continue;
                candidates.Add((track, i, count));
            }
            else
            {
                candidates.Add((track, i, 0));
            }
        }

        if (candidates.Count == 0)
            return null;

        if (cueCounts is null)
        {
            return candidates
                .OrderBy(c => IsNonPlain(c.Track.Title) ? 1 : 0)
                .ThenBy(c => c.Order)
                .First().Track.Id;
        }

        var maxCount = candidates.Max(c => c.Count);
        return candidates
            .Where(c => (maxCount - c.Count) * 10L < maxCount)
            .OrderBy(c => IsNonPlain(c.Track.Title) ? 1 : 0)
            .ThenByDescending(c => c.Count)
            .ThenBy(c => c.Order)
            .First().Track.Id;
    }

    private static bool IsNonPlain(string? title) =>
        !string.IsNullOrEmpty(title) && NonPlainTitle().IsMatch(title);
}
