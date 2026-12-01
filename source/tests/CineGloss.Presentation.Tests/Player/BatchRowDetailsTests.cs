using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Running;
using CineGloss.Presentation.Player.Translation;
using Xunit;

namespace CineGloss.Presentation.Tests.Player;

public sealed class BatchRowDetailsTests
{
    private static BatchSnapshot MakeRow(
        TranslationRowKind kind,
        BatchState state,
        IReadOnlyList<BatchAttemptUsage> usages) =>
        new("1", 0, 39, kind, state, usages.Count, 40, 40, usages, TimeSpan.FromSeconds(usages.Sum(u => u.Elapsed.TotalSeconds)), [], 0);

    [Fact]
    public void Three_rows()
    {
        var retried = MakeRow(TranslationRowKind.Batch, BatchState.Succeeded,
        [
            new BatchAttemptUsage(1, false, 4000, 1800, new ChatUsage(3912, 1640, null, 2880, 1032), TimeSpan.FromSeconds(8.38)),
            new BatchAttemptUsage(2, true, 2600, 100, new ChatUsage(2504, 38, null, 2048, 456), TimeSpan.FromSeconds(1.90))
        ]);
        Assert.Equal(
            [
                new BatchDetail("耗时", "10.3 秒（重试过，含 2 次尝试）"),
                new BatchDetail("tokens", "输入 6,416（缓存命中 77%）· 输出 1,678"),
                new BatchDetail("尝试次数", "2 次，其中修补 1 次")
            ],
            BatchRowDetails.For(retried));

        var single = MakeRow(TranslationRowKind.Batch, BatchState.Succeeded,
        [
            new BatchAttemptUsage(1, false, 4000, 1800, new ChatUsage(3912, 1640, null, null, null), TimeSpan.FromSeconds(8.4))
        ]);
        Assert.Equal(
            [
                new BatchDetail("耗时", "8.4 秒"),
                new BatchDetail("tokens", "输入 3,912 · 输出 1,640"),
                new BatchDetail("尝试次数", "1 次")
            ],
            BatchRowDetails.For(single));

        var noUsage = MakeRow(TranslationRowKind.Batch, BatchState.Succeeded,
        [
            new BatchAttemptUsage(1, false, 4000, 1800, null, TimeSpan.FromSeconds(3.0))
        ]);
        Assert.Equal("服务没有返回用量", BatchRowDetails.For(noUsage)[1].Value);

        Assert.Empty(BatchRowDetails.For(MakeRow(TranslationRowKind.Batch, BatchState.Waiting, [])));
        Assert.Empty(BatchRowDetails.For(MakeRow(TranslationRowKind.Cached, BatchState.Cached, [])));
    }
}
