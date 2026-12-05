using System.Text.RegularExpressions;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Reference;

public sealed record ReferenceCue(int Rid, TimeSpan Start, TimeSpan End, string Text);

public static partial class ReferenceCuePreparer
{
    [GeneratedRegex(@"(?<![A-Za-z])(OP|ED)(?![A-Za-z])", RegexOptions.CultureInvariant)]
    private static partial Regex OpeningOrEndingStyle();

    [GeneratedRegex(@"\{[^{}]*\\(?:pos|move|org|fad|t)\(", RegexOptions.CultureInvariant)]
    private static partial Regex PositionOrAnimationTag();

    public static IReadOnlyList<ReferenceCue> Prepare(IReadOnlyList<Cue> cues, ReferenceKind kind)
    {
        var prepared = new List<ReferenceCue>();
        foreach (var cue in cues)
        {
            var lines = CueContentStats.DisplayLines(cue);
            if (lines.Length == 0 || SkipAssEvent(cue.RawAss, lines))
                continue;

            var dialogue = kind == ReferenceKind.Bilingual
                ? lines.Where(CueContentStats.HasCjk)
                : lines.Where(line => !line.All(IsLatinOrPunctuation));
            var text = string.Join('\n', dialogue);
            if (text.Length > 0)
                prepared.Add(new ReferenceCue(cue.Index, cue.Start, cue.End, text));
        }

        return prepared.OrderBy(cue => cue.Start).ToArray();
    }

    private static bool SkipAssEvent(string? rawAss, string[] lines)
    {
        if (string.IsNullOrEmpty(rawAss))
            return false;

        var fields = rawAss.Split(',', 10);
        if (fields.Length != 10)
            return false;

        var style = fields[3];
        return OpeningOrEndingStyle().IsMatch(style)
            || style.Contains("歌词", StringComparison.Ordinal)
            || style.Contains("歌詞", StringComparison.Ordinal)
            || style.Contains("注释", StringComparison.Ordinal)
            || style.Contains("註釋", StringComparison.Ordinal)
            || style.Contains("staff", StringComparison.OrdinalIgnoreCase)
            || (PositionOrAnimationTag().IsMatch(fields[9]) && !lines.Any(CueContentStats.HasCjk));
    }

    private static bool IsLatinOrPunctuation(char ch) =>
        char.IsAscii(ch) || char.IsPunctuation(ch) || char.IsSymbol(ch) || char.IsWhiteSpace(ch);
}
