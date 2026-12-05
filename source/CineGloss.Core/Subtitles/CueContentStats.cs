namespace CineGloss.Core.Subtitles;

public sealed record CueContentStats(int CueCount, int NonEmptyLines, int CjkLines, int LatinLines,
    int MixedCues, int TraditionalChars, int SimplifiedChars)
{
    private const string Traditional = "們這說來會為個裡麼對時從還沒點嗎讓過頭後開關現樣聽話見覺給經種間愛謝東長門問發無";
    private const string Simplified = "们这说来会为个里么对时从还没点吗让过头后开关现样听话见觉给经种间爱谢东长门问发无";

    public bool LooksChinese => NonEmptyLines > 0 && 10L * CjkLines >= 3L * NonEmptyLines;

    public static CueContentStats From(IReadOnlyList<Cue> cues)
    {
        int cueCount = 0, nonEmptyLines = 0, cjkLines = 0, latinLines = 0;
        int mixedCues = 0, traditionalChars = 0, simplifiedChars = 0;
        foreach (var cue in cues)
        {
            var lines = DisplayLines(cue);
            if (lines.Length == 0)
                continue;

            cueCount++;
            nonEmptyLines += lines.Length;
            var hasCjk = false;
            var hasLatin = false;
            foreach (var line in lines)
            {
                if (HasCjk(line))
                {
                    cjkLines++;
                    hasCjk = true;
                    foreach (var ch in line)
                    {
                        if (Traditional.Contains(ch))
                            traditionalChars++;
                        else if (Simplified.Contains(ch))
                            simplifiedChars++;
                    }
                }
                else if (line.Any(char.IsAsciiLetter))
                {
                    latinLines++;
                    hasLatin = true;
                }
            }

            if (hasCjk && hasLatin)
                mixedCues++;
        }

        return new(cueCount, nonEmptyLines, cjkLines, latinLines, mixedCues, traditionalChars, simplifiedChars);
    }

    public static bool IsCjk(char ch) => ch is >= '\u3400' and <= '\u4DBF' or >= '\u4E00' and <= '\u9FFF';

    public static bool HasCjk(string text) => text.Any(IsCjk);

    internal static string[] DisplayLines(Cue cue) => CueText.ForDisplay(cue.Text).ReplaceLineEndings("\n")
        .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
