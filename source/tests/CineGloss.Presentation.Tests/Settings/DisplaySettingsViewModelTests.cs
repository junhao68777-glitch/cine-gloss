using CineGloss.Core.Playback;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class DisplaySettingsViewModelTests
{
    private static readonly ConnectedDisplay Laptop = new("SDC4188", "内置屏幕", 2560, 1600, 165, DisplayConnection.Internal, false, false);
    private static readonly ConnectedDisplay Projector = new("HEC0089", "HISENSE", 3840, 2160, 60, DisplayConnection.Hdmi, false, true);

    [Fact]
    public void Rows_describe_each_connected_screen()
    {
        var hdrMonitor = new ConnectedDisplay("DEL41A2", "DELL U2723QE", 3840, 2160, 60, DisplayConnection.DisplayPort, true, false);
        var vm = new DisplaySettingsViewModel(new MemorySettings(), new Catalog(Laptop, Projector, hdrMonitor));

        var rows = vm.LoadRows();

        Assert.Equal(["2560 × 1600 · 165 Hz · 内置", "3840 × 2160 · 60 Hz · HDMI", "3840 × 2160 · 60 Hz · DisplayPort"],
            rows.Select(row => row.Detail).ToArray());
        Assert.Equal([false, true, false], rows.Select(row => row.HasAppWindow).ToArray());
        Assert.Null(rows[0].HdrNote);
        Assert.Equal("Windows HDR 已打开：视频按 HDR 输出，这一项在关闭 HDR 后生效", rows[2].HdrNote);
        Assert.All(rows, row => Assert.Equal(DisplayKind.Monitor, row.Kind));
        Assert.Equal(["电脑显示器", "电视或投影 · BT.709", "电视或投影 · BT.2020"], vm.KindOptions.Select(option => option.Label).ToArray());
    }

    [Fact]
    public void Detail_leaves_out_unknown_parts() =>
        Assert.Equal("1920 × 1080", DisplaySettingsViewModel.Detail(Laptop with { RefreshHz = 0, Connection = DisplayConnection.Other, Width = 1920, Height = 1080 }));

    [Fact]
    public void Kind_is_saved_per_screen_and_monitor_removes_the_entry()
    {
        var store = new MemorySettings();
        var vm = new DisplaySettingsViewModel(store, new Catalog(Laptop, Projector));

        vm.SetKind(Projector.Id, DisplayKind.TvBt2020);
        Assert.Equal(DisplayKind.TvBt2020, store.Current.Playback.DisplayKindOf("HEC0089"));
        Assert.Equal(DisplayKind.Monitor, store.Current.Playback.DisplayKindOf("SDC4188"));
        Assert.Equal(DisplayKind.TvBt2020, vm.LoadRows()[1].Kind);

        vm.SetKind(Projector.Id, DisplayKind.Monitor);
        Assert.Empty(store.Current.Playback.DisplayKinds);
    }

    [Fact]
    public void Bt709_prompt_lists_the_device_settings()
    {
        var prompt = Assert.IsType<DisplaySetupPrompt>(new DisplaySettingsViewModel(new MemorySettings(), new Catalog())
            .SetupPrompt("HISENSE", DisplayKind.TvBt709));

        Assert.Equal("请在 HISENSE 的菜单里手动设置", prompt.Title);
        Assert.Contains("按电视或投影 · BT.709输出：视频按 BT.1886 伽马原样送出", prompt.Intro);
        Assert.Equal([("色彩空间", "BT.709 或“自动”"), ("伽马", "BT.1886（有的设备叫 2.4）"),
            ("画质增强", "关闭 AI 画质增强、超分辨率、动态对比度、运动补偿")], prompt.Steps);
        Assert.Null(prompt.Warning);
    }

    [Fact]
    public void Bt2020_prompt_asks_to_lock_the_color_space_and_warns()
    {
        var vm = new DisplaySettingsViewModel(new MemorySettings(), new Catalog());
        var prompt = Assert.IsType<DisplaySetupPrompt>(vm.SetupPrompt("HISENSE", DisplayKind.TvBt2020));

        Assert.Contains("BT.1886 伽马、BT.2020 色域原样送出", prompt.Intro);
        Assert.Equal(("色彩空间", "手动固定为 BT.2020，不要选“自动”"), prompt.Steps[0]);
        Assert.StartsWith("色彩空间没有固定为 BT.2020 时，视频颜色会偏淡、发灰。", prompt.Warning);
        Assert.Null(vm.SetupPrompt("HISENSE", DisplayKind.Monitor));
    }

    [Fact]
    public void Leaving_bt2020_reminds_to_reset_the_device()
    {
        var notice = Assert.IsType<DisplayRevertNotice>(
            DisplaySettingsViewModel.RevertNotice("HISENSE", DisplayKind.TvBt2020, DisplayKind.Monitor));
        Assert.Equal("如果在 HISENSE 的菜单里把色彩空间固定成了 BT.2020，记得改回“自动”。", notice.Message);
        Assert.NotNull(DisplaySettingsViewModel.RevertNotice("HISENSE", DisplayKind.TvBt2020, DisplayKind.TvBt709));
        Assert.Null(DisplaySettingsViewModel.RevertNotice("HISENSE", DisplayKind.TvBt709, DisplayKind.Monitor));
        Assert.Null(DisplaySettingsViewModel.RevertNotice("HISENSE", DisplayKind.Monitor, DisplayKind.TvBt2020));
    }

    private sealed class Catalog(params ConnectedDisplay[] displays) : IDisplayCatalog
    {
        public IReadOnlyList<ConnectedDisplay> List() => displays;
    }
}
