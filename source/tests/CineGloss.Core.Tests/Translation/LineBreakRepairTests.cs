using CineGloss.Core.Translation.Validation;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class LineBreakRepairTests
{
    [Fact]
    public void Adds_missing_break_at_punctuation() =>
        Assert.Equal("我知道。\n但不是现在。", LineBreakRepair.Repair("I know.\nBut not now.", "我知道。但不是现在。"));

    [Fact]
    public void Adds_missing_break_between_han_when_no_punctuation()
    {
        var repaired = LineBreakRepair.Repair("Hello world\nGood morning", "你好世界早安朋友");
        Assert.Equal(1, repaired.Count(c => c == '\n'));
    }

    [Fact]
    public void Removes_extra_break_and_keeps_latin_space() =>
        Assert.Equal("用 iPhone 拍的", LineBreakRepair.Repair("Shot on iPhone", "用 iPhone\n拍的"));

    [Fact]
    public void Removes_extra_break_between_han_without_space() =>
        Assert.Equal("你好世界", LineBreakRepair.Repair("Hello world", "你好\n世界"));

    [Fact]
    public void Leaves_dash_lines_unchanged() =>
        Assert.Equal("- 你好 - 再见", LineBreakRepair.Repair("- Hello\n- Goodbye", "- 你好 - 再见"));

    [Fact]
    public void Leaves_markup_unchanged() =>
        Assert.Equal("<i>你好世界</i>", LineBreakRepair.Repair("<i>Hello\nworld</i>", "<i>你好世界</i>"));

    [Fact]
    public void Leaves_music_symbols_unchanged() =>
        Assert.Equal("♪ 唱吧 ♪", LineBreakRepair.Repair("♪ Sing\nnow ♪", "♪ 唱吧 ♪"));
}
