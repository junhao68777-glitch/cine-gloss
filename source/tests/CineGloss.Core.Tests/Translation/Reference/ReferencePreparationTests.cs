using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;

namespace CineGloss.Core.Tests.Translation.Reference;

public sealed class ReferencePreparationTests
{
    private static readonly ReferenceCandidate Candidate = new(new SubtitleTrack("mkv:4", "chi", null, false, SubtitleFormat.Srt),
        ReferenceKind.Simplified, 300);
    private const string TrackLabel = "简体中文 · 内封";

    [Fact]
    public void Prepare_shifts_and_fingerprints()
    {
        var english = ReferenceOffsetEstimatorTests.EnglishTrack();
        var shift = TimeSpan.FromSeconds(3);
        var reference = english.Select(cue => cue with { Start = cue.Start + shift, End = cue.End + shift, Text = "灯塔" })
            .Reverse().ToArray();

        var prepared = Assert.IsType<ReferenceState.Ready>(ReferencePreparation.Prepare(Candidate, TrackLabel, reference, english)).Reference;

        Assert.InRange((prepared.Offset + shift).TotalMilliseconds, -100, 100);
        Assert.Equal(english.Select(cue => cue.Index), prepared.Cues.Select(cue => cue.Rid));
        Assert.InRange((prepared.Cues[0].Start - english[0].Start).TotalMilliseconds, -100, 100);
        Assert.Equal(2, prepared.CharsPerCue);
        Assert.Equal(Candidate.Track.Id, prepared.TrackId);
        Assert.Equal(TrackLabel, prepared.TrackLabel);
        Assert.Equal(ReferenceFingerprint.Compute(prepared.Cues), prepared.Fingerprint);
    }

    [Fact]
    public void Prepare_reports_timing_mismatch()
    {
        var english = ReferenceOffsetEstimatorTests.EnglishTrack();
        var reference = english.Select(cue => cue with
        {
            Start = cue.Start + TimeSpan.FromHours(1),
            End = cue.End + TimeSpan.FromHours(1),
            Text = "灯塔",
        }).ToArray();

        Assert.Equal(new ReferenceState.Unavailable(ReferenceSkipReason.TimingMismatch),
            ReferencePreparation.Prepare(Candidate, TrackLabel, reference, english));
    }

    [Fact]
    public void Fingerprint_changes_with_text_time_or_version()
    {
        var cue = new ReferenceCue(31, TimeSpan.Zero, TimeSpan.FromSeconds(1), "灯塔");
        var fingerprint = ReferenceFingerprint.Compute([cue]);

        Assert.Matches("^[0-9a-f]{64}$", fingerprint);
        Assert.Equal(fingerprint, ReferenceFingerprint.Compute([cue], 1));
        Assert.NotEqual(fingerprint, ReferenceFingerprint.Compute([cue with { Text = "白塔" }]));
        Assert.NotEqual(fingerprint, ReferenceFingerprint.Compute([cue with
        {
            Start = cue.Start + TimeSpan.FromMilliseconds(1),
            End = cue.End + TimeSpan.FromMilliseconds(1),
        }]));
        Assert.NotEqual(fingerprint, ReferenceFingerprint.Compute([cue], 2));
    }

    [Fact]
    public void Kind_does_not_change_fingerprint()
    {
        var english = ReferenceOffsetEstimatorTests.EnglishTrack();
        var reference = english.Select(cue => cue with { Text = "灯塔" }).ToArray();

        var simplified = Assert.IsType<ReferenceState.Ready>(ReferencePreparation.Prepare(Candidate, TrackLabel, reference, english));
        var traditional = Assert.IsType<ReferenceState.Ready>(
            ReferencePreparation.Prepare(Candidate with { Kind = ReferenceKind.Traditional }, "繁体", reference, english));

        Assert.Equal(simplified.Reference.Fingerprint, traditional.Reference.Fingerprint);
    }
}
