using System.Text.Json;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class CueComparisonTests
{
    [Fact]
    public void Rows_list_reference_lines_and_source()
    {
        var rows = CueComparison.Build(TraceSamples.WithReference()).Items;

        Assert.Equal([("rid 31", "你好")], rows[0].ReferenceLines);
        Assert.Equal(("沿用官方", "official"), (rows[0].SourceTag, rows[0].SourceStyle));
        Assert.True(rows[1].ShowNoReference);
        Assert.Equal(("自己翻", "own"), (rows[1].SourceTag, rows[1].SourceStyle));
        Assert.Equal(("未标注", "unk"), (rows[2].SourceTag, rows[2].SourceStyle));
        Assert.All(CueComparison.Build(TraceSamples.Success()).Items, row =>
        {
            Assert.Empty(row.ReferenceLines);
            Assert.False(row.ShowNoReference);
            Assert.Null(row.SourceTag);
            Assert.Empty(row.SourceStyle);
        });
    }

    [Fact]
    public void Rows_merge_items_reports_and_not_sent()
    {
        var (first, _) = TraceSamples.RepairFirst();
        var (before, items, after, groupLabel) = CueComparison.Build(first);

        Assert.Equal(2, before.Count);
        Assert.Single(after);
        Assert.Equal(["11", "12", "13", "14"], items.Select(r => r.Number));

        Assert.Equal("未发送", items[2].ResultText);
        Assert.Equal("不含字母（如只有音乐符号），直接用原文作译文", items[2].ResultNote);

        Assert.Equal("缺失", items[3].ResultText);
        Assert.Equal("回复里没有这一条，转入第 2 次修补请求", items[3].ResultNote);
        Assert.Equal(CueRowTone.Missing, items[3].Tone);

        Assert.Equal("已修复", items[1].ResultText);
        Assert.Equal(CueRowTone.Flag, items[1].Tone);

        Assert.Equal(2, items[0].Glosses.Count);
        Assert.True(items[0].Glosses[0].Unlisted);
        Assert.True(items[0].Glosses[1].Dropped);
        Assert.Contains("丢弃 1 项：b（基础词）", items[0].ResultNote);

        Assert.Equal([true, true, false, true], items.Select(r => r.NeedsAttention));
        Assert.Equal("本批 · 3 条要翻译（第 13 条未发送）", groupLabel);
    }

    [Fact]
    public void Group_label_does_not_duplicate_unit_when_more_than_five_not_sent()
    {
        var (first, _) = TraceSamples.RepairFirst();
        var notSent = Enumerable.Range(0, 6)
            .Select(i => new TraceNotSent(i, $"Line {i}", NotSentReason.AlreadyAccepted))
            .ToArray();
        var record = first with
        {
            Composition = first.Composition! with { NotSent = notSent }
        };

        var (_, _, _, groupLabel) = CueComparison.Build(record);
        Assert.Equal("本批 · 3 条要翻译（第 1、2、3、4、5 等 6 条未发送）", groupLabel);
        Assert.DoesNotContain("条 条", groupLabel);
    }

    [Fact]
    public async Task Shows_first_16_rows_then_rest()
    {
        var items = Enumerable.Range(0, 40).Select(i => new TranslationItem(i, $"Line {i}", [])).ToArray();
        var msg = TranslationRequestBuilder.BuildUserWithParts(null, [], items, []);
        var body = JsonSerializer.Serialize(new
        {
            model = "deepseek-chat",
            messages = new[]
            {
                new { role = "system", content = "sys" },
                new { role = "user", content = msg.Json }
            }
        });
        var cues = Enumerable.Range(0, 40)
            .Select(i => new TraceCue(i, i == 30 ? CueOutcome.Repaired : CueOutcome.Accepted, null, "译", i == 30 ? "译\n文" : null, 1, 1, [], []))
            .ToArray();
        var rec = TraceSamples.Success() with
        {
            FirstCue = 0,
            LastCue = 39,
            Composition = new TraceComposition(3, msg.Json.Length, msg.Parts, []),
            Request = new TraceHttpRequest("POST", "https://api.deepseek.com/chat/completions", [], body),
            Result = new TraceResult(TraceOutcome.Succeeded, null, null, true, 40, 0, cues)
        };

        var store = new MemoryRequestTraceStore();
        store.Save(rec);
        var vm = new RequestTraceViewModel(store);
        await vm.LoadAsync(new TraceTarget([1L]), TestContext.Current.CancellationToken);

        Assert.Equal(16, vm.VisibleRows.Count);
        Assert.Equal(24, vm.HiddenCount);

        vm.Filter = CueFilter.Attention;
        Assert.Single(vm.VisibleRows);
        Assert.Equal(0, vm.HiddenCount);

        vm.Filter = CueFilter.All;
        vm.ShowAll();
        Assert.Equal(40, vm.VisibleRows.Count);
        Assert.Equal(0, vm.HiddenCount);
    }
}
