using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteSubtitleChoiceRepositoryTests : IDisposable
{
    private readonly string _dir = TestPaths.NewTempDirectory();

    [Fact]
    public void Round_trips_and_overwrites()
    {
        var db = new SqliteDatabase(Path.Combine(_dir, "test.db"));
        var media = new SqliteMediaItemRepository(db).GetOrAdd(new VideoIdentity("v.mkv", 100, DateTimeOffset.UnixEpoch));
        var repo = new SqliteSubtitleChoiceRepository(db);

        Assert.Null(repo.Find(media.Id));

        repo.Save(new SubtitleChoice(media.Id, "mkv:5", false));
        Assert.Equal(new SubtitleChoice(media.Id, "mkv:5", false), repo.Find(media.Id));

        repo.Save(new SubtitleChoice(media.Id, "mkv:7", true));
        Assert.Equal(new SubtitleChoice(media.Id, "mkv:7", true), repo.Find(media.Id));
    }

    [Fact]
    public void Deleting_media_item_cascades()
    {
        var db = new SqliteDatabase(Path.Combine(_dir, "test.db"));
        var media = new SqliteMediaItemRepository(db).GetOrAdd(new VideoIdentity("v.mkv", 100, DateTimeOffset.UnixEpoch));
        var repo = new SqliteSubtitleChoiceRepository(db);
        repo.Save(new SubtitleChoice(media.Id, "mkv:5", false));

        using (var conn = db.OpenConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "DELETE FROM media_item WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", media.Id);
            cmd.ExecuteNonQuery();
        }
        Assert.Null(repo.Find(media.Id));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }
}
