using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Translation;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteRequestTraceStoreTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();
    private string DbPath => Path.Combine(directory, "test.db");
    private string TraceRoot => Path.Combine(directory, "traces");
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);

    private static TraceRecord SampleBatch(
        long revisionId,
        string batchKey = "k1",
        string label = "1",
        int firstCue = 0,
        int lastCue = 39,
        int attempt = 1,
        bool isRepair = false,
        TraceOutcome outcome = TraceOutcome.Succeeded,
        TraceHttpRequest? request = null,
        TraceHttpResponse? response = null) =>
        new()
        {
            FormatVersion = 1,
            Kind = TraceKind.Batch,
            Video = new TraceVideo("m1", "Show", 5, 4),
            RevisionId = revisionId,
            BatchKey = batchKey,
            BatchLabel = label,
            FirstCue = firstCue,
            LastCue = lastCue,
            Origin = BatchOrigin.Forward,
            SplitFrom = null,
            Attempt = attempt,
            IsRepair = isRepair,
            SentUtc = T0,
            Config = new TraceConfig(ChatProvider.DeepSeek, "api.deepseek.com", "deepseek-chat", "none", 1, 1, 1),
            Estimate = new TraceEstimate(1000, 500, 2048, 40, 40, true, 0, 8192, false),
            Composition = new TraceComposition(100, 200, [new TracePart(TracePartName.SeriesBackground, 21, 2, 0)], []),
            Request = request ?? new TraceHttpRequest("POST", "https://api.deepseek.com/chat/completions", [new("Content-Type", "application/json")], "{}"),
            Response = response ?? new TraceHttpResponse(200, [], null, [new TraceEvent(100, "{}")], 100, "{}", "stop", new ChatUsage(100, 50, null, 80, 20), 250),
            Result = new TraceResult(outcome, null, null, true, 1, 0, []),
            Series = null
        };

    private static TraceRecord SampleSeries(string seriesKey, int rev) =>
        new()
        {
            FormatVersion = 1,
            Kind = TraceKind.Series,
            Video = null,
            RevisionId = null,
            BatchKey = null,
            BatchLabel = null,
            FirstCue = null,
            LastCue = null,
            Origin = null,
            SplitFrom = null,
            Attempt = 1,
            IsRepair = false,
            SentUtc = T0,
            Config = new TraceConfig(ChatProvider.DeepSeek, "api.deepseek.com", "deepseek-chat", "none", 1, 1, 1),
            Estimate = null,
            Composition = null,
            Request = new TraceHttpRequest("POST", "https://api.deepseek.com/chat/completions", [], "{}"),
            Response = new TraceHttpResponse(200, [], null, [], null, "{}", "stop", null, 100),
            Result = new TraceResult(TraceOutcome.Succeeded, null, null, true, null, 0, []),
            Series = new TraceSeries(seriesKey, "Show", rev, false, [], "bg", [], null)
        };

    [Fact]
    public async Task Save_writes_gzip_and_registers()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0, null);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        long savedId = 0;
        store.Save(SampleBatch(rev.Id), id => savedId = id);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        Assert.Equal(1, savedId);
        var expectedPath = Path.Combine(TraceRoot, "batches", rev.Id.ToString(), "1.json.gz");
        Assert.True(File.Exists(expectedPath));
        Assert.Equal(expectedPath, store.FilePath(1));
        Assert.Equal(new FileInfo(expectedPath).Length, store.TotalBytes());

        var loaded = await store.ReadAsync(1, TestContext.Current.CancellationToken);
        Assert.NotNull(loaded);
        Assert.Equal(1, loaded.Attempt);
        Assert.Equal(TraceOutcome.Succeeded, loaded.Result.Outcome);
        Assert.Single(loaded.Response!.Events);
        Assert.Equal(TracePartName.SeriesBackground, loaded.Composition!.Parts[0].Name);
    }

    [Fact]
    public async Task Saved_record_has_no_api_key()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0, null);
        var log = new MemoryLog();

        const string sse =
            "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"{}\"},\"finish_reason\":\"stop\"}]}\n\n" +
            "data: [DONE]\n\n";
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test-SECRET-123");
        using var transport = new HttpChatTransport(new SimpleSseHandler(sse), secrets, HttpChatTransportOptions.Default);

        var profile = new ModelProfile(
            ChatProvider.OpenAiCompatible,
            new Uri("https://api.example.com/v1?api_key=sk-test-SECRET-123"),
            "gpt-test",
            128_000,
            16_384,
            null);
        var recorder = new TraceRecorder(T0);
        ChatStreamUpdate.Completed? completed = null;
        var sb = new StringBuilder();
        await foreach (var u in transport.StreamAsync(new ChatRequest(profile, "sys", "usr", 512, false) { Trace = recorder }, TestContext.Current.CancellationToken))
        {
            if (u is ChatStreamUpdate.Content c) sb.Append(c.Text);
            else if (u is ChatStreamUpdate.Completed d) completed = d;
        }

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        long savedId = 0;
        store.Save(SampleBatch(rev.Id, request: recorder.Request, response: recorder.BuildResponse(sb.ToString(), completed)), id => savedId = id);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        var path = store.FilePath(savedId)!;
        using var fs = File.OpenRead(path);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var sr = new StreamReader(gz, Encoding.UTF8);
        var text = await sr.ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("SECRET", text);
    }

    [Fact]
    public void RecordedBatches_groups_attempts_within_range()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 500, T0, null);
        var revOther = translations.CreateBuilding("src2", "fp1", "ck2", null, 500, T0, null);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        store.Save(SampleBatch(rev.Id, "A", "1", 281, 320, attempt: 1, outcome: TraceOutcome.RepairNext));
        store.Save(SampleBatch(rev.Id, "A", "1", 281, 320, attempt: 2, isRepair: true, outcome: TraceOutcome.Succeeded));
        store.Save(SampleBatch(rev.Id, "B", "2", 321, 360, attempt: 1, outcome: TraceOutcome.Failed));
        store.Save(SampleBatch(rev.Id, "C", "3", 361, 400, attempt: 1, outcome: TraceOutcome.Succeeded));
        store.Save(SampleBatch(revOther.Id, "D", "1", 281, 320, attempt: 1, outcome: TraceOutcome.Succeeded));
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        var full = store.RecordedBatches(rev.Id, 281, 400);
        Assert.Equal(2, full.Count);
        Assert.Equal("1", full[0].BatchLabel);
        Assert.Equal([1L, 2L], full[0].AttemptIds);
        Assert.Equal("3", full[1].BatchLabel);
        Assert.Equal([4L], full[1].AttemptIds);

        var single = store.RecordedBatches(rev.Id, 281, 320);
        Assert.Single(single);
        Assert.Equal("1", single[0].BatchLabel);
    }

    [Fact]
    public void RecordedBatches_includes_overlapping_partial_batches_with_repair_next()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 500, T0, null);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        // Batch 3 spans 190..339; attempt 1 accepted 149 cues (repair_next), attempt 2 failed on the last cue.
        store.Save(SampleBatch(rev.Id, "B3", "3", 190, 339, attempt: 1, outcome: TraceOutcome.RepairNext));
        store.Save(SampleBatch(rev.Id, "B3", "3", 190, 339, attempt: 2, isRepair: true, outcome: TraceOutcome.Failed));
        // Batch 4 failed immediately without writing any accepted cues.
        store.Save(SampleBatch(rev.Id, "B4", "4", 190, 339, attempt: 1, outcome: TraceOutcome.Failed));
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        // Cached range 0..288 stops before missing cue 289, yet overlaps batch 3 (190..339).
        var beforeGap = store.RecordedBatches(rev.Id, 0, 288);
        var group = Assert.Single(beforeGap);
        Assert.Equal("3", group.BatchLabel);
        Assert.Equal([1L, 2L], group.AttemptIds);

        // Cached range 290..374 starts after missing cue 289, also overlaps batch 3.
        var afterGap = store.RecordedBatches(rev.Id, 290, 374);
        Assert.Equal("3", Assert.Single(afterGap).BatchLabel);
    }

    [Fact]
    public void RecordedBatches_deduplicates_same_range_preferring_succeeded_or_initial_partial()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 500, T0, null);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        // First run of range 190..339 wrote 149 cues (repair_next) then failed.
        store.Save(SampleBatch(rev.Id, "B3-first", "3", 190, 339, attempt: 1, outcome: TraceOutcome.RepairNext));
        store.Save(SampleBatch(rev.Id, "B3-first", "3", 190, 339, attempt: 2, isRepair: true, outcome: TraceOutcome.Failed));
        // Retry run of the same range also failed without succeeding.
        store.Save(SampleBatch(rev.Id, "B3-retry", "3", 190, 339, attempt: 1, outcome: TraceOutcome.RepairNext));
        store.Save(SampleBatch(rev.Id, "B3-retry", "3", 190, 339, attempt: 2, isRepair: true, outcome: TraceOutcome.Failed));
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        // Deduplicated to one entry (the initial partial run that wrote the cached cues).
        var beforeSuccess = store.RecordedBatches(rev.Id, 0, 288);
        var initial = Assert.Single(beforeSuccess);
        Assert.Equal([1L, 2L], initial.AttemptIds);

        // Once a later retry of the same range succeeds, it wins over earlier failed runs.
        store.Save(SampleBatch(rev.Id, "B3-ok", "3", 190, 339, attempt: 1, outcome: TraceOutcome.Succeeded));
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        var afterSuccess = store.RecordedBatches(rev.Id, 0, 288);
        var winner = Assert.Single(afterSuccess);
        Assert.Equal([5L], winner.AttemptIds);
    }

    [Fact]
    public void Series_save_keeps_latest_only()
    {
        var db = new SqliteDatabase(DbPath);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        long id1 = 0, id2 = 0;
        store.Save(SampleSeries("tv:got", 1), id => id1 = id);
        store.Save(SampleSeries("tv:got", 2), id => id2 = id);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        Assert.Equal(id2, store.LatestSeries("tv:got"));
        Assert.Null(store.FilePath(id1));
        Assert.False(File.Exists(Path.Combine(TraceRoot, "series", SqliteRequestTraceStore.SeriesHash("tv:got"), $"{id1}.json.gz")));
        Assert.True(File.Exists(store.FilePath(id2)!));
    }

    [Fact]
    public void PruneAfterPromote_removes_other_revisions()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var r1 = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0, null);
        translations.Promote(r1.Id);
        var r2 = translations.CreateBuilding("src1", "fp2", "ck2", null, 40, T0.AddMinutes(1), null);
        var r3 = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0.AddMinutes(2), null);
        translations.Promote(r3.Id);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        long id1 = 0, id2 = 0, id3 = 0;
        store.Save(SampleBatch(r1.Id), id => id1 = id);
        store.Save(SampleBatch(r2.Id), id => id2 = id);
        store.Save(SampleBatch(r3.Id), id => id3 = id);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        store.PruneAfterPromote(r3.Id);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        Assert.Null(store.FilePath(id1));
        Assert.False(Directory.Exists(Path.Combine(TraceRoot, "batches", r1.Id.ToString())));
        Assert.NotNull(store.FilePath(id2));
        Assert.True(File.Exists(store.FilePath(id2)!));
        Assert.NotNull(store.FilePath(id3));
        Assert.True(File.Exists(store.FilePath(id3)!));
    }

    [Fact]
    public void Cleanup_removes_orphans()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0, null);
        var log = new MemoryLog();

        long id1 = 0;
        string path1;
        using (var store1 = new SqliteRequestTraceStore(db, TraceRoot, log))
        {
            store1.Save(SampleBatch(rev.Id), id => id1 = id);
            Assert.True(store1.Flush(TimeSpan.FromSeconds(5)));
            path1 = store1.FilePath(id1)!;
        }

        var revDir = Path.Combine(TraceRoot, "batches", rev.Id.ToString());
        var orphanFile = Path.Combine(revDir, "999.json.gz");
        var tmpFile = Path.Combine(revDir, "x.tmp");
        var orphanDir = Path.Combine(TraceRoot, "batches", "424242");
        Directory.CreateDirectory(orphanDir);
        File.WriteAllText(orphanFile, "orphan");
        File.WriteAllText(tmpFile, "tmp");
        File.WriteAllText(Path.Combine(orphanDir, "1.json.gz"), "ghost");
        File.Delete(path1);

        using var store2 = new SqliteRequestTraceStore(db, TraceRoot, log);
        Assert.True(store2.Flush(TimeSpan.FromSeconds(5)));

        Assert.False(File.Exists(orphanFile));
        Assert.False(File.Exists(tmpFile));
        Assert.False(Directory.Exists(orphanDir));
        Assert.Null(store2.FilePath(id1));
    }

    [Fact]
    public void Fk_failure_discards_file()
    {
        var db = new SqliteDatabase(DbPath);
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        var called = false;
        store.Save(SampleBatch(999_999), _ => called = true);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        Assert.False(called);
        Assert.Equal(0, store.TotalBytes());
        var dir = Path.Combine(TraceRoot, "batches", "999999");
        if (Directory.Exists(dir))
            Assert.Empty(Directory.EnumerateFiles(dir));
    }

    [Fact]
    public void Save_does_not_block_or_throw_when_directory_is_unwritable()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0, null);
        var blockingFile = Path.Combine(directory, "not-a-dir");
        File.WriteAllText(blockingFile, "block");
        var log = new MemoryLog();

        using var store = new SqliteRequestTraceStore(db, blockingFile, log);
        var called = false;
        store.Save(SampleBatch(rev.Id), _ => called = true);
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));

        Assert.False(called);
        Assert.Contains(log.Entries, e => e.EventName == "translation.trace");
    }

    [Fact]
    public void Dispose_waits_at_most_two_seconds()
    {
        var db = new SqliteDatabase(DbPath);
        var translations = new SqliteTranslationStore(db);
        var rev = translations.CreateBuilding("src1", "fp1", "ck1", null, 40, T0, null);
        var log = new MemoryLog();

        var store = new SqliteRequestTraceStore(db, TraceRoot, log);
        for (var i = 0; i < 200; i++)
            store.Save(SampleBatch(rev.Id, $"k{i}"));

        var sw = Stopwatch.StartNew();
        store.Dispose();
        sw.Stop();

        // The timed Dispose can return before the background writer releases the database.
        Assert.True(store.Flush(TimeSpan.FromSeconds(5)));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2.5), $"Dispose took {sw.Elapsed}");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class SimpleSseHandler(string sse) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes(sse))
            };
            resp.Content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
            return Task.FromResult(resp);
        }
    }
}
