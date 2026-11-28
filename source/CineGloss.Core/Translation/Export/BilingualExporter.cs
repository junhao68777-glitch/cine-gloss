using System.Globalization;
using System.Text;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Export;

public sealed record ExportFile(string SuggestedName, string Extension, string Content);

public static class BilingualExporter
{
    private const string NewLine = "\r\n";
    private static readonly string AssHeader = """
        [Script Info]
        ScriptType: v4.00+
        PlayResX: 1920
        PlayResY: 1080

        [V4+ Styles]
        Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
        Style: Default,Microsoft YaHei,64,&H00FFFFFF,&H000000FF,&H00000000,&H80000000,0,0,0,0,100,100,0,0,1,3,1,2,40,40,40,1
        Style: CG-Translation,Microsoft YaHei,52,&H00FFFFFF,&H000000FF,&H00000000,&H80000000,0,0,0,0,100,100,0,0,1,3,1,2,40,40,40,1

        [Events]
        Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
        """.ReplaceLineEndings(NewLine) + NewLine;

    public static string ToSrt(IReadOnlyList<Cue> cues, IReadOnlyDictionary<int, CueResult> results)
    {
        var text = new StringBuilder();
        for (var i = 0; i < cues.Count; i++)
        {
            var cue = cues[i];
            text.Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(NewLine)
                .Append(SrtTime(cue.Start)).Append(" --> ").Append(SrtTime(cue.End)).Append(NewLine)
                .Append(cue.Text.ReplaceLineEndings(NewLine)).Append(NewLine);
            if (results.TryGetValue(cue.Index, out var result) && !string.IsNullOrWhiteSpace(result.Translation))
                text.Append(result.Translation.ReplaceLineEndings(NewLine)).Append(NewLine);
            text.Append(NewLine);
        }
        return text.ToString();
    }

    public static string ToAss(IReadOnlyList<Cue> cues, IReadOnlyDictionary<int, CueResult> results, bool sourceIsAss)
    {
        var text = new StringBuilder(AssHeader);
        foreach (var cue in cues)
        {
            var dialogue = sourceIsAss && cue.RawAss is { Length: > 0 } raw ? raw :
                AssText.FormatDialogue("0", cue.Start, cue.End, "Default", "", "0", "0", "0", "", AssLine(cue.Text));
            text.Append(dialogue);
            if (results.TryGetValue(cue.Index, out var result) && !string.IsNullOrWhiteSpace(result.Translation))
                text.Append(@"\N{\rCG-Translation}").Append(AssLine(result.Translation));
            text.Append(NewLine);
        }
        return text.ToString();
    }

    private static string AssLine(string text) => text.Replace('{', '｛').Replace('}', '｝').ReplaceLineEndings(@"\N");

    private static string SrtTime(TimeSpan time)
    {
        time = time < TimeSpan.Zero ? TimeSpan.Zero : time;
        return FormattableString.Invariant($"{time.Days * 24 + time.Hours:00}:{time.Minutes:00}:{time.Seconds:00},{time.Milliseconds:000}");
    }
}
