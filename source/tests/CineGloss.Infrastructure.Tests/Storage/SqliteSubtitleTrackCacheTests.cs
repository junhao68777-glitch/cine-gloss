using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteSubtitleTrackCacheTests : IDisposable
{
    private readonly string _dir = TestPaths.NewTempDirectory();

    [Fact]
    public void Round_trips_cues()
    {
        var db = new SqliteDatabase(Path.Combine(_dir, "test.db"));
        var items = new SqliteMediaItemRepository(db);
        var now = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_123);
        var media = items.GetOrAdd(new VideoIdentity("v.mkv", 2048, now));

        var cache = new SqliteSubtitleTrackCache(db);
        Cue[] cues =
        [
            new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Line 1", null),
            new(1, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(7), "Line 2", "Dialogue: 0,0:00:05.00,0:00:07.00,Default,,0,0,0,,Line 2"),
        ];
        var entry = new CachedSubtitleTrack(media.Id, "mkv:4", "mkv-1", 2048, now, "abc123", cues);
        cache.Save(entry);

        var loaded = cache.Find(media.Id, "mkv:4");
        Assert.NotNull(loaded);
        Assert.Equal("mkv-1", loaded.ExtractorVersion);
        Assert.Equal(2048, loaded.SourceSize);
        Assert.Equal(now, loaded.SourceLastWriteUtc);
        Assert.Equal("abc123", loaded.SourceHash);
        Assert.Equal(cues, loaded.Cues);

        var updated = entry with { ExtractorVersion = "mkv-2", SourceHash = "def456", Cues = [cues[0]] };
        cache.Save(updated);
        var reloaded = cache.Find(media.Id, "mkv:4");
        Assert.Equal("mkv-2", reloaded!.ExtractorVersion);
        Assert.Single(reloaded.Cues);
    }

    [Fact]
    public void Deleting_media_item_cascades()
    {
        var db = new SqliteDatabase(Path.Combine(_dir, "test.db"));
        var items = new SqliteMediaItemRepository(db);
        var now = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000);
        var media = items.GetOrAdd(new VideoIdentity("v.mkv", 100, now));

        var cache = new SqliteSubtitleTrackCache(db);
        cache.Save(new CachedSubtitleTrack(media.Id, "mkv:4", "mkv-1", 100, now, "h", []));
        Assert.NotNull(cache.Find(media.Id, "mkv:4"));

        using (var conn = db.OpenConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "DELETE FROM media_item WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", media.Id);
            cmd.ExecuteNonQuery();
        }
        Assert.Null(cache.Find(media.Id, "mkv:4"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }
}
