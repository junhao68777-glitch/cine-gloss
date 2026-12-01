using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class ArrivalHistogramTests
{
    [Fact]
    public void Counts_id_markers_per_quarter_second()
    {
        var rec = TraceSamples.Success() with
        {
            Response = TraceSamples.Success().Response! with
            {
                Events =
                [
                    new TraceEvent(1000, TraceSamples.SseChunk("""{"items":[{"id":1,""")),
                    new TraceEvent(1100, TraceSamples.SseChunk(""" "translation":"a"},{"id":2,"t":""},{"i""")),
                    new TraceEvent(1600, TraceSamples.SseChunk("""d":3""")),
                    new TraceEvent(1700, TraceSamples.SseChunk(""","t":""}]}"""))
                ]
            }
        };

        var chart = ArrivalHistogram.For(rec);
        Assert.NotNull(chart);
        Assert.Equal([2, 0, 1], chart.Buckets);
        Assert.Equal("1.0 秒", chart.StartLabel);
        Assert.Equal("1.4 秒", chart.MiddleLabel);
        Assert.Equal("1.7 秒", chart.EndLabel);

        var longEvents = new List<TraceEvent>();
        for (var i = 0; i <= 100; i++)
            longEvents.Add(new TraceEvent(i * 500L, TraceSamples.SseChunk($"{{\"id\":{i}}}")));
        var longChart = ArrivalHistogram.For(rec with { Response = rec.Response! with { Events = longEvents } });
        Assert.NotNull(longChart);
        Assert.True(longChart.Buckets.Count <= 80);
    }
}
