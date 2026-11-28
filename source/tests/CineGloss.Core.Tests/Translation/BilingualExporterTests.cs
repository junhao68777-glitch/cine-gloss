using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Export;

namespace CineGloss.Core.Tests.Translation;

public sealed class BilingualExporterTests
{
    private static readonly Cue[] Cues =
    [
        new(4, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Hello.\nThere.", null),
        new(7, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(6), "Again.", null)
    ];

    [Fact]
    public void Srt_has_original_then_translation_and_keeps_untranslated_cues()
    {
        var srt = BilingualExporter.ToSrt(Cues, new Dictionary<int, CueResult> { [4] = new(4, "你好。\n那边。", []) });
        Assert.Equal("1\r\n00:00:02,000 --> 00:00:04,000\r\nHello.\r\nThere.\r\n你好。\r\n那边。\r\n\r\n2\r\n00:00:05,000 --> 00:00:06,000\r\nAgain.\r\n\r\n", srt);
    }

    [Fact]
    public void Ass_keeps_raw_events_and_uses_translation_style()
    {
        const string raw = @"Dialogue: 1,0:00:02.00,0:00:04.00,Custom,A,12,22,32,,{\i1}Hello{\i0}, there";
        var ass = BilingualExporter.ToAss([Cues[0] with { RawAss = raw }],
            new Dictionary<int, CueResult> { [4] = new(4, "{你好}\n第二行", []) }, true);
        Assert.Contains("[Script Info]\r\n", ass);
        Assert.Contains("PlayResX: 1920\r\nPlayResY: 1080\r\n", ass);
        Assert.Contains("[V4+ Styles]", ass);
        Assert.Contains("Style: Default,Microsoft YaHei,64,", ass);
        Assert.Contains("Style: CG-Translation,Microsoft YaHei,52,", ass);
        Assert.Contains(raw + @"\N{\rCG-Translation}｛你好｝\N第二行", ass);
    }

    [Fact]
    public void Ass_generates_default_events_for_plain_cues()
    {
        var ass = BilingualExporter.ToAss(Cues, new Dictionary<int, CueResult> { [4] = new(4, "你好", []) }, false);
        Assert.Contains(@"Dialogue: 0,0:00:02.00,0:00:04.00,Default,,0,0,0,,Hello.\NThere.\N{\rCG-Translation}你好", ass);
        Assert.EndsWith("Dialogue: 0,0:00:05.00,0:00:06.00,Default,,0,0,0,,Again.\r\n", ass);
    }
}
