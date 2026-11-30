using CineGloss.Core.Input;

namespace CineGloss.Core.Tests.Input;

public sealed class WordHitAreasTests
{
    private static readonly CursorBox[] TwoWords = [new(10, 0, 50, 30), new(60, 0, 100, 30)];

    [Fact]
    public void Neighbours_meet_at_gap_midpoint()
    {
        var areas = WordHitAreas.Build(TwoWords);
        Assert.Equal(55, areas[0].Right);
        Assert.Equal(55, areas[1].Left);
    }

    [Fact]
    public void Line_ends_extend_by_8()
    {
        var areas = WordHitAreas.Build(TwoWords);
        Assert.Equal(2, areas[0].Left);
        Assert.Equal(108, areas[1].Right);
    }

    [Fact]
    public void Vertical_spans_whole_line()
    {
        var areas = WordHitAreas.Build([new(10, 1, 50, 28), new(60, 0, 100, 30)]);
        Assert.All(areas, area => Assert.Equal((0.0, 30.0), (area.Top, area.Bottom)));
    }

    [Fact]
    public void Separate_lines_do_not_merge()
    {
        var areas = WordHitAreas.Build([new(10, 0, 50, 30), new(60, 40, 100, 70)]);
        Assert.Equal(new CursorBox(2, 0, 58, 30), areas[0]);
        Assert.Equal(new CursorBox(52, 40, 108, 70), areas[1]);
    }

    [Fact]
    public void Order_follows_input_not_position()
    {
        var areas = WordHitAreas.Build([TwoWords[1], TwoWords[0]]);
        Assert.Equal(55, areas[0].Left);
        Assert.Equal(55, areas[1].Right);
    }

    [Fact]
    public void Find_returns_index_or_null()
    {
        var areas = WordHitAreas.Build(TwoWords);
        Assert.Equal(0, WordHitAreas.Find(55, 15, areas));
        Assert.Equal(1, WordHitAreas.Find(56, 15, areas));
        Assert.Null(WordHitAreas.Find(200, 15, areas));
        Assert.Null(WordHitAreas.Find(30, 31, areas));
    }
}
