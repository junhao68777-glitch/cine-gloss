using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CineGloss.Core.Subtitles;

public static partial class AssText
{
    [GeneratedRegex(@"\\p(-?[0-9]+)")]
    private static partial Regex DrawingTag();

    public static string ToPlainText(string assText)
    {
        var text = assText.ReplaceLineEndings("\n");
        var result = new StringBuilder(text.Length);
        var drawing = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{' && text.IndexOf('}', i + 1) is var end && end >= 0)
            {
                foreach (Match match in DrawingTag().Matches(text.Substring(i + 1, end - i - 1)))
                    drawing = match.Groups[1].ValueSpan.TrimStart('-').IndexOfAnyExcept('0') >= 0;
                i = end;
                continue;
            }
            if (drawing)
                continue;
            if (text[i] == '\\' && i + 1 < text.Length && text[i + 1] is 'n' or 'N' or 'h')
                result.Append(text[++i] == 'h' ? ' ' : '\n');
            else
                result.Append(text[i]);
        }
        return result.ToString();
    }

    public static string FormatTime(TimeSpan time)
    {
        var centiseconds = Math.Max(0, time.Ticks) / (TimeSpan.TicksPerMillisecond * 10);
        return string.Create(CultureInfo.InvariantCulture,
            $"{centiseconds / 360000}:{centiseconds / 6000 % 60:00}:{centiseconds / 100 % 60:00}.{centiseconds % 100:00}");
    }

    public static string FormatDialogue(string layer, TimeSpan start, TimeSpan end, string style, string name,
        string marginL, string marginR, string marginV, string effect, string text) =>
        $"Dialogue: {layer},{FormatTime(start)},{FormatTime(end)},{style},{name},{marginL},{marginR},{marginV},{effect},{text}";
}
