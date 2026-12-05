using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Requests;

namespace CineGloss.Core.Translation.Reference;

public static class ReferencePreparation
{
    public static ReferenceState Prepare(ReferenceCandidate candidate, string trackLabel,
        IReadOnlyList<Cue> referenceCues, IReadOnlyList<Cue> englishCues)
    {
        var cues = ReferenceCuePreparer.Prepare(referenceCues, candidate.Kind);
        var estimate = ReferenceOffsetEstimator.Estimate(englishCues, cues);
        if (!estimate.Usable)
            return new ReferenceState.Unavailable(ReferenceSkipReason.TimingMismatch);

        var shifted = cues.Select(cue => cue with { Start = cue.Start + estimate.Offset, End = cue.End + estimate.Offset }).ToArray();
        var items = englishCues.Where(cue => !TranslationItems.IsPassthrough(cue.Text)).ToArray();
        var (start, end) = ReferenceWindow.TimeRange(items);
        var chars = shifted.Where(cue => cue.End > start && cue.Start < end)
            .Sum(cue => cue.Text.Count(ch => ch != '\n'));
        var prepared = new PreparedReference(candidate.Track.Id, trackLabel, shifted, estimate.Offset, ReferenceFingerprint.Compute(shifted))
        {
            CharsPerCue = (double)chars / items.Length,
        };
        return new ReferenceState.Ready(prepared);
    }
}
