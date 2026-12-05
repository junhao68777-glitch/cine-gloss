using CineGloss.Presentation.Library;

namespace CineGloss.Presentation.Tests.Library;

public sealed class ShelfPagingTests
{
    private const double Margin = 56;
    private const double Viewport = 1000;
    private const double MaxOffset = 1310;
    private static readonly ShelfCard[] Cards = Enumerable.Range(0, 10).Select(i => new ShelfCard(Margin + 222 * i, 200)).ToArray();

    [Fact]
    public void Next_moves_first_hidden_card_to_front() => Assert.Equal(888, ShelfPaging.Next(Cards, 0, Viewport, Margin, MaxOffset));

    [Fact]
    public void Previous_makes_old_first_card_last_visible() => Assert.Equal(222, ShelfPaging.Previous(Cards, 888, Viewport, Margin));

    [Fact]
    public void Next_clamps_to_end() => Assert.Equal(MaxOffset, ShelfPaging.Next(Cards, 1200, Viewport, Margin, MaxOffset));

    [Fact]
    public void Previous_clamps_to_start() => Assert.Equal(0, ShelfPaging.Previous(Cards, 100, Viewport, Margin));
}
