using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class BatchPlannerTests
{
    [Fact]
    public void Reference_cost_shrinks_batches()
    {
        var cues = Enumerable.Range(0, 60).Select(i =>
            new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i}.", null)).ToArray();
        var limits = new BatchLimits(60, 60, 0, 2400, 2400, 0, 30);

        var withoutReference = BatchPlanner.Plan(cues, new HashSet<int>(), 0, limits, 700);
        var withReference = BatchPlanner.Plan(cues, new HashSet<int>(), 0, limits with { ReferencePerCue = 40 }, 700);

        Assert.True(withReference.Count > withoutReference.Count);
    }

    private static readonly HashSet<int> Empty = [];
    private static readonly BatchLimits DefaultLimits = new(40, 150, 10, 1_000_000, 393_216, 4096, 92);

    private static IReadOnlyList<Cue> MakeCues(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1.5), $"Line number {i} with some English words.", null))
            .ToArray();

    private static IReadOnlyList<TranslationRow> Batches(IReadOnlyList<TranslationRow> rows) =>
        rows.Where(r => r.Kind == TranslationRowKind.Batch).ToArray();

    [Fact]
    public void Smaller_max_output_means_smaller_batches()
    {
        var cues1500 = MakeCues(1500);
        var big = Batches(BatchPlanner.Plan(cues1500, Empty, 0, DefaultLimits, 500));
        var smallLimits = DefaultLimits with { MaxOutputTokens = 8192 };
        var small = Batches(BatchPlanner.Plan(cues1500, Empty, 0, smallLimits, 500));
        Assert.True(small.Max(r => r.CueIds.Count) < big.Max(r => r.CueIds.Count));
        Assert.All(small, r => Assert.True(TokenEstimator.MaxTokens(r.CueIds.Count, smallLimits) <= 8192));
    }

    [Fact]
    public void Priority_starts_at_position_then_wraps()
    {
        var cues = MakeCues(600);
        var rows = BatchPlanner.Plan(cues, Empty, 405, DefaultLimits, 500);
        var ordered = BatchPlanner.PriorityOrder(rows, 405);
        Assert.Contains(405, ordered[0].CueIds);
        var firstIdx = ordered.ToList().FindIndex(r => r.FirstCue == 0);
        Assert.True(firstIdx > 0);
        Assert.True(ordered[0].FirstCue >= 405);
        Assert.Equal(Batches(rows).Count, ordered.Count);
    }

    [Fact]
    public void Done_and_passthrough_cues_form_cached_rows()
    {
        var cues = MakeCues(120).ToList();
        cues[80] = cues[80] with { Text = "♪ ♪" };
        var done = Enumerable.Range(0, 80).ToHashSet();

        var rows = BatchPlanner.Plan(cues, done, 0, DefaultLimits, 500);

        Assert.Equal(TranslationRowKind.Cached, rows[0].Kind);
        Assert.Equal("1", rows[0].Label);
        Assert.Equal(0, rows[0].FirstCue);
        Assert.Equal(80, rows[0].LastCue);
        Assert.Equal(TranslationRowKind.Batch, rows[1].Kind);
        Assert.DoesNotContain(80, rows[1].CueIds);
    }

    [Fact]
    public void First_batch_after_start_uses_first_limit()
    {
        var cues = MakeCues(400);
        var rows = BatchPlanner.Plan(cues, Empty, 100, DefaultLimits, 500);
        var ordered = BatchPlanner.PriorityOrder(rows, 100);
        Assert.Equal(40, ordered[0].CueIds.Count);
        Assert.Equal(150, ordered[1].CueIds.Count);
    }

    [Fact]
    public void Split_halves_and_appends_letters()
    {
        var row = new TranslationRow("20", 10, 19, TranslationRowKind.Batch, Enumerable.Range(10, 10).ToArray());
        var (a, b) = BatchPlanner.Split(row);
        Assert.Equal("20a", a.Label);
        Assert.Equal("20b", b.Label);
        Assert.Equal(5, a.CueIds.Count);
        Assert.Equal(5, b.CueIds.Count);
        Assert.Equal(10, a.FirstCue);
        Assert.Equal(14, a.LastCue);
        Assert.Equal(15, b.FirstCue);
        Assert.Equal(19, b.LastCue);
    }
}
