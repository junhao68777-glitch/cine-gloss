using System.Globalization;
using System.Text.RegularExpressions;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Subtitles.Text;

public static partial class SrtParser
{
    [GeneratedRegex(@"^(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})\s*-->\s*(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})", RegexOptions.CultureInvariant)]
    private static partial Regex TimeLine();

    public static IReadOnlyList<CueDraft> Parse(string text)
    {
        var lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var cues = new List<CueDraft>();
        for (var first = 0; first < lines.Length;)
        {
            if (string.IsNullOrWhiteSpace(lines[first]))
            {
                first++;
                continue;
            }
            var end = first + 1;
            while (end < lines.Length && !string.IsNullOrWhiteSpace(lines[end]))
                end++;
            for (var i = first; i < end - 1; i++)
            {
                var match = TimeLine().Match(lines[i]);
                if (!match.Success || !TryTime(match.Groups, 1, out var start) || !TryTime(match.Groups, 5, out var finish))
                    continue;
                cues.Add(new CueDraft(start, finish, string.Join('\n', lines, i + 1, end - i - 1), null));
                break;
            }
            first = end;
        }
        return cues;
    }

    private static bool TryTime(GroupCollection groups, int i, out TimeSpan time)
    {
        time = default;
        if (!int.TryParse(groups[i].ValueSpan, CultureInfo.InvariantCulture, out var hours) ||
            !int.TryParse(groups[i + 1].ValueSpan, CultureInfo.InvariantCulture, out var minutes) ||
            !int.TryParse(groups[i + 2].ValueSpan, CultureInfo.InvariantCulture, out var seconds) ||
            !int.TryParse(groups[i + 3].ValueSpan, CultureInfo.InvariantCulture, out var fraction))
            return false;
        var milliseconds = groups[i + 3].Length switch { 1 => fraction * 100, 2 => fraction * 10, _ => fraction };
        time = new TimeSpan(0, hours, minutes, seconds, milliseconds);
        return true;
    }
}
