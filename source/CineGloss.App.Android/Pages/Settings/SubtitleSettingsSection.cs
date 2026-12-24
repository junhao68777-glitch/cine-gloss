using Android.Content;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class SubtitleSettingsSection : FrameLayout
{
    private static readonly string[] Sizes = ["小", "中", "大", "特大"];
    private static readonly string[] Offsets = ["标准", "较高", "更高"];
    private static readonly string[] Placements = ["跟随控制栏", "常驻"];
    private static readonly string[] OriginalTranslations = ["模糊遮挡", "按需显示"];

    public SubtitleSettingsSection(Context context, ISettingsStore settings) : base(context)
    {
        var group = new SettingsGroup(context);
        var current = settings.Current.Subtitle;
        group.AddChoiceRow("原文字号", "横屏字幕和竖屏字幕列表一起变", Sizes, (int)current.OriginalSize,
            index => settings.Update(s => s with { Subtitle = s.Subtitle with { OriginalSize = (SubtitleTextSize)index } }));
        group.AddChoiceRow("译文字号", null, Sizes, (int)current.TranslationSize,
            index => settings.Update(s => s with { Subtitle = s.Subtitle with { TranslationSize = (SubtitleTextSize)index } }));
        group.AddChoiceRow("字幕离底部的距离", "只对横屏有效", Offsets, (int)current.BottomOffset,
            index => settings.Update(s => s with { Subtitle = s.Subtitle with { BottomOffset = (SubtitleBottomOffset)index } }));
        group.AddToggleRow("竖屏时画面上也显示字幕", "只显示原文，译文在下面的列表里", current.ShowOnPortraitVideo,
            value => settings.Update(s => s with { Subtitle = s.Subtitle with { ShowOnPortraitVideo = value } }));
        group.AddChoiceRow("原文模式下的译文", "模糊遮挡：点模糊的译文变清楚；按需显示：点“译”才出现",
            OriginalTranslations, (int)current.OriginalModeTranslation,
            index => settings.Update(s => s with { Subtitle = s.Subtitle with { OriginalModeTranslation = (OriginalModeTranslation)index } }));
        group.AddToggleRow("手动暂停时自动显示译文", "只显示原文时，手动暂停后当前句的译文自动显示",
            current.ShowTranslationOnManualPause,
            value => settings.Update(s => s with { Subtitle = s.Subtitle with { ShowTranslationOnManualPause = value } }));
        group.AddToggleRow("显示句子条", "在进度条下方按句显示前后约 1 分钟的字幕，点一下跳到该句", current.ShowCueStrip,
            value => settings.Update(s => s with { Subtitle = s.Subtitle with { ShowCueStrip = value } }));
        group.AddChoiceRow("句子条位置", "“常驻”只对横屏有效", Placements, (int)current.CueStripPlacement,
            index => settings.Update(s => s with { Subtitle = s.Subtitle with { CueStripPlacement = (CueStripPlacement)index } }));
        AddView(group, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
