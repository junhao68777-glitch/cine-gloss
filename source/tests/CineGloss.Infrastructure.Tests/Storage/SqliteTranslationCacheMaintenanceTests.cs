using CineGloss.Core.Playback;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteTranslationCacheMaintenanceTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();
    private string DbPath => Path.Combine(directory, "test.db");
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Lists_one_row_per_track()
    {
        var (cache, _, mediaId) = CreateTwoTracks();
        Assert.Equal(["mkv:5", "mkv:3"], cache.ListVideos().Select(row => row.TrackId));
        Assert.Equal(1, cache.Totals().VideoCount);
        Assert.All(cache.ListVideos(), row => Assert.Equal(mediaId, row.MediaId));
    }

    [Fact]
    public void Delete_one_track_keeps_other_track()
    {
        var (cache, store, mediaId) = CreateTwoTracks();
        cache.Delete(new(mediaId, "mkv:3"), deleteUnusedGlossaries: false);
        Assert.Equal("mkv:5", Assert.Single(store.LinkedTracks(mediaId)).TrackId);
        Assert.Null(store.Find("key-a", RevisionState.Building));
        Assert.NotNull(store.Find("key-b", RevisionState.Building));
    }

    private (SqliteTranslationCacheMaintenance Cache, SqliteTranslationStore Store, string MediaId) CreateTwoTracks()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var item = media.GetOrAdd(new VideoIdentity(@"E:\videos\two-tracks.mkv", 100, T0));
        var store = new SqliteTranslationStore(db);
        store.CreateBuilding("src-a", "fp", "key-a", null, 10, T0, null);
        store.CreateBuilding("src-b", "fp", "key-b", null, 20, T0.AddSeconds(1), null);
        store.LinkMedia(new(item.Id, "mkv:3", "English · SRT", "src-a", T0));
        store.LinkMedia(new(item.Id, "mkv:5", "SDH · SRT", "src-b", T0.AddSeconds(1)));
        return (new SqliteTranslationCacheMaintenance(db), store, item.Id);
    }

    [Fact]
    public void Lists_linked_videos_newest_first_with_titles()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var store = new SqliteTranslationStore(db);
        var maintenance = new SqliteTranslationCacheMaintenance(db);

        var m1 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Movie A.mkv", 100, T0));
        var m2 = media.GetOrAdd(new VideoIdentity(@"E:\videos\GoT.S05E02.mkv", 200, T0));
        var m3 = media.GetOrAdd(new VideoIdentity(@"E:\videos\NoRev.mkv", 300, T0));

        using (var conn = db.OpenConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO library_title(id, group_key, kind, title, display_title)
                VALUES (10, 'tv:got', 'tv', 'Game of Thrones', '权力的游戏');
                UPDATE media_item SET title_id = 10, season = 5, episode = 2 WHERE id = $m2;
                """;
            cmd.Parameters.AddWithValue("$m2", m2.Id);
            cmd.ExecuteNonQuery();
        }

        store.LinkMedia(new(m1.Id, "mkv:0", "English · SRT", "src-m1", T0));
        store.LinkMedia(new(m2.Id, "mkv:0", "English · SRT", "src-m2", T0));
        store.LinkMedia(new(m3.Id, "mkv:0", "English · SRT", "src-m3", T0));

        store.CreateBuilding("src-m1", "fp", "k1", null, 10, T0, null);
        store.CreateBuilding("src-m2", "fp", "k2", null, 10, T0.AddHours(1), null);

        var list = maintenance.ListVideos();
        Assert.Equal(2, list.Count);
        Assert.Equal(m2.Id, list[0].MediaId);
        Assert.Equal("权力的游戏", list[0].SeriesTitle);
        Assert.Equal(5, list[0].Season);
        Assert.Equal(2, list[0].Episode);

        Assert.Equal(m1.Id, list[1].MediaId);
        Assert.Null(list[1].SeriesTitle);
        Assert.Equal("Movie A", list[1].Title);
    }

    [Fact]
    public void Delete_removes_revisions_results_and_links_for_source()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var store = new SqliteTranslationStore(db);
        var maintenance = new SqliteTranslationCacheMaintenance(db);

        var m1 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Movie A.mkv", 100, T0));
        store.LinkMedia(new(m1.Id, "mkv:0", "English · SRT", "src-1", T0));

        var r1 = store.CreateBuilding("src-1", "fp1", "key1", null, 3, T0, null);
        store.SaveResults(r1.Id, [new(0, "a", []), new(1, "b", []), new(2, "c", [])]);
        store.Promote(r1.Id);

        var r2 = store.CreateBuilding("src-1", "fp2", "key2", null, 3, T0.AddMinutes(5), null);
        store.SaveResults(r2.Id, [new(0, "d", [])]);

        var result = maintenance.Delete(new TranslationJobKey(m1.Id, "mkv:0"), deleteUnusedGlossaries: false);
        Assert.Equal(new CacheDeletionResult(2, 1, 0), result);
        Assert.Empty(store.LinkedTracks(m1.Id));
        Assert.Null(store.Find("key1", RevisionState.Ready));
        Assert.Empty(maintenance.ListVideos());

        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM cue_result;";
        Assert.Equal(0L, Convert.ToInt64(cmd.ExecuteScalar()));
    }

    [Fact]
    public void Shared_source_reports_other_videos_and_deletes_them_together()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var store = new SqliteTranslationStore(db);
        var maintenance = new SqliteTranslationCacheMaintenance(db);

        var m1 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Ep1-a.mkv", 100, T0));
        var m2 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Ep1-b.mkv", 200, T0));
        var m3 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Ep2.mkv", 300, T0));

        store.LinkMedia(new(m1.Id, "mkv:0", "English · SRT", "S", T0));
        store.LinkMedia(new(m2.Id, "mkv:0", "English · SRT", "S", T0));
        store.LinkMedia(new(m3.Id, "mkv:0", "English · SRT", "T", T0));

        store.CreateBuilding("S", "fp", "kS", null, 5, T0, null);
        store.CreateBuilding("T", "fp", "kT", null, 5, T0, null);

        var plan = maintenance.Plan(new TranslationJobKey(m1.Id, "mkv:0"));
        Assert.NotNull(plan);
        Assert.Single(plan!.SharedWith);
        Assert.Equal(m2.Id, plan.SharedWith[0].MediaId);

        var res = maintenance.Delete(new TranslationJobKey(m1.Id, "mkv:0"), deleteUnusedGlossaries: false);
        Assert.Equal(2, res.Videos);
        Assert.Empty(store.LinkedTracks(m1.Id));
        Assert.Empty(store.LinkedTracks(m2.Id));
        Assert.Equal("T", Assert.Single(store.LinkedTracks(m3.Id)).SourceHash);
    }

    [Fact]
    public void Glossary_offered_only_when_no_other_episode_uses_it()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var store = new SqliteTranslationStore(db);
        var contexts = new SqliteSeriesContextStore(db);
        var maintenance = new SqliteTranslationCacheMaintenance(db);

        var m1 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Show.S01E01.mkv", 100, T0));
        var m2 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Show.S01E02.mkv", 200, T0));

        using (var conn = db.OpenConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO library_title(id, group_key, kind, title, display_title)
                VALUES (20, 'tv:x', 'tv', 'Show', '演示剧');
                UPDATE media_item SET title_id = 20, season = 1, episode = 1 WHERE id = $m1;
                UPDATE media_item SET title_id = 20, season = 1, episode = 2 WHERE id = $m2;
                """;
            cmd.Parameters.AddWithValue("$m1", m1.Id);
            cmd.Parameters.AddWithValue("$m2", m2.Id);
            cmd.ExecuteNonQuery();
        }

        contexts.Save("tv:x", true, "bg", [new GlossaryEntry("Jon", "琼恩", "角色")], new SeriesContextSources(false, 0), T0);
        store.LinkMedia(new(m1.Id, "mkv:0", "English · SRT", "S", T0));
        store.LinkMedia(new(m2.Id, "mkv:0", "English · SRT", "T", T0));
        store.CreateBuilding("S", "fp", "kS", new GlossaryLock("tv:x", 1), 5, T0, null);
        store.CreateBuilding("T", "fp", "kT", new GlossaryLock("tv:x", 1), 5, T0, null);

        var plan1 = maintenance.Plan(new TranslationJobKey(m1.Id, "mkv:0"));
        Assert.NotNull(plan1);
        Assert.Equal([new GlossaryUse("tv:x", "演示剧", 1)], plan1!.Glossaries);

        var del1 = maintenance.Delete(new TranslationJobKey(m1.Id, "mkv:0"), deleteUnusedGlossaries: true);
        Assert.Equal(0, del1.Glossaries);
        Assert.NotNull(contexts.Latest("tv:x"));

        var plan2 = maintenance.Plan(new TranslationJobKey(m2.Id, "mkv:0"));
        Assert.NotNull(plan2);
        Assert.Equal([new GlossaryUse("tv:x", "演示剧", 0)], plan2!.Glossaries);

        var del2 = maintenance.Delete(new TranslationJobKey(m2.Id, "mkv:0"), deleteUnusedGlossaries: true);
        Assert.Equal(1, del2.Glossaries);
        Assert.Null(contexts.Latest("tv:x"));
    }

    [Fact]
    public void Totals_sum_utf8_bytes_of_results()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var store = new SqliteTranslationStore(db);
        var maintenance = new SqliteTranslationCacheMaintenance(db);

        var m1 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Movie A.mkv", 100, T0));
        store.LinkMedia(new(m1.Id, "mkv:0", "English · SRT", "S", T0));
        var rev = store.CreateBuilding("S", "fp", "kS", null, 1, T0, null);
        store.SaveResults(rev.Id, [new(0, "你好", [])]);

        Assert.Equal(new CacheTotals(1, 8), maintenance.Totals());
    }

    [Fact]
    public void Delete_removes_trace_rows_and_folders()
    {
        var db = new SqliteDatabase(DbPath);
        var media = new SqliteMediaItemRepository(db);
        var store = new SqliteTranslationStore(db);
        var contexts = new SqliteSeriesContextStore(db);
        var traceRoot = Path.Combine(directory, "traces");
        using var traces = new SqliteRequestTraceStore(db, traceRoot, new MemoryLog());
        var maintenance = new SqliteTranslationCacheMaintenance(db, traces);

        var m1 = media.GetOrAdd(new VideoIdentity(@"E:\videos\Show.S01E01.mkv", 100, T0));
        store.LinkMedia(new(m1.Id, "mkv:0", "English · SRT", "src-show", T0));
        var ctx = contexts.Save("tv:show", true, "bg", [], new(false, 0), T0);
        var r1 = store.CreateBuilding("src-show", "fp1", "k1", new("tv:show", ctx.Revision), 5, T0, null);
        var r2 = store.CreateBuilding("src-show", "fp2", "k2", new("tv:show", ctx.Revision), 5, T0.AddMinutes(1), null);

        var cfg = new TraceConfig(ChatProvider.DeepSeek, "api.deepseek.com", "deepseek-chat", null, 1, 1, 1);
        var ok = new TraceResult(TraceOutcome.Succeeded, null, null, true, 1, 0, []);
        traces.Save(new TraceRecord
        {
            FormatVersion = 1, Kind = TraceKind.Batch, Video = new(m1.Id, "Show", 1, 1), RevisionId = r1.Id,
            BatchKey = "b1", BatchLabel = "1", FirstCue = 0, LastCue = 4, Origin = BatchOrigin.Forward, SplitFrom = null,
            Attempt = 1, IsRepair = false, SentUtc = T0, Config = cfg, Estimate = null, Composition = null,
            Request = null, Response = null, Result = ok, Series = null
        });
        traces.Save(new TraceRecord
        {
            FormatVersion = 1, Kind = TraceKind.Batch, Video = new(m1.Id, "Show", 1, 1), RevisionId = r2.Id,
            BatchKey = "b2", BatchLabel = "1", FirstCue = 0, LastCue = 4, Origin = BatchOrigin.Forward, SplitFrom = null,
            Attempt = 1, IsRepair = false, SentUtc = T0, Config = cfg, Estimate = null, Composition = null,
            Request = null, Response = null, Result = ok, Series = null
        });
        traces.Save(new TraceRecord
        {
            FormatVersion = 1, Kind = TraceKind.Series, Video = null, RevisionId = null,
            BatchKey = null, BatchLabel = null, FirstCue = null, LastCue = null, Origin = null, SplitFrom = null,
            Attempt = 1, IsRepair = false, SentUtc = T0, Config = cfg, Estimate = null, Composition = null,
            Request = null, Response = null, Result = ok, Series = new("tv:show", "Show", ctx.Revision, false, [], "bg", [], null)
        });
        Assert.True(traces.Flush(TimeSpan.FromSeconds(5)));

        maintenance.Delete(new TranslationJobKey(m1.Id, "mkv:0"), deleteUnusedGlossaries: true);

        Assert.Equal(0, traces.TotalBytes());
        Assert.Null(traces.LatestSeries("tv:show"));
        Assert.False(Directory.Exists(Path.Combine(traceRoot, "batches", r1.Id.ToString())));
        Assert.False(Directory.Exists(Path.Combine(traceRoot, "batches", r2.Id.ToString())));
        Assert.False(Directory.Exists(Path.Combine(traceRoot, "series", SqliteRequestTraceStore.SeriesHash("tv:show"))));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
