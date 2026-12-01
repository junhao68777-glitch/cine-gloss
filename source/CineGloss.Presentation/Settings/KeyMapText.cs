using System.Globalization;
using CineGloss.Core.Input;

namespace CineGloss.Presentation.Settings;

/// <summary>A callout on the gamepad diagram (UX-KEY-09); <see cref="Action"/> is null when the button is unassigned.</summary>
public sealed record GamepadCallout(string Id, GamepadControl Control, string Key, string? Action, string? LockReason);

/// <summary>A row of the keyboard list under the keyboard diagram (UX-KEY-11).</summary>
public sealed record KeyboardKeyRow(string Action, string Keys, string? LockReason);

/// <summary>
/// Text for the read-only key map in settings → 键位: the player's watch-state gamepad buttons and keyboard shortcuts,
/// read from the default bindings so the diagrams always show what the player does.
/// </summary>
public static class KeyMapText
{
    private static readonly (string Id, GamepadControl Control, string Key)[] CalloutOrder =
    [
        ("lt", GamepadControl.LeftTrigger, "LT"), ("lb", GamepadControl.LeftShoulder, "LB"), ("l3", GamepadControl.LeftThumb, "L3"),
        ("du", GamepadControl.DPadUp, "↑"), ("dl", GamepadControl.DPadLeft, "←"), ("dd", GamepadControl.DPadDown, "↓"),
        ("dr", GamepadControl.DPadRight, "→"),
        ("rt", GamepadControl.RightTrigger, "RT"), ("rb", GamepadControl.RightShoulder, "RB"), ("y", GamepadControl.Y, "Y"),
        ("b", GamepadControl.B, "B"), ("a", GamepadControl.A, "A"), ("x", GamepadControl.X, "X"), ("r3", GamepadControl.RightThumb, "R3"),
        ("view", GamepadControl.View, "⧉"), ("menu", GamepadControl.Menu, "≡")
    ];

    private static readonly Dictionary<GamepadControl, string> GamepadLocks = new()
    {
        [GamepadControl.B] = "B 是返回键，固定不变",
        [GamepadControl.Menu] = "≡ 用来调出控制栏，固定不变"
    };

    private static readonly InputKey[] KeyboardOrder =
    [
        InputKey.Space, InputKey.A, InputKey.D, InputKey.S, InputKey.R, InputKey.T, InputKey.M, InputKey.L,
        InputKey.Left, InputKey.Right, InputKey.Up, InputKey.Down, InputKey.F, InputKey.Escape
    ];

    public static IReadOnlyList<GamepadCallout> GamepadCallouts { get; } = BuildCallouts();

    public static IReadOnlyList<KeyboardKeyRow> KeyboardRows { get; } = BuildKeyboardRows();

    /// <summary>The short name printed on a keyboard key in the diagram, or null when the key does nothing.</summary>
    public static string? KeyboardShortLabel(InputKey key) =>
        KeyboardBindings.Default.TryGetValue(new KeyChord(key), out var command) ? ShortName(command.Action) : null;

    public static string KeyName(InputKey key) => key switch
    {
        InputKey.Space => "空格",
        InputKey.Left => "←",
        InputKey.Right => "→",
        InputKey.Up => "↑",
        InputKey.Down => "↓",
        InputKey.Escape => "Esc",
        _ => key.ToString()
    };

    /// <summary>The name of what a watch-state button or a shortcut does; A's Confirm there reveals the line translation.</summary>
    public static string ActionName(InputCommand command) => command.Action switch
    {
        InputAction.TogglePlay => "播放 / 暂停",
        InputAction.Confirm or InputAction.ShowLineTranslation => "显示 / 模糊译文",
        InputAction.Back => "返回",
        InputAction.CycleSubtitleMode => "切换显示模式",
        InputAction.PreviousCue => "上一句",
        InputAction.NextCue => "下一句",
        InputAction.RaiseVolume => "音量 +",
        InputAction.LowerVolume => "音量 −",
        InputAction.SeekBack => string.Create(CultureInfo.InvariantCulture, $"快退 {command.Amount} 秒"),
        InputAction.SeekForward => string.Create(CultureInfo.InvariantCulture, $"快进 {command.Amount} 秒"),
        InputAction.ReplayCue => "重播当前句",
        InputAction.ToggleCueLoop => "循环当前句",
        InputAction.TemporarySpeedUp => "按住 2 倍速",
        InputAction.ToggleControls => "调出控制栏",
        InputAction.ToggleSidePanel => "右侧面板",
        InputAction.PointFirstWord => "查词单击",
        InputAction.ToggleFullScreen => "全屏",
        InputAction.OpenFile => "打开文件",
        InputAction.Search => "搜索",
        _ => command.Action.ToString()
    };

    private static string ShortName(InputAction action) => action switch
    {
        InputAction.TogglePlay => "播放 / 暂停",
        InputAction.PreviousCue => "上一句",
        InputAction.NextCue => "下一句",
        InputAction.ReplayCue => "重播",
        InputAction.ToggleCueLoop => "循环",
        InputAction.ShowLineTranslation => "译文",
        InputAction.CycleSubtitleMode => "模式",
        InputAction.ToggleSidePanel => "面板",
        InputAction.SeekBack => "快退",
        InputAction.SeekForward => "快进",
        InputAction.RaiseVolume => "音量+",
        InputAction.LowerVolume => "音量−",
        InputAction.ToggleFullScreen => "全屏",
        InputAction.Back => "返回",
        _ => ActionName(new InputCommand(action))
    };

    private static GamepadCallout[] BuildCallouts() => CalloutOrder
        .Select(c => new GamepadCallout(c.Id, c.Control, c.Key,
            GamepadBindings.Default.TryGetValue((InputContext.PlayerWatch, c.Control), out var binding) ? ActionName(binding.Command) : null,
            GamepadLocks.GetValueOrDefault(c.Control)))
        .ToArray();

    private static KeyboardKeyRow[] BuildKeyboardRows()
    {
        var rows = new List<KeyboardKeyRow>();
        foreach (var key in KeyboardOrder)
        {
            if (!KeyboardBindings.Default.TryGetValue(new KeyChord(key), out var command))
                continue;
            rows.Add(new KeyboardKeyRow(ActionName(command), KeyName(key),
                command.Action == InputAction.Back ? "Esc 是返回键，固定不变" : null));
        }
        foreach (var (chord, command) in KeyboardBindings.Default.Where(pair => pair.Key.Control).OrderBy(pair => pair.Value.Action == InputAction.Search))
            rows.Add(new KeyboardKeyRow(ActionName(command), "Ctrl+" + KeyName(chord.Key), "固定不变"));
        rows.Add(new KeyboardKeyRow("全屏（鼠标）", "双击画面", "固定不变"));
        return [.. rows];
    }
}
