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
                segments.Add(new TextSegment(normalized[pos..match.Index], TextSegmentKind.Other));
            segments.Add(match.Value == "\n"
                ? new TextSegment("\n", TextSegmentKind.LineBreak)
                : new TextSegment(match.Value, TextSegmentKind.Word));
            pos = match.Index + match.Length;
        }
        if (pos < normalized.Length)
            segments.Add(new TextSegment(normalized[pos..], TextSegmentKind.Other));
        return segments;
    }
}
