using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;

namespace CineGloss.Presentation.Text;

public static class ReferenceText
{
    public const string NoChinese = "没有中文字幕，不使用参考";
    public const string Disable = "不使用参考";
    public const string DisableAside = "按原来的方式翻译";
    public const string NoteOff = DisableAside;
    public const string NoteNormal = "沿用官方说法，只在对不上英文时自己翻";
    public const string NoteTraditionalSuffix = "；繁体参考会改成简体和大陆用法";
    public const string NoteTimingMismatch = "参考未使用：时间对不上（外挂字幕和视频错开太多）。可以换一条轨，或选“不使用参考”。";
    public const string NoteReadFailed = "参考未使用：读取失败";
    public const string StartTimingMismatchToast = "参考未使用：时间对不上，这次按原来的方式翻译";
    public const string TitleChangedReference = "已翻译（来自旧配置：换了参考译文，点“重新翻译”才按新参考翻译）";
    public const string TitleTranslatedWithoutReference = "已翻译（来自旧配置：翻译时未带参考，想要带参考的版本，点“重新翻译”）";
    public const string AutoSuffix = " · 自动选择";

    public static string Name(SubtitleTrack track, ReferenceKind kind)
    {
        if (!string.IsNullOrWhiteSpace(track.Title))
            return track.Title;
        return kind switch
        {
            ReferenceKind.Traditional => "繁体中文",
            ReferenceKind.Bilingual => "中英双语",
            _ => "简体中文",
        };
    }

    public static string TrackLabel(SubtitleTrack track, ReferenceKind kind) =>
        $"{Name(track, kind)} · {(track.IsExternal ? "外挂" : "内封")}";

    public static string MenuLabel(ReferenceCandidate candidate)
    {
        var count = candidate.CueCount is { } cues ? FormattableString.Invariant($"{cues} 条") : "读取失败";
        return $"{TrackLabel(candidate.Track, candidate.Kind)} · {count}";
    }

    public static string Aside(ReferenceKind kind, bool isAuto)
    {
        var type = kind switch
        {
            ReferenceKind.Traditional => "繁体",
            ReferenceKind.Bilingual => "中英双语",
            _ => "简体",
        };
        return isAuto ? type + AutoSuffix : type;
    }

    public static string SelectToast(string? name, bool alreadyTranslated) => (name, alreadyTranslated) switch
    {
        (null, true) => "已改为不使用参考：点“重新翻译”才会按新设置翻译",
        (null, false) => "不使用参考，下次开始翻译时生效",
        (_, true) => "换了参考译文：点“重新翻译”才会按新参考翻译",
        _ => $"参考译文：{name}，下次开始翻译时生效",
    };
}
