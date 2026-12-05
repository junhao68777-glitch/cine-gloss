using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteTranslationStoreTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();
    private string DbPath => Path.Combine(directory, "test.db");
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Second_ready_for_same_key_is_rejected()
    {
        var db = new SqliteDatabase(DbPath);
        var store = new SqliteTranslationStore(db);
        var rev = store.CreateBuilding("src", "fp", "key1", null, 5, T0, null);
        store.Promote(rev.Id);

        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO translation_revision(source_hash, profile_fingerprint, cache_key, state, cue_count, created_utc, completed_utc)
            VALUES ('src', 'fp', 'key1', 'ready', 5, 1, 2);
            """;
        Assert.Throws<SqliteException>(() => cmd.ExecuteNonQuery());
    }

    [Fact]
    public void Promote_supersedes_previous_ready()
    {
        var db = new SqliteDatabase(DbPath);
        var store = new SqliteTranslationStore(db);

        var r1 = store.CreateBuilding("src", "fp", "key1", null, 2, T0, null);
        store.Promote(r1.Id);
        var r2 = store.CreateBuilding("src", "fp", "key1", null, 2, T0.AddMinutes(1), null);
        store.Promote(r2.Id);

        var ready = store.Find("key1", RevisionState.Ready);
        Assert.NotNull(ready);
        Assert.Equal(r2.Id, ready!.Id);
        Assert.Null(store.Find("key1", RevisionState.Building));
    }

    [Fact]
    public void Save_results_overwrites_same_cue()
    {
        var db = new SqliteDatabase(DbPath);
        var store = new SqliteTranslationStore(db);
        var rev = store.CreateBuilding("src", "fp", "key1", null, 2, T0, null);

        store.SaveResults(rev.Id, [new(0, "初版", [])]);
        store.SaveResults(rev.Id, [new(0, "新版", [new("term", "释义")])]);

        Assert.Equal(1, store.CountResults(rev.Id));
        var loaded = store.LoadResults(rev.Id);
        Assert.Equal("新版", loaded[0].Translation);
        Assert.Single(loaded[0].Glosses);
    }

    [Fact]
    public void Results_round_trip_with_glosses()
    {
        var db = new SqliteDatabase(DbPath);
        var store = new SqliteTranslationStore(db);
        var rev = store.CreateBuilding("src", "fp", "key1", new GlossaryLock("tv:show", 2), 2, T0, null);

        var original = new CueResult(
            3,
            "第一行“引号”\n第二行",
            [new("throne", "王座"), new("give up", "放弃“执念”")]);
        store.SaveResults(rev.Id, [original]);

        var loaded = store.LoadResults(rev.Id)[3];
        Assert.Equal(original.Translation, loaded.Translation);
        Assert.Equal(original.Glosses, loaded.Glosses);

        var found = store.Find("key1", RevisionState.Building);
        Assert.Equal(new GlossaryLock("tv:show", 2), found?.Glossary);
    }

    [Fact]
    public void Migration_0012_keeps_existing_links()
    {
        using var connection = OpenAtMigration(11);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO media_item(id, path, size, last_write_utc, title, created_utc)
            VALUES ('m1', 'movie.mkv', 100, 1000, 'Movie', 1000);
            INSERT INTO translation_revision(source_hash, profile_fingerprint, cache_key, state, cue_count, created_utc)
            VALUES ('h1', 'fp', 'key', 'ready', 5, 1000);
            INSERT INTO media_translation(media_id, track_id, source_hash) VALUES ('m1', 'mkv:3', 'h1');
            """;
        command.ExecuteNonQuery();
        SqliteMigrator.Migrate(connection);

        var store = new SqliteTranslationStore(new SqliteDatabase(DbPath));
        Assert.Equal(new TrackLink("m1", "mkv:3", "", "h1", DateTimeOffset.FromUnixTimeMilliseconds(1000)),
            Assert.Single(store.LinkedTracks("m1")));
    }

    [Fact]
    public void Migration_0014_keeps_existing_cache()
    {
        using var connection = OpenAtMigration(12);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO media_item(id, path, size, last_write_utc, title, created_utc)
            VALUES ('m1', 'movie.mkv', 100, 1000, 'Movie', 1000);
            INSERT INTO translation_revision(id, source_hash, profile_fingerprint, cache_key, state, cue_count, created_utc)
            VALUES (1, 'h1', 'fp', 'key', 'ready', 1, 1000);
            INSERT INTO cue_result(revision_id, cue_index, translation, glosses)
            VALUES (1, 0, '译文', '[]');
            INSERT INTO media_translation(media_id, track_id, source_hash, track_label, linked_utc)
            VALUES ('m1', 'mkv:3', 'h1', 'English', 1000);
            """;
        command.ExecuteNonQuery();
        SqliteMigrator.Migrate(connection);

        var store = new SqliteTranslationStore(new SqliteDatabase(DbPath));
        var revision = Assert.IsType<TranslationRevision>(store.Find("key", RevisionState.Ready));
        Assert.Null(revision.Reference);
        var result = Assert.Single(store.LoadResults(revision.Id)).Value;
        Assert.Equal("译文", result.Translation);
        Assert.Equal(CueSource.Unmarked, result.Source);
        Assert.Equal("", Assert.Single(store.LinkedTracks("m1")).ReferenceFingerprint);
    }

    [Fact]
    public void Saves_reference_columns()
    {
        var db = new SqliteDatabase(DbPath);
        var item = new SqliteMediaItemRepository(db).GetOrAdd(new VideoIdentity(@"E:\videos\ep1.mkv", 100, T0));
        var store = new SqliteTranslationStore(db);
        var reference = new RevisionReference("fp", "简体中文 · 内封");
        var revision = store.CreateBuilding("src", "fp-profile", "key", null, 3, T0, reference);
        Assert.Equal(reference, store.Find("key", RevisionState.Building)?.Reference);

        store.SaveResults(revision.Id,
        [
            new(0, "第一句", []) { Source = CueSource.Official },
            new(1, "第二句", []) { Source = CueSource.Own },
            new(2, "第三句", []),
        ]);
        Assert.Equal([CueSource.Official, CueSource.Own, CueSource.Unmarked],
            store.LoadResults(revision.Id).Values.Select(result => result.Source));
        store.Promote(revision.Id);
        Assert.Equal(reference, store.LatestReadyForSource("src", "another")?.Reference);

        var link = new TrackLink(item.Id, "mkv:3", "English", "src", T0) { ReferenceFingerprint = "fp" };
        store.LinkMedia(link);
        Assert.Equal("fp", Assert.Single(store.LinkedTracks(item.Id)).ReferenceFingerprint);
        store.LinkMedia(link with { ReferenceFingerprint = "fp2" });
        Assert.Equal("fp2", Assert.Single(store.LinkedTracks(item.Id)).ReferenceFingerprint);
    }

    private SqliteConnection OpenAtMigration(int lastVersion)
    {
        var assembly = typeof(SqliteMigrator).Assembly;
        var scripts = new List<(int, string)>();
        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.StartsWith("migrations/", StringComparison.Ordinal)))
        {
            var version = int.Parse(name.AsSpan("migrations/".Length, 4), System.Globalization.CultureInfo.InvariantCulture);
            if (version > lastVersion)
                continue;
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            scripts.Add((version, reader.ReadToEnd()));
        }

        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, ForeignKeys = true }.ToString());
        connection.Open();
        SqliteMigrator.Migrate(connection, scripts);
        return connection;
    }

    [Fact]
    public void Two_tracks_link_separately()
    {
        var db = new SqliteDatabase(DbPath);
        var mediaRepo = new SqliteMediaItemRepository(db);
        var item = mediaRepo.GetOrAdd(new VideoIdentity(@"E:\videos\ep1.mkv", 100, T0));
        var store = new SqliteTranslationStore(db);
        var first = new TrackLink(item.Id, "mkv:3", "English · SRT", "hash-a", T0);
        var second = new TrackLink(item.Id, "mkv:5", "SDH · SRT", "hash-b", T0.AddSeconds(1));
        var updated = first with { SourceHash = "hash-c", LinkedUtc = T0.AddSeconds(2) };

        store.LinkMedia(first);
        store.LinkMedia(second);
        store.LinkMedia(updated);

        Assert.Equal([updated, second], store.LinkedTracks(item.Id));
    }

    [Fact]
    public void Latest_ready_for_source_excludes_key()
    {
        var db = new SqliteDatabase(DbPath);
        var store = new SqliteTranslationStore(db);

        var r1 = store.CreateBuilding("src", "fp1", "key1", null, 2, T0, null);
        store.Promote(r1.Id);
        Thread.Sleep(5);
        var r2 = store.CreateBuilding("src", "fp2", "key2", null, 2, T0.AddSeconds(1), null);
        store.Promote(r2.Id);
        Thread.Sleep(5);
        var r3 = store.CreateBuilding("src", "fp3", "key3", null, 2, T0.AddSeconds(2), null);
        store.Promote(r3.Id);

        var latest = store.LatestReadyForSource("src", "key3");
        Assert.NotNull(latest);
        Assert.Equal(r2.Id, latest!.Id);
    }

    [Fact]
    public void Migration_is_idempotent()
    {
        _ = new SqliteDatabase(DbPath);
        _ = new SqliteDatabase(DbPath);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
