using System.Globalization;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Subtitles.Text;

public static class AssFileParser
{
    private static readonly string[] DefaultFormat =
        ["Layer", "Start", "End", "Style", "Name", "MarginL", "MarginR", "MarginV", "Effect", "Text"];

    public static IReadOnlyList<CueDraft> Parse(string text)
    {
        var cues = new List<CueDraft>();
        var inEvents = false;
        var format = DefaultFormat;
        foreach (var line in text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n'))
        {
            var content = line.TrimStart();
            if (content.StartsWith('['))
            {
                inEvents = content.TrimEnd().Equals("[Events]", StringComparison.OrdinalIgnoreCase);
                format = DefaultFormat;
            }
            if (!inEvents)
                continue;
            if (content.StartsWith("Format:", StringComparison.OrdinalIgnoreCase))
                format = content[7..].Split(',', StringSplitOptions.TrimEntries);
            else if (content.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase) &&
                ParseDialogue(content[9..].TrimStart(), format) is { } cue)
                cues.Add(cue);
        }
        return cues;
    }

    private static CueDraft? ParseDialogue(string line, string[] format)
    {
        var values = line.Split(',', format.Length);
        if (values.Length != format.Length || !format[^1].Equals("Text", StringComparison.OrdinalIgnoreCase))
            return null;

        string Field(string name, string fallback = "")
        {
            var index = Array.FindIndex(format, field => field.Equals(name, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? fallback : values[index];
        }

        if (!TryTime(Field("Start"), out var start) || !TryTime(Field("End"), out var end))
            return null;
        var text = values[^1];
        return new CueDraft(start, end, AssText.ToPlainText(text), AssText.FormatDialogue(
            Field("Layer", "0").Trim(), start, end, Field("Style"), Field("Name", Field("Actor")),
            Field("MarginL", "0"), Field("MarginR", "0"), Field("MarginV", "0"), Field("Effect"), text));
    }

    private static bool TryTime(string field, out TimeSpan time) => TimeSpan.TryParseExact(field.Trim(),
        [@"h\:mm\:ss\.ff", @"hh\:mm\:ss\.ff"], CultureInfo.InvariantCulture, out time);
}
