using CineGloss.Presentation.Navigation;

namespace CineGloss.Presentation.Tests.Navigation;

public sealed class PageStateTests
{
    private static readonly ScrollAnchor Anchor = new("c", 2, -10);

    [Fact]
    public void Moved_item_is_found_by_key() => Assert.Equal(0, ScrollAnchor.Find(["c", "a", "b"], Anchor));

    [Fact]
    public void Removed_item_keeps_its_old_index() => Assert.Equal(2, ScrollAnchor.Find(["a", "b", "d", "e"], Anchor));

    [Fact]
    public void Index_past_the_end_takes_the_last_item() => Assert.Equal(1, ScrollAnchor.Find(["a", "b"], Anchor));

    [Fact]
    public void Empty_list_has_no_position() => Assert.Equal(-1, ScrollAnchor.Find([], Anchor));
}
