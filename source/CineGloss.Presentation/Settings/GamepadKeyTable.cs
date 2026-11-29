using CineGloss.Core.Input;
using static CineGloss.Core.Input.GamepadControl;

namespace CineGloss.Presentation.Settings;

public sealed record GamepadKeyRow(IReadOnlyList<GamepadControl> Controls, string Keys, string Action);
public sealed record GamepadKeySection(string Title, string? Note, IReadOnlyList<GamepadKeyRow> Rows);

public static class GamepadKeyTable
{
    private const string SharedPlayerNote = "其余按键同观看状态；右摇杆只在观看状态可用。";
    private static readonly GamepadControl[] Directions = [DPadUp, DPadDown, DPadLeft, DPadRight, LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight];

    public static IReadOnlyList<GamepadKeySection> Sections { get; } = Array.AsReadOnly(new[]
    {
        Section("播放页：观看状态", null,
            Row("A", "显示 / 隐藏当前句译文", A),
            Row("B", "返回：依次关闭释义卡片 → 菜单 → 右侧面板 → 退出播放页", B),
            Row("X", "播放 / 暂停", X),
            Row("Y", "切换显示模式：原文 → 双语 → 译文 → 原文", Y),
            Row("方向键 ← →", "上一句 / 下一句", DPadLeft, DPadRight),
            Row("方向键 ↑ ↓", "音量加 / 减", DPadUp, DPadDown),
            Row("LB / RB", "快退 / 快进 10 秒", LeftShoulder, RightShoulder),
            Row("LT", "重播当前句", LeftTrigger),
            Row("RT", "按住时 2 倍速，松开恢复原倍速", RightTrigger),
            Row("右摇杆", "移动查词光标"),
            Row("按下右摇杆", "光标可见时左键单击，隐藏时跳到首词", RightThumb),
            Row("≡ 菜单键", "调出控制栏，进入菜单状态", Menu),
            Row("⧉ 视图键", "打开 / 关闭右侧面板", View),
            Row("左摇杆", "观看状态下不响应；菜单状态和面板里等同方向键"),
            Row("Xbox 键", "留给系统")),
        Section("播放页：菜单状态（按 ≡ 后）", SharedPlayerNote,
            Row("方向键 / 左摇杆", "在控制栏按钮之间移动焦点；菜单打开时在菜单项之间移动；按住连发", Directions),
            Row("A", "按下焦点所在的按钮或菜单项", A),
            Row("B", "关闭打开的菜单；没有菜单时回到观看状态（右侧面板开着时回到面板）", B),
            Row("≡ 菜单键", "回到观看状态（右侧面板开着时回到面板）", Menu)),
        Section("播放页：右侧面板", SharedPlayerNote,
            Row("方向键 / 左摇杆", "在面板内移动焦点；按住连发", Directions),
            Row("A", "确认；字幕列表里跳到选中的句子", A),
            Row("B", "关闭面板", B),
            Row("LB / RB", "切换“字幕列表”和“翻译过程”", LeftShoulder, RightShoulder)),
        Section("浏览页", null,
            Row("方向键 / 左摇杆", "移动焦点", Directions),
            Row("A", "确认", A),
            Row("B", "返回上一层", B),
            Row("X", "当前项的更多操作（如删除观看记录、重新匹配资料）", X),
            Row("Y", "搜索", Y),
            Row("LB / RB", "切换左侧导航的上一项 / 下一项；在剧集详情页切换季", LeftShoulder, RightShoulder),
            Row("≡ 菜单键", "打开设置", Menu))
    });

    private static GamepadKeySection Section(string title, string? note, params GamepadKeyRow[] rows) =>
        new(title, note, Array.AsReadOnly(rows));

    private static GamepadKeyRow Row(string keys, string action, params GamepadControl[] controls) =>
        new(Array.AsReadOnly(controls), keys, action);
}
