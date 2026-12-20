using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Settings;

/// <summary>One connected screen in Settings → 播放 → 显示设备 (UX-SET-08).</summary>
public sealed record DisplayRow(string Id, string Name, string Detail, bool HasAppWindow, string? HdrNote, DisplayKind Kind);

/// <summary>What the user has to set on the TV or projector itself before a TV kind is applied.</summary>
public sealed record DisplaySetupPrompt(string Title, string Intro, IReadOnlyList<(string Item, string Value)> Steps, string? Warning);

/// <summary>A reminder shown after leaving the BT.2020 kind, whose device-side setting has to be undone by hand.</summary>
public sealed record DisplayRevertNotice(string Title, string Message);

/// <summary>Settings → 播放 → 显示设备 (PLY-12, UX-SET-08): one kind per connected screen, remembered by EDID model.</summary>
public sealed class DisplaySettingsViewModel(ISettingsStore settings, IDisplayCatalog displays)
{
    public const string Footnote = "按屏幕分别记住；窗口拖到另一块屏幕时，视频自动换成那块屏幕的设置。拿不准就选“电脑显示器”。";

    public IReadOnlyList<SettingOption<DisplayKind>> KindOptions { get; } = Array.AsReadOnly(new SettingOption<DisplayKind>[]
    {
        new(DisplayKind.Monitor, "电脑显示器"),
        new(DisplayKind.TvBt709, "电视或投影 · BT.709"),
        new(DisplayKind.TvBt2020, "电视或投影 · BT.2020"),
    });

    /// <summary>Reads the connected screens again; call when the section is shown.</summary>
    public IReadOnlyList<DisplayRow> LoadRows()
    {
        var playback = settings.Current.Playback;
        return displays.List()
            .Select(display => new DisplayRow(display.Id, display.Name, Detail(display), display.HasAppWindow,
                display.IsHdrEnabled ? "Windows HDR 已打开：视频按 HDR 输出，这一项在关闭 HDR 后生效" : null,
                playback.DisplayKindOf(display.Id)))
            .ToArray();
    }

    public DisplayKind KindOf(string id) => settings.Current.Playback.DisplayKindOf(id);

    public void SetKind(string id, DisplayKind kind)
    {
        if (!Enum.IsDefined(kind) || kind == KindOf(id))
            return;
        settings.Update(current =>
        {
            var kinds = new Dictionary<string, DisplayKind>(current.Playback.DisplayKinds, StringComparer.Ordinal);
            if (kind == DisplayKind.Monitor)
                kinds.Remove(id);
            else
                kinds[id] = kind;
            return current with { Playback = current.Playback with { DisplayKinds = kinds } };
        });
    }

    /// <summary>The confirmation to show before switching to <paramref name="kind"/>; null when none is needed.</summary>
    public DisplaySetupPrompt? SetupPrompt(string name, DisplayKind kind)
    {
        if (kind == DisplayKind.Monitor)
            return null;
        var bt2020 = kind == DisplayKind.TvBt2020;
        var label = KindOptions.Single(option => option.Value == kind).Label;
        return new DisplaySetupPrompt(
            $"请在 {name} 的菜单里手动设置",
            $"“{name}”将按{label}输出：视频按 BT.1886 伽马{(bt2020 ? "、BT.2020 色域" : "")}原样送出，由设备显示。下面几项要在电视或投影自己的菜单里设好，CineGloss 改不了：",
            [
                ("色彩空间", bt2020 ? "手动固定为 BT.2020，不要选“自动”" : "BT.709 或“自动”"),
                ("伽马", "BT.1886（有的设备叫 2.4）"),
                ("画质增强", "关闭 AI 画质增强、超分辨率、动态对比度、运动补偿"),
            ],
            bt2020 ? "色彩空间没有固定为 BT.2020 时，视频颜色会偏淡、发灰。这个模式下，界面里的菜单和查词卡片会偏艳，视频不受影响。" : null);
    }

    public static DisplayRevertNotice? RevertNotice(string name, DisplayKind from, DisplayKind to) =>
        from == DisplayKind.TvBt2020 && to != DisplayKind.TvBt2020
            ? new("记得改回色彩空间", $"如果在 {name} 的菜单里把色彩空间固定成了 BT.2020，记得改回“自动”。")
            : null;

    public static string Detail(ConnectedDisplay display)
    {
        var parts = new List<string>(3);
        if (display.Width > 0 && display.Height > 0)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{display.Width} × {display.Height}"));
        if (display.RefreshHz > 0)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{display.RefreshHz} Hz"));
        var connection = display.Connection switch
        {
            DisplayConnection.Internal => "内置",
            DisplayConnection.Hdmi => "HDMI",
            DisplayConnection.DisplayPort => "DisplayPort",
            _ => null
        };
        if (connection is not null)
            parts.Add(connection);
        return string.Join(" · ", parts);
    }
}
