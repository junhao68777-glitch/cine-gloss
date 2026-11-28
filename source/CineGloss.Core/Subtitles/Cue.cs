namespace CineGloss.Core.Subtitles;

public sealed record Cue(int Index, TimeSpan Start, TimeSpan End, string Text, string? RawAss);

public readonly record struct CueDraft(TimeSpan Start, TimeSpan End, string Text, string? RawAss);

public static class Cues
{
    public static IReadOnlyList<Cue> Build(IEnumerable<CueDraft> drafts) => drafts.OrderBy(draft => draft.Start)
        .Select((draft, index) => new Cue(index, draft.Start, draft.End < draft.Start ? draft.Start : draft.End,
            draft.Text, draft.RawAss))
        .ToArray();
}
