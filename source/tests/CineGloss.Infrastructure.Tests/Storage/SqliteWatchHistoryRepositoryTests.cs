using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteWatchHistoryRepositoryTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();
    private string DatabaseFile => Path.Combine(directory, "history.db");

    [Fact]
    public void Save_inserts_then_updates()
    {
        var (items, history) = Open();
        var record = Record(items.GetOrAdd(Identity("sample")).Id, 5);
        history.Save(record);
        Assert.Equal(record, history.Find(record.MediaId));
        var updated = record with { Position = TimeSpan.FromSeconds(40), Duration = null, IsCompleted = true };
        history.Save(updated);
        Assert.Equal(updated, history.Find(record.MediaId));
        Assert.Single(history.List());
    }

    [Fact]
    public void List_orders_by_last_watched_descending()
    {
        var (items, history) = Open();
        foreach (var (name, seconds) in new[] { ("first", 1), ("third", 3), ("second", 2) })
            history.Save(Record(items.GetOrAdd(Identity(name)).Id, seconds));
        Assert.Equal(["third", "second", "first"], history.List().Select(entry => entry.Item.Title));
    }

    [Fact]
    public void Delete_and_clear_only_remove_history()
    {
        var (items, history) = Open();
        var first = items.GetOrAdd(Identity("first"));
        var second = items.GetOrAdd(Identity("second"));
        history.Save(Record(first.Id, 1));
        history.Save(Record(second.Id, 2));
        history.Delete(first.Id, DateTimeOffset.UnixEpoch);
        Assert.Null(history.Find(first.Id));
        Assert.Equal(second.Id, Assert.Single(history.List()).Item.Id);
        history.Clear(DateTimeOffset.UnixEpoch);
        Assert.Empty(history.List());
        Assert.Equal(first, items.Find(first.Id));
        Assert.Equal(second, items.Find(second.Id));
    }

    [Fact]
    public void Delete_records_time_for_server_items_only()
    {
        var (items, history, servers, remote) = OpenWithServerMovies("remote", "never-watched");
        var local = items.GetOrAdd(Identity("local")).Id;
        history.Save(Record(local, 1));
        history.Save(Record(remote[0], 2));
        var deleted = DateTimeOffset.UnixEpoch.AddDays(1);

        history.Delete(local, deleted);
        history.Delete(remote[0], deleted);
        history.Delete(remote[1], deleted);
        history.Save(Record(remote[0], 3));
        history.Delete(remote[0], deleted.AddHours(-1));

        Assert.Null(servers.GetHistoryDeletedUtc(local));
        Assert.Equal(deleted, servers.GetHistoryDeletedUtc(remote[0]));
        Assert.Null(servers.GetHistoryDeletedUtc(remote[1]));
        Assert.Empty(history.List());
    }

    [Fact]
    public void Clear_removes_history_and_pending_together()
    {
        var (items, history, servers, remote) = OpenWithServerMovies("watched", "pending-only");
        var local = items.GetOrAdd(Identity("local")).Id;
        history.Save(Record(local, 1));
        history.Save(Record(remote[0], 2));
        servers.SavePending(new(remote[1], "pending-only", "source", TimeSpan.FromMinutes(1), false, DateTimeOffset.UnixEpoch));
        var deleted = DateTimeOffset.UnixEpoch.AddDays(1);

        history.Clear(deleted);

        Assert.Empty(history.List());
        Assert.Empty(servers.ListPending(1));
        Assert.Equal(deleted, servers.GetHistoryDeletedUtc(remote[0]));
        Assert.Equal(deleted, servers.GetHistoryDeletedUtc(remote[1]));
        Assert.Null(servers.GetHistoryDeletedUtc(local));
    }

    private (SqliteMediaItemRepository, SqliteWatchHistoryRepository, SqliteMediaServerRepository, string[]) OpenWithServerMovies(params string[] ids)
    {
        var database = new SqliteDatabase(DatabaseFile);
        var servers = new SqliteMediaServerRepository(database);
        var server = servers.Upsert(new(new(ServerKind.Jellyfin, "http://nas.invalid", "s", "NAS", "12.4"), "u", "User", "fake"),
            DateTimeOffset.UnixEpoch);
        var movies = ids.Select(id => new ServerItem(id, ServerItemType.Movie, id)).ToArray();
        servers.ApplySync(server.Id, new(movies.Select(m => new ServerTitleWrite(m, MediaKind.Movie)).ToArray(),
            movies.Select(m => new ServerMediaWrite(m, null, "lib")).ToArray()), DateTimeOffset.UnixEpoch);
        var mediaIds = ids.Select(id => servers.FindMedia(ServerItemPath.Format("s", id))!.MediaId).ToArray();
        return (new(database), new(database), servers, mediaIds);
    }

    [Fact]
    public void Upgrade_from_version_one_keeps_media_items()
    {
        using (var connection = new SqliteConnection($"Data Source={DatabaseFile}"))
        {
            connection.Open();
            var source = typeof(SqliteDatabase).Assembly;
            using var stream = source.GetManifestResourceStream(source.GetManifestResourceNames().Single(name => name.EndsWith("0001_media_item.sql")))!;
            using var reader = new StreamReader(stream);
            SqliteMigrator.Migrate(connection, [(1, reader.ReadToEnd())]);
            using var insert = connection.CreateCommand();
            insert.CommandText = "INSERT INTO media_item (id, path, size, last_write_utc, title, created_utc) VALUES ('old', 'old.mkv', 1, 0, 'old', 0)";
            insert.ExecuteNonQuery();
        }
        var database = new SqliteDatabase(DatabaseFile);
        using var migrated = database.OpenConnection();
        using var query = migrated.CreateCommand();
        query.CommandText = "PRAGMA user_version";
        Assert.True((long)query.ExecuteScalar()! >= 2L);
        Assert.Equal("old", new SqliteMediaItemRepository(database).Find("old")?.Title);
        Assert.Empty(new SqliteWatchHistoryRepository(database).List());
    }

    private (SqliteMediaItemRepository, SqliteWatchHistoryRepository) Open()
    {
        var database = new SqliteDatabase(DatabaseFile);
        return (new(database), new(database));
    }

    private VideoIdentity Identity(string title) => new(Path.Combine(directory, $"{title}.mkv"), 1, DateTimeOffset.UnixEpoch);
    private static WatchRecord Record(string id, int seconds) =>
        new(id, DateTimeOffset.UnixEpoch.AddSeconds(seconds), TimeSpan.FromSeconds(seconds), TimeSpan.FromMinutes(1), false);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
