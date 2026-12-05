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
    public void Rebalances_fewer_lines_to_source_line_count()
    {
        var repaired = LineBreakRepair.Repair(
            "because it was\nnothing but water as far\nas the eye could see?",
            "因为放眼望去\n四周全是水");
        Assert.Equal(2, repaired.Count(c => c == '\n'));
        Assert.Equal("因为放眼望去四周全是水", repaired.Replace("\n", ""));
        Assert.All(repaired.Split('\n'), line => Assert.False(string.IsNullOrWhiteSpace(line)));
    }

    [Fact]
    public void Rebalances_extra_lines_to_source_line_count()
    {
        var repaired = LineBreakRepair.Repair("You brought\nan army of wildlings", "你把\n野人军队\n带进来了");
        Assert.Equal(1, repaired.Count(c => c == '\n'));
        Assert.Equal("你把野人军队带进来了", repaired.Replace("\n", ""));
    }

    [Fact]
    public void Leaves_dash_lines_unchanged() =>
        Assert.Equal("- 你好 - 再见", LineBreakRepair.Repair("- Hello\n- Goodbye", "- 你好 - 再见"));

    [Fact]
    public void Leaves_markup_unchanged() =>
        Assert.Equal("<i>你好世界</i>", LineBreakRepair.Repair("<i>Hello\nworld</i>", "<i>你好世界</i>"));

    [Fact]
    public void Leaves_music_symbols_unchanged() =>
        Assert.Equal("♪ 唱吧 ♪", LineBreakRepair.Repair("♪ Sing\nnow ♪", "♪ 唱吧 ♪"));

    [Fact]
    public void Matches_wrapped_speaker_turns_with_fewer_lines() =>
        Assert.True(LineBreakRepair.HasMatchingSpeakerTurns(
            "- And no one listened\nto my advice.\n- ( door opens )",
            "- 可没人听我的劝告。\n- （门开了）"));

    [Fact]
    public void Matches_speaker_turns_with_chinese_em_dash() =>
        Assert.True(LineBreakRepair.HasMatchingSpeakerTurns(
            "- I want to see\nwhere he's going.\n- Time to go.",
            "——我想看他去哪。\n——该走了。"));

    [Fact]
    public void Matches_single_wrapped_speaker_turn() =>
        Assert.True(LineBreakRepair.HasMatchingSpeakerTurns(
            "- And no one listened\nto my advice.",
            "- 可没人听我的劝告。"));

    [Fact]
    public void Matches_speaker_turns_when_first_turn_has_no_dash() =>
        Assert.True(LineBreakRepair.HasMatchingSpeakerTurns(
            "Some things\nyou can't rush.\n- You found out?",
            "有些事急不得。\n- 你查到了？"));

    [Fact]
    public void Matches_speaker_turns_with_inline_markup() =>
        Assert.True(LineBreakRepair.HasMatchingSpeakerTurns(
            "<i>- And no one listened\nto my advice.</i>\n- ( door opens )",
            "<i>- 可没人听我的劝告。</i>\n- （门开了）"));

    [Theory]
    [InlineData("- Hello\n- Goodbye", "- 你好 - 再见")]
    [InlineData("- A1\nA2\n- B", "甲\n乙")]
    [InlineData("- Short.\n- Go.", "- 很短\n的一句。\n- 走。")]
    [InlineData("- A1\nA2\n- B", "- \n- 乙")]
    [InlineData("- A1\nA2\n- B", "- 甲\n\n- 乙")]
    [InlineData("- A1\nA2\n- B", "- 甲\n- 乙\n- 丙")]
    [InlineData("Hello\nWorld", "你好世界")]
    public void Rejects_mismatched_or_malformed_speaker_turns(string source, string translation) =>
        Assert.False(LineBreakRepair.HasMatchingSpeakerTurns(source, translation));
}
