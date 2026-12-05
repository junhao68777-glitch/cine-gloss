using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;

namespace CineGloss.Core.Tests.Translation.Reference;

public sealed class ReferenceCuePreparerTests
{
    [Fact]
    public void Bilingual_keeps_only_chinese_lines()
    {
        var cue = new Cue(31, TimeSpan.Zero, TimeSpan.FromSeconds(1), "天黑前\nBefore dark", null);

        Assert.Equal("天黑前", Assert.Single(ReferenceCuePreparer.Prepare([cue], ReferenceKind.Bilingual)).Text);
    }

    [Fact]
    public void Drops_latin_only_lines_and_empty_cues()
    {
        var cue = new Cue(31, TimeSpan.Zero, TimeSpan.FromSeconds(1), "LIGHTHOUSE\n灯塔", null);
        var latinOnly = cue with { Index = 32, Text = "LIGHTHOUSE" };

        Assert.Equal(new ReferenceCue(31, cue.Start, cue.End, "灯塔"),
            Assert.Single(ReferenceCuePreparer.Prepare([cue, latinOnly], ReferenceKind.Simplified)));
    }

    [Fact]
    public void Ass_drops_signs_and_op_ed_styles()
    {
        static Cue Ass(int index, string style, string text, string? rawText = null)
        {
            var start = TimeSpan.Zero;
            var end = TimeSpan.FromSeconds(1);
            return new Cue(index, start, end, text,
                AssText.FormatDialogue("0", start, end, style, "", "0", "0", "0", "", rawText ?? text));
        }

        Cue[] cues =
        [
            Ass(1, "Default", "ドア", @"{\pos(10,10)}ドア"), Ass(2, "Default", "ドア"),
            Ass(3, "OP", "歌词"), Ass(4, "ED2", "歌词"), Ass(5, "Staff", "出品"),
            Ass(6, "歌词", "歌词"), Ass(7, "Top", "台词"), Ass(8, "Default", "台词"),
        ];

        Assert.Equal([2, 7, 8], ReferenceCuePreparer.Prepare(cues, ReferenceKind.Simplified).Select(cue => cue.Rid));
    }
}
