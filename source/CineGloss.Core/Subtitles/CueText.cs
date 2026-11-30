using System.Text.RegularExpressions;

namespace CineGloss.Core.Subtitles;

public enum TextSegmentKind { Word, Other, LineBreak }

public readonly record struct TextSegment(string Text, TextSegmentKind Kind);

public static partial class CueText
{
    [GeneratedRegex(@"<[^<>]*>|\{[^{}]*\}", RegexOptions.CultureInvariant)]
    private static partial Regex TagOrOverride();

    [GeneratedRegex(@"[A-Za-z0-9]+(?:['’][A-Za-z0-9]+)*|\n", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

    public static string ForDisplay(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        return TagOrOverride().Replace(text, "").Trim();
    }

    /// <summary>
    /// Joins manual line breaks for display: lines of one speaker become one line (a space between
    /// ASCII neighbours, nothing between CJK), and a dialogue cue (first line starts with "-" and
    /// another line does too) keeps one line per speaker.
    /// </summary>
    public static string JoinDisplayLines(string displayText)
    {
        if (string.IsNullOrEmpty(displayText))
            return "";

        var lines = displayText.ReplaceLineEndings("\n").Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();
        if (lines.Count == 0)
            return "";

        var speakers = new List<List<string>>();
        foreach (var line in lines)
        {
            if (speakers.Count == 0 || line.StartsWith('-'))
                speakers.Add([line]);
            else
                speakers[^1].Add(line);
        }

        var isDialogue = lines[0].StartsWith('-') && speakers.Count >= 2;
        var parts = isDialogue ? speakers.Select(JoinLines) : [JoinLines(lines)];
        return string.Join('\n', parts);
    }

    private static string JoinLines(IReadOnlyList<string> lines)
    {
        var builder = new System.Text.StringBuilder(lines[0]);
        for (var i = 1; i < lines.Count; i++)
        {
            if (char.IsAscii(builder[^1]) || char.IsAscii(lines[i][0]))
                builder.Append(' ');
            builder.Append(lines[i]);
        }
        return builder.ToString();
    }

    public static IReadOnlyList<TextSegment> Segment(string displayText)
    {
        if (string.IsNullOrEmpty(displayText))
            return [];

        var normalized = displayText.ReplaceLineEndings("\n");
        var segments = new List<TextSegment>();
        var pos = 0;
        foreach (Match match in TokenPattern().Matches(normalized))
        {
            if (match.Index > pos)
                AddOther(segments, normalized[pos..match.Index]);
            if (match.Value == "\n")
                segments.Add(new TextSegment("\n", TextSegmentKind.LineBreak));
            else if (ContainsDigit(match.Value))
                AddOther(segments, match.Value);
            else
                segments.Add(new TextSegment(match.Value, TextSegmentKind.Word));
            pos = match.Index + match.Length;
        }
        if (pos < normalized.Length)
            AddOther(segments, normalized[pos..]);
        return segments;
    }

    private static bool ContainsDigit(string text)
    {
        foreach (var ch in text)
        {
            if (char.IsAsciiDigit(ch))
                return true;
        }
        return false;
    }

    private static void AddOther(List<TextSegment> segments, string text)
    {
        if (segments.Count > 0 && segments[^1].Kind == TextSegmentKind.Other)
            segments[^1] = new TextSegment(segments[^1].Text + text, TextSegmentKind.Other);
        else
            segments.Add(new TextSegment(text, TextSegmentKind.Other));
    }
}
