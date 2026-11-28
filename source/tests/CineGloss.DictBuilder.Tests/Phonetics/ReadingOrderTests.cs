using CineGloss.DictBuilder.Phonetics;

namespace CineGloss.DictBuilder.Tests.Phonetics;

public sealed class ReadingOrderTests
{
    [Fact]
    public void Sorts_by_similarity_to_uk()
    {
        Assert.Equal(["riːd", "red"], ReadingOrder.SortUs(["red", "riːd"], "riːd"));
    }

    [Fact]
    public void Keeps_order_without_uk()
    {
        Assert.Equal(["red", "riːd"], ReadingOrder.SortUs(["red", "riːd"], null));
    }

    [Fact]
    public void Keeps_order_on_tie()
    {
        Assert.Equal(["bæt", "kæt"], ReadingOrder.SortUs(["bæt", "kæt"], "pæt"));
    }

    [Fact]
    public void Takes_at_most_two()
    {
        Assert.Equal(["a", "b"], ReadingOrder.SortUs(["a", "b", "c"], null));
    }
}
