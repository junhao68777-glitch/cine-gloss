using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class RequestTraceViewModelTests
{
    [Fact]
    public async Task Source_filters_and_header()
    {
        var store = new MemoryRequestTraceStore();
        store.Save(TraceSamples.Success());
        store.Save(TraceSamples.WithReference());
        var vm = new RequestTraceViewModel(store);
        await vm.LoadAsync(new TraceTarget([1L, 2L]), TestContext.Current.CancellationToken);

        Assert.True(vm.HasReference);
        Assert.Contains("参考：简体中文 · 内封", vm.HeaderLine);
        Assert.Equal(("沿用官方 1", "自己翻 1", "未标注 1"), (vm.OfficialLabel, vm.OwnLabel, vm.UnmarkedLabel));
        vm.Filter = CueFilter.Official;
        Assert.Equal("沿用官方", Assert.Single(vm.VisibleRows).SourceTag);
        vm.SelectedAttempt = 0;
        Assert.False(vm.HasReference);
    }

    [Fact]
    public async Task Loads_attempts_and_switches()
    {
        var store = new MemoryRequestTraceStore();
        var (first, second) = TraceSamples.RepairFirst();
        store.Save(first);
        store.Save(second);

        var vm = new RequestTraceViewModel(store);
        await vm.LoadAsync(new TraceTarget([1L, 2L]), TestContext.Current.CancellationToken);

        Assert.Null(vm.LoadError);
        Assert.False(vm.IsSeries);
        Assert.Equal(["第 1 次", "第 2 次 · 修补"], vm.Attempts.Select(a => a.Label));
        Assert.Equal(["warn", "ok"], vm.Attempts.Select(a => a.DotStyle));
        Assert.Equal(["2 / 3 合格", "1 / 1 合格"], vm.Attempts.Select(a => a.Summary));
        Assert.Equal(1, vm.SelectedAttempt);
        Assert.Equal("第 1 批 · 第 11–14 条", vm.HeaderTitle);
        Assert.Contains("第 5 季第 4 集", vm.HeaderLine);
        Assert.Contains("向后的批次", vm.HeaderLine);

        var secondInputNote = vm.Stats[3].Note;
        vm.Filter = CueFilter.Attention;
        vm.SelectedAttempt = 0;

        Assert.NotEqual(secondInputNote, vm.Stats[3].Note);
        Assert.Equal(CueFilter.All, vm.Filter);
    }

    [Fact]
    public async Task Missing_file_sets_load_error()
    {
        var store = new MemoryRequestTraceStore();
        store.Missing.Add(99L);

        var vm = new RequestTraceViewModel(store);
        await vm.LoadAsync(new TraceTarget([99L]), TestContext.Current.CancellationToken);

        Assert.Equal("这次请求的记录读不到，可能已被删除。", vm.LoadError);
    }

    [Fact]
    public async Task Series_record_uses_result_tab()
    {
        var store = new MemoryRequestTraceStore();
        store.Save(TraceSamples.Series());

        var vm = new RequestTraceViewModel(store);
        await vm.LoadAsync(new TraceTarget([1L]), TestContext.Current.CancellationToken);

        Assert.Null(vm.LoadError);
        Assert.True(vm.IsSeries);
        Assert.Equal("生成结果", vm.CompareTabLabel);
        Assert.Equal("剧集背景 · 权力的游戏", vm.HeaderTitle);
        var attempt = Assert.Single(vm.Attempts);
        Assert.Equal("", attempt.Summary);
        Assert.NotNull(vm.SeriesResult);
        Assert.Equal(2, vm.SeriesResult.SearchLines.Count);
    }
}
