using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class CompositionBandTests
{
    [Fact]
    public void Reference_slice_is_named_and_colored()
    {
        var slices = CompositionBand.For(TraceSamples.WithReference(), out _, out _);
        var reference = Assert.Single(slices, slice => slice.Key == TracePartKey.Reference);

        Assert.Equal(("参考译文", "本批时间段里的 2 句官方中文", 8), (reference.Name, reference.Note, reference.ColorIndex));
        Assert.Equal(9, Assert.Single(slices, slice => slice.Key == TracePartKey.Background).ColorIndex);
        Assert.Equal("提示词 v1 + 参考规则 v1", Assert.Single(slices, slice => slice.Key == TracePartKey.System).Note);
    }

    [Fact]
    public void Shares_split_actual_input()
    {
        var rec = TraceSamples.Success() with
        {
            Composition = new TraceComposition(
                1000,
                3000,
                [
                    new TracePart(TracePartName.SeriesBackground, 0, 400, 1),
                    new TracePart(TracePartName.Glossary, 400, 200, 1),
                    new TracePart(TracePartName.ContextBefore, 600, 300, 1),
                    new TracePart(TracePartName.Items, 900, 1500, 1),
                    new TracePart(TracePartName.ContextAfter, 2400, 300, 1)
                ],
                []),
            Response = TraceSamples.Success().Response! with
            {
                Usage = new ChatUsage(4000, 500, null, null, null)
            }
        };

        var slices = CompositionBand.For(rec, out var total, out _);
        Assert.Equal([1000, 400, 200, 300, 1500, 300, 300], slices.Select(s => s.Tokens));
        Assert.Equal(4000, slices.Sum(s => s.Tokens));
        Assert.Equal("共 4,000 tokens", total);

        var estOnly = rec with
        {
            Estimate = rec.Estimate! with { EstimatedInput = 3840 },
            Response = rec.Response! with { Usage = null }
        };
        var estSlices = CompositionBand.For(estOnly, out var estTotal, out _);
        Assert.Equal(3840, estSlices.Sum(s => s.Tokens));
        Assert.Equal("约 3,840 tokens（估算）", estTotal);

        var withZero = rec with
        {
            Composition = rec.Composition! with
            {
                Parts =
                [
                    new TracePart(TracePartName.SeriesBackground, 0, 2, 0),
                    new TracePart(TracePartName.Glossary, 2, 2, 0),
                    new TracePart(TracePartName.Items, 4, 1500, 1)
                ]
            }
        };
        var zeroSlices = CompositionBand.For(withZero, out _, out _);
        Assert.DoesNotContain(zeroSlices, s => s.Key is TracePartKey.Background or TracePartKey.Glossary);
    }
}
