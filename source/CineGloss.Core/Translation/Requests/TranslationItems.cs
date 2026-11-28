using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Requests;

public static class TranslationItems
{
    private const int MaxUnlistedPerCue = 8;

    public static bool IsPassthrough(string cueText)
    {
        var display = CueText.ForDisplay(cueText);
        foreach (var ch in display)
        {
            if (char.IsAsciiLetter(ch))
                return false;
        }
        return true;
    }

    public static TranslationItem Create(Cue cue, ILexicon? lexicon)
    {
        ArgumentNullException.ThrowIfNull(cue);
        if (lexicon is null)
            return new TranslationItem(cue.Index, cue.Text, []);

        var analysis = lexicon.Analyze(CueText.Segment(CueText.ForDisplay(cue.Text)));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unlisted = new List<string>();
        foreach (var unit in analysis.Units)
        {
            if (unit.Lookup is not null)
                continue;
            if (seen.Add(unit.Text))
            {
                unlisted.Add(unit.Text);
                if (unlisted.Count == MaxUnlistedPerCue)
                    break;
            }
        }

        return new TranslationItem(cue.Index, cue.Text, unlisted);
    }
}
