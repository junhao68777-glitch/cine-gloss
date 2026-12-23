using CineGloss.Core.Subtitles;

namespace CineGloss.Presentation.Text;

public static class SubtitleTrackLabel
{
    public static string Name(SubtitleTrack track)
    {
        if (!string.IsNullOrWhiteSpace(track.Title))
            return track.Title;
        if (SubtitleLanguage.IsEnglish(track.Language))
            return "英语";
        if (SubtitleLanguage.IsChinese(track.Language))
            return "中文";
        if (SubtitleLanguage.IsUnknown(track.Language))
            return "未标注语言";
        return track.Language!;
    }

    public static string Short(SubtitleTrack track) =>
        track.IsExternal
            ? $"外挂 {FormatName(track.Format).ToLowerInvariant()}"
            : $"{Name(track)} · {FormatName(track.Format)}";

    private static string FormatName(SubtitleFormat format) => format switch
    {
        SubtitleFormat.Srt => "SRT",
        SubtitleFormat.Ass => "ASS",
        SubtitleFormat.Ssa => "SSA",
        SubtitleFormat.MovText => "MP4 文字",
        SubtitleFormat.Graphic => "图形字幕，不能翻译",
        _ => format.ToString()
    };

    public static string Detail(SubtitleTrack track, int? cueCount, bool isAuto, bool failed)
    {
        var parts = new List<string>(5) { FormatName(track.Format) };
        if (track.IsServerFile)
            parts.Add($"外挂 · 服务器上的 .{FormatName(track.Format).ToLowerInvariant()}");
        else if (track.IsExternal)
            parts.Add("外挂");
        if (SubtitleTrackScorer.LooksForced(track))
            parts.Add("强制");
        if (failed)
            parts.Add("读取失败");
        else if (cueCount is { } count)
            parts.Add(FormattableString.Invariant($"{count} 条"));
        if (isAuto)
            parts.Add("自动选择");

        return string.Join(" · ", parts);
    }

    public static string Format(SubtitleTrack track, int? cueCount, bool isAuto, bool failed) =>
        $"{Name(track)} · {Detail(track, cueCount, isAuto, failed)}";
}
