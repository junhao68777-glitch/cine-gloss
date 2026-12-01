using CineGloss.Core.Input;
using CineGloss.Presentation.Settings;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class KeyMapTextTests
{
    [Fact]
    public void Gamepad_callouts_follow_the_watch_bindings()
    {
        var callouts = KeyMapText.GamepadCallouts.ToDictionary(c => c.Id);
        Assert.Equal(16, callouts.Count);
        Assert.Equal("显示 / 模糊译文", callouts["a"].Action);
        Assert.Equal("播放 / 暂停", callouts["x"].Action);
        Assert.Equal("上一句", callouts["lb"].Action);
        Assert.Equal("下一句", callouts["rb"].Action);
        Assert.Equal("快退 10 秒", callouts["dl"].Action);
        Assert.Equal("快进 10 秒", callouts["dr"].Action);
        Assert.Equal("按住 2 倍速", callouts["rt"].Action);
        Assert.Equal("查词单击", callouts["r3"].Action);
        Assert.Null(callouts["l3"].Action);
        Assert.NotNull(callouts["b"].LockReason);
        Assert.NotNull(callouts["menu"].LockReason);
        Assert.Null(callouts["y"].LockReason);
    }

    [Fact]
    public void Keyboard_rows_list_shortcuts_then_fixed_keys()
    {
        var rows = KeyMapText.KeyboardRows;
        Assert.Equal(new KeyboardKeyRow("播放 / 暂停", "空格", null), rows[0]);
        Assert.Contains(new KeyboardKeyRow("快退 5 秒", "←", null), rows);
        Assert.NotNull(rows.Single(r => r.Keys == "Esc").LockReason);
        Assert.Equal(["Ctrl+O", "Ctrl+F", "双击画面"], rows.TakeLast(3).Select(r => r.Keys));
        Assert.Equal(17, rows.Count);
    }

    [Fact]
    public void Keyboard_short_labels_name_bound_keys_only()
    {
        Assert.Equal("译文", KeyMapText.KeyboardShortLabel(InputKey.T));
        Assert.Equal("返回", KeyMapText.KeyboardShortLabel(InputKey.Escape));
        Assert.Null(KeyMapText.KeyboardShortLabel(InputKey.O));
    }
}
