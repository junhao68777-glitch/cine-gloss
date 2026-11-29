using CineGloss.Core.Input;
using CineGloss.Presentation.Settings;
using static CineGloss.Core.Input.GamepadControl;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class GamepadKeyTableTests
{
    [Fact]
    public void Watch_section_covers_every_watch_binding()
    {
        var watch = GamepadKeyTable.Sections[0];
        Assert.Equal("播放页：观看状态", watch.Title);
        Assert.Equal(Bound(InputContext.PlayerWatch), Controls(watch));
    }

    [Fact]
    public void Other_sections_list_their_keys()
    {
        GamepadControl[] navigation = [DPadUp, DPadDown, DPadLeft, DPadRight, LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight, A, B];
        Assert.Equal(navigation.Append(Menu).Order().ToArray(), Controls(Section("播放页：菜单状态（按 ≡ 后）")));
        Assert.Equal(navigation.Concat([LeftShoulder, RightShoulder]).Order().ToArray(), Controls(Section("播放页：右侧面板")));
        Assert.Equal(Bound(InputContext.Browse), Controls(Section("浏览页")));
    }

    [Theory]
    [InlineData(InputContext.PlayerMenu, "播放页：菜单状态（按 ≡ 后）")]
    [InlineData(InputContext.PlayerPanel, "播放页：右侧面板")]
    public void Sections_cover_every_changed_binding(InputContext context, string title)
    {
        var changed = Bound(context).Where(control =>
            Enum.GetValues<GamepadEdge>().Any(edge => GamepadBindings.Resolve(context, new(control, edge)) !=
                GamepadBindings.Resolve(InputContext.PlayerWatch, new(control, edge))));
        var listed = Controls(Section(title));
        Assert.All(changed, control => Assert.Contains(control, listed));
    }

    [Fact]
    public void Rows_use_design_wording()
    {
        var watch = GamepadKeyTable.Sections[0];
        Assert.Equal("显示 / 隐藏当前句译文", Assert.Single(watch.Rows, row => row.Controls.Contains(A)).Action);
        Assert.Equal("按住时 2 倍速，松开恢复原倍速", Assert.Single(watch.Rows, row => row.Controls.Contains(RightTrigger)).Action);
        var browse = Section("浏览页");
        Assert.Equal("当前项的更多操作（如删除观看记录、重新匹配资料）", Assert.Single(browse.Rows, row => row.Controls.Contains(X)).Action);
        Assert.Equal("搜索", Assert.Single(browse.Rows, row => row.Controls.Contains(Y)).Action);
        Assert.Equal("切换左侧导航的上一项 / 下一项；在剧集详情页切换季", Assert.Single(browse.Rows, row => row.Controls.Contains(LeftShoulder)).Action);
    }

    [Fact]
    public void Right_stick_row_has_no_controls() =>
        Assert.Empty(Assert.Single(GamepadKeyTable.Sections[0].Rows, row => row.Keys == "右摇杆").Controls);

    private static GamepadKeySection Section(string title) => Assert.Single(GamepadKeyTable.Sections, section => section.Title == title);

    private static GamepadControl[] Bound(InputContext context) =>
        GamepadBindings.Default.Keys.Where(key => key.Context == context).Select(key => key.Control).Order().ToArray();

    private static GamepadControl[] Controls(GamepadKeySection section) =>
        section.Rows.SelectMany(row => row.Controls).Distinct().Order().ToArray();
}
