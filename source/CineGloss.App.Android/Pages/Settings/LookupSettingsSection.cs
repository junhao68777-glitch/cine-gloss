using Android.Content;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class LookupSettingsSection : FrameLayout
{
    public LookupSettingsSection(Context context, ISettingsStore settings) : base(context)
    {
        var group = new SettingsGroup(context);
        var current = settings.Current.Lookup;
        group.AddToggleRow("标出考研词汇（橙色下划线）", string.Empty, current.MarkKaoyan,
            value => settings.Update(s => s with { Lookup = s.Lookup with { MarkKaoyan = value } }));
        group.AddToggleRow("标出六级词汇（蓝色下划线）", string.Empty, current.MarkCet6,
            value => settings.Update(s => s with { Lookup = s.Lookup with { MarkCet6 = value } }));
        group.AddToggleRow("查词时自动暂停", string.Empty, current.AutoPause,
            value => settings.Update(s => s with { Lookup = s.Lookup with { AutoPause = value } }));
        AddView(group, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
