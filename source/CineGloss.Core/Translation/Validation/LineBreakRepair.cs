using System.Text;

namespace CineGloss.Core.Translation.Validation;

public static class LineBreakRepair
{
    private static readonly char[] ChinesePunctuation = ['，', '。', '！', '？', '；', '：', '、', '…'];

    public static string Repair(string source, string translation)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(translation))
            return translation;

        var normSource = source.ReplaceLineEndings("\n");
        var normTranslation = translation.ReplaceLineEndings("\n");

        var sourceBreaks = CountBreaks(normSource);
        var transBreaks = CountBreaks(normTranslation);
        if (sourceBreaks == transBreaks)
            return normTranslation;

        if (ShouldSkipRepair(normSource, normTranslation))
            return normTranslation;

        if (sourceBreaks == 0 && transBreaks > 0)
            return RemoveBreaks(normTranslation);

        if (sourceBreaks > 0 && transBreaks == 0)
            return InsertBreaks(normSource, normTranslation, sourceBreaks);

        if (sourceBreaks > 0 && transBreaks > 0)
            return InsertBreaks(normSource, RemoveBreaks(normTranslation), sourceBreaks);

        return normTranslation;
    }

    public static bool HasMatchingSpeakerTurns(string source, string translation)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(translation))
            return false;

        var normSource = source.ReplaceLineEndings("\n");
        var normTranslation = translation.ReplaceLineEndings("\n");

        if (!TryParseSpeakerTurns(normSource, out var sourceTurns, out var sourceStartsWithDash) ||
            !TryParseSpeakerTurns(normTranslation, out var transTurns, out var transStartsWithDash))
        {
            return false;
        }

        if (sourceStartsWithDash != transStartsWithDash || sourceTurns.Count != transTurns.Count)
            return false;

        for (var i = 0; i < sourceTurns.Count; i++)
        {
            if (transTurns[i] > sourceTurns[i])
                return false;
        }

        return true;
    }

    private static int CountBreaks(string text)
    {
        var count = 0;
        foreach (var ch in text)
        {
            if (ch == '\n')
                count++;
        }
        return count;
    }

    private static bool ShouldSkipRepair(string source, string translation)
    {
        if (MarkupTokens.Of(source).Count > 0 || MarkupTokens.Of(translation).Count > 0)
            return true;

        if (source.Contains('♪') || source.Contains('♫') || translation.Contains('♪') || translation.Contains('♫'))
            return true;

        if (HasSpeakerDash(source) || HasSpeakerDash(translation))
            return true;

        return false;
    }

    private static bool HasSpeakerDash(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            if (StartsWithSpeakerDash(line))
                return true;
        }
        return false;
    }

    private static bool TryParseSpeakerTurns(string text, out List<int> turnLineCounts, out bool startsWithDash)
    {
        turnLineCounts = [];
        startsWithDash = false;

        var lines = text.Split('\n');
        var sawSpeakerDash = false;
        var currentLines = 0;
        var currentHasContent = false;

        for (var i = 0; i < lines.Length; i++)
        {
            var stripped = MarkupTokens.Strip(lines[i]).Trim();
            if (stripped.Length == 0)
                return false;

            var isDash = IsSpeakerDash(stripped[0]);
            if (i == 0)
                startsWithDash = isDash;

            if (isDash)
            {
                sawSpeakerDash = true;
                if (currentLines > 0)
                {
                    if (!currentHasContent)
                        return false;
                    turnLineCounts.Add(currentLines);
                }

                currentLines = 1;
                currentHasContent = HasContentAfterLeadingDashes(stripped);
            }
            else if (i == 0)
            {
                currentLines = 1;
                currentHasContent = true;
            }
            else
            {
                currentLines++;
                currentHasContent = true;
            }
        }

        if (!sawSpeakerDash || currentLines == 0 || !currentHasContent)
            return false;

        turnLineCounts.Add(currentLines);
        return true;
    }

    private static bool StartsWithSpeakerDash(string line)
    {
        var stripped = MarkupTokens.Strip(line).TrimStart();
        return stripped.Length > 0 && IsSpeakerDash(stripped[0]);
    }

    private static bool HasContentAfterLeadingDashes(string trimmedLine)
    {
        var idx = 0;
        while (idx < trimmedLine.Length && IsSpeakerDash(trimmedLine[idx]))
            idx++;

        while (idx < trimmedLine.Length && char.IsWhiteSpace(trimmedLine[idx]))
            idx++;

        return idx < trimmedLine.Length;
    }

    private static bool IsSpeakerDash(char ch) => ch is '-' or '—' or '–' or '－';

    private static string RemoveBreaks(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\n')
            {
                sb.Append(text[i]);
                continue;
            }

            var left = sb.Length > 0 ? sb[^1] : '\0';
            var right = i + 1 < text.Length ? text[i + 1] : '\0';
            if (left != '\0' && right != '\0' &&
                !char.IsWhiteSpace(left) && !char.IsWhiteSpace(right) &&
                (IsLatinOrDigit(left) || IsLatinOrDigit(right)) &&
                !IsChinesePunctuation(right))
            {
                sb.Append(' ');
            }
        }
        return sb.ToString();
    }

    private static string InsertBreaks(string source, string translation, int neededBreaks)
    {
        var sourceLines = source.Split('\n');
        var totalSourceChars = sourceLines.Sum(l => l.Length);
        if (totalSourceChars == 0 || translation.Length < neededBreaks + 1)
            return translation;

        var targets = new int[neededBreaks];
        var cumulative = 0;
        for (var i = 0; i < neededBreaks; i++)
        {
            cumulative += sourceLines[i].Length;
            targets[i] = (int)Math.Round((double)cumulative / totalSourceChars * translation.Length);
        }

        var chosen = new List<int>(neededBreaks);
        var minPos = 1;
        for (var i = 0; i < neededBreaks; i++)
        {
            var maxPos = translation.Length - (neededBreaks - i);
            if (minPos > maxPos)
                return translation;

            var pos = FindBestSplit(translation, targets[i], minPos, maxPos);
            if (pos < 0)
                return translation;

            chosen.Add(pos);
            minPos = pos + 1;
        }

        var sb = new StringBuilder(translation.Length + neededBreaks);
        var prev = 0;
        foreach (var split in chosen)
        {
            var part = translation[prev..split].TrimEnd(' ');
            sb.Append(part);
            sb.Append('\n');
            prev = split;
            while (prev < translation.Length && translation[prev] == ' ')
                prev++;
        }
        sb.Append(translation[prev..]);
        return sb.ToString();
    }

    private static int FindBestSplit(string text, int target, int minPos, int maxPos)
    {
        var punctBest = -1;
        var punctDist = int.MaxValue;
        var spaceBest = -1;
        var spaceDist = int.MaxValue;
        var hanBest = -1;
        var hanDist = int.MaxValue;

        for (var pos = minPos; pos <= maxPos; pos++)
        {
            var dist = Math.Abs(pos - target);
            var prev = text[pos - 1];
            var next = text[pos];

            if (IsChinesePunctuation(prev) && dist < punctDist)
            {
                punctDist = dist;
                punctBest = pos;
            }
            else if ((prev == ' ' || next == ' ') && dist < spaceDist)
            {
                spaceDist = dist;
                spaceBest = pos;
            }
            else if (IsHan(prev) && IsHan(next) && dist < hanDist)
            {
                hanDist = dist;
                hanBest = pos;
            }
        }

        if (punctBest >= 0) return punctBest;
        if (spaceBest >= 0) return spaceBest;
        return hanBest;
    }

    private static bool IsLatinOrDigit(char ch) => char.IsAsciiLetterOrDigit(ch);

    private static bool IsChinesePunctuation(char ch) => Array.IndexOf(ChinesePunctuation, ch) >= 0;

    private static bool IsHan(char ch) => ch is >= '\u4E00' and <= '\u9FFF';
}
