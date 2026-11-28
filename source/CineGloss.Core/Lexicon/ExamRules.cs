namespace CineGloss.Core.Lexicon;

public static class ExamRules
{
    public static ExamMark MarkOf(LookupResult? lookup, bool markKaoyan, bool markCet6)
    {
        if (lookup is null || lookup.Entry.IsBasic)
            return ExamMark.None;

        var tags = lookup.Entry.Tags;
        if (markKaoyan && (tags & ExamTags.Ky) != 0)
            return ExamMark.Kaoyan;
        if (markCet6 && (tags & ExamTags.Cet6) != 0)
            return ExamMark.Cet6;
        return ExamMark.None;
    }

    public static IReadOnlyList<ExamLabel> LabelsOf(WordEntry entry)
    {
        if (entry.IsBasic)
            return [];

        var tags = entry.Tags;
        List<ExamLabel>? labels = null;
        if ((tags & ExamTags.Ky) != 0)
        {
            labels ??= [];
            labels.Add(ExamLabel.Kaoyan);
        }
        if ((tags & ExamTags.Cet6) != 0)
        {
            labels ??= [];
            labels.Add(ExamLabel.Cet6);
        }
        if (labels is not null)
            return labels;

        return (tags & ExamTags.Cet4) == 0 ? [ExamLabel.Beyond] : [];
    }
}
