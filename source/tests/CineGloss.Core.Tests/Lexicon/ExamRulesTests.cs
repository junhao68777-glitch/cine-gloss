using CineGloss.Core.Lexicon;

namespace CineGloss.Core.Tests.Lexicon;

public sealed class ExamRulesTests
{
    private readonly StoreLexicon _lexicon = new(LexiconFixture.Create());

    [Fact]
    public void Basic_word_has_no_mark_or_label()
    {
        var lookup = _lexicon.Lookup("tune");
        Assert.NotNull(lookup);
        Assert.Equal(ExamMark.None, ExamRules.MarkOf(lookup, markKaoyan: true, markCet6: true));
        Assert.Empty(ExamRules.LabelsOf(lookup.Entry));
    }

    [Fact]
    public void Kaoyan_wins_over_cet6()
    {
        var frequency = _lexicon.Lookup("frequency");
        Assert.NotNull(frequency);
        Assert.Equal(ExamMark.Kaoyan, ExamRules.MarkOf(frequency, markKaoyan: true, markCet6: true));
        Assert.Equal([ExamLabel.Kaoyan, ExamLabel.Cet6], ExamRules.LabelsOf(frequency.Entry));

        var throne = _lexicon.Lookup("throne");
        Assert.NotNull(throne);
        Assert.Equal(ExamMark.Kaoyan, ExamRules.MarkOf(throne, markKaoyan: true, markCet6: true));
        Assert.Equal([ExamLabel.Kaoyan, ExamLabel.Cet6], ExamRules.LabelsOf(throne.Entry));
    }

    [Fact]
    public void Falls_back_to_cet6_when_kaoyan_off()
    {
        var throne = _lexicon.Lookup("throne");
        Assert.Equal(ExamMark.Cet6, ExamRules.MarkOf(throne, markKaoyan: false, markCet6: true));
    }

    [Fact]
    public void Both_off_gives_none()
    {
        var throne = _lexicon.Lookup("throne");
        Assert.Equal(ExamMark.None, ExamRules.MarkOf(throne, markKaoyan: false, markCet6: false));
    }

    [Fact]
    public void Cet6_only_word()
    {
        var valve = _lexicon.Lookup("valve");
        Assert.NotNull(valve);
        Assert.Equal(ExamMark.Cet6, ExamRules.MarkOf(valve, markKaoyan: true, markCet6: true));
        Assert.Equal([ExamLabel.Cet6], ExamRules.LabelsOf(valve.Entry));
    }

    [Fact]
    public void Beyond_when_no_exam_tag()
    {
        var transmitter = _lexicon.Lookup("transmitter");
        Assert.NotNull(transmitter);
        Assert.Equal([ExamLabel.Beyond], ExamRules.LabelsOf(transmitter.Entry));

        var flashlight = _lexicon.Lookup("flashlight");
        Assert.NotNull(flashlight);
        Assert.Empty(ExamRules.LabelsOf(flashlight.Entry));
        Assert.Equal(ExamMark.None, ExamRules.MarkOf(flashlight, markKaoyan: true, markCet6: true));
    }

    [Fact]
    public void Unrecorded_has_no_mark()
    {
        Assert.Equal(ExamMark.None, ExamRules.MarkOf(null, markKaoyan: true, markCet6: true));
    }
}
