using Android.Content;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class PlaybackSettingsSection : FrameLayout
{
    private static readonly string[] DoubleTapOptions = ["上一句 / 下一句", "后退 / 前进 10 秒"];
    private static readonly string[] WatchedOptions = ["最后 3%", "最后 5%", "最后 10%"];
    private static readonly int[] WatchedPercents = [3, 5, 10];

    public PlaybackSettingsSection(Context context, ISettingsStore settings) : base(context)
    {
        var group = new SettingsGroup(context);
        var current = settings.Current.Playback;
        group.AddChoiceRow("双击画面左右两侧", "双击中间始终是播放 / 暂停", DoubleTapOptions, (int)current.DoubleTapSides,
            index => settings.Update(s => s with { Playback = s.Playback with { DoubleTapSides = (DoubleTapSides)index } }));
        group.AddToggleRow("用滑动调亮度和音量", "亮度只影响播放页，退出后恢复系统亮度", current.SwipeAdjustsLevels,
            value => settings.Update(s => s with { Playback = s.Playback with { SwipeAdjustsLevels = value } }));
        var watchedIndex = Math.Max(0, Array.IndexOf(WatchedPercents, current.WatchedThresholdPercent));
        group.AddChoiceRow("播到多少算看完", null, WatchedOptions, watchedIndex,
            index => settings.Update(s => s with { Playback = s.Playback with { WatchedThresholdPercent = WatchedPercents[index] } }));
        AddView(group, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
