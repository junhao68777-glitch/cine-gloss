using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class TranslationStatusCacheTests
{
    private static TranslationQueue CreateQueue(FakeChatTransport transport)
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        return new TranslationQueue(
            transport, new MemoryTranslationStore(), () => null, settings, secrets,
            new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5);
    }

    private static Cue[] MakeCues(int count) =>
        Enumerable.Range(0, count).Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i}", null)).ToArray();

    [Fact]
    public async Task Queue_change_only_recomputes_that_video()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        var calls = new Dictionary<string, int>(StringComparer.Ordinal);
        using var cache = new TranslationStatusCache(queue, id =>
        {
            calls[id] = calls.GetValueOrDefault(id) + 1;
            return new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, false);
        });

        _ = cache.Of("m1");
        _ = cache.Of("m2");
        _ = cache.Of("m1");
        _ = cache.Of("m2");
        Assert.Equal(1, calls["m1"]);
        Assert.Equal(1, calls["m2"]);

        var req = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false);
        queue.Start(req);
        _ = cache.Of("m1");
        _ = cache.Of("m2");
        Assert.Equal(2, calls["m1"]);
        Assert.Equal(1, calls["m2"]);

        await queue.StopAndWaitAsync(req.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Change_during_compute_is_not_cached()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        var calls = 0;
        TranslationJobRequest? req = null;
        using var cache = new TranslationStatusCache(queue, id =>
        {
            calls++;
            if (calls == 1)
            {
                req = new TranslationJobRequest(id, "Ep1", "t1", MakeCues(2), "h1", 0, false);
                queue.Start(req);
                return new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, false);
            }
            return new VideoTranslationStatus(VideoTranslationState.Partial, 1, 2, true);
        });

        var first = cache.Of("m1");
        var second = cache.Of("m1");
        Assert.Equal(VideoTranslationState.NotTranslated, first.State);
        Assert.Equal(VideoTranslationState.Partial, second.State);
        Assert.Equal(2, calls);

        if (req is not null)
            await queue.StopAndWaitAsync(req.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
