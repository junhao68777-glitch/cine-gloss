namespace CineGloss.Core.Translation.Reference;

public sealed record PreparedReference(string TrackId, string TrackLabel, IReadOnlyList<ReferenceCue> Cues,
    TimeSpan Offset, string Fingerprint)
{
    public double CharsPerCue { get; init; }
}

public enum ReferenceSkipReason { NoChineseTrack, UserDisabled, ReadFailed, TimingMismatch, EmptyWindow }

public abstract record ReferenceState
{
    public sealed record Unavailable(ReferenceSkipReason Reason) : ReferenceState;
    public sealed record Ready(PreparedReference Reference) : ReferenceState;
}
