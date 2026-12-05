using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;

namespace CineGloss.Core.Tests.Translation.Reference;

public sealed class ReferenceWindowTests
{
    [Fact]
    public void Window_spans_five_seconds_around_items()
    {
        var reference = Prepared(Ref(1, 4_000, 5_000), Ref(2, 4_000, 5_001), Ref(3, 15_999, 17_000), Ref(4, 16_000, 17_000));
        var window = ReferenceWindow.Select(reference, [Item(9, 10_000, 11_000)]);

        Assert.Equal([2, 3], window.Cues.Select(cue => cue.Rid));
    }

    [Fact]
    public void Ref_hints_need_200ms_overlap()
    {
        var first = Item(10, 10_000, 11_000);
        var second = Item(11, 12_000, 13_000);
        var reference = Prepared(Ref(8, 10_800, 11_000), Ref(2, 9_500, 10_200), Ref(7, 12_801, 14_000));
        var window = ReferenceWindow.Select(reference, [first, second]);

        Assert.Equal([2, 8], window.RefsByCue[10]);
        Assert.False(window.RefsByCue.ContainsKey(11));
    }

    [Fact]
    public void Cap_keeps_referenced_then_nearest()
    {
        var items = new[] { Item(1, 10_000, 10_400), Item(2, 19_600, 20_000) };
        var hints = new[] { Ref(24, 10_000, 10_500), Ref(4, 19_500, 19_900), Ref(15, 19_650, 20_000) };
        var nearby = Enumerable.Range(30, 11).Select((rid, i) => Ref(rid, 15_000 + i * 100, 15_050 + i * 100));
        var window = ReferenceWindow.Select(Prepared(hints.Concat(nearby).ToArray()), items);

        Assert.Equal([4, 15, 24, 30, 31, 32, 33, 34, 35, 36], window.Cues.Select(cue => cue.Rid));
    }

    [Fact]
    public void Empty_when_no_reference_in_window()
    {
        var reference = Prepared(Ref(1, 10_000, 11_000));

        Assert.Same(ReferenceWindow.Empty, ReferenceWindow.Select(reference, []));
        Assert.Same(ReferenceWindow.Empty, ReferenceWindow.Select(reference, [Item(30, 50_000, 51_000)]));
    }

    [Fact]
    public void Repair_uses_only_given_items()
    {
        var reference = Prepared(Ref(1, 5_000, 6_000), Ref(12, 35_000, 36_000), Ref(32, 65_000, 66_000));
        var selected = ReferenceWindow.Select(reference, [Item(12, 35_000, 36_000)]);

        Assert.Equal(12, Assert.Single(selected.Cues).Rid);
        Assert.Equal([12], selected.RefsByCue[12]);
    }

    private static PreparedReference Prepared(params ReferenceCue[] cues) => new("test", "测试", cues, TimeSpan.Zero, "");
    private static ReferenceCue Ref(int rid, int start, int end) =>
        new(rid, TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(end), "官方句");
    private static Cue Item(int index, int start, int end) =>
        new(index, TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(end), "English.", null);
}
